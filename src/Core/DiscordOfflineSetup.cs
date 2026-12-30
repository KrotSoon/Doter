using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

// A restart is a user-confirmed transaction. All logical reads/writes are made
// only after the exact client has stopped and LevelDB has obtained its own lock.
internal static class DiscordOfflineSetup {
 internal enum Stage { Ready, NeedCalibrationOrBlank, Unsupported, Conflict, CloseBlocked, StorageBlocked, BackupFailed, WriteFailed, Uncertain, Cancelled }
 internal enum Phase { Preflight, Closing, AwaitingTrayQuit, Reading, Saving, Restarting }
 internal enum RestartState { NotAttempted, AlreadyRunning, Restarted, Unconfirmed, WithheldForIntegrity, WithheldForCloseSafety }
 internal sealed class Outcome {internal Stage Status;internal int Key;internal bool Changed,TemplateSaved;internal string CloseDetail;internal RestartState Restart;internal bool Restarted{get{return Restart==RestartState.Restarted;}}internal Outcome(Stage status){Status=status;}}
 internal interface IDriver {
  bool Prepare();
  bool GracefulStop(Action<Phase> progress);
  string CloseDetail{get;}
  bool MayRestart{get;}
  bool AllStopped();
  DiscordOfflineRecord.IStore OpenLocked();
  DiscordOfflineRecord.Template LoadTemplate();
  bool SaveTemplate(DiscordOfflineRecord.Template template);
  bool Backup(DiscordOfflineRecord.Change plan);
  bool Restart();
 }
 internal static Outcome Run(IDriver driver,int wanted,int oldTrigger,int newTrigger,bool reuseEmpty,Func<bool> active,Action<Phase> progress=null){
  Action<Phase> report=phase=>{if(progress!=null)try{progress(phase);}catch{}};
  var result=new Outcome(Stage.Unsupported);bool attemptedStop=false,writeStarted=false;
  try{
   if(!active()){result.Status=Stage.Cancelled;return result;}
   report(Phase.Preflight);if(!driver.Prepare())return result;
   if(!active()){result.Status=Stage.Cancelled;return result;}
   attemptedStop=true;report(Phase.Closing);
   bool stopped=driver.GracefulStop(report);result.CloseDetail=driver.CloseDetail;
   if(!stopped||!driver.AllStopped()){result.Status=active()?Stage.CloseBlocked:Stage.Cancelled;return result;}
   if(!active()){result.Status=Stage.Cancelled;return result;}
   report(Phase.Reading);using(var store=driver.OpenLocked()){
    if(store==null||!driver.AllStopped()){result.Status=Stage.StorageBlocked;return result;}
    var plan=DiscordOfflineRecord.Plan(store.GetVersion(),store.GetMetadata(),store.GetKeybinds(),wanted,oldTrigger,newTrigger,DateTime.UtcNow,driver.LoadTemplate(),reuseEmpty);
    result.Key=plan.Key;
    if(plan.Status==DiscordOfflineRecord.Status.NeedsKnownRow){result.Status=Stage.NeedCalibrationOrBlank;return result;}
    if(plan.Status==DiscordOfflineRecord.Status.Conflict){result.Status=Stage.Conflict;return result;}
    if(plan.Status!=DiscordOfflineRecord.Status.Planned&&plan.Status!=DiscordOfflineRecord.Status.AlreadyConfigured){result.Status=Stage.StorageBlocked;return result;}
    if(!active()||!driver.AllStopped()){result.Status=Stage.Cancelled;return result;}
    if(plan.Status==DiscordOfflineRecord.Status.Planned){
     // Approval and backup precede the only pair write; once a synchronous write
     // starts, finish its readback/rollback while still holding the DB lock.
     report(Phase.Saving);var applied=DiscordOfflineRecord.Apply(store,plan,p=>{
      if(!active()||!driver.AllStopped()||!driver.Backup(p)||!active()||!driver.AllStopped())return false;
      writeStarted=true;return true;
     });
     if(applied!=DiscordOfflineRecord.Status.RollbackFailed)writeStarted=false;
     if(applied!=DiscordOfflineRecord.Status.Verified){
      result.Status=applied==DiscordOfflineRecord.Status.BackupFailed?Stage.BackupFailed:
       applied==DiscordOfflineRecord.Status.RollbackFailed?Stage.Uncertain:
       applied==DiscordOfflineRecord.Status.Conflict?Stage.Conflict:Stage.WriteFailed;
      return result;
     }
     result.Changed=true;
    }
    result.TemplateSaved=driver.SaveTemplate(new DiscordOfflineRecord.Template{Key=plan.Key,Shortcut=plan.Shortcut});
    result.Status=Stage.Ready;
   }
   return result;
  }catch{result.Status=Stage.Uncertain;return result;}
  finally{
   // Restart only if this run attempted a stop, no client is still alive and
   // the store has already been disposed. Never terminate remaining processes.
   if(attemptedStop){
    if(writeStarted&&result.Status==Stage.Uncertain)result.Restart=RestartState.WithheldForIntegrity;
    else try{
     if(!driver.MayRestart)result.Restart=RestartState.WithheldForCloseSafety;
     else if(driver.AllStopped()){report(Phase.Restarting);result.Restart=driver.Restart()?RestartState.Restarted:RestartState.Unconfirmed;}
     else result.Restart=RestartState.AlreadyRunning;
    }catch{result.Restart=RestartState.Unconfirmed;}
   }
  }
 }
}

