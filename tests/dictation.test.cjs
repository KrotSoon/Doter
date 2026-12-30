// Run: node --test tests/dictation.test.cjs. Uses installed Edge/Chrome or DOTER_TEST_BROWSER.
// Real button, form and visibility semantics on local synthetic HTML. No chat, audio or user profile.
'use strict';
const { test } = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { spawnSync } = require('node:child_process');
const { pathToFileURL } = require('node:url');

const adapter = fs.readFileSync(path.join(__dirname, '../src/Core/dictation.js'), 'utf8');
const browser = [
  process.env.DOTER_TEST_BROWSER,
  ...[process.env['ProgramFiles(x86)'], process.env.ProgramFiles].filter(Boolean).flatMap(dir => [
    path.join(dir, 'Microsoft/Edge/Application/msedge.exe'), path.join(dir, 'Google/Chrome/Application/chrome.exe')
  ]),
  '/usr/bin/chromium', '/usr/bin/chromium-browser', '/usr/bin/google-chrome',
  '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
].find(p => p && fs.existsSync(p));

function suite(run, exact) {
  const cases = [];
  const root = document.getElementById('fixture');
  const log = [];
  function markup(html) {
    exact.current = () => true;
    // Chromium --dump-dom uses a hidden document; simulate WebView's foreground state.
    Object.defineProperty(document,'visibilityState',{configurable:true,value:'visible'});
    log.length = 0;
    root.innerHTML = html;
    for (const b of root.querySelectorAll('button'))
      b.addEventListener('click', () => log.push(b.getAttribute('aria-label') || b.getAttribute('data-testid')));
    for (const f of root.querySelectorAll('form'))
      f.addEventListener('submit', e => { e.preventDefault(); log.push('FORM SUBMITTED'); });
  }
  function check(name, fn) {
    try { fn(); cases.push({name, ok:true}); } catch (e) { cases.push({name, ok:false, error:String(e)}); }
  }
  function eq(actual, expected) {
    if (JSON.stringify(actual) !== JSON.stringify(expected)) throw new Error(JSON.stringify({actual, expected}));
  }
  const compose = body => '<form data-chatgpt-composer>' + body + '</form>';
  const button = (label, attrs = '') => '<button type="button" aria-label="' + label + '" ' + attrs + '>' + label + '</button>';
  const start = button('Dictate button'), finish = button('Submit dictation'), cancel = button('Cancel dictation');

  check('idle probe does not mutate anything', () => { markup(compose(start)); eq(run('probe'), 'idle'); eq(log, []); });
  check('start clicks only the microphone', () => {
    markup(compose(button('Start Voice') + button('Send prompt', 'data-testid="send-button"') + start));
    eq(run('start'), 'started'); eq(log, ['Dictate button']);
  });
  check('finish writes dictation to the draft, never sends or cancels', () => {
    markup(compose(cancel + finish + button('Send dictated message') + button('Transcribe and send')));
    eq(run('probe'), 'recording'); eq(run('stop'), 'stopped'); eq(log, ['Submit dictation']);
  });
  check('no stop click when idle, no start click while recording', () => {
    markup(compose(start)); eq(run('stop'), 'unavailable'); eq(log, []);
    markup(compose(finish)); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('cancel/ambiguous stop controls are only evidence of active recording', () => {
    markup(compose(cancel + button('Stop dictation'))); eq(run('probe'), 'recording'); eq(run('stop'), 'unavailable'); eq(log, []);
  });
  check('English and Russian dictation controls, never fuzzy matching', () => {
    for (const label of ['Dictate', 'Start dictation', 'Начать диктовку', 'Диктовать']) {
      markup(compose(button(label))); eq(run('start'), 'started'); eq(log, [label]);
    }
    markup(compose(button('Подтвердить диктовку'))); eq(run('stop'), 'stopped'); eq(log, ['Подтвердить диктовку']);
    markup(compose(button('Диктовать и отправить'))); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('explicit test id may identify a control without an aria-label', () => {
    markup(compose('<button type="button" data-testid="dictate-button">🎙</button>'));
    eq(run('start'), 'started'); eq(log, ['dictate-button']);
  });
  check('contradictory identities and submit class never match', () => {
    markup(compose(button('Dictate button', 'data-testid="send-button"') + button('Start Voice', 'data-testid="dictate-button"') +
      button('Transcribe and send', 'data-testid="dictation-confirm-button"') + button('Submit dictation', 'class="composer-submit-btn"') +
      button('Dictate', 'data-testid="dictation-confirm-button"')));
    eq(run('probe'), 'unavailable'); eq(run('stop'), 'unavailable'); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('generic send, call/voice, cancellation and generation controls never initiate an action', () => {
    markup(compose(['Start call','Start Voice','Send','Stop generating','Send dictated message','Transcribe and send','Submit','Микрофон','Отправить'].map(b => button(b)).join('')));
    eq(run('start'), 'unavailable'); eq(run('stop'), 'unavailable'); eq(log, []);
  });
  check('duplicate or conflicting controls fail closed', () => {
    for (const controls of [start + start, start + finish, start + cancel, finish + finish]) {
      markup(compose(controls)); for (const action of ['probe', 'start', 'stop']) eq(run(action), 'ambiguous'); eq(log, []);
    }
  });
  check('nested markers describe one composer, separate visible composers are ambiguous', () => {
    markup(compose('<div data-type="unified-composer">' + start + '</div>')); eq(run('start'), 'started'); eq(log, ['Dictate button']);
    markup(compose(start) + compose(start)); eq(run('start'), 'ambiguous'); eq(log, []);
  });
  check('unmarked form requires a recognized prompt editor; plain textboxes do not count', () => {
    markup('<form><textarea id="prompt-textarea"></textarea>' + start + '</form>'); eq(run('probe'), 'idle');
    markup('<form><textarea></textarea>' + start + '</form>'); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('offroute, missing guard, route change before click all refuse', () => {
    markup(compose(start)); exact.current = () => false; eq(run('probe'), 'offroute'); eq(run('start'), 'offroute');
    exact.current = undefined; eq(run('start'), 'offroute');
    let n = 0; exact.current = () => ++n === 1; eq(run('start'), 'offroute'); eq(log, []);
  });
  check('hidden controls, transcripts, dialogs and buttons outside composer do not count', () => {
    markup(start + compose('<article>' + start + '</article>' + button('Dictate', 'hidden') + '<div aria-hidden="true">' + finish + '</div>'));
    eq(run('start'), 'unavailable'); eq(log, []);
    markup(compose(start) + '<div role="dialog" aria-modal="true">Modal</div>'); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('disabled and busy controls never click', () => {
    for (const attrs of ['disabled', 'aria-disabled="true"', 'aria-busy="true"', 'formaction="/not-allowed"']) {
      markup(compose(button('Dictate', attrs))); eq(run('start'), 'unavailable'); eq(log, []);
    }
    markup(compose('<fieldset disabled>' + start + '</fieldset>')); eq(run('start'), 'unavailable'); eq(log, []);
  });
  check('implicit/explicit form submit and reset never dispatch', () => {
    for (const type of ['', 'type="submit"', 'type="reset"']) {
      markup(compose('<button ' + type + ' aria-label="Dictate button">ignored</button>'));
      eq(run('probe'), 'unavailable'); eq(run('start'), 'unavailable'); eq(log, []);
    }
  });
  check('expired native actions refuse delayed start and stop', () => {
    markup(compose(start));
    for (const invalid of [Date.now()-1, NaN, Infinity, null, '9999999999999']) {
      eq(run('start', invalid), 'unavailable'); eq(log, []);
    }
    markup(compose(finish)); eq(run('stop', Date.now()-1), 'unavailable'); eq(log, []);
  });
  check('deadline is rechecked after DOM work, immediately before click', () => {
    markup(compose(start));
    const deadline = Date.now()+1000, realNow = Date.now;
    let checks=0;
    exact.current = () => { if (++checks > 1) Date.now=()=>deadline+1; return true; };
    try { eq(run('start', deadline), 'unavailable'); eq(log, []); }
    finally { Date.now=realNow; }
  });
  check('background documents may be probed but cannot start or finish capture', () => {
    for (const state of ['hidden', 'prerender']) {
      markup(compose(start)); Object.defineProperty(document,'visibilityState',{configurable:true,value:state});
      eq(run('probe'), 'idle'); eq(run('start'), 'unavailable'); eq(log, []);
      markup(compose(finish)); Object.defineProperty(document,'visibilityState',{configurable:true,value:state});
      eq(run('probe'), 'recording'); eq(run('stop'), 'unavailable'); eq(log, []);
    }
  });
  const dotField = '<div role="textbox" contenteditable="true" aria-label="Сообщение"></div>';
  const send = button('Отправить','data-testid="send-button"');
  const mic = button('Диктовать','data-testid="dot-audio-control"');
  const dot = (contents, width=320) => '<section style="width:'+width+'px"><div><div>'+dotField+'</div></div><div style="display:flex;flex-wrap:wrap">'+contents+'</div></section>';
  check('Russian Dot compact and wide layouts target same accessible action without a form', () => {
    for (const width of [320,1200]) {
      markup(dot(button('Добавить файлы и другое')+mic+send,width));
      eq(run('probe'),'idle'); eq(run('start'),'started'); eq(log,['Диктовать']);
    }
  });
  check('English Dot editor placeholder and button title provide positive semantics', () => {
    markup('<section><textarea placeholder="Message"></textarea><div><button type="button" title="Dictate" data-testid="audio-button"></button>'+button('Send','disabled')+'</div></section>');
    eq(run('start'),'started'); eq(log,['audio-button']);
  });
  check('Dot finish requires an explicit draft confirmation and never the Send sentinel', () => {
    markup(dot(button('Подтвердить диктовку','data-testid="audio-control"')+button('Отменить диктовку')+send));
    eq(run('probe'),'recording'); eq(run('stop'),'stopped'); eq(log,['Подтвердить диктовку']);
    markup(dot(button('Отправить')+button('Отменить диктовку')));
    eq(run('probe'),'recording'); eq(run('stop'),'unavailable'); eq(log,[]);
  });
  check('Dot fallback refuses unknown or contradictory controls, missing sentinels and conflicting composers', () => {
    markup(dot(mic)); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(send+button('Диктовать', 'data-testid="send-message"'))); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(send+button('Диктовать', 'data-testid="voice-mode"'))); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(send+button('Начать звонок','data-testid="dictate-button"'))); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(mic+send+send)); eq(run('start'),'ambiguous'); eq(log,[]);
    markup(dot(mic+send)+dot(mic+send)); eq(run('start'),'ambiguous'); eq(log,[]);
    markup('<main><article>'+dot(mic+send)+'</article></main>'); eq(run('start'),'unavailable'); eq(log,[]);
  });
  check('Dot fallback ignores unrelated controls beyond nearest composer', () => {
    markup('<main>'+dot(mic+send)+button('Диктовать')+'</main>');
    eq(run('start'),'started'); eq(log,['Диктовать']);
  });
  check('active Dot composer without editor or Send requires explicit confirm and cancel pair', () => {
    for (const label of ['Submit dictation','Confirm dictation','Завершить диктовку','Подтвердить диктовку','Транскрибировать']) {
      markup('<section><div>'+button(label,'data-testid="audio-finish-near-mic"')+cancel+'</div></section>');
      eq(run('probe'),'recording'); eq(run('stop'),'stopped'); eq(log,[label]);
    }
    markup('<section>'+finish+'</section>'); eq(run('stop'),'unavailable'); eq(log,[]);
    markup('<main><button id="outside">chat control</button><section>'+finish+cancel+'</section></main>');
    Object.defineProperty(document.getElementById('outside'),'textContent',{get(){throw Error('unrelated text read');}});
    eq(run('stop'),'stopped'); eq(log,['Submit dictation']);
    markup(dot(button('Транскрибировать')+send)); eq(run('stop'),'unavailable'); eq(log,[]);
    markup('<section>'+button('Send dictated message')+cancel+'</section>'); eq(run('stop'),'unavailable'); eq(log,[]);
    markup('<section>'+finish+cancel+button('Start Voice')+'</section>'); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup('<section>'+finish+cancel+send+'</section>'); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup('<section>'+finish+cancel+'</section><section>'+finish+cancel+'</section>'); eq(run('stop'),'ambiguous'); eq(log,[]);
  });
  check('conflicting explicit accessibility metadata blocks clicks despite ARIA precedence', () => {
    markup(compose(button('Dictate','title="Send"'))); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(button('Диктовать','title="Отправить"')+send)); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot('<button type="button" aria-label="Dictate">Start Voice</button>'+send)); eq(run('start'),'unavailable'); eq(log,[]);
    markup(compose(button('Dictate','title="Confirm dictation"'))); eq(run('start'),'unavailable'); eq(log,[]);
    markup(dot(button('Диктовать','title="Начать диктовку"')+send)); eq(run('start'),'started'); eq(log,['Диктовать']);
    markup(dot(mic+button('Отправить','title="Dictate"'))); eq(run('start'),'unavailable'); eq(log,[]);
  });
  check('every fallback finish requires an independent active-state companion', () => {
    for (const label of ['Submit dictation','Confirm dictation','Подтвердить диктовку','Завершить диктовку']) {
      markup(dot(button(label)+send)); eq(run('probe'),'unavailable'); eq(run('stop'),'unavailable'); eq(log,[]);
      markup(dot(button(label)+cancel+send)); eq(run('stop'),'stopped'); eq(log,[label]);
    }
    markup(compose(finish)); eq(run('stop'),'stopped'); eq(log,['Submit dictation']);
  });
  // AX-observed Dot recording state: a Cancel / transcript-toggle / square Stop group and
  // a separate Send button, with no draft editor or idle microphone.
  const liveCancel=button('Отменить диктовку','data-testid="dictation-cancel-button"');
  const liveStop=button('Остановить диктовку','data-testid="dictation-stop-button"');
  const liveToggle=button('Показать расшифровку в реальном времени','data-testid="show-live-transcription"');
  const liveRow=(capture, other=send, status='')=>'<section><div role="group">'+status+capture+'</div><div>'+other+'</div></section>';
  check('observed active Dot structure clicks only square Stop, not Send or transcript toggle', () => {
    markup(liveRow(liveCancel+liveToggle+liveStop));
    eq(run('probe'),'recording'); eq(run('start'),'unavailable'); eq(log,[]);
    eq(run('stop'),'stopped'); eq(log,['Остановить диктовку']);
    markup(liveRow(button('Cancel dictation')+button('Show live transcription')+button('Stop dictation'),button('Send')));
    eq(run('stop'),'stopped'); eq(log,['Stop dictation']);
  });
  check('observed dictation startup is transitional and cannot be stopped early', () => {
    const startup='<span class="sr-only">Запуск диктовки; нажмите, чтобы отменить</span>';
    markup(liveRow(liveCancel+liveToggle+button('Остановить диктовку','title="Запуск диктовки; нажмите, чтобы отменить"'),send,startup));
    eq(run('probe'),'starting'); eq(run('stop'),'unavailable'); eq(run('start'),'unavailable'); eq(log,[]);
    root.querySelector('button[title]').removeAttribute('title');
    // Real observations showed stale group startup wording even with enabled Stop.
    eq(run('probe'),'recording'); eq(run('stop'),'stopped'); eq(log,['Остановить диктовку']);
    markup(liveRow(liveCancel+liveToggle+button('Остановить диктовку','disabled')));
    eq(run('probe'),'starting'); eq(run('stop'),'unavailable'); eq(log,[]);
    markup(liveRow(liveCancel+liveToggle,send,'<span role="status">Запуск диктовки; нажмите, чтобы отменить</span>'));
    eq(run('probe'),'starting'); eq(run('stop'),'unavailable'); eq(log,[]);
    markup(liveRow(liveCancel+liveToggle+liveStop,send,'<span class="sr-only" aria-hidden="true">Запуск диктовки; нажмите, чтобы отменить</span>'));
    eq(run('probe'),'recording');
  });
  check('live Stop requires unique independent Cancel and Send and never broadens to other actions', () => {
    markup(liveRow(liveCancel+liveToggle+liveStop,'')); eq(run('stop'),'unavailable'); eq(log,[]);
    markup(liveRow(liveToggle+liveStop)); eq(run('stop'),'unavailable'); eq(log,[]);
    markup(liveRow(liveCancel+liveStop+liveStop)); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+liveStop,send+send)); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+liveStop+button('Start Voice'))); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+button('Остановить диктовку','title="Отменить диктовку"')+liveToggle)); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+button('Остановить диктовку','data-testid="dictation-cancel-button"')+liveToggle)); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+liveStop)+liveRow(liveCancel+liveStop)); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(liveCancel+liveStop)); exact.current=()=>false; eq(run('stop'),'offroute'); eq(log,[]);
  });
  const cancelTranscription=button('Отменить расшифровку');
  const disabledToggle=button('Показать расшифровку в реальном времени','disabled data-testid="show-live-transcription"');
  const finishingButton=button('Завершение диктовки','disabled');
  check('observed post-stop transcription is positively recognized and strictly read-only', () => {
    markup(liveRow(cancelTranscription+disabledToggle+finishingButton));
    eq(run('probe'),'transcribing'); eq(run('start'),'unavailable'); eq(run('stop'),'unavailable'); eq(log,[]);
    markup(liveRow(cancelTranscription+'<div role="switch" aria-label="Показать расшифровку в реальном времени" aria-disabled="true"></div>'+
      button('Завершение диктовки','aria-disabled="true"')));
    eq(run('probe'),'transcribing'); eq(run('stop'),'unavailable');
    markup(dot(mic+send)); eq(run('probe'),'idle'); eq(log,[]);
  });
  check('completion and an automatic restored draft can have identical observable state; no send', () => {
    // Origin is a fixture-side oracle, never exposed to the adapter. Both
    // causes restore the editor via the same automatic renderer update.
    function outcome(origin) {
      markup(dot(mic+send));
      const stableRoom=root;
      const before=root.querySelector('textarea,[contenteditable="true"],[role="textbox"]');
      const read=f=>f.value!==undefined?f.value:f.textContent;
      eq(read(before),'');
      let userEdits=0;
      const count=()=>userEdits++;
      root.addEventListener('input',count);
      root.addEventListener('beforeinput',count);
      const phases=[run('probe'),run('start')];
      markup(liveRow(liveCancel+liveStop));
      phases.push(run('probe'),run('stop'));
      markup(liveRow(cancelTranscription+disabledToggle+finishingButton));
      phases.push(run('probe'));
      markup(dot(mic+send));
      const editor=root.querySelector('textarea,[contenteditable="true"],[role="textbox"]');
      // These represent different possible application outcomes, not a claim
      // that the production site currently has this particular restore race.
      const content=origin==='transcription'?'synthetic text':'synthetic text';
      if(editor.value!==undefined) editor.value=content; else editor.textContent=content;
      phases.push(run('probe'));
      const sendControl=root.querySelector('[data-testid="send-button"]');
      const observation={phases,room:stableRoom===root,newText:read(editor),userEdits,enabled:!sendControl.disabled};
      eq(run('send'),'unavailable');eq(log,[]);
      root.removeEventListener('input',count);
      root.removeEventListener('beforeinput',count);
      return observation;
    }
    const success=outcome('transcription'),restored=outcome('restored draft after error');
    eq(success,restored);
    eq(success.phases,['idle','started','recording','stopped','transcribing','idle']);
    eq(success.newText,'synthetic text');eq(success.userEdits,0);eq(success.enabled,true);
  });
  check('incomplete or conflicting processing controls do not establish transcribing', () => {
    markup(liveRow(cancelTranscription+disabledToggle+finishingButton,'')); eq(run('probe'),'unavailable'); eq(log,[]);
    markup(liveRow(cancelTranscription+disabledToggle+button('Завершение диктовки'))); eq(run('probe'),'unavailable'); eq(log,[]);
    markup(liveRow(cancelTranscription+liveToggle+finishingButton)); eq(run('probe'),'unavailable'); eq(log,[]);
    markup(liveRow(cancelTranscription+disabledToggle+finishingButton,send+send)); eq(run('probe'),'ambiguous'); eq(log,[]);
    markup(liveRow(cancelTranscription+disabledToggle+finishingButton+liveStop+liveCancel)); eq(run('probe'),'ambiguous'); eq(run('stop'),'ambiguous'); eq(log,[]);
    markup(liveRow(cancelTranscription+disabledToggle+finishingButton)); exact.current=()=>false;
    eq(run('probe'),'offroute'); eq(run('stop'),'offroute'); eq(log,[]);
  });
  check('unknown action and click failure do not retry', () => {
    markup(compose(start)); eq(run('toggle'), 'unavailable'); eq(log, []);
    let n = 0; root.querySelector('button').click = () => { n++; throw Error('fixture'); };
    eq(run('start'), 'unavailable'); eq(n, 1); eq(log, []);
  });
  return cases;
}

