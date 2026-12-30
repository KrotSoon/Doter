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
 Form dictationTraceWindow;TextBox dictationTraceBox;string lastProbeStatus;
 void TraceDictation(string stage){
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
  dictation=new DictationSession(ReadDictation,CanDictate,()=>new DiscordHold(),TellDictation,()=>dictationClock.ElapsedMilliseconds,null,TraceDictation);
  dictationMonitor.Tick+=async(s,e)=>{if(dictation!=null)await dictation.Check();};
  dictationMonitor.Start();
  Shown+=(s,e)=>{if(!dictationHotkeys.Start())TellDictation(PortableConfig.Text("Dictation shortcut is unavailable. Choose another in Settings.","Сочетание для диктовки занято. Выбери другое в настройках."));};
  VisibleChanged+=(s,e)=>{if(!Visible)ForgetDictation(true);else if(pendingNotice!=null)TellDictation(pendingNotice);};
  Resize+=(s,e)=>{if(IsHandleCreated&&IsIconic(Handle))ForgetDictation(true);};
 }
 void AttachDictationEvents(){
  view.CoreWebView2.NavigationStarting+=(s,e)=>{dictationScript=null;ForgetDictation(true);};
  view.CoreWebView2.SourceChanged+=(s,e)=>{if(!PortableConfig.IsTarget(view.Source))ForgetDictation(true);};
  view.CoreWebView2.ProcessFailed+=(s,e)=>ForgetDictation(true);
 }
 bool CanDictate(){
  return !quit&&!IsDisposed&&!Disposing&&!dictationSettingsVisible&&Visible&&IsHandleCreated&&!IsIconic(Handle)&&view.CoreWebView2!=null&&PortableConfig.IsTarget(view.Source);
 }
 async Task<string> ReadDictation(string action){
  if(!CanDictate()||(action=="start"&&(!HasMainForeground()||ShortcutHeld()))||(action!="probe"&&action!="start"&&action!="stop")){
   if(action=="start"||action=="stop")TraceDictation("Adapter: "+action+" blocked at native gate");return "offroute";
  }
  if(action!="probe")TraceDictation("Adapter: "+action+" click requested");
  if(dictationScript==null)dictationScript=PortableConfig.Script(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dictation.js"));
  long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;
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
 void ForgetDictation(bool warn){dictationEpoch++;if(dictation!=null)dictation.Reset(warn);}
 bool IsDictationHotkey(int id,int packed){
  return dictationHotkeys!=null&&dictationHotkeys.Accepts(id,packed);
 }
 string ApplyDictation(DictationSettings next){
  if(!dictationSettingsVisible||dictation==null||dictation.Active||dictation.Busy)return PortableConfig.Text("Finish dictation before changing settings.","Заверши диктовку перед изменением настроек.");
  var applied=dictationHotkeys.Apply(next,p=>p.Save(DictationPath));
  if(applied==DictationHotkeys.Result.Conflict)return PortableConfig.Text("Shortcut already in use; the previous shortcut is unchanged.","Это сочетание занято, прежнее сочетание не изменено.");
  if(applied==DictationHotkeys.Result.SaveFailedReleaseUnconfirmed)return PortableConfig.Text("Settings were not saved. Previous shortcut is unchanged; the proposed shortcut may remain reserved until Doter is reopened.","Настройки не сохранены. Старое сочетание не изменено; новое может остаться занятым до повторного открытия Doter.");
  if(applied==DictationHotkeys.Result.SaveFailed||applied==DictationHotkeys.Result.Invalid)return PortableConfig.Text("Could not save settings; the previous shortcut is unchanged.","Не удалось сохранить настройки, прежнее сочетание не изменено.");
  dictationPrefs=next;
  if(applied==DictationHotkeys.Result.AppliedOldReleaseFailed)TellDictation(PortableConfig.Text("New shortcut applied. The old one may remain reserved until Doter is reopened.","Новое сочетание применено. Старое может остаться занятым до повторного открытия Doter."));
  return null;
 }
 void EditDictation(IWin32Window owner){
  if(dictation==null)return;
  DictationSettings.Edit(owner,dictationPrefs,ApplyDictation);
 }
 async Task<bool> EnterSettings(){
  if(SettingsBusy||quit||IsDisposed||animating)return false;
  dictationSettingsOpening=true;
  try{
   if(dictationPress||(dictation!=null&&!await dictation.TrySettings())){
    TellDictation(PortableConfig.Text("Finish dictation before opening settings.","Заверши диктовку, прежде чем открывать настройки."));return false;
   }
   if(IsDisposed||quit)return false;
   dictationEpoch++;dictationSettingsVisible=true;timer.Stop();return true;
  }finally{dictationSettingsOpening=false;}
 }
 void LeaveSettings(){
  dictationSettingsVisible=false;
  dictationHotkeyResumeAt=dictationClock.ElapsedMilliseconds+250;
  if(!quit&&!IsDisposed)timer.Start();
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
  if(dictation==null||dictationHotkeys==null||dictationHotkeys.CurrentId==0||quit||dictationPress||dictationSettingsVisible||dictationSettingsOpening||dictationClock.ElapsedMilliseconds<dictationHotkeyResumeAt||!Enabled){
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
