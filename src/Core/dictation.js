(() => {
  'use strict';
  // This expression is injected by PortableConfig.Script into the selected Dot only.
  // Read control metadata, not draft/chat contents. No polling, media access or submit().
  try {
    if (typeof __doterExact !== 'function' || !__doterExact()) return 'offroute';
    const action = __DOTER_DICTATION_ACTION__;
    if (!['probe', 'start', 'stop'].includes(action)) return 'unavailable';

    const labels = {
      start: ['Dictate', 'Dictate button', 'Start dictation', 'Диктовать', 'Начать диктовку', 'Кнопка диктовки'],
      finish: ['Submit dictation', 'Confirm dictation', 'Transcribe dictation', 'Подтвердить диктовку', 'Расшифровать диктовку'],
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
    if ([...document.querySelectorAll('dialog[open],[aria-modal="true"]')].some(visible)) return 'unavailable';
    const roots = [...document.querySelectorAll('form,[data-testid="composer"],[data-type="unified-composer"]')]
      .filter(el => visible(el) && !el.closest('article,[data-message-id],[role="dialog"]') &&
        (el.getAttribute('data-testid') === 'composer' || el.getAttribute('data-type') === 'unified-composer' ||
         el.hasAttribute('data-chatgpt-composer') || el.querySelector('#prompt-textarea,[data-testid="prompt-textarea"]')));
    // A named composer inside its containing form is one composer; independent roots are ambiguous.
    const composers = roots.filter(el => !roots.some(other => other !== el && el.contains(other)));
    if (composers.length !== 1) return composers.length ? 'ambiguous' : 'unavailable';

    const controls = [];
    for (const b of composers[0].querySelectorAll('button')) {
      if (!visible(b) || b.closest('article,[data-message-id],[role="dialog"]')) continue;
      const label = (b.getAttribute('aria-label') || '').trim();
      const id = (b.getAttribute('data-testid') || '').trim();
      const byLabel = kind(label, labels), byId = kind(id, ids);
      // If both identifiers exist they must agree. E.g. a send-button carrying a stale dictation
      // label, or a dictate-button now labelled "Transcribe and send", must not be used.
      if ((label && !byLabel) || (id && !byId) || (byLabel && byId && byLabel !== byId)) continue;
      const role = byLabel || byId;
      if (!role || b.classList.contains('composer-submit-btn') || b.hasAttribute('formaction')) continue;
      controls.push({ b, role });
    }
    const starts = controls.filter(c => c.role === 'start');
    const finishes = controls.filter(c => c.role === 'finish');
    const active = controls.some(c => c.role !== 'start');
    if ((starts.length && active) || starts.length > 1 || finishes.length > 1) return 'ambiguous';
    if (!starts.length && !active) return 'unavailable';
    // Browsers default an untyped form button to submit. Never dispatch such a click.
    const enabled = b => !b.matches(':disabled') && !b.closest('[aria-disabled="true"],[aria-busy="true"]') &&
      (b.type === 'button' || (!b.form && !b.hasAttribute('type')));
    if (action === 'probe') return active ? 'recording' : (enabled(starts[0].b) ? 'idle' : 'unavailable');
    const c = action === 'start' && !active ? starts[0] : action === 'stop' && active ? finishes[0] : null;
    if (!c || !enabled(c.b) || !visible(c.b)) return 'unavailable';
    if (!__doterExact()) return 'offroute';
    // Native invocation can be queued while the renderer is busy. Expired actions and hidden
    // documents must not trigger delayed recording or finishing after the original request.
    const expires = __DOTER_DICTATION_EXPIRES__;
    if (document.visibilityState !== 'visible' || !Number.isFinite(expires) || !(Date.now() <= expires)) return 'unavailable';
    c.b.click();
    return action === 'start' ? 'started' : 'stopped'; // Click ACK, not a confirmed transition.
  } catch (_) {
    return 'unavailable';
  }
})()
