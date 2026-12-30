using System;
using System.IO;

using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;

// Reserve a replacement registration before retiring the old one. A blocked
// shortcut or failed preference write must not interrupt the working binding.
internal static class DictationAutoDiagnostics {
 static readonly HashSet<string> Status=new HashSet<string>{ "armed","idle","recording","transcribing","starting","stopped","cleared","auto-wait","auto-ready","unavailable","offroute","ambiguous","timeout" };
 static readonly HashSet<string> Reason=new HashSet<string>{ "NO_TOKEN","LIFECYCLE","ROUTE","HIDDEN","FOCUS","ALERT","COMPOSER_AMBIGUOUS","COMPOSER_UNAVAILABLE","PHASE","EDITOR_COUNT","SEND_COUNT","START_COUNT","SEND_IDENTITY","SEND_TAG_NOT_BUTTON","SEND_FORM_ACTION","SEND_TESTID_OTHER","SEND_ARIA_REQUIRED","SEND_METADATA_CONFLICT","ATTACHMENT_OR_ALERT","NATIVE_CANCEL","STALE_TOKEN","NOT_READY","TTL","COMMIT_RECHECK","SEND_DISPATCHED","TOKEN_FORMAT","DRAFT_NOT_EMPTY","ANCHOR_MISSING","ANCHOR_TOO_BROAD","ARMED","SCOPE_CHANGED","STOP_ACK","STOP_NOT_ACKNOWLEDGED","PROCESSING_OBSERVED","WAIT_PROCESSING","PROCESSING_NOT_OBSERVED","EMPTY_RESULT","RESULT_TOO_LONG","SEND_DISABLED","EDITOR_MUTATION","STABILITY_SAMPLE","SAMPLE_CHANGED","STABILITY_WAIT","READY","PAGE_HIDE","BLUR","VISIBILITY","NAVIGATION","USER_INPUT","USER_KEY","USER_CLICK" };
 internal static string Parse(string response,out string reason){
  reason="INVALID_RESPONSE";
  if(response==null||response.Length>80)return "unavailable";
  var parts=response.Split('|');
  if(parts.Length==1&&Status.Contains(parts[0])){reason="BRIDGE_NO_REASON";return parts[0];}
  if(parts.Length!=2||!Status.Contains(parts[0])||!Reason.Contains(parts[1]))return "unavailable";
  reason=parts[1];return parts[0];
 }
}
internal sealed class DictationHotkeys : IDisposable {
 public enum Result { Applied, AppliedOldReleaseFailed, Conflict, SaveFailed, SaveFailedReleaseUnconfirmed, Invalid }
 internal enum Gate { Ready, Route, Hidden, Keys, Busy, Foreground }
 // Host input gate, before any activation or asynchronous readiness polling.
 // An acknowledged auto-stop makes the next shortcut a cancellation, never
 // a queued recording start. A pre-stop session still accepts its second press.
 internal static bool ConsumePendingAutoShortcut(bool autoSendPending,Action cancel){
  if(!autoSendPending)return false;
  cancel();return true;
 }
 internal static Gate CheckGate(bool route,bool shown,bool held,bool busy,bool foreground){
  if(!route)return Gate.Route;if(!shown)return Gate.Hidden;if(held)return Gate.Keys;
  if(busy)return Gate.Busy;if(!foreground)return Gate.Foreground;return Gate.Ready;
 }
 readonly Func<int,DictationSettings,bool> register;
 readonly Func<int,bool> unregister;
 readonly HashSet<int> owned=new HashSet<int>();
 int sequence=0x44D4;
 internal int CurrentId{get;private set;}
 internal DictationSettings Current{get;private set;}
 internal DictationHotkeys(DictationSettings initial,Func<int,DictationSettings,bool> register,Func<int,bool> unregister){
  Current=initial;this.register=register;this.unregister=unregister;
 }
 int Reserve(DictationSettings candidate){
  // The documented application hotkey ID range is 0 through 0xBFFF.
  for(int n=0;n<0x7B2C;n++){
   int id=sequence++;if(sequence>0xBFFF)sequence=0x44D4;
   if(owned.Contains(id))continue;
   if(!register(id,candidate))return 0;
   owned.Add(id);return id;
  }
  return 0;
 }
 bool Retire(int id){
  if(id==0||!owned.Contains(id))return true;
  if(!unregister(id))return false;
  owned.Remove(id);return true;
 }
 internal bool Start(){if(CurrentId!=0||!Current.Enabled)return true;CurrentId=Reserve(Current);return CurrentId!=0;}
 internal bool Accepts(int id,int packed){
  return Current.Enabled&&CurrentId!=0&&id==CurrentId&&(packed&0x000F)==Current.Modifiers&&((packed>>16)&0xFFFF)==Current.Key;
 }
 internal Result Apply(DictationSettings next,Func<DictationSettings,bool> save){
  if(next==null||!next.Valid())return Result.Invalid;
  bool reuse=next.Enabled&&CurrentId!=0&&Current.Key==next.Key&&Current.Modifiers==next.Modifiers;
  int before=CurrentId,candidate=reuse?before:next.Enabled?Reserve(next):0;
  if(next.Enabled&&candidate==0)return Result.Conflict;
  bool written=false;try{written=save(next);}catch{}
  if(!written){
   if(candidate!=before&&!Retire(candidate))return Result.SaveFailedReleaseUnconfirmed;
   return Result.SaveFailed;
  }
  CurrentId=candidate;Current=next;
  return before!=candidate&&!Retire(before)?Result.AppliedOldReleaseFailed:Result.Applied;
 }
 public void Dispose(){
  CurrentId=0;foreach(int id in new List<int>(owned))Retire(id);
 }
}

