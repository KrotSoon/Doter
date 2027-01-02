using System;
using System.Threading.Tasks;

// All transitions occur on the form thread. Native key lifetime is independently
// bounded by the helper process. No audio or composer contents cross this boundary.
internal sealed class DictationSession {
 const int DiscordSettleMs=250, StartupLimitMs=12000, TransitionGraceMs=3000, FinishLimitMs=8000, DraftLimitMs=30000, RescueLimitMs=3500, SessionLimitMs=100000;
 readonly Func<string,Task<string>> page;
 readonly Func<bool> eligible;
 readonly Func<IDictationHold> makeHold;
 readonly Action<string> notice;
 readonly Func<long> now;
 readonly Func<int,Task> wait;
 readonly Action<string> trace;
 readonly Func<DiscordPresence> discordPresence;
 bool offlineDiscordBypass;
 IDictationHold hold;
 internal bool Active{get;private set;}
 internal bool Busy{get;private set;}
 bool finishing, startPending, uncertainRecorder, transcribing, recoveryRequested;
 internal void RequestVisibilityRecovery(){recoveryRequested=true;CancelAuto();}
 internal bool NeedsVisibility{get{return Active||Busy||startPending||uncertainRecorder;}}
 string autoTicket;bool autoStop;
 internal bool AutoSendPending{get{return autoStop&&autoTicket!=null;}}
 internal void CancelAuto(){
  var token=autoTicket;autoTicket=null;autoStop=false;
  if(token!=null)CancelPageAuto(token);
 }
 async void CancelPageAuto(string token){try{await Read("auto-cancel:"+token);}catch{}}

