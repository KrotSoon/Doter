// Only inputs received during a completed transition may be replayed.
internal sealed class AnimationIntentQueue {
 internal bool Show, Toggle;
 internal long Stamp, Id;
 internal void Add(bool show,long stamp,long id){if(show)Show=true;else Toggle=!Toggle;Stamp=stamp;Id=id;}
 internal async System.Threading.Tasks.Task<bool> PermitHide(System.Func<System.Threading.Tasks.Task<bool>> check,System.Func<bool> valid){
  bool allowed=false;
  try{allowed=await check()&&valid();return allowed;}
  finally{if(!allowed)Clear();}
 }
 internal void Clear(){Show=Toggle=false;Stamp=Id=0;}
 internal bool Take(out bool show,out long stamp,out long id){
  show=Show;stamp=Stamp;id=Id;bool pending=Show||Toggle;Clear();return pending;
 }
}
