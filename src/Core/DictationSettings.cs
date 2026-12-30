using System;
using System.IO;

using System.Collections.Generic;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;

// Reserve a replacement registration before retiring the old one. A blocked
// shortcut or failed preference write must not interrupt the working binding.
internal sealed class DictationHotkeys : IDisposable {
 public enum Result { Applied, AppliedOldReleaseFailed, Conflict, SaveFailed, SaveFailedReleaseUnconfirmed, Invalid }
 internal enum Gate { Ready, Route, Hidden, Keys, Busy, Foreground }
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
 public int MuteKey {get;set;}
 public DictationSettings(){Modifiers=3; Key=(int)Keys.D; MuteKey=(int)Keys.F13;}
 public bool Valid(){
  bool extended=Key>=(int)Keys.F13 && Key<=(int)Keys.F24;
  bool normal=(Key>=(int)Keys.A && Key<=(int)Keys.Z)||(Key>=(int)Keys.D0 && Key<=(int)Keys.D9)||(Key>=(int)Keys.F1 && Key<=(int)Keys.F11);
  return Modifiers>=0 && Modifiers<=7 && (extended || (normal && (Modifiers&3)!=0)) &&
   MuteKey>=(int)Keys.F13 && MuteKey<=(int)Keys.F24 && (!Discord || Key!=MuteKey);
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
 internal static DictationSettings Edit(IWin32Window owner,DictationSettings original,Func<DictationSettings,string> apply){
  var value=(DictationSettings)original.MemberwiseClone();
  using(var bindTimer=new Timer{Interval=80})
  using(var f=new Form{Text=L("Dictation and Discord","Диктовка и Discord"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Font=new Font("Segoe UI",10)}){
   var rows=new TableLayoutPanel{AutoSize=true,ColumnCount=1,Padding=new Padding(16),Dock=DockStyle.Fill};
   var on=new CheckBox{AutoSize=true,Checked=value.Enabled,Text=L("Enable the global dictation shortcut","Включить глобальную клавишу диктовки")};
   var key=new Button{Text=value.Chord(),AutoSize=true,MinimumSize=new Size(220,32),AccessibleName=L("Record shortcut","Записать сочетание")};
   var help=new Label{AutoSize=true,MaximumSize=new Size(425,0),Text=L("Click the shortcut, then press Ctrl/Alt + a letter, digit or F1–F11; or use a dedicated F13–F24 key. Press once to dictate, again to transcribe. The draft is never sent.","Нажми на сочетание и введи Ctrl/Alt + букву, цифру или F1–F11 либо отдельную F13–F24. Первое нажатие начинает диктовку, второе вставляет текст в черновик, не отправляя его.")};
   var mute=new CheckBox{AutoSize=true,Checked=value.Discord,Text=L("Hold a Discord Push to Mute key during dictation","Удерживать клавишу Push to Mute в Discord на время диктовки")};
   var list=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=120,AccessibleName=L("Discord key","Клавиша Discord")};
   for(int i=13;i<=24;i++)list.Items.Add("F"+i);
   list.SelectedIndex=value.MuteKey-(int)Keys.F13;
   var bind=new Button{AutoSize=true,Text=L("Set up Discord…","Настроить Discord…")};
   var advanced=new CheckBox{AutoSize=true,Text=L("Advanced: choose the key","Дополнительно: выбрать клавишу")};
   list.Visible=false;bind.Visible=false;advanced.CheckedChanged+=(s,e)=>{list.Visible=bind.Visible=advanced.Checked;};
   var keyRow=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.LeftToRight,WrapContents=false};
   keyRow.Controls.Add(advanced);keyRow.Controls.Add(list);keyRow.Controls.Add(bind);
   var bindStatus=new Label{AutoSize=true,MaximumSize=new Size(425,0)};
   var autoSetup=new Button{AutoSize=true,Text=L("Automatically set up Discord","Настроить Discord автоматически")};
   var reuseEmpty=new CheckBox{AutoSize=true,Text=L("Allow using one existing empty keybind row","Разрешить использовать одну существующую пустую строку")};
   var autoHelp=new Label{AutoSize=true,MaximumSize=new Size(425,0),Text=L("Opens Discord settings, uses a compatible Push to Mute binding or adds one without overwriting existing keys. Leave Discord untouched until setup finishes.","Откроет настройки Discord, использует подходящую «Обратную рацию» или добавит её, не меняя существующие сочетания. Не трогай Discord до завершения.")};
   System.Threading.CancellationTokenSource setupCancellation=null;
   bool manualConfirmationRequired=!original.Discord;
   list.SelectedIndexChanged+=(s,e)=>manualConfirmationRequired=true;
   var bindClock=new System.Diagnostics.Stopwatch(); bool binding=false;int armedKey=0;
   var note=new Label{AutoSize=true,MaximumSize=new Size(425,0),Text=L("Discord Desktop: use Voice Activity and Push to Mute (not Toggle Mute). Once the binding is set, close the Discord keybind settings before testing. Doter cannot verify Discord received the key.","В Discord для ПК включи «Активация по голосу» и привяжи ту же клавишу к Push to Mute (не переключению микрофона). Перед проверкой закрой настройки биндов Discord. Doter не видит, принял ли Discord клавишу.")};
   var error=new Label{AutoSize=true,MaximumSize=new Size(425,0),ForeColor=Color.Firebrick};bool capture=false;
   var buttons=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.LeftToRight};
   var save=new Button{AutoSize=true,Text=L("Save","Сохранить")};
   var cancel=new Button{AutoSize=true,Text=L("Cancel","Отмена"),DialogResult=DialogResult.Cancel};
   Action sync=()=>{
    on.Enabled=!binding;key.Enabled=on.Checked&&!binding;mute.Enabled=on.Checked&&!binding;
    list.Enabled=advanced.Enabled=on.Checked&&!binding;bind.Enabled=on.Checked&&setupCancellation==null;save.Enabled=!binding;
    reuseEmpty.Enabled=on.Checked&&!binding;autoSetup.Enabled=on.Checked&&(!binding||setupCancellation!=null);
    autoSetup.Text=setupCancellation!=null?L("Cancel automatic setup","Отменить автонастройку"):L("Automatically set up Discord","Настроить Discord автоматически");
    bind.Text=binding&&setupCancellation==null?L("Cancel binding","Отменить назначение"):L("Manual setup","Настроить вручную");
   };
   autoSetup.Click+=async(s,e)=>{
    if(setupCancellation!=null){setupCancellation.Cancel();autoSetup.Enabled=false;bindStatus.Text=L("Cancelling…","Отменяю…");return;}
    if(binding||list.SelectedIndex<0)return;
    var cts=new System.Threading.CancellationTokenSource();setupCancellation=cts;binding=true;manualConfirmationRequired=true;mute.Checked=false;sync();
    bindStatus.Text=L("Opening Discord settings. Please do not press keys or switch windows.","Открываю настройки Discord. Не нажимай клавиши и не переключай окна.");
    DiscordSetup.Outcome result;
    try{result=await DiscordSetupClient.Run((int)Keys.F13+list.SelectedIndex,original.Enabled?original.Key:0,value.Key,reuseEmpty.Checked,cts.Token);}
    catch{result=new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted,0,true);}
    finally{setupCancellation=null;binding=false;cts.Dispose();}
    if(f.IsDisposed||f.Disposing)return;
    if(result.Verified){
     list.SelectedIndex=result.Key-(int)Keys.F13;
     if(result.Status==DiscordSetup.Stage.Ready){
      mute.Checked=true;manualConfirmationRequired=false;
      bindStatus.Text=L("Verified Push to Mute: ","Проверена «Обратная рация»: ")+(Keys)result.Key+L(". Discord settings closed. Save here and test in a voice call.",". Настройки Discord закрыты. Сохрани здесь и проверь в голосовом канале.");
     }else{
      bindStatus.Text=L("Binding verified, but close Discord keybind settings yourself before enabling mute: ","Сочетание проверено, но сначала закрой настройки горячих клавиш Discord, затем включи приглушение: ")+(Keys)result.Key;
     }
    }else{
     string reason;
     switch(result.Status){
      case DiscordSetup.Stage.NotFound:case DiscordSetup.Stage.UnsupportedNavigation:reason=L("Could not open supported Discord keybind settings.","Не удалось открыть поддерживаемые настройки горячих клавиш Discord.");break;
      case DiscordSetup.Stage.UnsupportedRows:reason=L("Discord did not expose a complete, unambiguous keybind list.","Discord не предоставил полный однозначный список сочетаний.");break;
      case DiscordSetup.Stage.NoFreeKey:reason=L("No free dedicated key found.","Свободная специальная клавиша не найдена.");break;
      case DiscordSetup.Stage.AddFailed:case DiscordSetup.Stage.ActionFailed:reason=L("Could not verify the new keybind row or its action.","Не удалось подтвердить новую строку или её действие.");break;
      case DiscordSetup.Stage.CaptureUnconfirmed:case DiscordSetup.Stage.KeyFailed:reason=L("Could not confirm that Discord was recording the target keybind.","Не удалось подтвердить, что Discord записывает нужное сочетание.");break;
      case DiscordSetup.Stage.VerifyFailed:reason=L("Could not verify the final keybind or unchanged existing rows.","Не удалось проверить итоговое сочетание или сохранность существующих строк.");break;
      default:reason=L("Automatic setup interrupted or timed out.","Автонастройка прервана или истёк тайм-аут.");break;
     }
     bindStatus.Text=reason+(result.Changed?L(" Check Discord; a partial new row may remain."," Проверь Discord: могла остаться частично настроенная новая строка."):"")+L(" Manual setup is available under Advanced; mute stays off until you confirm."," Ручная настройка доступна в дополнительных параметрах. Приглушение не включено.");
     mute.Checked=false;
    }
    sync();
   };
   Action endBind=()=>{bindTimer.Stop();bindClock.Stop();binding=false;sync();};
   bind.Click+=(s,e)=>{
    if(binding){endBind();bindStatus.Text=L("Binding cancelled; no key sent.","Назначение отменено, клавиша не отправлена.");return;}
    if(list.SelectedIndex<0)return;
    int selected=(int)Keys.F13+list.SelectedIndex;
    if(selected==value.Key||(original.Enabled&&selected==original.Key)){
     bindStatus.Text=L("Choose a key different from the current and new dictation shortcuts.","Выбери клавишу, отличную от старого и нового сочетания диктовки.");return;
    }
    string message=L("Open Discord Desktop → User Settings → Keybinds and add a Push to Mute action (not Toggle Mute). After pressing OK, you'll have 10 seconds to switch to Discord and click Record Keybind. Doter sends one press of the selected key only if a supported Discord desktop window is foreground and no modifiers or that key are already held. Then return here and save.\r\n\r\nStart the countdown?",
     "Открой Discord для ПК → Настройки пользователя → Горячие клавиши и добавь действие Push to Mute (не переключение микрофона). После нажатия OK будет 10 секунд, чтобы перейти в Discord и нажать «Записать сочетание». Doter отправит одно нажатие выбранной клавиши, только если открыто активное окно Discord для ПК и не зажаты модификаторы или эта клавиша. Затем вернись сюда и сохрани настройки.\r\n\r\nНачать отсчёт?");
    if(MessageBox.Show(f,message, L("Set up Discord","Настроить Discord"),MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
    armedKey=selected;manualConfirmationRequired=true;binding=true;sync();bindClock.Restart();
    bindStatus.Text=L("10 s: switch to Discord and start recording the keybind.","10 с: перейди в Discord и включи запись сочетания.");bindTimer.Start();
   };
   bindTimer.Tick+=(s,e)=>{
    if(!binding||f.IsDisposed||f.Disposing){endBind();return;}
    long ms=bindClock.ElapsedMilliseconds;
    if(ms<10000){int left=(int)((10000-ms+999)/1000);bindStatus.Text=left+L(" s: switch to Discord and start recording the keybind."," с: перейди в Discord и включи запись сочетания.");return;}
    // Consume this explicit request before dispatch. The timer never retries.
    endBind();DiscordHold.BindResult result;
    try{result=DiscordHold.BindKey(armedKey,ms);}catch{result=DiscordHold.BindResult.Failed;}
    switch(result){
     case DiscordHold.BindResult.Sent:bindStatus.Text=L("Key sent. Check that Discord recorded ","Клавиша отправлена. Проверь, что Discord записал ")+(Keys)armedKey+L(", then save here.",", затем сохрани настройки здесь.");break;
     case DiscordHold.BindResult.WrongApp:bindStatus.Text=L("Cancelled: a supported Discord window was not in the foreground.","Отменено: активное окно не принадлежит поддерживаемой версии Discord.");break;
     case DiscordHold.BindResult.KeysHeld:bindStatus.Text=L("Cancelled: release the keys and start again.","Отменено: отпусти клавиши и начни заново.");break;
     case DiscordHold.BindResult.ReleaseUnconfirmed:bindStatus.Text=L("The key release could not be confirmed. Check Discord before retrying.","Отпускание клавиши не подтверждено. Проверь Discord перед повторной попыткой.");break;
     case DiscordHold.BindResult.PartialReleased:bindStatus.Text=L("The key press was only partly accepted; a release was sent. Check Discord.","Нажатие принято частично; отпускание отправлено. Проверь Discord.");break;
     case DiscordHold.BindResult.Expired:bindStatus.Text=L("Countdown expired while Doter was busy. No key sent.","Отсчёт истёк, пока Doter был занят. Клавиша не отправлена.");break;
     default:bindStatus.Text=L("Windows did not accept the key. Check Discord and try again.","Windows не приняла клавишу. Проверь Discord и повтори попытку.");break;
    }
   };
   f.FormClosing+=(s,e)=>{if(setupCancellation!=null){e.Cancel=true;setupCancellation.Cancel();autoSetup.Enabled=false;bindStatus.Text=L("Cancelling…","Отменяю…");}else if(binding)endBind();};
   key.Click+=(s,e)=>{capture=true;key.Text=L("Press a shortcut…","Нажми сочетание…");error.Text="";};
   key.Leave+=(s,e)=>{capture=false;key.Text=value.Chord();};
   f.KeyPreview=true;f.KeyDown+=(s,e)=>{
    if(!capture)return;e.SuppressKeyPress=true;e.Handled=true;
    if(e.KeyCode==Keys.Escape){capture=false;key.Text=value.Chord();return;}
    if(e.KeyCode==Keys.ControlKey||e.KeyCode==Keys.Menu||e.KeyCode==Keys.ShiftKey)return;
    var candidate=(DictationSettings)value.MemberwiseClone();
    candidate.Key=(int)e.KeyCode;candidate.Modifiers=(e.Control?2:0)|(e.Alt?1:0)|(e.Shift?4:0);candidate.Discord=false;
    if(!candidate.Valid()){error.Text=L("Choose a supported shortcut.","Выбери сочетание из подсказки.");return;}
    value.Key=candidate.Key;value.Modifiers=candidate.Modifiers;capture=false;key.Text=value.Chord();error.Text="";
   };
   on.CheckedChanged+=(s,e)=>sync();mute.CheckedChanged+=(s,e)=>sync();sync();
   save.Click+=(s,e)=>{value.Enabled=on.Checked;value.Discord=mute.Checked;value.MuteKey=(int)Keys.F13+list.SelectedIndex;
    if(!value.Valid()){error.Text=L("Choose different keys for dictation and Discord.","Для диктовки и Discord нужны разные клавиши.");return;}
    if(value.Discord&&manualConfirmationRequired){
     var answer=MessageBox.Show(f,L("Doter could not verify active Push to Mute. Have you checked the same key in Discord, closed keybind settings, and selected Voice Activity?","Doter не смог подтвердить активную «Обратную рацию». Ты проверил то же сочетание в Discord, закрыл настройки горячих клавиш и выбрал активацию по голосу?"),L("Confirm manually","Подтвердить вручную"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
     if(answer!=DialogResult.Yes)return;
    }
    string err=apply(value);if(!String.IsNullOrEmpty(err)){error.Text=err;return;}f.DialogResult=DialogResult.OK;};
   buttons.Controls.Add(save);buttons.Controls.Add(cancel);
   foreach(Control c in new Control[]{on,key,help,mute,autoSetup,autoHelp,reuseEmpty,keyRow,bindStatus,note,error,buttons}){c.Margin=new Padding(3,5,3,5);rows.Controls.Add(c);}
   f.Controls.Add(rows);f.CancelButton=cancel;return f.ShowDialog(owner)==DialogResult.OK?value:original;
  }
 }
}
