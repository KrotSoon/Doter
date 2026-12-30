using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

// The native tests compile and run without a WebView, Discord, a microphone, or a Doter profile.
static class PortableConfig { public static string Text(string en,string ru){return en;} }
class DictationTests {
 static int count;
 static void Expect(bool ok,string message){if(!ok)throw new Exception(message);count++;Console.WriteLine("PASS "+message);}
 class Lease:IDictationHold{
  internal bool allowed=true,pulse=true;internal int held,disposed;public Task<bool> Start(int k){held++;return Task.FromResult(allowed);}
  public bool Pulse(){return pulse;}public void Dispose(){disposed++;}
 }
 class Fixture {
  internal string state="idle";internal int starts,stops,warnings;internal long clock;internal bool eligible=true;
  internal readonly Lease lease=new Lease();internal readonly DictationSession session;
  internal Func<string,Task<string>> custom;
  internal readonly DictationSettings prefs=new DictationSettings{Enabled=true,Discord=true};
  internal Fixture(){session=new DictationSession(Read,()=>eligible,()=>lease,x=>warnings++,()=>clock);}
  Task<string> Read(string op){
   if(custom!=null)return custom(op);
   if(op=="probe")return Task.FromResult(state);
   if(op=="start"){starts++;state="recording";return Task.FromResult("started");}
   if(op=="stop"){stops++;state="idle";return Task.FromResult("stopped");}
   throw new Exception("unexpected action "+op);
  }
  internal Task Toggle(){return session.Toggle(prefs);}
 }
 class StallAfterHold:TextReader{
  int n;readonly TaskCompletionSource<string> forever=new TaskCompletionSource<string>();
  public override Task<string> ReadLineAsync(){return ++n==1?Task.FromResult("HOLD"):forever.Task;}
 }
 static async Task Sessions(){
  var f=new Fixture();await f.Toggle();
  Expect(f.starts==1&&f.session.Active&&f.lease.held==1,"explicit shortcut starts confirmed recorder with one owned key");
  await f.Toggle();await f.session.Check();Expect(f.stops==1&&!f.session.Active&&f.lease.disposed==1,"second press transcribes and releases on confirmed end");
  f=new Fixture();Expect(await f.session.TrySettings()&&f.starts==0&&f.stops==0&&f.lease.held==0,"idle settings entry doesn't click or inject");
  await f.Toggle();
  Expect(!await f.session.TrySettings()&&f.session.Active&&f.stops==0&&f.lease.disposed==0,"settings deferred during active dictation; existing mute retained");
  await f.Toggle();await f.session.Check();
  Expect(await f.session.TrySettings()&&f.lease.disposed==1,"settings open once owned recording has finished");
  f=new Fixture();f.prefs.Discord=false;await f.Toggle();Expect(f.session.Active&&f.lease.held==0,"optional mute off does not touch Discord");
  f=new Fixture();f.lease.allowed=false;await f.Toggle();Expect(f.starts==0&&!f.session.Active&&f.lease.disposed==1,"mute failure refuses recording");
  f=new Fixture();f.eligible=false;await f.Toggle();Expect(f.starts==0&&f.lease.held==0,"wrong target cannot record or mute");
  f=new Fixture();f.state="recording";await f.Toggle();Expect(f.stops==0&&f.lease.held==0,"does not adopt a manually-started recording");
  f=new Fixture();f.state="ambiguous";await f.Toggle();Expect(f.starts==0&&f.lease.held==0,"ambiguous controls fail closed");
  f=new Fixture();await f.Toggle();int finishTries=0;f.custom=x=>{if(x=="stop")finishTries++;return Task.FromResult("unavailable");};await f.Toggle();
  Expect(finishTries==1&&f.warnings==1&&f.lease.disposed==1,"second press with missing probe tries bounded finish before release");
  f=new Fixture();await f.Toggle();f.state="idle";await f.session.Check();Expect(!f.session.Active&&f.lease.disposed==1,"manual cancel releases");
  f=new Fixture();await f.Toggle();f.session.Reset(true);f.session.Reset(true);Expect(!f.session.Active&&f.lease.disposed==1,"navigation/exit reset releases once");
  f=new Fixture();await f.Toggle();await f.session.BeforeHide();Expect(!f.session.Active&&f.stops==1&&f.lease.disposed==1,"hide finishes and releases");
  f=new Fixture();await f.Toggle();f.custom=x=>Task.FromResult("unavailable");Expect(!await f.session.BeforeHide()&&f.lease.disposed==1&&f.warnings==1,"keep window visible if finish is not confirmed");
  Expect(!await f.session.BeforeHide(),"repeated hide cannot dismiss unresolved recorder");f.custom=x=>Task.FromResult("idle");Expect(await f.session.BeforeHide(),"manual finish clears pending hide guard");
  f=new Fixture();await f.Toggle();f.clock=110000;await f.session.Check();Expect(!f.session.Active&&f.stops==1&&f.lease.disposed==1,"deadline releases and requests finish");
  f=new Fixture();await f.Toggle();f.lease.pulse=false;await f.session.Check();Expect(!f.session.Active&&f.warnings>0,"expired native lease never reported as muted");
  f=new Fixture();var f2=f;var hung=new TaskCompletionSource<string>();f.custom=x=>{
   if(x=="start"){f2.starts++;f2.state="recording";return hung.Task;}
   return Task.FromResult(f2.state);};
  await f.Toggle();Expect(f.session.Active&&f.lease.disposed==0,"missing start ACK reconciles active recorder without releasing Discord");
  f.session.Reset(false);f=new Fixture();f2=f;int stopAttempts=0;await f.Toggle();
  f.custom=x=>{if(x=="stop")stopAttempts++;return Task.FromResult("unavailable");};await f.session.Check();
  Expect(stopAttempts==1&&f.lease.disposed==1&&f.warnings==1,"lost controls trigger bounded finish, release and explicit warning");
  f=new Fixture();var pending=new TaskCompletionSource<string>();f.custom=x=>pending.Task;Task running=f.Toggle();f.session.Reset(false);pending.SetResult("idle");await running;Expect(f.lease.held==0&&f.starts==0,"late result after target change has no effect");
 }
 static void Helpers(){
  int key=(int)Keys.F13;var edges=new List<bool>();Func<int,bool,bool> send=(k,up)=>{edges.Add(up);return true;};
  int result=DiscordHold.RunLease(new StringReader("HOLD\nALIVE\n"),new StringWriter(),key,()=>true,k=>false,()=>false,send,100,1000);
  Expect(result==0&&edges.Count==2&&!edges[0]&&edges[1],"stdin EOF releases owned key (normal exit and host crash)");
  edges.Clear();result=DiscordHold.RunLease(new StallAfterHold(),new StringWriter(),key,()=>true,k=>false,()=>false,send,20,1000);
  Expect(result==0&&edges.Count==2&&edges[1],"missing heartbeat releases even if UI hangs");
  edges.Clear();result=DiscordHold.RunLease(new StringReader("HOLD\n"),new StringWriter(),key,()=>true,k=>true,()=>false,send,20,1000);
  Expect(result!=0&&edges.Count==0,"already held key is neither pressed nor released");
  result=DiscordHold.RunLease(new StringReader("HOLD\n"),new StringWriter(),key,()=>true,k=>false,()=>true,send,20,1000);
  Expect(result!=0&&edges.Count==0,"physically held modifiers never injected into");
  result=DiscordHold.RunLease(new StringReader("HOLD\n"),new StringWriter(),key,()=>false,k=>false,()=>false,send,20,1000);
  Expect(result!=0&&edges.Count==0,"missing Discord does not inject keys");
  result=DiscordHold.RunLease(new StringReader("HOLD\n"),new StringWriter(),key,()=>true,k=>false,()=>false,(k,up)=>false,20,1000);
  Expect(result!=0&&edges.Count==0,"failed keydown never becomes an owned lease");
  result=DiscordHold.RunLease(new StringReader("HOLD\n"),new StringWriter(),(int)Keys.A,()=>true,k=>false,()=>false,send,20,1000);
  Expect(result!=0&&edges.Count==0,"helper rejects arbitrary keys");
 }
 static void HotApply(){
  var original=new DictationSettings{Enabled=true};var current=new HashSet<int>();int registerCalls=0,unregisterCalls=0;bool occupied=false;
  using(var owner=new DictationHotkeys(original,(id,p)=>{registerCalls++;return !occupied&&current.Add(id);},
   id=>{unregisterCalls++;return current.Remove(id);})){
   Expect(owner.Start()&&current.Count==1,"one native registration on startup");int old=owner.CurrentId;
   int oldPacked=(original.Key<<16)|original.Modifiers;Expect(owner.Accepts(old,oldPacked),"active global hotkey recognized");
   var same=new DictationSettings{Enabled=true,Discord=true};
   Expect(owner.Apply(same,p=>true)==DictationHotkeys.Result.Applied&&owner.CurrentId==old&&registerCalls==1&&unregisterCalls==0,"automute change applies without replacing hotkey");
   var next=new DictationSettings{Enabled=true,Key=(int)Keys.Q};occupied=true;
   Expect(owner.Apply(next,p=>{throw new Exception("save should not run");})==DictationHotkeys.Result.Conflict&&owner.CurrentId==old&&current.SetEquals(new[]{old}),"conflict keeps old global registration");
   occupied=false;
   Expect(owner.Apply(next,p=>false)==DictationHotkeys.Result.SaveFailed&&owner.CurrentId==old&&current.SetEquals(new[]{old}),"write failure releases only candidate");
   bool both=false;
   Expect(owner.Apply(next,p=>{both=current.Contains(old)&&current.Count==2;return true;})==DictationHotkeys.Result.Applied&&both&&owner.CurrentId!=old&&current.Count==1&&!current.Contains(old),"replacement reserved before retiring working binding");
   int selected=owner.CurrentId;Expect(!owner.Accepts(old,oldPacked)&&!owner.Accepts(selected,oldPacked)&&owner.Accepts(selected,(next.Key<<16)|next.Modifiers),"queued obsolete hotkey rejected");
   var disabled=new DictationSettings{Enabled=false};
   Expect(owner.Apply(disabled,p=>false)==DictationHotkeys.Result.SaveFailed&&current.Contains(selected),"failed disable leaves working shortcut enabled");
   Expect(owner.Apply(disabled,p=>true)==DictationHotkeys.Result.Applied&&owner.CurrentId==0&&current.Count==0,"saved disable releases registration immediately");
   Expect(owner.Apply(next,p=>true)==DictationHotkeys.Result.Applied&&owner.CurrentId!=0&&current.Count==1,"reenable immediately registers new hotkey");
  }
  Expect(current.Count==0,"exit releases every owned hotkey");
  bool blockRetire=false;current.Clear();
  using(var owner=new DictationHotkeys(original,(id,p)=>current.Add(id),id=>!blockRetire&&current.Remove(id))){
   Expect(owner.Start(),"registration for rollback failure fixture");int live=owner.CurrentId;
   var proposed=new DictationSettings{Enabled=true,Key=(int)Keys.Q};
   blockRetire=true;
   Expect(owner.Apply(proposed,p=>false)==DictationHotkeys.Result.SaveFailedReleaseUnconfirmed&&owner.CurrentId==live&&current.Count==2,"failed candidate release preserves previous binding and warns");
   int ignored=0;foreach(int id in current)if(id!=live)ignored=id;
   Expect(!owner.Accepts(ignored,(proposed.Key<<16)|proposed.Modifiers),"unreleased candidate cannot trigger dictation");
   blockRetire=false;
  }
  Expect(current.Count==0,"shutdown retries retiring reserved candidate");
  Expect(DictationHotkeys.CheckGate(true,true,false,false,false)==DictationHotkeys.Gate.Foreground,"not yet foreground remains waiting");
  Expect(DictationHotkeys.CheckGate(true,true,false,false,true)==DictationHotkeys.Gate.Ready,"later foreground acquisition permits dictation");
  Expect(DictationHotkeys.CheckGate(false,true,false,false,true)==DictationHotkeys.Gate.Route,"wrong or loading route cannot record");
  Expect(DictationHotkeys.CheckGate(true,false,false,false,true)==DictationHotkeys.Gate.Hidden,"hidden window cannot record");
  Expect(DictationHotkeys.CheckGate(true,true,true,false,true)==DictationHotkeys.Gate.Keys,"held shortcut or modifier cannot record");
  Expect(DictationHotkeys.CheckGate(true,true,false,true,true)==DictationHotkeys.Gate.Busy,"busy recorder cannot accept another start");
 }
 static void Binding(){
  int key=(int)Keys.F13, pairs=0, releases=0;
  Func<int,uint> pair=k=>{pairs++;return 2;};
  Func<int,bool,bool> release=(k,up)=>{Expect(k==key&&up,"partial recovery only requests keyup of its owned key");releases++;return true;};
  var sent=DiscordHold.RunBind(key,10000,()=>true,k=>false,()=>false,pair,release);
  Expect(sent==DiscordHold.BindResult.Sent&&pairs==1&&releases==0,"binding sends one atomic down/up pair");
  pairs=0;
  Expect(DiscordHold.RunBind(key,10000,()=>false,k=>false,()=>false,pair,release)==DiscordHold.BindResult.WrongApp&&pairs==0,"binding refuses non-Discord foreground");
  int focusChecks=0;
  Expect(DiscordHold.RunBind(key,10000,()=>++focusChecks==1,k=>false,()=>false,pair,release)==DiscordHold.BindResult.WrongApp&&pairs==0,"binding rechecks foreground immediately before dispatch");
  Expect(DiscordHold.RunBind(key,10000,()=>true,k=>true,()=>false,pair,release)==DiscordHold.BindResult.KeysHeld&&pairs==0,"binding refuses existing keydown");
  Expect(DiscordHold.RunBind(key,10000,()=>true,k=>false,()=>true,pair,release)==DiscordHold.BindResult.KeysHeld&&pairs==0,"binding refuses modifiers");
  Expect(DiscordHold.RunBind(key,9999,()=>true,k=>false,()=>false,pair,release)==DiscordHold.BindResult.Expired&&pairs==0,"binding refuses early dispatch");
  Expect(DiscordHold.RunBind(key,10751,()=>true,k=>false,()=>false,pair,release)==DiscordHold.BindResult.Expired&&pairs==0,"binding refuses stale countdown");
  Expect(DiscordHold.RunBind((int)Keys.A,10000,()=>true,k=>false,()=>false,pair,release)==DiscordHold.BindResult.InvalidKey&&pairs==0,"binding never injects ordinary typing keys");
  Expect(DiscordHold.RunBind(key,10000,()=>true,k=>false,()=>false,k=>0,release)==DiscordHold.BindResult.Failed&&releases==0,"rejected keydown cannot cause keyup");
  Expect(DiscordHold.RunBind(key,10000,()=>true,k=>false,()=>false,k=>1,release)==DiscordHold.BindResult.PartialReleased&&releases==1,"partial pair releases once and never replays keydown");
  int attempts=0;
  Expect(DiscordHold.RunBind(key,10000,()=>true,k=>false,()=>false,k=>1,(k,up)=>{attempts++;return false;})==DiscordHold.BindResult.ReleaseUnconfirmed&&attempts==5,"partial release retry is bounded");
  string local=@"C:\fixture\Local";
  Expect(DiscordHold.IsDiscordInstall("Discord",@"C:\fixture\Local\Discord\app-1.0.9000\Discord.exe",local),"standard installed Discord path accepted");
  Expect(DiscordHold.IsDiscordInstall("discordptb",@"C:\fixture\Local\DiscordPTB\app-1.0.1\DiscordPTB.exe",local),"standard PTB installation accepted");
  Expect(!DiscordHold.IsDiscordInstall("Discord",@"C:\fixture\Local\Discord-other\app-1.0.1\Discord.exe",local),"unrelated process executable rejected");
  Expect(!DiscordHold.IsDiscordInstall("Chrome",@"C:\fixture\Local\Discord\app-1.0.1\Discord.exe",local),"browser is never a Discord Desktop target");
  Expect(!DiscordHold.IsDiscordInstall("Discord",@"C:\fixture\Local\Discord\app-evil\Discord.exe",local),"arbitrary path not recognized as installed Discord");
 }
 static void Settings(string path){
  var s=DictationSettings.Load(path);
  Expect(!s.Enabled&&!s.Discord&&s.Valid(),"preferences opt out by default");s.Enabled=true;s.Discord=true;
  Expect(s.Save(path)&&DictationSettings.Load(path).Discord&&DictationSettings.Load(path).Chord()=="Ctrl+Alt+D","settings roundtrip without touching Dot config");
  s.Key=s.MuteKey;Expect(!s.Valid()&&!s.Save(path),"same key conflict refused");
  s.Key=(int)Keys.F12;Expect(!s.Valid(),"reserved F12 refused");
  s.Key=(int)Keys.A;s.Modifiers=0;Expect(!s.Valid(),"unmodified typing cannot start a global recorder");
  File.WriteAllText(path,"{broken");s=DictationSettings.Load(path);Expect(!s.Enabled&&!s.Discord,"corrupt file falls back to disabled");
 }
 static int Main(string[] args){
  try{Sessions().GetAwaiter().GetResult();Helpers();Binding();HotApply();Settings(args[0]);Console.WriteLine(count+" native assertions passed");return 0;}
  catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
