(() => {
 'use strict';

 const deadline=__DOTER_VOICE_END_DEADLINE__;
 if(!__doterExact()||Date.now()>deadline||window.__DoterVoiceStartIssued!==true||window.__DoterVoiceStartHref!==location.href)return false;
 // Invoked ONLY by explicit user click on the native fallback End Call button.
 const regionLabels=new Set(['Call controls','Voice call controls','Управление звонком','Управление вызовом','Элементы управления звонком','Элементы управления вызовом','Управление голосовым вызовом','Управление голосовым звонком','Управление разговором']);
 const hangLabels=new Set(['Hang up','End call','Завершить звонок','Завершить вызов','Закончить звонок','Завершить разговор','Повесить трубку','Положить трубку','Отбой','Разъединить']);
 const targets=new Set();
 for(const r of document.querySelectorAll('[role="region"][aria-label]')){
  if(r.closest('[hidden]')||r.querySelector('textarea,[contenteditable="true"],[role="textbox"]'))continue;
  if(!regionLabels.has(r.getAttribute('aria-label'))&&!r.querySelector('div.flex.flex-col.text-default.select-none'))continue;
  for(const b of r.querySelectorAll('button,[role="button"]'))if(hangLabels.has(b.getAttribute('aria-label'))&&!b.disabled&&b.getAttribute('aria-disabled')!=='true'&&!b.closest('[hidden]'))targets.add(b);
 }
 if(targets.size!==1)return false;
 if(!__doterExact()||Date.now()>deadline||window.__DoterVoiceStartHref!==location.href)return false;
 window.__DoterVoiceStartHref=null;[...targets][0].click();return true;
})()
