using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
// First-run only: ordinary official web UI in our own persistent WebView2 profile.
// No account/room history access, native host objects or usage reads. Optional explicitly confirmed one-shot pet sync uses only the selected empty composer.
internal sealed class DotOnboarding : Form {
 readonly WebView2 browser=new WebView2(); readonly TextBox address=new TextBox(); readonly Label status=new Label(); readonly Button select=new Button(); readonly Button back=new Button(),home=new Button(),manual=new Button(),cancel=new Button();
 readonly CheckBox petSync=new CheckBox();readonly TextBox petSyncPreview=new TextBox();
 readonly bool existing; bool navigationReady=false,initializing=true,manualRequested=false,confirming=false; ulong navigationId=0;
 string L(string en,string ru){return PortableConfig.Text(en,ru);}
 public DotOnboarding(bool existingSelection=false){
  existing=existingSelection;
  Text=L("Doter — choose your Dot","Doter — выберите своего Дота");StartPosition=FormStartPosition.CenterScreen;Width=900;Height=740;MinimumSize=new Size(650,520);Font=new Font("Segoe UI",10f);AutoScaleMode=AutoScaleMode.Dpi;
  var header=new TableLayoutPanel{Dock=DockStyle.Top,Height=118,ColumnCount=1,RowCount=3,Padding=new Padding(12,9,12,5)};header.RowStyles.Add(new RowStyle(SizeType.Absolute,47));header.RowStyles.Add(new RowStyle(SizeType.Absolute,30));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
  var help=new Label{Dock=DockStyle.Fill,Text=L("Sign in on the official ChatGPT page if asked, then open your own Dot. We will not inspect your account or conversation. Review the address below before confirming.","Войдите на официальной странице ChatGPT, если потребуется, и откройте своего Дота. Приложение не читает аккаунт или переписки. Проверьте адрес перед подтверждением.")};
  var nav=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,84));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,84));nav.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));back.Text=L("Back","Назад");home.Text=L("Dots","Доты");back.Dock=home.Dock=DockStyle.Fill;back.Enabled=home.Enabled=false;address.Dock=DockStyle.Fill;address.ReadOnly=true;address.AccessibleName=L("Current official page address","Адрес текущей страницы");address.Text="https://chatgpt.com/dots";nav.Controls.Add(back,0,0);nav.Controls.Add(home,1,0);nav.Controls.Add(address,2,0);
  status.Dock=DockStyle.Fill;status.Text=L("Opening ChatGPT…","Открываю ChatGPT…");header.Controls.Add(help,0,0);header.Controls.Add(nav,0,1);header.Controls.Add(status,0,2);
  var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=49,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(9,7,9,7),WrapContents=false};select.Text=L("Use this Dot","Выбрать этого Дота");select.AutoSize=true;select.Enabled=false;cancel.Text=L("Cancel","Отмена");cancel.AutoSize=true;cancel.DialogResult=DialogResult.Cancel;manual.Text=L("Paste link instead","Ввести ссылку вручную");manual.AutoSize=true;footer.Controls.Add(select);footer.Controls.Add(cancel);footer.Controls.Add(manual);manual.Visible=!existing;CancelButton=cancel;
  var syncPanel=new Panel{Dock=DockStyle.Bottom,Height=132,Padding=new Padding(12,4,12,4)};
  petSync.Dock=DockStyle.Top;petSync.Height=28;petSync.Checked=true;petSync.Text=L("Sync pet and icon on first sign-in (sends the request below once)","Синхронизировать питомца и иконку при первом входе (один запрос ниже)");
  petSyncPreview.Dock=DockStyle.Fill;petSyncPreview.Multiline=true;petSyncPreview.ReadOnly=true;petSyncPreview.ScrollBars=ScrollBars.Vertical;petSyncPreview.Text=PetSyncRequest.Text(PortableConfig.IsRussian());petSyncPreview.AccessibleName=L("Exact sync request","Точный запрос синхронизации");
  Action updateSync=()=>{select.Text=petSync.Checked?L("Confirm and sync","Подтвердить и синхронизировать"):L("Confirm","Подтвердить");petSyncPreview.Enabled=petSync.Checked;};
  petSync.CheckedChanged+=(s,e)=>updateSync();syncPanel.Controls.Add(petSyncPreview);syncPanel.Controls.Add(petSync);updateSync();
  browser.Dock=DockStyle.Fill;Controls.Add(browser);Controls.Add(header);Controls.Add(syncPanel);Controls.Add(footer);
  back.Click+=(s,e)=>{if(browser.CoreWebView2!=null&&browser.CoreWebView2.CanGoBack)browser.CoreWebView2.GoBack();};home.Click+=(s,e)=>{if(browser.CoreWebView2!=null)browser.CoreWebView2.Navigate("https://chatgpt.com/dots");};manual.Click+=(s,e)=>{manualRequested=true;DialogResult=DialogResult.Cancel;};select.Click+=(s,e)=>ConfirmSelection();
  Shown+=async(s,e)=>{try{var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(PortableConfig.Data,"WebProfile"));if(IsDisposed||Disposing)return;await browser.EnsureCoreWebView2Async(env);if(IsDisposed||Disposing)return;var core=browser.CoreWebView2;core.Settings.IsWebMessageEnabled=false;core.Settings.AreHostObjectsAllowed=false;core.Settings.IsStatusBarEnabled=false;core.PermissionRequested+=(x,p)=>{if(p.PermissionKind==CoreWebView2PermissionKind.Notifications)p.State=CoreWebView2PermissionState.Deny;};core.NavigationStarting+=(x,p)=>{navigationId=p.NavigationId;navigationReady=false;RefreshCandidate();};core.NavigationCompleted+=(x,p)=>{if(p.NavigationId!=navigationId)return;navigationReady=p.IsSuccess;RefreshCandidate();};core.SourceChanged+=(x,p)=>RefreshCandidate();initializing=false;home.Enabled=true;core.Navigate(existing?PortableConfig.Url:"https://chatgpt.com/dots");}catch{if(!IsDisposed&&!Disposing){status.Text=L("Could not open the official page. Try the manual link, or cancel.","Не удалось открыть официальную страницу. Введите ссылку вручную или отмените.");select.Enabled=false;}}};
 }
 Uri Current(){try{return browser.Source;}catch{return null;}}
 void RefreshCandidate(){if(IsDisposed||Disposing)return;Uri source=Current();string id=null,canonical=null;bool eligible=!initializing&&PortableConfig.TrySelection(source,navigationReady,true,out id,out canonical)&&PortableConfig.ReopenSelectionAllowed(existing,canonical,PortableConfig.Url);address.Text=eligible?canonical:source!=null&&source.IsAbsoluteUri?(source.Scheme=="https"||source.Scheme=="http"?source.Scheme+"://"+source.IdnHost+(source.IsDefaultPort?"":":"+source.Port)+source.AbsolutePath:source.Scheme+":"):"";select.Enabled=eligible&&!confirming;back.Enabled=!initializing&&browser.CoreWebView2!=null&&browser.CoreWebView2.CanGoBack;status.Text=eligible?L("Dot selected on the official page. Confirm below.","Дот открыт на официальной странице. Подтвердите выбор ниже."):L("Sign in if necessary and open a Dot to continue.","При необходимости войдите и откройте Дота, чтобы продолжить.");}
 async void ConfirmSelection(){if(confirming)return;bool wantsSync=petSync.Checked;string before,canonical;if(!PortableConfig.TrySelection(Current(),navigationReady,true,out before,out canonical)||!PortableConfig.ReopenSelectionAllowed(existing,canonical,PortableConfig.Url)){RefreshCandidate();return;}var answer=MessageBox.Show(this,(existing?L("Reuse the already selected Dot? Existing settings and sign-in stay unchanged.\r\n\r\n","Использовать уже выбранного Дота? Существующие настройки и вход не изменятся.\r\n\r\n"):L("Use this exact official Dot URL? Only the normalized address is saved; optional Codex usage and notification control remain off.\r\n\r\n","Использовать именно этот официальный адрес Дота? Сохраняется только нормализованная ссылка; показ лимитов Codex и управление уведомлениями останутся выключенными.\r\n\r\n"))+canonical+(wantsSync?L("\r\n\r\nThe exact sync request shown above will be sent once to this Dot.","\r\n\r\nТочный запрос синхронизации, показанный выше, будет отправлен этому Доту один раз."):""),L("Confirm Dot","Подтвердите Дота"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);if(answer!=DialogResult.OK)return;string current,now;Uri selected=Current();if(!PortableConfig.TrySelection(selected,navigationReady,true,out current,out now)||current!=before||now!=canonical||!PortableConfig.ReopenSelectionAllowed(existing,now,PortableConfig.Url)){RefreshCandidate();return;}if(!existing&&!PortableConfig.SaveSelection(selected,false,false)){status.Text=L("Could not save your selection. Try again.","Не удалось сохранить выбор. Попробуйте ещё раз.");return;}confirming=true;select.Enabled=false;petSync.Enabled=false;
  if(wantsSync){
   string result=await SyncPetOnce(canonical,navigationId);
   if(IsDisposed||Disposing)return;
   if(result=="sent"){status.Text=L("Request submitted; waiting for your Dot.","Запрос отправлен, ожидаем ответа Дота.");await System.Threading.Tasks.Task.Delay(1300);if(IsDisposed||Disposing)return;}else MessageBox.Show(this,L("Pet sync could not be confirmed. No automatic retry will occur. Check the selected chat for the draft or request, then use Pet artwork → Sync through your Dot or import a PNG atlas.","Не удалось подтвердить синхронизацию питомца. Автоповтора не будет. Проверьте черновик или запрос в выбранном чате, затем воспользуйтесь «Питомец → Синхронизировать через Дота» или импортом PNG-атласа."),"Doter",MessageBoxButtons.OK,MessageBoxIcon.Information);
  }
  DialogResult=DialogResult.OK;}
 async System.Threading.Tasks.Task<string> SyncPetOnce(string expected,ulong nav){
  string slot="__doterPetSync_"+Guid.NewGuid().ToString("N");var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
  string request=petSyncPreview.Text; // exactly the text the user approved
  Func<bool> current=()=>{string id,canonical;return !IsDisposed&&!Disposing&&navigationId==nav&&PortableConfig.TrySelection(Current(),navigationReady,true,out id,out canonical)&&canonical==expected;};
  Func<string,System.Threading.Tasks.Task<string>> execute=async action=>{
   if(!current())return "unavailable";
   try{
    long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+1200;
    string js=PortableConfig.Script(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pet-sync.js")).Replace("__DOTER_SYNC_ACTION__",serializer.Serialize(action)).Replace("__DOTER_SYNC_SLOT__",serializer.Serialize(slot)).Replace("__DOTER_SYNC_REQUEST__",serializer.Serialize(request)).Replace("__DOTER_SYNC_DEADLINE__",deadline.ToString(System.Globalization.CultureInfo.InvariantCulture));
    var op=browser.CoreWebView2.ExecuteScriptAsync(js);
    if(await System.Threading.Tasks.Task.WhenAny(op,System.Threading.Tasks.Task.Delay(1300))!=op)return "timeout";
    return serializer.Deserialize<string>(await op);
   }catch{return "unavailable";}
  };
  if(!current())return "unavailable";browser.Focus();
  if(await execute("prepare")!="prepared")return "unavailable";
  await System.Threading.Tasks.Task.Delay(180);
  if(!current())return "unavailable";
  return await execute("commit");
 }
 public static bool Run(bool existingSelection=false){bool fallback;using(var f=new DotOnboarding(existingSelection)){if(f.ShowDialog()==DialogResult.OK)return true;fallback=f.manualRequested;}return !existingSelection&&fallback&&PortableConfig.Load(true);}
}
partial class MainWindow : Form {
 static string Url { get { return PortableConfig.Url; } }
 const string NameKey="Local\\DoterPortableV1";
 readonly WebView2 view = new WebView2(); readonly Panel bar=new Panel(); readonly EventWaitHandle toggle; readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer(); bool pin=true,expanded=false,quit=false,auto=true,pending=false,ready=false; int hover=-1; Rectangle[] controls=new Rectangle[3]; ToolTip tooltip=new ToolTip(); ContextMenuStrip menu; ToolStripMenuItem autoItem; DateTime lastWatch=DateTime.MinValue; bool inspecting=false; int tickCount=0; DateTime lastTheme=DateTime.MinValue,lastUsageWidget=DateTime.MinValue,nextUsageRead=DateTime.MinValue,nextUsageHelper=DateTime.MinValue; bool usageSyncing=false; int usageHelperRunning=0,usageSettingsEpoch=0; string usageWidgetStatus=""; DoterThemePalette palette=DoterThemePalette.Read(); string paletteJson=""; bool animating=false,rimPaintPending=false; Rectangle lockedRestoreBounds; DateTime restoreClampUntil=DateTime.MinValue; readonly AnimationIntentQueue animationInputs=new AnimationIntentQueue(); long nextAnimationInputId; AnimationPerf activeNativeCommand; static readonly object animationLogLock=new object();
 RegisteredWaitHandle toggleWait,showWait; Rectangle normalBounds; ModernMenu popover; PetContext activityContext,voiceContext; bool activityHostClosing=false,activityOpenFenced=false; bool voiceOpening=false; readonly bool prewarmMode; int resizeEdges=0; Point resizeStart; Rectangle resizeBounds; bool applyingBounds=false; Rectangle lastSavedBounds; DateTime lastBoundsChange=DateTime.MinValue; readonly EventWaitHandle showEvent=new EventWaitHandle(false,EventResetMode.AutoReset,NameKey+"Show"),voiceEvent=new EventWaitHandle(false,EventResetMode.AutoReset,NameKey+"Voice"),activityEvent=new EventWaitHandle(false,EventResetMode.AutoReset,NameKey+"Activity"); readonly EventWaitHandle exitEvent=new EventWaitHandle(false,EventResetMode.AutoReset,NameKey+"Exit");

 ulong mainNav;int mainEpoch;int watchInstallEpoch=-1;string appliedWebPaletteJson="";
 readonly System.Collections.Generic.Dictionary<string,System.Threading.Tasks.Task<string>> mainOps=new System.Collections.Generic.Dictionary<string,System.Threading.Tasks.Task<string>>();
 bool mainDocumentLoaded,mainRendererExited,mainBrowserExited,mainRendererUnresponsive,mainVoiceIntent,mainActivityIntent,paletteBusy;
 long retryRendererAfter;
 void ResetMainDocument(){
  unchecked{mainEpoch++;}
  mainDocumentLoaded=false;ready=false;watchInstallEpoch=-1;appliedWebPaletteJson="";
  lastWatch=lastTheme=lastUsageWidget=nextUsageRead=DateTime.MinValue;
 }
 string mainWarning="";
 void MainWarning(string value){if(mainWarning==value)return;mainWarning=value;if(!bar.IsDisposed){bar.Invalidate();tooltip.SetToolTip(bar,value);}}
 bool CurrentMain(int epoch){
  return !quit&&!IsDisposed&&!Disposing&&epoch==mainEpoch&&!mainRendererExited&&!mainBrowserExited&&view.CoreWebView2!=null&&IsUsageRoute(view.Source);
 }
 async System.Threading.Tasks.Task<string> MainJs(string lane,string script,int epoch){
  if(!CurrentMain(epoch))throw new OperationCanceledException();
  System.Threading.Tasks.Task<string> previous;
  if(mainOps.TryGetValue(lane,out previous)&&!previous.IsCompleted)throw new OperationCanceledException();
  var op=view.CoreWebView2.ExecuteScriptAsync(script);mainOps[lane]=op;
  // WhenAny does not cancel COM. Retain the lane until its native operation settles.
  using(var delay=new CancellationTokenSource()){
   var timeout=System.Threading.Tasks.Task.Delay(lane=="voice-probe"?1300:3000,delay.Token);
   if(await System.Threading.Tasks.Task.WhenAny(op,timeout)!=op){
    ObserveMainFault(op);if(CurrentMain(epoch)){mainRendererUnresponsive=true;MainWarning("WebView stalled: restart Doter after ending calls");}throw new TimeoutException();
   }
   delay.Cancel();
  }
  var result=await op;if(!CurrentMain(epoch))throw new OperationCanceledException();return result;
 }
 static async void ObserveMainFault(System.Threading.Tasks.Task<string> task){try{await task;}catch{}}
 void MainFailed(object sender,CoreWebView2ProcessFailedEventArgs failure){
  if(quit||IsDisposed||Disposing)return;
  var kind=failure.ProcessFailedKind;
  if(kind==CoreWebView2ProcessFailedKind.RenderProcessUnresponsive){mainRendererUnresponsive=true;MainWarning("WebView stalled: restart Doter after ending calls");return;}
  if(kind!=CoreWebView2ProcessFailedKind.RenderProcessExited&&kind!=CoreWebView2ProcessFailedKind.BrowserProcessExited)return;
  ResetMainDocument();mainOps.Clear();mainRendererExited=true;
  if(kind==CoreWebView2ProcessFailedKind.BrowserProcessExited){mainBrowserExited=true;MainWarning("WebView exited: restart Doter after ending calls");return;}
 }
 void RouteAndRecover(){
  if(voiceEvent.WaitOne(0))mainVoiceIntent=true;
  if(activityEvent.WaitOne(0)){if(activityContext!=null)ToggleActivity();else mainActivityIntent=!mainActivityIntent;}
  if(mainVoiceIntent&&voiceContext!=null&&!voiceContext.IsDisposed&&!voiceContext.VoiceEnded){mainVoiceIntent=false;voiceContext.ShowVoice();}
  if(mainBrowserExited)return;
  if(mainRendererExited){
   if(voiceOpening||(voiceContext!=null&&!voiceContext.IsDisposed&&!voiceContext.VoiceEnded)||(dictation!=null&&dictation.NeedsVisibility))return;
   if(DateTime.UtcNow.Ticks<retryRendererAfter)return;
   retryRendererAfter=DateTime.UtcNow.AddSeconds(15).Ticks;
   try{if(view.CoreWebView2!=null&&IsUsageRoute(view.Source)){view.CoreWebView2.Reload();mainRendererExited=false;mainRendererUnresponsive=false;MainWarning("");}}catch{}
   return;
  }
  if(!mainDocumentLoaded||!CurrentMain(mainEpoch))return;
  if(mainVoiceIntent&&!voiceOpening){mainVoiceIntent=false;OpenPetContext("voice");}
  if(mainActivityIntent){mainActivityIntent=false;OpenPetContext("activity");}
 }
 [StructLayout(LayoutKind.Sequential)] struct R{public int L,T,Rt,B;}
 [StructLayout(LayoutKind.Sequential)] struct MI{public int Size;public R Monitor,Work;public uint Flags;}
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h,uint flags); [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr mon,ref MI info); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out R rect); [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int id,out R rect,int n); [DllImport("user32.dll")] static extern bool ReleaseCapture(); [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int cmd); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c,string n); [DllImport("user32.dll")] static extern bool SetProcessDPIAware(); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int n); [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr h,string name,IntPtr p);
 Icon ownedPetWindowIcon;string petIconMark="";
 void RefreshPetWindowIcon(){
  try{
   string data=PortableConfig.Data;using(var lease=PetAssetMutex.TryAcquire(data,0)){if(lease==null)return;string custom=Path.Combine(data,"pet-icon.ico"),fallback=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Doter.ico");
   string source=File.Exists(Path.Combine(data,"pet-atlas.png"))&&File.Exists(custom)?custom:fallback;
   var info=new FileInfo(source);string mark=source+"|"+(info.Exists?info.LastWriteTimeUtc.Ticks.ToString()+"|"+info.Length.ToString():"missing");
   if(mark==petIconMark)return;
   Icon next;
   if(info.Exists){using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var loaded=new Icon(input))next=(Icon)loaded.Clone();}
   else next=(Icon)SystemIcons.Application.Clone();
   var old=ownedPetWindowIcon;Icon=next;ownedPetWindowIcon=next;petIconMark=mark;if(old!=null)old.Dispose();
   }
  }catch{}
 }
 MainWindow(EventWaitHandle e,bool background){toggle=e;prewarmMode=background;if(background)Opacity=0;Text="Doter";RefreshPetWindowIcon();FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;MinimumSize=new Size(360,440);BackColor=palette.SurfaceColor;TopMost=true;DoubleBuffered=true;var area=Screen.FromPoint(Cursor.Position).WorkingArea;normalBounds=LoadBounds(new Rectangle(area.Right-480,area.Bottom-740,460,720));Bounds=normalBounds;lastSavedBounds=normalBounds;Padding=new Padding(6,4,6,6);bar.Height=30;bar.Dock=DockStyle.Top;bar.BackColor=BackColor;bar.Paint+=PaintBar;bar.MouseMove+=(s,a)=>{int i=Hit(a.Location);if(i!=hover){hover=i;bar.Cursor=i<0?Cursors.SizeAll:Cursors.Hand;tooltip.SetToolTip(bar,i<0&&mainWarning.Length!=0?mainWarning:i==0?"Настройки":i==1?"Поверх других окон":i==2?"Скрыть окно":"");bar.Invalidate();}};bar.MouseLeave+=(s,a)=>{hover=-1;bar.Invalidate();};bar.MouseDown+=(s,a)=>{if(a.Button==MouseButtons.Left&&Hit(a.Location)<0){restoreClampUntil=DateTime.MinValue;ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);SaveBounds();}};bar.MouseUp+=(s,a)=>{if(a.Button!=MouseButtons.Left)return;switch(Hit(a.Location)){case 0:OpenMenu();break;case 1:pin=!pin;TopMost=pin;bar.Invalidate();break;case 2:CloseAnimated();break;}};menu=new ContextMenuStrip();menu.ShowImageMargin=false;menu.ShowCheckMargin=true;menu.BackColor=Color.FromArgb(35,35,37);menu.ForeColor=Color.FromArgb(230,230,231);menu.Renderer=new DarkRenderer();autoItem=new ToolStripMenuItem("Автопоказ новых сообщений",null,(ss,aa)=>{auto=!auto;pending=false;RefreshMenu();});menu.Items.AddRange(new ToolStripItem[]{autoItem,new ToolStripSeparator(),new ToolStripMenuItem("Открыть чат Doter",null,(ss,aa)=>{if(view.CoreWebView2!=null)view.CoreWebView2.Navigate(Url);}),new ToolStripMenuItem("Выйти из приложения",null,(ss,aa)=>{quit=true;Close();})});bar.MouseClick+=(ss,aa)=>{if(aa.Button==MouseButtons.Right)OpenMenu();};view.Dock=DockStyle.Fill;view.DefaultBackgroundColor=Color.Black;Controls.Add(view);Controls.Add(bar);Resize+=(s,a)=>{Round();bar.Invalidate();if(!applyingBounds&&!animating && DateTime.UtcNow>=restoreClampUntil&&!IsIconic(Handle))lastBoundsChange=DateTime.UtcNow;};LocationChanged+=(s,a)=>{if(!applyingBounds&&!animating && DateTime.UtcNow>=restoreClampUntil&&!IsIconic(Handle))lastBoundsChange=DateTime.UtcNow;};MouseDown+=ResizeMouseDown;MouseMove+=ResizeMouseMove;MouseUp+=ResizeMouseUp;MouseLeave+=(s,a)=>{if(resizeEdges==0)Cursor=Cursors.Default;};Shown+=async(s,a)=>{if(prewarmMode){DisableNativeAnimation();ShowWindow(Handle,7);Opacity=1;EnableNativeAnimation();}try{var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(PortableConfig.Data,"WebProfile"));await view.EnsureCoreWebView2Async(env);view.CoreWebView2.Settings.AreDefaultContextMenusEnabled=true;view.CoreWebView2.Settings.IsStatusBarEnabled=false;view.CoreWebView2.PermissionRequested+=(ss,ee)=>{if(ee.PermissionKind==CoreWebView2PermissionKind.Notifications)ee.State=CoreWebView2PermissionState.Deny;};await AttachDictationEvents();view.CoreWebView2.ProcessFailed+=MainFailed;view.CoreWebView2.WebMessageReceived+=Message;view.CoreWebView2.NavigationStarting+=(ss,ee)=>{mainNav=ee.NavigationId;ResetMainDocument();};view.CoreWebView2.NavigationCompleted+=async(ss,ee)=>{if(ee.NavigationId!=mainNav||!ee.IsSuccess)return;mainDocumentLoaded=true;mainRendererUnresponsive=false;MainWarning("");await Inspect();};view.CoreWebView2.SourceChanged+=async(ss,ee)=>{await Inspect();};view.CoreWebView2.Navigate(Url);}catch(Exception ex){File.WriteAllText(Path.Combine(PortableConfig.Data,"error.txt"),ex.GetType().Name);}};timer.Interval=180;timer.Tick+=async(s,a)=>{if(exitEvent.WaitOne(0)){quit=true;SaveBounds();Close();return;}if(lastBoundsChange!=DateTime.MinValue&&DateTime.UtcNow-lastBoundsChange>TimeSpan.FromMilliseconds(350)){lastBoundsChange=DateTime.MinValue;SaveBounds();}RouteAndRecover();bool visibleNow=Visible&&!IsIconic(Handle);if(++tickCount%(visibleNow?10:100)==0)RefreshPetWindowIcon();if(!animating&&pending&&auto&&!Fullscreen()){pending=false;Pop();}if(mainBrowserExited||mainRendererExited||!mainDocumentLoaded)return;if(tickCount%20==0){await Inspect();await SyncPalette();}if(visibleNow&&ready)await SyncUsage(false);};timer.Start();Round();SetupDictation();}
 protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SetProp(Handle,"DoterPortableWindow",new IntPtr(1));StartAnimationInput();EnableNativeAnimation();try{string guard=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DoterBannerGuard.exe");if((PortableConfig.Guard||File.Exists(Path.Combine(PortableConfig.Data,"banner-lease.txt")))&&File.Exists(guard))Process.Start(new ProcessStartInfo(guard,PortableConfig.Guard?Process.GetCurrentProcess().Id.ToString():"--restore"){UseShellExecute=false,CreateNoWindow=true});}catch{}}
 // Real overlapped window style, full-client custom frame. Shell recognizes native minimize/restore.
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int index);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr hwnd,int index,int value);
 [StructLayout(LayoutKind.Sequential)]struct NativeWindowPos{public IntPtr hwnd,after;public int x,y,cx,cy;public uint flags;}
 void EnsureNativeFrameStyle(){
  int old=GetWindowLong(Handle,-16);
  int style=(old&unchecked((int)~0x80000000u))|0x00CE0000;style&=~0x00010000;
  if(style!=old){SetWindowLong(Handle,-16,style);SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,0x0037);}
 }
 // Full-client WM_NCCALCSIZE means WinForms must not add standard nonclient size during layout/restore.
 protected override Size SizeFromClientSize(Size clientSize){return clientSize;}
 // The real caption/minimize style is needed by shell animation; all pixels remain custom-client.
 // Suppress legacy/themed nonclient bevel rendering without changing system activation or DWM animation.
 void ScheduleRimPaint(){
  if(rimPaintPending||!IsHandleCreated||IsDisposed||IsIconic(Handle))return;
  rimPaintPending=true;
  try{BeginInvoke(new Action(()=>{
   rimPaintPending=false;if(IsDisposed||!IsHandleCreated||IsIconic(Handle))return;
   int w=ClientSize.Width,h=ClientSize.Height,e=9;
   if(w<2*e||h<2*e)return;
   Invalidate(new Rectangle(0,0,w,e),false);Invalidate(new Rectangle(0,h-e,w,e),false);
   Invalidate(new Rectangle(0,e,e,h-2*e),false);Invalidate(new Rectangle(w-e,e,e,h-2*e),false);
   if(!bar.IsDisposed)bar.Invalidate();
  }));}catch(InvalidOperationException){rimPaintPending=false;}
 }
 protected override void WndProc(ref System.Windows.Forms.Message m){
  if(SettingsBusy&&m.Msg==0x0112&&(m.WParam.ToInt64()&0xfff0)==0xF020){m.Result=IntPtr.Zero;return;}
  if(m.Msg==0x0112&&(m.WParam.ToInt64()&0xfff0)==0xF020&&activeNativeCommand==null&&!quit&&dictation!=null&&dictation.NeedsVisibility){m.Result=IntPtr.Zero;if(!animating)CloseAnimated();return;}
  if(m.Msg==0x0312 && IsDictationHotkey(m.WParam.ToInt32(),m.LParam.ToInt32())){ToggleDictation();return;}
  if(m.Msg==0x0085||m.Msg==0x00AE||m.Msg==0x00AF){m.Result=IntPtr.Zero;ScheduleRimPaint();return;}
  if(m.Msg==0x0086){
   // -1 is the documented DefWindowProc WM_NCACTIVATE contract: update active state but do not repaint NC.
   IntPtr old=m.LParam;m.LParam=new IntPtr(-1);DefWndProc(ref m);m.LParam=old;
   ScheduleRimPaint();return;
  }
  if(m.Msg==0x0083){m.Result=IntPtr.Zero;return;}
  if(m.Msg==0x0112 && activeNativeCommand!=null){
   int sc=(int)(m.WParam.ToInt64()&0xfff0);
   if(sc==0xF020||sc==0xF120){
    var perf=activeNativeCommand;
    perf.Received(sc,IsIconic(m.HWnd),WindowState,GetWindowLong(m.HWnd,-16),SystemMenuState(m.HWnd,sc));
    DefWndProc(ref m);
    perf.NativeReturned(IsIconic(Handle),WindowState);
    return;
   }
  }
  if(m.Msg==0x0046 && m.LParam!=IntPtr.Zero && DateTime.UtcNow<restoreClampUntil && !lockedRestoreBounds.IsEmpty){
   base.WndProc(ref m);
   var pos=(NativeWindowPos)Marshal.PtrToStructure(m.LParam,typeof(NativeWindowPos));
   if((pos.flags&1)==0 && pos.cx>=360 && pos.cy>=440){pos.cx=lockedRestoreBounds.Width;pos.cy=lockedRestoreBounds.Height;}
   if((pos.flags&2)==0 && pos.x>-10000 && pos.y>-10000){pos.x=lockedRestoreBounds.X;pos.y=lockedRestoreBounds.Y;}
   Marshal.StructureToPtr(pos,m.LParam,false);return;
  }
  base.WndProc(ref m);
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 bool IsUsageRoute(Uri uri){return PortableConfig.IsTarget(uri);}
 sealed class UsageCopy{public string Json="null";public DateTimeOffset? Updated; }
 static object UsageValue(System.Collections.Generic.Dictionary<string,object> d,string key){object result;return d!=null&&d.TryGetValue(key,out result)?result:null;}
 static DateTimeOffset? UsageDate(object x){
  DateTimeOffset t;string text=x as string;
  if(text==null||text.Length>64||!DateTimeOffset.TryParse(text,System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeUniversal|System.Globalization.DateTimeStyles.AdjustToUniversal,out t))return null;
  return t;
 }
 static System.Collections.Generic.Dictionary<string,object> UsageWindow(object x){
  var d=x as System.Collections.Generic.Dictionary<string,object>;
  object raw=UsageValue(d,"remainingPercent");double percent;object valid=null;
  if((raw is int||raw is long||raw is double||raw is float||raw is decimal)&&Double.TryParse(Convert.ToString(raw,System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out percent)&&!Double.IsNaN(percent)&&!Double.IsInfinity(percent)&&percent>=0&&percent<=100)valid=percent;
  var reset=UsageDate(UsageValue(d,"resetAtUtc"));
  return new System.Collections.Generic.Dictionary<string,object>{{"remainingPercent",valid},{"resetAtUtc",reset.HasValue?reset.Value.ToString("o",System.Globalization.CultureInfo.InvariantCulture):null}};
 }
 static UsageCopy ReadUsage(){if(!PortableConfig.Usage)return new UsageCopy();
  var result=new UsageCopy();
  try{
   string path=Path.Combine(PortableConfig.Data,"usage.json");var info=new FileInfo(path);
   if(!info.Exists||info.Length>16384||info.Length<2)return result;
   var serializer=new System.Web.Script.Serialization.JavaScriptSerializer(){MaxJsonLength=16384};
   var d=serializer.DeserializeObject(File.ReadAllText(path,System.Text.Encoding.UTF8)) as System.Collections.Generic.Dictionary<string,object>;
   var t=UsageDate(UsageValue(d,"updatedUtc"));
   if(!t.HasValue||t.Value>DateTimeOffset.UtcNow.AddMinutes(2)||(UsageValue(d,"source") as string)!="Codex app-server account/rateLimits/read")return result;
   var normalized=new System.Collections.Generic.Dictionary<string,object>{{"updatedUtc",t.Value.ToString("o",System.Globalization.CultureInfo.InvariantCulture)},{"source","Codex app-server account/rateLimits/read"},{"fiveHour",UsageWindow(UsageValue(d,"fiveHour"))},{"weekly",UsageWindow(UsageValue(d,"weekly"))}};
   result.Json=serializer.Serialize(normalized);result.Updated=t;
  }catch{}
  return result;
 }
 void WriteUsageWidgetStatus(string status){
  if(status==null||status.Length>8192||status==usageWidgetStatus)return;usageWidgetStatus=status;
 }
 void RefreshUsageIfNeeded(UsageCopy result){
  if(!PortableConfig.Usage||quit||IsDisposed||IsIconic(Handle)||!Visible||DateTime.UtcNow<nextUsageHelper)return;
  if(result.Updated.HasValue&&DateTimeOffset.UtcNow-result.Updated.Value<TimeSpan.FromSeconds(60))return;
  if(Interlocked.CompareExchange(ref usageHelperRunning,1,0)!=0)return;
  nextUsageHelper=DateTime.UtcNow.AddSeconds(120);
  int generation=Volatile.Read(ref usageSettingsEpoch);
  ThreadPool.QueueUserWorkItem(_=>{
   int code=-1;
   try{
    if(PortableConfig.Usage&&generation==Volatile.Read(ref usageSettingsEpoch))code=UsageRefresh.Run()?0:1;
   }catch{}
   finally{
    Interlocked.Exchange(ref usageHelperRunning,0);AnimationLog("usage-refresh-status.log",DateTime.UtcNow.ToString("o")+" exit="+code+Environment.NewLine);
    try{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>{nextUsageRead=DateTime.MinValue;}));}catch(InvalidOperationException){}
   }
  });
 }
 async System.Threading.Tasks.Task SyncUsage(bool force){
  int epoch=mainEpoch;if(usageSyncing||!ready||lastUsageWidget==DateTime.MinValue||view.CoreWebView2==null||!IsUsageRoute(view.Source)||IsIconic(Handle)||!Visible)return;
  if(!force&&DateTime.UtcNow<nextUsageRead)return;
  nextUsageRead=DateTime.UtcNow.AddSeconds(10);usageSyncing=true;
  int generation=Volatile.Read(ref usageSettingsEpoch);
  try{
   var result=await System.Threading.Tasks.Task.Run(()=>ReadUsage());
   if(!CurrentMain(epoch)||generation!=Volatile.Read(ref usageSettingsEpoch))return;
   if(!PortableConfig.Usage)result=new UsageCopy();
   if(quit||IsDisposed||!ready||view.CoreWebView2==null||!IsUsageRoute(view.Source)||IsIconic(Handle)||!Visible)return;
   var status=await MainJs("usage","typeof window.__DoterApplyUsage==='function'?window.__DoterApplyUsage("+result.Json+"):{ready:false,reason:'script-not-ready'}",epoch);
   if(generation==Volatile.Read(ref usageSettingsEpoch)){WriteUsageWidgetStatus(status);RefreshUsageIfNeeded(result);}
  }catch{}
  finally{usageSyncing=false;}
 }
 void InvalidateUsagePreference(){
  Interlocked.Increment(ref usageSettingsEpoch);
  nextUsageRead=nextUsageHelper=DateTime.MinValue;
 }
 async void ApplyUsagePreference(){
  // Drop numbers already visible in the selected Dot immediately when the
  // option is turned off. Stale asynchronous reads cannot reapply those data.
  if(!PortableConfig.Usage&&ready&&view.CoreWebView2!=null&&IsUsageRoute(view.Source)){
   try{await MainJs("usage-clear","typeof window.__DoterApplyUsage==='function'?window.__DoterApplyUsage(null):null",mainEpoch);}catch{}
  }
  try{await SyncUsage(true);}catch{}
 }
 async System.Threading.Tasks.Task SyncPalette(){
  if(paletteBusy)return;paletteBusy=true;int epoch=mainEpoch;try{
  var next=DoterThemePalette.Read();var json=next.Json();bool changed=json!=paletteJson;
  if(changed){
   paletteJson=json;palette=next;BackColor=palette.SurfaceColor;bar.BackColor=palette.SurfaceColor;bar.Invalidate();
   if(popover!=null&&!popover.IsDisposed){popover.BackColor=palette.ElevatedColor;popover.Invalidate();}
  }
  if(!ready||view.CoreWebView2==null||!IsUsageRoute(view.Source)||!Visible||IsIconic(Handle))return;
  try{
   // Native config equality does not prove that the local WebView CSS survived SPA navigation.
   string probe=await MainJs("palette","(()=>{const p=window.__DoterDesktopPalette||{},s=getComputedStyle(document.documentElement);return !!document.getElementById('doter-desktop-theme')&&typeof window.__DoterApplyTheme==='function'&&s.getPropertyValue('--doter-surface').trim()===p.surface&&s.getPropertyValue('--doter-accent').trim()===p.accent&&s.getPropertyValue('--app-color-text-foreground').trim()===p.ink})()",epoch);
   if(appliedWebPaletteJson!=json||probe!="true"){
    string applied=await MainJs("palette",palette.Script(),epoch);
    if(applied=="true")appliedWebPaletteJson=json;
    if(applied!="true"){
     string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme.js");
     if(File.Exists(file)){string result=await MainJs("palette",PortableConfig.Script(file),epoch);if(result=="true"){lastTheme=File.GetLastWriteTimeUtc(file);appliedWebPaletteJson=json;}}
    }
   }
  }catch{}
  }finally{paletteBusy=false;}
 }
 async System.Threading.Tasks.Task Inspect(){int epoch=mainEpoch;if(!mainDocumentLoaded||inspecting||view.CoreWebView2==null||view.Source==null)return;Uri uri;if(!Uri.TryCreate(view.Source.ToString(),UriKind.Absolute,out uri)){ready=false;return;}bool match=IsUsageRoute(uri);if(!match){ready=false;lastWatch=DateTime.MinValue;lastTheme=DateTime.MinValue;lastUsageWidget=DateTime.MinValue;nextUsageRead=DateTime.MinValue;return;}var watchFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"watch.js");var writeTime=File.Exists(watchFile)?File.GetLastWriteTimeUtc(watchFile):DateTime.MinValue;var themeFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme.js");var themeTime=File.Exists(themeFile)?File.GetLastWriteTimeUtc(themeFile):DateTime.MinValue;var usageFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"usage-widget.js");var usageTime=File.Exists(usageFile)?File.GetLastWriteTimeUtc(usageFile):DateTime.MinValue;if(ready&&writeTime==lastWatch&&themeTime==lastTheme&&usageTime==lastUsageWidget)return;inspecting=true;try{await System.Threading.Tasks.Task.Delay(1600);if(!CurrentMain(epoch))return;if(File.Exists(watchFile)&&(!ready||lastWatch!=writeTime)){string wres;watchInstallEpoch=epoch;try{wres=await MainJs("inspect",PortableConfig.Script(watchFile),epoch);}finally{if(watchInstallEpoch==epoch)watchInstallEpoch=-1;}if(wres.Contains("\"armed\":true")){lastWatch=writeTime;ready=true;}else{ready=false;return;}}if(!CurrentMain(epoch))return;if(File.Exists(themeFile)&&lastTheme!=themeTime){await MainJs("inspect",palette.Script(),epoch);if(!CurrentMain(epoch))return;await MainJs("inspect",PortableConfig.Script(themeFile),epoch);lastTheme=themeTime;}if(File.Exists(usageFile)&&usageTime!=lastUsageWidget&&IsUsageRoute(view.Source)){var uw=await MainJs("inspect",PortableConfig.Script(usageFile),epoch);WriteUsageWidgetStatus(uw);lastUsageWidget=usageTime;nextUsageRead=DateTime.MinValue;await SyncUsage(true);}}catch(OperationCanceledException){}catch(Exception ex){if(!CurrentMain(epoch))return;try{File.WriteAllText(Path.Combine(PortableConfig.Data,"inspect-error.txt"),ex.GetType().Name);}catch{}}finally{inspecting=false;}}
 void Message(object sender,CoreWebView2WebMessageReceivedEventArgs e){Uri incoming;if((!ready&&watchInstallEpoch!=mainEpoch)||!mainDocumentLoaded||mainRendererExited||mainBrowserExited||!Uri.TryCreate(e.Source,UriKind.Absolute,out incoming)||!IsUsageRoute(incoming))return;string msg;try{msg=e.TryGetWebMessageAsString();}catch{return;}if(msg=="doter:watch-ready"){TryWriteState("watch-ready.txt",DateTime.Now.ToString("o"));return;}if(msg=="doter:running"){TryWriteState("pet-status.txt","running");return;}if(msg!="doter:incoming")return;TryWriteState("pet-status.txt","idle");bool fs=Fullscreen();AnimationLog("incoming-events.log",DateTime.Now.ToString("o")+" fullscreen="+fs+" auto="+auto+Environment.NewLine);if(!auto)return;pending=true;if(!fs){pending=false;Pop();}}
 bool Fullscreen(){IntPtr h=GetForegroundWindow();if(h==IntPtr.Zero||h==Handle)return false;var s=new System.Text.StringBuilder(100);GetClassName(h,s,s.Capacity);if(s.ToString()=="Progman"||s.ToString()=="WorkerW"||s.ToString()=="Shell_TrayWnd")return false;var m=MonitorFromWindow(h,2);var i=new MI();i.Size=Marshal.SizeOf(typeof(MI));if(!GetMonitorInfo(m,ref i))return false;R r;if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(R)))!=0&&!GetWindowRect(h,out r))return false;return r.L<=i.Monitor.L+2&&r.T<=i.Monitor.T+2&&r.Rt>=i.Monitor.Rt-2&&r.B>=i.Monitor.B-2;}
 void Pop(){if(SettingsBusy)return;if(!Visible||IsIconic(Handle))OpenAnimated(false);else SetWindowPos(Handle,pin?new IntPtr(-1):IntPtr.Zero,0,0,0,0,0x0013);}

 async System.Threading.Tasks.Task OpenAction(string action){if(view.CoreWebView2==null||!ready)return;await System.Threading.Tasks.Task.Delay(300);if(!IsUsageRoute(view.Source))return;string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,action+".js");if(File.Exists(file))try{await view.CoreWebView2.ExecuteScriptAsync(PortableConfig.Script(file));}catch{} }

 void ForgetActivity(PetContext context){if(object.ReferenceEquals(activityContext,context))activityContext=null;}
 void FenceUncertainActivity(PetContext context){if(activityContext==null||object.ReferenceEquals(activityContext,context))activityOpenFenced=true;}
 void ActivityContextFailure(Exception ex){if(quit||activityHostClosing||IsDisposed||Disposing)return;try{File.WriteAllText(Path.Combine(PortableConfig.Data,"context-error.txt"),ex.GetType().Name);}catch{}}
 void ToggleActivity(){
  // Modeless close uses the captured instance even after main navigation.
  if(activityContext!=null){activityContext.RequestActivityClose();return;}
  if(activityHostClosing||activityOpenFenced||quit||IsDisposed||Disposing||view.CoreWebView2==null||!IsUsageRoute(view.Source))return;
  PetContext context=null;
  try{
   context=new PetContext(this,"activity",view.CoreWebView2.Environment,true);
   activityContext=context;
   context.Show();
  }catch(Exception ex){
   // A failed Show can leave a control that never raised FormClosed.
   if(context!=null)context.RequestActivityClose();
   else activityOpenFenced=true;
   ActivityContextFailure(ex);
  }
 }
 async void OpenPetContext(string action){
  if(action=="activity"){ToggleActivity();return;}
  if(view.CoreWebView2==null||!IsUsageRoute(view.Source))return;
  if(voiceContext!=null&&!voiceContext.IsDisposed){if(!voiceContext.VoiceEnded){voiceContext.ShowVoice();return;}voiceContext.Close();}
  if(voiceOpening||quit||!IsUsageRoute(view.Source))return;
  voiceOpening=true;int voiceEpoch=mainEpoch;
  try{
   string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-probe.js");if(!File.Exists(path))return;
   string existing=await MainJs("voice-probe",PortableConfig.Script(path),voiceEpoch);
   if(!CurrentMain(voiceEpoch)){if(!quit&&!IsDisposed&&!mainBrowserExited)mainVoiceIntent=true;return;}
   if(existing=="true"){OpenAnimated(true);TellDictation(PortableConfig.Text("A call is already open in this Dot window.","В этом окне Дота уже открыт звонок."));return;}
   string blocked=null;
   if(existing=="\"conflict\"")blocked="conflict";else if(existing!="false")blocked="error";
   voiceContext=new PetContext(this,"voice",view.CoreWebView2.Environment,true,blocked);voiceContext.Show();
  }catch(OperationCanceledException){if(!quit&&!IsDisposed&&!mainBrowserExited&&voiceEpoch!=mainEpoch)mainVoiceIntent=true;else if(CurrentMain(voiceEpoch)){voiceContext=new PetContext(this,"voice",view.CoreWebView2.Environment,true,"error");voiceContext.Show();}}
  catch(Exception ex){try{File.WriteAllText(Path.Combine(PortableConfig.Data,"voice-context-error.txt"),ex.GetType().Name);}catch{}if(!quit&&!IsDisposed&&!mainBrowserExited&&voiceEpoch!=mainEpoch){mainVoiceIntent=true;return;}if(CurrentMain(voiceEpoch)){voiceContext=new PetContext(this,"voice",view.CoreWebView2.Environment,true,"error");voiceContext.Show();}}
  finally{voiceOpening=false;}
 }
 class PetContext:Form{readonly MainWindow owner;readonly CoreWebView2Environment env;readonly WebView2 web=new WebView2();readonly Panel head=new Panel();readonly Label loading=new Label();readonly Panel voiceLoadingHost=new Panel();readonly Button voiceAbort=new Button();readonly System.Windows.Forms.Timer wait=new System.Windows.Forms.Timer();bool clicked=false,busy=false,wanted,loaded=false;int attempts=0;public readonly string Action;
 bool activityClosing=false,activityCleanupStarted=false,activityResourcesReleased=false,activityDisposeAttempted=false,activityDisposeComplete=false;
 readonly VoiceAttempt voiceAttempt=new VoiceAttempt(); bool voiceEverPacked=false,voiceEnded=false,voiceEverShown=false,voiceScriptInstalled=false,voiceStartPending=false,voiceEndRequested=false,voicePackedLayout=false; int voiceCardRadius=17; DateTime lastVoicePackWrite=DateTime.MinValue,nextVoicePackCheck=DateTime.MinValue;
 int voiceIdlePolls=0;string voicePaletteJson="",voiceStatusJson="",voiceIssuedUri,lastVoiceUri;long voiceDocumentEpoch;
 public bool VoiceEnded{get{return voiceEnded;}}
 public PetContext(MainWindow o,string action,CoreWebView2Environment e,bool display,string initialFailure=null){voiceAttempt.Observe(false,false,initialFailure);owner=o;Action=action;env=e;wanted=display;try{if(!display)Opacity=0;Text=action=="voice"?"Звонок Doter":"Активность Doter";FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;TopMost=true;BackColor=o.palette.SurfaceColor;Size=new Size(action=="voice"?340:360,action=="voice"?150:610);Padding=new Padding(1);head.Dock=DockStyle.Top;head.Height=33;head.BackColor=o.palette.SurfaceColor;head.Paint+=(ss,aa)=>{aa.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var f=new Font("Segoe UI",10))using(var b=new SolidBrush(o.palette.InkColor))aa.Graphics.DrawString(action=="voice"?"Звонок":"Активность",f,b,14,7);using(var pen=new Pen(o.palette.Blend(o.palette.InkColor,o.palette.SurfaceColor,.3),1.5f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;int x=head.Width-18,y=head.Height/2;aa.Graphics.DrawLine(pen,x-4,y-4,x+4,y+4);aa.Graphics.DrawLine(pen,x+4,y-4,x-4,y+4);}};head.MouseMove+=(ss,aa)=>head.Cursor=aa.X>head.Width-38?Cursors.Hand:Cursors.SizeAll;head.MouseDown+=async(ss,aa)=>{if(aa.X>head.Width-38){if(Action=="activity")RequestActivityClose();else if(Action=="voice")await AbortVoice();else Close();return;}ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);};loading.Dock=DockStyle.Fill;loading.TextAlign=ContentAlignment.MiddleCenter;loading.Font=new Font("Segoe UI",10);loading.ForeColor=o.palette.InkColor;loading.BackColor=o.palette.SurfaceColor;loading.Text=action=="voice"?"Подключаю звонок…":"Открываю Activity…";web.Dock=DockStyle.Fill;web.Visible=false;web.DefaultBackgroundColor=o.palette.SurfaceColor;Controls.Add(web);
 if(Action=="voice"){
  voiceLoadingHost.Dock=DockStyle.Fill;voiceLoadingHost.BackColor=o.palette.SurfaceColor;
  voiceAbort.Dock=DockStyle.Bottom;voiceAbort.Height=34;voiceAbort.Text="Завершить звонок";voiceAbort.Font=new Font("Segoe UI",10);voiceAbort.FlatStyle=FlatStyle.Flat;voiceAbort.FlatAppearance.BorderSize=0;voiceAbort.BackColor=Color.FromArgb(180,45,45);voiceAbort.ForeColor=Color.White;voiceAbort.UseVisualStyleBackColor=false;voiceAbort.Click+=async(s2,a2)=>await AbortVoice();
  voiceLoadingHost.Controls.Add(loading);voiceLoadingHost.Controls.Add(voiceAbort);Controls.Add(voiceLoadingHost);
 }else Controls.Add(loading);
 Controls.Add(head);if(Action=="voice")LayoutVoice();Place();RoundContext();Resize+=(ss,aa)=>{if(Action=="voice")LayoutVoice();RoundContext();};Shown+=async(ss,aa)=>{if(Action=="activity"&&!ActivityAlive())return;if(Action=="voice"&&voiceAttempt.Terminal){ShowVoiceFailure();return;}try{if(Action=="activity")activityClock.Start();await ContextBound(web.EnsureCoreWebView2Async(env),12000,true);if(IsDisposed||voiceEndRequested||Action=="activity"&&!ActivityAlive())return;web.CoreWebView2.Settings.IsStatusBarEnabled=false;web.CoreWebView2.PermissionRequested+=(s2,e2)=>{if(e2.PermissionKind==CoreWebView2PermissionKind.Notifications)e2.State=CoreWebView2PermissionState.Deny;};if(Action=="voice"){
 web.CoreWebView2.WebMessageReceived+=VoiceContextMessage;
 web.CoreWebView2.ProcessFailed+=(s2,e2)=>{if(!IsDisposed&&!voiceEndRequested){voiceAttempt.Timeout();ShowVoiceFailure();}};
 web.CoreWebView2.NavigationCompleted+=(s2,e2)=>{if(!e2.IsSuccess&&!IsDisposed&&!voiceEndRequested){voiceAttempt.Timeout();ShowVoiceFailure();}};
 web.CoreWebView2.NavigationStarting+=(s2,e2)=>{voiceDocumentEpoch++;if(voiceAttempt.Issued){if(!voiceEndRequested&&!voiceAttempt.Terminal){voiceAttempt.RouteChanged();ShowVoiceFailure();}return;}voiceScriptInstalled=false;lastVoicePackWrite=DateTime.MinValue;voicePaletteJson="";HideVoiceContent(clicked?"Восстанавливаю панель звонка…":"Подключаю звонок…");};
 web.CoreWebView2.SourceChanged+=(s2,e2)=>{string uri=web.Source==null?null:web.Source.AbsoluteUri;if(e2.IsNewDocument||uri!=lastVoiceUri)voiceDocumentEpoch++;lastVoiceUri=uri;if(voiceAttempt.Issued&&(e2.IsNewDocument||web.Source==null||web.Source.AbsoluteUri!=voiceIssuedUri)){if(!voiceEndRequested&&!voiceAttempt.Terminal){voiceAttempt.RouteChanged();ShowVoiceFailure();}return;}if(!Exact()){voiceScriptInstalled=false;lastVoicePackWrite=DateTime.MinValue;HideVoiceContent(clicked?"Восстанавливаю панель звонка…":"Подключаю звонок…");}};
 }else if(Action=="activity"){
  web.CoreWebView2.ProcessFailed+=(s3,e3)=>{var k=e3.ProcessFailedKind.ToString();if(k=="BrowserProcessExited"||k=="RenderProcessExited"||k=="RenderProcessUnresponsive")FailActivity(new InvalidOperationException("Activity renderer unavailable"));};
  web.CoreWebView2.NavigationStarting+=(s3,e3)=>{activityEpoch++;activityNavId=e3.NavigationId;clicked=false;};
  web.CoreWebView2.NavigationCompleted+=(s3,e3)=>{if(e3.NavigationId==activityNavId&&!e3.IsSuccess)FailActivity(new InvalidOperationException("Activity navigation failed"));};
 }if(Action=="activity"&&!ActivityAlive())return;web.CoreWebView2.Navigate(Url);if(Action=="activity"&&!ActivityAlive())return;wait.Interval=180;wait.Tick+=async(s2,a2)=>await Tick();wait.Start();}catch(Exception ex){if(Action=="activity"){FailActivity(ex);return;}if(Action=="voice"&&!IsDisposed){voiceAttempt.Timeout();ShowVoiceFailure();}else loading.Text="Не удалось открыть панель";SafeContextLog("context-error.txt",ex.GetType().Name);}};}catch{
  if(Action=="activity"){
   try{Dispose();}catch(Exception cleanup){owner.FenceUncertainActivity(this);owner.ActivityContextFailure(cleanup);}
   if(!activityDisposeComplete||!activityResourcesReleased||!IsDisposed)owner.FenceUncertainActivity(this);
  }
  throw;
 }}

 readonly Stopwatch activityClock=new Stopwatch();long activityEpoch;ulong activityNavId;bool activityFailed;
 // Leave the timed-out task detached from the form; observe only its eventual fault.
 static void ObserveLate(System.Threading.Tasks.Task op){
  op.ContinueWith(t=>{var ignored=t.Exception;},System.Threading.CancellationToken.None,System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted|System.Threading.Tasks.TaskContinuationOptions.ExecuteSynchronously,System.Threading.Tasks.TaskScheduler.Default);
 }
 System.Threading.Tasks.Task contextPending,contextInit;
 bool ContextPending(){return contextPending!=null&&!contextPending.IsCompleted;}
 async System.Threading.Tasks.Task ContextBound(System.Threading.Tasks.Task op,int ms,bool initializing=false){
  contextPending=op;if(initializing)contextInit=op;
  using(var stop=new System.Threading.CancellationTokenSource()){
   var delay=System.Threading.Tasks.Task.Delay(ms,stop.Token);
   if(await System.Threading.Tasks.Task.WhenAny(op,delay)!=op){ObserveLate(op);throw new TimeoutException("Context operation timed out");}
   stop.Cancel();await op;
  }
 }
 async System.Threading.Tasks.Task<string> ActivityPage(string script,long epoch){
  if(!ActivityAlive()||epoch!=activityEpoch||!Exact())throw new OperationCanceledException();
  var op=web.CoreWebView2.ExecuteScriptAsync(script);try{await ContextBound(op,2500);}catch(TimeoutException){throw;}catch{if(!ActivityAlive()||epoch!=activityEpoch)throw new OperationCanceledException();throw;}
  if(!ActivityAlive()||epoch!=activityEpoch||!Exact())throw new OperationCanceledException();
  return await op;
 }
 void FailActivity(Exception ex){
  if(!ActivityAlive())return;
  activityFailed=true;wait.Stop();owner.ActivityContextFailure(ex);
  // Never dispose a controller synchronously in its own WebView2 callback.
  try{BeginInvoke(new Action(()=>RequestActivityClose()));}catch(InvalidOperationException){if(!IsDisposed&&!Disposing)owner.FenceUncertainActivity(this);}
 }
 bool ActivityAlive(){return Action=="activity"&&!activityFailed&&!activityClosing&&!IsDisposed&&!Disposing&&!owner.activityHostClosing&&!owner.activityOpenFenced&&!owner.quit&&!owner.IsDisposed&&!owner.Disposing&&object.ReferenceEquals(owner.activityContext,this);}
 void BeginActivityClose(){if(Action!="activity"||activityClosing)return;activityClosing=true;wanted=false;wait.Stop();}
 public void RequestActivityClose(){
  if(Action!="activity"||activityClosing||IsDisposed||Disposing)return;
  try{BeginActivityClose();Close();}
  catch(Exception ex){owner.ActivityContextFailure(ex);}
  finally{
   // Close on an unshown/failed form may not raise FormClosed. No second
   // disposal attempt after an uncertain base.Dispose.
   if(!activityDisposeAttempted&&!IsDisposed&&!Disposing)try{Dispose();}catch(Exception ex){owner.ActivityContextFailure(ex);}
   if(!activityDisposeComplete)owner.FenceUncertainActivity(this);
  }
 }
 void ReleaseActivity(){
  if(Action!="activity"||activityCleanupStarted)return;
  activityCleanupStarted=true;
  if(contextInit!=null&&!contextInit.IsCompleted)owner.FenceUncertainActivity(this);
  Exception failure=null;
  try{BeginActivityClose();}catch(Exception ex){failure=ex;}
  try{wait.Dispose();}catch(Exception ex){if(failure==null)failure=ex;}
  try{Controls.Remove(web);}catch(Exception ex){if(failure==null)failure=ex;}
  try{web.Dispose();}catch(Exception ex){if(failure==null)failure=ex;}
  activityResourcesReleased=failure==null;
  if(failure!=null){owner.FenceUncertainActivity(this);owner.ActivityContextFailure(failure);}
 }
 protected override void Dispose(bool disposing){
  if(!disposing||Action!="activity"){if(disposing&&Action=="voice")ReleaseVoiceTimer();base.Dispose(disposing);return;}
  // Do not complete or clear on recursive Dispose or after an uncertain attempt.
  if(activityDisposeAttempted)return;
  activityDisposeAttempted=true;
  try{
   try{ReleaseActivity();}finally{base.Dispose(disposing);}
   activityDisposeComplete=activityResourcesReleased&&IsDisposed;
  }finally{
   if(activityDisposeComplete)owner.ForgetActivity(this);
   else owner.FenceUncertainActivity(this);
  }
 }
 static void SafeContextLog(string file,string metadata){try{File.WriteAllText(Path.Combine(PortableConfig.Data,file),metadata);}catch{}}
 void Place(){try{string p=Path.Combine(PortableConfig.Data,"pet-anchor.json");var raw=File.ReadAllText(p);Func<string,int> val=k=>int.Parse(System.Text.RegularExpressions.Regex.Match(raw,"\\\""+k+"\\\"\\s*:\\s*(-?\\d+)").Groups[1].Value);int x=val("x"),y=val("y"),w=val("w"),h=val("h");var a=Screen.FromPoint(new Point(x+w/2,y+h/2)).WorkingArea;int left=x+w/2<a.Left+a.Width/2?x+w+12:x-Width-12;Location=new Point(Math.Max(a.Left+5,Math.Min(left,a.Right-Width-5)),Math.Max(a.Top+5,Math.Min(y+h/2-Height/2,a.Bottom-Height-5)));}catch{var a=Screen.FromPoint(Cursor.Position).WorkingArea;Location=new Point(a.Right-Width-24,a.Bottom-Height-24);}SafeContextLog("context-position.txt",Action+" "+Bounds);}
 Size lastRegionSize=Size.Empty;int lastRegionRadius=-1;
 void RoundContext(){
  int radius=Action=="voice"&&voicePackedLayout?voiceCardRadius:17;
  radius=Math.Max(0,Math.Min(radius,Math.Min(Width,Height)/2-1));
  if(lastRegionSize==Size&&lastRegionRadius==radius)return;
  lastRegionSize=Size;lastRegionRadius=radius;
  if(radius==0){Region=new Region(new Rectangle(0,0,Width,Height));return;}
  using(var q=Pill(new Rectangle(0,0,Width,Height),radius))Region=new Region(q);
 }
 // Explicit local geometry: unlike overlapping Dock.Fill controls, this preserves
 // the full native card. In packed mode there is no titlebar, inset or outer window.
 void LayoutVoice(){
  if(Action!="voice"||IsDisposed)return;
  head.Dock=DockStyle.None;web.Dock=DockStyle.None;voiceLoadingHost.Dock=DockStyle.None;
  int inset=voicePackedLayout?0:1,header=voicePackedLayout?0:33;
  int w=Math.Max(1,ClientSize.Width-inset*2),h=Math.Max(1,ClientSize.Height-inset*2-header);
  head.Visible=!voicePackedLayout;head.Bounds=new Rectangle(inset,inset,w,header);
  var body=new Rectangle(inset,inset+header,w,h);web.Bounds=body;voiceLoadingHost.Bounds=body;
  loading.Dock=DockStyle.None;voiceAbort.Dock=DockStyle.None;
  int buttonHeight=Math.Min(34,Math.Max(1,h-8));
  voiceAbort.Bounds=new Rectangle(8,Math.Max(0,h-buttonHeight-6),Math.Max(1,w-16),buttonHeight);
  loading.Bounds=new Rectangle(0,0,w,Math.Max(1,h-buttonHeight-8));
 }
 [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
 void VoiceContextMessage(object sender,CoreWebView2WebMessageReceivedEventArgs e){
  Uri src;if(Action!="voice"||IsDisposed||!loaded||!voicePackedLayout||voiceEnded||voiceEndRequested||
    !Uri.TryCreate(e.Source,UriKind.Absolute,out src)||!owner.IsUsageRoute(src))return;
  string msg;try{msg=e.TryGetWebMessageAsString();}catch{return;}
  if(msg!="doter:voice-drag"||(GetAsyncKeyState(1)&0x8000)==0)return;
  ReleaseCapture();SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
 }
 bool Exact(){return (Action!="activity"||ActivityAlive())&&web.CoreWebView2!=null&&owner.IsUsageRoute(web.Source);}
 async System.Threading.Tasks.Task Tick(){if(busy||ContextPending()||IsDisposed||Action=="activity"&&!ActivityAlive())return;busy=true;try{if(Action=="voice"){await TickVoice();return;}if(activityClock.ElapsedMilliseconds>=20000){FailActivity(new TimeoutException("Activity not ready"));return;}long epoch=activityEpoch;if(!Exact())return;var theme=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme.js");if(!clicked){if(File.Exists(theme)){await ActivityPage(owner.palette.Script(),epoch);if(!Exact())return;await ActivityPage(PortableConfig.Script(theme),epoch);if(Action=="activity"&&!Exact())return;}string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Action+".js");if(!File.Exists(file))throw new FileNotFoundException("Missing Activity script");var r=await ActivityPage(PortableConfig.Script(file),epoch);if(!Exact()||r!="true")return;clicked=true;}
 if(Action=="activity"){string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"activity-context.js");if(!File.Exists(path))throw new FileNotFoundException("Missing Activity context");string r=await ActivityPage(PortableConfig.Script(path),epoch);if(Exact()&&r.Contains("\"packed\":true")){Reveal();}}}catch(OperationCanceledException){return;}catch(Exception ex){if(Action=="activity"){FailActivity(ex);return;}if(Action=="voice"&&!IsDisposed&&!voiceEndRequested){voiceAttempt.Timeout();ShowVoiceFailure();}SafeContextLog("context-error.txt",ex.GetType().Name);}finally{if(Action!="activity"||ActivityAlive())busy=false;}}
 void HideVoiceContent(string text){
  if(IsDisposed)return;loaded=false;
  web.Visible=false;
  if(voicePackedLayout){voicePackedLayout=false;Padding=new Padding(1);Size=new Size(340,150);}
  loading.Text=text;loading.Visible=true;voiceLoadingHost.Visible=true;head.Visible=true;
  LayoutVoice();RoundContext();voiceLoadingHost.BringToFront();head.BringToFront();
 }
 void ReadVoiceStatus(string status){
  if(status==null||status.Length>8192||status==voiceStatusJson)return;
  voiceStatusJson=status;try{}catch{}
 }
 static bool VoiceBool(System.Collections.Generic.Dictionary<string,object> d,string key){object v;return d!=null&&d.TryGetValue(key,out v)&&v is bool&&(bool)v;}
 static double VoiceNumber(System.Collections.Generic.Dictionary<string,object> d,string key,double fallback){
  object v;double n;return d!=null&&d.TryGetValue(key,out v)&&v!=null&&Double.TryParse(Convert.ToString(v,System.Globalization.CultureInfo.InvariantCulture),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n)?n:fallback;
 }
 void ResizeVoiceToCard(System.Collections.Generic.Dictionary<string,object> result){
  double dpr=Math.Max(.75,Math.Min(3,VoiceNumber(result,"dpr",1)));
  double naturalWidth=Math.Max(220,Math.Min(440,VoiceNumber(result,"naturalWidth",300)));
  double height=VoiceNumber(result,"height",0);if(height<40)height=VoiceNumber(result,"naturalHeight",112);
  height=Math.Max(55,Math.Min(260,height));
  int w=(int)Math.Ceiling(naturalWidth*dpr),h=(int)Math.Ceiling(height*dpr);
  int nextRadius=(int)Math.Round(Math.Max(0,Math.Min(32,VoiceNumber(result,"radius",16)))*dpr);
  if(voicePackedLayout&&Width==w&&Height==h&&voiceCardRadius==nextRadius)return;
  voiceCardRadius=nextRadius;
  if(!voicePackedLayout){voicePackedLayout=true;Padding=System.Windows.Forms.Padding.Empty;}
  if(Width!=w||Height!=h)Size=new Size(w,h);
  LayoutVoice();RoundContext();
 }
 void RevealVoice(){
  if(IsDisposed)return;loaded=true;voicePackedLayout=true;Padding=System.Windows.Forms.Padding.Empty;
  voiceLoadingHost.Visible=false;loading.Visible=false;head.Visible=false;
  try{web.DefaultBackgroundColor=Color.Transparent;}catch{}
  LayoutVoice();RoundContext();web.Visible=true;web.BringToFront();
  if(wanted){if(!voiceEverShown){voiceEverShown=true;Place();Opacity=1;Show();Activate();}else if(!Visible){Place();Opacity=1;Show();}}
  else Hide();
 }
 void ShowVoiceFailure(){
  if(IsDisposed||voiceEnded||voiceEndRequested)return;
  wait.Stop();
  string text=voiceAttempt.State==VoiceAttempt.Phase.Cancelled?PortableConfig.Text("Call was not started. Check the other client, then close this panel and click Call again.","Звонок не начат. Проверьте другой клиент, закройте эту панель и снова нажмите звонок."):voiceAttempt.State==VoiceAttempt.Phase.Conflict?
   PortableConfig.Text("A call is already active. End the other call, close this panel, then try again.","Звонок уже активен. Завершите другой звонок, закройте эту панель и попробуйте снова."):
   PortableConfig.Text("Could not connect to the call. If another call is open, end it, close this panel, then try again.","Не удалось подключиться к звонку. Если другой звонок открыт, завершите его, закройте эту панель и попробуйте снова.");
  HideVoiceContent(text);Size=new Size(340,190);voiceAbort.Text=PortableConfig.Text("Close","Закрыть");voiceAbort.Enabled=true;LayoutVoice();RoundContext();if(wanted&&!Visible){Place();Opacity=1;Show();}
 }
 public void ShowVoice(){
  if(IsDisposed||voiceEnded)return;
  wanted=true;Place();Opacity=1;Show();Activate();
  if(voiceAttempt.Terminal){ShowVoiceFailure();return;}
  if(!wait.Enabled&&web.CoreWebView2!=null)wait.Start();
 }
 async System.Threading.Tasks.Task AbortVoice(){
  // The native fallback is always available while the real call card is not displayable.
  // This method is reached ONLY from the user's labelled End Call button.
  if(IsDisposed||voiceEnded||voiceEndRequested)return;
  bool endLocal=voiceAttempt.CanEndLocal&&web.Source!=null&&web.Source.AbsoluteUri==voiceIssuedUri;voiceAttempt.Close();voiceEndRequested=true;voiceAbort.Enabled=false;loading.Text="Завершаю звонок…";wait.Stop();
  try{
   string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-end-v23.js");
   if(endLocal&&!ContextPending()&&Exact()&&File.Exists(file)){
    long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;
    var end=web.CoreWebView2.ExecuteScriptAsync(PortableConfig.Script(file).Replace("__DOTER_VOICE_END_DEADLINE__",deadline.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    contextPending=end;ObserveLate(end);if(await System.Threading.Tasks.Task.WhenAny(end,System.Threading.Tasks.Task.Delay(1000))==end&&await end=="true")await System.Threading.Tasks.Task.Delay(450);
   }
  }catch{}
  // If the exact native hangup cannot be reached, user still has an explicit local connection close.
  // This closes ONLY this PetContext WebView, not the main host or official ChatGPT.
  if(!IsDisposed){voiceEnded=true;Close();}
 }
 async System.Threading.Tasks.Task<string> VoicePage(string script){
  long epoch=voiceDocumentEpoch;var op=web.CoreWebView2.ExecuteScriptAsync(script);
  try{await ContextBound(op,1600);}catch(TimeoutException){throw;}catch{if(IsDisposed||Disposing||voiceEnded||voiceEndRequested||epoch!=voiceDocumentEpoch)throw new OperationCanceledException();throw;}
  if(IsDisposed||Disposing||voiceEnded||voiceEndRequested||voiceAttempt.Terminal||epoch!=voiceDocumentEpoch||!Exact())throw new OperationCanceledException();
  return await op;
 }
 static async System.Threading.Tasks.Task<OfficialCallDecision.State> CheckOfficialCall(){
  Process helper=null;
  try{
   var info=new ProcessStartInfo(Application.ExecutablePath,"--official-call-preflight"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true};
   helper=Process.Start(info);if(helper==null)return OfficialCallDecision.State.Unknown;
   var output=helper.StandardOutput.ReadLineAsync();
   if(await System.Threading.Tasks.Task.WhenAny(output,System.Threading.Tasks.Task.Delay(1600))!=output)return OfficialCallDecision.State.Unknown;
   string result=await output;
   if(result=="Active")return OfficialCallDecision.State.Active;if(result=="Idle")return OfficialCallDecision.State.Idle;if(result=="Absent")return OfficialCallDecision.State.Absent;
   return OfficialCallDecision.State.Unknown;
  }catch{return OfficialCallDecision.State.Unknown;}
  finally{if(helper!=null){try{if(!helper.HasExited)helper.Kill();}catch{}helper.Dispose();}}
 }
 bool AskUnknownOfficialCall(){
  using(var prompt=new Form{Text=PortableConfig.Text("Check another call","Проверьте другой звонок"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,ClientSize=new Size(410,180),Font=new Font("Segoe UI",10),BackColor=owner.palette.SurfaceColor,ForeColor=owner.palette.InkColor}){
   var note=new Label{Dock=DockStyle.Fill,Padding=new Padding(14),Text=PortableConfig.Text(
    "Doter cannot verify whether ChatGPT Desktop has an active call. Make sure the other call has ended. Starting another call may interrupt it.",
    "Doter не может проверить, активен ли звонок в ChatGPT Desktop. Убедитесь, что другой звонок завершён. Новый звонок может его прервать.")};
   var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(8,5,8,5)};
   var cancel=new Button{Text=PortableConfig.Text("Cancel","Отмена"),AutoSize=true,DialogResult=DialogResult.Cancel};
   var proceed=new Button{Text=PortableConfig.Text("Start anyway","Начать всё равно"),AutoSize=true,DialogResult=DialogResult.OK};
   bar.Controls.Add(cancel);bar.Controls.Add(proceed);prompt.Controls.Add(note);prompt.Controls.Add(bar);prompt.CancelButton=cancel;prompt.AcceptButton=cancel;
   prompt.Shown+=(s,e)=>cancel.Focus();
   return prompt.ShowDialog(this)==DialogResult.OK;
  }
 }
 async System.Threading.Tasks.Task<bool> ConfirmOfficialCallStart(){
  long epoch=voiceDocumentEpoch;string uri=web.Source==null?null:web.Source.AbsoluteUri;
  Func<bool> current=()=>!IsDisposed&&!voiceEndRequested&&!voiceAttempt.Terminal&&Exact()&&OfficialCallDecision.SameContext(epoch,voiceDocumentEpoch,uri,web.Source==null?null:web.Source.AbsoluteUri);
  Func<bool> checkCurrent=()=>{if(current())return true;if(!IsDisposed&&!voiceEndRequested&&!voiceAttempt.Terminal){voiceAttempt.Timeout();ShowVoiceFailure();}return false;};
  var state=await CheckOfficialCall();
  if(!checkCurrent())return false;
  var decision=OfficialCallDecision.Decide(state,false);
  if(decision==OfficialCallDecision.Action.Block){voiceAttempt.Observe(false,false,"conflict");ShowVoiceFailure();return false;}
  if(decision==OfficialCallDecision.Action.Confirm){
   if(!AskUnknownOfficialCall()){voiceAttempt.Cancel();ShowVoiceFailure();return false;}
   if(!checkCurrent())return false;
   // Recheck after the separate consent: a now-confirmed active call is
   // never overridden. This is not a second start dispatch.
   state=await CheckOfficialCall();
   if(!checkCurrent())return false;
   if(OfficialCallDecision.Decide(state,true)==OfficialCallDecision.Action.Block){voiceAttempt.Observe(false,false,"conflict");ShowVoiceFailure();return false;}
  }
  return checkCurrent();
 }
 async System.Threading.Tasks.Task TickVoice(){
  if(voiceEnded||voiceEndRequested||IsDisposed||voiceAttempt.Terminal)return;
  if(!Exact()){HideVoiceContent(clicked?"Восстанавливаю панель звонка…":"Подключаю звонок…");if(++attempts>100){voiceAttempt.Timeout();ShowVoiceFailure();}return;}
  // Local theme is applied only on exact current Dot in this voice-only WebView.
  var theme=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"theme.js");
  string palette=owner.palette.Json();
  if(palette!=voicePaletteJson){
   BackColor=owner.palette.SurfaceColor;head.BackColor=owner.palette.SurfaceColor;head.Invalidate();loading.BackColor=owner.palette.SurfaceColor;loading.ForeColor=owner.palette.InkColor;voiceLoadingHost.BackColor=owner.palette.SurfaceColor;try{web.DefaultBackgroundColor=voicePackedLayout?Color.Transparent:owner.palette.SurfaceColor;}catch{}
   string applied=await VoicePage(owner.palette.Script());
   if(!Exact()||IsDisposed||voiceAttempt.Terminal)return;if(applied!="true"&&File.Exists(theme))await VoicePage(PortableConfig.Script(theme));
   voicePaletteJson=palette;
  }
  string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-context-v24.js");
  if(!voiceScriptInstalled&&!File.Exists(file)){voiceAttempt.Timeout();ShowVoiceFailure();return;}
  string raw;
  DateTime now=DateTime.UtcNow;DateTime packWrite=lastVoicePackWrite;if(!voiceScriptInstalled||now>=nextVoicePackCheck){nextVoicePackCheck=now.AddSeconds(5);packWrite=File.GetLastWriteTimeUtc(file);}if(!voiceScriptInstalled||packWrite!=lastVoicePackWrite){raw=await VoicePage(PortableConfig.Script(file));voiceScriptInstalled=true;lastVoicePackWrite=packWrite;}
  else raw=await VoicePage("typeof window.__DoterVoicePack==='function'?window.__DoterVoicePack():{packed:false,reason:'script-not-ready'}");
  ReadVoiceStatus(raw);if(voiceEndRequested||IsDisposed)return;
  var result=new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(raw) as System.Collections.Generic.Dictionary<string,object>;
  bool packed=VoiceBool(result,"packed"),active=VoiceBool(result,"activeCandidate"),canStart=VoiceBool(result,"canStart");
  object failureValue;string failure=result!=null&&result.TryGetValue("failure",out failureValue)?failureValue as string:null;
  voiceAttempt.Observe(packed,active,failure);
  if(voiceAttempt.Terminal){ShowVoiceFailure();return;}
  object reason;if(result!=null&&result.TryGetValue("reason",out reason)&&(string)reason=="script-not-ready")voiceScriptInstalled=false;
  if(packed){
   clicked=true;voiceEverPacked=true;voiceIdlePolls=0;attempts=0;if(wait.Interval!=750)wait.Interval=750;
   ResizeVoiceToCard(result);
   if(!loaded)RevealVoice();return;
  }
  // A real ended call should disappear cleanly rather than flash a larger loading window.
  if(wait.Interval!=180)wait.Interval=180;
  if(voiceEverPacked&&!active&&canStart){
   web.Visible=false;loaded=false;Hide();
   if(++voiceIdlePolls>=2){voiceEnded=true;wait.Stop();Close();return;}
   return;
  }else voiceIdlePolls=0;
  // Any unresolved active/start state always gets a visible native End control.
  HideVoiceContent(voiceEverPacked?"Восстанавливаю панель звонка…":"Подключаю звонок…");
  if(voiceAttempt.Issued){
   if(++attempts>100){voiceAttempt.Timeout();ShowVoiceFailure();}
   return;
  }
  if(++attempts>100){voiceAttempt.Timeout();ShowVoiceFailure();return;}
  if(voiceEndRequested||!wanted||active||!canStart)return;
  if(!await ConfirmOfficialCallStart())return;
  if(!voiceAttempt.TryBegin(wanted,active,canStart))return;
  string start=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"voice-start-v22.js");
  if(!File.Exists(start)){voiceAttempt.Timeout();ShowVoiceFailure();return;}
  voiceIssuedUri=web.Source==null?null:web.Source.AbsoluteUri;clicked=true;attempts=0;voiceStartPending=true;
  try{
   long deadline=(long)(DateTime.UtcNow-new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc)).TotalMilliseconds+650;
   string script=PortableConfig.Script(start).Replace("__DOTER_VOICE_START_DEADLINE__",deadline.ToString(System.Globalization.CultureInfo.InvariantCulture));
   var issued=web.CoreWebView2.ExecuteScriptAsync(script);
   contextPending=issued;ObserveLate(issued);string started=await System.Threading.Tasks.Task.WhenAny(issued,System.Threading.Tasks.Task.Delay(1200))==issued?await issued:"timeout";
   if(IsDisposed||voiceEndRequested)return;
   voiceAttempt.Ack(started=="true",started=="\"conflict\""?"conflict":started=="\"error\""?"error":null);
   if(voiceAttempt.Terminal)ShowVoiceFailure();
  }finally{voiceStartPending=false;}
 }
 protected override bool ShowWithoutActivation {get{return true;}} public void Toggle(){if(Action=="activity"){RequestActivityClose();return;}if(wanted){wanted=false;Hide();return;}wanted=true;Place();Opacity=1;Show();Activate();if(!loaded&&attempts>=100&&web.CoreWebView2!=null){attempts=0;clicked=false;loading.Text="Открываю Activity…";web.CoreWebView2.Navigate(Url);wait.Start();}} void Reveal(){if(IsDisposed||!Exact())return;wait.Stop();loaded=true;loading.Visible=false;web.Visible=true;web.BringToFront();head.BringToFront();if(wanted){Place();Opacity=1;Show();Activate();}else Hide();}
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(Action=="voice"&&e.CloseReason==CloseReason.UserClosing&&!voiceEnded&&!voiceEndRequested){
   e.Cancel=true;BeginInvoke(new Action(async()=>await AbortVoice()));return;
  }
  if(Action=="activity")BeginActivityClose();
  base.OnFormClosing(e);
 }
 bool voiceTimerDisposed;void ReleaseVoiceTimer(){if(voiceTimerDisposed)return;voiceTimerDisposed=true;wait.Stop();wait.Dispose();}
 protected override void OnFormClosed(FormClosedEventArgs e){
  if(Action=="activity"){ReleaseActivity();base.OnFormClosed(e);return;}
  voiceAttempt.Close();ReleaseVoiceTimer();web.Dispose();base.OnFormClosed(e);
 }
 }
 void TogglePet(){try{using(var ev=EventWaitHandle.OpenExisting("Local\\DoterPortablePetV1Toggle")){ev.Set();return;}}catch(WaitHandleCannotBeOpenedException){}var pet=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Pet","DoterPet.exe");if(File.Exists(pet))Process.Start(pet);}
 void OpenMenu(){if(SettingsBusy)return;if(popover!=null&&!popover.IsDisposed){popover.Close();return;}popover=new ModernMenu(this);var pos=bar.PointToScreen(new Point(controls[0].Right,bar.Height));var area=Screen.FromPoint(pos).WorkingArea;popover.Location=new Point(Math.Max(area.Left,Math.Min(pos.X-popover.Width,area.Right-popover.Width)),Math.Min(pos.Y+3,area.Bottom-popover.Height));popover.Show(this);}
 async void OpenPortableSettings(){
  if(!await EnterSettings())return;
  string previousId=PortableConfig.Id;bool previousGuard=PortableConfig.Guard,previousUsage=PortableConfig.Usage;bool refreshUsage=false;
  try{
   if(!PortableConfig.Load(true,EditDictation,(dialog,selected,guard)=>{
    if(!PortableConfig.RequiresRestart(previousId,previousGuard,selected,guard))return true;
    return MessageBox.Show(dialog,PortableConfig.Text("Changing the selected Dot or notification control requires reopening Doter. Make sure your unsent draft is saved. Save this change and close Doter now?","Смена Dot или режима уведомлений требует повторно открыть Doter. Сохрани неотправленный черновик. Сохранить изменение и закрыть Doter сейчас?"),PortableConfig.Text("Restart required","Нужно повторно открыть Doter"),MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;
   },this))return;
   if(PortableConfig.RequiresRestart(previousId,previousGuard,PortableConfig.Id,PortableConfig.Guard)){
    quit=true;Close();return;
   }
   if(previousUsage!=PortableConfig.Usage){InvalidateUsagePreference();refreshUsage=true;}
  }finally{LeaveSettings();}
  if(refreshUsage)ApplyUsagePreference();
 }
 class ModernMenu:Form{MainWindow owner;int hi=-1;readonly string[] names={PortableConfig.Text("Show new messages","Автопоказ сообщений"),PortableConfig.Text("Open Dot chat","Открыть чат Doter"),PortableConfig.Text("Desktop pet","Питомец на рабочем столе"),PortableConfig.Text("Settings","Настройки"),PortableConfig.Text("Dictation and Discord","Диктовка и Discord"),PortableConfig.Text("Dictation diagnostics","Диагностика диктовки"),PortableConfig.Text("Exit application","Выйти из приложения")};readonly int[] ys={8,52,88,124,160,196,232};public ModernMenu(MainWindow o){owner=o;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Size=new Size(244,276);BackColor=o.palette.ElevatedColor;DoubleBuffered=true;TopMost=o.pin;using(var r=Pill(new Rectangle(0,0,Width,Height),12))Region=new Region(r);Deactivate+=(ss,aa)=>Close();KeyPreview=true;KeyDown+=(ss,aa)=>{if(aa.KeyCode==Keys.Escape)Close();};MouseMove+=(ss,aa)=>{hi=Hit(aa.Location);Invalidate();};MouseLeave+=(ss,aa)=>{hi=-1;Invalidate();};MouseUp+=(ss,aa)=>{int i=Hit(aa.Location);if(i<0)return;Close();switch(i){case 0:owner.auto=!owner.auto;owner.pending=false;break;case 1:if(owner.view.CoreWebView2!=null)owner.view.CoreWebView2.Navigate(Url);break;case 2:owner.TogglePet();break;case 3:owner.OpenPortableSettings();break;case 4:owner.OpenDictationSettings();break;case 5:owner.OpenDictationDiagnostics();break;case 6:owner.quit=true;owner.Close();break;}};}
 int Hit(Point pt){for(int i=0;i<ys.Length;i++)if(new Rectangle(6,ys[i],Width-12,32).Contains(pt))return i;return -1;}
 protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;g.Clear(BackColor);using(var p=new Pen(Color.FromArgb(68,68,70)))using(var b=Pill(new Rectangle(0,0,Width-1,Height-1),12))g.DrawPath(p,b);using(var p=new Pen(Color.FromArgb(61,61,64)))g.DrawLine(p,14,46,Width-14,46);for(int i=0;i<names.Length;i++){var r=new Rectangle(6,ys[i],Width-12,32);if(i==hi)using(var b=new SolidBrush(Color.FromArgb(53,53,56)))using(var q=Pill(r,7))g.FillPath(b,q);using(var f=new Font("Segoe UI",10))using(var b=new SolidBrush(owner.palette.InkColor))g.DrawString(names[i],f,b,16,ys[i]+7);if(i==0){bool on=owner.auto;var tr=new Rectangle(Width-43,ys[i]+8,28,16);using(var b=new SolidBrush(on?owner.palette.AccentColor:owner.palette.ControlColor))using(var q=Pill(tr,8))g.FillPath(b,q);using(var b=new SolidBrush(owner.palette.Dark?Color.White:Color.FromArgb(25,25,25)))g.FillEllipse(b,on?tr.Right-13:tr.Left+3,tr.Top+3,10,10);}}}
 }
 void StartAnimationInput(){
  if(toggleWait==null)toggleWait=ThreadPool.RegisterWaitForSingleObject(toggle,(state,timedOut)=>PostAnimationInput(false),null,Timeout.Infinite,false);
  if(showWait==null)showWait=ThreadPool.RegisterWaitForSingleObject(showEvent,(state,timedOut)=>PostAnimationInput(true),null,Timeout.Infinite,false);
 }
 static readonly System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<string,string>> diagQueue=new System.Collections.Generic.Queue<System.Collections.Generic.KeyValuePair<string,string>>();
 static bool diagWriter=false;
 static void DrainDiagnostics(object ignored){
  while(true){
   System.Collections.Generic.KeyValuePair<string,string> entry;
   lock(animationLogLock){if(diagQueue.Count==0){diagWriter=false;return;}entry=diagQueue.Dequeue();}
   try{
    string path=Path.Combine(PortableConfig.Data,entry.Key);
    if(File.Exists(path)&&new FileInfo(path).Length+System.Text.Encoding.UTF8.GetByteCount(entry.Value)>1024*1024){
     if(File.Exists(path+".1"))File.Delete(path+".1");File.Move(path,path+".1");
     if(new FileInfo(path+".1").Length>1024*1024)File.Delete(path+".1");
    }
    File.AppendAllText(path,entry.Value);
   }catch(System.IO.IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   catch(Exception){}
  }
 }
 static void TryWriteState(string name,string value){try{File.WriteAllText(Path.Combine(PortableConfig.Data,name),value);}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}}
 static void AnimationLog(string file,string line){
  if(String.IsNullOrEmpty(line)||line.Length>2048)return;
  lock(animationLogLock){
   if(diagQueue.Count>=256)return;
   diagQueue.Enqueue(new System.Collections.Generic.KeyValuePair<string,string>(file,line));
   if(diagWriter)return;diagWriter=true;
   try{if(!ThreadPool.QueueUserWorkItem(DrainDiagnostics)){diagWriter=false;diagQueue.Clear();}}
   catch{diagWriter=false;diagQueue.Clear();}
  }
 }
 static void InputTrace(long id,string phase,bool show,long stamp,string extra){
  string line=String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:O} seq={1} phase={2} action={3} elapsed={4:F1}ms {5}{6}",DateTime.Now,id,phase,show?"show":"toggle",(Stopwatch.GetTimestamp()-stamp)*1000.0/Stopwatch.Frequency,extra,Environment.NewLine);
  AnimationLog("animation-input.log",line);
 }
 void PostAnimationInput(bool show){
  long stamp=Stopwatch.GetTimestamp(),id=Interlocked.Increment(ref nextAnimationInputId);
  InputTrace(id,"signal",show,stamp,"");
  try{if(IsHandleCreated&&!IsDisposed)BeginInvoke(new Action(()=>HandleAnimationInput(show,stamp,id)));else InputTrace(id,"unavailable",show,stamp,"");}catch(InvalidOperationException){InputTrace(id,"invoke-failed",show,stamp,"");}
 }
 void HandleAnimationInput(bool show,long stamp,long id){
  if(quit||IsDisposed){InputTrace(id,"ignored-shutdown",show,stamp,"");return;}
  if(SettingsBusy){InputTrace(id,"ignored-settings",show,stamp,"");return;}
  InputTrace(id,"dispatch",show,stamp,"animating="+animating+" iconic="+IsIconic(Handle));
  if(animating){animationInputs.Add(show,stamp,id);InputTrace(id,"queued",show,stamp,"");return;}
  if(show||IsIconic(Handle)||!Visible)OpenAnimated(true,stamp,id);else CloseAnimated(stamp,id);
 }
 void FinishAnimation(){
  animating=false;
  bool show;long stamp,id;
  if(quit||IsDisposed||Disposing){animationInputs.Clear();return;}
  if(animationInputs.Take(out show,out stamp,out id)){InputTrace(id,"drain",show,stamp,"");try{BeginInvoke(new Action(()=>HandleAnimationInput(show,stamp,id)));}catch(InvalidOperationException){InputTrace(id,"drain-failed",show,stamp,"");}}

 }
 // Native Windows taskbar transition: one composited transition only. No snapshot, ghost, or DWM waits.
 [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
 [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr h,bool revert);
 [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr h,uint item,uint flags);
 static uint SystemMenuState(IntPtr h,int command){IntPtr menu=GetSystemMenu(h,false);return menu==IntPtr.Zero?0xffffffff:GetMenuState(menu,(uint)command,0);}
 void SendNativeCommand(int sc,AnimationPerf perf){
  activeNativeCommand=perf;
  perf.Posted(true);
  try{SendMessage(Handle,0x0112,new IntPtr(sc),new IntPtr(-1));}
  finally{activeNativeCommand=null;}
 }
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
 void DisableNativeAnimation(){try{int v=1;DwmSetWindowAttribute(Handle,3,ref v,4);}catch{}}
 void EnableNativeAnimation(){try{EnsureNativeFrameStyle();int v=0;DwmSetWindowAttribute(Handle,3,ref v,4);}catch{}}
 sealed class AnimationPerf{
  readonly string direction;readonly long started,id;readonly double dispatch;readonly bool auto;double post=-1,state=-1,receipt=-1,nativeReturn=-1,fallbackAt=-1;bool posted=false,reached=false,focus=false,foregroundChanged=false;int command=0,style=0;uint menuState=0;string before="none",after="none";IntPtr originalForeground;
  double Elapsed(){return (Stopwatch.GetTimestamp()-started)*1000.0/Stopwatch.Frequency;}
  public AnimationPerf(string d,long stamp,bool automatic,long inputId){direction=d;started=stamp>0?stamp:Stopwatch.GetTimestamp();id=inputId;dispatch=Elapsed();auto=automatic;originalForeground=GetForegroundWindow();}
  public void Posted(bool b){post=Elapsed();posted=b;}
  public void Received(int sc,bool iconic,FormWindowState managed,int hwndStyle,uint menu){receipt=Elapsed();command=sc;style=hwndStyle;menuState=menu;before=iconic+"/"+managed;}
  public void NativeReturned(bool iconic,FormWindowState managed){nativeReturn=Elapsed();after=iconic+"/"+managed;}
  public void Fallback(){fallbackAt=Elapsed();}
  public void State(bool b){state=Elapsed();reached=b;}
  public void Report(IntPtr hwnd){double total=Elapsed();IntPtr fg=GetForegroundWindow();focus=(fg==hwnd);foregroundChanged=(fg!=originalForeground);string line=String.Format(System.Globalization.CultureInfo.InvariantCulture,"{0:O} {1} mode=native auto={2} seq={3} dispatch={4:F1}ms post={5:F1}ms receipt={6:F1}ms nativeReturn={7:F1}ms fallback={8:F1}ms state={9:F1}ms total={10:F1}ms sc=0x{11:X} style=0x{12:X} menu=0x{13:X} before={14} after={15} posted={16} reached={17} focused={18} foregroundChanged={19}{20}",DateTime.Now,direction,auto,id,dispatch,post,receipt,nativeReturn,fallbackAt,state,total,command,style,menuState,before,after,posted,reached,focus,foregroundChanged,Environment.NewLine);AnimationLog("animation-perf.log",line);}
 }
 async System.Threading.Tasks.Task<bool> WaitNativeState(bool open,int timeoutMs){
  var sw=Stopwatch.StartNew();
  while(!quit&&!IsDisposed){
   bool reached=open?(!IsIconic(Handle)&&IsWindowVisible(Handle)):IsIconic(Handle);
   if(reached)return true;if(sw.ElapsedMilliseconds>=timeoutMs)return false;
   await System.Threading.Tasks.Task.Delay(1);
  }
  return false;
 }
 async System.Threading.Tasks.Task<bool> NativeToggle(bool open,int sc,int fallbackCommand,AnimationPerf perf){
  SendNativeCommand(sc,perf);
  if(await WaitNativeState(open,65))return true;
  if(quit||IsDisposed)return false;
  // Do not invoke fallback unless the real HWND still has the old state.
  bool reached=open?(!IsIconic(Handle)&&IsWindowVisible(Handle)):IsIconic(Handle);
  if(reached)return true;
  perf.Fallback();
  if(!ShowWindowAsync(Handle,fallbackCommand))ShowWindow(Handle,fallbackCommand);
  return await WaitNativeState(open,250);
 }
 async void CloseAnimated(long stamp=0,long id=0){
  if(animating||IsIconic(Handle)||quit||SettingsBusy)return;
  animating=true;
  bool allowed=false;
  try{allowed=await animationInputs.PermitHide(()=>dictation==null?System.Threading.Tasks.Task.FromResult(true):dictation.BeforeHide(),()=>!quit&&!IsDisposed&&!Disposing&&IsHandleCreated&&!SettingsBusy&&(dictation==null||!dictation.NeedsVisibility));}
  catch(Exception){if(!quit&&!IsDisposed&&!Disposing)TellDictation(PortableConfig.Text("Could not verify the recorder. Check the microphone before hiding Doter.","Не удалось проверить запись. Проверьте микрофон перед сворачиванием Doter."));}
  finally{if(!allowed)animating=false;}
  if(!allowed)return;
  var perf=new AnimationPerf("close",stamp,false,id);
  try{
   normalBounds=Bounds;restoreClampUntil=DateTime.MinValue;EnsureNativeFrameStyle();
   int command=GetForegroundWindow()==Handle?6:7;
   perf.State(await NativeToggle(false,0xF020,command,perf));
  }finally{if(!IsDisposed)perf.Report(Handle);FinishAnimation();}
 }
 async void OpenAnimated(bool activate,long stamp=0,long id=0){
  if(animating||quit||SettingsBusy)return;
  if(!IsIconic(Handle)&&IsWindowVisible(Handle)){if(activate)SetForegroundWindow(Handle);return;}
  if(!activate&&Fullscreen()){pending=true;return;}
  animating=true;var perf=new AnimationPerf("open",stamp,!activate,id);
  try{
   lockedRestoreBounds=normalBounds;restoreClampUntil=DateTime.UtcNow.AddMilliseconds(450);EnsureNativeFrameStyle();
   bool reached;
   if(activate)reached=await NativeToggle(true,0xF120,9,perf);
   else{bool posted=ShowWindowAsync(Handle,4);perf.Posted(posted);if(!posted)ShowWindow(Handle,4);reached=await WaitNativeState(true,600);}
   perf.State(reached);if(reached)nextUsageRead=DateTime.MinValue;
   if(reached&&!activate&&Fullscreen()){pending=true;ShowWindowAsync(Handle,7);}
   else if(reached&&activate&&GetForegroundWindow()!=Handle)SetForegroundWindow(Handle);
  }finally{if(!IsDisposed)perf.Report(Handle);FinishAnimation();}
 }
 Rectangle LoadBounds(Rectangle fallback){try{var text=File.ReadAllText(Path.Combine(PortableConfig.Data,"window-bounds.txt"));var q=text.Split(',');if(q.Length!=4)return fallback;var r=new Rectangle(int.Parse(q[0]),int.Parse(q[1]),int.Parse(q[2]),int.Parse(q[3]));var a=Screen.FromRectangle(r).WorkingArea;int w=Math.Max(360,Math.Min(r.Width,a.Width)),h=Math.Max(440,Math.Min(r.Height,a.Height));return new Rectangle(Math.Max(a.Left,Math.Min(r.Left,a.Right-w)),Math.Max(a.Top,Math.Min(r.Top,a.Bottom-h)),w,h);}catch{return fallback;}}
 void SaveBounds(){if(!IsHandleCreated||IsIconic(Handle)||animating||Bounds.Width<360||Bounds.Height<440)return;normalBounds=Bounds;if(Bounds==lastSavedBounds)return;lastSavedBounds=Bounds;try{File.WriteAllText(Path.Combine(PortableConfig.Data,"window-bounds.txt"),String.Join(",",new[]{Left.ToString(),Top.ToString(),Width.ToString(),Height.ToString()}));}catch{}}
 int Edge(Point p){int e=0;if(p.X<=6)e|=1;else if(p.X>=ClientSize.Width-6)e|=2;if(p.Y<=4)e|=4;else if(p.Y>=ClientSize.Height-6)e|=8;return e;}
 Cursor EdgeCursor(int e){if(e==1||e==2)return Cursors.SizeWE;if(e==4||e==8)return Cursors.SizeNS;if(e==5||e==10)return Cursors.SizeNWSE;if(e==6||e==9)return Cursors.SizeNESW;return Cursors.Default;}
 void ResizeMouseDown(object sender,MouseEventArgs e){restoreClampUntil=DateTime.MinValue;if(e.Button!=MouseButtons.Left)return;resizeEdges=Edge(e.Location);if(resizeEdges!=0){resizeStart=Cursor.Position;resizeBounds=Bounds;Capture=true;}}
 void ResizeMouseMove(object sender,MouseEventArgs e){if(resizeEdges==0){Cursor=EdgeCursor(Edge(e.Location));return;}var a=Cursor.Position;int dx=a.X-resizeStart.X,dy=a.Y-resizeStart.Y;int l=resizeBounds.Left,t=resizeBounds.Top,r=resizeBounds.Right,b=resizeBounds.Bottom;if((resizeEdges&1)!=0)l=Math.Min(r-360,l+dx);if((resizeEdges&2)!=0)r=Math.Max(l+360,r+dx);if((resizeEdges&4)!=0)t=Math.Min(b-440,t+dy);if((resizeEdges&8)!=0)b=Math.Max(t+440,b+dy);Bounds=Rectangle.FromLTRB(l,t,r,b);}
 void ResizeMouseUp(object sender,MouseEventArgs e){if(resizeEdges==0)return;resizeEdges=0;Capture=false;Cursor=EdgeCursor(Edge(e.Location));SaveBounds();}
 void ResizeMode(){expanded=!expanded;var area=Screen.FromRectangle(Bounds).WorkingArea;int w=Math.Min(expanded?720:460,area.Width),h=Math.Min(expanded?850:720,area.Height);Bounds=new Rectangle(Math.Max(area.Left,Math.Min(Right-w,area.Right-w)),Math.Max(area.Top,Math.Min(Top,area.Bottom-h)),w,h);SaveBounds();}
 public void Round(){if(IsHandleCreated&&IsIconic(Handle))return;int w=Width,h=Height,r=Math.Min(19,Math.Min(w,h)/2-1);if(r<1)return;using(var p=new GraphicsPath()){p.AddArc(0,0,r*2,r*2,180,90);p.AddArc(w-r*2-1,0,r*2,r*2,270,90);p.AddArc(w-r*2-1,h-r*2-1,r*2,r*2,0,90);p.AddArc(0,h-r*2-1,r*2,r*2,90,90);p.CloseFigure();Region=new Region(p);}}
 int Hit(Point pt){for(int i=0;i<controls.Length;i++)if(controls[i].Contains(pt))return i;return -1;}
 void RefreshMenu(){autoItem.Checked=auto;}
 class DarkColors:ProfessionalColorTable{public override Color MenuItemSelected{get{return Color.FromArgb(55,56,58);}}public override Color MenuItemBorder{get{return Color.FromArgb(65,65,68);}}public override Color ToolStripDropDownBackground{get{return Color.FromArgb(35,35,37);}}public override Color ImageMarginGradientBegin{get{return Color.FromArgb(35,35,37);}}public override Color ImageMarginGradientMiddle{get{return Color.FromArgb(35,35,37);}}public override Color ImageMarginGradientEnd{get{return Color.FromArgb(35,35,37);}}public override Color SeparatorDark{get{return Color.FromArgb(70,70,72);}}public override Color SeparatorLight{get{return Color.FromArgb(40,40,42);}}}
 class DarkRenderer:ToolStripProfessionalRenderer{public DarkRenderer():base(new DarkColors()){} }
 static GraphicsPath Pill(Rectangle r,int radius){var q=new GraphicsPath();int d=radius*2;q.AddArc(r.Left,r.Top,d,d,180,90);q.AddArc(r.Right-d,r.Top,d,d,270,90);q.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);q.AddArc(r.Left,r.Bottom-d,d,d,90,90);q.CloseFigure();return q;}
 void PaintBar(object sender,PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;g.Clear(palette.SurfaceColor);int left=bar.Width-103;if(mainWarning.Length!=0){var warn=new Rectangle(6,0,Math.Max(1,left-10),bar.Height);TextRenderer.DrawText(g,mainWarning,bar.Font,warn,Color.Orange,TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);}controls[0]=new Rectangle(left,4,30,26);controls[1]=new Rectangle(left+31,4,30,26);controls[2]=new Rectangle(left+65,4,30,26);using(var q=Pill(new Rectangle(left,4,61,26),8))using(var b=new SolidBrush(palette.ControlColor))g.FillPath(b,q);for(int i=0;i<3;i++){var r=controls[i];if(i==hover){using(var q=Pill(r,7))using(var b=new SolidBrush(palette.ElevatedColor))g.FillPath(b,q);}int x=r.Left+r.Width/2,y=r.Top+r.Height/2;using(var pen=new Pen(i==1&&pin?palette.AccentColor:palette.Blend(palette.InkColor,palette.SurfaceColor,.32),1.5f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;if(i==0){using(var b=new SolidBrush(palette.InkColor))for(int j=-1;j<=1;j++)g.FillEllipse(b,x+j*5-1.2f,y-1.2f,2.4f,2.4f);}if(i==1){g.DrawLine(pen,x-4,y-5,x+4,y-5);g.DrawLine(pen,x-2,y-5,x-2,y+1);g.DrawLine(pen,x+2,y-5,x+2,y+1);g.DrawLine(pen,x-4,y+1,x+4,y+1);g.DrawLine(pen,x,y+1,x,y+6);}if(i==2){g.DrawLine(pen,x-4,y-4,x+4,y+4);g.DrawLine(pen,x+4,y-4,x-4,y+4);}}}}
 protected override void OnFormClosing(FormClosingEventArgs e){
  if(!quit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;CloseAnimated();return;}
  // Real exit (including system shutdown). Gate queued Activity callbacks
  // before base raises FormClosing; honor any cancellation from that event.
  bool previous=activityHostClosing;
  activityHostClosing=true;
  base.OnFormClosing(e);
  if(e.Cancel){activityHostClosing=previous;return;}
  if(activityContext!=null)activityContext.RequestActivityClose();
 }
 protected override void OnFormClosed(FormClosedEventArgs e){activityHostClosing=true;if(activityContext!=null)activityContext.RequestActivityClose();DestroyDictation();if(toggleWait!=null)toggleWait.Unregister(null);if(showWait!=null)showWait.Unregister(null);timer.Stop();base.OnFormClosed(e);if(ownedPetWindowIcon!=null)ownedPetWindowIcon.Dispose();}
 [STAThread] static void Main(string[] args){if(args.Length==1&&args[0]=="--official-call-preflight"){Environment.ExitCode=OfficialCallPreflight.Helper();return;}if(args.Length>0&&args[0]=="--discord-auto-setup"){Environment.ExitCode=DiscordSetupUia.Helper(args);return;}if(args.Length>0&&args[0]=="--discord-push-to-mute"){Environment.ExitCode=DiscordHold.Helper(args);return;}if(Array.IndexOf(args,"--selftest")>=0){Environment.ExitCode=PortableConfig.SelfTest();return;}bool created;using(var m=new Mutex(true,NameKey,out created)){using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,NameKey+"Toggle")){bool background=Array.IndexOf(args,"--prewarm")>=0,onboarding=Array.IndexOf(args,"--onboarding")>=0;if(!created){if(onboarding){Environment.ExitCode=4;return;}if(!background)ev.Set();return;}SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);bool setup=Array.IndexOf(args,"--setup")>=0;bool configured=PortableConfig.LoadWithoutUi();if(!configured){if(!DotOnboarding.Run())return;background=false;}else if(onboarding){DotOnboarding.Run(true);background=false;}else if(setup&&!PortableConfig.Load(true))return;Application.Run(new MainWindow(ev,background));}}}
}