// A separate file keeps these preferences intact when the selected Dot changes or Doter updates.
internal sealed class DictationSettings {
 public bool Enabled {get;set;}
 public int Modifiers {get;set;}
 public int Key {get;set;}
 public bool Discord {get;set;}
 public bool AutoSend {get;set;}
 public int MuteKey {get;set;}
 public DictationSettings(){Modifiers=3; Key=(int)Keys.D; MuteKey=(int)Keys.F13;}
 public bool Valid(){
  bool extended=Key>=(int)Keys.F13 && Key<=(int)Keys.F24;
  bool normal=(Key>=(int)Keys.A && Key<=(int)Keys.Z)||(Key>=(int)Keys.D0 && Key<=(int)Keys.D9)||(Key>=(int)Keys.F1 && Key<=(int)Keys.F11);
  return Modifiers>=0 && Modifiers<=7 && (extended || (normal && (Modifiers&3)!=0)) &&
   MuteKey>=(int)Keys.F13 && MuteKey<=(int)Keys.F24 && (!Discord || !Enabled || Key!=MuteKey);
 }
 public static DictationSettings Load(string path){
  try{var data=new JavaScriptSerializer().Deserialize<DictationSettings>(File.ReadAllText(path));if(data!=null&&data.Valid())return data;}catch{}
  return new DictationSettings(); // registration and key injection stay off on missing/damaged settings
 }
 public bool Save(string path){
  if(!Valid())return false;
  string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(tmp,new JavaScriptSerializer().Serialize(this));
   if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);return true;}
  catch{return false;}finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
 }
 public string Chord(){return ((Modifiers&2)!=0?"Ctrl+":"")+((Modifiers&1)!=0?"Alt+":"")+((Modifiers&4)!=0?"Shift+":"")+(Keys)Key;}
 internal static string L(string en,string ru){return PortableConfig.Text(en,ru);}
 [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
 struct FlashInfo{internal uint Size;internal IntPtr Window;internal uint Flags,Count,Timeout;}
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool FlashWindowEx(ref FlashInfo info);
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static void FlashSetup(Form f){
  try{if(!f.Visible)return;var info=new FlashInfo{Size=(uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(FlashInfo)),Window=f.Handle,Flags=3,Count=3};FlashWindowEx(ref info);}catch{}
 }
// Every ordinary setting is applied immediately through the existing hotkey
 // reservation and atomic preference writer. Never edit a live snapshot in-place.
 internal sealed class EditorState {
  internal DictationSettings Current{get;private set;}
  readonly Func<DictationSettings,string> apply;
  internal EditorState(DictationSettings original,Func<DictationSettings,string> apply){
   Current=Copy(original);this.apply=apply;
  }
  internal string Commit(Action<DictationSettings> change){
   var next=Copy(Current);change(next);
   if(!next.Valid())return L("Choose different, supported keys for dictation and Discord.","Выбери разные поддерживаемые клавиши для диктовки и Discord.");
   if(next.Enabled==Current.Enabled&&next.Modifiers==Current.Modifiers&&next.Key==Current.Key&&next.Discord==Current.Discord&&next.AutoSend==Current.AutoSend&&next.MuteKey==Current.MuteKey)return null;
   try{
    string error=apply(next);if(!String.IsNullOrEmpty(error))return error;
    Current=Copy(next);return null;
   }catch{return L("Could not save settings. The previous settings remain active.","Не удалось сохранить настройки. Предыдущие настройки остались активны.");}
  }
 }
 static DictationSettings Copy(DictationSettings p){return (DictationSettings)p.MemberwiseClone();}
 internal static DictationSettings Edit(IWin32Window owner,DictationSettings original,Func<DictationSettings,string> apply){
  EditorState state;
  using(var f=CreateEditor(original,apply,out state))f.ShowDialog(owner);
  return state.Current;
 }
// UI construction is separate from showing the dialog. Tests use a fake
 // persistence callback and confirmation, with no account, Discord or key input.
 internal static Form CreateEditor(DictationSettings original,Func<DictationSettings,string> apply,out EditorState editor,
  bool? nativeAvailable=null,Func<string,string,bool> confirmation=null,
  Func<int,int,System.Threading.CancellationToken,Action<DiscordOfflineSetup.Phase>,System.Threading.Tasks.Task<DiscordOfflineSetup.Outcome>> setupOverride=null){
  var state=new EditorState(original,apply);editor=state;
  var surface=Color.FromArgb(23,23,23);var panelColor=Color.FromArgb(32,32,32);var field=Color.FromArgb(40,40,40);
  var border=Color.FromArgb(58,58,58);var ink=Color.FromArgb(243,244,244);var secondary=Color.FromArgb(171,173,179);
  var accent=Color.FromArgb(196,106,65);
  var f=new Form{Text=L("Dictation and Discord","Диктовка и Discord"),StartPosition=FormStartPosition.CenterParent,
   FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,
   AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Font=new Font("Segoe UI",10),BackColor=surface,ForeColor=ink};
  f.HandleCreated+=(s,e)=>{try{int enabled=1;if(DwmSetWindowAttribute(f.Handle,20,ref enabled,4)!=0)DwmSetWindowAttribute(f.Handle,19,ref enabled,4);}catch{}};
  var rows=new TableLayoutPanel{Name="settingsRows",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(16),Dock=DockStyle.Fill,BackColor=surface};
  Func<string,bool,Label> label=(text,emphasis)=>new Label{AutoSize=true,MaximumSize=new Size(424,0),Text=text,ForeColor=emphasis?ink:secondary,Font=emphasis?new Font("Segoe UI Semibold",11):f.Font};
  Func<string,string,bool,Button> button=(name,text,primary)=>{
   var b=new Button{Name=name,AutoSize=true,MinimumSize=new Size(primary?220:110,36),Text=text,FlatStyle=FlatStyle.Flat,
    ForeColor=Color.White,BackColor=primary?accent:field,UseVisualStyleBackColor=false,Padding=new Padding(8,0,8,0),Cursor=Cursors.Hand};
   b.FlatAppearance.BorderSize=1;b.FlatAppearance.BorderColor=primary?accent:border;
   b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(190,0,117):Color.FromArgb(50,50,50);
   b.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(165,0,103):Color.FromArgb(60,60,60);
   return b;
  };
  Func<string,string,CheckBox> check=(name,text)=>{
   var cb=new CheckBox{Name=name,AutoSize=true,MaximumSize=new Size(426,0),Text=text,ForeColor=ink,
    BackColor=panelColor,FlatStyle=FlatStyle.Flat,Padding=new Padding(0,3,0,3),Cursor=Cursors.Hand};
   cb.FlatAppearance.BorderColor=border;cb.FlatAppearance.CheckedBackColor=accent;
   cb.FlatAppearance.MouseOverBackColor=field;return cb;
  };
  Func<string,TableLayoutPanel> card=name=>new TableLayoutPanel{Name=name,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
   ColumnCount=1,MinimumSize=new Size(448,0),Padding=new Padding(12),BackColor=panelColor,Margin=new Padding(0,0,0,12)};
  Action<TableLayoutPanel,Control[]> add=(table,controls)=>{
   foreach(Control c in controls){c.Margin=new Padding(0,3,0,3);table.Controls.Add(c);}
  };
  var title=new Label{AutoSize=true,Text=L("Dictation","Диктовка"),Font=new Font("Segoe UI Semibold",17),ForeColor=ink,Margin=new Padding(0,0,0,8)};
  var on=check("dictationEnabled",L("Global shortcut","Глобальная горячая клавиша"));
  var key=button("dictationShortcut",state.Current.Chord(),false);key.MinimumSize=new Size(210,36);
  key.AccessibleName=L("Change dictation shortcut","Изменить горячую клавишу диктовки");
  var help=label(L("Press once to record, again to transcribe. Sending is normally manual.","Нажми один раз для записи, два раза - для расшифровки. По умолчанию отправка ручная."),false);
  var autoSend=check("dictationAutoSend",L("Auto-send after second shortcut press","Автоотправка после второго нажатия"));
  var autoHelp=label(L("Sends a new draft in the current chat only if the editor was empty before dictation. The web page cannot distinguish a transcript from a restored draft in every case. Only enable if you accept this risk.","Отправляет новый черновик в текущем чате только если поле было пустым до диктовки. Веб-страница не всегда отличает транскрипт от восстановленного черновика. Включайте только если принимаете этот риск."),false);
  var global=card("globalCard");add(global,new Control[]{on,key,help,autoSend,autoHelp});
  var mute=check("discordAutoMute",L("Automatically mute Discord while dictating","Автоматически выключать микрофон Discord при диктовке"));
  var muteStatus=label("",true);muteStatus.Name="discordMuteStatus";
  var offlineSetup=button("configureDiscord",L("Set up Discord","Настроить Discord"),true);
  bool offlineAvailable=false;
  if(nativeAvailable.HasValue)offlineAvailable=nativeAvailable.Value;else try{offlineAvailable=DiscordLevelDb.LoadNative();}catch{}
  var offlineHelp=label(offlineAvailable?
   L("Works with the shortcut and microphone button. Setup restarts Discord once; calls disconnect.","Работает с горячей клавишей и кнопкой микрофона. При настройке Discord перезапустится один раз; звонок прервётся."):
   L("Automatic setup is unavailable in this build. You can use an existing keybind instead.","Автоматическая настройка недоступна в этой сборке. Можно использовать существующую привязку."),false);
  var bindStatus=label("",false);bindStatus.Name="setupStatus";bindStatus.Visible=false;
  var fallback=new TableLayoutPanel{Name="manualFallback",AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,ColumnCount=1,Padding=new Padding(0,4,0,0),BackColor=panelColor};
  int selectedKey=state.Current.MuteKey;
  var list=button("discordKey",(Keys)selectedKey+" ▾",false);
  list.AccessibleName=L("Choose existing Discord key","Выбрать существующую клавишу Discord");
  var keyMenu=new ContextMenuStrip{ShowImageMargin=false,BackColor=field,ForeColor=ink};
  for(int i=13;i<=24;i++){
   int choice=(int)Keys.F13+i-13;
   var item=new ToolStripMenuItem("F"+i){BackColor=field,ForeColor=ink};
   item.Click+=(s,e)=>{selectedKey=choice;list.Text=(Keys)choice+" ▾";};
   keyMenu.Items.Add(item);
  }
  list.Click+=(s,e)=>keyMenu.Show(list,new Point(0,list.Height));
  f.Disposed+=(s,e)=>keyMenu.Dispose();
  var useExisting=button("useExistingDiscord",L("Use existing binding","Использовать существующую привязку"),false);
  var manual=label(L("In Discord → User Settings → Keybinds, assign a dedicated F13–F24 key to Push to Mute (not Toggle Mute). Select the same key below. A programmable keyboard may be needed. Close keybind settings and use Voice Activity.","В Discord → Настройки пользователя → Горячие клавиши назначь отдельную F13–F24 для «Обратной рации» (не переключение микрофона). Выбери ту же клавишу ниже. Может понадобиться программируемая клавиатура. Закрой настройки и включи активность по голосу."),false);
  add(fallback,new Control[]{manual,list,useExisting});fallback.Visible=false;
  var discord=card("discordCard");add(discord,new Control[]{label("Discord",true),mute,muteStatus,offlineSetup,offlineHelp,bindStatus,fallback});
  var error=label("",false);error.Name="settingsError";error.ForeColor=Color.FromArgb(255,131,140);error.Visible=false;
  var done=button("settingsDone",L("Done","Готово"),false);done.DialogResult=DialogResult.OK;
  var savedNote=label(L("Changes are saved immediately. No Doter restart needed.","Настройки сохраняются сразу. Перезапуск Doter не нужен."),false);
  var footer=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.LeftToRight,WrapContents=false,Margin=new Padding(0)};
  footer.Controls.Add(done);
  System.Threading.CancellationTokenSource setupCancellation=null;
  bool running=false,capture=false,showFallback=false,updating=false;
  int pendingKey=0,confirmedKey=original.Discord?original.MuteKey:0;
  Func<string,string,bool> ask=confirmation??((message,caption)=>MessageBox.Show(f,message,caption,
   MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes);
  Action<string> status=text=>{bindStatus.Text=text??"";bindStatus.Visible=!String.IsNullOrEmpty(text);};
  Action sync=()=>{
   updating=true;
   var current=state.Current;
   on.Checked=current.Enabled;mute.Checked=current.Discord;autoSend.Checked=current.AutoSend;autoSend.Enabled=!running;
   on.Enabled=!running;key.Enabled=!running;mute.Enabled=!running;
   on.Text=L("Global shortcut: ","Глобальная горячая клавиша: ")+(current.Enabled?L("ON","ВКЛ"):L("OFF","ВЫКЛ"));
   if(!capture)key.Text=current.Chord();
   // Auto-mute is independent of the global hotkey: clicking the Dictate
   // microphone also uses this saved setting. Never describe a saved ON as
   // evidence that Discord actually muted a live call.
   muteStatus.Text=current.Discord?L("Auto-mute ON","Автомут ВКЛЮЧЁН")+" · "+(Keys)current.MuteKey:
    L("Auto-mute OFF","Автомут ВЫКЛЮЧЕН");
   muteStatus.ForeColor=current.Discord?Color.FromArgb(117,220,157):secondary;
   offlineSetup.Enabled=true;
   offlineSetup.Text=running?L("Cancel setup","Отменить настройку"):current.Discord?L("Reconfigure Discord","Настроить Discord заново"):L("Set up Discord","Настроить Discord");
   offlineHelp.Visible=!showFallback;offlineSetup.Visible=offlineAvailable||!showFallback;
   fallback.Visible=showFallback;list.Enabled=!running;useExisting.Enabled=!running;
   error.Visible=!String.IsNullOrEmpty(error.Text);done.Enabled=!running;updating=false;
  };
  Func<Action<DictationSettings>,bool> commit=change=>{
   error.Text=state.Commit(change)??"";sync();return String.IsNullOrEmpty(error.Text);
  };
  Action clearError=()=>{error.Text="";error.Visible=false;};
  Func<int,bool,bool> enableMute=(selected,alwaysConfirm)=>{
   if(!DiscordHold.Allowed(selected)||(state.Current.Enabled&&selected==state.Current.Key)){
    error.Text=L("Choose a different dictation shortcut for this Discord key.","Выбери другую горячую клавишу диктовки для этой клавиши Discord.");sync();return false;
   }
   if(alwaysConfirm||confirmedKey!=selected){
    string message=L("Confirm that Discord uses Voice Activity, its enabled Push to Mute binding is ","Подтверди: в Discord включена «Активность по голосу», для активной «Обратной рации» назначена клавиша ")+
     (Keys)selected+L(", and its keybind settings are closed. Doter cannot verify whether Discord muted you. Test it in a call before relying on it. Enable automatic mute?",", настройки горячих клавиш закрыты. Doter не видит, выключился ли микрофон Discord. Проверьте это в тестовом звонке. Включить автомут?");
    if(!ask(message,L("Enable auto-mute","Включить автомут"))){sync();return false;}
   }
   if(!commit(p=>{p.Discord=true;p.MuteKey=selected;}))return false;
   confirmedKey=selected;pendingKey=0;selectedKey=selected;list.Text=(Keys)selected+" ▾";
   status(L("Auto-mute enabled and saved. Test it in a voice call.","Автомут включён и сохранён. Проверь в голосовом звонке."));
   return true;
  };
  Func<bool> disableForSetup=()=>{
   // A previous ON state must not survive failed/uncertain reconfiguration.
   // If the local transaction fails, we abort before touching Discord.
   if(!commit(p=>p.Discord=false))return false;
   confirmedKey=0;pendingKey=0;return true;
  };
  Action<int> finishBinding=selected=>{
   selectedKey=selected;list.Text=(Keys)selected+" ▾";pendingKey=selected;confirmedKey=0;
   status(L("F13 binding saved and checked before restart. Confirm the Discord settings to enable auto-mute.","Привязка F13 сохранена и проверена до перезапуска. Подтверди настройки Discord, чтобы включить автомут."));
   FlashSetup(f);
   if(!enableMute(selected,true))
    status(L("Binding saved in Discord; auto-mute is OFF. Enable it here after checking Discord.","Привязка сохранена в Discord; автомут ВЫКЛЮЧЕН. Включи его здесь после проверки Discord."));
   sync();
  };
  on.CheckedChanged+=(s,e)=>{
   if(updating)return;clearError();commit(p=>p.Enabled=on.Checked);
  };
  autoSend.CheckedChanged+=(s,e)=>{if(updating)return;clearError();commit(p=>p.AutoSend=autoSend.Checked);};
  mute.CheckedChanged+=(s,e)=>{
   if(updating)return;clearError();
   if(mute.Checked){if(!enableMute(pendingKey!=0?pendingKey:state.Current.MuteKey,false))sync();}
   else if(commit(p=>p.Discord=false))status(L("Auto-mute disabled and saved.","Автомут выключен и сохранён."));
  };
  useExisting.Click+=(s,e)=>{
   if(running)return;clearError();enableMute(selectedKey,true);sync();
  };
  Action cancelSetup=()=>{
   if(setupCancellation==null)return;setupCancellation.Cancel();offlineSetup.Enabled=false;
   status(L("Cancelling; waiting for safe cleanup…","Отменяю, ожидаю безопасного завершения…"));
  };
  offlineSetup.Click+=async(s,e)=>{
   if(setupCancellation!=null){cancelSetup();return;}
   if(running)return;
   if(!offlineAvailable){showFallback=true;status(L("Use an existing binding below.","Используй существующую привязку ниже."));sync();return;}
   const int wanted=(int)Keys.F13;
   if(state.Current.Enabled&&state.Current.Key==wanted){error.Text=L("F13 is your dictation shortcut. Choose another shortcut first.","F13 уже назначена для диктовки. Сначала выбери другую горячую клавишу.");sync();return;}
   string prompt=L("Discord will briefly come forward, close normally and restart. Any active call or stream will disconnect. Doter verifies or adds one F13 Push to Mute binding without replacing other assigned shortcuts. Auto-mute remains off until you confirm the Discord settings. Continue?",
    "Discord ненадолго выйдет на передний план, штатно закроется и запустится снова. Звонок или трансляция прервутся. Doter проверит или добавит привязку F13 для «Обратной рации», не заменяя другие хоткеи. Автомут останется выключенным до подтверждения настроек Discord. Продолжить?");
   if(!ask(prompt,L("Set up Discord","Настроить Discord")))return;
   if(!disableForSetup())return;
   var cts=new System.Threading.CancellationTokenSource();setupCancellation=cts;running=true;showFallback=false;sync();
   status(L("Checking Discord…","Проверяю Discord…"));
   int trigger=state.Current.Enabled?state.Current.Key:0;
   Action<DiscordOfflineSetup.Phase> progress=phase=>{
    try{if(f.IsDisposed||f.Disposing)return;f.BeginInvoke(new Action(()=>{
     if(f.IsDisposed||f.Disposing||!running)return;
     switch(phase){
      case DiscordOfflineSetup.Phase.Closing:status(L("Closing Discord normally. Please do not switch windows…","Штатно закрываю Discord. Не переключай окна…"));break;
      case DiscordOfflineSetup.Phase.AwaitingTrayQuit:FlashSetup(f);status(L("Discord is still running. In the notification area next to the clock, right-click Discord and select Quit Discord. Doter continues automatically. Waiting up to 60 seconds.","Discord всё ещё работает. В области уведомлений рядом с часами щёлкни правой кнопкой по Discord и выбери «Выйти из Discord». Doter продолжит автоматически. Жду до 60 секунд."));break;
      case DiscordOfflineSetup.Phase.Reading:status(L("Checking locked keybind storage…","Проверяю закрытое хранилище клавиш…"));break;
      case DiscordOfflineSetup.Phase.Saving:status(L("Backing up and verifying the keybind…","Сохраняю резервную копию и проверяю привязку…"));break;
      case DiscordOfflineSetup.Phase.Restarting:status(L("Restarting Discord…","Запускаю Discord снова…"));break;
     }
    }));}catch{}
   };
   DiscordOfflineSetup.Outcome result;
   try{result=setupOverride!=null?await setupOverride(wanted,trigger,cts.Token,progress):await System.Threading.Tasks.Task.Run(()=>DiscordOfflineSetup.Run(new DiscordOfflineWindows(PortableConfig.Data,cts.Token),wanted,trigger,trigger,false,()=>!cts.IsCancellationRequested,progress));}
   catch{result=new DiscordOfflineSetup.Outcome(DiscordOfflineSetup.Stage.Uncertain);}
   finally{setupCancellation=null;running=false;cts.Dispose();}
   if(f.IsDisposed||f.Disposing)return;
   if(result.Status==DiscordOfflineSetup.Stage.Ready&&result.Restarted){
    finishBinding(result.Key);return;
   }
   string reason;
   switch(result.Status){
    case DiscordOfflineSetup.Stage.Ready:reason=L("Binding verified, but a Discord restart was not confirmed. Open Discord, check your binding, then enable auto-mute here.","Привязка проверена, но запуск Discord не подтверждён. Открой Discord, проверь привязку, затем включи автомут здесь.");pendingKey=result.Key;break;
    case DiscordOfflineSetup.Stage.NeedCalibrationOrBlank:reason=L("Cannot safely create the binding. Use an existing binding below.","Не удалось безопасно создать привязку. Используй существующую ниже.");showFallback=true;break;
    case DiscordOfflineSetup.Stage.Conflict:reason=L("F13 conflicts with an existing binding or the rows are ambiguous. Nothing overwritten; use an existing binding below.","F13 занята другой привязкой или найдено несколько подходящих строк. Ничего не перезаписано. Используй существующую привязку ниже.");showFallback=true;break;
    case DiscordOfflineSetup.Stage.CloseBlocked:reason=L("Discord did not close normally. No database editing was attempted.","Discord не завершился штатно. Хранилище не редактировалось.");break;
    case DiscordOfflineSetup.Stage.Unsupported:case DiscordOfflineSetup.Stage.StorageBlocked:reason=L("Automatic setup does not support this Discord version, profile or storage. Use an existing binding below.","Автоматическая настройка не поддерживает эту версию Discord, профиль или хранилище. Используй существующую привязку ниже.");showFallback=true;break;
    case DiscordOfflineSetup.Stage.BackupFailed:reason=L("Could not save a backup. No keybind edit.","Не удалось сохранить резервную копию. Привязка не изменена.");break;
    case DiscordOfflineSetup.Stage.WriteFailed:reason=L("Setup was not completed; the original keybind values were retained or restored.","Настройка не завершилась; исходные значения сохранены или восстановлены.");break;
    case DiscordOfflineSetup.Stage.Cancelled:reason=L("Setup cancelled.","Настройка отменена.");break;
    default:reason=L("Storage state uncertain. Retain the backup and check Discord manually.","Состояние хранилища не подтверждено. Сохрани резервную копию и проверь Discord вручную.");break;
   }
   if(result.Status==DiscordOfflineSetup.Stage.CloseBlocked&&!String.IsNullOrEmpty(result.CloseDetail)){
    reason+=" ("+result.CloseDetail+")";
    if(result.CloseDetail=="quit-shortcut-ReleaseUnconfirmed")reason+=L(" Release Alt and F4 physically and check the keyboard before trying again."," Физически отпусти Alt и F4 и проверь клавиатуру перед повторной попыткой.");
    FlashSetup(f);
   }
   if(result.Restart==DiscordOfflineSetup.RestartState.Restarted)reason+=L(" Discord restarted."," Discord снова запущен.");
   if(result.Restart==DiscordOfflineSetup.RestartState.Unconfirmed)reason+=L(" Restart not confirmed; open Discord yourself."," Запуск не подтверждён; открой Discord сам.");
   if(result.Restart==DiscordOfflineSetup.RestartState.WithheldForCloseSafety)reason+=L(" Automatic launch withheld; check Discord before restarting."," Автоматический запуск отменён; проверь Discord перед перезапуском.");
   if(result.Restart==DiscordOfflineSetup.RestartState.WithheldForIntegrity)reason+=L(" Do not reopen Discord until the uncertain write is reviewed."," Не запускай Discord до проверки неопределённой записи.");
   status(reason+L(" Auto-mute is OFF."," Автомут ВЫКЛЮЧЕН."));sync();
  };
  f.FormClosing+=(s,e)=>{if(setupCancellation!=null){e.Cancel=true;cancelSetup();}};
  key.Click+=(s,e)=>{capture=true;key.Text=L("Press a shortcut…","Нажми горячую клавишу…");clearError();};
  key.Leave+=(s,e)=>{capture=false;key.Text=state.Current.Chord();};
  key.AccessibleDescription=L("Ctrl/Alt + letter, digit or F1–F11; or F13–F24.","Ctrl/Alt + буква, цифра или F1–F11; либо F13–F24.");
  f.KeyPreview=true;f.KeyDown+=(s,e)=>{
   if(!capture)return;e.SuppressKeyPress=true;e.Handled=true;
   if(e.KeyCode==Keys.Escape){capture=false;sync();return;}
   if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.Menu||e.KeyCode==Keys.ShiftKey)return;
   int newKey=(int)e.KeyCode,newModifiers=(e.Control?2:0)|(e.Alt?1:0)|(e.Shift?4:0);
   capture=false;commit(p=>{p.Key=newKey;p.Modifiers=newModifiers;});
  };
  add(rows,new Control[]{title,global,discord,error,savedNote,footer});
  f.Controls.Add(rows);f.CancelButton=done;sync();return f;
 }
}
