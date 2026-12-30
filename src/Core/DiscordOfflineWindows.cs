using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;

// Stable Discord Desktop only. No shell command, forced termination, updater
// invocation, credential access, or undocumented Discord API.
internal sealed class DiscordOfflineWindows : DiscordOfflineSetup.IDriver {
 readonly string dataRoot;readonly CancellationToken cancellation;
 readonly int session;readonly SecurityIdentifier owner;
 string executable,profile,version;DiscordOfflineEvidence evidence;
 DiscordOfflineRecord.Template verifiedTemplate;
 bool restartAllowed=true;
 internal DiscordOfflineWindows(string dataRoot,CancellationToken cancel){
  this.dataRoot=dataRoot;cancellation=cancel;
  using(var self=Process.GetCurrentProcess())session=self.SessionId;
  using(var identity=WindowsIdentity.GetCurrent())owner=identity.User;
 }
 [DllImport("advapi32.dll",SetLastError=true)]static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr hwnd,int command);
 bool Owned(Process p){
  IntPtr token;
  if(!OpenProcessToken(p.Handle,8,out token))throw new InvalidOperationException("Cannot verify process user.");
  try{using(var id=new WindowsIdentity(token))return owner!=null&&owner.Equals(id.User);}finally{CloseHandle(token);}
 }
 [StructLayout(LayoutKind.Sequential)]internal struct UniqueProcess{
  internal uint Pid;internal System.Runtime.InteropServices.ComTypes.FILETIME Started;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct ProcessInfo{
  internal UniqueProcess Process;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]internal string Name;
  [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]internal string Service;
  internal uint Type,Status,Session;
  [MarshalAs(UnmanagedType.Bool)]internal bool Restartable;
 }
 [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)]static extern uint RmStartSession(out uint session,int flags,StringBuilder key);
 [DllImport("rstrtmgr.dll",CharSet=CharSet.Unicode)]static extern uint RmRegisterResources(uint session,uint fileCount,string[] files,uint appCount,[In] UniqueProcess[] processes,uint serviceCount,string[] services);
 [DllImport("rstrtmgr.dll")]static extern uint RmGetList(uint session,out uint needed,ref uint count,[In,Out] ProcessInfo[] list,ref uint reboot);
 [DllImport("rstrtmgr.dll")]static extern uint RmShutdown(uint session,uint flags,IntPtr callback);
 [DllImport("rstrtmgr.dll")]static extern uint RmCancelCurrentTask(uint session);
 [DllImport("rstrtmgr.dll")]static extern uint RmEndSession(uint session);
 static long Time(System.Runtime.InteropServices.ComTypes.FILETIME f){return ((long)f.dwHighDateTime<<32)|(uint)f.dwLowDateTime;}
 static UniqueProcess Stamp(Process p){
  long started=p.StartTime.ToUniversalTime().ToFileTimeUtc();
  return new UniqueProcess{Pid=(uint)p.Id,Started=new System.Runtime.InteropServices.ComTypes.FILETIME{dwHighDateTime=(int)(started>>32),dwLowDateTime=(int)started}};
 }
 static bool Same(UniqueProcess a,UniqueProcess b){return a.Pid==b.Pid&&Time(a.Started)==Time(b.Started);}
 bool Active(){return !cancellation.IsCancellationRequested;}
 internal sealed class Target{internal string Path;internal UniqueProcess Process;internal IntPtr Window;internal bool MainWindow{get{return Window!=IntPtr.Zero;}}}
 // No enumeration of arbitrary processes or command lines. Refuse ambiguous
 // variants, mixed executable versions, unknown ownership, or a changing PID.
 List<Target> Targets(bool onlyPrepared){
  var result=new List<Target>();string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(string name in new[]{"Discord","DiscordPTB","DiscordCanary","DiscordDevelopment"}){
   foreach(Process proc in Process.GetProcessesByName(name)){
    using(proc){
     try{
      if(proc.HasExited||!Owned(proc))continue;
      if(proc.SessionId!=session)throw new InvalidOperationException("Discord is running in another session for this user.");
      if(name!="Discord")throw new InvalidOperationException("Multiple Discord variants.");
      string path=proc.MainModule.FileName;
      if(!DiscordHold.IsDiscordInstall(proc.ProcessName,path,local)||!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
       throw new InvalidOperationException("Unsupported Discord installation.");
      if(onlyPrepared&&!String.Equals(path,executable,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Discord executable changed.");
      result.Add(new Target{Path=path,Process=Stamp(proc),Window=proc.MainWindowHandle});
     }catch(InvalidOperationException){try{if(proc.HasExited)continue;}catch{}throw;}
    }
   }
  }
  return result;
 }
 // Read-only Restart Manager resource lookup. This is separate from the
 // exact-PID shutdown session below and is never used to shut down resources.
 internal static bool VerifyResourceOwners(string lockFile,UniqueProcess[] expected,int expectedSession){
  uint rm=0;bool started=false;
  try{
   if(expected==null||expected.Length==0||!File.Exists(lockFile)||(File.GetAttributes(lockFile)&FileAttributes.ReparsePoint)!=0)return false;
   if(RmStartSession(out rm,0,new StringBuilder(33))!=0)return false;started=true;
   if(RmRegisterResources(rm,1,new[]{lockFile},0,null,0,null)!=0)return false;
   uint required=0,count=0,reboot=0,code=RmGetList(rm,out required,ref count,null,ref reboot);
   if(reboot!=0||(code!=234&&code!=0)||required==0||required>256)return false;
   var list=new ProcessInfo[required];count=required;
   if(RmGetList(rm,out required,ref count,list,ref reboot)!=0||reboot!=0||count==0||count>list.Length)return false;
   for(int i=0;i<count;i++){
    var item=list[i];
    if(item.Session!=(uint)expectedSession||!String.IsNullOrEmpty(item.Service)||!expected.Any(p=>Same(p,item.Process)))return false;
   }
   return true;
  }catch{return false;}finally{if(started)RmEndSession(rm);}
 }
 internal static bool VerifySyntheticOwner(string lockFile,int testPid){
  using(var subject=Process.GetProcessById(testPid))return VerifyResourceOwners(lockFile,new[]{Stamp(subject)},subject.SessionId);
 }
 public bool Prepare(){
  if(!Active()||!DiscordLevelDb.LoadNative())return false;
  try{
   var targets=Targets(false);var paths=targets.Select(x=>x.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
   if(paths.Count!=1||targets.Count(t=>t.MainWindow)!=1)return false;
   executable=paths[0];version=new DirectoryInfo(Path.GetDirectoryName(executable)).Name;
   var info=FileVersionInfo.GetVersionInfo(executable);verifiedTemplate=DiscordOfflineRecord.VerifiedVersionTemplate(version,(info.FileVersion??"").Trim(),(info.ProductVersion??"").Trim());
   if(verifiedTemplate==null)return false;
   profile=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"discord","Local Storage","leveldb"));
   if(!DiscordLevelDb.ValidDirectory(profile)||!VerifyResourceOwners(Path.Combine(profile,"LOCK"),targets.Select(t=>t.Process).ToArray(),session))return false;
   evidence=new DiscordOfflineEvidence(dataRoot,profile,version);
   return true;
  }catch{return false;}
 }
 public bool AllStopped(){try{return executable!=null&&Targets(true).Count==0;}catch{return false;}}
 public string CloseDetail{get;private set;}
 public bool MayRestart{get{return restartAllowed;}}
 bool CloseFailure(string detail){CloseDetail=detail;return false;}
 bool ProofLost(string detail){restartAllowed=false;return CloseFailure(detail);}
 public bool GracefulStop(Action<DiscordOfflineSetup.Phase> progress){
  if(!Active()||executable==null)return CloseFailure("close-not-ready");
  try{
   var targets=Targets(true);if(targets.Count==0)return true;
   if(targets.Count(t=>t.MainWindow)!=1||!StillVerifiedVersion())return ProofLost("installation-changed");
   var exact=targets.Select(t=>t.Process).ToArray();
   var main=targets.Single(t=>t.MainWindow);
   if(!VerifyResourceOwners(Path.Combine(profile,"LOCK"),exact,session))return ProofLost("profile-owner-changed");
   // Exact 1.0.9275 Windows application menu declares Alt+F4 as Exit /
   // app.quit(). The main window's ordinary close may only hide to tray.
   // Attempt this visible normal UI accelerator at most once.
   var quit=TryQuitShortcut(main);
   CloseDetail="quit-shortcut-"+quit;
   if(quit==DiscordHold.BindResult.ReleaseUnconfirmed){restartAllowed=false;return false;}
   if(quit==DiscordHold.BindResult.WrongApp||quit==DiscordHold.BindResult.KeysHeld||quit==DiscordHold.BindResult.Failed){
    if(Active()&&VerifyResourceOwners(Path.Combine(profile,"LOCK"),exact,session))RequestNormalShutdown(exact);
   }
   // Do not retry an uncertain input acceptance or use force. If the
   // client remains alive, ask the user to Quit from the tray.
   var wait=WaitForVerifiedExit(exact,5000);
   if(wait!=ExitWait.StillRunning)return wait==ExitWait.Stopped;
   if(String.IsNullOrEmpty(CloseDetail))CloseDetail="normal-close-still-running";
   progress(DiscordOfflineSetup.Phase.AwaitingTrayQuit);
   wait=WaitForVerifiedExit(exact,60000);
   if(wait==ExitWait.StillRunning)CloseDetail=(CloseDetail??"normal-close-still-running")+"; tray-quit-timeout";
   return wait==ExitWait.Stopped;
  }catch{return ProofLost("close-check-failed");}
 }
 bool ForegroundIs(Target target){
  if(!Active()||GetForegroundWindow()!=target.Window||!IsWindowVisible(target.Window)||IsIconic(target.Window))return false;
  try{
   uint pid;if(GetWindowThreadProcessId(target.Window,out pid)==0||pid!=target.Process.Pid)return false;
   using(var proc=Process.GetProcessById((int)pid)){
    if(proc.HasExited||proc.SessionId!=session||!Owned(proc)||!Same(Stamp(proc),target.Process)||proc.MainWindowHandle!=target.Window||
       !String.Equals(proc.MainModule.FileName,executable,StringComparison.OrdinalIgnoreCase))return false;
   }
   return Active()&&GetForegroundWindow()==target.Window;
  }catch{return false;}
 }
 DiscordHold.BindResult TryQuitShortcut(Target main){
  try{
   if(!Active()||main.Window==IntPtr.Zero||!StillVerifiedVersion())return DiscordHold.BindResult.WrongApp;
   uint current;GetWindowThreadProcessId(GetForegroundWindow(),out current);
   // Do not steal focus from an app the user switched to during preflight.
   using(var self=Process.GetCurrentProcess())if(current!=(uint)self.Id&&current!=main.Process.Pid)return DiscordHold.BindResult.WrongApp;
   if(!ForegroundIs(main)){
    if(IsIconic(main.Window))ShowWindowAsync(main.Window,9);
    SetForegroundWindow(main.Window);
    var watch=Stopwatch.StartNew();
    while(watch.ElapsedMilliseconds<1200&&Active()&&!ForegroundIs(main))Thread.Sleep(40);
   }
   try{return DiscordHold.QuitVerifiedDiscord(()=>ForegroundIs(main));}
   catch{return DiscordHold.BindResult.ReleaseUnconfirmed;}
  }catch{return DiscordHold.BindResult.WrongApp;}
 }
 enum ExitWait { Stopped, StillRunning, Blocked }
 ExitWait WaitForVerifiedExit(UniqueProcess[] exact,int milliseconds){
  var sw=Stopwatch.StartNew();
  while(Active()){
   if(!StillVerifiedVersion()){ProofLost("installation-changed");return ExitWait.Blocked;}
   var remaining=Targets(true);
   // No replacement process may inherit the earlier active-profile proof,
   // even if it is still hidden. Only the original exact PID/time records
   // can remain during closing, and the final check shares this same guard.
   if(remaining.Any(t=>!exact.Any(p=>Same(p,t.Process)))){ProofLost("process-lineage-changed");return ExitWait.Blocked;}
   if(remaining.Count==0)return ExitWait.Stopped;
   if(sw.ElapsedMilliseconds>=milliseconds)return ExitWait.StillRunning;
   Thread.Sleep(150);
  }
  return ExitWait.Blocked;
 }
 bool RequestNormalShutdown(UniqueProcess[] exact){
  uint rm=0;bool started=false;
  try{
   uint code=RmStartSession(out rm,0,new StringBuilder(33));
   if(code!=0)return CloseFailure("rm-session-"+code);started=true;
   // Register only exact process identity records, never files/services.
   code=RmRegisterResources(rm,0,null,(uint)exact.Length,exact,0,null);
   if(code!=0)return CloseFailure("rm-register-"+code);
   uint required=0,count=0,reboot=0;
   code=RmGetList(rm,out required,ref count,null,ref reboot);
   if(reboot!=0||(code!=234&&code!=0)||required>256||required==0)return CloseFailure("rm-list-"+code+"-reboot-"+reboot);
   var list=new ProcessInfo[required];count=required;
   code=RmGetList(rm,out required,ref count,list,ref reboot);
   if(code!=0||reboot!=0||count==0||count>list.Length)return CloseFailure("rm-read-list-"+code+"-reboot-"+reboot);
   for(int i=0;i<count;i++){
    var item=list[i];
    // No services, Explorer or critical components. Every reported process must
    // be one of the exact verified same-user Discord PIDs/start times.
    if(!String.IsNullOrEmpty(item.Service)||item.Type==3||item.Type==4||item.Type==1000||item.Session!=(uint)session||
       !exact.Any(p=>Same(p,item.Process)))return CloseFailure("rm-unexpected-target");
   }
   if(!Active()||!Targets(true).All(t=>exact.Any(p=>Same(p,t.Process))))return CloseFailure("targets-changed");
   // No RmForceShutdown flag. Windows may refuse to stop the app; do not kill it.
   var cancelGate=new object();bool cancelable=true;
   using(cancellation.Register(()=>ThreadPool.QueueUserWorkItem(_=>{
    lock(cancelGate){if(cancelable){try{RmCancelCurrentTask(rm);}catch{}}}
   }))){
    try{
     if(!Active())return CloseFailure("cancelled");
     code=RmShutdown(rm,0,IntPtr.Zero);
     if(code!=0)return CloseFailure("rm-shutdown-"+code);
    }
    finally{lock(cancelGate)cancelable=false;}
   }
   return true;
  }catch{return CloseFailure("rm-check-failed");}
  finally{if(started)RmEndSession(rm);}
 }
 bool StillVerifiedVersion(){
  try{
   var info=FileVersionInfo.GetVersionInfo(executable);
   return DiscordOfflineRecord.VerifiedVersionTemplate(new DirectoryInfo(Path.GetDirectoryName(executable)).Name,(info.FileVersion??"").Trim(),(info.ProductVersion??"").Trim())!=null;
  }catch{return false;}
 }
 public DiscordOfflineRecord.IStore OpenLocked(){return Active()&&AllStopped()&&StillVerifiedVersion()?DiscordLevelDb.OpenExisting(profile):null;}
 public DiscordOfflineRecord.Template LoadTemplate(){return verifiedTemplate;}
 public bool SaveTemplate(DiscordOfflineRecord.Template template){return template!=null&&verifiedTemplate!=null&&template.Key==verifiedTemplate.Key;}
 public bool Backup(DiscordOfflineRecord.Change plan){return Active()&&AllStopped()&&StillVerifiedVersion()&&evidence.Backup(plan)&&StillVerifiedVersion();}
 public bool Restart(){
  try{
   if(!restartAllowed||!AllStopped()||!StillVerifiedVersion())return false;
   string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   if(!File.Exists(executable)||!DiscordHold.IsDiscordInstall("Discord",executable,local)||(File.GetAttributes(executable)&FileAttributes.ReparsePoint)!=0)return false;
   using(var child=Process.Start(new ProcessStartInfo(executable){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(executable)})){
    if(child==null)return false;
    var sw=Stopwatch.StartNew();
    while(sw.ElapsedMilliseconds<16000){
     if(Targets(true).Any(t=>t.MainWindow))return true;
     if(child.HasExited)return false;
     Thread.Sleep(150);
    }
   }
  }catch{}
  return false;
 }
}
