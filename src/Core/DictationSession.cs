using System;
using System.Diagnostics;
using System.Threading.Tasks;

// All transitions occur on the form thread. Native key lifetime is independently
// bounded by the helper process. No audio or composer contents cross this boundary.
internal sealed class DictationSession {
 readonly Func<string,Task<string>> page;
 readonly Func<bool> eligible;
 readonly Func<IDictationHold> makeHold;
 readonly Action<string> notice;
 readonly Func<long> now;
 IDictationHold hold;
 internal bool Active{get;private set;}
 internal bool Busy{get;private set;}
 bool finishing, startPending, uncertainRecorder;
 int epoch;
 long started;
 internal DictationSession(Func<string,Task<string>> page,Func<bool> eligible,Func<IDictationHold> makeHold,Action<string> notice,Func<long> now){
  this.page=page;this.eligible=eligible;this.makeHold=makeHold;this.notice=notice;this.now=now;
 }
 static string L(string a,string b){return PortableConfig.Text(a,b);}
 internal void Reset(bool warn){
  bool uncertain=Active||startPending;epoch++;Active=false;Busy=false;finishing=false;startPending=false;uncertainRecorder=false;
  var old=hold;hold=null;if(old!=null)old.Dispose();
  if(warn&&uncertain)notice(L("Recording may still be active. The key release was requested; check Doter and Discord before speaking.","Запись может ещё идти. Отпускание клавиши запрошено. Проверь Doter и Discord, прежде чем говорить."));
 }
 async Task<string> Read(string action){
  try{var op=page(action);return await Task.WhenAny(op,Task.Delay(1000))==op?await op:"timeout";}catch{return "unavailable";}
 }
 internal async Task Toggle(DictationSettings settings){
  if(Busy||!eligible())return;int ticket=epoch;Busy=true;
  try{
   string state=await Read("probe");if(ticket!=epoch||!eligible())return;
   if(Active){
    if(state=="idle"){Reset(false);return;}
    if(state!="recording"){await FinishBounded(ticket);return;}
    // A finish click only transcribes. Continue holding until the recording UI disappears.
    string action=await Read("stop");if(ticket!=epoch)return;
    if(action=="stopped"){finishing=true;started=now();return;}
    if(hold!=null)hold.Pulse();
    notice(L("Use the dictation checkmark in Doter to finish; no message was sent.","Заверши диктовку галочкой в Doter. Сообщение не отправлено."));return;
   }
   if(state!="idle"){
    notice(L("The Dictate microphone is unavailable or already recording. Check the selected Dot.","Микрофон диктовки недоступен или запись уже идёт. Проверь выбранный Dot."));return;
   }
   uncertainRecorder=false;
   if(settings.Discord){
    var lease=makeHold();hold=lease;
    if(!await lease.Start(settings.MuteKey)||ticket!=epoch||!eligible()){
     if(ticket==epoch){Reset(false);notice(L("Could not hold the Discord key. Dictation was not started.","Не удалось удержать клавишу Discord. Диктовка не началась."));}
     return;
    }
   }
   // The adapter rechecks the exact chat and the current controls atomically before click.
   startPending=true;var result=await Read("start");if(ticket!=epoch)return;
   if(result!="started"&&result!="timeout"){Reset(false);notice(L("Start was not confirmed. Check Doter's microphone before speaking.","Начало записи не подтверждено. Проверь микрофон Doter, прежде чем говорить."));return;}
   // Confirm the transition rather than treating a dispatched click as recording.
   for(int i=0;i<8;i++){
    if(i>0)await Task.Delay(100);
    if(ticket!=epoch||!eligible())return;
    if(hold!=null&&!hold.Pulse()){notice(L("Discord key status is unknown. Check the recorder.","Статус клавиши Discord неизвестен. Проверь, идёт ли запись."));await FinishBounded(ticket);return;}
    state=await Read("probe");if(ticket!=epoch)return;
    if(state=="recording"){startPending=false;Active=true;started=now();return;}
    if(state=="offroute")break;
   }
   await FinishBounded(ticket);
  }finally{if(ticket==epoch)Busy=false;}
 }
 internal async Task Check(){
  if(!Active||Busy)return;
  if(!eligible()){Reset(true);return;}
  int ticket=epoch;Busy=true;
  try{
   string state=await Read("probe");if(ticket!=epoch)return;
   if(state=="idle"){Reset(false);return;}
   if(hold!=null&&!hold.Pulse()){notice(L("Discord key status is unknown. Finishing dictation if possible.","Статус клавиши Discord неизвестен. Пробую завершить диктовку."));await FinishBounded(ticket);return;}
   if(state!="recording"||!eligible()){await FinishBounded(ticket);return;}
   if(now()-started>(finishing?4000:100000)){
    await FinishBounded(ticket);
   }
  }finally{if(ticket==epoch)Busy=false;}
 }
 // Only our session may be finished. The adapter will click only an explicit
 // transcribe/confirm control. A click ACK is not evidence that recording ended.
 async Task<bool> FinishBounded(int ticket){
  if(ticket!=epoch)return false;
  bool known=false;
  try{
   if(eligible()){
    if(hold!=null)hold.Pulse();
    await Read("stop");
    for(int i=0;i<4&&ticket==epoch&&eligible();i++){
     if(hold!=null)hold.Pulse();
     if(await Read("probe")=="idle"){known=true;break;}
     await Task.Delay(60);
    }
   }
  }finally{if(ticket==epoch){Reset(!known);uncertainRecorder=!known;}}
  return known;
 }
 // Preference editing never clicks the recorder, transcribes audio or starts
 // a fresh lease. Let an in-flight recording finish using its existing policy.
 internal async Task<bool> TrySettings(){
  if(Active||Busy||startPending||hold!=null)return false;
  if(!uncertainRecorder)return true;
  int ticket=epoch;Busy=true;
  try{
   string observed=eligible()?await Read("probe"):"unavailable";
   if(ticket!=epoch||observed!="idle")return false;
   uncertainRecorder=false;return true;
  }finally{if(ticket==epoch)Busy=false;}
 }
 internal async Task<bool> BeforeHide(){
  if(uncertainRecorder){
   int before=epoch;string state=eligible()?await Read("probe"):"unavailable";if(before!=epoch)return false;
   if(state!="idle"){notice(L("Finish dictation in Doter before hiding this window, or exit the application.","Заверши диктовку в Doter, прежде чем скрыть окно, или выйди из приложения."));return false;}
  }
  if(!Active&&!startPending){Reset(false);return true;}
  // Invalidate any other await, retaining its lease for the bounded finish.
  int t=++epoch;Busy=true;return await FinishBounded(t);
 }
}
