using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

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
 [DllImport("user32.dll",SetLastError=true)] static extern uint SendInput(uint count,INPUT[] data,int size);
 [StructLayout(LayoutKind.Sequential)] struct INPUT{public uint type;public UNION value;}
 [StructLayout(LayoutKind.Explicit)] struct UNION{
  [FieldOffset(0)]public KEYBDINPUT keyboard;[FieldOffset(0)]public MOUSEINPUT mouse;
 }
 [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT{public ushort vk,scan;public uint flags,time;public UIntPtr extra;}
 [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT{public int x,y;public uint data,flags,time;public UIntPtr extra;}
 static bool Send(int key,bool up){
  if(!Allowed(key))return false;
  var input=new INPUT{type=1,value=new UNION{keyboard=new KEYBDINPUT{vk=(ushort)key,flags=up?2u:0u}}};
  return SendInput(1,new[]{input},Marshal.SizeOf(typeof(INPUT)))==1;
 }
 static bool Down(int key){return (GetAsyncKeyState(key)&0x8000)!=0;}
 internal static bool ModifiersDown(){return Down(0x10)||Down(0x11)||Down(0x12)||Down(0x5B)||Down(0x5C);}
 static bool DiscordRunning(){
  int session;using(var self=Process.GetCurrentProcess())session=self.SessionId;
  foreach(string name in new[]{"Discord","DiscordPTB","DiscordCanary","DiscordDevelopment"}){
   bool found=false;foreach(var p in Process.GetProcessesByName(name)){using(p){try{if(p.SessionId==session)found=true;}catch{}}}
   if(found)return true;
  }
  return false;
 }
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
