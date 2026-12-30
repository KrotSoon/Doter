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
  dictation=new DictationSession(ReadDictation,CanDictate,()=>new DiscordHold(),TellDictation,()=>dictationClock.ElapsedMilliseconds);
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
  if(!CanDictate()||(action=="start"&&(!HasMainForeground()||ShortcutHeld()))||(action!="probe"&&action!="start"&&action!="stop"))return "offroute";
  if(dictationScript==null)dictationScript=PortableConfig.Script(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"dictation.js"));
  long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;
  string js=dictationScript.Replace("__DOTER_DICTATION_ACTION__","'"+action+"'").Replace("__DOTER_DICTATION_EXPIRES__",deadline.ToString(System.Globalization.CultureInfo.InvariantCulture));
  string answer=await view.CoreWebView2.ExecuteScriptAsync(js);
  return new JavaScriptSerializer().Deserialize<string>(answer);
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
   case DictationHotkeys.Gate.Keys:TellDictation(PortableConfig.Text("Release the shortcut and any held modifiers, then try again.","Отпусти сочетание и зажатые модификаторы, затем попробуй ещё раз."));break;
   case DictationHotkeys.Gate.Busy:TellDictation(PortableConfig.Text("Dictation is still changing state. Wait and try again.","Диктовка ещё меняет состояние. Подожди и попробуй ещё раз."));break;
   case DictationHotkeys.Gate.Foreground:TellDictation(PortableConfig.Text("Windows did not activate Doter. Click its chat window and retry the shortcut.","Windows не активировала Doter. Кликни в окно чата и повтори сочетание."));break;
  }
 }
 async void ToggleDictation(){
  if(dictation==null||dictationHotkeys==null||dictationHotkeys.CurrentId==0||quit||dictationPress||dictationSettingsVisible||dictationSettingsOpening||dictationClock.ElapsedMilliseconds<dictationHotkeyResumeAt||!Enabled)return;
  dictationPress=true;int version=dictationEpoch;
  try{
   if(!Visible||IsIconic(Handle))OpenAnimated(true);else{Activate();SetForegroundWindow(Handle);}
   bool retriedFocus=false;
   for(int i=0;i<100;i++){
    if(version!=dictationEpoch||quit||IsDisposed||dictationSettingsVisible||dictationSettingsOpening)return;
    var gate=CurrentGate();
    if(gate==DictationHotkeys.Gate.Ready)break;
    // Windows restore/activation is asynchronous. Retry normal activation
    // once after the animation; don't bypass foreground ownership checks.
    if(gate==DictationHotkeys.Gate.Foreground&&!retriedFocus){retriedFocus=true;Activate();SetForegroundWindow(Handle);}
    await Task.Delay(25);
   }
   if(version!=dictationEpoch||quit||IsDisposed||dictationSettingsVisible||dictationSettingsOpening)return;
   var result=CurrentGate();if(result!=DictationHotkeys.Gate.Ready){GateNotice(result);return;}
   if(!CanDictate())return;
   await dictation.Toggle(dictationPrefs);
  }catch{ForgetDictation(true);TellDictation(PortableConfig.Text("Could not operate the dictation microphone.","Не удалось переключить микрофон диктовки."));}
  finally{dictationPress=false;}
 }
 void DestroyDictation(){
  ForgetDictation(false);if(dictationHotkeys!=null)dictationHotkeys.Dispose();dictationMonitor.Stop();dictationMonitor.Dispose();
 }
}
