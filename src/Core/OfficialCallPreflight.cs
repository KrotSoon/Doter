using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;

// This helper reads ONLY exact, accessible call Button metadata in verified
// local official ChatGPT Desktop windows. It never reads window titles, chat
// names, messages, text values, media, tokens, or another client's profile.
// Run it as a bounded child process; UI Automation providers can block.
internal static class OfficialCallPreflight {
 static readonly string[] Starts={"Start call","Начать звонок","Начать вызов"};
 static readonly string[] Ends={"End call","Hang up","Завершить звонок","Завершить вызов","Закончить звонок","Закончить разговор","Завершить разговор","Положить трубку","Отбой","Разъединить"};
 static readonly string[] Mics={"Mute microphone","Unmute microphone","Mute mic","Unmute mic","Отключить микрофон","Включить микрофон","Выключить микрофон","Включить звук микрофона","Отключить звук микрофона","Приглушить микрофон","Выкл. микрофон","Вкл. микрофон"};
 static readonly HashSet<string> StartSet=new HashSet<string>(Starts,StringComparer.Ordinal),EndSet=new HashSet<string>(Ends,StringComparer.Ordinal),MicSet=new HashSet<string>(Mics,StringComparer.Ordinal);
 static bool Rendered(AutomationElement e,Rect window){
  if(e.Current.IsOffscreen)return false;
  Rect r=e.Current.BoundingRectangle;
  if(r.IsEmpty||window.IsEmpty||Double.IsNaN(r.Width)||Double.IsNaN(r.Height)||Double.IsInfinity(r.Width)||Double.IsInfinity(r.Height)||r.Width<8||r.Height<8||r.Width>2000||r.Height>2000)return false;
  return window.Contains(new Point(r.X+r.Width/2,r.Y+r.Height/2));
 }
 internal static OfficialCallDecision.State Probe(){
  int candidates=0,verified=0,visibleWindows=0,visibleStarts=0,activePairs=0,hiddenWindows=0;bool uncertain=false;
  try{
   var ids=new List<int>();
   foreach(var p in Process.GetProcessesByName("ChatGPT"))using(p){
    candidates++;
    try{if(OfficialCallDecision.VerifiedPath(p.MainModule.FileName,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))){ids.Add(p.Id);verified++;}else if(p.MainWindowHandle!=IntPtr.Zero)uncertain=true;}
    catch{uncertain=true;}
   }
   if(candidates==0)return OfficialCallDecision.State.Absent;
   if(verified==0)return OfficialCallDecision.State.Unknown;
   var conditions=new List<Condition>();
   foreach(string s in Starts)conditions.Add(new PropertyCondition(AutomationElement.NameProperty,s));
   foreach(string s in Ends)conditions.Add(new PropertyCondition(AutomationElement.NameProperty,s));
   foreach(string s in Mics)conditions.Add(new PropertyCondition(AutomationElement.NameProperty,s));
   var knownButtons=new AndCondition(new OrCondition(conditions.ToArray()),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button));
   var root=AutomationElement.RootElement;
   foreach(int id in ids){
    var windows=root.FindAll(TreeScope.Children,new PropertyCondition(AutomationElement.ProcessIdProperty,id));
    if(windows.Count>16){uncertain=true;continue;}
    foreach(AutomationElement window in windows){
     bool shown=!window.Current.IsOffscreen;Rect frame=window.Current.BoundingRectangle;
     if(shown&&!frame.IsEmpty&&frame.Width>0&&frame.Height>0&&!Double.IsInfinity(frame.Width)&&!Double.IsInfinity(frame.Height))visibleWindows++;else hiddenWindows++;
     var buttons=window.FindAll(TreeScope.Descendants,knownButtons);
     if(buttons.Count>32){uncertain=true;continue;}
     int end=0,mic=0,start=0;bool possibleCall=false;
     foreach(AutomationElement button in buttons){
      // Name is read only after the exact Name + Button condition matched.
      string name=button.Current.Name;
      bool visible=shown&&Rendered(button,frame);
      if(EndSet.Contains(name)){possibleCall=true;if(visible)end++;}
      if(MicSet.Contains(name)){possibleCall=true;if(visible)mic++;}
      if(StartSet.Contains(name)&&visible&&button.Current.IsEnabled)start++;
     }
     if(end==1&&mic==1)activePairs++;
     else if(possibleCall)uncertain=true;
     visibleStarts+=start;
    }
   }
  }catch{uncertain=true;}
  return OfficialCallDecision.Classify(candidates,verified,visibleWindows,visibleStarts,activePairs,hiddenWindows,uncertain);
 }
 internal static int Helper(){try{Console.Out.WriteLine(Probe().ToString());Console.Out.Flush();return 0;}catch{return 2;}}
}
