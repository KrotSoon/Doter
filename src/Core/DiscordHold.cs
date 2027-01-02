using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal enum DiscordPresence { Absent, Running, Unknown }

internal interface IDictationHold : IDisposable {
 Task<bool> Start(int key);
 bool Pulse();
}

// A private child process owns the synthetic key, not the UI. EOF releases it even
// if the UI crashes; a missing heartbeat releases it if the UI or WebView hangs.
// The pipe only carries fixed commands, never audio, transcript or a Discord token.
internal sealed class DiscordHold : IDictationHold {
 Process child; bool closed;
 public async Task<bool> Start(int key){
  if(closed||!Allowed(key))return false;
  try{
   var p=new ProcessStartInfo(Application.ExecutablePath,"--discord-push-to-mute "+key){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
   };
   child=Process.Start(p);if(child==null)return false;
   child.StandardInput.AutoFlush=true;child.StandardInput.WriteLine("HOLD");
   var answer=child.StandardOutput.ReadLineAsync();
   return await Task.WhenAny(answer,Task.Delay(2200))==answer && await answer=="HELD" && !closed;
  }catch{return false;}
 }
 public bool Pulse(){
  try{if(closed||child==null||child.HasExited)return false;child.StandardInput.WriteLine("ALIVE");return true;}catch{return false;}
 }
 public void Dispose(){
  closed=true;var proc=child;child=null;if(proc==null)return;
  try{proc.StandardInput.Close();}catch{} // EOF is unconditional, not another toggle
  proc.Dispose();
 }
 internal static bool Allowed(int k){return k>=(int)Keys.F13 && k<=(int)Keys.F24;}
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] data,int size);
 [StructLayout(LayoutKind.Sequential)] struct INPUT{public uint type;public UNION value;}
 [StructLayout(LayoutKind.Explicit)] struct UNION{
  [FieldOffset(0)]public KEYBDINPUT keyboard;[FieldOffset(0)]public MOUSEINPUT mouse;
 }
 [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT{public int x,y;public uint data,flags,time;public UIntPtr extra;}
 static bool Send(int key,bool up){
  if(!Allowed(key))return false;
  return SendInput(1,new[]{KeyInput(key,up)},Marshal.SizeOf(typeof(INPUT)))==1;
 }
 static INPUT KeyInput(int key,bool up){
  return new INPUT{type=1,value=new UNION{keyboard=new KEYBDINPUT{vk=(ushort)key,flags=up?2u:0u}}};
 }
 static uint PulsePair(int key){
  if(!Allowed(key))return 0;
  // A single SendInput array puts both events in the input stream in order.
  // Don't leave the key down across a timer tick or depend on the form staying open.
  return SendInput(2,new[]{KeyInput(key,false),KeyInput(key,true)},Marshal.SizeOf(typeof(INPUT)));
 }
 internal enum BindResult { Sent, InvalidKey, WrongApp, KeysHeld, Failed, PartialReleased, ReleaseUnconfirmed, Expired }
 static readonly string[] DiscordNames={"Discord","DiscordPTB","DiscordCanary","DiscordDevelopment"};
 internal static bool IsDiscordInstall(string processName,string executable,string localAppData){
  try{
   if(String.IsNullOrEmpty(executable)||String.IsNullOrEmpty(localAppData))return false;
   string name=Array.Find(DiscordNames,x=>String.Equals(x,processName,StringComparison.OrdinalIgnoreCase));
   if(name==null)return false;
   string root=Path.GetFullPath(Path.Combine(localAppData,name));
   var file=new FileInfo(Path.GetFullPath(executable));
   return String.Equals(file.Name,name+".exe",StringComparison.OrdinalIgnoreCase)
    && file.Directory!=null && file.Directory.Parent!=null
    && System.Text.RegularExpressions.Regex.IsMatch(file.Directory.Name,@"\Aapp-\d+(?:\.\d+){1,3}\z",System.Text.RegularExpressions.RegexOptions.IgnoreCase)
    && String.Equals(file.Directory.Parent.FullName,root,StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 static bool DiscordForeground(){
  try{
   IntPtr window=GetForegroundWindow();uint pid;
   if(window==IntPtr.Zero||GetWindowThreadProcessId(window,out pid)==0||pid==0)return false;
   using(var self=Process.GetCurrentProcess())using(var proc=Process.GetProcessById((int)pid)){
    if(proc.SessionId!=self.SessionId||!IsDiscordInstall(proc.ProcessName,proc.MainModule.FileName,Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)))return false;
    return window==GetForegroundWindow();
   }
  }catch{return false;}
 }
 internal static BindResult PulseForVerifiedRecorder(int key,Func<bool> capture,Func<long> elapsed){
  return RunRecorderPulse(key,capture,elapsed,Down,ModifiersDown,PulsePair,Send);
 }
 internal static BindResult RunRecorderPulse(int key,Func<bool> capture,Func<long> elapsed,Func<int,bool> held,Func<bool> modifiers,Func<int,uint> pair,Func<int,bool,bool> send){
  if(!Allowed(key))return BindResult.InvalidKey;
  if(elapsed()<0||elapsed()>1500)return BindResult.Expired;
  if(!capture())return BindResult.WrongApp;
  if(modifiers()||held(key))return BindResult.KeysHeld;
  if(!capture())return BindResult.WrongApp;
  if(elapsed()<0||elapsed()>1500)return BindResult.Expired;
  if(modifiers()||held(key))return BindResult.KeysHeld;
  return ApplyPulse(key,pair,send);
 }
 internal static BindResult BindKey(int key,long elapsedMs){
  return RunBind(key,elapsedMs,DiscordForeground,Down,ModifiersDown,PulsePair,Send);
 }
 // Synthetic test seam. Foreground and physical keys are rechecked just before
 // dispatch. No retry of the pair: a partial acceptance may own one keydown.
 internal static BindResult RunBind(int key,long elapsedMs,Func<bool> foreground,Func<int,bool> held,Func<bool> modifiers,Func<int,uint> pair,Func<int,bool,bool> send){
  if(!Allowed(key))return BindResult.InvalidKey;
  if(elapsedMs<10000||elapsedMs>10750)return BindResult.Expired;
  if(!foreground())return BindResult.WrongApp;
  if(modifiers()||held(key))return BindResult.KeysHeld;
  if(!foreground())return BindResult.WrongApp;
  if(modifiers()||held(key))return BindResult.KeysHeld;
  return ApplyPulse(key,pair,send);
 }
 static BindResult ApplyPulse(int key,Func<int,uint> pair,Func<int,bool,bool> send){
  uint accepted=pair(key);
  if(accepted==2)return BindResult.Sent;
  if(accepted==0)return BindResult.Failed;
  for(int i=0;i<5;i++){if(send(key,true))return BindResult.PartialReleased;Thread.Sleep(10);}
  return BindResult.ReleaseUnconfirmed;
 }
 // Explicit offline setup uses the installed Discord menu's normal Exit
 // accelerator, never an undocumented process/service command. Only the exact
 // foreground target is eligible. A partial input acceptance is never retried.
 internal static BindResult QuitVerifiedDiscord(Func<bool> foreground){
  return RunQuitShortcut(foreground,Down,ModifiersDown,
   ()=>SendInput(4,new[]{KeyInput(0x12,false),KeyInput(0x73,false),KeyInput(0x73,true),KeyInput(0x12,true)},Marshal.SizeOf(typeof(INPUT))),
   key=>SendInput(1,new[]{KeyInput(key,true)},Marshal.SizeOf(typeof(INPUT)))==1);
 }
 internal static BindResult RunQuitShortcut(Func<bool> foreground,Func<int,bool> held,Func<bool> modifiers,Func<uint> sequence,Func<int,bool> release){
  if(!foreground())return BindResult.WrongApp;
  if(modifiers()||held(0x73))return BindResult.KeysHeld;
  if(!foreground())return BindResult.WrongApp;
  if(modifiers()||held(0x73))return BindResult.KeysHeld;
  uint accepted;try{accepted=sequence();}catch{return BindResult.ReleaseUnconfirmed;}
  if(accepted==4)return BindResult.Sent;
  if(accepted==0)return BindResult.Failed;
  if(accepted>4)return BindResult.ReleaseUnconfirmed;
  bool f4=accepted!=2,alt=false;
  for(int i=0;i<5&&(!f4||!alt);i++){
   if(!f4)try{f4=release(0x73);}catch{}
   if(!alt)try{alt=release(0x12);}catch{}
   if(!f4||!alt)Thread.Sleep(10);
  }
  return f4&&alt?BindResult.PartialReleased:BindResult.ReleaseUnconfirmed;
 }
 static bool Down(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
 internal static bool IsKeyDown(int key){return Down(key);}
 internal static bool ModifiersDown(){return Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5B)||Down(0x5C);}
 // These are only fixed modifier keys and Doter's configured trigger key.
 // No keyboard hook, raw input stream, low-bit transition tracking or logging.
 internal static string HeldShortcutNames(int key){return HeldShortcutNames(key,Down);}
 internal static string HeldShortcutNames(int key,Func<int,bool> down){
  var names=new System.Collections.Generic.List<string>();
  if(down(0x11))names.Add("Ctrl");
  if(down(0x12))names.Add("Alt");
  if(down(0x10))names.Add("Shift");
  if(down(0x5B)||down(0x5C))names.Add("Win");
  if(down(key))names.Add(((Keys)key).ToString());
  return String.Join(" + ",names);
 }
 internal static DiscordPresence CurrentPresence(){
  int session;try{using(var self=Process.GetCurrentProcess())session=self.SessionId;}catch{return DiscordPresence.Unknown;}
  bool uncertain=false;
  foreach(string name in DiscordNames){
   Process[] processes;try{processes=Process.GetProcessesByName(name);}catch{uncertain=true;continue;}
   bool found=false;
   foreach(var p in processes){using(p){try{if(p.SessionId==session)found=true;}catch{uncertain=true;}}}
   if(found)return DiscordPresence.Running;
  }
  return uncertain?DiscordPresence.Unknown:DiscordPresence.Absent;
 }
 static bool DiscordRunning(){return CurrentPresence()==DiscordPresence.Running;}
 internal static int Helper(string[] args){
  int key;if(args.Length!=2||!int.TryParse(args[1],out key)||!Allowed(key)||!Console.IsInputRedirected||!Console.IsOutputRedirected)return 2;
  try{using(var input=new StreamReader(Console.OpenStandardInput()))return RunLease(input,Console.Out,key,DiscordRunning,Down,ModifiersDown,Send,2000,120000);}
  catch{return 3;}
 }
 // Injectable boundary for tests. Never release a key we didn't acquire.
 internal static int RunLease(TextReader input,TextWriter output,int key,Func<bool> discord,Func<int,bool> held,Func<bool> modifiers,Func<int,bool,bool> send,int heartbeatMs,int maximumMs){
  if(!Allowed(key))return 2;
  var first=input.ReadLineAsync();
  if(!first.Wait(heartbeatMs)||first.Result!="HOLD"||!discord()||modifiers()||held(key))return 3;
  if(!send(key,false))return 4;
  bool released=false;
  try{
   output.WriteLine("HELD");output.Flush();var clock=Stopwatch.StartNew();
   while(clock.ElapsedMilliseconds<maximumMs){
    var next=input.ReadLineAsync();int wait=(int)Math.Min(heartbeatMs,Math.Max(1L,maximumMs-clock.ElapsedMilliseconds));
    if(!next.Wait(wait)||next.Result!="ALIVE")break;
   }
  }finally{for(int i=0;i<5&&!released;i++){released=send(key,true);if(!released)Thread.Sleep(10);}}
  return released?0:5;
 }
}
