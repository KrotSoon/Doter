using System;using System.IO;using System.Diagnostics;using System.Runtime.InteropServices;using System.Threading;using Microsoft.Win32;using System.Collections.Generic;using System.Text;
class BannerGuard{
 const string Key=@"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings\OpenAI.Codex_2p2nqsd0c76g0!App";static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DoterPortable","Data");static readonly string Lease=Path.Combine(Root,"banner-lease.txt");static readonly string Log=Path.Combine(Root,"banner-guard.log");
 delegate bool EnumProc(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(EnumProc f,IntPtr l);[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr h,string name);[DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);[DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageTimeout(IntPtr h,uint msg,IntPtr wp,string lp,uint flags,uint timeout,out IntPtr result);
 static void WriteLog(string s){try{if(File.Exists(Log)&&new FileInfo(Log).Length>=262144){string old=Log+".1";if(File.Exists(old))File.Delete(old);File.Move(Log,old);if(new FileInfo(old).Length>262656)File.Delete(old);}File.AppendAllText(Log,DateTime.Now.ToString("o")+" "+s+Environment.NewLine);}catch{}}
 static void Changed(){IntPtr r;try{SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,Key,2,100,out r);}catch{}}
 static void Restore(){
  if(!File.Exists(Lease))return;
  string content=File.ReadAllText(Lease).Trim();
  var lines=content=="absent"||content=="1"?new[]{"ShowBanner="+content}:content.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
  var entries=new List<KeyValuePair<string,string>>();
  foreach(string line in lines){int i=line.IndexOf('=');if(i<1)throw new Exception("invalid lease");string n=line.Substring(0,i),v=line.Substring(i+1);if(n=="ShowBanner"||n=="AllowSound"){if(v!="absent"&&v!="1")throw new Exception("invalid DWORD lease");}else if(n=="SoundFile"){if(v!="absent"&&!v.StartsWith("string:"))throw new Exception("invalid sound lease");if(v.StartsWith("string:"))Convert.FromBase64String(v.Substring(7));}else throw new Exception("invalid lease field");entries.Add(new KeyValuePair<string,string>(n,v));}
  using(var k=Registry.CurrentUser.OpenSubKey(Key,true)){if(k==null)throw new Exception("notification settings missing");foreach(var entry in entries){object cur=k.GetValue(entry.Key,null);bool ours=entry.Key=="SoundFile"?cur is string&&(string)cur=="":cur is int&&(int)cur==0;if(ours){if(entry.Value=="absent")k.DeleteValue(entry.Key,false);else if(entry.Key=="SoundFile")k.SetValue(entry.Key,Encoding.UTF8.GetString(Convert.FromBase64String(entry.Value.Substring(7))),RegistryValueKind.String);else k.SetValue(entry.Key,1,RegistryValueKind.DWord);WriteLog("restored "+entry.Key);}else WriteLog("restore skipped: "+entry.Key+" already changed externally");}k.Flush();Changed();}File.Delete(Lease);
 }
 static void Suppress(){
  if(File.Exists(Lease))return;
  using(var k=Registry.CurrentUser.OpenSubKey(Key,true)){if(k==null)throw new Exception("notification settings missing");
   var pending=new List<string>();object banner=k.GetValue("ShowBanner",null),sound=k.GetValue("SoundFile",null);
   if(banner==null)pending.Add("ShowBanner=absent");else if(banner is int&&(int)banner==1)pending.Add("ShowBanner=1");else if(!(banner is int&&(int)banner==0))throw new Exception("unexpected ShowBanner");
   if(sound==null)pending.Add("SoundFile=absent");else if(sound is string&&k.GetValueKind("SoundFile")==RegistryValueKind.String){if((string)sound!="")pending.Add("SoundFile=string:"+Convert.ToBase64String(Encoding.UTF8.GetBytes((string)sound)));}else throw new Exception("unexpected SoundFile");
   if(pending.Count==0)return;
   string temp=Lease+".new";File.WriteAllLines(temp,pending);File.Move(temp,Lease);foreach(var item in pending){string n=item.Substring(0,item.IndexOf('='));if(n=="SoundFile")k.SetValue(n,"",RegistryValueKind.String);else k.SetValue(n,0,RegistryValueKind.DWord);WriteLog("suppressed "+n);}k.Flush();Changed();
  }
 }
 static IntPtr cachedHost=IntPtr.Zero;
 static bool IsHost(IntPtr h,int pid){uint owner;return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out owner)!=0&&owner==(uint)pid&&GetProp(h,"DoterPortableWindow")!=IntPtr.Zero;}
 static bool WindowVisible(int pid){
  if(!IsHost(cachedHost,pid)){cachedHost=IntPtr.Zero;EnumWindows((h,l)=>{if(!IsHost(h,pid))return true;cachedHost=h;return false;},IntPtr.Zero);}
  return cachedHost!=IntPtr.Zero&&IsWindowVisible(cachedHost)&&!IsIconic(cachedHost);
 }
 [STAThread]static void Main(string[] args){using(var mutex=new Mutex(false,"Local\\DoterBannerGuardV1")){bool acquired=false;try{try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}if(!acquired)return;Restore();if(args.Length!=1||args[0]=="--restore"||!PortableConfig.LoadWithoutUi()||!PortableConfig.Guard)return;int pid;if(!int.TryParse(args[0],out pid))return;using(var p=Process.GetProcessById(pid)){string expect=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"DoterNative.exe");if(!String.Equals(p.MainModule.FileName,expect,StringComparison.OrdinalIgnoreCase))throw new Exception("wrong host process");bool? last=null;while(!p.HasExited){bool show=WindowVisible(pid);if(last==null||show!=last.Value){if(show)Suppress();else Restore();last=show;}Thread.Sleep(60);}}}catch(Exception e){WriteLog("error: "+e.Message);}finally{if(acquired){try{Restore();}catch(Exception e){WriteLog("restore error: "+e.Message);}mutex.ReleaseMutex();}}}}
}
