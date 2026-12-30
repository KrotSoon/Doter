(() => {
  'use strict';
  // This expression is injected by PortableConfig.Script into the selected Dot only.
  // Default actions only inspect control metadata. Explicit opt-in auto-send inspects the active editor locally; no draft content crosses the native boundary or reaches logs.
  const entryAction = __DOTER_DICTATION_ACTION__;
  const entryDeadline = __DOTER_DICTATION_EXPIRES__;
  function evaluate(action, expires, expected) {
  try {
    if (typeof __doterExact !== 'function' || !__doterExact()) return 'offroute';
    if (!['probe', 'start', 'stop', 'target','auto-snapshot','auto-baseline'].includes(action)) return 'unavailable';

    const labels = {
      start: ['Dictate', 'Dictate button', 'Start dictation', 'Диктовать', 'Начать диктовку', 'Кнопка диктовки'],
      finish: ['Submit dictation', 'Confirm dictation', 'Transcribe dictation', 'Подтвердить диктовку', 'Завершить диктовку', 'Транскрибировать диктовку', 'Расшифровать диктовку'],
      // These indicate an active capture, but might discard it; never click them.
      active: ['Cancel dictation', 'Stop dictation', 'Отменить диктовку', 'Остановить диктовку']
    };
    const ids = {
      start: ['dictation-start-button', 'dictate-button'],
      finish: ['dictation-confirm-button'],
      active: ['dictation-cancel-button', 'dictation-stop-button']
    };
    function kind(value, table) {
      return Object.keys(table).find(k => table[k].includes(value));
    }
    function visible(el) {
      if (!el.isConnected || el.closest('[hidden],[inert],[aria-hidden="true"]') || !el.getClientRects().length) return false;
      const style = getComputedStyle(el);
      return style.display !== 'none' && style.visibility === 'visible';
    }
    const excluded = 'article,[data-message-id],[role="dialog"],[role="alertdialog"],dialog,nav,[role="navigation"],aside';
    const allowed = el => visible(el) && !el.closest(excluded);
    const attr = (el, name) => (el.getAttribute(name) || '').trim();
    // The Dot composer need not be the regular ChatGPT editing form. Use its accessible
    // names, never its position, classes or the message being composed.
    function name(b) {
      const explicit = attr(b,'aria-label');
      if (explicit) return explicit;
      if (attr(b,'aria-labelledby')) {
        const label = document.getElementById(attr(b,'aria-labelledby'));
        // A local text label, not a reference into the chat or the draft.
        return label && b.contains(label) ? (label.textContent || '').trim() : '';
      }
      return attr(b,'title') || (b.textContent || '').trim();
    }
    const buttonSelector = 'button,[role="button"]';
    const buttons = el => [...el.querySelectorAll(buttonSelector)].filter(b =>
      allowed(b) && (b.tagName === 'BUTTON' || ['DIV','SPAN'].includes(b.tagName)) && !b.closest('a[href]'));
    const sendNames = ['Send','Send prompt','Send message','Отправить','Отправить сообщение'];
    const sendSentinel = b => sendNames.includes(name(b)) && !metadataNames(b).some(value => dictationRole(value,true) || (unsafeNames.includes(value) && !sendNames.includes(value)));
    const dangerousId = /send|submit|voice|live|call|generation|отправ|голос|звон/i;
    const unsafeNames = [...sendNames,'Send dictated message','Transcribe and send',
      'Start Voice','Start Voice Mode','Voice mode','Voice','Start call','End call','Stop generating','Остановить генерацию',
      'Начать звонок','Завершить звонок','Голосовой режим','Начать голосовой режим',
      'Отправить продиктованное сообщение','Расшифровать и отправить'];
    function metadataNames(b) {
      const explicit=[attr(b,'aria-label'),attr(b,'title'),(b.textContent||'').trim()];
      const labelledBy=attr(b,'aria-labelledby');
      const linked=labelledBy&&document.getElementById(labelledBy);
      if (linked && b.contains(linked)) explicit.push((linked.textContent||'').trim());
      return explicit.filter(Boolean);
    }
    const dictationRole = (label,dot) => kind(label,labels) ||
      (dot && label==='Транскрибировать' ? 'finish' : undefined);
    function controlRole(b, dot) {
      const label = name(b), id = attr(b,'data-testid');
      const byLabel = dictationRole(label,dot);
      const byId = kind(id, ids);
      const expected=byLabel||byId;
      // Do not trust ARIA precedence over contradictory semantic title or button text.
      if (metadataNames(b).some(value => unsafeNames.includes(value) ||
        (dictationRole(value,true) && dictationRole(value,true)!==expected))) return null;
      // Known contradictory identifiers are refused even if the display label looks right.
      // Dot-specific fallback accepts a previously unknown *neutral* testid only with an
      // exact positive label and an independently recognized Send button in the same composer.
      const iconOnly = !dot && byId && !attr(b,'aria-label') && !attr(b,'aria-labelledby') && !attr(b,'title') && /^[^\p{L}\p{N}]+$/u.test(label);
      if ((label && !byLabel && !iconOnly) || (byLabel && byId && byLabel !== byId)) return null;
      if (id && !byId && (!dot || !byLabel || dangerousId.test(id))) return null;
      if (b.classList.contains('composer-submit-btn') || b.hasAttribute('formaction') ||
          dangerousId.test(attr(b,'id'))) return null;
      return byLabel || (!dot && byId) || null;
    }
    // Browsers default an untyped form button to submit. Never dispatch such a click.
    const enabled = b => !b.matches(':disabled') && !b.closest('[aria-disabled="true"],[aria-busy="true"]') &&
      (b.tagName === 'BUTTON' ? (b.type === 'button' || (!b.form && !b.hasAttribute('type'))) : !b.hasAttribute('type'));
    const stopNames=['Stop dictation','Остановить диктовку'];
    const cancelNames=['Cancel dictation','Отменить диктовку'];
    const cancelTranscriptionNames=['Cancel transcription','Отменить расшифровку'];
    const finishingNames=['Finishing dictation','Completing dictation','Завершение диктовки'];
    const isDisabled=b=>b.matches(':disabled') || !!b.closest('[aria-disabled="true"]');
    const startupNames=['Starting dictation; click to cancel','Starting dictation; press to cancel','Запуск диктовки; нажмите, чтобы отменить'];
    const transcriptNames=['Show live transcription','Hide live transcription',
      'Показать расшифровку в реальном времени','Скрыть расшифровку в реальном времени'];
    const observedStop=b=>controlRole(b,true)==='active' && stopNames.includes(name(b)) &&
      !metadataNames(b).some(n=>cancelNames.includes(n)) && attr(b,'data-testid')!=='dictation-cancel-button';
    const observedCancel=b=>controlRole(b,true)==='active' && cancelNames.includes(name(b)) &&
      !metadataNames(b).some(n=>stopNames.includes(n)) && attr(b,'data-testid')!=='dictation-stop-button';
    const transcriptToggle=b=>transcriptNames.includes(name(b)) &&
      !metadataNames(b).some(n=>unsafeNames.includes(n)||dictationRole(n,true));
    const transcriptToggles=el=>[...new Set([...buttons(el),...el.querySelectorAll('[role="switch"],[role="checkbox"]')])]
      .filter(b=>allowed(b)&&transcriptToggle(b));
    const observedProcessingControl=(b,names,otherNames)=>names.includes(name(b)) &&
      !metadataNames(b).some(n=>unsafeNames.includes(n)||dictationRole(n,true)||otherNames.includes(n));
    function initializing(scope) {
      // Only local control/status metadata or a short exact screen-reader announcement.
      // Never access editor values, a transcript, or arbitrary conversation text.
      const nodes=[scope,...scope.querySelectorAll('[aria-label],[title],[role="status"],[aria-live],.sr-only')];
      return nodes.some(n=>!n.closest(excluded) && !n.closest('[hidden],[aria-hidden="true"],[inert],[contenteditable="true"],textarea,[role="textbox"]') &&
        (startupNames.includes(attr(n,'aria-label'))||startupNames.includes(attr(n,'title'))||
         (n.matches('[role="status"],[aria-live],.sr-only') && n.childNodes.length===1 &&
          n.firstChild.nodeType===3 && startupNames.includes(n.firstChild.nodeValue.trim()))));
    }
    if ([...document.querySelectorAll('dialog[open],[aria-modal="true"]')].some(visible)) return 'unavailable';
    const roots = [...document.querySelectorAll('form,[data-testid="composer"],[data-type="unified-composer"]')]
      .filter(el => allowed(el) &&
        (attr(el,'data-testid') === 'composer' || attr(el,'data-type') === 'unified-composer' ||
         el.hasAttribute('data-chatgpt-composer') || el.querySelector('#prompt-textarea,[data-testid="prompt-textarea"]')));
    const fieldNames = ['Message','Сообщение'];
    const namedFields = [...document.querySelectorAll('textarea,input[type="text"],[role="textbox"],[contenteditable="true"]')]
      .filter(el => !el.closest(excluded) && el.isConnected &&
        (['aria-label','aria-placeholder','placeholder','data-placeholder','title'].some(a => fieldNames.includes(attr(el,a))) ||
         (el.labels && [...el.labels].some(label=>!label.closest(excluded) && fieldNames.includes((label.textContent||'').trim())))));
    const fields = namedFields.filter(el => !namedFields.some(other => other !== el && el.contains(other)));
    const dotRoots = new Map();
    for (const field of fields) {
      // Nearest compact ancestor containing the editor, Send sentinel and dictation controls.
      // Stop before crossing the main/page container or absorbing a transcript.
      for (let el=field.parentElement, depth=0; el && depth<10; el=el.parentElement, depth++) {
        if (el === document.body || el === document.documentElement || el.matches('main,[role="main"]') ||
            el.closest(excluded) || el.querySelector(excluded)) break;
        if (!allowed(el)) continue;
        const bs = buttons(el), sentinels = bs.filter(sendSentinel);
        const roles = bs.map(b => controlRole(b,true));
        // Baseline is read-only: an empty composer may hide its Send button or
        // display a voice control instead. Ordinary Start/Stop still use their
        // original stricter recognition. Require one positive start control.
        const baselineWithoutSend=action==='auto-baseline'&&sentinels.length===0&&roles.filter(r=>r==='start').length===1&&!roles.some(r=>r&&r!=='start');
        if ((!sentinels.length&&!baselineWithoutSend) || !roles.some(Boolean)) continue;
        if ((!baselineWithoutSend&&sentinels.length!==1) || fields.filter(f => el.contains(f) && visible(f)).length > 1) return 'ambiguous';
        // The text field can remain in DOM, hidden, while the dictation waveform is visible.
        if (!visible(field) && !roles.includes('finish') && !roles.includes('active')) continue;
        dotRoots.set(el,true);
        break;
      }
    }
    // Dot may replace the whole editor/Send row with dictation controls during capture.
    // In that state accept a unique compact group with BOTH a specific transcription
    // confirmation and a distinct explicit dictation cancel/stop control. No generic "Send".
    // On the Dot web surface the recorder replaces the editor with three independent
    // controls: Cancel dictation, Stop dictation, and Send. The latter is NOT a finish
    // action. Recognize this observed structure separately from regular ChatGPT.
    const liveRoots=new Map();
    for (const cancel of buttons(document).filter(b=>cancelNames.includes(attr(b,'aria-label')) ||
      cancelNames.includes(attr(b,'title'))).filter(observedCancel)) {
      for (let el=cancel.parentElement, depth=0; el && depth<10; el=el.parentElement, depth++) {
        if (el===document.body || el===document.documentElement || el.matches('main,[role="main"]') ||
            el.closest(excluded)||el.querySelector(excluded)) break;
        if(!allowed(el)) continue;
        const bs=buttons(el), cancels=bs.filter(observedCancel), stops=bs.filter(observedStop), sends=bs.filter(sendSentinel);
        if (!sends.length) continue;
        const startup=initializing(el), toggle=transcriptToggles(el).length>0;
        if (!stops.length && !startup && !toggle) continue;
        if (cancels.length!==1 || stops.length>1 || sends.length!==1) return 'ambiguous';
        const conflicting=bs.some(b=>{
          if (cancels.includes(b)||stops.includes(b)||sends.includes(b)||transcriptToggle(b)) return false;
          const role=controlRole(b,true);
          return !!role || metadataNames(b).some(n=>unsafeNames.includes(n)||dictationRole(n,true)||cancelTranscriptionNames.includes(n)||finishingNames.includes(n)) ||
            dangerousId.test(attr(b,'data-testid')+' '+attr(b,'id'));
        });
        if (conflicting) return 'ambiguous';
        // The group/screen-reader announcement can retain "Starting dictation" after
        // capture is ready. A distinct enabled Stop button is stronger evidence. A
        // startup label on the Stop control itself, or a disabled/missing Stop, is not.
        const explicitStartup=stops.some(b=>metadataNames(b).some(n=>startupNames.includes(n)));
        const phase=explicitStartup||!stops.length||!enabled(stops[0])?'starting':'recording';
        liveRoots.set(el,{phase,stop:stops[0]});
        break;
      }
    }
    // Observed post-stop processing state. Its distinct disabled finishing control and
    // disabled transcript toggle, with cancel-transcription and Send, prove capture has
    // transitioned to transcription. This is a read-only phase; no control is clicked.
    const processingRoots=new Set();
    for(const cancel of buttons(document).filter(b=>cancelTranscriptionNames.includes(attr(b,'aria-label')) ||
      cancelTranscriptionNames.includes(attr(b,'title'))).filter(b=>observedProcessingControl(b,cancelTranscriptionNames,finishingNames))) {
      for(let el=cancel.parentElement, depth=0;el&&depth<10;el=el.parentElement,depth++) {
        if (el===document.body||el===document.documentElement||el.matches('main,[role="main"]') ||
            el.closest(excluded)||el.querySelector(excluded)) break;
        if(!allowed(el)) continue;
        const bs=buttons(el), sends=bs.filter(sendSentinel);
        const cancels=bs.filter(b=>observedProcessingControl(b,cancelTranscriptionNames,finishingNames));
        const finishing=bs.filter(b=>observedProcessingControl(b,finishingNames,cancelTranscriptionNames));
        const toggles=transcriptToggles(el);
        if (!sends.length||!finishing.length||!toggles.length) continue;
        if (sends.length!==1||cancels.length!==1||finishing.length!==1||toggles.length!==1) return 'ambiguous';
        if (!isDisabled(finishing[0])||!isDisabled(toggles[0])) continue;
        const conflicting=bs.some(b=>{
          if(sends.includes(b)||cancels.includes(b)||finishing.includes(b)||toggles.includes(b))return false;
          return !!controlRole(b,true)||metadataNames(b).some(n=>unsafeNames.includes(n)||dictationRole(n,true)||
            cancelTranscriptionNames.includes(n)||finishingNames.includes(n))||dangerousId.test(attr(b,'data-testid')+' '+attr(b,'id'));
        });
        if(conflicting) return 'ambiguous';
        processingRoots.add(el);
        break;
      }
    }
    const knownRoots = [...roots,...dotRoots.keys(),...liveRoots.keys(),...processingRoots];
    const finishNames=[...labels.finish,'Транскрибировать'];
    for (const finish of buttons(document).filter(b => finishNames.includes(attr(b,'aria-label')) ||
      finishNames.includes(attr(b,'title'))).filter(b=>controlRole(b,true)==='finish')) {
      if (knownRoots.some(el => el.contains(finish))) continue;
      for (let el=finish.parentElement, depth=0; el && depth<8; el=el.parentElement, depth++) {
        if (el === document.body || el === document.documentElement || el.matches('main,[role="main"]') ||
            el.closest(excluded) || el.querySelector(excluded)) break;
        if (!allowed(el)) continue;
        const bs=buttons(el), roles=bs.map(b => controlRole(b,true));
        if (!roles.includes('active')) continue;
        const conflicting = bs.some(b => unsafeNames.includes(name(b)) ||
          (!controlRole(b,true) && dangerousId.test(attr(b,'data-testid')+' '+attr(b,'id'))));
        if (conflicting || roles.includes('start') || roles.filter(r=>r==='finish').length !== 1) return 'ambiguous';
        dotRoots.set(el,true);
        break;
      }
    }
    if (processingRoots.size && liveRoots.size) return 'ambiguous';
    const provenLiveRoots=[...liveRoots.keys(),...processingRoots];
    const allRoots = [...new Set([...roots,...dotRoots.keys(),...provenLiveRoots])].filter(el=>
      !provenLiveRoots.some(other=>other!==el && other.contains(el)));
    // Nested roots represent one composer; independent roots are ambiguous.
    const composers = allRoots.filter(el => !allRoots.some(other => other !== el && el.contains(other)));
    if (composers.length !== 1) return composers.length ? 'ambiguous' : 'unavailable';
    if(action==='auto-snapshot'||action==='auto-baseline'){
      const scope=composers[0];
      if(processingRoots.has(scope))return {scope,phase:'transcribing'};
      if(liveRoots.has(scope))return {scope,phase:liveRoots.get(scope).phase};
      const editorCandidates=[...scope.querySelectorAll('textarea,#prompt-textarea,[data-testid="prompt-textarea"],[contenteditable="true"],[role="textbox"]')].filter(e=>allowed(e)&&!e.matches(':disabled,[readonly],[aria-readonly="true"]'));
      const editors=editorCandidates.filter(e=>!editorCandidates.some(other=>other!==e&&e.contains(other)));
      const bs=buttons(scope), sends=bs.filter(sendSentinel);
      const starters=bs.filter(b=>controlRole(b,dotRoots.has(scope))==='start'&&enabled(b));
      if(editors.length!==1)return {scope,phase:'blocked',reason:'EDITOR_COUNT'};
      if(starters.length!==1)return {scope,phase:'blocked',reason:'START_COUNT'};
      // No click is authorized by the initial baseline. Only final readiness
      // and commit require a unique native Send button.
      if(action==='auto-baseline'){
        if(sends.length>1)return {scope,phase:'blocked',reason:'SEND_COUNT'};
      }else{
        if(sends.length!==1)return {scope,phase:'blocked',reason:'SEND_COUNT'};
        const send=sends[0],id=attr(send,'data-testid');
        if(send.tagName!=='BUTTON')return {scope,phase:'blocked',reason:'SEND_TAG_NOT_BUTTON'};
        if(send.hasAttribute('formaction')||send.hasAttribute('formtarget')||send.hasAttribute('formmethod'))return {scope,phase:'blocked',reason:'SEND_FORM_ACTION'};
        if(id&&id!=='send-button')return {scope,phase:'blocked',reason:'SEND_TESTID_OTHER'};
        // Dot may omit the ChatGPT test id. In that case require the exact
        // localized Send aria-label as a positive independent identity.
        if(!id&&!sendNames.includes(attr(send,'aria-label')))return {scope,phase:'blocked',reason:'SEND_ARIA_REQUIRED'};
        if(metadataNames(send).some(value=>!sendNames.includes(value)&&!/^[^\p{L}\p{N}]+$/u.test(value))||/voice|live|call|generation|dictat|cancel|stop/i.test(attr(send,'id')))return {scope,phase:'blocked',reason:'SEND_METADATA_CONFLICT'};
        if(!['button','submit'].includes(send.type))return {scope,phase:'blocked',reason:'SEND_IDENTITY'};
      }
      const editor=editors[0];
      if(editor.querySelector('img,video,audio,[contenteditable="false"],[data-attachment-id]')||scope.querySelector('[data-testid*="attachment"],[data-testid*="upload"],[role="alert"]'))return {scope,phase:'blocked',reason:'ATTACHMENT_OR_ALERT'};
      const text=editor.tagName==='TEXTAREA'?editor.value:editor.textContent;
      return {scope,phase:'idle',editor,text,send:sends[0]};
    }
    if(processingRoots.has(composers[0])) return action==='probe'?'transcribing':'unavailable';
    const live=liveRoots.get(composers[0]);
    let c;
    if (live) {
      if (action==='probe') return live.phase;
      if (action!=='stop'||live.phase!=='recording') return 'unavailable';
      c={b:live.stop};
    } else {
      const dot = dotRoots.has(composers[0]);
      const controls = [];
      for (const b of buttons(composers[0])) {
        const role = controlRole(b,dot);
        if (role) controls.push({ b, role });
      }
      const starts = controls.filter(c => c.role === 'start');
      const finishes = controls.filter(c => c.role === 'finish');
      const active = controls.some(c => c.role !== 'start');
      if ((starts.length && active) || starts.length > 1 || finishes.length > 1) return 'ambiguous';
      if (!starts.length && !active) return 'unavailable';
      if (dot && finishes.length && !controls.some(c=>c.role==='active')) return 'unavailable';
      if (action === 'probe') return active ? 'recording' : (enabled(starts[0].b) ? 'idle' : 'unavailable');
      c = (action === 'start' || action === 'target') && !active ? starts[0] : action === 'stop' && active ? finishes[0] : null;
    }
    if (!c || !enabled(c.b) || !visible(c.b)) return 'unavailable';
    if (!__doterExact()) return 'offroute';
    if (expected && c.b !== expected) return 'unavailable';
    if (action === 'target') return document.visibilityState === 'visible' ? c.b : 'unavailable';
    // Native invocation can be queued while the renderer is busy. Expired actions and hidden
    // documents must not trigger delayed recording or finishing after the original request.
    if (document.visibilityState !== 'visible' || !Number.isFinite(expires) || !(Date.now() <= expires)) return 'unavailable';
    c.b.click();
    return action === 'start' ? 'started' : 'stopped'; // Click ACK, not a confirmed transition.
  } catch (_) {
    return 'unavailable';
  }
  }

  // This bridge is installed at document creation, before page listeners. It only
  // delays a genuine click on the ONE positively identified idle Dictate control.
  // Never touch Stop, Cancel, Send, call, draft or audio; programmatic .click() from
  // the existing adapter is untrusted and cannot recurse into this event path.
  function install(secret, slot, initialEnabled, initialPolicyEpoch) {
    if (window !== window.top || typeof __doterExact !== 'function') return 'offroute';
    if (!__doterExact() && (location.protocol!=='https:' || location.hostname!=='chatgpt.com' ||
        location.port || location.username || location.password)) return 'offroute';
    if (typeof secret !== 'string' || !/^[a-f0-9]{64}$/.test(secret)) return 'unavailable';
    // Independent unpredictable slot; never pass the secret to a preexisting page function.
    if (typeof slot !== 'string' || !/^__doterManual_[a-f0-9]{32}$/.test(slot) || slot in window) return 'unavailable';
    if (!window.chrome || !window.chrome.webview || typeof window.chrome.webview.postMessage !== 'function') return 'unavailable';
    const post = window.chrome.webview.postMessage.bind(window.chrome.webview);
    const random = crypto.getRandomValues.bind(crypto);
    if (!Number.isSafeInteger(initialPolicyEpoch) || initialPolicyEpoch<0) return 'unavailable';
    let enabled = initialEnabled === true, pending = null, policyEpoch=initialPolicyEpoch, installed=false;
    let auto=null, reason='NO_TOKEN', lastInvalidation='NO_TOKEN';
    const clearAuto=(why)=>{if(auto&&auto.observer)auto.observer.disconnect();if(auto&&why)lastInvalidation=why;auto=null;};
    const invalidate = (why) => {pending = null;clearAuto(typeof why==='string'?why:'LIFECYCLE');};
    const safetyReason=()=>!__doterExact()?'ROUTE':document.visibilityState!=='visible'?'HIDDEN':!document.hasFocus()?'FOCUS':document.querySelector('[role="alert"],dialog[open],[aria-modal="true"]')?'ALERT':null;
    const safeAuto=()=>!safetyReason();
    const snapshotReason=s=>s&&s.reason?s.reason:s==='ambiguous'?'COMPOSER_AMBIGUOUS':s==='offroute'?'ROUTE':!s||!s.scope?'COMPOSER_UNAVAILABLE':'PHASE';
    const result=(status,code)=>{reason=code;return status;};
    const autoScope=s=>auto&&s&&s.scope&&(s.scope===auto.initial||auto.anchor.contains(s.scope))&&auto.anchor.isConnected;
    const autoCommand=(action,arg,deadline)=>{
      const probe=()=>evaluate('probe',0,null);
      if(action==='auto-cancel'){if(auto&&auto.id===arg)clearAuto('NATIVE_CANCEL');return result('cleared','NATIVE_CANCEL');}
      if(action==='auto-commit'){
        const s=evaluate('auto-snapshot',0,null);
        // Commit independently repeats every identity and readiness check.
        const m=auto&&auto.sample;
        const valid=auto&&auto.id===arg&&auto.phase==='ready'&&auto.href===location.href&&Date.now()<=auto.until&&Date.now()<=auto.readyUntil&&m&&
          Number.isFinite(deadline)&&Date.now()<=deadline&&safeAuto()&&autoScope(s)&&s.phase==='idle'&&s.editor===m.editor&&s.send===m.send&&s.text===m.text&&
          (!auto.observer||!auto.observer.takeRecords().length)&&s.send.isConnected&&!s.send.matches(':disabled')&&!s.send.closest('[aria-disabled="true"],[aria-busy="true"]');
        let failure=!auto?lastInvalidation:auto.id!==arg?'STALE_TOKEN':auto.phase!=='ready'?'NOT_READY':auto.href!==location.href?'ROUTE':Date.now()>auto.until||Date.now()>auto.readyUntil||Date.now()>deadline?'TTL':safetyReason()||(!autoScope(s)?snapshotReason(s):s.phase!=='idle'?snapshotReason(s):'COMMIT_RECHECK');
        if(auto&&auto.id===arg)clearAuto(); // consume only the matching ticket
        if(!valid)return result('idle',failure);
        s.send.click();return result('idle','SEND_DISPATCHED'); // synchronously dispatched, no retry
      }
      if(!Number.isFinite(deadline)||Date.now()>deadline||!safeAuto()||typeof arg!=='string'||!/^[a-f0-9]{32}$/.test(arg)){const why=Date.now()>deadline||!Number.isFinite(deadline)?'TTL':safetyReason()||'TOKEN_FORMAT';clearAuto(why);return result(action==='auto-stop'?evaluate('stop',deadline,null):probe(),why);}
      const s=evaluate(action==='auto-arm'?'auto-baseline':'auto-snapshot',0,null);
      if(action==='auto-arm'){
        clearAuto();
        if(!s||s.phase!=='idle')return result('unavailable',snapshotReason(s));
        if(s.text.trim()!=='')return result('unavailable','DRAFT_NOT_EMPTY');
        if(!s.scope.parentElement)return result('unavailable','ANCHOR_MISSING');
        const anchor=s.scope.parentElement;
        if(anchor.matches('html,body,main,[role="main"]'))return result('unavailable','ANCHOR_TOO_BROAD');
        auto={id:arg,href:location.href,initial:s.scope,anchor,phase:'armed',until:Date.now()+105000,sample:null};
        return result('armed','ARMED');
      }
      const valid=auto&&auto.id===arg&&auto.href===location.href&&Date.now()<=auto.until&&autoScope(s);
      const invalidReason=()=>!auto?lastInvalidation:auto.id!==arg?'STALE_TOKEN':auto.href!==location.href?'ROUTE':Date.now()>auto.until?'TTL':!autoScope(s)?(s&&s.scope?'SCOPE_CHANGED':snapshotReason(s)):'PHASE';
      if(action==='auto-stop'){
        const accepted=valid&&auto.phase==='armed'&&s.phase==='recording';
        const why=accepted?'STOP_ACK':invalidReason();
        if(!accepted)clearAuto(why);
        const status=evaluate('stop',deadline,null);
        if(accepted&&status==='stopped'){auto.phase='stopped';auto.until=Date.now()+15000;}else clearAuto('STOP_NOT_ACKNOWLEDGED');
        return result(status,accepted&&status!=='stopped'?'STOP_NOT_ACKNOWLEDGED':why);
      }
      if(!valid){const why=invalidReason();clearAuto(why);return result(probe(),why);}
      if(s.phase==='transcribing'&&(auto.phase==='stopped'||auto.phase==='processing')){auto.phase='processing';return result('transcribing','PROCESSING_OBSERVED');}
      if(s.phase==='recording'&&auto.phase==='stopped')return result('recording','WAIT_PROCESSING');
      if(s.phase!=='idle'||auto.phase!=='processing'||typeof s.text!=='string'||!s.text.trim()||s.text.length>20000||s.send.matches(':disabled')||s.send.closest('[aria-disabled="true"],[aria-busy="true"]')||!s.send.isConnected){
        const why=s.phase!=='idle'?snapshotReason(s):auto.phase!=='processing'?'PROCESSING_NOT_OBSERVED':typeof s.text!=='string'||!s.text.trim()?'EMPTY_RESULT':s.text.length>20000?'RESULT_TOO_LONG':'SEND_DISABLED';
        clearAuto(why);return result(probe(),why);
      }
      if(!auto.sample){
        auto.sample={editor:s.editor,send:s.send,text:s.text,at:Date.now()};
        const observed=auto;
        auto.observer=new MutationObserver(()=>{if(auto===observed)clearAuto('EDITOR_MUTATION');});
        auto.observer.observe(s.editor,{subtree:true,childList:true,characterData:true,attributes:true});
        return result('auto-wait','STABILITY_SAMPLE');
      }
      if(auto.sample.editor!==s.editor||auto.sample.send!==s.send||auto.sample.text!==s.text){clearAuto('SAMPLE_CHANGED');return result(probe(),'SAMPLE_CHANGED');}
      if(Date.now()-auto.sample.at<500)return result('auto-wait','STABILITY_WAIT');
      // Prepare only. A second native dispatch must still authorize this token.
      auto.phase='ready';auto.readyUntil=Date.now()+650;
      return result('auto-ready','READY');
    };
    function fresh(ticket) {
      return !!pending && pending.ticket === ticket && pending.generation===policyEpoch && pending.href === location.href &&
        Date.now() <= pending.until && __doterExact() && document.visibilityState === 'visible' &&
        pending.button === evaluate('target',0,null);
    }
    function command(key, action, arg, deadline) {
      if (key !== secret || !installed || typeof __doterExact !== 'function') return 'unavailable';
      if (['auto-arm','auto-stop','auto-check','auto-commit','auto-cancel'].includes(action)){
        const diagnostics=arg&&typeof arg==='object'&&arg.diagnostic===true;
        const status=autoCommand(action,diagnostics?arg.token:arg,deadline);
        return diagnostics?status+'|'+reason:status;
      }
      if (action === 'configure') {
        if (!__doterExact() || !Number.isFinite(deadline) || Date.now()>deadline || !arg ||
            typeof arg.enabled!=='boolean' || !Number.isSafeInteger(arg.generation) || arg.generation<policyEpoch)
          return 'unavailable';
        const nextEnabled=arg.enabled;
        if (enabled!==nextEnabled || policyEpoch!==arg.generation) invalidate();
        enabled=nextEnabled;policyEpoch=arg.generation;
        return 'armed';
      }
      if (action === 'invalidate') { invalidate(); return 'cleared'; }
      if (action === 'deny') {
        if (!pending || pending.ticket!==arg) return 'unavailable';
        invalidate();return 'cleared';
      }
      if (!enabled || typeof arg !== 'string' || !fresh(arg)) return 'unavailable';
      if (action === 'claim' && !pending.claimed && Number.isFinite(deadline) && Date.now()<=deadline) {
        pending.claimed = true; return 'claimed';
      }
      if (action !== 'resume' || !pending.claimed) return 'unavailable';
      const target = pending.button, expires = Math.min(pending.until,deadline);
      invalidate(); // Single-use even when the subsequent click fails.
      return evaluate('start',expires,target);
    }
    Object.defineProperty(window,slot,{value:command,configurable:false,writable:false,enumerable:false});
    // Route changes invalidate a pending gesture even if SPA navigation returns to
    // the same selected Dot; the native bridge independently binds to its route epoch.
    window.addEventListener('pagehide',()=>invalidate('PAGE_HIDE'),true);
    window.addEventListener('blur',event=>{if(event.target===window)invalidate('BLUR');},true);
    document.addEventListener('visibilitychange',()=>invalidate('VISIBILITY'),true);
    window.addEventListener('popstate',()=>invalidate('NAVIGATION'),true);
    window.addEventListener('hashchange',()=>invalidate('NAVIGATION'),true);
    if (window.navigation) window.navigation.addEventListener('navigate',()=>invalidate('NAVIGATION'));
    for(const event of ['beforeinput','input','paste','drop','pointerdown','compositionstart'])window.addEventListener(event,e=>{if(e.isTrusted||auto&&auto.sample)clearAuto('USER_INPUT');},true);
    window.addEventListener('keydown',e=>{if(e.isTrusted&&!['Control','Alt','Shift','Meta'].includes(e.key))clearAuto('USER_KEY');},true);
    window.addEventListener('click',event=>{
      if(event.isTrusted)clearAuto('USER_CLICK');
      if (!enabled || event.isTrusted !== true || !__doterExact()) return;
      if (!event.cancelable || event.defaultPrevented || event.button!==0) { invalidate(); return; }
      const target = evaluate('target',0,null);
      if (!(target instanceof Element) || !event.composedPath().includes(target)) {
        // If another user gesture occurs while a start is pending, let it pass
        // normally; don't replay an older microphone click after it.
        invalidate(); return;
      }
      // Only capture the exact safe idle button, and block duplicate clicks until
      // this pending native start is consumed or expires.
      event.preventDefault();
      event.stopImmediatePropagation();
      if (pending && fresh(pending.ticket)) return;
      try {
        const bytes=random(new Uint8Array(16));
        const ticket=Array.from(bytes,b=>b.toString(16).padStart(2,'0')).join('');
        pending={ticket,generation:policyEpoch,href:location.href,button:target,until:Date.now()+6000,claimed:false};
        post('doter:dictation:start:'+secret+':'+policyEpoch+':'+ticket);
      } catch (_) { invalidate(); }
    },true);
    installed=true;
    return 'armed';
  }
  if (entryAction === 'install') return install(__DOTER_DICTATION_SECRET__,__DOTER_DICTATION_SLOT__,__DOTER_DICTATION_ENABLED__,__DOTER_DICTATION_POLICY_EPOCH__);
  return evaluate(entryAction,entryDeadline,null);
})()
