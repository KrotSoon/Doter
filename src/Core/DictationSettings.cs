using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;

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
  using(var f=new Form{Text=L("Dictation and Discord","Диктовка и Discord"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Font=new Font("Segoe UI",10)}){
   var rows=new TableLayoutPanel{AutoSize=true,ColumnCount=1,Padding=new Padding(16),Dock=DockStyle.Fill};
   var on=new CheckBox{AutoSize=true,Checked=value.Enabled,Text=L("Enable the global dictation shortcut","Включить глобальную клавишу диктовки")};
   var key=new Button{Text=value.Chord(),AutoSize=true,MinimumSize=new Size(220,32),AccessibleName=L("Record shortcut","Записать сочетание")};
   var help=new Label{AutoSize=true,MaximumSize=new Size(425,0),Text=L("Click the shortcut, then press Ctrl/Alt + a letter, digit or F1–F11; or use a dedicated F13–F24 key. Press once to dictate, again to transcribe. The draft is never sent.","Нажми на сочетание и введи Ctrl/Alt + букву, цифру или F1–F11 либо отдельную F13–F24. Первое нажатие начинает диктовку, второе вставляет текст в черновик, не отправляя его.")};
   var mute=new CheckBox{AutoSize=true,Checked=value.Discord,Text=L("Hold a Discord Push to Mute key during dictation","Удерживать клавишу Push to Mute в Discord на время диктовки")};
   var list=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=120,AccessibleName=L("Discord key","Клавиша Discord")};
   for(int i=13;i<=24;i++)list.Items.Add("F"+i);
   list.SelectedIndex=value.MuteKey-(int)Keys.F13;
   var note=new Label{AutoSize=true,MaximumSize=new Size(425,0),Text=L("Discord Desktop: use Voice Activity and assign the same key to Push to Mute (not Toggle Mute). Close Discord's keybind settings before testing. Doter cannot verify Discord received the key.","В Discord для ПК включи «Активация по голосу» и привяжи ту же клавишу к Push to Mute (не переключению микрофона). Перед проверкой закрой настройки биндов Discord. Doter не видит, принял ли Discord клавишу.")};
   var error=new Label{AutoSize=true,MaximumSize=new Size(425,0),ForeColor=Color.Firebrick};bool capture=false;
   var buttons=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.LeftToRight};
   var save=new Button{AutoSize=true,Text=L("Save","Сохранить")};
   var cancel=new Button{AutoSize=true,Text=L("Cancel","Отмена"),DialogResult=DialogResult.Cancel};
   Action sync=()=>{key.Enabled=on.Checked;mute.Enabled=on.Checked;list.Enabled=on.Checked&&mute.Checked;};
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
    string err=apply(value);if(!String.IsNullOrEmpty(err)){error.Text=err;return;}f.DialogResult=DialogResult.OK;};
   buttons.Controls.Add(save);buttons.Controls.Add(cancel);
   foreach(Control c in new Control[]{on,key,help,mute,list,note,error,buttons}){c.Margin=new Padding(3,5,3,5);rows.Controls.Add(c);}
   f.Controls.Add(rows);f.CancelButton=cancel;return f.ShowDialog(owner)==DialogResult.OK?value:original;
  }
 }
}
