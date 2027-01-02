(()=>{
  const correct=()=>__doterExact();
  // Always cancel the prior instance, even if this injection is on another route.
  if(window.__doterWatch) window.__doterWatch.disconnect();
  if(!correct()) return {inactive:true};
  const key=e=>e.getAttribute('data-message-id');
  const nodes=()=>Array.from(document.querySelectorAll('.message-body[data-message-id]')).filter(e=>key(e));
  const notify=s=>window.chrome.webview.postMessage(s);
  const side=e=>{
    const a=getComputedStyle(e).alignItems;
    return ['flow-start','flex-start','start'].includes(a)?'dot':
      ['flow-end','flex-end','end'].includes(a)?'user':'unknown';
  };
  const seen=new Set();
  function remember(id){
    seen.delete(id); seen.add(id);
    if(seen.size>2000) seen.delete(seen.values().next().value);
  }
  let ready=false, dead=false, timer=null, first=null;
  function scan(){
    timer=null; first=null;
    if(dead) return;
    if(!correct()){dispose();return;}
    const batch=nodes();
    if(!batch.length) return;
    const ids=batch.map(key);
    // Only the unknown suffix after the rightmost known ID is eligible.
    // Unknown prefix/middle IDs and an entirely disjoint page are history, not alerts.
    let lastKnown=-1;
    for(let i=0;i<ids.length;i++) if(seen.has(ids[i])) lastKnown=i;
    const emitted=new Set();
    if(ready&&lastKnown>=0){
      for(let i=lastKnown+1;i<ids.length;i++){
        const id=ids[i]; if(emitted.has(id)) continue;
        const s=side(batch[i]);
        if(s==='dot'||s==='user'){
          emitted.add(id);notify(s==='dot'?'doter:incoming':'doter:running');
        }
      }
    }
    for(const id of ids) remember(id);
    if(!ready){ready=true;notify('doter:watch-ready');}
  }
  function queue(){
    if(dead) return;
    const now=performance.now();
    if(first===null) first=now;
    // Do not cancel a max deadline that has already arrived.
    if(now-first>=180){if(timer!==null)clearTimeout(timer);scan();return;}
    if(timer!==null)clearTimeout(timer);
    timer=setTimeout(scan,Math.min(45,180-(now-first)));
  }
  const obs=new MutationObserver(queue);
  function dispose(){
    dead=true;
    if(timer!==null) clearTimeout(timer);
    timer=null;first=null;obs.disconnect();seen.clear();
  }
  obs.observe(document.body,{subtree:true,childList:true,attributes:true,attributeFilter:['data-message-id']});
  window.__doterWatch={disconnect:dispose};
  scan();
  const current=nodes();
  return {armed:true,baselineCount:current.length,knownSide:current.slice(-3).map(side)};
})()
