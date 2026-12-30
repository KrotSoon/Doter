(() => {
  'use strict';

  if(!__doterExact())return false;
  // Read only exact call-control metadata in the main WebView. Never style, navigate, click, or read chat.
  // Explicit conflict labels may be visible on this exact Dot page. They
  // are not evidence of access to an independent desktop or browser session.
  const conflict=new Set(['Another call is active','Another call is already active','A call is already in progress','Call already in progress','You are already in a call','Another voice call is active','Другой звонок уже активен','Звонок уже идёт','Звонок уже идет','Вы уже в звонке','Уже идёт звонок','Уже идет звонок']);
  for(const e of document.querySelectorAll('[role="alert"],[role="status"],[role="alertdialog"],[role="dialog"]')){
    if(e.closest('[hidden],[inert],[aria-hidden="true"],article,[data-message-id],textarea,[contenteditable="true"],[role="textbox"]')||!e.getClientRects().length)continue;
    const values=[e.getAttribute('aria-label')||'',e.getAttribute('title')||''];
    if(e.childNodes.length===1&&e.firstChild.nodeType===3&&e.firstChild.nodeValue.length<=120)values.push(e.firstChild.nodeValue.trim());
    if(values.some(v=>conflict.has(v)))return 'conflict';
  }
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
