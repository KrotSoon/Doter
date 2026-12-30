using System;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using System.Drawing;

// Only the pasted Dot URL and explicit local notification preference are persisted.
internal static class PortableConfig {
 public static readonly string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DoterPortable","Data");
 static string Config { get {return Path.Combine(Data,"config.json");} }
 static readonly Regex IdPattern=new Regex(@"\A[A-Za-z0-9_~-]{1,256}\z");
 public static string Id {get;private set;}
 public static string Url {get;private set;}
 public static bool Guard {get;private set;} public static bool Usage {get;private set;}
 public static bool TryTarget(Uri uri,out string id){
  id=null;
  if(uri==null||!uri.IsAbsoluteUri||uri.Scheme!="https"||!String.Equals(uri.Host,"chatgpt.com",StringComparison.OrdinalIgnoreCase)||!uri.IsDefaultPort||uri.UserInfo.Length!=0)return false;
  try {
   string path=Uri.UnescapeDataString(uri.AbsolutePath);if(path.EndsWith("/"))path=path.Substring(0,path.Length-1);
   string queryId=null;int count=0;
   foreach(string item in uri.Query.TrimStart('?').Split('&')){int i=item.IndexOf('=');if(i<0){if(Uri.UnescapeDataString(item)=="id")count++;continue;}if(Uri.UnescapeDataString(item.Substring(0,i))!="id")continue;count++;queryId=Uri.UnescapeDataString(item.Substring(i+1));}
   if(path=="/dots"){if(count!=1)return false;id=queryId;}
   else if(path.StartsWith("/dots/",StringComparison.Ordinal)){id=path.Substring(6);if(count!=0)return false;}
   else return false;
   if(id==null||!IdPattern.IsMatch(id)){id=null;return false;}return true;
  }catch{id=null;return false;}
 }
 public static bool IsTarget(Uri uri){string id;return Id!=null&&TryTarget(uri,out id)&&String.Equals(id,Id,StringComparison.Ordinal);}
 public static bool LoadWithoutUi(){
  try{var d=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Config));object u,g,q;Uri uri;string id;
   if(!d.TryGetValue("url",out u)||!(u is string)||!Uri.TryCreate((string)u,UriKind.Absolute,out uri)||!TryTarget(uri,out id))return false;
   Id=id;Url="https://chatgpt.com/dots?id="+Uri.EscapeDataString(id);Guard=d.TryGetValue("suppressDesktopNotifications",out g)&&g is bool&&(bool)g;Usage=d.TryGetValue("showCodexUsageSameAccount",out q)&&q is bool&&(bool)q;return true;
  }catch{return false;}
 }
 public static bool IsRussian(){try{return String.Equals(File.ReadAllText(Path.Combine(Data,"language.txt")).Trim(),"ru",StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 public static string Text(string en,string ru){return IsRussian()?ru:en;}
 // Pure validation: no profile, account or filesystem access. Only a confirmed, loaded page may be selected.
 internal static bool ReopenSelectionAllowed(bool existing,string canonical,string previous){return !existing||(!String.IsNullOrEmpty(previous)&&String.Equals(canonical,previous,StringComparison.Ordinal));}
 public static bool TrySelection(Uri uri,bool navigationReady,bool confirmed,out string id,out string canonical){id=null;canonical=null;string valid;if(!navigationReady||!confirmed||!TryTarget(uri,out valid))return false;id=valid;canonical="https://chatgpt.com/dots?id="+Uri.EscapeDataString(valid);return true;}
 public static bool SaveSelection(Uri uri,bool guard,bool usage){string id,canonical;if(!TrySelection(uri,true,true,out id,out canonical))return false;try{Directory.CreateDirectory(Data);var data=new Dictionary<string,object>{{"url",canonical},{"suppressDesktopNotifications",guard},{"showCodexUsageSameAccount",usage}};string temp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,new JavaScriptSerializer().Serialize(data));if(File.Exists(Config))File.Replace(temp,Config,null);else File.Move(temp,Config);}finally{if(File.Exists(temp))File.Delete(temp);}Id=id;Url=canonical;Guard=guard;Usage=usage;return true;}catch{return false;}}
 internal static bool RequiresRestart(string appliedId,bool appliedGuard,string selectedId,bool selectedGuard){
  return !String.Equals(appliedId,selectedId,StringComparison.Ordinal)||appliedGuard!=selectedGuard;
 }
 // Build the editor independently of storage so layout can be tested using synthetic preferences.
 internal static Form CreateSetupDialog(bool valid,string url,bool initialGuard,bool initialUsage,bool russian,Action<IWin32Window> dictationSettings,Func<IWin32Window,string,bool,bool> authorizeChange,Func<Uri,bool,bool,bool> persist,IWin32Window owner){
  Func<string,string,string> l=(en,ru)=>russian?ru:en;
  var f=new Form{
   Text=l("Doter · Settings","Doter · Настройки"),Font=new Font("Segoe UI",10),
   AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,
   ClientSize=new Size(690,dictationSettings!=null?790:authorizeChange!=null?660:620),MinimumSize=new Size(480,390),
   StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,
   FormBorderStyle=FormBorderStyle.Sizable,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=owner==null,
   BackColor=SetupSurface,ForeColor=SetupInk
  };
  f.HandleCreated+=(s,e)=>TryDarkCaption(f.Handle);
  var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=SetupSurface,TabIndex=0,TabStop=false};
  var body=SetupRows(SetupSurface,20);body.Dock=DockStyle.Top;
  var wrapped=new List<Control>();
  Action<TableLayoutPanel,Control> add=(table,control)=>{
   int row=table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
   control.Dock=DockStyle.Fill;table.Controls.Add(control,0,row);
  };
  Func<string,Color,FontStyle,float,Padding,Label> label=(text,color,style,size,margin)=>{
   var result=new Label{Text=text,UseMnemonic=false,AutoSize=true,ForeColor=color,Font=new Font("Segoe UI",size,style),Margin=margin};
   wrapped.Add(result);return result;
  };
  Func<string,TableLayoutPanel> group=title=>{
   var card=SetupRows(SetupCard,16);card.Margin=new Padding(0,0,0,12);
   card.Paint+=(s,e)=>{var r=card.ClientRectangle;r.Width--;r.Height--;if(r.Width>0&&r.Height>0)using(var pen=new Pen(SetupBorder))e.Graphics.DrawRectangle(pen,r);};
   add(body,card);
   add(card,label(title,SetupInk,FontStyle.Bold,11,new Padding(0,0,0,12)));
   return card;
  };

  add(body,label(l("Settings","Настройки"),SetupInk,FontStyle.Bold,17,new Padding(0,0,0,4)));
  add(body,label(l("Doter preferences for this device.","Локальные параметры Doter на этом устройстве."),SetupMuted,FontStyle.Regular,10,new Padding(0,0,0,18)));

  var account=group(l("Your Dot","Ваш Дот"));
  add(account,label(l("Dot address","Адрес Дота"),SetupInk,FontStyle.Regular,10,new Padding(0,0,0,5)));
  var input=new TextBox{
   Text=valid?url:"",AccessibleName=l("Dot address","Адрес Дота"),BackColor=SetupField,ForeColor=SetupInk,
   BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(0,0,0,6),TabIndex=0
  };
  add(account,input);
  add(account,label(l("https://chatgpt.com/dots?id=YOUR_ID","https://chatgpt.com/dots?id=YOUR_ID"),SetupMuted,FontStyle.Regular,9,new Padding(0,0,0,9)));
  add(account,label(l("Doter uses its own browser profile. Sign in yourself when ChatGPT opens. Accounts and browser cookies are not imported.","Doter использует отдельный профиль браузера. Войдите сами, когда откроется ChatGPT. Аккаунты и куки браузера не импортируются."),SetupMuted,FontStyle.Regular,10,new Padding(0)));
  var err=label("",SetupError,FontStyle.Regular,10,new Padding(0,8,0,0));err.Visible=false;add(account,err);

  var integration=group(l("Desktop integration","Интеграция с приложением"));
  var guard=SetupCheck(l("Suppress desktop notifications","Скрывать уведомления ChatGPT Desktop"),valid&&initialGuard);
  wrapped.Add(guard);add(integration,guard);
  add(integration,label(l("Temporarily suppress all official ChatGPT Desktop banners and sounds while Doter is visible. Previous values are restored when hidden or exiting.","Временно отключает все баннеры и звуки официального ChatGPT Desktop, пока Doter виден. При скрытии или выходе прежние значения восстанавливаются."),SetupMuted,FontStyle.Regular,10,new Padding(22,0,0,14)));
  var usage=SetupCheck(l("Show Codex usage (same account only)","Показывать лимиты Codex (тот же аккаунт)"),valid&&initialUsage);
  wrapped.Add(usage);add(integration,usage);
  add(integration,label(l("Enable only if the installed Codex account matches the ChatGPT account you use in Doter.","Включайте только если аккаунт в установленном Codex совпадает с аккаунтом ChatGPT, используемым в Doter."),SetupMuted,FontStyle.Regular,10,new Padding(22,0,0,0)));
  input.TextChanged+=(s,e)=>{usage.Checked=false;err.Visible=false;};

  if(dictationSettings!=null){
   var voice=group(l("Voice & Discord","Голос и Discord"));
   add(voice,label(l("Configure the dictation shortcut and Discord microphone behavior.","Настройте горячую клавишу диктовки и поведение микрофона Discord."),SetupMuted,FontStyle.Regular,10,new Padding(0,0,0,12)));
   var dictation=SetupButton(l("Dictation and Discord…","Диктовка и Discord…"),false);
   dictation.AutoSize=true;dictation.AutoSizeMode=AutoSizeMode.GrowAndShrink;dictation.Padding=new Padding(12,5,12,5);dictation.MinimumSize=new Size(0,36);
   dictation.Click+=(s,e)=>dictationSettings(f);
   var actionRow=new FlowLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,WrapContents=false,Margin=new Padding(0),Padding=new Padding(0)};
   actionRow.Controls.Add(dictation);add(voice,actionRow);
  }
  if(authorizeChange!=null)
   add(body,label(l("Dictation settings take effect when saved in their own dialog. Usage changes apply here. Changing the Dot or notification control requires reopening Doter.","Диктовка применяется при сохранении в своём окне. Лимиты применяются здесь. Для смены Дота или режима уведомлений нужно заново открыть Doter."),SetupMuted,FontStyle.Regular,9,new Padding(2,0,2,0)));

  var footer=new Panel{Dock=DockStyle.Bottom,Height=68,BackColor=SetupSurface,TabIndex=1};
  footer.Paint+=(s,e)=>{using(var pen=new Pen(SetupBorder))e.Graphics.DrawLine(pen,0,0,footer.ClientSize.Width,0);};
  var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.RightToLeft,WrapContents=false,Padding=new Padding(16,12,16,12)};
  var save=SetupButton(authorizeChange==null?l("Continue","Продолжить"):l("Apply","Применить"),true);
  var cancel=SetupButton(l("Cancel","Отмена"),false);cancel.DialogResult=DialogResult.Cancel;
  cancel.TabIndex=1;save.TabIndex=0;buttons.Controls.Add(save);buttons.Controls.Add(cancel);footer.Controls.Add(buttons);
  Action<string> showError=message=>{err.Text=message;err.Visible=true;body.PerformLayout();f.ActiveControl=input;scroll.ScrollControlIntoView(err);};
  save.Click+=(s,e)=>{
   Uri u;string id;
   if(!Uri.TryCreate(input.Text.Trim(),UriKind.Absolute,out u)||!TryTarget(u,out id)){
    showError(l("Use a valid HTTPS chatgpt.com Dot link with exactly one ID.","Нужна корректная HTTPS-ссылка на Дота chatgpt.com с одним идентификатором."));return;
   }
   if(authorizeChange!=null&&!authorizeChange(f,id,guard.Checked))return;
   if(!persist(u,guard.Checked,usage.Checked)){showError(l("Could not save local preferences.","Не удалось сохранить локальные настройки."));return;}
   f.DialogResult=DialogResult.OK;
  };

  // Keep the action bar visible and allow the cards to scroll on smaller or high-DPI screens.
  // Reserve scrollbar width even when it is hidden to avoid reflow bouncing at a height threshold.
  bool layingOut=false;
  Action reflow=()=>{
   if(layingOut||f.IsDisposed)return;layingOut=true;
   try{
    int available=Math.Max(100,scroll.ClientSize.Width-body.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-4);
    body.SuspendLayout();
    try{
     foreach(var control in wrapped){
      var parent=control.Parent as TableLayoutPanel;
      int inset=parent==body?0:parent.Padding.Horizontal+parent.Margin.Horizontal;
      int width=Math.Max(100,available-inset-control.Margin.Horizontal);
      if(control.MaximumSize.Width!=width)control.MaximumSize=new Size(width,0);
     }
    }finally{body.ResumeLayout(true);}
   }finally{layingOut=false;}
  };
  scroll.Controls.Add(body);f.Controls.Add(scroll);f.Controls.Add(footer);
  scroll.ClientSizeChanged+=(s,e)=>reflow();
  f.Shown+=(s,e)=>{
   var work=Screen.FromControl(f).WorkingArea;
   int w=Math.Min(f.Width,Math.Max(200,work.Width-24)),h=Math.Min(f.Height,Math.Max(200,work.Height-24));
   f.MinimumSize=new Size(Math.Min(f.MinimumSize.Width,w),Math.Min(f.MinimumSize.Height,h));
   f.Size=new Size(w,h);
   f.Location=new Point(Math.Max(work.Left,Math.Min(f.Left,work.Right-w)),Math.Max(work.Top,Math.Min(f.Top,work.Bottom-h)));
   reflow();
  };
  f.AcceptButton=save;f.CancelButton=cancel;reflow();
  return f;
 }
 static readonly Color SetupSurface=Color.FromArgb(23,23,23),SetupCard=Color.FromArgb(32,32,32),SetupField=Color.FromArgb(40,40,40),
  SetupBorder=Color.FromArgb(58,58,58),SetupInk=Color.FromArgb(243,244,244),SetupMuted=Color.FromArgb(171,173,179),
  SetupAccent=Color.FromArgb(225,0,138),SetupError=Color.FromArgb(255,155,167);
 static TableLayoutPanel SetupRows(Color color,int padding){
  var rows=new TableLayoutPanel{AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,RowCount=0,ColumnCount=1,Padding=new Padding(padding),BackColor=color,ForeColor=SetupInk};
  rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return rows;
 }
 static CheckBox SetupCheck(string text,bool value){
  return new CheckBox{Text=text,Checked=value,AutoSize=true,ForeColor=SetupInk,BackColor=SetupCard,Margin=new Padding(0,0,0,5),UseVisualStyleBackColor=false};
 }
 static Button SetupButton(string text,bool primary){
  var btn=new Button{Text=text,FlatStyle=FlatStyle.Flat,UseVisualStyleBackColor=false,BackColor=primary?SetupAccent:SetupField,
   ForeColor=primary?Color.White:SetupInk,Size=new Size(122,38),Margin=new Padding(6,0,0,0)};
  btn.FlatAppearance.BorderColor=primary?SetupAccent:SetupBorder;
  btn.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(204,0,125):Color.FromArgb(52,52,52);
  btn.FlatAppearance.MouseDownBackColor=primary?Color.FromArgb(183,0,112):Color.FromArgb(44,44,44);
  return btn;
 }
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
 static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
 static void TryDarkCaption(IntPtr handle){try{int enable=1;if(DwmSetWindowAttribute(handle,20,ref enable,4)!=0)DwmSetWindowAttribute(handle,19,ref enable,4);}catch{}}
 public static bool Load(bool force,Action<IWin32Window> dictationSettings=null,Func<IWin32Window,string,bool,bool> authorizeChange=null,IWin32Window owner=null){
  Directory.CreateDirectory(Data);bool valid=authorizeChange!=null?Id!=null:LoadWithoutUi();if(valid&&!force)return true;
  using(var f=CreateSetupDialog(valid,Url,Guard,Usage,IsRussian(),dictationSettings,authorizeChange,SaveSelection,owner))
   return (owner==null?f.ShowDialog():f.ShowDialog(owner))==DialogResult.OK;
 }
 public static string Script(string file){
  // Serialize the validated ID, never concatenate a raw URL or arbitrary input into JS.
  string id=new JavaScriptSerializer().Serialize(Id);
  string script=File.ReadAllText(file).Trim().TrimEnd(';');
  return "(()=>{const selected="+id+";const __doterExact=()=>{try{const u=new URL(location.href),id=selected;if(!/^[A-Za-z0-9_~-]{1,256}$/.test(id||'')||u.protocol!=='https:'||u.hostname!=='chatgpt.com'||u.port||u.username||u.password)return false;const p=decodeURIComponent(u.pathname).replace(/\\/$/,'');const ids=u.searchParams.getAll('id');return (p==='/dots'&&ids.length===1&&ids[0]===id)||(p==='/dots/'+id&&ids.length===0);}catch(_){return false;}};return ("+script+");})()";
 }
 public static int SelfTest(){
  const string test="example-dot_123~mock";string id;Id=test;
  string[] yes={"https://chatgpt.com/dots?id="+test,"https://chatgpt.com/dots/"+test,"https://chatgpt.com/dots?id=example-dot_123%7Emock"};
  string[] no={"https://chatgpt.com.evil.example/dots?id="+test,"http://chatgpt.com/dots?id="+test,"https://chatgpt.com:444/dots?id="+test,"https://x@chatgpt.com/dots?id="+test,"https://chatgpt.com/dots?id="+test+"&id=other","https://chatgpt.com/dots/"+test+"?id=other","https://chatgpt.com/c/"+test,"https://chatgpt.com/dots/other","https://chatgpt.com/dots/"+test+"/child","https://chatgpt.com/dots?id=%27%3Balert(1)"};
  foreach(string x in yes)if(!TryTarget(new Uri(x),out id)||id!=test||!IsTarget(new Uri(x)))return 1;
  foreach(string x in no)if(IsTarget(new Uri(x)))return 2; string canonical;Uri route=new Uri(yes[0]);if(TrySelection(route,false,true,out id,out canonical)||TrySelection(route,true,false,out id,out canonical)||TrySelection(new Uri("https://chatgpt.com/dots"),true,true,out id,out canonical)||TrySelection(new Uri(no[0]),true,true,out id,out canonical))return 3;if(!TrySelection(new Uri(yes[1]),true,true,out id,out canonical)||id!=test||canonical!=yes[0])return 4;
  if(!ReopenSelectionAllowed(true,yes[0],yes[0])||ReopenSelectionAllowed(true,yes[0],"https://chatgpt.com/dots?id=another")||!ReopenSelectionAllowed(false,yes[0],null))return 6;
  if(RequiresRestart(test,false,test,false)||!RequiresRestart(test,false,"another",false)||!RequiresRestart(test,false,test,true))return 5;
  return 0;
 }
}
