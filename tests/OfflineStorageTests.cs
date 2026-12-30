using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

// All data are synthetic, in a new disposable profile created by this harness.
class OfflineStorageTests {
 const string Json="{\"_state\":{\"1\":{\"id\":\"1\",\"action\":\"PUSH_TO_MUTE\",\"enabled\":false,\"managed\":false,\"params\":{},\"shortcut\":[[0,124,\"fixture-only\"]],\"unknown\":{\"preserve\":[5,\"тест\"]}},\"2\":{\"id\":\"2\",\"action\":\"OTHER\",\"enabled\":true,\"managed\":false,\"params\":{},\"shortcut\":[[0,125,777]]}},\"_version\":5,\"unknownRoot\":\"retained\"}";
 static int tests;
 static void Expect(bool value,string label){if(!value)throw new Exception(label);Console.WriteLine("PASS "+label);tests++;}
 static byte[] Raw(string json){return new byte[]{0}.Concat(Encoding.Unicode.GetBytes(json)).ToArray();}
 static byte[] Varint(ulong n){var b=new List<byte>();while(n>=128){b.Add((byte)((n&127)|128));n>>=7;}b.Add((byte)n);return b.ToArray();}
 static byte[] Meta(int len){return new byte[]{8,1,16}.Concat(Varint((ulong)len+200)).Concat(new byte[]{26,2,65,66}).ToArray();}
 static DiscordOfflineRecord.Change Make(string text=Json){var value=Raw(text);return DiscordOfflineRecord.Plan(new byte[]{49},Meta(value.Length),value,124,0,68,new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc));}
 class Mock : DiscordOfflineRecord.IStore{
  internal byte[] data,meta;internal bool writeFails,afterDespiteFailure,unknown;internal int writes;internal Mock(DiscordOfflineRecord.Change plan){data=plan.Before;meta=plan.BeforeMeta;}
  public byte[] GetVersion(){return new byte[]{49};}
  public byte[] GetKeybinds(){return data;}
  public byte[] GetMetadata(){return meta;}
  public bool WritePair(byte[] d,byte[] m){writes++;if(unknown){data=new byte[]{1,2};return false;}if(!writeFails||afterDespiteFailure){data=d;meta=m;}if(afterDespiteFailure){afterDespiteFailure=false;writeFails=false;return false;}return !writeFails;}
  internal bool disposed;public void Dispose(){disposed=true;}
 }
 static void Pure(){
  var plan=Make();Expect(plan.Status==DiscordOfflineRecord.Status.Planned&&plan.Key==124,"known disabled exact keybind can be enabled");
  string changed=Encoding.Unicode.GetString(plan.After,1,plan.After.Length-1);
  Expect(changed==Json.Replace("\"enabled\":false","\"enabled\":true"),"only existing flag is spliced, unknown/unrelated bytes preserved");
  Expect(plan.AfterMeta.Skip(plan.AfterMeta.Length-4).SequenceEqual(new byte[]{26,2,65,66}),"unknown protobuf field preserved byte-for-byte");
  Expect(Make(changed).Status==DiscordOfflineRecord.Status.AlreadyConfigured,"already configured no-op");
  var blank=Json.Replace("\"PUSH_TO_MUTE\"","\"UNASSIGNED\"").Replace("\"enabled\":false","\"enabled\":true").Replace("[[0,124,\"fixture-only\"]]","[]").Replace(",\"unknown\":{\"preserve\":[5,\"тест\"]}","");
  var blankBytes=Raw(blank);
  var calibration=new DiscordOfflineRecord.Template{Key=124,Shortcut="[[0,124,\"fixture-only\"]]"};
  var restored=DiscordOfflineRecord.Plan(new byte[]{49},Meta(blankBytes.Length),blankBytes,124,0,68,DateTime.UtcNow,calibration,true);
  Expect(restored.Status==DiscordOfflineRecord.Status.Planned&&Encoding.Unicode.GetString(restored.After,1,restored.After.Length-1)==changed.Replace(",\"unknown\":{\"preserve\":[5,\"тест\"]}",""),"exact calibrated tuple restores only authorized blank row without allocating ID");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},Meta(blankBytes.Length),blankBytes,124,0,68,DateTime.UtcNow,calibration,false).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"blank row reuse requires explicit opt-in");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},Meta(blankBytes.Length),blankBytes,124,0,68,DateTime.UtcNow,null,true).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"no calibrated tuple means no fabricated input device");
  var canonical=DiscordOfflineRecord.VerifiedVersionTemplate("app-1.0.9275","1.0.9275","1.0.9275");
  Expect(canonical!=null&&canonical.AllowCanonicalAllocation&&canonical.Shortcut=="[[0,124,\"0:0\"]]","observed version-pinned neutral tuple and allocator policy");
  Expect(DiscordOfflineRecord.VerifiedVersionTemplate("app-1.0.9276","1.0.9276","1.0.9276")==null,"unknown Discord version cannot use pinned template");
  string initialized="{\"_state\":{\"2\":{\"id\":\"2\",\"action\":\"OTHER\",\"enabled\":true,\"managed\":true,\"params\":{},\"shortcut\":[[0,125,2]],\"context\":\"preserved\"}},\"_version\":5}";
  byte[] initBytes=Raw(initialized);
  var added=DiscordOfflineRecord.Plan(new byte[]{49},Meta(initBytes.Length),initBytes,124,0,68,DateTime.UtcNow,canonical,false);
  string addition=",\"3\":{\"id\":\"3\",\"enabled\":true,\"action\":\"PUSH_TO_MUTE\",\"shortcut\":[[0,124,\"0:0\"]],\"managed\":false,\"params\":{}}";
  int insertion=initialized.IndexOf("},\"_version\"",StringComparison.Ordinal);
  Expect(added.Status==DiscordOfflineRecord.Status.Planned&&Encoding.Unicode.GetString(added.After,1,added.After.Length-1)==initialized.Insert(insertion,addition),"initialized no-blank store adds exactly max+1 with neutral tuple, unknown managed metadata preserved");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},added.AfterMeta,added.After,124,0,68,DateTime.UtcNow,canonical,false).Status==DiscordOfflineRecord.Status.AlreadyConfigured,"second run finds canonical row and never duplicates");
  string badId=initialized.Replace("\"2\"","\"02\"");byte[] badIdBytes=Raw(badId);
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},Meta(badIdBytes.Length),badIdBytes,124,0,68,DateTime.UtcNow,canonical,false).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"noncanonical ID blocks new-row allocation");
  string reserved=initialized.Replace("\"2\"","\"999\"");byte[] reservedBytes=Raw(reserved);
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},Meta(reservedBytes.Length),reservedBytes,124,0,68,DateTime.UtcNow,canonical,false).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"near-reserved managed ID blocks new-row allocation");
  byte[] emptyStore=Raw("{\"_state\":{},\"_version\":5}");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},Meta(emptyStore.Length),emptyStore,124,0,68,DateTime.UtcNow,canonical,false).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"empty or uninitialized store cannot allocate new managed ID");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},plan.BeforeMeta,plan.Before,124,0,68,DateTime.UtcNow,canonical,false).Status==DiscordOfflineRecord.Status.Conflict,"existing nonneutral F13 binding is not repurposed");
  var canonicalBlank=DiscordOfflineRecord.Plan(new byte[]{49},Meta(blankBytes.Length),blankBytes,124,0,68,DateTime.UtcNow,canonical,true);
  Expect(canonicalBlank.Status==DiscordOfflineRecord.Status.Planned&&Encoding.Unicode.GetString(canonicalBlank.After,1,canonicalBlank.After.Length-1).Contains("\"id\":\"1\""),"explicit unique blank uses existing ID instead of allocator");
  Expect(Make(Json.Replace("\"_version\":5","\"_version\":6")).Status==DiscordOfflineRecord.Status.UnknownSchema,"unknown Discord schema rejected");
  Expect(Make(Json.Replace("\"PUSH_TO_MUTE\"","\"UNASSIGNED\"")).Status==DiscordOfflineRecord.Status.NeedsKnownRow,"no invented action ID or tuple");
  Expect(Make(Json.Replace("125,777","124,777")).Status==DiscordOfflineRecord.Status.Conflict,"unrelated key collision rejected");
  Expect(Make(Json.Replace("\"id\":\"1\"","\"id\":\"99\"")).Status==DiscordOfflineRecord.Status.UnknownSchema,"map key and ID mismatch rejected");
  Expect(Make(Json.Replace("\"enabled\":false","\"enabled\":false,\"enabled\":true")).Status==DiscordOfflineRecord.Status.UnknownSchema,"duplicate JSON key rejected");
  Expect(DiscordOfflineRecord.Plan(new byte[]{50},plan.BeforeMeta,plan.Before,124,0,68,DateTime.UtcNow).Status==DiscordOfflineRecord.Status.UnsupportedStorage,"unsupported Chromium storage version rejected");
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},new byte[]{8,1},plan.Before,124,0,68,DateTime.UtcNow).Status==DiscordOfflineRecord.Status.UnknownSchema,"missing origin size rejected");
  byte[] undersized=new byte[]{8,1,16}.Concat(Varint((ulong)plan.Before.Length+8)).ToArray();
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},undersized,plan.Before,124,0,68,DateTime.UtcNow).Status==DiscordOfflineRecord.Status.UnknownSchema,"origin size must cover encoded key bytes and current value");
  byte[] tooLarge=new byte[]{8,1,16}.Concat(Varint(10UL*1024*1024)).ToArray();
  Expect(DiscordOfflineRecord.Plan(new byte[]{49},tooLarge,blankBytes,124,0,68,DateTime.UtcNow,calibration,true).Status==DiscordOfflineRecord.Status.UnknownSchema,"positive growth beyond conservative origin quota refused");
  var mock=new Mock(plan);Expect(DiscordOfflineRecord.Apply(mock,plan,p=>false)==DiscordOfflineRecord.Status.BackupFailed&&mock.writes==0,"backup refusal prevents write");
  mock=new Mock(plan);Expect(DiscordOfflineRecord.Apply(mock,plan,p=>true)==DiscordOfflineRecord.Status.Verified&&mock.writes==1,"verified exact pair transaction");
  mock=new Mock(plan){writeFails=true};Expect(DiscordOfflineRecord.Apply(mock,plan,p=>true)==DiscordOfflineRecord.Status.WriteFailed&&mock.writes==1,"definite failure with before image intact");
  mock=new Mock(plan){writeFails=true,afterDespiteFailure=true};Expect(DiscordOfflineRecord.Apply(mock,plan,p=>true)==DiscordOfflineRecord.Status.WriteFailed&&mock.writes==2&&DiscordOfflineRecord.Equal(mock.data,plan.Before),"ambiguous write with exact after-image rolls back");
  mock=new Mock(plan){unknown=true};Expect(DiscordOfflineRecord.Apply(mock,plan,p=>true)==DiscordOfflineRecord.Status.RollbackFailed&&mock.writes==1,"unexpected image never overwritten");
  mock=new Mock(plan);mock.meta=new byte[]{1};Expect(DiscordOfflineRecord.Apply(mock,plan,p=>true)==DiscordOfflineRecord.Status.Conflict&&mock.writes==0,"concurrent before-image drift refused");
  mock=new Mock(plan);var drift=mock;
  Expect(DiscordOfflineRecord.Apply(mock,plan,p=>{drift.meta=new byte[]{1};return true;})==DiscordOfflineRecord.Status.Conflict&&mock.writes==0,"before-image drift during backup is rejected before write");
 }
 class FakeLifecycle:DiscordOfflineSetup.IDriver{
  internal bool prepared=true,stopOK=true,stopped=false,openOK=true,restartOK=true,backupOK=true;
  internal int stops,opens,restarts;internal readonly Mock store;
  internal FakeLifecycle(){store=new Mock(Make());}
  public bool Prepare(){return prepared;}
  internal bool trayQuit=false,manualRequested=false,closeSafetyBlocked=false;
  public bool MayRestart{get{return !closeSafetyBlocked;}}
  public string CloseDetail{get{return stopOK?null:"synthetic-rm-blocked";}}
  public bool GracefulStop(Action<DiscordOfflineSetup.Phase> progress){stops++;if(closeSafetyBlocked){stopped=true;return false;}stopped=stopOK;if(!stopOK){manualRequested=true;progress(DiscordOfflineSetup.Phase.AwaitingTrayQuit);stopped=trayQuit;}return stopped;}
  public bool AllStopped(){return stopped;}
  public DiscordOfflineRecord.IStore OpenLocked(){opens++;if(!stopped)throw new Exception("client still running");return openOK?store:null;}
  public DiscordOfflineRecord.Template LoadTemplate(){return null;}
  public bool SaveTemplate(DiscordOfflineRecord.Template template){return DiscordOfflineRecord.ValidTemplate(template,0,0);}
  public bool Backup(DiscordOfflineRecord.Change plan){return backupOK;}
  public bool Restart(){restarts++;if(opens>0&&openOK&&!store.disposed)throw new Exception("restart before releasing DB lock");return restartOK;}
 }
 static void Lifecycle(){
  var f=new FakeLifecycle();var result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.Ready&&result.Changed&&result.Restarted&&result.TemplateSaved&&f.store.disposed&&f.restarts==1,"graceful stop, lock, exact write, close then restart");
  f=new FakeLifecycle{stopOK=false};result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.CloseBlocked&&f.opens==0&&f.restarts==0&&result.CloseDetail=="synthetic-rm-blocked","refused graceful stop and manual timeout mean no DB access or duplicate launch");
  f=new FakeLifecycle{stopOK=false,trayQuit=true};bool prompted=false;result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true,p=>{if(p==DiscordOfflineSetup.Phase.AwaitingTrayQuit)prompted=true;});
  Expect(prompted&&f.manualRequested&&result.Status==DiscordOfflineSetup.Stage.Ready&&result.Restarted&&f.opens==1,"tray-resident client can be quit manually after normal close: same transaction and restart");
  f=new FakeLifecycle{closeSafetyBlocked=true};result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.CloseBlocked&&result.Restart==DiscordOfflineSetup.RestartState.WithheldForCloseSafety&&f.opens==0&&f.restarts==0,"uncertain close input or lost process identity withholds DB edit and restart even if original exited");
  f=new FakeLifecycle{openOK=false};result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.StorageBlocked&&f.restarts==1&&result.Restarted,"lock/open failure restarts original client unchanged");
  f=new FakeLifecycle{backupOK=false};result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.BackupFailed&&f.store.writes==0&&f.restarts==1,"backup failure writes nothing, restarts");
  f=new FakeLifecycle{restartOK=false};result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.Ready&&result.Restart==DiscordOfflineSetup.RestartState.Unconfirmed&&result.Changed&&f.store.writes==1,"restart failure preserves verified primary status and no blind rollback");
  f=new FakeLifecycle();f.store.unknown=true;result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>true);
  Expect(result.Status==DiscordOfflineSetup.Stage.Uncertain&&result.Restart==DiscordOfflineSetup.RestartState.WithheldForIntegrity&&f.restarts==0,"unknown write image withholds automatic restart and preserves integrity status");
  f=new FakeLifecycle();var cancelled=f;result=DiscordOfflineSetup.Run(f,124,0,68,true,()=>cancelled.stops==0);
  Expect(result.Status==DiscordOfflineSetup.Stage.Cancelled&&f.opens==0&&f.restarts==1,"cancel after stop still restarts original client");
 }
 static void PrivateEvidence(string root){
  string directory=Path.Combine(root,"synthetic-evidence"),profile=Path.Combine(root,"fixture-profile");
  var evidence=new DiscordOfflineEvidence(directory,profile,"app-fixture");
  var t=new DiscordOfflineRecord.Template{Key=124,Shortcut="[[0,124,\"fixture-only\"]]"};
  Expect(evidence.SaveTemplate(t)&&evidence.LoadTemplate().Shortcut==t.Shortcut,"per-profile template encrypted and recovered");
  Expect(new DiscordOfflineEvidence(directory,profile,"app-other").LoadTemplate()==null,"template from different installation version rejected");
  Expect(new DiscordOfflineEvidence(directory,profile+"-other","app-fixture").LoadTemplate()==null,"template from different profile rejected");
  Expect(evidence.Backup(Make())&&Directory.GetFiles(directory,"discord-binding-backup-*.dpapi").Length==1,"exact backup persisted under synthetic root");
  Expect(evidence.Backup(Make())&&Directory.GetFiles(directory,"discord-binding-backup-*.dpapi").Length==2,"per-transaction backup never overwrites earlier recovery evidence");
  Expect(!Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(directory,"discord-binding-template.dpapi"))).Contains("fixture-only"),"raw device metadata not exposed in local template");
 }
 class BrowserFixture : Form{
  readonly WebView2 web=new WebView2();readonly string profile,site;readonly bool create;
  internal bool Success;internal int BrowserPid;
  internal BrowserFixture(string profile,string site,bool create){
   this.profile=profile;this.site=site;this.create=create;
   Opacity=0;ShowInTaskbar=false;Width=320;Height=240;web.Dock=DockStyle.Fill;Controls.Add(web);
   var timeout=new System.Windows.Forms.Timer{Interval=12000};timeout.Tick+=(s,e)=>{timeout.Stop();Close();};
   Shown+=async(s,e)=>{
    timeout.Start();try{
     var env=await CoreWebView2Environment.CreateAsync(null,profile);
     await web.EnsureCoreWebView2Async(env);var core=web.CoreWebView2;BrowserPid=(int)core.BrowserProcessId;
     core.SetVirtualHostNameToFolderMapping("discord.com",site,CoreWebView2HostResourceAccessKind.DenyCors);
     core.NavigationStarting+=(x,p)=>{if(p.Uri!="https://discord.com/index.html")p.Cancel=true;};
     core.NavigationCompleted+=async(x,p)=>{
      if(!p.IsSuccess){Close();return;}
      try{
       string value=new JavaScriptSerializer().Serialize(Json);
       string script=create?
        "(localStorage.setItem('keybinds',"+value+"),localStorage.setItem('fixture-sentinel','unchanged'),true)":
        "JSON.parse(localStorage.getItem('keybinds'))._state['1'].enabled===true && localStorage.getItem('fixture-sentinel')==='unchanged'";
       string receipt=await core.ExecuteScriptAsync(script);Success=receipt=="true";await Task.Delay(350);
      }catch{Success=false;}
      finally{timeout.Stop();Close();}
     };
     core.Navigate("https://discord.com/index.html");
    }catch{Close();}
   };
  }
 }
 static bool BrowserRun(string profile,string site,bool create){
  int pid;bool ok;using(var f=new BrowserFixture(profile,site,create)){f.ShowDialog();pid=f.BrowserPid;ok=f.Success;}
  if(pid!=0){try{using(var p=Process.GetProcessById(pid))if(!p.WaitForExit(15000))return false;}catch(ArgumentException){}}
  return ok;
 }
 static bool OwnerProbe(string lockFile){
  int pid;using(var self=Process.GetCurrentProcess())pid=self.Id;
  var start=new ProcessStartInfo(Application.ExecutablePath,"--owner-probe \""+lockFile+"\" "+pid){UseShellExecute=false,CreateNoWindow=true};
  using(var other=Process.Start(start))return other!=null&&other.WaitForExit(7000)&&other.ExitCode==0;
 }
 static int ElectronRoundTrip(string directory){
  string root=Path.GetFullPath(directory);
  if(!root.Contains("r6-electron-fixture-")||!File.Exists(Path.Combine(root,"create.json")))throw new Exception("Only isolated Electron fixtures are authorized");
  string db=Path.Combine(root,"profile","Local Storage","leveldb");
  Expect(Directory.GetFiles(db,"*.ldb").Length>0&&Directory.GetFiles(db,"*.log").Length>0,"same-engine synthetic fixture contains SST and WAL");
  using(var store=DiscordLevelDb.OpenExisting(db)){
   Expect(store!=null,"native LevelDB opens same-version Electron fixture");
   Expect(OwnerProbe(Path.Combine(db,"LOCK")),"read-only Restart Manager exact resource owner proof");
   var template=DiscordOfflineRecord.VerifiedVersionTemplate("app-1.0.9275","1.0.9275","1.0.9275");
   var plan=DiscordOfflineRecord.Plan(store.GetVersion(),store.GetMetadata(),store.GetKeybinds(),124,0,68,DateTime.UtcNow,template,false);
   Expect(plan.Status==DiscordOfflineRecord.Status.Planned,"same-version Electron initialized no-blank store plans canonical add");
   Expect(DiscordOfflineRecord.Apply(store,plan,p=>true)==DiscordOfflineRecord.Status.Verified,"same-version Electron exact keybind+META batch readback");
   Expect(DiscordOfflineRecord.Plan(store.GetVersion(),store.GetMetadata(),store.GetKeybinds(),124,0,68,DateTime.UtcNow,template,false).Status==DiscordOfflineRecord.Status.AlreadyConfigured,"same-version second plan remains idempotent");
  }
  Console.WriteLine(tests+" same-version Electron storage assertions passed");
  return 0;
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length==3&&args[0]=="--owner-probe"){int holder;return Int32.TryParse(args[2],out holder)&&DiscordOfflineWindows.VerifySyntheticOwner(args[1],holder)?0:4;}
   if(args.Length==2&&args[0]=="--electron-db")return ElectronRoundTrip(args[1]);
   if(args.Length==2&&args[0]=="--lock-probe"){
    // Only the harness's synthetic path is passed by the test parent.
    using(var store=DiscordLevelDb.OpenExisting(args[1]))return store==null?0:3;
   }
   Pure();Lifecycle();
   string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);PrivateEvidence(root);
   string site=Path.Combine(root,"site"),profile=Path.Combine(root,"profile");
   Directory.CreateDirectory(site);File.WriteAllText(Path.Combine(site,"index.html"),"<!doctype html><meta charset=utf-8><title>synthetic fixture</title>",Encoding.UTF8);
   Expect(BrowserRun(profile,site,true),"genuine isolated WebView2 Chromium writes fixture origin");
   string[] dbs=Directory.GetDirectories(profile,"leveldb",SearchOption.AllDirectories).Where(p=>Path.GetFileName(Path.GetDirectoryName(p))=="Local Storage").ToArray();
   Expect(dbs.Length==1,"one isolated Chromium Local Storage database");
   using(var store=DiscordLevelDb.OpenExisting(dbs[0])){
    Expect(store!=null,"pinned native LevelDB opens closed synthetic Chromium DB");
    var plan=DiscordOfflineRecord.Plan(store.GetVersion(),store.GetMetadata(),store.GetKeybinds(),124,0,68,DateTime.UtcNow);
    Expect(plan.Status==DiscordOfflineRecord.Status.Planned,"actual Chromium metadata and encoding accepted");
    Expect(OwnerProbe(Path.Combine(dbs[0],"LOCK")),"Restart Manager identifies exact owner of held synthetic LOCK without shutdown");
    var procInfo=new ProcessStartInfo(Application.ExecutablePath,"--lock-probe \""+dbs[0]+"\""){UseShellExecute=false,CreateNoWindow=true};
    using(var p=Process.Start(procInfo)){Expect(p!=null&&p.WaitForExit(5000)&&p.ExitCode==0,"cross-process writer cannot acquire held LevelDB lock");}
    Expect(DiscordOfflineRecord.Apply(store,plan,p=>true)==DiscordOfflineRecord.Status.Verified,"sync WriteBatch exact record+META verified under lock");
   }
   Expect(BrowserRun(profile,site,false),"Chromium reopens modified fixture and unrelated sentinel remains unchanged");
   Console.WriteLine(tests+" offline storage assertions passed");return 0;
  }catch(Exception e){Console.Error.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
 }
}