 int epoch;
 long started,finishAt,unknownSince=-1;
 internal DictationSession(Func<string,Task<string>> page,Func<bool> eligible,Func<IDictationHold> makeHold,Action<string> notice,Func<long> now,Func<int,Task> wait=null,Action<string> trace=null,Func<DiscordPresence> discordPresence=null){
  this.page=page;this.eligible=eligible;this.makeHold=makeHold;this.notice=notice;this.now=now;this.wait=wait??(ms=>Task.Delay(ms));this.trace=trace??(_=>{});this.discordPresence=discordPresence??(()=>DiscordPresence.Running);
 }
 static string L(string a,string b){return PortableConfig.Text(a,b);}
 static bool Ended(string state){return state=="idle";}
 DiscordPresence Presence(){try{return discordPresence();}catch{return DiscordPresence.Unknown;}}
 bool OfflineGateLost(){return offlineDiscordBypass&&Presence()!=DiscordPresence.Absent;}
 void NotifyOfflineGateLost(){trace("Discord: presence changed during offline bypass");notice(L("Discord has started or its status is unknown. Dictation stopped for microphone safety; retry to enable auto-mute.","Discord запустился или его состояние неизвестно. Диктовка остановлена для безопасности микрофона; повтори запуск с автоприглушением."));}
 void ReleaseHold(){var old=hold;hold=null;if(old!=null){trace("Discord: key release requested");old.Dispose();}}
 void MarkTranscribing(){if(!transcribing){trace("Recorder: transcribing");transcribing=true;finishAt=now();}finishing=true;startPending=false;Active=true;offlineDiscordBypass=false;ReleaseHold();}
 internal void Reset(bool warn){
  bool uncertain=(Active||startPending)&&!transcribing;bool persist=warn&&(uncertain||uncertainRecorder);recoveryRequested=false;offlineDiscordBypass=false;CancelAuto();epoch++;Active=false;Busy=false;finishing=false;startPending=false;uncertainRecorder=persist;transcribing=false;unknownSince=-1;
  ReleaseHold();
  if(warn&&uncertain)notice(L("Recording may still be active. The key release was requested; check Doter and Discord before speaking.","Запись может ещё идти. Отпускание клавиши запрошено. Проверь Doter и Discord, прежде чем говорить."));
 }
 void ReleaseUncertain(){
  bool waitingDraft=transcribing;Reset(!waitingDraft);uncertainRecorder=true;
  if(waitingDraft)notice(L("Transcription has not returned to the draft yet. Check Doter.","Расшифровка ещё не вернулась в черновик. Проверь Doter."));
 }
 bool Valid(int ticket){
  if(ticket!=epoch)return false;
  if(!eligible()){Reset(true);return false;}
  return true;
 }
 bool Pulse(){return hold==null||hold.Pulse();}
 void RecorderReappeared(){
  Reset(false);uncertainRecorder=true;
  notice(L("Recording reappeared after transcription started. The Discord key is not held. Finish the recorder manually before hiding Doter or opening settings.","После начала расшифровки снова появилась запись. Клавиша Discord не удерживается. Заверши запись вручную, прежде чем скрывать Doter или открывать настройки."));
  trace("Recorder: active again after transcribing; manual check required");
 }
 async Task<string> Read(string action){
  try{var op=page(action);if(await Task.WhenAny(op,Task.Delay(1000))==op)return await op;trace("Adapter: "+action.Split(':')[0]+" timed out");return "timeout";}catch{return "unavailable";}
 }
 internal Task Toggle(DictationSettings settings){return Operate(settings,false);}
 // Manual click is start-only, never an implicit Stop. The native bridge has
 // already claimed the exact user gesture; this uses the same lease/state.
 internal Task StartManual(DictationSettings settings){return Operate(settings,true);}
 async Task Operate(DictationSettings settings,bool manual){
  if(Busy){CancelAuto();return;}if(!eligible()||(manual&&(Active||!settings.Discord)))return;int ticket=epoch;Busy=true;
  try{
   if(Active)Pulse();
   string state=await Read("probe");if(!Valid(ticket))return;
   if(Active){
    if(Ended(state)){Reset(false);return;}
    if(transcribing&&state=="recording"){RecorderReappeared();return;}
    if(state=="transcribing")MarkTranscribing();
    if(!finishing&&OfflineGateLost()){NotifyOfflineGateLost();await FinishBounded(ticket);return;}
    if(finishing){
     notice(L("Waiting for the previous Stop request. Check the draft in Doter.","Дожидаюсь выполнения команды остановки. Проверь черновик в Doter."));return;
    }
    if(state!="recording"){await FinishBounded(ticket);return;}
    // A finish click only transcribes. A missing ACK is ambiguous, not a license
    // to click again. No second stop is dispatched during this finish transition.
    if(!Pulse()){notice(L("Discord key status is unknown; finishing dictation.","Статус клавиши Discord неизвестен. Завершаю диктовку."));await FinishBounded(ticket);return;}
    string token=autoTicket;bool attemptAuto=token!=null&&settings.AutoSend&&!manual;
    string action=await Read(attemptAuto?"auto-stop:"+token:"stop");if(!Valid(ticket))return;
    autoStop=attemptAuto&&token==autoTicket&&action=="stopped";
    if(!autoStop)CancelAuto();
    if(action=="stopped"||action=="timeout"){finishing=true;finishAt=now();Pulse();return;}
    Pulse();notice(L("Use the dictation stop control in Doter to finish; no message was sent.","Заверши диктовку кнопкой остановки в Doter. Сообщение не отправлено."));return;
   }
   if(state!="idle"){
    notice(L("The Dictate microphone is unavailable or already recording. Check the selected Dot.","Микрофон диктовки недоступен или запись уже идёт. Проверь выбранный Dot."));return;
   }
   if(recoveryRequested){Reset(false);return;}
   uncertainRecorder=false;started=now();
   var presence=settings.Discord?Presence():DiscordPresence.Absent;
   if(settings.Discord&&presence==DiscordPresence.Unknown){
    Reset(false);notice(L("Could not verify whether Discord is running. Dictation was not started; disable auto-mute only if you intend to record without it.","Не удалось определить, запущен ли Discord. Диктовка не началась; отключи автоприглушение, только если хочешь записывать без него."));return;
   }
   offlineDiscordBypass=settings.Discord&&presence==DiscordPresence.Absent;
   if(offlineDiscordBypass)trace("Discord: not running; skip mute key");
   if(settings.Discord&&presence==DiscordPresence.Running){
    var lease=makeHold();hold=lease;trace("Discord: hold requested");
    bool held=await lease.Start(settings.MuteKey);trace(held?"Windows accepted key input; Discord mute is unverified":"Discord key hold not confirmed");
    if(!Valid(ticket))return;
    if(!held){Reset(false);notice(L("Could not hold the Discord key. Dictation was not started.","Не удалось удержать клавишу Discord. Диктовка не началась."));return;}
    // Separate the OS-accepted mute key from the recording click. This is
    // an acoustic timing experiment, not evidence that Discord really muted.
    if(recoveryRequested){Reset(false);return;}
    if(!Pulse()){Reset(false);notice(L("Discord key hold was lost before recording. Dictation was not started.","Удержание клавиши Discord потеряно до записи. Диктовка не началась."));return;}
    trace("Discord: 250 ms settling interval before recording");
    await wait(DiscordSettleMs);
    if(!Valid(ticket))return;
   }
   // The adapter rechecks the exact chat and the current controls atomically before click.
   if(recoveryRequested){Reset(false);return;}
   if(!Pulse()){Reset(false);notice(L("Discord key hold was lost before recording. Dictation was not started.","Удержание клавиши Discord потеряно до записи. Диктовка не началась."));return;}
   if(settings.AutoSend&&!manual){
    var proposed=Guid.NewGuid().ToString("N");
    autoTicket=proposed;
    string armed=await Read("auto-arm:"+proposed);if(!Valid(ticket))return;
    if(armed!="armed"||recoveryRequested||autoTicket!=proposed){trace("AUTO_NATIVE:ARM_REJECTED");CancelAuto();}
    if(recoveryRequested){Reset(false);return;}
    if(!Pulse()){Reset(false);return;}
   }
   if(OfflineGateLost()){NotifyOfflineGateLost();Reset(false);return;}
   startPending=true;var result=await Read(manual?"manual-start":"start");if(!Valid(ticket))return;
   if(result!="started"&&result!="timeout"){Reset(false);uncertainRecorder=true;notice(L("Start was not confirmed. Check Doter's microphone before speaking.","Начало записи не подтверждено. Проверь микрофон Doter, прежде чем говорить."));return;}
   // The real Dot may display "Starting dictation; click to cancel" for seconds.
   // That is not an active Stop control. Keep the lease, wait for an independent
   // positive recorder observation, and never retry the Start click.
   long requested=now();bool sawStarting=false;int consecutiveIdle=0;
   for(int i=0;i<100&&now()-requested<StartupLimitMs;i++){
    if(!Valid(ticket))return;
    if(OfflineGateLost()){NotifyOfflineGateLost();await FinishBounded(ticket);return;}
    if(!Pulse()){notice(L("Discord key status is unknown. Check the recorder.","Статус клавиши Discord неизвестен. Проверь, идёт ли запись."));await FinishBounded(ticket);return;}
    state=await Read("probe");if(!Valid(ticket))return;
    if(state=="recording"){trace("Recorder: active confirmed");startPending=false;Active=true;unknownSince=-1;if(offlineDiscordBypass){try{notice(L("Discord is not running. Dictation is active without Discord auto-mute.","Discord не запущен. Диктовка работает без автоприглушения Discord."));}catch{}}return;}
    if(state=="transcribing"){MarkTranscribing();return;}
    if(state=="offroute"){ReleaseUncertain();return;}
    if(state=="starting")sawStarting=true;
    consecutiveIdle=state=="idle"?consecutiveIdle+1:0;
    // A known startup returning to the normal composer is cancellation or failure.
    // With no startup evidence, allow a substantial delay before assuming no start.
    if(consecutiveIdle>=4&&(sawStarting||now()-requested>=StartupLimitMs-300)){
     Reset(false);notice(L("Dictation returned to its idle controls before recording was confirmed.","Диктовка вернулась в исходное состояние до подтверждения записи."));return;
    }
    await wait(140);
   }
   await FinishBounded(ticket);
  }finally{if(ticket==epoch)Busy=false;}
 }
 internal async Task Check(){
  if(!Active||Busy)return;
  if(!eligible()){Reset(true);return;}
  int ticket=epoch;Busy=true;
  try{
   if(!Pulse()){if(autoTicket!=null)trace("AUTO_NATIVE:LEASE_LOST");CancelAuto();}
   string preparedToken=autoStop?autoTicket:null;
   string state=await Read(preparedToken!=null?"auto-check:"+preparedToken:"probe");if(!Valid(ticket))return;
   if(state=="auto-ready"){
    // Prepare is read-only. Cancel (including a denied hide/settings request)
    // can arrive while waiting; only the still-current ticket may commit.
    if(preparedToken==null||preparedToken!=autoTicket||!autoStop||recoveryRequested||!transcribing||now()-finishAt>=DraftLimitMs||!Pulse()){
     trace("AUTO_NATIVE:PREPARE_REJECTED");CancelAuto();return;
    }
    // Linearization boundary: the native UI authorizes one commit dispatch.
    // Later cancellation can invalidate the JS token but cannot recall a
    // synchronous Send that already executed.
    state=await Read("auto-commit:"+preparedToken);
    if(!Valid(ticket))return;
    CancelAuto();
    if(state=="idle"){Reset(false);return;}
   }
   if(state=="timeout"||state=="unavailable"||state=="offroute")CancelAuto();
   if(state=="auto-wait"){if(now()-finishAt>=DraftLimitMs)ReleaseUncertain();return;}
   if(Ended(state)){Reset(false);return;}
   if(transcribing&&state=="recording"){RecorderReappeared();return;}
   if(state=="transcribing")MarkTranscribing();
   if(!finishing&&OfflineGateLost()){NotifyOfflineGateLost();await FinishBounded(ticket);return;}
   if(!Pulse()){
    notice(L("Discord key status is unknown. Finishing dictation if possible.","Статус клавиши Discord неизвестен. Пробую завершить диктовку."));
    await FinishBounded(ticket);return;
   }
   if(recoveryRequested&&!finishing){await FinishBounded(ticket);return;}
   if(finishing){
    // Transcription often replaces the controls before the idle composer returns.
    // Keep a bounded lease during this transition; never repeat an acknowledged
    // or ambiguous stop.
    if(now()-finishAt>=(transcribing?DraftLimitMs:FinishLimitMs))ReleaseUncertain();
    return;
   }
   if(now()-started>=SessionLimitMs){await FinishBounded(ticket);return;}
   if(state=="recording"){unknownSince=-1;return;}
   if(state=="offroute"){ReleaseUncertain();return;}
   if(unknownSince<0)unknownSince=now();
   if(now()-unknownSince>=TransitionGraceMs)await FinishBounded(ticket);
  }finally{if(ticket==epoch)Busy=false;}
 }
 // Only our session may be finished. Probe before requesting a Stop to avoid
 // interpreting startup/transcription/unknown controls as a ready recorder.
 async Task<bool> FinishBounded(int ticket){
  if(ticket!=epoch)return false;
  CancelAuto();
  bool known=false,attempted=finishing;
  long began=now();
  try{
   for(int i=0;i<32&&ticket==epoch&&eligible()&&now()-began<RescueLimitMs;i++){
    Pulse();
    string state=await Read("probe");
    if(ticket!=epoch||!eligible())break;
    if(Ended(state)){known=true;break;}
    if(transcribing&&state=="recording"){RecorderReappeared();return false;}
    if(state=="transcribing"){MarkTranscribing();attempted=true;}
    if(state=="offroute")break;
    if(state=="recording"&&!attempted){
     attempted=true;Pulse();
     string action=await Read("stop");if(ticket!=epoch)break;
     if(action=="stopped"||action=="timeout"){finishing=true;finishAt=now();}
    }
    await wait(140);
   }
  }finally{if(ticket==epoch){if(!known&&transcribing){Busy=false;notice(L("Wait for the draft in Doter before hiding this window.","Дождись черновика в Doter, прежде чем скрывать окно."));}else{Reset(!known);uncertainRecorder=!known;}}}
  return known;
 }
 // Preference editing never clicks the recorder, transcribes audio or starts
 // a fresh lease. Let an in-flight recording finish using its existing policy.
 internal async Task<bool> TrySettings(){
  CancelAuto();
  if(Active||Busy||startPending||hold!=null)return false;
  if(!uncertainRecorder)return true;
  int ticket=epoch;Busy=true;
  try{
   string observed=eligible()?await Read("probe"):"unavailable";
   if(ticket!=epoch||!Ended(observed))return false;
   uncertainRecorder=false;return true;
  }finally{if(ticket==epoch)Busy=false;}
 }
 internal async Task<bool> BeforeHide(){
  CancelAuto();
  if(startPending||Busy){
   notice(L("Wait until dictation has finished changing state before hiding Doter.","Дождись завершения запуска или обработки диктовки, прежде чем скрывать Doter."));return false;
  }
  if(uncertainRecorder){
   int before=epoch;Busy=true;string state;try{state=eligible()?await Read("probe"):"unavailable";}finally{if(before==epoch)Busy=false;}if(before!=epoch)return false;
   if(!Ended(state)){notice(L("Finish dictation in Doter before hiding this window, or exit the application.","Заверши диктовку в Doter, прежде чем скрыть окно, или выйди из приложения."));return false;}
  }
  if(!Active&&!startPending){Reset(false);return true;}
  // Invalidate any other await, retaining its lease for the bounded finish.
  int t=++epoch;Busy=true;return await FinishBounded(t);
 }
}
