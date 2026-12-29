(() => {
  'use strict';

  if(!__doterExact())return false;
  // A voice user action is allowed once, only after the call-only probe proved idle.
  if(typeof window.__DoterVoicePack!=='function')return false;
  const state=window.__DoterVoicePack();
  if(!state||state.packed||state.activeCandidate||!state.canStart||window.__DoterVoiceStartIssued)return false;
  const b=[...document.querySelectorAll('button,[role="button"]')].filter(e=>['Начать звонок','Start call'].includes(e.getAttribute('aria-label'))&&!e.disabled&&e.getAttribute('aria-disabled')!=='true'&&e.getAttribute('aria-pressed')!=='true'&&e.getAttribute('aria-busy')!=='true'&&!e.closest('[hidden]'));
  if(b.length!==1)return false;
  window.__DoterVoiceStartIssued=true;b[0].click();return true;
})()
