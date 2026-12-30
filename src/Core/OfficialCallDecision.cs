// Independent of UI Automation for synthetic state/consent tests.
internal static class OfficialCallDecision {
 internal enum State { Absent, Idle, Active, Unknown }
 internal enum Action { Start, Block, Confirm }
 internal static State Classify(int candidates,int verified,int visibleWindows,int visibleStarts,int activePairs,int hiddenWindows,bool uncertain){
  if(activePairs>0)return State.Active;
  if(candidates==0)return uncertain?State.Unknown:State.Absent;
  if(verified<=0||uncertain||hiddenWindows>0)return State.Unknown;
  return visibleWindows==1&&visibleStarts==1?State.Idle:State.Unknown;
 }
 internal static bool VerifiedPath(string path,string programFiles){
  try{
   string root=System.IO.Path.Combine(programFiles,"WindowsApps")+System.IO.Path.DirectorySeparatorChar;
   string full=System.IO.Path.GetFullPath(path);
   if(!full.StartsWith(root,System.StringComparison.OrdinalIgnoreCase))return false;
   string[] parts=full.Substring(root.Length).Split(System.IO.Path.DirectorySeparatorChar);
   return parts.Length==3&&System.Text.RegularExpressions.Regex.IsMatch(parts[0],@"^OpenAI\.(Codex|ChatGPT)_[A-Za-z0-9._-]+__2p2nqsd0c76g0$",System.Text.RegularExpressions.RegexOptions.IgnoreCase)&&
    System.String.Equals(parts[1],"app",System.StringComparison.OrdinalIgnoreCase)&&System.String.Equals(parts[2],"ChatGPT.exe",System.StringComparison.OrdinalIgnoreCase);
  }catch{return false;}
 }
 internal static bool SameContext(long before,long after,string uri,string current){return before==after&&!System.String.IsNullOrEmpty(uri)&&System.String.Equals(uri,current,System.StringComparison.Ordinal);}
 internal static Action Decide(State state,bool explicitOverride){
  if(state==State.Active)return Action.Block;
  if(state==State.Unknown&&!explicitOverride)return Action.Confirm;
  return Action.Start;
 }
}
