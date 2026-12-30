using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// The workflow sees only keybind rows. No account data, chat text or private Discord storage.
internal static class DiscordSetup {
 internal enum Stage { Ready, ReadyCloseManually, NotFound, UnsupportedNavigation, UnsupportedRows, NoFreeKey, AddFailed, ActionFailed, CaptureUnconfirmed, KeyFailed, VerifyFailed, Interrupted }
 internal sealed class Outcome {
  internal Stage Status;internal int Key;internal bool Changed;
  internal Outcome(Stage s,int k=0,bool changed=false){Status=s;Key=k;Changed=changed;}
  internal bool Verified{get{return Status==Stage.Ready||Status==Stage.ReadyCloseManually;}}
 }
 internal enum ActionKind { Unassigned, PushToMute, Other }
 internal sealed class Row {
  internal string Id, ActionSignature, KeySignature;
  internal ActionKind Action;
  internal bool Empty, Enabled, Capture;
  internal int ExactKey;internal int[] UsedFunctionKeys=new int[0];
  internal string Fingerprint(){return ActionSignature+"|"+KeySignature+"|"+Enabled+"|"+Capture;}
 }
 internal interface IDriver {
  bool OpenKeybinds();
  List<Row> ReadRows();
  bool AddRow();
  bool SelectPushToMute(string id);
  bool RecordAndPress(string id,int key);
  bool CloseKeybinds();
 }
 static bool SameUnrelated(List<Row> before,List<Row> after,string target){
  if(before==null||after==null)return false;
  var a=before.Where(r=>r.Id!=target).ToList();var b=after.Where(r=>r.Id!=target).ToList();
  return a.Count==b.Count&&a.All(x=>b.Count(y=>y.Id==x.Id&&y.Fingerprint()==x.Fingerprint())==1);
 }
 static bool Unique(List<Row> rows){return rows!=null&&rows.Count<=100&&rows.All(r=>r!=null&&!String.IsNullOrEmpty(r.Id)&&r.ActionSignature!=null&&r.KeySignature!=null)&&rows.Select(r=>r.Id).Distinct().Count()==rows.Count&&!rows.Any(r=>r.Capture);}
 static bool Candidate(int key,int oldTrigger,int newTrigger){return DiscordHold.Allowed(key)&&key!=oldTrigger&&key!=newTrigger;}
 static Row Find(List<Row> rows,string id){return rows==null?null:rows.SingleOrDefault(r=>r.Id==id);}
 internal static Outcome Run(IDriver driver,int wanted,int oldTrigger,int newTrigger,bool reuseEmpty,Func<bool> active){
  bool changed=false;int selected=0;
  try{
   if(!active())return new Outcome(Stage.Interrupted);
   if(!driver.OpenKeybinds())return new Outcome(Stage.UnsupportedNavigation);
   if(!active())return new Outcome(Stage.Interrupted);
   var rows=driver.ReadRows();if(!Unique(rows))return new Outcome(Stage.UnsupportedRows);
   var compatible=rows.Where(r=>r.Action==ActionKind.PushToMute&&r.Enabled&&Candidate(r.ExactKey,oldTrigger,newTrigger)&&rows.Count(x=>x.UsedFunctionKeys.Contains(r.ExactKey))==1).ToList();
   Row existing=compatible.FirstOrDefault(r=>r.ExactKey==wanted);
   if(existing==null&&compatible.Count==1)existing=compatible[0];
   if(existing==null&&compatible.Count>1)return new Outcome(Stage.UnsupportedRows);
   if(existing!=null){
    selected=existing.ExactKey;
    if(!active())return new Outcome(Stage.Interrupted);
    return new Outcome(driver.CloseKeybinds()?Stage.Ready:Stage.ReadyCloseManually,selected);
   }
   var ordered=new[]{wanted}.Concat(Enumerable.Range((int)Keys.F13,12)).Distinct();
   selected=ordered.FirstOrDefault(k=>Candidate(k,oldTrigger,newTrigger)&&!rows.Any(r=>r.UsedFunctionKeys.Contains(k)));
   if(selected==0)return new Outcome(Stage.NoFreeKey);
   var pushEmpty=rows.Where(r=>r.Action==ActionKind.PushToMute&&r.Empty&&r.Enabled).ToList();
   if(pushEmpty.Count>1)return new Outcome(Stage.UnsupportedRows);
   Row target=pushEmpty.SingleOrDefault();
   if(target==null&&reuseEmpty){
    var empty=rows.Where(r=>r.Action==ActionKind.Unassigned&&r.Empty&&r.Enabled).ToList();
    if(empty.Count>1)return new Outcome(Stage.UnsupportedRows);
    target=empty.SingleOrDefault();
   }
   if(target==null){
    if(!active())return new Outcome(Stage.Interrupted);
    changed=true;if(!driver.AddRow())return new Outcome(Stage.AddFailed,selected,changed);
    var added=driver.ReadRows();if(!Unique(added))return new Outcome(Stage.AddFailed,selected,changed);
    var newRows=added.Where(r=>rows.All(p=>p.Id!=r.Id)).ToList();
    if(newRows.Count!=1||added.Count!=rows.Count+1)return new Outcome(Stage.AddFailed,selected,changed);
    target=newRows[0];
    if(target.Action!=ActionKind.Unassigned||!target.Empty||!target.Enabled||!SameUnrelated(rows,added,target.Id))return new Outcome(Stage.AddFailed,selected,changed);
    rows=added;
   }
   string targetId=target.Id;
   if(target.Action==ActionKind.Unassigned){
    if(!active())return new Outcome(Stage.Interrupted,selected,changed);
    changed=true;if(!driver.SelectPushToMute(targetId))return new Outcome(Stage.ActionFailed,selected,changed);
    var updated=driver.ReadRows();if(!Unique(updated))return new Outcome(Stage.ActionFailed,selected,changed);
    target=Find(updated,targetId);
    if(target==null||target.Action!=ActionKind.PushToMute||!target.Empty||!target.Enabled||!SameUnrelated(rows,updated,targetId))return new Outcome(Stage.ActionFailed,selected,changed);
    rows=updated;
   }
   if(target.Action!=ActionKind.PushToMute||!target.Empty||!target.Enabled||!active())return new Outcome(Stage.Interrupted,selected,changed);
   changed=true;
   // Driver confirms foreground, unchanged row, exact capture state and focus
   // just before the only permitted key pulse. No blind input or retries.
   if(!driver.RecordAndPress(targetId,selected))return new Outcome(Stage.CaptureUnconfirmed,selected,changed);
   var verified=driver.ReadRows();if(!Unique(verified))return new Outcome(Stage.VerifyFailed,selected,changed);
   var final=Find(verified,targetId);
   if(final==null||final.Action!=ActionKind.PushToMute||final.Empty||!final.Enabled||final.ExactKey!=selected||
      verified.Count(r=>r.UsedFunctionKeys.Contains(selected))!=1||!SameUnrelated(rows,verified,targetId))return new Outcome(Stage.VerifyFailed,selected,changed);
   if(!active())return new Outcome(Stage.Interrupted,selected,changed);
   return new Outcome(driver.CloseKeybinds()?Stage.Ready:Stage.ReadyCloseManually,selected,changed);
  }catch{return new Outcome(Stage.Interrupted,selected,changed);}
 }
}

