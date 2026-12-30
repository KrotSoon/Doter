using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

// A deliberately narrow adapter for visible Discord Desktop keybind settings.
// Unsupported accessibility trees fail closed; no private DOM, config or credentials.
internal sealed class DiscordSetupUia : DiscordSetup.IDriver {
 static readonly string[] Settings={"User Settings","Настройки пользователя"};
 static readonly string[] SystemMenu={"System","Система"};
 static readonly string[] Keybinds={"Custom Keybinds","Keybinds","Пользовательские горячие клавиши","Горячие клавиши"};
 static readonly string[] Heading={"Custom Keybinds","Keybinds","Пользовательские горячие клавиши"};
 static readonly string[] Add={"Add a Keybind","Add Keybind","Добавить горячие клавиши"};
 static readonly string[] ActionLabel={"Keybind Action","Action","Действие горячих клавиш"};
 static readonly string[] KeyLabel={"Keybind","Hotkey","Горячие клавиши"};
 static readonly string[] EmptyAction={"Unassigned","Не назначено"};
 static readonly string[] PushAction={"Push to Mute","Обратная рация"};
 static readonly string[] SetKey={"Record Keybind","Set Keybind","Записать сочетание","Установить горячие клавиши"};
 static readonly string[] ChangeKey={"Edit Keybind","Change Keybind","Изменить горячие клавиши"};
 static readonly string[] CaptureHint={"Press a key","Press a keybind","Press any key","Нажмите клавиши","Нажмите сочетание"};
 static readonly string[] Capturing={"Stop Recording","Stop recording keybind","Recording Keybind","Recording keybind","Recording…","Recording...","Остановить запись","Прекратить запись","Запись горячих клавиш","Запись…","Запись..."};
 static readonly string[] CloseSettings={"Close Settings","Close settings","Close User Settings","Закрыть настройки","Закрыть настройки пользователя"};
 static readonly string[] EmptyPage={"No keybinds","No keybinds yet","Нет горячих клавиш","Нет пользовательских горячих клавиш"};
 static readonly string[] Search={"Search","Поиск"};
 static readonly string[] Names={"Discord","DiscordPTB","DiscordCanary","DiscordDevelopment"};
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd,int cmd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 readonly Stopwatch clock=Stopwatch.StartNew();
 IntPtr window;uint pid;readonly CancellationToken cancellation;
 DiscordSetupUia(CancellationToken cancellation){this.cancellation=cancellation;}
 bool Active(){return !cancellation.IsCancellationRequested&&clock.ElapsedMilliseconds<18000;}
 bool Live(){uint owner;return Active()&&window!=IntPtr.Zero&&GetForegroundWindow()==window&&GetWindowThreadProcessId(window,out owner)!=0&&owner==pid;}
 bool FindDiscord(){
  var choices=new Dictionary<IntPtr,uint>();int session;
  using(var self=Process.GetCurrentProcess())session=self.SessionId;
  string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  foreach(string name in Names)foreach(var p in Process.GetProcessesByName(name)){
   using(p){try{
    if(p.SessionId!=session||p.MainWindowHandle==IntPtr.Zero||
       !DiscordHold.IsDiscordInstall(p.ProcessName,p.MainModule.FileName,local))continue;
    IntPtr h=p.MainWindowHandle;
    if(!IsWindowVisible(h)&&!IsIconic(h))continue;
    choices[h]=(uint)p.Id;
   }catch{}}
  }
  if(choices.Count!=1)return false;
  window=choices.Single().Key;pid=choices.Single().Value;
  if(IsIconic(window))ShowWindow(window,9);
  SetForegroundWindow(window); // ordinary activation; no focus stealing workarounds
  return Wait(()=>Live(),1200);
 }
 static bool Matches(string value,string[] names){return names.Contains((value??"").Trim(),StringComparer.Ordinal);}
 static string Name(AutomationElement e){return e.Current.Name??"";}
 static bool Present(AutomationElement e){return e!=null&&!e.Current.IsOffscreen;}
 static bool Enabled(AutomationElement e){return Present(e)&&e.Current.IsEnabled;}
 static string Id(AutomationElement e){return String.Join(".",e.GetRuntimeId().Select(x=>x.ToString(System.Globalization.CultureInfo.InvariantCulture)));}
 static AutomationElement Parent(AutomationElement e){return TreeWalker.ControlViewWalker.GetParent(e);}
 static bool Inside(AutomationElement child,AutomationElement root){
  for(int n=0;child!=null&&n<20;n++,child=Parent(child))if(Automation.Compare(child,root))return true;
  return false;
 }
 static Condition NameCondition(string[] names){return new OrCondition(names.Select(s=>(Condition)new PropertyCondition(AutomationElement.NameProperty,s)).ToArray());}
 static List<AutomationElement> Named(AutomationElement root,string[] names){
  if(root==null)return new List<AutomationElement>();
  Condition cond=names.Length==1?(Condition)new PropertyCondition(AutomationElement.NameProperty,names[0]):NameCondition(names);
  return root.FindAll(TreeScope.Descendants,cond).Cast<AutomationElement>().ToList();
 }
 static bool ClickableKind(AutomationElement e){
  var kind=e.Current.ControlType;return kind==ControlType.Button||kind==ControlType.Hyperlink||kind==ControlType.ListItem||kind==ControlType.MenuItem||kind==ControlType.TabItem||kind==ControlType.ComboBox;
 }
 static AutomationElement One(AutomationElement root,string[] names,bool clickable){
  var items=Named(root,names).Where(e=>Present(e)&&(!clickable||ClickableKind(e))).ToList();
  return items.Count==1?items[0]:null;
 }
 AutomationElement Root(){return Live()?AutomationElement.FromHandle(window):null;}
 bool Invoke(AutomationElement e){
  if(!Live()||!Enabled(e)||!ClickableKind(e))return false;
  object pattern;
  if(e.TryGetCurrentPattern(InvokePattern.Pattern,out pattern)){if(!Live())return false;((InvokePattern)pattern).Invoke();return true;}
  if(e.TryGetCurrentPattern(SelectionItemPattern.Pattern,out pattern)){if(!Live())return false;((SelectionItemPattern)pattern).Select();return true;}
  if(e.TryGetCurrentPattern(ExpandCollapsePattern.Pattern,out pattern)){if(!Live())return false;((ExpandCollapsePattern)pattern).Expand();return true;}
  return false;
 }
 bool Wait(Func<bool> test,int ms){
  long until=clock.ElapsedMilliseconds+ms;
  while(clock.ElapsedMilliseconds<until&&Active()){
   try{if(test())return true;}catch(ElementNotAvailableException){}
   Thread.Sleep(35);
  }
  return false;
 }
 AutomationElement SettingsScope(){
  var root=Root();if(root==null)return null;
  var search=Named(root,Search).Where(x=>Present(x)&&x.Current.ControlType==ControlType.Edit).ToList();
  var close=One(root,CloseSettings,true);
  if(search.Count!=1||close==null)return null;
  for(var p=Parent(search[0]);p!=null&&!Automation.Compare(p,root);p=Parent(p)){
   if(Inside(close,p)){if(Named(p,Settings).Any(x=>Present(x)&&ClickableKind(x)))return null;return p;}
  }
  return null;
 }
 AutomationElement Page(){
  var root=SettingsScope();if(root==null)return null;
  var add=One(root,Add,true);if(add==null)return null;
  // Anchor the scope to the visible heading and the unique Add button, not to the app/chat.
  var headings=Named(root,Heading).Where(x=>Present(x)&&x.Current.ControlType==ControlType.Text).ToList();
  if(headings.Count!=1)return null;
  var stop=Parent(add);
  for(int i=0;stop!=null&&i<10;i++,stop=Parent(stop)){
   if(Automation.Compare(stop,root))break;
   if(Inside(headings[0],stop)&&Named(stop,Add).Count(x=>ClickableKind(x))==1)return stop;
  }
  return null;
 }
 public bool OpenKeybinds(){
  if(!FindDiscord())return false;
  if(Page()!=null)return true;
  var root=Root();if(root==null)return false;
  if(SettingsScope()==null){
   if(!Invoke(One(root,Settings,true)))return false;
   if(!Wait(()=>SettingsScope()!=null,2500))return false;
  }
  if(Page()!=null)return true;
  root=SettingsScope();if(root==null)return false;
  var link=One(root,Keybinds,true);
  if(link==null){
   if(!Invoke(One(root,SystemMenu,true)))return false;
   if(!Wait(()=>SettingsScope()!=null&&One(SettingsScope(),Keybinds,true)!=null,1800))return false;
   link=One(SettingsScope(),Keybinds,true);
  }
  return Invoke(link)&&Wait(()=>Page()!=null,2500);
 }
 sealed class NativeRow {
  internal DiscordSetup.Row Model;
  internal AutomationElement Container, Action, Record;
 }
 static string Value(AutomationElement e){
  object p;if(e.TryGetCurrentPattern(ValuePattern.Pattern,out p))return ((ValuePattern)p).Current.Value??"";
  object sel;if(e.TryGetCurrentPattern(SelectionPattern.Pattern,out sel)){
   var selected=((SelectionPattern)sel).Current.GetSelection();if(selected.Length==1)return Name(selected[0]);
  }
  return Name(e);
 }
 static AutomationElement ActionControl(AutomationElement row){
  var combos=row.FindAll(TreeScope.Descendants,new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ComboBox)).Cast<AutomationElement>().ToList();
  if(combos.Count==1)return combos[0];
  if(combos.Count>1)return null;
  var dropdowns=Named(row,EmptyAction.Concat(PushAction).Concat(ActionLabel).ToArray()).Where(ClickableKind).ToList();
  return dropdowns.Count==1?dropdowns[0]:null;
 }
 static string ActionValue(AutomationElement combo){
  string value=Value(combo).Trim();
  if(!String.IsNullOrEmpty(value)&&!Matches(value,ActionLabel))return value;
  var items=Named(combo,EmptyAction.Concat(PushAction).ToArray()).Where(Present).ToList();
  return items.Count==1?Name(items[0]).Trim():null;
 }
 static bool ReadEnabled(AutomationElement row,AutomationElement record,out bool enabled){
  enabled=false;var candidates=new List<TogglePattern>();
  var buttons=row.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button))).Cast<AutomationElement>();
  foreach(var b in buttons){object p;if(!Automation.Compare(b,record)&&b.TryGetCurrentPattern(TogglePattern.Pattern,out p))candidates.Add((TogglePattern)p);}
  if(candidates.Count!=1)return false;
  var state=candidates[0].Current.ToggleState;if(state==ToggleState.Indeterminate)return false;
  enabled=state==ToggleState.On;return true;
 }
 static string[] RecordNames(){return SetKey.Concat(ChangeKey).Concat(Capturing).ToArray();}
 static AutomationElement KeyZone(AutomationElement record,AutomationElement row){
  var p=Parent(record);
  for(int i=0;p!=null&&i<8;i++,p=Parent(p)){
   if(Automation.Compare(p,row))return null;
   if(Named(p,KeyLabel).Count==1&&Named(p,RecordNames()).Count(ClickableKind)==1)return p;
  }
  return null;
 }
 // Only inspect the recognized key cell of this settings row. Unknown key
 // presentation makes the inventory incomplete, so no mutation can start.
 static bool ParseKeys(AutomationElement zone,AutomationElement record,bool empty,out string signature,out int exact,out int[] functionKeys){
  signature="";exact=0;functionKeys=new int[0];
  if(zone==null)return false;
  var labels=zone.FindAll(TreeScope.Descendants,new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Text),new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit))).Cast<AutomationElement>();
  var tokens=new List<string>();
  foreach(var label in labels){
   string name=Value(label).Trim();
   if(String.IsNullOrEmpty(name)||Matches(name,KeyLabel)||Matches(name,RecordNames())||Matches(name,CaptureHint))continue;
   // Typical keyboard tokens (including common localized modifier names).
   string[] pieces=Regex.Split(name.ToUpperInvariant(),@"[\s+]+").Where(x=>x.Length!=0).ToArray();
   if(pieces.Length==0||pieces.Any(x=>!Regex.IsMatch(x,@"\A(?:[A-ZА-Я0-9]|F(?:[1-9]|1[0-9]|2[0-4])|CTRL|CONTROL|ALT|SHIFT|WIN|META|CMD|SPACE|ENTER|ESC|ESCAPE|TAB|BACKSPACE|DELETE|INSERT|HOME|END|PAGEUP|PAGEDOWN|UP|DOWN|LEFT|RIGHT|MOUSE[1-9]|NUM[0-9]|NUMPAD[0-9]|ПРОБЕЛ)\z")))return false;
   foreach(string s in pieces)if(!tokens.Contains(s))tokens.Add(s);
  }
  if(empty&&tokens.Count!=0||!empty&&tokens.Count==0)return false;
  signature=String.Join("+",tokens);
  var used=new List<int>();foreach(var t in tokens){int n;if(t.StartsWith("F",StringComparison.Ordinal)&&int.TryParse(t.Substring(1),out n)&&n>=13&&n<=24)used.Add((int)Keys.F13+n-13);}
  functionKeys=used.ToArray();if(tokens.Count==1&&functionKeys.Length==1)exact=functionKeys[0];return true;
 }
 List<NativeRow> Snapshot(){
  var page=Page();if(page==null||!Live())return null;
  var records=Named(page,RecordNames()).Where(ClickableKind).ToList();
  if(records.Count>100)return null;
  if(records.Count==0&&Named(page,EmptyPage).Count(Present)!=1)return null;
  // Every visible/accessible row must have exactly one recognizable recorder and action label.
  if(Named(page,ActionLabel).Count!=records.Count)return null;
  var result=new List<NativeRow>();
  foreach(var button in records){
   var node=Parent(button);AutomationElement action=null;
   for(int i=0;node!=null&&i<9&&!Automation.Compare(node,page);i++,node=Parent(node)){
    if(Named(node,ActionLabel).Count==1&&Named(node,RecordNames()).Count(ClickableKind)==1){
     action=ActionControl(node);if(action!=null)break;
    }
   }
   if(action==null||node==null)return null;
   string actionValue=ActionValue(action);if(String.IsNullOrEmpty(actionValue))return null;
   bool capture=Matches(Name(button),Capturing),empty=Matches(Name(button),SetKey)||capture;
   bool enabled;string sig;int exact;int[] used;
   if(!ReadEnabled(node,button,out enabled)||!ParseKeys(KeyZone(button,node),button,empty,out sig,out exact,out used))return null;
   var model=new DiscordSetup.Row{Id=Id(node),ActionSignature=actionValue,KeySignature=sig,Action=Matches(actionValue,EmptyAction)?DiscordSetup.ActionKind.Unassigned:Matches(actionValue,PushAction)?DiscordSetup.ActionKind.PushToMute:DiscordSetup.ActionKind.Other,Empty=empty,Enabled=enabled,Capture=capture,ExactKey=exact,UsedFunctionKeys=used};
   if(result.Any(r=>r.Model.Id==model.Id))return null;
   result.Add(new NativeRow{Model=model,Container=node,Action=action,Record=button});
  }
  return result;
 }
 NativeRow GetRow(string id){var rows=Snapshot();return rows==null?null:rows.SingleOrDefault(r=>r.Model.Id==id);}
 public List<DiscordSetup.Row> ReadRows(){var rows=Snapshot();return rows==null?null:rows.Select(x=>x.Model).ToList();}
 public bool AddRow(){var rows=Snapshot();if(rows==null||!Invoke(One(Page(),Add,true)))return false;return Wait(()=>{var after=Snapshot();return after!=null&&after.Count==rows.Count+1;},2000);}
 public bool SelectPushToMute(string id){
  var row=GetRow(id);
  if(row==null||!row.Model.Empty||row.Model.Action!=DiscordSetup.ActionKind.Unassigned||!row.Model.Enabled||!Invoke(row.Action))return false;
  Func<AutomationElement> option=()=>{
   if(!Live()||Page()==null)return null;
   // Only the chosen dropdown's own accessibility subtree is authorized to
   // provide its option. Detached or unassociated popups are unsupported.
   var choices=Named(row.Action,PushAction).Where(x=>Present(x)&&(x.Current.ControlType==ControlType.ListItem||x.Current.ControlType==ControlType.MenuItem)).ToList();
   return choices.Count==1?choices[0]:null;
  };
  if(!Wait(()=>option()!=null,1000)||!Invoke(option()))return false;
  return Wait(()=>{var r=GetRow(id);return r!=null&&r.Model.Action==DiscordSetup.ActionKind.PushToMute&&r.Model.Empty;},1500);
 }
 bool PositiveCapture(string id,int key,List<NativeRow> before){
  if(!Live())return false;var snapshot=Snapshot();
  if(snapshot==null||snapshot.Count!=before.Count||snapshot.Any(x=>x.Model.Id!=id&&x.Model.UsedFunctionKeys.Contains(key)))return false;
  foreach(var older in before.Where(x=>x.Model.Id!=id)){
   if(snapshot.Count(x=>x.Model.Id==older.Model.Id&&x.Model.Fingerprint()==older.Model.Fingerprint())!=1)return false;
  }
  var row=snapshot.SingleOrDefault(r=>r.Model.Id==id);
  if(row==null||!row.Model.Capture||row.Model.Action!=DiscordSetup.ActionKind.PushToMute||!row.Model.Enabled)return false;
  var focused=AutomationElement.FocusedElement;
  var zone=KeyZone(row.Record,row.Container);return focused!=null&&zone!=null&&Inside(focused,zone)&&Live();
 }
 public bool RecordAndPress(string id,int key){
  var before=Snapshot();if(before==null||before.Any(x=>x.Model.UsedFunctionKeys.Contains(key)))return false;
  var row=before.SingleOrDefault(x=>x.Model.Id==id);if(row==null||row.Model.Action!=DiscordSetup.ActionKind.PushToMute||!row.Model.Empty||!row.Model.Enabled||row.Model.Capture)return false;
  long began=clock.ElapsedMilliseconds;
  if(!Invoke(row.Record)||!Wait(()=>PositiveCapture(id,key,before),1000))return false;
  var result=DiscordHold.PulseForVerifiedRecorder(key,()=>PositiveCapture(id,key,before),()=>clock.ElapsedMilliseconds-began);
  if(result!=DiscordHold.BindResult.Sent)return false;
  return Wait(()=>{var after=GetRow(id);return after!=null&&!after.Model.Capture&&!after.Model.Empty&&after.Model.ExactKey==key;},1800);
 }
 public bool CloseKeybinds(){
  if(Page()==null||!Live())return false;
  var close=One(Root(),CloseSettings,true);
  return close!=null&&Invoke(close)&&Wait(()=>{
   if(!Live())return false;
   var root=Root();return root!=null&&SettingsScope()==null&&!Named(root,CloseSettings).Any(Present)&&One(root,Settings,true)!=null;
  },1000);
 }
 internal static int Helper(string[] args){
  int wanted,oldTrigger,newTrigger,reuse;
  if(args.Length!=5||!int.TryParse(args[1],out wanted)||!DiscordHold.Allowed(wanted)||
    !int.TryParse(args[2],out oldTrigger)||!int.TryParse(args[3],out newTrigger)||
    !int.TryParse(args[4],out reuse)||(reuse!=0&&reuse!=1)||!Console.IsInputRedirected||!Console.IsOutputRedirected)return 2;
  try{
   var input=new StreamReader(Console.OpenStandardInput());if(input.ReadLine()!="SETUP")return 2;
   var cts=new CancellationTokenSource();
   // EOF or explicit CANCEL means no further UI action. Parent also enforces a process deadline.
   input.ReadLineAsync().ContinueWith(t=>{try{cts.Cancel();}catch{}});
   var driver=new DiscordSetupUia(cts.Token);DiscordSetup.Outcome result=null;
   var thread=new Thread(()=>result=DiscordSetup.Run(driver,wanted,oldTrigger,newTrigger,reuse==1,driver.Active));
   thread.SetApartmentState(ApartmentState.MTA);thread.IsBackground=true;thread.Start();
   if(!thread.Join(19000)||result==null)result=new DiscordSetup.Outcome(DiscordSetup.Stage.Interrupted,0,true);
   Console.Out.WriteLine((int)result.Status+" "+result.Key+" "+(result.Changed?1:0));Console.Out.Flush();return 0;
  }catch{return 3;}
 }
}
