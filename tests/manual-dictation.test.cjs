// Real trusted pointer events in isolated headless Chromium; never connects to
// ChatGPT, Doter, Discord, a real account or any existing browser profile.
'use strict';
const {test}=require('node:test');
const assert=require('node:assert/strict');
const fs=require('node:fs');
const os=require('node:os');
const path=require('node:path');
const {spawn}=require('node:child_process');
const {pathToFileURL}=require('node:url');
const adapter=fs.readFileSync(path.join(__dirname,'../src/Core/dictation.js'),'utf8');
const browser=[
  process.env.DOTER_TEST_BROWSER,
  ...[process.env['ProgramFiles(x86)'],process.env.ProgramFiles].filter(Boolean).flatMap(dir=>[
    path.join(dir,'Microsoft/Edge/Application/msedge.exe'),path.join(dir,'Google/Chrome/Application/chrome.exe')
  ]),
  '/usr/bin/chromium','/usr/bin/chromium-browser','/usr/bin/google-chrome'
].find(p=>p&&fs.existsSync(p));
const delay=ms=>new Promise(r=>setTimeout(r,ms));
async function connect(url){
  const ws=new WebSocket(url),wait=new Map();let id=0;
  await new Promise((ok,no)=>{ws.addEventListener('open',ok,{once:true});ws.addEventListener('error',no,{once:true});});
  ws.addEventListener('message',ev=>{
    const v=JSON.parse(ev.data),p=wait.get(v.id);if(!p)return;
    wait.delete(v.id);clearTimeout(p.timer);v.error?p.no(new Error(JSON.stringify(v.error))):p.ok(v.result);
  });
  return {close:()=>ws.close(),send(method,params={},sessionId){
    return new Promise((ok,no)=>{
      const key=++id,timer=setTimeout(()=>{wait.delete(key);no(new Error('CDP timeout: '+method));},4000);
      wait.set(key,{ok,no,timer});ws.send(JSON.stringify({id:key,method,params,...(sessionId?{sessionId}:{})}));
    });
  }};
}
test('manual Dictate bridge accepts one actual idle click; all other controls stay independent',{timeout:60000},async t=>{
  assert.ok(browser,'Chrome/Edge required for an actual trusted browser event');
  const base=fs.realpathSync(os.tmpdir()),dir=fs.mkdtempSync(path.join(base,'doter-manual-dictation-test-'));
  let proc,cdp;
  try{
    const fixture=path.join(dir,'fixture.html'),profile=path.join(dir,'empty-profile');
    fs.writeFileSync(fixture,'<meta charset="utf-8"><style>button{margin:5px;padding:8px}</style><main><div id="fixture"></div></main>');
    proc=spawn(browser,['--headless','--disable-gpu','--disable-extensions','--no-first-run',
      '--disable-background-networking','--disable-component-update','--disable-sync','--no-default-browser-check',
      '--host-resolver-rules=MAP * ~NOTFOUND','--remote-debugging-address=127.0.0.1','--remote-debugging-port=0',
      '--user-data-dir='+profile,'about:blank'],{windowsHide:true,stdio:'ignore'});
    const portFile=path.join(profile,'DevToolsActivePort');
    for(let i=0;i<100&&!fs.existsSync(portFile)&&proc.exitCode===null;i++)await delay(60);
    assert.ok(fs.existsSync(portFile),'isolated browser did not expose CDP');
    const [port,endpoint]=fs.readFileSync(portFile,'utf8').trim().split(/\r?\n/);
    cdp=await connect('ws://127.0.0.1:'+port+endpoint);
    const target=await cdp.send('Target.createTarget',{url:'about:blank'});
    const {sessionId:sid}=await cdp.send('Target.attachToTarget',{targetId:target.targetId,flatten:true});
    const send=(method,params)=>cdp.send(method,params,sid);
    const evalJS=async expression=>{
      const r=await send('Runtime.evaluate',{expression,returnByValue:true,awaitPromise:true});
      if(r.exceptionDetails)throw new Error(r.exceptionDetails.exception?.description||r.exceptionDetails.text);
      return r.result.value;
    };
    const secret='a'.repeat(64),wrong='b'.repeat(64),slot='__doterManual_'+'c'.repeat(32);
    const init=adapter.replace('__DOTER_DICTATION_ACTION__',"'install'").replace('__DOTER_DICTATION_EXPIRES__','0')
      .replace('__DOTER_DICTATION_SECRET__',JSON.stringify(secret)).replace('__DOTER_DICTATION_SLOT__',JSON.stringify(slot)).replace('__DOTER_DICTATION_ENABLED__','true').replace('__DOTER_DICTATION_POLICY_EPOCH__','0');
    await send('Page.enable',{});
    await send('Page.addScriptToEvaluateOnNewDocument',{source:
      'window.testState={exact:true,messages:[],clicks:[]};window.chrome.webview={postMessage:s=>testState.messages.push(s)};'+
      'window.bridgeResult=(()=>{const __doterExact=()=>testState.exact;return '+init.trim()+';})();'});
    const navigate=async()=>{
      await send('Page.navigate',{url:pathToFileURL(fixture).href});
      for(let i=0;i<80;i++){
        try{if(await evalJS('!!document.querySelector("#fixture") && window.bridgeResult==="armed"'))return;}catch{}
        await delay(50);
      }throw new Error('test page/bridge failed to load');
    };
    await navigate();
    const button=(label,extra='')=>'<button type="button" aria-label="'+label+'" '+extra+'>'+label+'</button>';
    const mic=button('Dictate'),sendButton=button('Send'),call=button('Start Voice'),cancel=button('Cancel dictation'),stop=button('Stop dictation');
    const composer=body=>'<form data-chatgpt-composer>'+body+'</form>';
    let generation=0;
    const invoke=(action,key=secret,arg='',deadline=Date.now()+650)=>{
      if(action==='configure'&&typeof arg==='boolean')arg={enabled:arg,generation:++generation};
      return evalJS('window['+JSON.stringify(slot)+']('+[key,action,arg,deadline].map(v=>JSON.stringify(v)).join(',')+')');
    };
    async function markup(html){
      await evalJS('testState.exact=true;testState.messages=[];testState.clicks=[];document.querySelector("#fixture").innerHTML='+JSON.stringify(html)+
        ';for(const b of document.querySelectorAll("#fixture button")) b.addEventListener("click", e=>testState.clicks.push([b.getAttribute("aria-label"),e.isTrusted]));true');
      await invoke('configure',secret,true);
      await invoke('invalidate');
    }
    const clicks=()=>evalJS('testState.clicks');
    const messages=()=>evalJS('testState.messages');
    const ticket=async()=>{
      const msg=await messages();assert.equal(msg.length,1);assert.match(msg[0],new RegExp('^doter:dictation:start:'+secret+':[0-9]+:[a-f0-9]{32}$'));
      return msg[0].split(':').pop();
    };
    async function click(label,modifiers=0){
      const xy=await evalJS('(()=>{const b=[...document.querySelectorAll("#fixture button")].find(b=>b.getAttribute("aria-label")==='+JSON.stringify(label)+');const r=b.getBoundingClientRect();return {x:r.x+r.width/2,y:r.y+r.height/2};})()');
      for(const type of ['mousePressed','mouseReleased'])await send('Input.dispatchMouseEvent',{type,...xy,button:'left',clickCount:1,modifiers});
    }
    await t.test('trusted click blocked until proven claim/resume, one click only',async()=>{
      await markup(composer(mic+sendButton+call));
      await click('Dictate');assert.deepEqual(await clicks(),[]);
      const id=await ticket();
      assert.equal(await invoke('claim',wrong,id),'unavailable');
      assert.equal(await invoke('claim',secret,'0'.repeat(32)),'unavailable');
      assert.equal(await invoke('resume',secret,id),'unavailable');
      assert.equal(await invoke('claim',secret,id),'claimed');
      assert.equal(await invoke('claim',secret,id),'unavailable');
      assert.equal(await invoke('resume',secret,id),'started');
      assert.deepEqual(await clicks(),[['Dictate',false]]);
      assert.equal(await invoke('resume',secret,id),'unavailable');
      assert.equal((await messages()).length,1);
    });
    await t.test('250 ms post-claim settling preserves one manual click with a fresh resume deadline',async()=>{
      await markup(composer(mic));await click('Dictate');const id=await ticket();
      assert.equal(await invoke('claim',secret,id),'claimed');
      await new Promise(resolve=>setTimeout(resolve,250));
      assert.deepEqual(await clicks(),[]);
      assert.equal(await invoke('resume',secret,id),'started');
      assert.deepEqual(await clicks(),[['Dictate',false]]);
      assert.equal(await invoke('resume',secret,id),'unavailable');
    });
    await t.test('opt-in auto-send requires empty editor, second stop, processing and stable draft; one send',async()=>{
      const key='1'.repeat(32),arm=()=>invoke('auto-arm',secret,key),stopAuto=()=>invoke('auto-stop',secret,key),poll=()=>invoke('auto-check',secret,key);
      const send=button('Send','data-testid="send-button"');
      const idle=text=>composer('<textarea aria-label="Message">'+text+'</textarea>'+mic+send);
      const recording=composer(cancel+stop+send);
      const processing=composer(button('Cancel transcription')+button('Finishing dictation','disabled')+button('Show live transcription','disabled')+send);
      const swap=async html=>evalJS('document.querySelector("#fixture").innerHTML='+JSON.stringify(html)+';for(const b of document.querySelectorAll("#fixture button")) b.addEventListener("click", e=>testState.clicks.push([b.getAttribute("aria-label"),e.isTrusted]));true');
      await markup(idle(''));await evalJS('Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>true});true');
      assert.equal(await arm(),'armed');await swap(recording);assert.equal(await stopAuto(),'stopped');
      await swap(processing);assert.equal(await poll(),'transcribing');await swap(idle('new synthetic text'));
      assert.equal(await poll(),'auto-wait');await new Promise(r=>setTimeout(r,550));
      assert.equal(await poll(),'auto-ready');assert.deepEqual(await clicks(),[['Stop dictation',false]]);
      assert.equal(await invoke('auto-commit',secret,key),'idle');assert.deepEqual(await clicks(),[['Stop dictation',false],['Send',false]]);
      await invoke('auto-commit',secret,key);await poll();assert.equal((await clicks()).filter(c=>c[0]==='Send').length,1);
      await markup(idle('existing draft'));assert.equal(await arm(),'unavailable');
      await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('should stay'));await poll();
      assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(idle('unproven'));
      assert.equal(await poll(),'idle');assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('initial'));
      assert.equal(await poll(),'auto-wait');await evalJS('document.querySelector("textarea").value="changed"');await poll();
      assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle(''));
      assert.equal(await poll(),'idle');assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('typed'));
      assert.equal(await poll(),'auto-wait');await click('Dictate');await poll();assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('route changed'));
      assert.equal(await poll(),'auto-wait');await evalJS('testState.exact=false');await poll();await evalJS('testState.exact=true');await poll();
      assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('late'));
      assert.equal(await poll(),'auto-wait');await invoke('auto-check',secret,key,Date.now()-1);await poll();
      assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('disabled'));
      await evalJS('document.querySelector("[data-testid=send-button]").disabled=true');await poll();
      assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      async function ready(){
        await markup(idle(''));assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(idle('pending'));
        assert.equal(await poll(),'auto-wait');await new Promise(r=>setTimeout(r,550));assert.equal(await poll(),'auto-ready');
        assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      }
      for(const action of ['cancel','blur','nav','change','expired']){
        await ready();
        if(action==='cancel')await invoke('auto-cancel',secret,key);
        if(action==='blur')await evalJS('window.dispatchEvent(new Event("blur"))');
        if(action==='nav'){await evalJS('history.pushState(null,"","#auto-test")');await delay(60);await evalJS('history.back()');await delay(60);}
        if(action==='change')await evalJS('const e=document.querySelector("textarea");e.appendChild(document.createTextNode("temporary"));e.lastChild.remove();true');
        await invoke('auto-commit',secret,key,action==='expired'?Date.now()-1:Date.now()+650);
        assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0,action);
      }
      await ready();await invoke('auto-commit',secret,'2'.repeat(32));assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      await invoke('auto-cancel',secret,key);await invoke('auto-commit',secret,key);assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
    });
    await t.test('diagnostic reason codes contain only fixed state and cause, never editor text',async()=>{
      const arg={diagnostic:true,token:'3'.repeat(32)};
      const idle=text=>composer('<textarea aria-label="Message">'+text+'</textarea>'+mic+button('Send','data-testid="send-button"'));
      await markup(idle('synthetic private draft'));
      await evalJS('Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>true});true');
      assert.equal(await invoke('auto-arm',secret,arg),'unavailable|DRAFT_NOT_EMPTY');
      await markup(composer('<textarea aria-label="Message"></textarea>'+mic+sendButton));
      assert.equal(await invoke('auto-arm',secret,arg),'armed|ARMED'); // no test id needed at initial baseline
      await markup(idle(''));await evalJS('Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>false});true');
      assert.equal(await invoke('auto-arm',secret,arg),'idle|FOCUS');
      await evalJS('Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>true});true');
      assert.equal(await invoke('auto-arm',secret,arg),'armed|ARMED');
      await evalJS('window.dispatchEvent(new Event("blur"))');
      assert.equal(await invoke('auto-check',secret,arg),'idle|BLUR');
      assert.deepEqual(await clicks(),[]);
    });
    await t.test('blank initial composer may omit Send; final Send requires positive button identity',async()=>{
      const key='4'.repeat(32),arm=()=>invoke('auto-arm',secret,key),stopAuto=()=>invoke('auto-stop',secret,key),poll=()=>invoke('auto-check',secret,key);
      const swap=async html=>evalJS('document.querySelector("#fixture").innerHTML='+JSON.stringify(html)+';for(const b of document.querySelectorAll("#fixture button")) b.addEventListener("click", e=>testState.clicks.push([b.getAttribute("aria-label"),e.isTrusted]));true');
      const recording=composer(cancel+stop+sendButton);
      const processing=composer(button('Cancel transcription')+button('Finishing dictation','disabled')+button('Show live transcription','disabled')+sendButton);
      const empty=composer('<textarea aria-label="Message"></textarea>'+mic);
      const populated=control=>composer('<textarea aria-label="Message">new text</textarea>'+mic+control);
      for(const control of [sendButton,button('Send','data-testid="send-button"')]){
        await markup(empty);assert.equal(await arm(),'armed');await swap(recording);assert.equal(await stopAuto(),'stopped');
        await swap(processing);assert.equal(await poll(),'transcribing');await swap(populated(control));assert.equal(await poll(),'auto-wait');
        await new Promise(r=>setTimeout(r,550));assert.equal(await poll(),'auto-ready');
        assert.equal(await invoke('auto-commit',secret,key),'idle');assert.deepEqual(await clicks(),[['Stop dictation',false],['Send',false]]);
      }
      for(const control of [button('Send','data-testid="other-send"'),'<div role="button" aria-label="Send">Send</div>',button('Send','formaction="/other"'),button('Send','title="Delete"'),button('Send','id="voice-action"'),'<button type="button" title="Send">Send</button>',sendButton+sendButton]){
        await markup(empty);assert.equal(await arm(),'armed');await swap(recording);await stopAuto();await swap(processing);await poll();await swap(populated(control));await poll();
        await invoke('auto-commit',secret,key);assert.equal((await clicks()).filter(c=>c[0]==='Send').length,0);
      }
    });
    await t.test('first-run sync sends exact approved request once, otherwise preserves draft',async()=>{
      const syncScript=fs.readFileSync(path.join(__dirname,'../src/Core/pet-sync.js'),'utf8');
      let n=0,slot;const req='Synthetic explicitly approved pet sync request.';
      const run=async(action,request=req)=>evalJS('(()=>{const __doterExact=()=>testState.exact;return '+syncScript.replace('__DOTER_SYNC_ACTION__',JSON.stringify(action)).replace('__DOTER_SYNC_SLOT__',JSON.stringify(slot)).replace('__DOTER_SYNC_REQUEST__',JSON.stringify(request)).replace('__DOTER_SYNC_DEADLINE__',String(Date.now()+1200))+';})()');
      const setup=async(text='',send=button('Send','data-testid="send-button"'))=>{
        slot='__doterPetSync_'+(++n).toString(16).padStart(32,'0');
        await markup(composer('<textarea aria-label="Message">'+text+'</textarea>'+mic+send));
        await evalJS('Object.defineProperty(document,"hasFocus",{configurable:true,value:()=>true});true');
      };
      await setup();assert.equal(await run('prepare'),'prepared');assert.deepEqual(await clicks(),[]);
      assert.equal(await evalJS('document.querySelector("textarea").value'),req);
      assert.equal(await run('commit'),'sent');assert.equal(await run('commit'),'unavailable');assert.deepEqual(await clicks(),[['Send',false]]);
      await setup();await markup(composer('<div role="textbox" aria-label="Message" contenteditable="true"></div>'+mic+button('Send','data-testid="send-button"')));
      slot='__doterPetSync_'+(++n).toString(16).padStart(32,'0');assert.equal(await run('prepare'),'prepared');assert.equal(await run('commit'),'sent');assert.deepEqual(await clicks(),[['Send',false]]);
      await setup('already written');assert.equal(await run('prepare'),'draft-present');assert.equal(await evalJS('document.querySelector("textarea").value'),'already written');assert.deepEqual(await clicks(),[]);
      await setup();await evalJS('testState.exact=false');assert.equal(await run('prepare'),'unavailable');assert.equal(await evalJS('document.querySelector("textarea").value'),'');
      for(const fail of ['route','changed','blur','disabled','ambiguous','attachment','second-editor']){
        await setup('',fail==='ambiguous'?sendButton+sendButton:button('Send','data-testid="send-button"'));
        assert.equal(await run('prepare'),'prepared');
        if(fail==='route')await evalJS('history.pushState(null,"","#pet-sync-other");testState.exact=false');
        if(fail==='changed')await evalJS('document.querySelector("textarea").value="different"');
        if(fail==='blur')await evalJS('window.dispatchEvent(new Event("blur"))');
        if(fail==='disabled')await evalJS('document.querySelector("[data-testid=send-button]").disabled=true');
        if(fail==='attachment')await evalJS('const a=document.createElement("div");a.dataset.testid="attachment";document.querySelector("form").append(a);true');
        if(fail==='second-editor')await evalJS('(()=>{const a=document.createElement("textarea");a.setAttribute("aria-label","Message");document.querySelector("form").append(a);return true})()');
        assert.equal(await run('commit'),'unavailable',fail);assert.deepEqual(await clicks(),[]);
        if(fail==='route'){await evalJS('history.back();testState.exact=true');await delay(60);}
      }
    });
    await t.test('voice idle, pending, active, conflict and generic errors do not replay start',async t2=>{
      const files={'probe':'voice-probe.js','pack':'voice-context-v24.js','start':'voice-start-v22.js','end':'voice-end-v23.js'};
      const runVoice=async(name)=>{const source=fs.readFileSync(path.join(__dirname,'../src/Core',files[name]),'utf8').replace('__DOTER_VOICE_START_DEADLINE__',String(Date.now()+650)).replace('__DOTER_VOICE_END_DEADLINE__',String(Date.now()+650));return evalJS('(()=>{const __doterExact=()=>testState.exact;return '+source+';})()');};
      const resetVoice=async html=>{await evalJS('if(window.__DoterVoiceDispose)window.__DoterVoiceDispose();delete window.__DoterVoicePack;delete window.__DoterVoicePackVersion;delete window.__DoterVoiceStartIssued;delete window.__DoterVoiceStartHref;true');await markup(html);};
      t2.after(async()=>{await resetVoice('');});
      const startCall=button('Start call'),region=body=>'<div role="region" aria-label="Call controls">'+body+'</div>';
      await resetVoice(startCall);assert.equal(await runVoice('probe'),false);assert.equal((await runVoice('pack')).canStart,true);
      assert.equal(await runVoice('start'),true);assert.equal(await runVoice('start'),false);assert.deepEqual(await clicks(),[['Start call',false]]);
      await resetVoice(region('')+startCall);assert.equal(await runVoice('probe'),true);assert.equal((await runVoice('pack')).activeCandidate,true);assert.equal(await runVoice('start'),'conflict');assert.deepEqual(await clicks(),[]);
      await resetVoice(region(button('Mute microphone','aria-pressed="false"')+button('End call'))+startCall);
      assert.equal((await runVoice('pack')).packed,true);assert.equal(await runVoice('start'),'conflict');assert.deepEqual(await clicks(),[]);
      await resetVoice('<div role="alert">Another call is active</div>'+startCall);
      assert.equal(await runVoice('probe'),'conflict');assert.equal((await runVoice('pack')).failure,'conflict');assert.equal(await runVoice('start'),'conflict');assert.deepEqual(await clicks(),[]);
      await resetVoice(region('<div role="alert">Something went wrong</div>')+startCall);
      assert.equal((await runVoice('pack')).failure,'error');assert.equal(await runVoice('start'),'error');assert.deepEqual(await clicks(),[]);
      await resetVoice(startCall);await runVoice('pack');assert.equal(await runVoice('start'),true);
      await evalJS('document.querySelector("#fixture").insertAdjacentHTML("beforeend","<div role=alert>Something went wrong</div>");true');
      assert.equal((await runVoice('pack')).failure,'error');assert.equal(await runVoice('start'),'error');assert.equal((await clicks()).filter(c=>c[0]==='Start call').length,1);
      await resetVoice(startCall);await runVoice('pack');assert.equal(await runVoice('start'),true);
      await evalJS('document.querySelector("#fixture").innerHTML='+JSON.stringify(region(button('Mute microphone','aria-pressed="false"')+button('End call')))+';for(const b of document.querySelectorAll("#fixture button")) b.addEventListener("click", e=>testState.clicks.push([b.getAttribute("aria-label"),e.isTrusted]));true');
      assert.equal(await runVoice('end'),true);assert.equal(await runVoice('end'),false);assert.equal((await clicks()).filter(c=>c[0]==='End call').length,1);
      await resetVoice(region(button('Mute microphone','aria-pressed="false"')+button('End call')));assert.equal(await runVoice('end'),false);assert.deepEqual(await clicks(),[]);
      await resetVoice(startCall);await runVoice('pack');assert.equal(await runVoice('start'),true);
      await evalJS('history.pushState(null,"","#voice-other");true');await delay(60);
      await evalJS('history.back();true');await delay(60);
      await evalJS('document.querySelector("#fixture").innerHTML='+JSON.stringify(region(button('Mute microphone','aria-pressed="false"')+button('End call')))+';true');
      assert.equal(await runVoice('end'),false);assert.equal((await clicks()).filter(c=>c[0]==='End call').length,0);
      await resetVoice('<article><div role="alert">Another call is active</div></article>'+startCall);
      assert.equal(await runVoice('probe'),false);assert.equal((await runVoice('pack')).canStart,true);
      await resetVoice(button('Start call','style="display:none"'));assert.equal((await runVoice('pack')).canStart,false);assert.equal(await runVoice('start'),false);
      await resetVoice(button('Start call','aria-hidden="true"'));assert.equal((await runVoice('pack')).canStart,false);assert.equal(await runVoice('start'),false);
      await resetVoice('');assert.equal((await runVoice('pack')).canStart,false);assert.equal(await runVoice('start'),false);
      await resetVoice(startCall);await runVoice('pack');await evalJS('testState.exact=false');assert.equal(await runVoice('start'),false);assert.deepEqual(await clicks(),[]);
      await resetVoice('');await evalJS('if(window.__DoterVoiceDispose)window.__DoterVoiceDispose();true');
    });
    await t.test('duplicate trusted mic clicks share the pending gesture',async()=>{
      await markup(composer(mic));await click('Dictate');await click('Dictate');
      const id=await ticket();assert.deepEqual(await clicks(),[]);
      assert.equal(await invoke('claim',secret,id),'claimed');
      assert.equal(await invoke('resume',secret,id),'started');
      assert.equal((await clicks()).length,1);
    });
    await t.test('trusted actual Dot microphone, including modified click, uses same capture gate',async()=>{
      await markup('<section><div contenteditable="true" role="textbox" aria-label="Message"></div>'+button('Диктовать','data-testid="dictate-button"')+sendButton+'</section>');
      await click('Диктовать',2);
      const id=await ticket();assert.deepEqual(await clicks(),[]);
      assert.equal(await invoke('claim',secret,id),'claimed');
      assert.equal(await invoke('resume',secret,id),'started');assert.deepEqual(await clicks(),[['Диктовать',false]]);
    });
    await t.test('native deny is same-ticket only and immediately allows retry',async()=>{
      await markup(composer(mic));await click('Dictate');let id=await ticket();
      assert.equal(await invoke('deny',wrong,id),'unavailable');
      assert.equal(await invoke('deny',secret,'0'.repeat(32)),'unavailable');
      assert.equal(await invoke('deny',secret,id),'cleared');
      assert.equal(await invoke('claim',secret,id),'unavailable');
      await evalJS('testState.messages=[]');await click('Dictate');const next=await ticket();
      assert.notEqual(next,id);
      assert.equal(await invoke('claim',secret,next,Date.now()-1),'unavailable');
      assert.equal(await invoke('claim',secret,next),'claimed');
      assert.equal(await invoke('resume',secret,next),'started');assert.equal((await clicks()).length,1);
    });
    await t.test('synthetic adapter and disabled preferences leave native button behavior unchanged',async()=>{
      await markup(composer(mic));
      await evalJS('document.querySelector("#fixture button").click()');
      assert.deepEqual(await messages(),[]);assert.deepEqual(await clicks(),[['Dictate',false]]);
      await invoke('configure',secret,false);
      await click('Dictate');assert.deepEqual(await messages(),[]);assert.deepEqual(await clicks(),[['Dictate',false],['Dictate',true]]);
    });
    await t.test('stale or expired settings command cannot re-arm a disabled listener',async()=>{
      await markup(composer(mic));
      const prior=generation;assert.equal(await invoke('configure',secret,false),'armed');
      assert.equal(await invoke('configure',secret,{enabled:true,generation:prior}),'unavailable');
      assert.equal(await invoke('configure',secret,{enabled:true,generation:generation+1},Date.now()-1),'unavailable');
      await click('Dictate');assert.deepEqual(await messages(),[]);assert.deepEqual(await clicks(),[['Dictate',true]]);
    });
    await t.test('Send/Call/Cancel/Stop are never suppressed, even with pending start',async()=>{
      await markup(composer(mic+sendButton+call));await click('Dictate');const id=await ticket();
      await click('Send');await click('Start Voice');
      assert.deepEqual(await clicks(),[['Send',true],['Start Voice',true]]);
      assert.equal(await invoke('claim',secret,id),'unavailable');
      await markup(composer(cancel+stop+sendButton));await click('Cancel dictation');await click('Stop dictation');await click('Send');
      assert.deepEqual(await messages(),[]);assert.deepEqual(await clicks(),[['Cancel dictation',true],['Stop dictation',true],['Send',true]]);
    });
    await t.test('changed DOM cannot replay an old trusted click as a new microphone',async()=>{
      await markup(composer(mic));await click('Dictate');const id=await ticket();
      assert.equal(await invoke('claim',secret,id),'claimed');
      await evalJS('document.querySelector("#fixture").innerHTML='+JSON.stringify(composer(mic)));
      assert.equal(await invoke('resume',secret,id),'unavailable');
      assert.deepEqual(await clicks(),[]);
    });
    await t.test('route change, ambiguity, contradictory metadata and expiry refuse native replay',async()=>{
      await markup(composer(mic));await click('Dictate');let id=await ticket();
      await evalJS('testState.exact=false');assert.equal(await invoke('claim',secret,id),'unavailable');
      await markup(composer(mic)+composer(mic));await click('Dictate');assert.deepEqual(await messages(),[]);
      await markup(composer(button('Dictate','data-testid="send-button"')));await click('Dictate');assert.deepEqual(await messages(),[]);
      await markup(composer(mic));await click('Dictate');id=await ticket();assert.equal(await invoke('claim',secret,id),'claimed');
      assert.equal(await invoke('resume',secret,id,Date.now()-1),'unavailable');
      assert.equal(await invoke('resume',secret,id),'unavailable');assert.deepEqual(await clicks(),[]);
    });
    await t.test('host interaction generation invalidates a previously delayed click even when setting stays ON',async()=>{
      await markup(composer(mic));await click('Dictate');const id=await ticket();
      const received=(await messages())[0].split(':');assert.equal(Number(received.at(-2)),generation);
      assert.equal(await invoke('configure',secret,true),'armed');
      assert.equal(await invoke('claim',secret,id),'unavailable');
      await evalJS('testState.messages=[]');await click('Dictate');const next=await ticket();
      assert.equal(await invoke('claim',secret,next),'claimed');
      await evalJS('window.dispatchEvent(new Event("blur"))');
      assert.equal(await invoke('resume',secret,next),'unavailable');
    });
    await t.test('same-document navigation invalidates a prior click after route returns',async()=>{
      await markup(composer(mic));await click('Dictate');const id=await ticket();
      await evalJS('location.hash="different";');await delay(60);
      await evalJS('location.hash="";');await delay(60);
      assert.equal(await invoke('claim',secret,id),'unavailable');
    });
    await t.test('document lifecycle invalidates previously claimed gesture',async()=>{
      await markup(composer(mic));await click('Dictate');const id=await ticket();assert.equal(await invoke('claim',secret,id),'claimed');
      await send('Page.reload',{ignoreCache:true});
      for(let i=0;i<50;i++){if(await evalJS('window.bridgeResult==="armed" && testState.messages.length===0'))break;await delay(50);}
      assert.equal(await invoke('resume',secret,id),'unavailable');
    });
    await cdp.send('Browser.close').catch(()=>{});
  }finally{
    if(cdp)cdp.close();
    if(proc&&proc.exitCode===null){proc.kill();for(let i=0;i<40&&proc.exitCode===null;i++)await delay(30);}
    if(path.dirname(dir)===base&&/^doter-manual-dictation-test-[A-Za-z0-9]+$/.test(path.basename(dir)))
      fs.rmSync(dir,{recursive:true,force:true,maxRetries:12,retryDelay:100});
  }
});