// Run the potentially blocking UI Automation calls in an owned process. Cancellation
// kills only this helper. An in-flight UI action may already have occurred: report
// uncertainty, never roll back by deleting or overwriting another keybind.
internal static class DiscordSetupClient {
 [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
 internal static async Task<DiscordSetup.Outcome> Run(int wanted,int oldTrigger,int newTrigger,bool reuse,CancellationToken cancel){
  if(cancel.IsCancellationRequested)return new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted);
  Process worker=null;
  try{
   var start=new ProcessStartInfo(Application.ExecutablePath,"--discord-auto-setup "+wanted+" "+oldTrigger+" "+newTrigger+" "+(reuse?"1":"0")){
    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
   };
   worker=Process.Start(start);if(worker==null)return new DiscordSetup.Outcome(DiscordSetup.Stage.NotFound);
   AllowSetForegroundWindow(worker.Id); // documented Windows activation permission for own helper, from explicit UI click
   worker.StandardInput.WriteLine("SETUP");worker.StandardInput.Flush();
   var line=worker.StandardOutput.ReadLineAsync();
   var timeout=Task.Delay(20000,cancel);
   if(await Task.WhenAny(line,timeout)!=line||cancel.IsCancellationRequested){
    try{worker.StandardInput.WriteLine("CANCEL");worker.StandardInput.Flush();}catch{}
    // Give an already executing SendInput pair/release a short grace period.
    await Task.WhenAny(line,Task.Delay(350));
    try{if(!worker.HasExited)worker.Kill();}catch{}
    return new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted,0,true);
   }
   string answer=await line;int status,key,changed;string[] parts=(answer??"").Split(' ');
   if(parts.Length!=3||!int.TryParse(parts[0],out status)||!Enum.IsDefined(typeof(DiscordSetup.Stage),status)||!int.TryParse(parts[1],out key)||!int.TryParse(parts[2],out changed)||(changed!=0&&changed!=1))
    return new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted,0,true);
   var result=new DiscordSetup.Outcome((DiscordSetup.Stage)status,key,changed!=0);
   if(result.Verified&&(!DiscordHold.Allowed(key)||key==oldTrigger||key==newTrigger))return new DiscordSetup.Outcome(DiscordSetup.Stage.VerifyFailed,0,true);
   return result;
  }catch{return new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted,0,worker!=null);}
  finally{if(worker!=null){try{if(!worker.HasExited)worker.Kill();}catch{}worker.Dispose();}}
 }
}
