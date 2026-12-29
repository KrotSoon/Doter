(() => {
  'use strict';

  if(!__doterExact())return false;
  // Read only exact call-control metadata in the main WebView. Never style, navigate, click, or read chat.
  for(const r of document.querySelectorAll('[role="region"][aria-label]')){
    if(r.closest('[hidden]')||r.querySelector('textarea,[contenteditable="true"],[role="textbox"]'))continue;
    const known=['Call controls','Voice call controls','Управление звонком','Управление вызовом','Элементы управления звонком','Элементы управления вызовом','Управление голосовым вызовом','Управление голосовым звонком','Управление разговором'].includes(r.getAttribute('aria-label'));
    const shape=!!r.querySelector('div.flex.flex-col.text-default.select-none');
    const bs=[...r.querySelectorAll('button,[role="button"]')].filter(e=>!e.closest('[hidden]'));
    const pressed=bs.filter(e=>['true','false'].includes(e.getAttribute('aria-pressed')));
    if(known||shape&&bs.length===2&&pressed.length===1)return true;
  }
  return false;
})()