// Current-user private file, carrying only exact before/after binding bytes and
// their origin metadata. No other localStorage records are read or copied.
internal sealed class DiscordOfflineEvidence{
 readonly string root,version,profileDigest;
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=8000000,RecursionLimit=10};
 internal DiscordOfflineEvidence(string root,string profile,string version){
  this.root=root;this.version=version;
  using(var sha=SHA256.Create())profileDigest=Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(profile).ToUpperInvariant())));
 }
 string PathFor(string name){return Path.Combine(root,name);}
 static byte[] Protect(byte[] bytes){return ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser);}
 static byte[] Unprotect(byte[] bytes){return ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);}
 bool Write(string name,Dictionary<string,object> payload,bool replace=true){
  string target=PathFor(name),temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   Directory.CreateDirectory(root);
   for(var part=new DirectoryInfo(root);part!=null;part=part.Parent)if((part.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)return false;
   byte[] encrypted=Protect(Encoding.UTF8.GetBytes(Json.Serialize(payload)));
   using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.WriteThrough)){
    file.Write(encrypted,0,encrypted.Length);file.Flush(true);
   }
   if(File.Exists(target)){if(!replace)return false;File.Replace(temp,target,null);}else File.Move(temp,target);
   return File.ReadAllBytes(target).SequenceEqual(encrypted);
  }catch{return false;}finally{try{if(File.Exists(temp))File.Delete(temp);}catch{}}
 }
 Dictionary<string,object> Header(){return new Dictionary<string,object>{{"version",version},{"profile",profileDigest}};}
 internal bool SaveTemplate(DiscordOfflineRecord.Template t){
  if(!DiscordOfflineRecord.ValidTemplate(t,0,0))return false;
  var data=Header();data.Add("key",t.Key);data.Add("shortcut",t.Shortcut);return Write("discord-binding-template.dpapi",data);
 }
 internal DiscordOfflineRecord.Template LoadTemplate(){
  try{
   if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return null;
   string path=PathFor("discord-binding-template.dpapi");
   var info=new FileInfo(path);if(!info.Exists||info.Length>8192||(info.Attributes&FileAttributes.ReparsePoint)!=0)return null;
   var d=Json.DeserializeObject(Encoding.UTF8.GetString(Unprotect(File.ReadAllBytes(path)))) as Dictionary<string,object>;object v,p,k,s;
   if(d==null||!d.TryGetValue("version",out v)||!d.TryGetValue("profile",out p)||!d.TryGetValue("key",out k)||!d.TryGetValue("shortcut",out s)||
      !String.Equals(v as string,version,StringComparison.Ordinal)||!String.Equals(p as string,profileDigest,StringComparison.Ordinal)||!(k is int)||!(s is string))return null;
   var result=new DiscordOfflineRecord.Template{Key=(int)k,Shortcut=(string)s};return DiscordOfflineRecord.ValidTemplate(result,0,0)?result:null;
  }catch{return null;}
 }
 internal bool Backup(DiscordOfflineRecord.Change plan){
  var data=Header();
  data.Add("keybindsBefore",Convert.ToBase64String(plan.Before));data.Add("keybindsAfter",Convert.ToBase64String(plan.After));
  data.Add("metaBefore",Convert.ToBase64String(plan.BeforeMeta));data.Add("metaAfter",Convert.ToBase64String(plan.AfterMeta));
  return Write("discord-binding-backup-"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffff",System.Globalization.CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")+".dpapi",data,false);
 }
}
