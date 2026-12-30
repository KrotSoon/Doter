(() => {
  'use strict';

  const deadline=__DOTER_VOICE_START_DEADLINE__;
  if(!__doterExact()||Date.now()>deadline)return false;
  // A voice user action is allowed once, only after the call-only probe proved idle.
  if(typeof window.__DoterVoicePack!=='function')return false;
  const state=window.__DoterVoicePack();
  if(state&&state.failure)return state.failure;
  if(state&&(state.packed||state.activeCandidate))return 'conflict';
  if(!state||!state.canStart||window.__DoterVoiceStartIssued)return false;
  const b=[...document.querySelectorAll('button,[role="button"]')].filter(e=>['Начать звонок','Start call'].includes(e.getAttribute('aria-label'))&&!e.disabled&&e.getAttribute('aria-disabled')!=='true'&&e.getAttribute('aria-pressed')!=='true'&&e.getAttribute('aria-busy')!=='true'&&!e.closest('[hidden],[inert],[aria-hidden="true"],article,[data-message-id],[role="dialog"]')&&e.getClientRects().length&&getComputedStyle(e).display!=='none'&&e.style.visibility!=='hidden');
  if(b.length!==1)return false;
  if(!__doterExact()||Date.now()>deadline)return false;
  window.__DoterVoiceStartIssued=true;window.__DoterVoiceStartHref=location.href;
  // Same-document navigation revokes ownership even if it later returns to
  // the same selected route. Never clear the one-shot start latch.
  const revoke=()=>{window.__DoterVoiceStartHref=null;};
  for(const event of ['pagehide','popstate','hashchange'])window.addEventListener(event,revoke,{once:true});
  if(window.navigation)window.navigation.addEventListener('navigate',revoke,{once:true});
  b[0].click();return true;
})()
