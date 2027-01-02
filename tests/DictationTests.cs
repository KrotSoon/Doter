using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;

// The native tests compile and run without a WebView, Discord, a microphone, or a Doter profile.
static class PortableConfig { public static string Data{get{return Path.GetTempPath();}} public static string Text(string en,string ru){return en;} }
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
  internal Func<string,Task<string>> custom; internal Func<int,Task> waitOverride; internal Func<DiscordPresence> presence=()=>DiscordPresence.Running;
  internal readonly DictationSettings prefs=new DictationSettings{Enabled=true,Discord=true};
  internal Fixture(){session=new DictationSession(Read,()=>eligible,()=>lease,x=>warnings++,()=>clock,ms=>{clock+=ms;return waitOverride==null?Task.FromResult(0):waitOverride(ms);},null,()=>presence());}
  Task<string> Read(string op){
   if(custom!=null)return custom(op);
   if(op=="probe")return Task.FromResult(state);
   if(op=="start"||op=="manual-start"){starts++;state="recording";return Task.FromResult("started");}
   if(op=="stop"){stops++;state="idle";return Task.FromResult("stopped");}
   throw new Exception("unexpected action "+op);
  }
  internal Task Toggle(){return session.Toggle(prefs);}
 }
 class StallAfterHold:TextReader{
  int n;readonly TaskCompletionSource<string> forever=new TaskCompletionSource<string>();
  public override Task<string> ReadLineAsync(){return ++n==1?Task.FromResult("HOLD"):forever.Task;}
 }
 static void OfficialCallDecisions(){
  Expect(OfficialCallDecision.Classify(0,0,0,0,0,0,false)==OfficialCallDecision.State.Absent,"no official process does not block ordinary call");
  Expect(OfficialCallDecision.Classify(0,0,0,0,0,0,true)==OfficialCallDecision.State.Unknown,"process enumeration failure is not absence");
  string pf=@"C:\Program Files";
  Expect(OfficialCallDecision.VerifiedPath(pf+@"\WindowsApps\OpenAI.Codex_26.1218.14179.0_x64__2p2nqsd0c76g0\app\ChatGPT.exe",pf),"verified packaged official executable");
  Expect(!OfficialCallDecision.VerifiedPath(@"C:\Temp\ChatGPT.exe",pf)&&!OfficialCallDecision.VerifiedPath(pf+@"\WindowsApps\OpenAI.Codex_26.1218.14179.0_x64__other\app\ChatGPT.exe",pf),"unverified executable never treated as official");
  Expect(OfficialCallDecision.Classify(1,0,0,0,0,0,false)==OfficialCallDecision.State.Unknown,"unverified named app is never inspected or trusted");
  Expect(OfficialCallDecision.Classify(4,4,1,1,0,0,false)==OfficialCallDecision.State.Idle,"visible unique idle Start proves local idle");
  Expect(OfficialCallDecision.Classify(4,4,1,1,1,0,false)==OfficialCallDecision.State.Active,"active controls outweigh idle control");
  Expect(OfficialCallDecision.Classify(4,4,0,0,0,0,false)==OfficialCallDecision.State.Unknown,"hidden or inaccessible official call state unknown");
  Expect(OfficialCallDecision.Classify(4,4,1,1,0,0,true)==OfficialCallDecision.State.Unknown,"partial evidence never confidently idle");
  Expect(OfficialCallDecision.Classify(4,4,1,1,0,1,false)==OfficialCallDecision.State.Unknown,"hidden official top-level peer can mask active call despite visible idle Start");
  Expect(OfficialCallDecision.Classify(4,4,1,1,1,1,true)==OfficialCallDecision.State.Active,"confirmed active pair wins even with hidden peers");
  Expect(OfficialCallDecision.Decide(OfficialCallDecision.State.Idle,false)==OfficialCallDecision.Action.Start&&OfficialCallDecision.Decide(OfficialCallDecision.State.Absent,false)==OfficialCallDecision.Action.Start,"idle/absent no prompt");
  Expect(OfficialCallDecision.Decide(OfficialCallDecision.State.Unknown,false)==OfficialCallDecision.Action.Confirm&&OfficialCallDecision.Decide(OfficialCallDecision.State.Unknown,true)==OfficialCallDecision.Action.Start,"unknown requires separate explicit override");
  Expect(OfficialCallDecision.Decide(OfficialCallDecision.State.Active,true)==OfficialCallDecision.Action.Block,"confirmed active never overridden");
  Expect(OfficialCallDecision.SameContext(3,3,"synthetic","synthetic")&&!OfficialCallDecision.SameContext(3,4,"synthetic","synthetic")&&!OfficialCallDecision.SameContext(3,3,"synthetic","other"),"preflight cannot authorize a navigated or replaced context");
  var cancelled=new VoiceAttempt();cancelled.Cancel();Expect(!cancelled.TryBegin(true,false,true),"declined warning cannot dispatch");
 }
 static void VoiceAttempts(){
  OfficialCallDecisions();
  var attempt=new VoiceAttempt();Expect(!attempt.TryBegin(true,false,false)&&!attempt.Issued,"voice waits for explicit idle start control");
  Expect(attempt.TryBegin(true,false,true)&&attempt.Issued&&attempt.State==VoiceAttempt.Phase.Pending,"voice initial dispatch exactly once");
  Expect(!attempt.TryBegin(true,false,true)&&!attempt.CanEndLocal,"voice pending never dispatches again or clicks hangup before ownership");
  attempt.Ack(false,null);Expect(attempt.Terminal&&!attempt.CanEndLocal&&!attempt.TryBegin(true,false,true),"missing ACK becomes terminal without retry or foreign hangup");
  attempt=new VoiceAttempt();attempt.Observe(false,true,null);Expect(attempt.State==VoiceAttempt.Phase.Conflict&&!attempt.Issued&&!attempt.CanEndLocal,"existing active UI blocks new start");
  attempt=new VoiceAttempt();attempt.TryBegin(true,false,true);attempt.Observe(false,false,"conflict");
  Expect(attempt.Terminal&&attempt.State==VoiceAttempt.Phase.Conflict&&!attempt.CanEndLocal,"explicit conflict does not end another call");
  attempt=new VoiceAttempt();attempt.TryBegin(true,false,true);attempt.Observe(false,false,"error");
  Expect(attempt.State==VoiceAttempt.Phase.Error&&!attempt.TryBegin(true,false,true),"generic call error terminal");
  attempt=new VoiceAttempt();attempt.TryBegin(true,false,true);attempt.Ack(true,null);attempt.Observe(true,true,null);
  Expect(attempt.State==VoiceAttempt.Phase.Active&&attempt.CanEndLocal,"confirmed own call permits explicit hangup");
  attempt.RouteChanged();attempt.Observe(true,true,null);Expect(attempt.State==VoiceAttempt.Phase.Unavailable&&!attempt.CanEndLocal&&!attempt.TryBegin(true,false,true),"actual navigation revokes active call ownership; new card cannot be adopted");
  attempt.Close();Expect(attempt.State==VoiceAttempt.Phase.Closed&&!attempt.TryBegin(true,false,true)&&!attempt.CanEndLocal,"closed attempt cannot dispatch");
  attempt=new VoiceAttempt();attempt.RouteChanged();Expect(attempt.TryBegin(true,false,true),"pre-dispatch navigation does not block legitimate first attempt");
  attempt.RouteChanged();attempt.Observe(true,true,null);Expect(attempt.State==VoiceAttempt.Phase.Unavailable&&!attempt.CanEndLocal,"post-dispatch navigation before ACK revokes ownership");
  attempt=new VoiceAttempt();attempt.Timeout();Expect(attempt.State==VoiceAttempt.Phase.Unavailable&&!attempt.TryBegin(true,false,true),"unavailable initial UI is terminal");
 }
 static async Task OfflineDiscord(){
  var f=new Fixture();f.presence=()=>DiscordPresence.Absent;f.lease.allowed=false;
  await f.Toggle();Expect(f.starts==1&&f.session.Active&&f.lease.held==0&&f.warnings==1,"offline Discord starts hotkey dictation without acquiring F13");
  await f.Toggle();await f.session.Check();Expect(f.stops==1&&!f.session.Active&&f.lease.disposed==0,"offline Discord stops normally without a lease");
  f=new Fixture();f.presence=()=>DiscordPresence.Absent;await f.session.StartManual(f.prefs);Expect(f.session.Active&&f.starts==1&&f.lease.held==0&&f.warnings==1,"offline Discord manual microphone works without key hold");
  f=new Fixture();f.presence=()=>DiscordPresence.Unknown;await f.Toggle();Expect(f.starts==0&&f.warnings==1&&f.lease.held==0,"unknown Discord state refuses unattended bypass");
  f=new Fixture();int reads=0;f.presence=()=>++reads==1?DiscordPresence.Absent:DiscordPresence.Running;await f.Toggle();Expect(f.starts==0&&!f.session.Active&&f.warnings==1&&f.lease.held==0,"Discord appears before recorder start: abort without key input");
  f=new Fixture();DiscordPresence status=DiscordPresence.Absent;f.presence=()=>status;await f.Toggle();status=DiscordPresence.Running;await f.session.Check();Expect(f.stops==1&&!f.session.Active&&f.warnings==2&&f.lease.held==0,"Discord appears during offline dictation: finish safely, never claim mute");
  f=new Fixture();f.presence=()=>DiscordPresence.Absent;f.prefs.AutoSend=true;int arms=0,stops=0,commits=0,polls=0;
  f.custom=x=>{
   if(x.StartsWith("auto-arm:")){arms++;return Task.FromResult("armed");}
   if(x.StartsWith("auto-stop:")){stops++;return Task.FromResult("stopped");}
   if(x.StartsWith("auto-check:"))return Task.FromResult(++polls==1?"transcribing":"auto-ready");
   if(x.StartsWith("auto-commit:")){commits++;return Task.FromResult("idle");}
   if(x=="start"){f.state="recording";return Task.FromResult("started");}
   return Task.FromResult(f.state);
  };
  await f.Toggle();await f.Toggle();await f.session.Check();await f.session.Check();
  Expect(arms==1&&stops==1&&commits==1&&f.lease.held==0&&!f.session.Active,"offline Discord preserves opt-in guarded auto-send");
 }
 static async Task Sessions(){
  VoiceAttempts();await OfflineDiscord();
  string diagnosticReason;
  Expect(DictationAutoDiagnostics.Parse("unavailable|ANCHOR_TOO_BROAD",out diagnosticReason)=="unavailable"&&diagnosticReason=="ANCHOR_TOO_BROAD","host parses a fixed diagnostic reason");
  Expect(DictationAutoDiagnostics.Parse("idle|PRIVATE synthetic text",out diagnosticReason)=="unavailable"&&diagnosticReason=="INVALID_RESPONSE","host rejects arbitrary page data from diagnostics");
  Expect(DictationAutoDiagnostics.Parse("timeout",out diagnosticReason)=="timeout"&&diagnosticReason=="BRIDGE_NO_REASON","bridge failure has fixed diagnostic reason");
  Expect(!new DictationSettings().AutoSend,"automatic send defaults OFF");
  int hostCancels=0;
  Expect(!DictationHotkeys.ConsumePendingAutoShortcut(false,()=>hostCancels++)&&hostCancels==0,"host gate leaves regular and second shortcut alone");
  Expect(DictationHotkeys.ConsumePendingAutoShortcut(true,()=>hostCancels++)&&hostCancels==1,"host gate consumes pending third shortcut before queuing");
  var auto=new Fixture();auto.prefs.AutoSend=true;int arms=0,stops=0,polls=0,commits=0;
  auto.custom=x=>{
   if(x.StartsWith("auto-arm:")){arms++;return Task.FromResult("armed");}
   if(x.StartsWith("auto-stop:")){stops++;return Task.FromResult("stopped");}
   if(x.StartsWith("auto-check:")){polls++;return Task.FromResult(polls==1?"transcribing":"auto-ready");}
   if(x.StartsWith("auto-commit:")){commits++;return Task.FromResult("idle");}
   if(x=="start"){auto.state="recording";return Task.FromResult("started");}
   return Task.FromResult(auto.state);
  };
  await auto.Toggle();await auto.Toggle();await auto.session.Check();await auto.session.Check();
  Expect(arms==1&&stops==1&&polls==2&&commits==1&&!auto.session.Active,"opt-in second hotkey alone authorizes guarded auto-check");
  auto=new Fixture();auto.prefs.AutoSend=true;auto.custom=x=>{if(x.StartsWith("auto-"))throw new Exception("manual start must not arm");if(x=="manual-start"){auto.state="recording";return Task.FromResult("started");}return Task.FromResult(auto.state);};
  await auto.session.StartManual(auto.prefs);Expect(auto.session.Active,"manual Dictate does not arm send");
  foreach(string cancelKind in new[]{"hide","settings","visibility","repeat"}){
   var pendingAuto=new Fixture();pendingAuto.prefs.AutoSend=true;
   var pendingPrepare=new TaskCompletionSource<string>();int prepareCalls=0,commitCalls=0,cancels=0;
   pendingAuto.custom=x=>{
    if(x.StartsWith("auto-arm:"))return Task.FromResult("armed");
    if(x.StartsWith("auto-stop:"))return Task.FromResult("stopped");
    if(x.StartsWith("auto-cancel:")){cancels++;return Task.FromResult("cleared");}
    if(x.StartsWith("auto-commit:")){commitCalls++;return Task.FromResult("idle");}
    if(x.StartsWith("auto-check:"))return ++prepareCalls==1?Task.FromResult("transcribing"):pendingPrepare.Task;
    if(x=="start"){pendingAuto.state="recording";return Task.FromResult("started");}
    if(x=="probe")return Task.FromResult(pendingAuto.state);
    throw new Exception(x);
   };
   await pendingAuto.Toggle();await pendingAuto.Toggle();await pendingAuto.session.Check();
   Task inFlight=pendingAuto.session.Check();
   if(cancelKind=="hide")Expect(!await pendingAuto.session.BeforeHide(),"pending prepare blocks immediate hide");
   if(cancelKind=="settings")Expect(!await pendingAuto.session.TrySettings(),"pending prepare blocks settings");
   if(cancelKind=="visibility")pendingAuto.session.RequestVisibilityRecovery();
   if(cancelKind=="repeat"){
    int hostStarts=0;
    if(!DictationHotkeys.ConsumePendingAutoShortcut(pendingAuto.session.AutoSendPending,pendingAuto.session.CancelAuto))hostStarts++;
    Expect(hostStarts==0&&!pendingAuto.session.AutoSendPending,"real host decision consumes third shortcut synchronously during timer Check");
   }
   pendingPrepare.SetResult("auto-ready");await inFlight;
   Expect(commitCalls==0&&cancels==1,"cancelled pending prepare cannot commit: "+cancelKind);
  }
  var settle=new Fixture();var delay=new TaskCompletionSource<int>();
  settle.waitOverride=ms=>{Expect(ms==250,"only Discord start waits 250 ms");return delay.Task;};
  var settlingStart=settle.Toggle();Expect(settle.lease.held==1&&settle.starts==0&&!settlingStart.IsCompleted,"key held before recording begins");
  delay.SetResult(0);await settlingStart;Expect(settle.starts==1&&settle.session.Active,"recording starts once after settle interval");
  settle=new Fixture();settle.prefs.Discord=false;await settle.Toggle();Expect(settle.clock==0&&settle.starts==1,"ordinary dictation has no added delay");
  settle=new Fixture();settle.waitOverride=ms=>{settle.lease.pulse=false;return Task.FromResult(0);};await settle.Toggle();
  Expect(settle.starts==0&&settle.lease.disposed==1,"lost lease during settling cannot start recording");
  settle=new Fixture();settle.waitOverride=ms=>{settle.session.RequestVisibilityRecovery();return Task.FromResult(0);};await settle.Toggle();
  Expect(settle.starts==0&&settle.lease.disposed==1,"visibility recovery during settling cannot start recording");
  settle=new Fixture();settle.waitOverride=ms=>{settle.session.Reset(true);return Task.FromResult(0);};await settle.Toggle();
  Expect(settle.starts==0&&settle.lease.disposed==1,"invalidated ticket during settling cannot start recording");
  settle=new Fixture();await settle.session.StartManual(settle.prefs);
  Expect(settle.clock==250&&settle.starts==1&&settle.session.Active,"manual gesture uses same 250 ms interval");
  var queue=new AnimationIntentQueue();bool show;long stamp,id;
  var gate=new TaskCompletionSource<bool>();var permit=queue.PermitHide(()=>gate.Task,()=>true);
  queue.Add(true,111,1);queue.Add(false,112,2);gate.SetResult(false);
  Expect(!await permit,"denied asynchronous gate is not a transition");
  Expect(!queue.Take(out show,out stamp,out id)&&!show&&stamp==0&&id==0,"denied hide drops all queued intents and metadata");
  queue.Add(false,121,3);queue.Add(false,122,4);Expect(!queue.Take(out show,out stamp,out id),"successful transition preserves toggle parity");
  queue.Add(false,131,5);queue.Add(true,132,6);Expect(queue.Take(out show,out stamp,out id)&&show&&id==6,"successful transition drains explicit show once");
  queue.Add(true,140,7);Expect(!await queue.PermitHide(()=>Task.FromResult(true),()=>false)&&!queue.Take(out show,out stamp,out id),"disposed or invalid host drops queued action even after accepted guard");
  queue.Add(true,141,8);bool caught=false;try{await queue.PermitHide(()=>{throw new InvalidOperationException();},()=>true);}catch(InvalidOperationException){caught=true;}
  Expect(caught&&!queue.Take(out show,out stamp,out id),"exception from guard cannot replay an old action");
  var recovering=new Fixture();await recovering.Toggle();var probe=new TaskCompletionSource<string>();bool first=true;
  recovering.custom=x=>{if(x=="probe"&&first){first=false;return probe.Task;}if(x=="stop"){recovering.stops++;recovering.state="idle";return Task.FromResult("stopped");}return Task.FromResult(recovering.state);};
  var check=recovering.session.Check();recovering.session.RequestVisibilityRecovery();probe.SetResult("recording");await check;
  Expect(recovering.stops==1&&recovering.lease.disposed==1&&!recovering.session.NeedsVisibility,"external minimize during pending probe finishes recording before lease release");
  var opening=new Fixture();var idleProbe=new TaskCompletionSource<string>();opening.custom=x=>idleProbe.Task;
  var start=opening.Toggle();opening.session.RequestVisibilityRecovery();idleProbe.SetResult("idle");await start;
  Expect(opening.lease.held==0&&opening.starts==0&&!opening.session.Active,"external hide before initial probe returns cannot start a hidden recording");
  var lost=new Fixture();await lost.Toggle();lost.lease.pulse=false;
  int attempts=0;lost.custom=x=>{if(x=="stop"){attempts++;return Task.FromResult("timeout");}return Task.FromResult("recording");};
  await lost.session.Check();lost.session.Reset(true);lost.session.Reset(true);
  Expect(lost.lease.disposed==1&&attempts==1&&lost.warnings>0&&lost.session.NeedsVisibility,"lost lease: bounded single stop, release once, retained warning across lifecycle resets");
  Expect(!await lost.session.BeforeHide()&&!await lost.session.TrySettings(),"still-recording UI cannot hide or silently open settings");
  lost.custom=x=>Task.FromResult("idle");Expect(await lost.session.BeforeHide()&&!lost.session.NeedsVisibility,"confirmed idle clears recovery guard");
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
  Expect(finishTries==0&&f.warnings==1&&f.lease.disposed==1,"second press with missing probe waits without blind stop before release");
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
  f.session.Reset(false);f=new Fixture();f2=f;
  var pendingStart=new TaskCompletionSource<string>();
  f.custom=x=>{
   if(x=="start"){f2.starts++;return pendingStart.Task;}
   if(x=="stop"){f2.stops++;return Task.FromResult("unavailable");}
   return Task.FromResult(f2.state);};
  var starting=f.Toggle();
  Expect(!await f.session.BeforeHide()&&f.lease.disposed==0&&f.stops==0,"hide is declined while an asynchronous Start click is pending");
  f.state="recording";pendingStart.SetResult("started");await starting;
  Expect(f.session.Active&&f.lease.disposed==0,"declined hide retains startup epoch and reaches recording");
  f.session.Reset(false);f=new Fixture();f2=f;int stopAttempts=0;await f.Toggle();
  f.custom=x=>{if(x=="stop")stopAttempts++;return Task.FromResult("unavailable");};await f.session.Check();
  Expect(f.lease.disposed==0&&f.session.Active,"temporary missing controls keep owned lease");
  f.clock+=3100;await f.session.Check();
  Expect(stopAttempts==0&&f.lease.disposed==1&&f.warnings==1,"lost controls time out without blind stop, release and warn");
  f=new Fixture();f2=f;int startupProbes=0;f.custom=x=>{
   if(x=="start"){f2.starts++;f2.state="starting";return Task.FromResult("started");}
   if(x=="stop"){f2.stops++;return Task.FromResult("unavailable");}
   if(f2.state=="starting"&&++startupProbes>=24)f2.state="recording";return Task.FromResult(f2.state);};
  await f.Toggle();
  Expect(f.session.Active&&f.starts==1&&f.stops==0&&f.lease.disposed==0&&startupProbes>=24,"slow real startup becomes recording without premature stop");
  f=new Fixture();f2=f;f.custom=x=>{
   if(x=="start"){f2.starts++;f2.state="starting";return Task.FromResult("started");}
   if(x=="stop"){f2.stops++;return Task.FromResult("unavailable");}
   return Task.FromResult(f2.state);};
  await f.Toggle();
  Expect(!f.session.Active&&f.starts==1&&f.stops==0&&f.lease.disposed==1&&f.warnings==1&&f.clock>=12000,"stalled startup never clicks Stop and eventually releases with warning");
  f=new Fixture();f2=f;await f.Toggle();
  f.custom=x=>{
   if(x=="stop"){f2.stops++;f2.state="unavailable";return Task.FromResult("stopped");}
   return Task.FromResult(f2.state);};
  await f.Toggle();f.clock+=2500;await f.session.Check();await f.Toggle();
  Expect(f.session.Active&&f.stops==1&&f.lease.disposed==0,"transient transcription UI and repeated hotkey do not duplicate Stop");
  f.state="idle";await f.session.Check();
  Expect(!f.session.Active&&f.stops==1&&f.lease.disposed==1,"recorder idle releases after one stop");
  f=new Fixture();f2=f;await f.Toggle();
  f.custom=x=>{if(x=="stop"){f2.stops++;return Task.FromResult("stopped");}return Task.FromResult("recording");};
  await f.Toggle();f.clock+=8100;await f.session.Check();
  Expect(!f.session.Active&&f.stops==1&&f.lease.disposed==1&&f.warnings==1,"stale acknowledged Stop expires without clicking again");
  f=new Fixture();f2=f;await f.Toggle();
  f.custom=x=>{if(x=="stop"){f2.stops++;return Task.FromResult("stopped");}return Task.FromResult(f2.state);};
  await f.Toggle();f.state="transcribing";await f.session.Check();
  Expect(f.session.Active&&f.stops==1&&f.lease.disposed==1&&!await f.session.TrySettings(),"explicit transcribing releases hold while waiting for draft");
  f.state="idle";await f.session.Check();Expect(!f.session.Active&&f.lease.disposed==1,"draft arrival retires transcribing session without another keyup");
  f=new Fixture();f2=f;await f.Toggle();
  f.custom=x=>{if(x=="stop"){f2.stops++;return Task.FromResult("stopped");}return Task.FromResult(f2.state);};
  await f.Toggle();f.state="transcribing";await f.session.Check();f.state="recording";await f.session.Check();
  Expect(!f.session.Active&&f.stops==1&&f.lease.disposed==1&&f.warnings==1&&!await f.session.TrySettings(),"recorder reappearance after key release warns, blocks settings, no repeated stop");
  Expect(!await f.session.BeforeHide(),"recorder reappearance blocks hiding window");
  f=new Fixture();await f.Toggle();f.state="unavailable";await f.session.Check();f.clock+=1500;f.state="recording";await f.session.Check();
  Expect(f.session.Active&&f.stops==0&&f.lease.disposed==0,"recording recovers from short UI gap");
  f=new Fixture();var pending=new TaskCompletionSource<string>();f.custom=x=>pending.Task;Task running=f.Toggle();f.session.Reset(false);pending.SetResult("idle");await running;Expect(f.lease.held==0&&f.starts==0,"late result after target change has no effect");
  // Both entry points own the exact same recorder state and lease. The browser
  // fixture independently proves the manual-start click is single-use/target bound.
  f=new Fixture();f2=f;bool ordered=false;f.custom=x=>{
   if(x=="manual-start"){ordered=f2.lease.held==1&&f2.lease.disposed==0;f2.starts++;f2.state="recording";return Task.FromResult("started");}
   if(x=="start")throw new Exception("manual entry must use the claimed adapter");
   if(x=="stop"){f2.stops++;f2.state="transcribing";return Task.FromResult("stopped");}
   return Task.FromResult(f2.state);};
  f.prefs.Enabled=false;await f.session.StartManual(f.prefs);
  Expect(ordered&&f.starts==1&&f.session.Active,"manual trusted start is independent of shortcut setting and holds key before click");
  await f.session.StartManual(f.prefs);Expect(f.starts==1&&f.stops==0&&f.lease.held==1,"second manual start can't stop or duplicate owned recorder");
  await f.Toggle();f.state="transcribing";await f.session.Check();
  Expect(f.stops==1&&f.lease.disposed==1,"hotkey stop shares a manually-created lease and releases in transcription");
  f.state="idle";await f.session.Check();Expect(!f.session.Active&&f.lease.disposed==1,"manual-start draft retires without second release");
  f=new Fixture();await f.session.StartManual(f.prefs);f.state="idle";await f.session.Check();
  Expect(!f.session.Active&&f.lease.disposed==1&&f.stops==0,"manual cancel of manual session releases without any stop click");
  f=new Fixture();await f.session.StartManual(f.prefs);f.state="transcribing";await f.session.Check();
  Expect(f.session.Active&&f.lease.disposed==1&&f.stops==0,"user Stop after manual session releases on transcribing without dispatching stop");
  f.session.Reset(true);Expect(f.lease.disposed==1,"route/close after manual stop never double releases");
  f=new Fixture();f.prefs.Discord=false;await f.session.StartManual(f.prefs);
  Expect(f.lease.held==0&&f.starts==0&&f.stops==0,"manual integration off leaves actual button to page; no native action");
  f=new Fixture();f.lease.allowed=false;await f.session.StartManual(f.prefs);
  Expect(f.starts==0&&f.lease.disposed==1,"manual start cannot record if mute acquisition fails");
  f=new Fixture();f2=f;f.custom=x=>Task.FromResult(x=="probe"?"idle":"unavailable");await f.session.StartManual(f.prefs);
  Expect(f.lease.held==1&&f.lease.disposed==1&&!f.session.Active,"stale manual DOM resume releases hold and does not retry generic start");
  f=new Fixture();await f.session.StartManual(f.prefs);f.session.Reset(true);
  Expect(f.lease.held==1&&f.lease.disposed==1&&!f.session.Active,"manual recorder route/close resets only one lease");
  f=new Fixture();f2=f;var manualStartPending=new TaskCompletionSource<string>();
  f.custom=x=>{
   if(x=="manual-start"){f2.starts++;return manualStartPending.Task;}
   return Task.FromResult(f2.state);
  };
  var manualRunning=f.session.StartManual(f.prefs);await f.Toggle();
  Expect(f.starts==1&&f.lease.held==1,"concurrent hotkey while manual start pending is ignored");
  f.session.Reset(true);manualStartPending.SetResult("started");await manualRunning;
  Expect(!f.session.Active&&f.lease.disposed==1,"stale manual result after close cannot reactivate lease");
 }
 static void Helpers(){
  Expect(DiscordHold.HeldShortcutNames((int)Keys.D,k=>k==0x11||k==0x12||k==0x10||k==(int)Keys.D)=="Ctrl + Alt + Shift + D","diagnostic only names held modifiers and configured base key");
  Expect(DiscordHold.HeldShortcutNames((int)Keys.D,k=>k==(int)Keys.X)=="","unrelated typing keys are not inspected or reported");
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
 class FakeSetup:DiscordSetup.IDriver{
  internal readonly List<DiscordSetup.Row> rows=new List<DiscordSetup.Row>();internal int adds,sets,records,closes;internal bool open=true,close=true,capture=true,mutateOther=false,wrongKey=false;
  static DiscordSetup.Row Copy(DiscordSetup.Row r){return new DiscordSetup.Row{Id=r.Id,ActionSignature=r.ActionSignature,KeySignature=r.KeySignature,Action=r.Action,Empty=r.Empty,Enabled=r.Enabled,Capture=r.Capture,ExactKey=r.ExactKey,UsedFunctionKeys=(int[])r.UsedFunctionKeys.Clone()};}
  internal void AddFixture(string id,DiscordSetup.ActionKind kind,int key=0,bool enabled=true){
   rows.Add(new DiscordSetup.Row{Id=id,ActionSignature=kind.ToString(),KeySignature=key==0?"":((Keys)key).ToString(),Action=kind,Empty=key==0,Enabled=enabled,ExactKey=key,UsedFunctionKeys=key==0?new int[0]:new[]{key}});
  }
  public bool OpenKeybinds(){return open;}
  public List<DiscordSetup.Row> ReadRows(){return rows.ConvertAll(Copy);}
  public bool AddRow(){adds++;AddFixture("added"+adds,DiscordSetup.ActionKind.Unassigned);if(mutateOther&&rows.Count>1)rows[0].KeySignature="changed";return true;}
  public bool SelectPushToMute(string id){sets++;var r=rows.Find(x=>x.Id==id);r.Action=DiscordSetup.ActionKind.PushToMute;r.ActionSignature=r.Action.ToString();return true;}
  public bool RecordAndPress(string id,int key){records++;if(!capture)return false;var r=rows.Find(x=>x.Id==id);r.Empty=false;r.ExactKey=wrongKey?key+1:key;r.UsedFunctionKeys=new[]{r.ExactKey};r.KeySignature=((Keys)r.ExactKey).ToString();return true;}
  public bool CloseKeybinds(){closes++;return close;}
 }
 static void DiscordSetupTests(){
  var f=new FakeSetup();int preferred=(int)Keys.F13,other=preferred+1;
  f.AddFixture("existing",DiscordSetup.ActionKind.PushToMute,preferred);
  var r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.Ready&&r.Key==preferred&&f.adds==0&&f.records==0&&f.closes==1,"compatible existing Push to Mute reused without editing");
  f.close=false;r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.ReadyCloseManually&&r.Key==preferred,"verified binding distinguished from closed settings");
  f=new FakeSetup();f.AddFixture("one",DiscordSetup.ActionKind.PushToMute,preferred+1);f.AddFixture("two",DiscordSetup.ActionKind.PushToMute,preferred+2);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.UnsupportedRows&&f.adds==0&&f.records==0,"ambiguous compatible existing bindings never duplicated");
  f=new FakeSetup();f.AddFixture("foreign",DiscordSetup.ActionKind.Other,preferred);f.AddFixture("empty",DiscordSetup.ActionKind.PushToMute);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.Ready&&r.Key==other&&f.adds==0&&f.sets==0&&f.records==1&&f.rows[0].ExactKey==preferred,"choose free function key, reuse unbound Push to Mute only");
  f=new FakeSetup();f.AddFixture("empty",DiscordSetup.ActionKind.Unassigned);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.Ready&&f.adds==1&&f.sets==1&&f.records==1&&f.rows[0].Action==DiscordSetup.ActionKind.Unassigned,"unassigned row not reused without opt-in");
  f=new FakeSetup();f.AddFixture("empty",DiscordSetup.ActionKind.Unassigned);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,true,()=>true);
  Expect(r.Status==DiscordSetup.Stage.Ready&&f.adds==0&&f.sets==1&&f.records==1,"explicit consent allows one empty row");
  f=new FakeSetup();f.AddFixture("empty1",DiscordSetup.ActionKind.Unassigned);f.AddFixture("empty2",DiscordSetup.ActionKind.Unassigned);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,true,()=>true);
  Expect(r.Status==DiscordSetup.Stage.UnsupportedRows&&f.adds==0&&f.sets==0,"ambiguous empty rows not mutated");
  f=new FakeSetup();f.AddFixture("disabled",DiscordSetup.ActionKind.PushToMute,0,false);
  r=DiscordSetup.Run(f,preferred,preferred,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.Ready&&r.Key!=preferred&&f.rows[0].Empty&&!f.rows[0].Enabled,"disabled existing binding and current shortcut preserved");
  f=new FakeSetup();
  for(int i=0;i<12;i++)f.AddFixture("r"+i,DiscordSetup.ActionKind.Other,preferred+i);
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.NoFreeKey&&f.adds==0&&f.records==0,"no available key means no mutation");
  f=new FakeSetup();f.AddFixture("foreign",DiscordSetup.ActionKind.Other,preferred);f.mutateOther=true;
  r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,false,()=>true);
  Expect(r.Status==DiscordSetup.Stage.AddFailed&&f.sets==0&&f.records==0&&r.Changed,"unexpected unrelated row change aborts immediately");
  f=new FakeSetup();f.capture=false;r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,true,()=>true);
  Expect(r.Status==DiscordSetup.Stage.CaptureUnconfirmed&&r.Changed&&f.records==1&&f.closes==0,"unconfirmed capture never claims success, leaves partial row");
  f=new FakeSetup();f.wrongKey=true;r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,true,()=>true);
  Expect(r.Status==DiscordSetup.Stage.VerifyFailed&&r.Changed&&f.closes==0,"wrong key readback is not accepted");
  f=new FakeSetup();r=DiscordSetup.Run(f,preferred,0,(int)Keys.D,true,()=>false);
  Expect(r.Status==DiscordSetup.Stage.Interrupted&&f.adds==0&&f.records==0,"cancelled before navigation, no edits");
  int pulses=0,probes=0;long elapsed=0;
  Func<int,uint> pair=k=>{pulses++;return 2;};Func<int,bool,bool> release=(k,up)=>true;
  var pulse=DiscordHold.RunRecorderPulse(preferred,()=>{probes++;return true;},()=>elapsed,k=>false,()=>false,pair,release);
  Expect(pulse==DiscordHold.BindResult.Sent&&pulses==1&&probes==2,"fast recorder pulse rechecks capture and emits one pair");
  pulse=DiscordHold.RunRecorderPulse(preferred,()=>{elapsed=1600;return true;},()=>elapsed,k=>false,()=>false,pair,release);
  Expect(pulse==DiscordHold.BindResult.Expired&&pulses==1,"recorder pulse expires after slow UI checks before sending");
  elapsed=0;probes=0;pulse=DiscordHold.RunRecorderPulse(preferred,()=>++probes==1,()=>elapsed,k=>false,()=>false,pair,release);
  Expect(pulse==DiscordHold.BindResult.WrongApp&&pulses==1,"lost capture or foreground aborts before sending");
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
  int quitCalls=0,quitChecks=0;var releasedKeys=new System.Collections.Generic.List<int>();
  Func<uint> quitSequence=()=>{quitCalls++;return 4;};
  Func<int,bool> quitRelease=k=>{releasedKeys.Add(k);return true;};
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,quitSequence,quitRelease)==DiscordHold.BindResult.Sent&&quitCalls==1&&releasedKeys.Count==0,"normal Exit accelerator is one paired sequence");
  Expect(DiscordHold.RunQuitShortcut(()=>++quitChecks==1,k=>false,()=>false,quitSequence,quitRelease)==DiscordHold.BindResult.WrongApp&&quitCalls==1,"lost exact foreground refuses Exit");
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>true,()=>false,quitSequence,quitRelease)==DiscordHold.BindResult.KeysHeld&&quitCalls==1,"held F4 refuses Exit");
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>true,quitSequence,quitRelease)==DiscordHold.BindResult.KeysHeld&&quitCalls==1,"physical modifier refuses Exit");
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>0,quitRelease)==DiscordHold.BindResult.Failed&&releasedKeys.Count==0,"no accepted events never send keyup");
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>1,quitRelease)==DiscordHold.BindResult.PartialReleased&&releasedKeys.Count==1&&releasedKeys[0]==0x12,"partial Alt-down releases only Alt");
  releasedKeys.Clear();
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>2,quitRelease)==DiscordHold.BindResult.PartialReleased&&releasedKeys.Count==2&&releasedKeys[0]==0x73&&releasedKeys[1]==0x12,"partial Alt+F4 releases exact owned keys in order");
  releasedKeys.Clear();
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>3,quitRelease)==DiscordHold.BindResult.PartialReleased&&releasedKeys.Count==1&&releasedKeys[0]==0x12,"already released F4 not released again");
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>{throw new InvalidOperationException();},quitRelease)==DiscordHold.BindResult.ReleaseUnconfirmed&&releasedKeys.Count==1,"unknown sequence acceptance aborts without another input attempt");
  int releaseAttempts=0;
  Expect(DiscordHold.RunQuitShortcut(()=>true,k=>false,()=>false,()=>2,k=>{releaseAttempts++;return false;})==DiscordHold.BindResult.ReleaseUnconfirmed&&releaseAttempts==10,"partial exit release retry is bounded");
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
  s.AutoSend=true;Expect(s.Save(path)&&DictationSettings.Load(path).AutoSend,"explicit auto-send preference roundtrip");
  s.Key=s.MuteKey;Expect(!s.Valid()&&!s.Save(path),"same key conflict refused");
  s.Key=(int)Keys.F12;Expect(!s.Valid(),"reserved F12 refused");
  s.Key=(int)Keys.A;s.Modifiers=0;Expect(!s.Valid(),"unmodified typing cannot start a global recorder");
  File.WriteAllText(path,"{broken");s=DictationSettings.Load(path);Expect(!s.Enabled&&!s.Discord,"corrupt file falls back to disabled");
 }
 static void SettingsEditor(){
  var original=new DictationSettings{Enabled=true};
  int attempts=0;bool writeOK=true;
  var state=new DictationSettings.EditorState(original,p=>{attempts++;return writeOK?null:"synthetic save failed";});
  Expect(state.Commit(p=>p.Discord=true)==null&&state.Current.Discord&&!original.Discord&&attempts==1,"immediate setting commit does not mutate prior snapshot");
  Expect(state.Commit(p=>p.Discord=true)==null&&attempts==1,"unchanged setting avoids redundant persistence");
  writeOK=false;
  Expect(state.Commit(p=>p.Discord=false)=="synthetic save failed"&&state.Current.Discord&&attempts==2,"failed immediate setting write preserves active state");
  Expect(state.Commit(p=>p.Key=p.MuteKey)!=null&&attempts==2,"invalid immediate hotkey never calls persistence");
  var disabled=new DictationSettings.EditorState(new DictationSettings{Key=(int)Keys.F13,Enabled=false},p=>null);
  Expect(disabled.Commit(p=>p.Discord=true)==null&&disabled.Current.Discord,"disabled global F13 does not conflict with manual dictation mute");
  Expect(disabled.Commit(p=>p.Enabled=true)!=null&&!disabled.Current.Enabled&&disabled.Current.Discord,"enabling conflicting global F13 requires another shortcut");
  int writes=0,confirmations=0,setupCalls=0;
  bool allow=true,save=true;
  Func<DictationSettings,string> persist=p=>{writes++;return save?null:"synthetic failure";};
  Func<string,string,bool> confirm=(body,caption)=>{confirmations++;return allow;};
  var ready=new DiscordOfflineSetup.Outcome(DiscordOfflineSetup.Stage.Ready){Key=(int)Keys.F13,Changed=true,Restart=DiscordOfflineSetup.RestartState.Restarted};
  Func<int,int,System.Threading.CancellationToken,Action<DiscordOfflineSetup.Phase>,Task<DiscordOfflineSetup.Outcome>> run=(wanted,trigger,ct,progress)=>{
   setupCalls++;Expect(wanted==(int)Keys.F13&&trigger==(int)Keys.D,"setup uses existing global shortcut unchanged");return Task.FromResult(ready);
  };
  using(var form=DictationSettings.CreateEditor(new DictationSettings(),persist,out state,true,confirm,run)){
   var enabled=(CheckBox)form.Controls.Find("dictationEnabled",true)[0];
   var mute=(CheckBox)form.Controls.Find("discordAutoMute",true)[0];
   var indicator=(Label)form.Controls.Find("discordMuteStatus",true)[0];
   Expect(form.BackColor.R==23&&form.BackColor.G==23&&form.Controls.Find("uiaConfigureDiscord",true).Length==0&&form.Controls.Find("manualConfigureDiscord",true).Length==0,
    "compact dark editor omits obsolete setup wizards");
   Expect(indicator.Text.Contains("OFF")&&!state.Current.Discord&&!state.Current.Enabled,"initial status represents saved OFF settings");
   enabled.Checked=true;
   Expect(state.Current.Enabled&&writes==1&&state.Current.Key==(int)Keys.D,"global toggle applies immediately");
   mute.Checked=true;
   Expect(state.Current.Discord&&writes==2&&confirmations==1&&indicator.Text.Contains("ON"),"confirmed mute immediately applies with no Save click");
   enabled.Checked=false;
   Expect(!state.Current.Enabled&&state.Current.Discord&&writes==3,"manual dictation mute preference independent of global hotkey");
   mute.Checked=false;
   Expect(!state.Current.Discord&&indicator.Text.Contains("OFF")&&writes==4,"disabling auto-mute persists OFF");
   allow=false;mute.Checked=true;
   Expect(state.Current.Discord&&writes==5&&confirmations==1,"same explicitly confirmed key can be re-enabled without another prompt");
  }
  writes=confirmations=setupCalls=0;allow=false;save=true;
  using(var form=DictationSettings.CreateEditor(new DictationSettings(),persist,out state,true,confirm,run)){
   ((CheckBox)form.Controls.Find("discordAutoMute",true)[0]).Checked=true;
   Expect(!state.Current.Discord&&writes==0&&confirmations==1,"unconfirmed direct enable remains OFF");
  }
  writes=confirmations=setupCalls=0;allow=true;save=true;
  using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true},persist,out state,true,confirm,run)){
   ClickFixture((Button)form.Controls.Find("configureDiscord",true)[0]);
   Expect(setupCalls==1&&confirmations==2&&writes==1&&state.Current.Discord&&state.Current.MuteKey==(int)Keys.F13&&state.Current.Key==(int)Keys.D,
    "successful setup plus one activation confirmation persists auto-mute immediately");
  }
  writes=confirmations=setupCalls=0;
  Func<string,string,bool> declineActivation=(message,caption)=>++confirmations==1;
  using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true},persist,out state,true,declineActivation,run)){
   ClickFixture((Button)form.Controls.Find("configureDiscord",true)[0]);
   Expect(setupCalls==1&&confirmations==2&&writes==0&&!state.Current.Discord,"declined activation remains OFF after verified binding");
  }
  writes=confirmations=setupCalls=0;allow=true;
  Func<int,int,System.Threading.CancellationToken,Action<DiscordOfflineSetup.Phase>,Task<DiscordOfflineSetup.Outcome>> fail=(wanted,trigger,ct,progress)=>{
   setupCalls++;return Task.FromResult(new DiscordOfflineSetup.Outcome(DiscordOfflineSetup.Stage.CloseBlocked));};
  using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true,Discord=true},persist,out state,true,confirm,fail)){
   ClickFixture((Button)form.Controls.Find("configureDiscord",true)[0]);
   Expect(setupCalls==1&&writes==1&&!state.Current.Discord&&confirmations==1,"failed reconfiguration persists OFF before external setup");
  }
  writes=confirmations=setupCalls=0;save=false;
  using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true,Discord=true},persist,out state,true,confirm,fail)){
   ClickFixture((Button)form.Controls.Find("configureDiscord",true)[0]);
   Expect(setupCalls==0&&writes==1&&state.Current.Discord,"failed local disable prevents touching Discord");
  }
  writes=confirmations=setupCalls=0;save=true;
  using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true},persist,out state,false,confirm,run)){
   ClickFixture((Button)form.Controls.Find("configureDiscord",true)[0]);
   Expect(setupCalls==0&&writes==0&&confirmations==0&&!state.Current.Discord,"unavailable storage offers existing binding without touching Discord");
  }
 }
 static void ClickFixture(Button button){
  // Hidden synthetic form: invoke a control's action without showing a window,
  // pumping input or creating any external process. The setup runner is a mock.
  typeof(ButtonBase).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
   .Invoke(button,new object[]{EventArgs.Empty});
 }
 [STAThread] static int Main(string[] args){
  try{Sessions().GetAwaiter().GetResult();Helpers();Binding();DiscordSetupTests();HotApply();Settings(args[0]);SettingsEditor();Console.WriteLine(count+" native assertions passed");return 0;}
  catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
