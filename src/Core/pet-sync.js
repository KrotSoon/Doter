(() => {
 'use strict';
 // One explicit first-run confirmation, no background polling or retry.
 const action=__DOTER_SYNC_ACTION__,slot=__DOTER_SYNC_SLOT__,request=__DOTER_SYNC_REQUEST__,deadline=__DOTER_SYNC_DEADLINE__;
 const safe=()=>typeof __doterExact==='function'&&__doterExact()&&document.visibilityState==='visible'&&document.hasFocus()&&Date.now()<=deadline&&![...document.querySelectorAll('dialog[open],[aria-modal="true"]')].some(e=>e.getClientRects().length);
 try{
  if(!safe()||typeof slot!=='string'||!/^__doterPetSync_[a-f0-9]{32}$/.test(slot)||typeof request!=='string'||request.length<20||request.length>3000)return 'unavailable';
  if(action==='commit'){const f=window[slot];return typeof f==='function'?f(request,deadline):'unavailable';}
  if(action!=='prepare'||slot in window)return 'unavailable';
  const structural='article,[data-message-id],dialog,[role="dialog"],[role="alertdialog"],nav,aside';
  const excluded=structural+',[hidden],[inert],[aria-hidden="true"]';
  const visible=e=>e&&e.isConnected&&!e.closest(excluded)&&e.getClientRects().length&&getComputedStyle(e).visibility==='visible';
  const labels=['Message','Сообщение'],sendNames=['Send','Send prompt','Send message','Отправить','Отправить сообщение'];
  const dictateNames=['Dictate','Dictate button','Start dictation','Диктовка','Диктовать','Начать диктовку'];
  const fieldSelector='textarea,[contenteditable="true"],[role="textbox"],#prompt-textarea,[data-testid="prompt-textarea"]';
  const exactField=e=>e.id==='prompt-textarea'||e.getAttribute('data-testid')==='prompt-textarea'||['aria-label','placeholder','data-placeholder','aria-placeholder','title'].some(a=>labels.includes(e.getAttribute(a)));
  const findEditors=()=>{const fields=[...document.querySelectorAll(fieldSelector)].filter(e=>visible(e)&&exactField(e)&&!e.matches(':disabled,[readonly],[aria-readonly="true"]'));return fields.filter(e=>!fields.some(o=>o!==e&&e.contains(o)));};
  const editors=findEditors();
  if(editors.length!==1)return 'unavailable';
  const editor=editors[0];
  if(editor.tagName!=='TEXTAREA'&&editor.getAttribute('contenteditable')!=='true')return 'unavailable';
  const controls=e=>[...e.querySelectorAll('button')].filter(visible);
  const marker=e=>e.matches('form[data-chatgpt-composer],[data-testid="composer"],[data-type="unified-composer"]');
  const label=b=>b.getAttribute('aria-label')||b.getAttribute('title')||b.textContent.trim();
  const marked=e=>marker(e)||controls(e).filter(b=>dictateNames.includes(label(b))||sendNames.includes(label(b))).length>0;
  let scope=editor.parentElement;
  for(let n=0;scope&&n<9&&!marked(scope);n++,scope=scope.parentElement){if(scope.matches('html,body,main,[role="main"]'))return 'unavailable';}
  const cleanScope=()=>scope&&scope.isConnected&&!scope.matches('html,body,main,[role="main"]')&&marked(scope)&&!scope.querySelector(structural)&&!scope.querySelector('[data-testid*="attachment"],[data-testid*="upload"],[role="alert"],[contenteditable="false"],img,video,audio');
  if(!cleanScope())return 'unavailable';
  const read=()=>editor.tagName==='TEXTAREA'?editor.value:editor.textContent;
  if(read().trim()!=='')return 'draft-present';
  const href=location.href,expires=Date.now()+2500;
  editor.focus();
  if(!safe()||!editor.isConnected||read().trim()!=='')return 'unavailable';
  // Insert the exact user-previewed text; never Enter or submit on prepare.
  if(editor.tagName==='TEXTAREA'){
   const setter=Object.getOwnPropertyDescriptor(HTMLTextAreaElement.prototype,'value').set;setter.call(editor,request);
   editor.dispatchEvent(new InputEvent('input',{bubbles:true,inputType:'insertText',data:request}));
  }else if(!document.execCommand('insertText',false,request))return 'unavailable';
  if(read()!==request)return 'unavailable';
  let active=true;
  const invalidate=()=>{active=false;cleanup();};
  const events=['pointerdown','keydown','beforeinput','input','paste','drop','pagehide','popstate','hashchange','blur'];
  const cleanup=()=>{for(const e of events)window.removeEventListener(e,invalidate,true);document.removeEventListener('visibilitychange',invalidate,true);if(window.navigation)window.navigation.removeEventListener('navigate',invalidate);try{delete window[slot];}catch{}};
  for(const e of events)window.addEventListener(e,invalidate,true);
  document.addEventListener('visibilitychange',invalidate,true);
  if(window.navigation)window.navigation.addEventListener('navigate',invalidate);
  Object.defineProperty(window,slot,{configurable:true,value:(expected,commitDeadline)=>{
   const valid=active&&expected===request&&Date.now()<=expires&&Date.now()<=commitDeadline&&safe()&&location.href===href&&visible(editor)&&cleanScope()&&scope.contains(editor)&&findEditors().length===1&&findEditors()[0]===editor&&read()===request;
   active=false;cleanup(); // consume before any possible Send
   if(!valid)return 'unavailable';
   const send=controls(scope).filter(b=>sendNames.includes(label(b)));
   if(send.length!==1)return 'unavailable';
   const b=send[0],id=b.getAttribute('data-testid')||'';
   const meta=[b.getAttribute('aria-label'),b.getAttribute('title'),b.textContent.trim()].filter(Boolean);
   if(b.matches(':disabled')||b.closest('[aria-disabled="true"],[aria-busy="true"]')||b.hasAttribute('formaction')||b.hasAttribute('formtarget')||b.hasAttribute('formmethod')||!['button','submit'].includes(b.type)||
      id&&id!=='send-button'||!id&&!sendNames.includes(b.getAttribute('aria-label'))||meta.some(v=>!sendNames.includes(v)&&!/^[^\p{L}\p{N}]+$/u.test(v))||
      /voice|live|call|generation|dictat|cancel|stop/i.test(b.id))return 'unavailable';
   if(!safe()||!visible(b)||read()!==request)return 'unavailable';
   b.click();return 'sent';
  }});
  setTimeout(invalidate,2500);
  return 'prepared';
 }catch{return 'unavailable';}
})()