test('dictation adapter in offline Chromium', { timeout: 60000 }, async t => {
  assert.ok(browser, 'Install Edge/Chrome or point DOTER_TEST_BROWSER at its executable');
  assert.equal(adapter.split('__DOTER_DICTATION_ACTION__').length, 2, 'one native action placeholder');
  assert.equal(adapter.split('__DOTER_DICTATION_EXPIRES__').length, 2, 'one native expiry placeholder');
  const temp = fs.realpathSync(os.tmpdir());
  const dir = fs.mkdtempSync(path.join(temp, 'doter-dictation-test-'));
  try {
    const file = path.join(dir, 'fixture.html');
    const page = '<meta charset="utf-8"><div id="fixture"></div><pre id="result"></pre><script>' +
      'const exact = {current:null}; const run = (requested, requestedExpiry=Date.now()+650) => {const __doterExact = exact.current; return ' +
      adapter.replace('__DOTER_DICTATION_ACTION__', 'requested').replace('__DOTER_DICTATION_EXPIRES__', 'requestedExpiry').trim() +
      ';}; document.getElementById("result").textContent=encodeURIComponent(JSON.stringify((' + suite.toString() + ')(run,exact)));</script>';
    fs.writeFileSync(file, page, 'utf8');
    const proc = spawnSync(browser, ['--headless', '--disable-gpu', '--disable-extensions', '--no-first-run',
      '--disable-background-networking', '--disable-component-update', '--disable-sync', '--no-default-browser-check',
      '--host-resolver-rules=MAP * ~NOTFOUND', '--user-data-dir=' + path.join(dir, 'empty-profile'),
      '--dump-dom', pathToFileURL(file).href], {encoding:'utf8', windowsHide:true, timeout:45000, maxBuffer:4*1024*1024});
    if (proc.error) throw proc.error;
    assert.equal(proc.status, 0, 'Headless browser failed: ' + (proc.stderr || '').slice(-500));
    const result = /<pre id="result">([^<]+)<\/pre>/.exec(proc.stdout);
    assert.ok(result, 'Fixture did not finish in the isolated browser');
    const cases = JSON.parse(decodeURIComponent(result[1]));
    assert.ok(cases.length >= 33);
    for (const c of cases) await t.test(c.name, () => assert.equal(c.ok, true, c.error));
  } finally {
    // Only the fresh mkdtemp directory (not the OS temp root or an existing browser profile).
    if (path.dirname(dir) === temp && /^doter-dictation-test-[A-Za-z0-9]+$/.test(path.basename(dir))) {
      fs.rmSync(dir, {recursive:true, force:true, maxRetries:8, retryDelay:100});
    }
  }
});
