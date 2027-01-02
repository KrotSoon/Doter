(() => {
  'use strict';

  const onDot=()=>__doterExact();
  if(!onDot()) return {ready:false,reason:'route'};
  if(typeof window.__DoterUsageDispose==='function') window.__DoterUsageDispose();
  const ID='doter-usage-widget', STYLE='doter-usage-style', HIDDEN='data-doter-usage-hidden';
  const labels={
    sidebar:new Set(['Open sidebar','Close sidebar','Toggle sidebar','Sidebar','Show sidebar','Hide sidebar','Открыть боковую панель','Закрыть боковую панель','Переключить боковую панель','Боковая панель','Показать боковую панель','Скрыть боковую панель','Развернуть боковую панель','Свернуть боковую панель']),
    chat:new Set(['New chat','Create new chat','Start a new chat','New conversation','Compose new chat','Новый чат','Создать чат','Создать новый чат','Новый разговор','Начать новый чат','Новая беседа'])
  };
  const tags={
    sidebar:new Set(['open-sidebar-button','close-sidebar-button','sidebar-toggle-button','toggle-sidebar-button','sidebar-toggle','toggle-sidebar','open-sidebar','close-sidebar']),
    chat:new Set(['create-new-chat-button','new-chat-button','create-new-chat','new-chat','compose-chat-button','start-new-chat'])
  };
  const topLeft = el => {
    const b=el.getBoundingClientRect();
    return b.width>=18 && b.width<=60 && b.height>=18 && b.height<=60 &&
      b.left>=-2 && b.left<135 && b.right<=175 && b.top>=-2 && b.top<=80 && b.bottom<=110;
  };
  const metadata=el=>{
    const b=el.getBoundingClientRect();
    return {label:el.getAttribute('aria-label')||'',title:el.getAttribute('title')||'',testid:el.getAttribute('data-testid')||'',x:Math.round(b.x),y:Math.round(b.y),w:Math.round(b.width),h:Math.round(b.height)};
  };
  const isExact=(el,kind)=>labels[kind].has(el.getAttribute('aria-label'))||labels[kind].has(el.getAttribute('title'))||tags[kind].has(el.getAttribute('data-testid'));
  let slot=null, hidden=[], targetMetadata=[], data=null, status={ready:false,reason:'pending'}, tick=0;
  let rows=[],tip=null;
  const clean=()=>{
    for(const e of hidden)if(e.isConnected)e.removeAttribute(HIDDEN);
    hidden=[];targetMetadata=[];slot?.remove();slot=null;rows=[];tip=null;
    document.getElementById(STYLE)?.remove();
  };
  const dispose=()=>{document.removeEventListener('visibilitychange',visibility);clearInterval(tick);tick=0;clean();};
  const styleText=`
    [${HIDDEN}]{display:none!important;}
    #${ID}{position:relative;display:inline-flex!important;flex:0 0 84px;width:84px;min-width:84px;height:32px;align-self:center;justify-content:center;align-items:center;gap:6px;box-sizing:border-box;padding:2px 3px;margin:0 2px;background:var(--doter-surface,var(--main-surface-primary));color:var(--color-usage-meter-fill,var(--app-color-text-foreground-secondary,var(--text-secondary)));font-family:inherit;font-size:10px;font-weight:500;line-height:1;font-variant-numeric:tabular-nums;outline:none;border-radius:8px;z-index:2;cursor:default;}
    #${ID}:focus-visible{outline:1px solid var(--doter-accent,var(--color-accent));outline-offset:1px;}
    #${ID} .doter-usage-ring{display:block;width:28px;height:28px;flex-shrink:0;overflow:visible;}
    #${ID} .doter-usage-track{stroke:var(--color-usage-meter-track,var(--app-color-border-heavy,var(--border-heavy)));}
    #${ID} .doter-usage-fill{stroke:var(--color-usage-meter-fill,var(--app-color-text-foreground-secondary,var(--text-secondary)));transition:stroke-dashoffset .2s ease-out;}
    #${ID} .doter-usage-fill[data-low]{stroke:var(--color-usage-meter-alert,var(--app-color-text-foreground-secondary,var(--text-secondary)));}
    #${ID} .doter-usage-symbol{stroke:var(--color-usage-meter-symbol,var(--app-color-text-foreground-tertiary,var(--text-tertiary)));}
    #${ID} .doter-usage-numbers{display:flex;flex-direction:column;justify-content:center;gap:4px;min-width:0;}
    #${ID} .doter-usage-row{display:grid;grid-template-columns:16px 25px;align-items:center;gap:3px;white-space:nowrap;min-width:0;}
    #${ID} .doter-usage-label{font-size:9.5px;}
    #${ID} .doter-usage-value{font-size:10px;text-align:right;color:var(--app-color-text-foreground-secondary,var(--text-secondary));}
    #${ID}[data-stale] .doter-usage-value{color:var(--app-color-text-foreground-tertiary,var(--text-tertiary));}
    #${ID} .doter-usage-tip{display:none;position:absolute;top:calc(100% + 6px);left:0;min-width:190px;max-width:250px;padding:8px 10px;box-sizing:border-box;border-radius:9px;border:1px solid var(--app-color-border,var(--border-default,#555));background:var(--doter-elevated,var(--app-color-background-elevated-primary,#303030));color:var(--app-color-text-foreground,var(--text-primary,#eee));font-size:11px;font-weight:400;line-height:1.45;white-space:pre-line;box-shadow:0 5px 16px #0003;pointer-events:none;z-index:2147483647;}
    #${ID}:hover .doter-usage-tip,#${ID}:focus-visible .doter-usage-tip{display:block;}
  `;
  const create=(parent,before)=>{
    let st=document.getElementById(STYLE);
    if(!st){st=document.createElement('style');st.id=STYLE;(document.head||document.documentElement).append(st);}
    st.textContent=styleText;
    slot=document.createElement('div');slot.id=ID;slot.tabIndex=0;
    slot.setAttribute('role','group');slot.setAttribute('aria-label','Лимиты Work / Codex');
    const ns='http://www.w3.org/2000/svg';
    const svg=document.createElementNS(ns,'svg');svg.setAttribute('viewBox','2.5 2.5 27 27');svg.setAttribute('fill','none');svg.setAttribute('stroke-width','2');svg.setAttribute('focusable','false');svg.setAttribute('class','doter-usage-ring');
    const numbers=document.createElement('span');numbers.className='doter-usage-numbers';
    const paths=['M7.2 8 A12.2 12.2 0 0 1 24.8 8','M4 13.9 A12.2 12.2 0 1 0 28 13.9'];
    rows=['5ч','7д'].map((label,i)=>{
      const row=document.createElement('span');row.className='doter-usage-row';
      const text=document.createElement('span');text.className='doter-usage-label';text.textContent=label;
      const value=document.createElement('span');value.className='doter-usage-value';value.textContent='—';
      row.append(text,value);numbers.append(row);
      const group=document.createElementNS(ns,'g');group.setAttribute('role','progressbar');group.setAttribute('aria-label',label+' осталось');group.setAttribute('aria-valuemin','0');group.setAttribute('aria-valuemax','100');
      const track=document.createElementNS(ns,'path');track.setAttribute('d',paths[i]);track.setAttribute('class','doter-usage-track');track.setAttribute('stroke-linecap','round');
      const fill=document.createElementNS(ns,'path');fill.setAttribute('d',paths[i]);fill.setAttribute('class','doter-usage-fill');fill.setAttribute('stroke-linecap','round');fill.setAttribute('pathLength','100');fill.setAttribute('stroke-dasharray','100');fill.style.strokeDashoffset='100';fill.style.opacity='0';
      group.append(track,fill);svg.append(group);return {track:group,fill,value};
    });
    const symbol=document.createElementNS(ns,'circle');symbol.setAttribute('cx','16');symbol.setAttribute('cy','16');symbol.setAttribute('r','3');symbol.setAttribute('stroke-width','1.4');symbol.setAttribute('class','doter-usage-symbol');svg.append(symbol);
    slot.append(svg,numbers);
    tip=document.createElement('span');tip.className='doter-usage-tip';tip.setAttribute('role','tooltip');tip.id='doter-usage-tooltip';slot.setAttribute('aria-describedby',tip.id);slot.append(tip);
    parent.insertBefore(slot,before);
  };
  const fmtTime=value=>{
    const d=new Date(value);if(!value||!Number.isFinite(d.getTime()))return 'неизвестно';
    try{return new Intl.DateTimeFormat('ru-RU',{day:'numeric',month:'short',hour:'2-digit',minute:'2-digit'}).format(d);}
    catch(_){return d.toLocaleString();}
  };
  const percent=obj=>obj&&typeof obj.remainingPercent==='number'&&Number.isFinite(obj.remainingPercent)&&obj.remainingPercent>=0&&obj.remainingPercent<=100?Math.floor(obj.remainingPercent):null;
  const render=()=>{
    if(!slot||!tip)return;
    const updated=data&&typeof data.updatedUtc==='string'?new Date(data.updatedUtc).getTime():NaN;
    const age=Date.now()-updated;
    const fresh=Number.isFinite(updated)&&age>=-120000&&age<=300000;
    const windows=[data?.fiveHour,data?.weekly], names=['5 часов','7 дней'];
    const lines=[];
    rows.forEach((row,i)=>{
      const p=fresh?percent(windows[i]):null;
      row.value.textContent=p===null?'—':p+'%';
      row.fill.style.strokeDashoffset=String(100-(p===null?0:p));row.fill.style.opacity=p===null||p===0?'0':'1';if(p!==null&&p<15)row.fill.setAttribute('data-low','');else row.fill.removeAttribute('data-low');
      if(p===null){row.track.removeAttribute('aria-valuenow');row.track.setAttribute('aria-valuetext','нет актуальных данных');}
      else{row.track.setAttribute('aria-valuenow',String(p));row.track.removeAttribute('aria-valuetext');}
      lines.push(names[i]+': '+(p===null?'нет данных':p+'% осталось')+'\nСброс: '+fmtTime(windows[i]?.resetAtUtc));
    });
    if(!fresh){slot.setAttribute('data-stale','');lines.push(Number.isFinite(updated)?'Данные устарели · '+fmtTime(data.updatedUtc):'Данные недоступны');}
    else slot.removeAttribute('data-stale');
    tip.textContent=lines.join('\n');slot.title=tip.textContent;
  };
  const widgetStatus=()=>{
    const r=slot.getBoundingClientRect(),rootStyle=getComputedStyle(document.documentElement),ownStyle=getComputedStyle(slot),p=window.__DoterDesktopPalette||{};
    const css=k=>rootStyle.getPropertyValue(k).trim();
    return {ready:true,hidden:2,targets:targetMetadata,widget:{x:Math.round(r.x),y:Math.round(r.y),w:Math.round(r.width),h:Math.round(r.height)},values:rows.map(x=>x.value.textContent),stale:slot.hasAttribute('data-stale'),theme:{themeStyle:!!document.getElementById('doter-desktop-theme'),palette:{surface:p.surface||null,ink:p.ink||null,accent:p.accent||null,dark:p.dark??null},rootSurface:css('--doter-surface'),rootAccent:css('--doter-accent'),rootInk:css('--app-color-text-foreground'),rootBackground:rootStyle.backgroundColor,bodyBackground:getComputedStyle(document.body).backgroundColor,widgetBackground:ownStyle.backgroundColor,widgetColor:ownStyle.color}};
  };
  const ensure=()=>{
    if(!onDot()){clean();status={ready:false,reason:'route'};return status;}
    if(slot?.isConnected && hidden.length===2 && hidden.every(e=>e.isConnected&&e.hasAttribute(HIDDEN))){
      render();status=widgetStatus();return status;
    }
    clean();
    const candidates=[...document.querySelectorAll('button,[role="button"],a[data-testid],a[aria-label]')].filter(topLeft);
    const side=candidates.filter(e=>isExact(e,'sidebar')),chat=candidates.filter(e=>isExact(e,'chat'));
    if(side.length!==1||chat.length!==1||side[0]===chat[0]){
      status={ready:false,reason:'exact-targets-not-unique',sidebar:side.length,newChat:chat.length,candidates:candidates.slice(0,6).map(metadata)};return status;
    }
    const a=side[0],b=chat[0],ar=a.getBoundingClientRect(),br=b.getBoundingClientRect();
    if(Math.abs(ar.top-br.top)>12||Math.abs(ar.left-br.left)>100||a.contains(b)||b.contains(a)){
      status={ready:false,reason:'targets-not-pair',candidates:[metadata(a),metadata(b)]};return status;
    }
    let parent=a.parentElement;
    while(parent&&!parent.contains(b)&&parent!==document.body)parent=parent.parentElement;
    if(!parent||parent===document.body){status={ready:false,reason:'no-shared-header-container'};return status;}
    const pr=parent.getBoundingClientRect();
    if(pr.height>110||pr.top>85){status={ready:false,reason:'shared-container-not-header'};return status;}
    let first=ar.left<=br.left?a:b;
    while(first.parentElement&&first.parentElement!==parent)first=first.parentElement;
    if(first.parentElement!==parent){status={ready:false,reason:'no-header-slot'};return status;}
    targetMetadata=[metadata(a),metadata(b)];
    create(parent,first);hidden=[a,b];for(const e of hidden)e.setAttribute(HIDDEN,'');
    render();
    status=widgetStatus();
    return status;
  };
  const visibility=()=>{
    clearInterval(tick);tick=0;
    if(document.hidden)return;
    tick=setInterval(ensure,1200);
    ensure();
  };
  window.__DoterApplyUsage=value=>{data=value&&typeof value==='object'?value:null;return document.hidden?status:ensure();};
  window.__DoterUsageDispose=dispose;
  document.addEventListener('visibilitychange',visibility);
  visibility();
  return status;
})()
