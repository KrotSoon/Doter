(() => {
  'use strict';
  // Local appearance only. Never inspect, store or send message content.

  const onDot=()=>__doterExact();
  if (!onDot()) return false;
  const KEY = 'doter-desktop-theme';
  const readHex = (value, fallback) => /^#[0-9a-f]{6}$/i.test(value || '') ? value.toLowerCase() : fallback;
  const blend = (from, to, amount) => {
    const n = Math.min(1, Math.max(0, amount));
    const f = from.slice(1).match(/../g).map(x => parseInt(x, 16));
    const t = to.slice(1).match(/../g).map(x => parseInt(x, 16));
    return '#' + f.map((x, i) => Math.round(x + (t[i] - x) * n).toString(16).padStart(2, '0')).join('');
  };
  const apply = palette => {
    if (!onDot()) { document.getElementById(KEY)?.remove(); return false; }
    const p = palette || {}, dark = p.dark !== false, surface = readHex(p.surface, dark ? '#181818' : '#ffffff'), ink = readHex(p.ink, dark ? '#ffffff' : '#1a1c1f'), accent = readHex(p.accent, '#339cff');
    const contrast = Math.max(0, Math.min(100, Number.isFinite(Number(p.contrast)) ? Number(p.contrast) : 60));
    const base = dark ? 60 : 45, norm = contrast / 100 + (contrast - base) / 60 * .7; const scaled = contrast <= base ? norm : base / 100 + (norm - base / 100) * 2;
    const under = dark ? blend(surface, '#000000', .16 + (contrast - 60) * .0015) : blend(surface, ink, .04 + (contrast - 45) * .0012);
    const panel = dark ? blend(surface, ink, .03 + scaled * .03) : blend(surface, '#ffffff', .18 + scaled * .008), control = dark ? blend(surface, ink, .06 + .05 * scaled) : blend(surface, '#ffffff', .09 + .04 * scaled);
    const elevated = dark ? blend(surface, ink, .08 + .08 * scaled) : blend(surface, '#ffffff', .16 + .12 * scaled), subtle = dark ? blend(surface, ink, .04 + .05 * scaled) : blend(surface, '#ffffff', .08 + .08 * scaled);
    const secondary = blend(surface, ink, .65 + .1 * scaled), tertiary = blend(surface, ink, .42 + .13 * scaled);
    const border = blend(surface, ink, .06 + .04 * scaled), heavy = blend(surface, ink, .12 + .06 * scaled);
    const hovered = blend(surface, ink, .06 + .03 * scaled), focus = dark ? blend(accent, '#ffffff', .3 + .15 * scaled) : accent;
    const colors = {
      '--doter-surface': surface, '--doter-control': control, '--doter-elevated': elevated, '--doter-accent': accent,
      '--codex-base-surface': surface, '--codex-base-ink': ink, '--codex-base-accent': accent,
      '--app-color-background-surface': surface, '--app-color-background-surface-under': under,
      '--app-color-background-control': control, '--color-background-control-opaque': control,
      '--app-color-background-elevated-primary': elevated, '--app-color-background-elevated-primary-opaque': elevated,
      '--app-color-background-elevated-secondary': subtle, '--app-color-background-elevated-secondary-opaque': subtle,
      '--app-color-background-elevated-tertiary-opaque': control, '--color-background-panel': panel,
      '--app-color-border': border, '--app-color-border-heavy': heavy, '--app-color-border-focus': focus,
      '--app-color-text-foreground': ink, '--app-color-text-foreground-secondary': secondary, '--app-color-text-foreground-tertiary': tertiary,
      '--app-color-icon-primary': ink, '--app-color-icon-secondary': secondary, '--app-color-icon-tertiary': tertiary,
      '--app-color-text-accent': accent, '--app-color-icon-accent': accent,
      '--main-surface-primary': surface, '--token-main-surface-primary': surface, '--color-token-main-surface-primary': surface,
      '--main-surface-secondary': panel, '--token-main-surface-secondary': panel, '--color-token-main-surface-secondary': panel,
      '--main-surface-tertiary': elevated, '--token-main-surface-tertiary': elevated, '--color-token-main-surface-tertiary': elevated,
      '--sidebar-surface-primary': under, '--sidebar-surface-secondary': panel, '--token-sidebar-surface-primary': under, '--token-sidebar-surface-secondary': panel,
      '--bg-primary': surface, '--color-token-bg-primary': surface, '--bg-secondary': panel, '--color-token-bg-secondary': panel,
      '--color-surface': surface, '--color-surface-secondary': under, '--color-surface-tertiary': panel, '--color-surface-elevated': elevated, '--color-surface-card': panel,
      '--color-background-primary': surface, '--color-background-secondary': panel, '--color-background-composer-surface': elevated,
      '--composer-surface': control, '--composer-background': control, '--message-surface': panel, '--token-message-surface': panel,
      '--color-background-dot-message': 'color-mix(in srgb,' + ink + (dark?' 8%':' 5%') + ',transparent)', '--codex-row-hover': 'color-mix(in srgb,' + ink + (dark?' 8%':' 5%') + ',transparent)', '--color-background-assistant-message': panel, '--popovers-surface-primary': elevated, '--token-popovers-surface-primary': elevated,
      '--text-primary': ink, '--token-text-primary': ink, '--color-token-text-primary': ink, '--color-text-primary': ink, '--color-text': ink, '--color-text-emphasis': ink,
      '--text-secondary': secondary, '--token-text-secondary': secondary, '--color-token-text-secondary': secondary, '--color-text-secondary': secondary,
      '--text-tertiary': tertiary, '--token-text-tertiary': tertiary, '--color-token-text-tertiary': tertiary,
      '--border-default': border, '--token-border-default': border, '--color-token-border-default': border, '--color-border': border,
      '--border-heavy': heavy, '--token-border-heavy': heavy, '--color-token-border-heavy': heavy,
      '--border-light': blend(surface, ink, .035 + scaled * .02), '--token-border-light': blend(surface, ink, .035 + scaled * .02),
      '--interactive-bg-secondary-hover': hovered, '--color-token-interactive-bg-secondary-hover': hovered,
      '--interactive-border-focus': focus, '--color-token-interactive-border-focus': focus,
      '--color-accent': accent, '--text-accent': accent, '--color-text-accent': accent, '--icon-accent': accent,
      '--color-ring-accent': accent, '--accent-primary': accent, '--color-background-accent-solid': accent,
      '--color-background-accent-solid-hover': blend(accent, ink, .08), '--color-background-accent-solid-active': blend(accent, '#000000', .12),
      '--color-text-on-accent': '#171717', '--color-text-accent-solid': '#171717',
      '--color-text-accent-hover': blend(accent, ink, .13), '--interactive-label-accent-accessible': accent
    };
    // Deliberately leave user-message/account bubble tokens alone. The Dot's blue
    // bubble is an account preference and not Codex's separate theme accent.
    const body = Object.entries(colors).map(([k, v]) => `${k}:${v}!important;`).join('');
    let style = document.getElementById(KEY);
    if (!style) { style = document.createElement('style'); style.id = KEY; (document.head || document.documentElement).appendChild(style); }
    const css = `:root,html,body,#root,.dark,[data-theme="dark"],[data-theme="light"],.messaging-root{${body}color-scheme:${dark?"dark":"light"}!important;}html,body,#root{background-color:${surface}!important;}body{color:${ink};}`;
    if(style.textContent !== css) style.textContent=css;
    return true;
  };
  window.__DoterApplyTheme = apply;
  if (window.__DoterThemeRouteGuard) clearInterval(window.__DoterThemeRouteGuard);
  window.__DoterThemeRouteGuard = setInterval(() => { if (!onDot()) { document.getElementById(KEY)?.remove(); return; } if(!document.getElementById(KEY)) apply(window.__DoterDesktopPalette || {}); }, 750);
  return apply(window.__DoterDesktopPalette || {});
})()
