(() => {
  'use strict';

  const onDot=()=>__doterExact();
  if(!onDot())return {packed:false,reason:'route',canStart:false,activeCandidate:false};
  if(typeof window.__DoterVoicePack==='function'&&window.__DoterVoicePackVersion===4)return window.__DoterVoicePack();
  if(typeof window.__DoterVoiceDispose==='function')window.__DoterVoiceDispose();
  const regionLabels=new Set(['Call controls','Voice call controls','Управление звонком','Управление вызовом','Элементы управления звонком','Элементы управления вызовом','Управление голосовым вызовом','Управление голосовым звонком','Управление разговором']);
  const muteLabels=new Set(['Mute microphone','Unmute microphone','Mute mic','Unmute mic','Отключить микрофон','Включить микрофон','Выключить микрофон','Включить звук микрофона','Отключить звук микрофона','Приглушить микрофон','Выкл. микрофон','Вкл. микрофон']);
  const hangLabels=new Set(['Hang up','End call','Завершить звонок','Завершить вызов','Закончить звонок','Завершить разговор','Повесить трубку','Положить трубку','Отбой','Разъединить']);
  const dragLabels=new Set(['Move call controls','Переместить элементы управления звонком']);
  const startLabels=new Set(['Start call','Начать звонок']);
  const root=document.documentElement;
  const STYLE='doter-voice-context-style',MODE='data-doter-voice-only',CARD='data-doter-voice-card',PATH='data-doter-voice-path',DRAG='data-doter-voice-drag';
  let card=null,path=[],dragHandle=null,dragHandler=null,natural=null;
  const label=e=>e.getAttribute('aria-label')||'';
  const buttons=r=>[...r.querySelectorAll('button,[role="button"]')].filter(e=>!e.closest('[hidden]'));
  const structure=r=>!!r.querySelector('div.flex.flex-col.text-default.select-none');
  const composer=r=>!!r.querySelector('textarea,[contenteditable="true"],[role="textbox"]');
  const clearDrag=()=>{if(dragHandle){if(dragHandler)dragHandle.removeEventListener('pointerdown',dragHandler,true);if(dragHandle.isConnected)dragHandle.removeAttribute(DRAG);}dragHandle=null;dragHandler=null;};
  const clearMarks=()=>{clearDrag();natural=null;if(card?.isConnected)card.removeAttribute(CARD);for(const e of path)if(e.isConnected)e.removeAttribute(PATH);card=null;path=[];};
  const dispose=()=>{clearMarks();root.removeAttribute(MODE);document.getElementById(STYLE)?.remove();};
  const install=()=>{
    root.setAttribute(MODE,'');
    if(document.getElementById(STYLE))return;
    const style=document.createElement('style');style.id=STYLE;
    style.textContent=`
      html[${MODE}]{overflow:hidden!important;background:transparent!important;}
      html[${MODE}] body{visibility:hidden!important;pointer-events:none!important;overflow:hidden!important;margin:0!important;background:transparent!important;}
      html[${MODE}] [${PATH}]{overflow:visible!important;transform:none!important;filter:none!important;perspective:none!important;contain:none!important;will-change:auto!important;content-visibility:visible!important;}
      html[${MODE}] [${CARD}]{visibility:visible!important;pointer-events:auto!important;position:fixed!important;top:0!important;left:0!important;right:0!important;bottom:auto!important;width:auto!important;max-width:none!important;min-width:0!important;height:auto!important;max-height:none!important;margin:0!important;transform:none!important;box-sizing:border-box!important;z-index:2147483647!important;}
      html[${MODE}] [${DRAG}]{cursor:grab!important;pointer-events:auto!important;touch-action:none!important;}
    `;
    (document.head||root).append(style);
  };
  const enabledStart=()=>{
    const b=[...document.querySelectorAll('button,[role="button"]')].filter(e=>startLabels.has(label(e))&&!e.disabled&&e.getAttribute('aria-disabled')!=='true'&&e.getAttribute('aria-pressed')!=='true'&&e.getAttribute('aria-busy')!=='true'&&!e.closest('[hidden],[inert],[aria-hidden="true"],article,[data-message-id],[role="dialog"]')&&e.getClientRects().length&&getComputedStyle(e).display!=='none'&&e.style.visibility!=='hidden');
    return b.length===1;
  };
  // Only short accessibility/status labels outside chat messages or inside a
  // positively identified call region. Exact phrases are conservative UI
  // recognition, not a way to inspect another WebView/client's call.
  const conflictText=new Set(['Another call is active','Another call is already active','A call is already in progress','Call already in progress','You are already in a call','Another voice call is active','Другой звонок уже активен','Звонок уже идёт','Звонок уже идет','Вы уже в звонке','Уже идёт звонок','Уже идет звонок']);
  const errorText=new Set(['Could not start call','Failed to start call','Call failed','Unable to start call','Voice call failed','Не удалось начать звонок','Не удалось подключиться к звонку','Ошибка звонка']);
  const genericText=new Set(['Something went wrong','An error occurred','Что-то пошло не так','Произошла ошибка']);
  function failureStatus(){
    for(const node of document.querySelectorAll('[role="alert"],[role="status"],[role="alertdialog"],[role="dialog"]')){
      if(node.closest('[hidden],[inert],[aria-hidden="true"],article,[data-message-id],textarea,[contenteditable="true"],[role="textbox"]')||!node.getClientRects().length)continue;
      const region=node.closest('[role="region"][aria-label]');
      const scoped=!!region&&regionLabels.has(label(region))&&!composer(region);
      const values=[label(node),node.getAttribute('title')||''];
      // Only a short leaf alert, never container/chat transcript text.
      if(node.childNodes.length===1&&node.firstChild.nodeType===3&&node.firstChild.nodeValue.length<=120)values.push(node.firstChild.nodeValue.trim());
      if(values.some(v=>conflictText.has(v)))return 'conflict';
      if(values.some(v=>errorText.has(v)||(scoped||window.__DoterVoiceStartIssued===true)&&genericText.has(v)))return 'error';
    }
    return '';
  }
  function scan(){
    const candidates=[],matches=[];
    for(const r of document.querySelectorAll('[role="region"][aria-label]')){
      if(composer(r)||r.closest('[hidden]'))continue;
      const bs=buttons(r),ls=bs.map(label),knownRegion=regionLabels.has(label(r)),shape=structure(r);
      const mic=bs.filter(b=>muteLabels.has(label(b))&&['true','false'].includes(b.getAttribute('aria-pressed')));
      const hang=bs.filter(b=>hangLabels.has(label(b))&&b.getAttribute('aria-pressed')==null);
      const pressed=bs.filter(b=>['true','false'].includes(b.getAttribute('aria-pressed')));
      const drags=bs.filter(b=>dragLabels.has(label(b)));const actual=bs.filter(b=>!dragLabels.has(label(b)));
      // Static official Orbit call controls: a labelled region, inner flex-col/select-none,
      // with native microphone toggle and hang-up button. No generic container match.
      const exactPair=mic.length===1&&hang.length===1&&mic[0]!==hang[0]&&actual.length===2&&drags.length<=1;
      const permission=knownRegion&&shape&&!!r.querySelector('[role="alert"]');
      if(knownRegion||(shape&&(exactPair||pressed.length===1))){
        const rr=r.getBoundingClientRect();
        candidates.push({label:label(r),buttons:ls.slice(0,4),shape,role:'region',width:Math.round(rr.width),height:Math.round(rr.height)});
      }
      if(((knownRegion||shape)&&exactPair)||permission)matches.push({element:r,permission,drag:drags.length===1?drags[0]:null});
    }
    const activeCandidate=candidates.length>0,failure=failureStatus();
    return {matches,candidates,activeCandidate,failure,canStart:!failure&&!activeCandidate&&enabledStart()};
  }
  function pack(){
    if(!onDot()){dispose();return {packed:false,reason:'route',canStart:false,activeCandidate:false};}
    install();
    const d=scan();
    if(d.failure){clearMarks();return {packed:false,reason:d.failure,canStart:false,activeCandidate:d.activeCandidate,failure:d.failure};}
    if(d.matches.length!==1){
      clearMarks();
      return {packed:false,reason:d.matches.length?'ambiguous-call-card':'call-card-not-ready',canStart:d.canStart,activeCandidate:d.activeCandidate,candidates:d.candidates.slice(0,4)};
    }
    const match=d.matches[0],r=match.element;
    const nextPath=[];for(let e=r.parentElement;e&&e!==root&&e!==document.body;e=e.parentElement)nextPath.push(e);
    if(card!==r||!r.hasAttribute(CARD)||path.length!==nextPath.length||path.some((e,i)=>e!==nextPath[i])){
      clearMarks();
      const before=r.getBoundingClientRect(),cs=getComputedStyle(r);
      const measured=Number.parseFloat(cs.borderTopLeftRadius),radius=Number.isFinite(measured)?measured:16;
      natural={width:before.width>=220&&before.width<=440?before.width:300,height:before.height>=55&&before.height<=250?before.height:112,radius:Math.min(32,Math.max(0,radius)),background:cs.backgroundColor};
      card=r;card.setAttribute(CARD,'');
      for(const e of nextPath){e.setAttribute(PATH,'');path.push(e);}
    }
    if(dragHandle!==match.drag){
      clearDrag();dragHandle=match.drag;
      if(dragHandle){
        dragHandle.setAttribute(DRAG,'');
        dragHandler=e=>{
          if(!onDot()||!e.isTrusted||e.button!==0||e.isPrimary===false)return;
          e.preventDefault();e.stopImmediatePropagation();
          try{window.chrome?.webview?.postMessage('doter:voice-drag');}catch(_){}
        };
        dragHandle.addEventListener('pointerdown',dragHandler,true);
      }
    }
    const rr=r.getBoundingClientRect();
    return {packed:true,canStart:false,activeCandidate:true,permission:match.permission,x:Math.round(rr.x),y:Math.round(rr.y),width:Math.round(rr.width),height:Math.round(rr.height),naturalWidth:Math.round(natural?.width||300),naturalHeight:Math.round(natural?.height||112),radius:natural?.radius??16,background:natural?.background||null,viewportWidth:window.innerWidth,viewportHeight:window.innerHeight,dpr:window.devicePixelRatio||1,label:label(r),buttons:buttons(r).map(label).slice(0,4)};
  }
  window.__DoterVoicePackVersion=4;window.__DoterVoicePack=pack;window.__DoterVoiceDispose=dispose;
  return pack();
})()
