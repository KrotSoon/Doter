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
 public static bool TrySelection(Uri uri,bool navigationReady,bool confirmed,out string id,out string canonical){id=null;canonical=null;string valid;if(!navigationReady||!confirmed||!TryTarget(uri,out valid))return false;id=valid;canonical="https://chatgpt.com/dots?id="+Uri.EscapeDataString(valid);return true;}
 public static bool SaveSelection(Uri uri,bool guard,bool usage){string id,canonical;if(!TrySelection(uri,true,true,out id,out canonical))return false;try{Directory.CreateDirectory(Data);var data=new Dictionary<string,object>{{"url",canonical},{"suppressDesktopNotifications",guard},{"showCodexUsageSameAccount",usage}};string temp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllText(temp,new JavaScriptSerializer().Serialize(data));if(File.Exists(Config))File.Replace(temp,Config,null);else File.Move(temp,Config);}finally{if(File.Exists(temp))File.Delete(temp);}Id=id;Url=canonical;Guard=guard;Usage=usage;return true;}catch{return false;}}
 internal static bool RequiresRestart(string appliedId,bool appliedGuard,string selectedId,bool selectedGuard){
  return !String.Equals(appliedId,selectedId,StringComparison.Ordinal)||appliedGuard!=selectedGuard;
 }
 public static bool Load(bool force,Action<IWin32Window> dictationSettings=null,Func<IWin32Window,string,bool,bool> authorizeChange=null,IWin32Window owner=null){
  Directory.CreateDirectory(Data);bool valid=authorizeChange!=null?Id!=null:LoadWithoutUi();if(valid&&!force)return true;
  using(var f=new Form{Text="Doter — Setup",Width=570,Height=dictationSettings!=null?494:390,StartPosition=owner==null?FormStartPosition.CenterScreen:FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
   var label=new Label{Left=16,Top=16,Width=520,Height=58,Text=Text("Paste the official link to your own Dot. Examples:\r\nhttps://chatgpt.com/dots?id=YOUR_ID or https://chatgpt.com/dots/YOUR_ID","Вставьте официальную ссылку на своего Дота. Примеры:\r\nhttps://chatgpt.com/dots?id=YOUR_ID или https://chatgpt.com/dots/YOUR_ID")};
   var input=new TextBox{Left=16,Top=78,Width=520,Text=valid?Url:""};
   var help=new Label{Left=16,Top=112,Width=520,Height=55,Text=Text("Doter uses a separate local browser profile. Sign in yourself when ChatGPT opens. No accounts or browser cookies are imported.","Doter использует отдельный локальный профиль браузера. Войдите сами, когда откроется ChatGPT. Аккаунты и данные браузера не импортируются.")};
   var guard=new CheckBox{Left=16,Top=174,Width=520,Height=40,Text=Text("Optional: temporarily suppress ALL official ChatGPT Desktop banners and sounds while Doter is visible. Restore previous values when hidden or exiting.","Необязательно: временно отключать ВСЕ уведомления и звуки ChatGPT Desktop при открытом окне Doter. Настройки восстановятся при скрытии или выходе."),Checked=valid&&Guard};
   var usage=new CheckBox{Left=16,Top=218,Width=520,Height=44,Text=Text("Optional: show local Codex usage inside this Dot window. Confirm that your installed Codex account matches the account you will sign in with here.","Необязательно: показывать лимиты Codex. Подтвердите, что локальный аккаунт Codex совпадает с аккаунтом, в который вы войдёте здесь."),Checked=valid&&Usage};
   input.TextChanged+=(s,e)=>usage.Checked=false;
   var err=new Label{Left=16,Top=265,Width=520,Height=25,ForeColor=Color.Firebrick};
   var save=new Button{Left=348,Top=297,Width=92,Height=32,Text=Text("Continue","Продолжить")};var cancel=new Button{Left=444,Top=297,Width=92,Height=32,Text=Text("Cancel","Отмена"),DialogResult=DialogResult.Cancel};
   save.Click+=(s,e)=>{Uri u;string id;if(!Uri.TryCreate(input.Text.Trim(),UriKind.Absolute,out u)||!TryTarget(u,out id)){err.Text=Text("Use a valid HTTPS chatgpt.com Dot link, with exactly one ID.","Введите корректную HTTPS-ссылку на Дота с одним идентификатором.");return;}if(authorizeChange!=null&&!authorizeChange(f,id,guard.Checked))return;if(!SaveSelection(u,guard.Checked,usage.Checked)){err.Text=Text("Could not save local preferences.","Не удалось сохранить локальные настройки.");return;}f.DialogResult=DialogResult.OK;};
   if(dictationSettings!=null){var dictation=new Button{Left=16,Top=263,Width=340,Height=32,Text=Text("Dictation shortcut and Discord…","Горячая клавиша диктовки и Discord…")};dictation.Click+=(s,e)=>dictationSettings(f);f.Controls.Add(dictation);err.Top+=42;save.Top+=42;cancel.Top+=42;}
   if(authorizeChange!=null){
    var live=new Label{Left=16,Top=307,Width=520,Height=48,Text=Text("Dictation and usage changes apply immediately. Saving a different Dot or notification setting requires reopening Doter.","Диктовка и лимиты меняются сразу. Для смены Dot или режима уведомлений потребуется повторно открыть Doter.")};
    f.Controls.Add(live);err.Top+=52;save.Top+=52;cancel.Top+=52;save.Text=Text("Apply","Применить");
   }
   f.Controls.AddRange(new Control[]{label,input,help,guard,usage,err,save,cancel});f.AcceptButton=save;f.CancelButton=cancel;return (owner==null?f.ShowDialog():f.ShowDialog(owner))==DialogResult.OK;
  }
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
  if(RequiresRestart(test,false,test,false)||!RequiresRestart(test,false,"another",false)||!RequiresRestart(test,false,test,true))return 5;
  return 0;
 }
}
