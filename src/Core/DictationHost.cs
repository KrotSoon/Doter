using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

partial class MainWindow {
 DictationHotkeys dictationHotkeys;
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 readonly Stopwatch dictationClock=Stopwatch.StartNew();
 readonly System.Collections.Generic.Queue<string> dictationTrace=new System.Collections.Generic.Queue<string>();
 readonly System.Collections.Generic.Queue<string> autoTrace=new System.Collections.Generic.Queue<string>();
 string lastAutoStage;
 void TraceAuto(string action,string status,string reason){
  string stage=action+" "+status+" "+reason;
  if(stage==lastAutoStage)return;
  lastAutoStage=stage;
  if(autoTrace.Count>=96)autoTrace.Dequeue();
  autoTrace.Enqueue(dictationClock.ElapsedMilliseconds.ToString(System.Globalization.CultureInfo.InvariantCulture)+" ms | "+stage);
  TraceDictation("Auto-send: "+stage);
  try{System.IO.File.WriteAllLines(System.IO.Path.Combine(PortableConfig.Data,"dictation-auto-diagnostics.log"),autoTrace.ToArray());}catch{}
 }
 Form dictationTraceWindow;TextBox dictationTraceBox;string lastProbeStatus;
 void TraceDictation(string stage){
  if(stage=="AUTO_NATIVE:ARM_REJECTED"){TraceAuto("native","cancelled","ARM_REJECTED");return;}
  if(stage=="AUTO_NATIVE:PREPARE_REJECTED"){TraceAuto("native","cancelled","PREPARE_REJECTED");return;}
  if(stage=="AUTO_NATIVE:LEASE_LOST"){TraceAuto("native","cancelled","LEASE_LOST");return;}
  if(dictationTrace.Count>=64)dictationTrace.Dequeue();
  dictationTrace.Enqueue(dictationClock.ElapsedMilliseconds.ToString()+" ms | "+stage);
  if(dictationTraceBox!=null&&!dictationTraceBox.IsDisposed){dictationTraceBox.Lines=dictationTrace.ToArray();dictationTraceBox.SelectionStart=dictationTraceBox.TextLength;dictationTraceBox.ScrollToCaret();}
 }
 void OpenDictationDiagnostics(){
  if(dictationTraceWindow!=null&&!dictationTraceWindow.IsDisposed){dictationTraceWindow.Activate();return;}
  var report=new Form{Text=PortableConfig.Text("Doter dictation diagnostics","Диагностика диктовки Doter"),StartPosition=FormStartPosition.CenterParent,Width=590,Height=420,ShowInTaskbar=false,MinimumSize=new System.Drawing.Size(440,280)};
  var note=new Label{Dock=DockStyle.Top,Height=50,Text=PortableConfig.Text("Only the configured shortcut, recorder state and timing. No transcript or other typing; the last 64 events remain in memory until Doter closes.","Только настроенное сочетание, состояние диктовки и время. Без текста диктовки и других нажатий. Последние 64 события в памяти до выхода из Doter.")};
  var box=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Font=new System.Drawing.Font("Consolas",10)};
  box.Lines=dictationTrace.ToArray();report.Controls.Add(box);report.Controls.Add(note);
  dictationTraceWindow=report;dictationTraceBox=box;
  report.FormClosed+=(s,e)=>{dictationTraceWindow=null;dictationTraceBox=null;};report.Show(this);
 }
 readonly Timer dictationMonitor=new Timer{Interval=220};
 static string DictationPath{get{return Path.Combine(PortableConfig.Data,"dictation.json");}}
 DictationSettings dictationPrefs;
 DictationSession dictation;
 string dictationScript;
 bool dictationPress,dictationSettingsVisible,dictationSettingsOpening;
 long dictationHotkeyResumeAt;
 bool SettingsBusy{get{return dictationSettingsVisible||dictationSettingsOpening;}}
 string pendingNotice;
 int dictationEpoch;
 void SetupDictation(){
  dictationPrefs=DictationSettings.Load(DictationPath);
  dictationHotkeys=new DictationHotkeys(dictationPrefs,(id,p)=>RegisterHotKey(Handle,id,(uint)(p.Modifiers|0x4000),(uint)p.Key),id=>IsHandleCreated&&UnregisterHotKey(Handle,id));
  dictation=new DictationSession(ReadDictation,CanMonitorDictation,()=>new DiscordHold(),TellDictation,()=>dictationClock.ElapsedMilliseconds,null,TraceDictation,DiscordHold.CurrentPresence);
  dictationMonitor.Tick+=async(s,e)=>{if(dictation!=null)await dictation.Check();};
  dictationMonitor.Start();
  Shown+=(s,e)=>{if(!dictationHotkeys.Start())TellDictation(PortableConfig.Text("Dictation shortcut is unavailable. Choose another in Settings.","Сочетание для диктовки занято. Выбери другое в настройках."));};
  VisibleChanged+=async(s,e)=>{if(!Visible)UnexpectedDictationHide();else{if(pendingNotice!=null)TellDictation(pendingNotice);await EnsureManualBridge();}};
  Resize+=async(s,e)=>{bool iconic=IsHandleCreated&&IsIconic(Handle);if(iconic&&!manualMinimized){manualMinimized=true;UnexpectedDictationHide();}else if(!iconic&&manualMinimized){manualMinimized=false;await EnsureManualBridge();}};
 }
 bool recoveringVisibility;
 void UnexpectedDictationHide(){
  if(quit||IsDisposed||Disposing||!IsHandleCreated)return;
  if(dictation==null||!dictation.NeedsVisibility){ForgetDictation(true);return;}
  if(recoveringVisibility)return;
  recoveringVisibility=true;dictation.RequestVisibilityRecovery();
  try{BeginInvoke(new Action(async()=>{
   try{
    if(quit||IsDisposed||Disposing||!IsHandleCreated)return;
    if(!Visible)Show();
    if(IsIconic(Handle))ShowWindow(Handle,9);
    if(!Visible||IsIconic(Handle)){
     ForgetDictation(true);
     // A hidden window cannot surface an in-window warning. Tear down this
     // WebView (no transcript is sent) and exit rather than keep its microphone alive.
     quit=true;Close();
     MessageBox.Show(PortableConfig.Text("Doter closed because the recorder window could not be restored. Your draft may be incomplete. Check your Discord microphone.","Doter закрылся, поскольку окно записи не удалось вернуть. Черновик мог не сохраниться. Проверьте микрофон Discord."),"Doter",MessageBoxButtons.OK,MessageBoxIcon.Warning);
     return;
    }
    TellDictation(PortableConfig.Text("Window restored to check the microphone. Verify Discord mute before speaking.","Окно восстановлено для проверки микрофона. Перед разговором проверьте, выключен ли микрофон в Discord."));
    if(dictation.Active&&!dictation.Busy)await dictation.Check();
   }finally{recoveringVisibility=false;}
  }));}catch(InvalidOperationException){recoveringVisibility=false;}
 }
 readonly string manualSecret=Guid.NewGuid().ToString("N")+Guid.NewGuid().ToString("N");
 readonly string manualSlot="__doterManual_"+Guid.NewGuid().ToString("N");
 string manualDocScriptId,manualTicket,manualRoute;
 bool? manualDocEnabled;
 bool manualMinimized;
 int manualEpoch,manualPolicyEpoch;
 // Document-created capture listener is registered before the first navigation,
 // not by polling the visible UI. Only the exact selected page can arm a start.
 async Task AttachDictationEvents(){
  view.CoreWebView2.NavigationStarting+=(s,e)=>{dictationScript=null;ForgetDictation(true);};
  view.CoreWebView2.SourceChanged+=async(s,e)=>{
   if(!PortableConfig.IsTarget(view.Source)||(manualRoute!=null&&CurrentManualRoute()!=manualRoute))ForgetDictation(true);
   if(!e.IsNewDocument&&PortableConfig.IsTarget(view.Source)){manualPolicyEpoch++;await EnsureManualBridge();}
  };
  view.CoreWebView2.ProcessFailed+=(s,e)=>ForgetDictation(true);
  view.CoreWebView2.NavigationCompleted+=async(s,e)=>{if(e.IsSuccess)await EnsureManualBridge();};
  view.CoreWebView2.WebMessageReceived+=ManualDictationMessage;
  await RegisterManualBridge();
 }
 string CurrentManualRoute(){try{return view.Source==null?null:view.Source.AbsoluteUri;}catch{return null;}}
 string ManualInstallScript(){
  return PortableConfig.Script(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dictation.js"))
   .Replace("__DOTER_DICTATION_ACTION__","'install'").Replace("__DOTER_DICTATION_EXPIRES__","0")
   .Replace("__DOTER_DICTATION_SECRET__",new JavaScriptSerializer().Serialize(manualSecret))
   .Replace("__DOTER_DICTATION_SLOT__",new JavaScriptSerializer().Serialize(manualSlot))
   .Replace("__DOTER_DICTATION_ENABLED__",dictationPrefs.Discord?"true":"false")
   .Replace("__DOTER_DICTATION_POLICY_EPOCH__",manualPolicyEpoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
 }
 async Task RegisterManualBridge(){
  if(quit||IsDisposed||view.CoreWebView2==null||manualDocEnabled==dictationPrefs.Discord)return;
  bool enabled=dictatedMuteEnabled();
  try{
   var core=view.CoreWebView2;
   string old=manualDocScriptId;
   var task=core.AddScriptToExecuteOnDocumentCreatedAsync(ManualInstallScript());
   if(await Task.WhenAny(task,Task.Delay(2000))!=task){RetireLateManualScript(core,task);TraceDictation("Manual Dictate bridge: early listener timed out");return;}
   var result=await task;
   if(quit||IsDisposed){try{core.RemoveScriptToExecuteOnDocumentCreated(result);}catch{}return;}
   manualDocScriptId=result;manualDocEnabled=enabled;
   if(!String.IsNullOrEmpty(old))core.RemoveScriptToExecuteOnDocumentCreated(old);
  }catch{TraceDictation("Manual Dictate bridge: early listener registration failed");}
 }
 async void RetireLateManualScript(Microsoft.Web.WebView2.Core.CoreWebView2 core,Task<string> task){try{var id=await task;core.RemoveScriptToExecuteOnDocumentCreated(id);}catch{}}
 bool dictatedMuteEnabled(){return dictationPrefs!=null&&dictationPrefs.Discord;}
 async Task EnsureManualBridge(){
  if(quit||IsDisposed||Disposing||view.CoreWebView2==null||!PortableConfig.IsTarget(view.Source))return;
  string route=CurrentManualRoute();
  bool enabled=dictatedMuteEnabled();
  var policy=new System.Collections.Generic.Dictionary<string,object>{{"enabled",enabled},{"generation",manualPolicyEpoch}};
  string status=await ExecuteManualBridge("configure",policy,ManualDeadline());
  // Do not hand a key to an arbitrary fallback script loaded into a live page.
  // Missing document-created listener is explicit: the original button remains
  // unmanaged; the global shortcut is the safe alternative.
  if(route==CurrentManualRoute()&&(status!="armed"||manualDocEnabled!=enabled)){
   TraceDictation("Manual Dictate bridge: policy unavailable");
   if(enabled)TellDictation(PortableConfig.Text("Manual Dictate protection is not confirmed. Use the shortcut or reopen Doter.","Защита ручной диктовки не подтверждена. Используй хоткей или переоткрой Doter."));
   else if((status!="armed"&&(manualDocEnabled==true||manualPolicyEpoch>0))||manualDocEnabled==true)TellDictation(PortableConfig.Text("Manual auto-mute disable was not confirmed in this page. Reopen Doter.","Отключение авто-приглушения на этой странице не подтверждено. Переоткрой Doter."));
  }
 }
 static long ManualDeadline(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;}
 async Task<string> ExecuteManualBridge(string action,object argument,long deadline){
  if(quit||IsDisposed||view.CoreWebView2==null||!PortableConfig.IsTarget(view.Source))return "offroute";
  var serializer=new JavaScriptSerializer();
  string js="(()=>{try{const f=window["+serializer.Serialize(manualSlot)+"];return typeof f==='function'?f("+
   serializer.Serialize(manualSecret)+","+serializer.Serialize(action)+","+serializer.Serialize(argument)+","+
   deadline.ToString(System.Globalization.CultureInfo.InvariantCulture)+"):'unavailable';}catch(_){return 'unavailable';}})()";
  try{
   var op=view.CoreWebView2.ExecuteScriptAsync(js);
   if(await Task.WhenAny(op,Task.Delay(900))!=op)return "timeout";
   return serializer.Deserialize<string>(await op);
  }catch{return "unavailable";}
 }
 async Task<string> ManualCall(string action,string request,long deadline){
  if(view.CoreWebView2==null||manualTicket!=request||manualEpoch!=dictationEpoch||manualRoute!=CurrentManualRoute()||!CanDictate())return "offroute";
  string result=await ExecuteManualBridge(action,request,deadline);
  if(manualEpoch!=dictationEpoch||manualRoute!=CurrentManualRoute()||!CanDictate())return "offroute";
  return result;
 }
 async Task RejectManualClick(string request,string route,bool notify){
  if(route!=CurrentManualRoute()||!PortableConfig.IsTarget(view.Source))return;
  string result=await ExecuteManualBridge("deny",request,0);
  if(result=="cleared"&&notify&&route==CurrentManualRoute()){
   if(dictatedMuteEnabled())TellDictation(PortableConfig.Text("Dictation did not start. Release held keys or wait for the other action, then click again.","Диктовка не запустилась. Отпусти клавиши или дождись текущего действия и нажми снова."));
   else TellDictation(PortableConfig.Text("The old manual auto-mute policy is still active on this page. Reopen Doter.","На странице ещё действует старое авто-приглушение. Переоткрой Doter."));
  }
 }
 async void RejectManualTail(string request,string route){try{await RejectManualClick(request,route,false);}catch{}}
 bool ManualGate(){
  return dictatedMuteEnabled()&&CanDictate()&&!SettingsBusy&&Enabled&&!animating&&HasMainForeground()&&
   !DiscordHold.ModifiersDown()&&!DiscordHold.IsKeyDown(dictationPrefs.MuteKey)&&dictation!=null&&!dictation.Active&&!dictation.Busy;
 }
 async void ManualDictationMessage(object sender,Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e){
  try{await HandleManualDictationMessage(e);}catch{if(!quit&&!IsDisposed)TraceDictation("Manual Dictate bridge: message rejected");}
 }
 async Task HandleManualDictationMessage(Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e){
  Uri source;
  if(!Uri.TryCreate(e.Source,UriKind.Absolute,out source)||!PortableConfig.IsTarget(source)||source.AbsoluteUri!=CurrentManualRoute())return;
  string msg;try{msg=e.TryGetWebMessageAsString();}catch{return;}
  string prefix="doter:dictation:start:"+manualSecret+":";
  if(msg==null||!msg.StartsWith(prefix,StringComparison.Ordinal)||msg.Length>prefix.Length+43)return;
  string[] parts=msg.Substring(prefix.Length).Split(':');int generation;
  if(parts.Length!=2||!System.Text.RegularExpressions.Regex.IsMatch(parts[0],"^[0-9]{1,10}$")||!int.TryParse(parts[0],out generation)||
   !System.Text.RegularExpressions.Regex.IsMatch(parts[1],"^[a-f0-9]{32}$"))return;
  string request=parts[1],origin=CurrentManualRoute();
  if(generation!=manualPolicyEpoch){await RejectManualClick(request,origin,true);if(Visible&&!SettingsBusy)await EnsureManualBridge();return;}
  if(dictationPress||!ManualGate()){await RejectManualClick(request,origin,true);return;}
  dictationPress=true;manualTicket=request;manualRoute=origin;manualEpoch=dictationEpoch;
  try{
   // Positive same-document proof, not a WebMessage alone, is required before
   // acquiring the Discord lease. The bridge only accepts once per trusted gesture.
   if(await ManualCall("claim",request,ManualDeadline())!="claimed"||manualEpoch!=dictationEpoch||generation!=manualPolicyEpoch||!ManualGate()){
    await RejectManualClick(request,origin,true);return;
   }
   TraceDictation("Manual Dictate: trusted click claimed");
   await dictation.StartManual(dictationPrefs);
   await RejectManualClick(request,origin,false);
  }catch{ForgetDictation(true);TellDictation(PortableConfig.Text("Could not operate the dictation microphone.","Не удалось управлять микрофоном диктовки."));RejectManualTail(request,origin);}
  finally{manualTicket=manualRoute=null;dictationPress=false;}
 }
 bool CanMonitorDictation(){
  return !quit&&!IsDisposed&&!Disposing&&!dictationSettingsVisible&&IsHandleCreated&&(recoveringVisibility||(Visible&&!IsIconic(Handle)))&&view.CoreWebView2!=null&&PortableConfig.IsTarget(view.Source);
 }
 bool CanDictate(){return !recoveringVisibility&&CanMonitorDictation();}
 async Task<string> ReadDictation(string action){
  if(action.StartsWith("auto-",StringComparison.Ordinal)){
   int colon=action.IndexOf(':');if(colon<0)return "unavailable";
   string command=action.Substring(0,colon),token=action.Substring(colon+1);
   if(!System.Text.RegularExpressions.Regex.IsMatch(token,"^[a-f0-9]{32}$"))return "unavailable";
   if(command!="auto-arm"&&command!="auto-stop"&&command!="auto-check"&&command!="auto-commit"&&command!="auto-cancel")return "unavailable";
   if(command!="auto-cancel"&&(!CanDictate()||SettingsBusy||animating||!HasMainForeground()||!dictationPrefs.AutoSend)){
    string blocked=!CanDictate()?"NATIVE_VISIBILITY_ROUTE":SettingsBusy?"NATIVE_SETTINGS":animating?"NATIVE_ANIMATION":!HasMainForeground()?"NATIVE_FOCUS":"SETTING_OFF";
    TraceAuto(command,"offroute",blocked);
    if(command=="auto-stop"&&CanMonitorDictation())return await ReadDictation("stop");
    return "offroute";
   }
   var argument=new System.Collections.Generic.Dictionary<string,object>{{"token",token},{"diagnostic",true}};
   string response=await ExecuteManualBridge(command,argument,command=="auto-commit"?ManualDeadline()-400:ManualDeadline());
   string reason;string autoStatus=DictationAutoDiagnostics.Parse(response,out reason);
   TraceAuto(command,autoStatus,reason);return autoStatus;
  }
  bool manualStart=action=="manual-start",starting=action=="start"||manualStart;
  // Manual entry is independent of the dormant global shortcut. Once acquired,
  // the helper's own reserved mute key is intentionally held.
  if(!(starting?CanDictate():CanMonitorDictation())||(starting&&(!HasMainForeground()||(manualStart?DiscordHold.ModifiersDown():ShortcutHeld())))||(action!="probe"&&!starting&&action!="stop")){
   if(action=="start"||action=="stop")TraceDictation("Adapter: "+action+" blocked at native gate");return "offroute";
  }
  if(action!="probe")TraceDictation("Adapter: "+action+" click requested");
  if(dictationScript==null)dictationScript=PortableConfig.Script(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dictation.js"));
  long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;
  if(action=="manual-start"){
   if(manualTicket==null||!dictatedMuteEnabled())return "unavailable";
   string manualStatus=await ManualCall("resume",manualTicket,deadline);
   TraceDictation("Adapter: manual-start = "+manualStatus);
   return manualStatus=="started"||manualStatus=="timeout"?manualStatus:"unavailable";
  }
  string js=dictationScript.Replace("__DOTER_DICTATION_ACTION__","'"+action+"'").Replace("__DOTER_DICTATION_EXPIRES__",deadline.ToString(System.Globalization.CultureInfo.InvariantCulture));
  string answer=await view.CoreWebView2.ExecuteScriptAsync(js);
  string status=new JavaScriptSerializer().Deserialize<string>(answer);
  if(status!="idle"&&status!="starting"&&status!="recording"&&status!="transcribing"&&status!="started"&&status!="stopped"&&status!="unavailable"&&status!="ambiguous"&&status!="offroute")status="unavailable";
  if(action!="probe"||status!=lastProbeStatus)TraceDictation("Adapter: "+action+" = "+status);
  if(action=="probe")lastProbeStatus=status;return status;
 }
 void TellDictation(string text){
  pendingNotice=text;
  if(quit||IsDisposed||Disposing||!IsHandleCreated||!Visible||IsIconic(Handle))return;
  pendingNotice=null;tooltip.Show(text,bar,8,Math.Max(20,bar.Height),6500);
 }
 void ForgetDictation(bool warn){dictationEpoch++;manualPolicyEpoch++;if(dictation!=null)dictation.Reset(warn);}
 bool IsDictationHotkey(int id,int packed){
  return dictationHotkeys!=null&&dictationHotkeys.Accepts(id,packed);
 }
 string ApplyDictation(DictationSettings next){
  if(!dictationSettingsVisible||dictation==null||dictation.Active||dictation.Busy)return PortableConfig.Text("Finish dictation before changing settings.","Заверши диктовку перед изменением настроек.");
  var applied=dictationHotkeys.Apply(next,p=>p.Save(DictationPath));
  if(applied==DictationHotkeys.Result.Conflict)return PortableConfig.Text("Shortcut already in use; the previous shortcut is unchanged.","Это сочетание занято, прежнее сочетание не изменено.");
  if(applied==DictationHotkeys.Result.SaveFailedReleaseUnconfirmed)return PortableConfig.Text("Settings were not saved. Previous shortcut is unchanged; the proposed shortcut may remain reserved until Doter is reopened.","Настройки не сохранены. Старое сочетание не изменено; новое может остаться занятым до повторного открытия Doter.");
  if(applied==DictationHotkeys.Result.SaveFailed||applied==DictationHotkeys.Result.Invalid)return PortableConfig.Text("Could not save settings; the previous shortcut is unchanged.","Не удалось сохранить настройки, прежнее сочетание не изменено.");
  if(dictationPrefs.Discord!=next.Discord)manualPolicyEpoch++;
  dictationPrefs=next;
  if(applied==DictationHotkeys.Result.AppliedOldReleaseFailed)TellDictation(PortableConfig.Text("New shortcut applied. The old one may remain reserved until Doter is reopened.","Новое сочетание применено. Старое может остаться занятым до повторного открытия Doter."));
  return null;
 }
 void EditDictation(IWin32Window owner){
  if(dictation==null)return;
  DictationSettings.Edit(owner,dictationPrefs,ApplyDictation);
 }
 async Task<bool> EnterSettings(){
  if(dictation!=null)dictation.CancelAuto();
  if(SettingsBusy||quit||IsDisposed||animating)return false;
  dictationSettingsOpening=true;
  try{
   if(dictationPress||(dictation!=null&&!await dictation.TrySettings())){
    TellDictation(PortableConfig.Text("Finish dictation before opening settings.","Заверши диктовку, прежде чем открывать настройки."));return false;
   }
   if(IsDisposed||quit)return false;
   dictationEpoch++;manualPolicyEpoch++;dictationSettingsVisible=true;timer.Stop();return true;
  }finally{dictationSettingsOpening=false;}
 }
 async void LeaveSettings(){
  // The dialog has closed, so keep interaction disabled until the policy is
  // synchronized. Never allow a newly enabled manual mic to pass unprotected
  // during the asynchronous preference transition.
  bool wasEnabled=view.Enabled;
  if(!IsDisposed)view.Enabled=false;
  try{await RegisterManualBridge();await EnsureManualBridge();}
  catch{TraceDictation("Manual Dictate bridge: settings refresh failed");}
  finally{
   if(!IsDisposed)view.Enabled=wasEnabled;
   dictationSettingsVisible=false;dictationHotkeyResumeAt=dictationClock.ElapsedMilliseconds+250;
   if(!quit&&!IsDisposed)timer.Start();
  }
 }
 async void OpenDictationSettings(){
  if(!await EnterSettings())return;
  try{EditDictation(this);}
  finally{LeaveSettings();}
 }
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
 bool HasMainForeground(){
  if(!IsHandleCreated)return false;
  IntPtr fg=GetForegroundWindow();return fg!=IntPtr.Zero&&(fg==Handle||GetAncestor(fg,2)==Handle);
 }
 bool ShortcutHeld(){return DiscordHold.ModifiersDown()||DiscordHold.IsKeyDown(dictationPrefs.Key);}
 DictationHotkeys.Gate CurrentGate(){
  bool route=view.CoreWebView2!=null&&PortableConfig.IsTarget(view.Source);
  bool shown=Visible&&IsHandleCreated&&!IsIconic(Handle)&&!animating;
  return DictationHotkeys.CheckGate(route,shown,ShortcutHeld(),dictation.Busy,dictation.Active||HasMainForeground());
 }
 void GateNotice(DictationHotkeys.Gate gate){
  switch(gate){
   case DictationHotkeys.Gate.Route:TellDictation(PortableConfig.Text("Open the selected Dot and wait for the page to load.","Открой выбранный Dot и дождись загрузки страницы."));break;
   case DictationHotkeys.Gate.Hidden:TellDictation(PortableConfig.Text("Doter could not restore its window. Open it and try again.","Не удалось развернуть Doter. Открой окно и попробуй снова."));break;
   case DictationHotkeys.Gate.Keys:{
    string held=DiscordHold.HeldShortcutNames(dictationPrefs.Key);
    TellDictation(String.IsNullOrEmpty(held)?PortableConfig.Text("The shortcut was held while Windows activated Doter. Release it and retry.","Сочетание было зажато во время активации Doter. Отпусти его и повтори."):
     PortableConfig.Text("Still held: ","Ещё зажаты: ")+held+PortableConfig.Text(". Release and retry.",". Отпусти клавиши и повтори."));break;
   }
   case DictationHotkeys.Gate.Busy:TellDictation(PortableConfig.Text("Dictation is still changing state. Wait and try again.","Диктовка ещё меняет состояние. Подожди и попробуй ещё раз."));break;
   case DictationHotkeys.Gate.Foreground:TellDictation(PortableConfig.Text("Windows did not activate Doter. Click its chat window and retry the shortcut.","Windows не активировала Doter. Кликни в окно чата и повтори сочетание."));break;
  }
 }
 async void ToggleDictation(){
  TraceDictation("WM_HOTKEY: received");
  if(dictationPrefs!=null&&dictationPrefs.AutoSend)TraceAuto("hotkey","received","SETTING_ON");
  if(dictation!=null&&DictationHotkeys.ConsumePendingAutoShortcut(dictation.AutoSendPending,dictation.CancelAuto)){
   TraceDictation("WM_HOTKEY: pending auto-send cancelled; shortcut consumed");
   TellDictation(PortableConfig.Text("Automatic sending cancelled. Review the draft.","Автоотправка отменена. Проверьте черновик."));return;
  }
  if(dictationPress&&dictation!=null)dictation.CancelAuto();
  if(dictation==null||dictationHotkeys==null||dictationHotkeys.CurrentId==0||quit||recoveringVisibility||dictationPress||dictationSettingsVisible||dictationSettingsOpening||dictationClock.ElapsedMilliseconds<dictationHotkeyResumeAt||!Enabled){
   TraceDictation(dictationPress?"WM_HOTKEY: ignored while previous transition is in progress":"WM_HOTKEY: ignored while host unavailable/settings open");
   if(dictationPress)TellDictation(PortableConfig.Text("Dictation is preparing or finishing. Wait for the microphone controls, then press again.","Диктовка запускается или завершается. Дождись кнопок микрофона и нажми снова."));return;
  }
  dictationPress=true;int version=dictationEpoch;
  try{
   if(!Visible||IsIconic(Handle))OpenAnimated(true);else{Activate();SetForegroundWindow(Handle);}
   bool retriedFocus=false;string lastGate=null;long receivedAt=dictationClock.ElapsedMilliseconds;
   for(int i=0;i<100;i++){
    if(version!=dictationEpoch||quit||IsDisposed||dictationSettingsVisible||dictationSettingsOpening)return;
    var gate=CurrentGate();
    string gateLabel=gate.ToString()+(gate==DictationHotkeys.Gate.Keys?": "+DiscordHold.HeldShortcutNames(dictationPrefs.Key):"");
    if(gateLabel!=lastGate){lastGate=gateLabel;TraceDictation("Readiness: "+gateLabel+" (+"+(dictationClock.ElapsedMilliseconds-receivedAt)+" ms)");}
    if(gate==DictationHotkeys.Gate.Ready)break;
    // Windows restore/activation is asynchronous. Retry normal activation
    // once after the animation; don't bypass foreground ownership checks.
    if(gate==DictationHotkeys.Gate.Foreground&&!retriedFocus){retriedFocus=true;Activate();SetForegroundWindow(Handle);}
    await Task.Delay(25);
   }
   if(version!=dictationEpoch||quit||IsDisposed||dictationSettingsVisible||dictationSettingsOpening)return;
   var result=CurrentGate();if(result!=DictationHotkeys.Gate.Ready){TraceDictation("Readiness: expired at "+result);GateNotice(result);return;}
   if(!CanDictate())return;
   await dictation.Toggle(dictationPrefs);
  }catch{ForgetDictation(true);TellDictation(PortableConfig.Text("Could not operate the dictation microphone.","Не удалось переключить микрофон диктовки."));}
  finally{dictationPress=false;}
 }
 void DestroyDictation(){
  ForgetDictation(false);if(dictationTraceWindow!=null&&!dictationTraceWindow.IsDisposed)dictationTraceWindow.Close();if(dictationHotkeys!=null)dictationHotkeys.Dispose();dictationMonitor.Stop();dictationMonitor.Dispose();
 }
}
