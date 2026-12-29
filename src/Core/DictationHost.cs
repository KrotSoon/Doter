using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;

partial class MainWindow {
 const int DictationMessageId=0x44D4;
 [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
 readonly Stopwatch dictationClock=Stopwatch.StartNew();
 readonly Timer dictationMonitor=new Timer{Interval=220};
 static string DictationPath{get{return Path.Combine(PortableConfig.Data,"dictation.json");}}
 DictationSettings dictationPrefs;
 DictationSession dictation;
 string dictationScript;
 bool dictationRegistered,dictationPress,dictationSettingsVisible;
 string pendingNotice;
 int dictationEpoch;
 void SetupDictation(){
  dictationPrefs=DictationSettings.Load(DictationPath);
  dictation=new DictationSession(ReadDictation,CanDictate,()=>new DiscordHold(),TellDictation,()=>dictationClock.ElapsedMilliseconds);
  dictationMonitor.Tick+=async(s,e)=>{if(dictation!=null)await dictation.Check();};
  dictationMonitor.Start();
  Shown+=(s,e)=>{if(!RegisterDictation(dictationPrefs))TellDictation(PortableConfig.Text("Dictation shortcut is unavailable. Choose another in Settings.","Сочетание для диктовки занято. Выбери другое в настройках."));};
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
  if(!CanDictate()||(action=="start"&&GetForegroundWindow()!=Handle)||(action!="probe"&&action!="start"&&action!="stop"))return "offroute";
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
 bool RegisterDictation(DictationSettings value){
  if(!value.Enabled)return true;
  return dictationRegistered=RegisterHotKey(Handle,DictationMessageId,(uint)(value.Modifiers|0x4000),(uint)value.Key);
 }
 void UnregisterDictation(){
  if(dictationRegistered&&IsHandleCreated)UnregisterHotKey(Handle,DictationMessageId);
  dictationRegistered=false;
 }
 string ApplyDictation(DictationSettings next){
  UnregisterDictation();
  string err=null;
  if(!RegisterDictation(next))err=PortableConfig.Text("Shortcut already in use.","Это сочетание уже занято.");
  else if(!next.Save(DictationPath))err=PortableConfig.Text("Could not save settings.","Не удалось сохранить настройки.");
  if(err!=null){UnregisterDictation();if(!RegisterDictation(dictationPrefs))err+=" "+PortableConfig.Text("Previous shortcut is unavailable too.","Предыдущее сочетание тоже недоступно.");return err;}
  dictationPrefs=next;return null;
 }
 void EditDictation(IWin32Window owner){
  if(dictation==null)return;
  DictationSettings.Edit(owner,dictationPrefs,ApplyDictation);
 }
 async void ToggleDictation(){
  if(dictation==null||!dictationRegistered||quit||dictationPress||dictationSettingsVisible||!Enabled)return;
  dictationPress=true;int version=dictationEpoch;
  try{
   if(!Visible||IsIconic(Handle))OpenAnimated(true);else{Activate();SetForegroundWindow(Handle);}
   // Key-up may trail WM_HOTKEY (e.g. Ctrl+Alt+D). Don't inject a Discord
   // function key into that chord, or record while the window is still hidden.
   for(int i=0;i<60 && (!Visible||IsIconic(Handle)||animating||DiscordHold.ModifiersDown()||dictation.Busy);i++)
    await Task.Delay(25);
   if(version!=dictationEpoch||quit||IsDisposed||dictationSettingsVisible)return;
   if(!CanDictate()||DiscordHold.ModifiersDown()||dictation.Busy||(!dictation.Active&&GetForegroundWindow()!=Handle)){
    TellDictation(PortableConfig.Text("Open your selected Dot and release the shortcut, then try again.","Открой выбранный Dot и отпусти сочетание, затем попробуй ещё раз."));return;
   }
   await dictation.Toggle(dictationPrefs);
  }catch{ForgetDictation(true);TellDictation(PortableConfig.Text("Could not operate the dictation microphone.","Не удалось переключить микрофон диктовки."));}
  finally{dictationPress=false;}
 }
 void DestroyDictation(){
  ForgetDictation(false);UnregisterDictation();dictationMonitor.Stop();dictationMonitor.Dispose();
 }
}
