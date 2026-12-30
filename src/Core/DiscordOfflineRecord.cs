using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

// Chromium Local Storage v1, from dom_storage_database_leveldb.cc,
// local_storage_database.proto and StorageAreaImpl byte accounting.
// Only exact keys may be requested; no iterator, profile export or account reads.
internal static class DiscordOfflineRecord {
 internal static readonly byte[] Version=Encoding.ASCII.GetBytes("VERSION");
 internal static readonly byte[] Metadata=Encoding.ASCII.GetBytes("META:https://discord.com");
 internal static readonly byte[] Keybinds=Encoding.ASCII.GetBytes("_https://discord.com\0\u0001keybinds");
 internal enum Status { AlreadyConfigured, Planned, NeedsKnownRow, UnknownSchema, Conflict, UnsupportedStorage, BackupFailed, WriteFailed, Verified, RollbackFailed }
 internal sealed class Change {
  internal Status Status;internal int Key;internal string Shortcut;internal byte[] Before,After,BeforeMeta,AfterMeta;
  internal Change(Status status){Status=status;}
 }
 sealed class Field {internal string Name;internal int Start,End;}
 static void Ws(string s,ref int p){while(p<s.Length&&Char.IsWhiteSpace(s[p]))p++;}
 // JSON values are also checked by JavaScriptSerializer below. The span scanner
 // prevents reserializing any unknown field or unrelated row and detects duplicate
 // object keys before editing. Depth/size are bounded.
 static string StringToken(string s,ref int p){
  if(p>=s.Length||s[p]!='"')throw new FormatException();int start=p++;
  while(p<s.Length){char c=s[p++];if(c=='"')return new JavaScriptSerializer().Deserialize<string>(s.Substring(start,p-start));if(c=='\\'){if(p>=s.Length)throw new FormatException();p++;}}
  throw new FormatException();
 }
 static void Value(string s,ref int p,int depth){
  if(depth>40)throw new FormatException();Ws(s,ref p);if(p>=s.Length)throw new FormatException();
  char c=s[p];if(c=='"'){StringToken(s,ref p);return;}
  if(c=='{'){ObjectFields(s,ref p,depth+1);return;}
  if(c=='['){p++;Ws(s,ref p);if(p<s.Length&&s[p]==']'){p++;return;}while(true){Value(s,ref p,depth+1);Ws(s,ref p);if(p>=s.Length)throw new FormatException();if(s[p++]==']')return;if(s[p-1]!=',')throw new FormatException();}}
  int start=p;while(p<s.Length&&",]}".IndexOf(s[p])<0&&!Char.IsWhiteSpace(s[p]))p++;if(p==start)throw new FormatException();
 }
 static Dictionary<string,Field> ObjectFields(string s,ref int p,int depth){
  if(depth>40)throw new FormatException();Ws(s,ref p);if(p>=s.Length||s[p++]!='{')throw new FormatException();
  var fields=new Dictionary<string,Field>(StringComparer.Ordinal);Ws(s,ref p);if(p<s.Length&&s[p]=='}'){p++;return fields;}
  while(true){
   Ws(s,ref p);string key=StringToken(s,ref p);if(fields.ContainsKey(key))throw new FormatException();
   Ws(s,ref p);if(p>=s.Length||s[p++]!=':')throw new FormatException();Ws(s,ref p);int start=p;Value(s,ref p,depth+1);
   fields.Add(key,new Field{Name=key,Start=start,End=p});
   Ws(s,ref p);if(p>=s.Length)throw new FormatException();char next=s[p++];if(next=='}')return fields;if(next!=',')throw new FormatException();
  }
 }
 static Dictionary<string,Field> ParseAt(string s,int position){return ObjectFields(s,ref position,0);}
 static Encoding EncodingFor(byte marker){
  if(marker==1)return Encoding.GetEncoding(28591,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback);
  if(marker==0)return new UnicodeEncoding(false,false,true);
  throw new FormatException();
 }
 static bool IntVal(object value,out int val){val=0;if(value is int){val=(int)value;return true;}return false;}
 static int FunctionKey(int code){return code>=124&&code<=135?code:0;}
 static bool SupportedKey(int key,int current,int next){return key>=124&&key<=135&&key!=current&&key!=next;}
 sealed class Candidate {internal int Key;internal bool Enabled;internal string Id,Shortcut;}
 internal sealed class Template{internal int Key;internal string Shortcut;internal bool AllowCanonicalAllocation;}
 // The neutral synthetic tuple was observed in the installed stable Discord
 // 1.0.9275 after a real Doter F13 press. Do not extrapolate to other versions
 // or F-keys and never derive a physical hardware identifier.
 internal static Template VerifiedVersionTemplate(string folder,string fileVersion,string productVersion){
  return folder=="app-1.0.9275"&&fileVersion=="1.0.9275"&&productVersion=="1.0.9275"
   ?new Template{Key=124,Shortcut="[[0,124,\"0:0\"]]",AllowCanonicalAllocation=true}:null;
 }
 static bool SameTuple(string actual,Template expected){
  if(expected==null)return true;
  try{
   var json=new JavaScriptSerializer();var a=(object[])((object[])json.DeserializeObject(actual))[0];
   var b=(object[])((object[])json.DeserializeObject(expected.Shortcut))[0];
   return a.Length==3&&b.Length==3&&a.Zip(b,(x,y)=>Object.Equals(x,y)).All(x=>x);
  }catch{return false;}
 }
 internal static bool ValidTemplate(Template template,int oldTrigger,int newTrigger){
  if(template==null||!SupportedKey(template.Key,oldTrigger,newTrigger)||String.IsNullOrEmpty(template.Shortcut)||template.Shortcut.Length>512)return false;
  try{var chords=new JavaScriptSerializer().DeserializeObject(template.Shortcut) as object[];if(chords==null||chords.Length!=1)return false;
   var tuple=chords[0] as object[];int device,key; if(tuple==null||tuple.Length!=3||!IntVal(tuple[0],out device)||!IntVal(tuple[1],out key)||(device!=0&&device!=2)||key!=template.Key)return false;
   object id=tuple[2];return id is int||id is long||(id is string&&((string)id).Length<=128);
  }catch{return false;}
 }
 internal static Change Plan(byte[] version,byte[] oldMeta,byte[] oldValue,int wanted,int oldTrigger,int newTrigger,DateTime utcNow,Template calibration=null,bool reuseEmpty=false){
  if(version==null||version.Length!=1||version[0]!='1'||oldMeta==null||oldValue==null||oldValue.Length<2||oldValue.Length>1048576)return new Change(Status.UnsupportedStorage);
  try{
   // Validate supported Chromium metadata even if the operation will be a no-op.
   UpdateMetadata(oldMeta,0,utcNow,checked(oldValue.Length+9));
   var encoding=EncodingFor(oldValue[0]);string json=encoding.GetString(oldValue,1,oldValue.Length-1);
   int pos=0;var rootSpans=ObjectFields(json,ref pos,0);Ws(json,ref pos);if(pos!=json.Length)return new Change(Status.UnknownSchema);
   Field stateSpan;if(!rootSpans.TryGetValue("_state",out stateSpan))return new Change(Status.UnknownSchema);
   var serializer=new JavaScriptSerializer{MaxJsonLength=1048576,RecursionLimit=48};
   var root=serializer.DeserializeObject(json) as Dictionary<string,object>;object stateValue,schema;int revision;
   if(root==null||!root.TryGetValue("_version",out schema)||!IntVal(schema,out revision)||revision!=5)return new Change(Status.UnknownSchema);
   if(root==null||!root.TryGetValue("_state",out stateValue))return new Change(Status.UnknownSchema);
   var state=stateValue as Dictionary<string,object>;if(state==null||state.Count>500)return new Change(Status.UnknownSchema);
   var spans=ParseAt(json,stateSpan.Start);if(spans.Count!=state.Count)return new Change(Status.UnknownSchema);
   var used=new Dictionary<int,int>();var candidates=new List<Candidate>();var emptyRows=new List<string>();
   bool allocatorSafe=state.Count>0;int maxId=-1;
   foreach(var entry in state){
    var row=entry.Value as Dictionary<string,object>;object action,shortcut,enabled,id,managed,parameters;
    if(row==null||!row.TryGetValue("id",out id)||!(id is string)||!String.Equals((string)id,entry.Key,StringComparison.Ordinal)||!row.TryGetValue("managed",out managed)||!(managed is bool)||!row.TryGetValue("params",out parameters)||!(parameters is Dictionary<string,object>))return new Change(Status.UnknownSchema);
    if(row==null||!row.TryGetValue("action",out action)||!(action is string)||!row.TryGetValue("shortcut",out shortcut)||!(shortcut is object[]))return new Change(Status.UnknownSchema);
    var chords=(object[])shortcut;if(chords.Length>32)return new Change(Status.UnknownSchema);
    bool hasEnabled=row.TryGetValue("enabled",out enabled);
    if(hasEnabled&&!(enabled is bool))return new Change(Status.UnknownSchema);
    int parsedId;
    if(!hasEnabled||!Int32.TryParse(entry.Key,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out parsedId)||parsedId<0||parsedId.ToString(System.Globalization.CultureInfo.InvariantCulture)!=entry.Key||parsedId>=999||String.IsNullOrEmpty((string)action)||((string)action).Length>128)
     allocatorSafe=false;
    else if(parsedId>maxId)maxId=parsedId;
    int exact=0;
    foreach(var item in chords){
     var tuple=item as object[];int device,code;
     if(tuple==null||tuple.Length!=3||!IntVal(tuple[0],out device)||!IntVal(tuple[1],out code)||device<0||code<0)return new Change(Status.UnknownSchema);
     if(!(tuple[2] is int)&&!(tuple[2] is long)&&(!(tuple[2] is string)||((string)tuple[2]).Length>128))allocatorSafe=false;
     // Public reader evidence identifies Windows keyboard devices 0 and 2.
     // A reserved key code on an unknown device is conservatively a conflict.
     if(FunctionKey(code)!=0){
      int seen;used.TryGetValue(code,out seen);used[code]=seen+1;
      if(chords.Length==1&&(device==0||device==2))exact=code;
     }
    }
    if(!(bool)managed&&((Dictionary<string,object>)parameters).Count==0&&hasEnabled&&(bool)enabled&&(string)action=="UNASSIGNED"&&chords.Length==0&&row.Count==6&&System.Text.RegularExpressions.Regex.IsMatch(entry.Key,@"\A(?:0|[1-9][0-9]{0,2})\z")&&entry.Key!="999")emptyRows.Add(entry.Key);
    if((string)action=="PUSH_TO_MUTE"&&!(bool)managed&&((Dictionary<string,object>)parameters).Count==0&&exact!=0&&hasEnabled&&SupportedKey(exact,oldTrigger,newTrigger)){
     Field capture=ParseAt(json,spans[entry.Key].Start)["shortcut"];
     string raw=json.Substring(capture.Start,capture.End-capture.Start);
     if(ValidTemplate(new Template{Key=exact,Shortcut=raw},oldTrigger,newTrigger)&&SameTuple(raw,calibration))candidates.Add(new Candidate{Key=exact,Enabled=(bool)enabled,Id=entry.Key,Shortcut=raw});
    }
   }
   var safe=candidates.Where(x=>used[x.Key]==1).ToList();
   var chosen=safe.FirstOrDefault(x=>x.Key==wanted);
   if(chosen==null&&safe.Count==1)chosen=safe[0];
   if(chosen==null){
    if(safe.Count>1||candidates.Count>0)return new Change(Status.Conflict);
    // Reuse only one explicitly authorized, empty, unmanaged row and a tuple
    // observed previously from the same installation. Never allocate a new ID
    // or invent device metadata. The caller validates calibration provenance.
    if(!ValidTemplate(calibration,oldTrigger,newTrigger)||calibration.Key!=wanted)return new Change(Status.NeedsKnownRow);
    if(used.ContainsKey(calibration.Key))return new Change(Status.Conflict);
    string restored=json;
    if(reuseEmpty&&emptyRows.Count>1)return new Change(Status.Conflict);
    if(reuseEmpty&&emptyRows.Count==1){
     var emptyFields=ParseAt(json,spans[emptyRows[0]].Start);Field a=emptyFields["action"],k=emptyFields["shortcut"];
     foreach(var field in new[]{a,k}.OrderByDescending(x=>x.Start))restored=restored.Substring(0,field.Start)+(field.Name=="action"?"\"PUSH_TO_MUTE\"":calibration.Shortcut)+restored.Substring(field.End);
    }else{
     // Same-day public renderer archive 255e675480918a2f39662fb2639b841971d03456
     // KeybindsStore (schema five migrations) allocates numeric IDs and advances
     // P = Math.max(parseInt(row.id,10),P)+1 over JS integer-index ordered keys.
     // For a fully validated initialized canonical numeric map this is max+1.
     // Refuse empty/uninitialized stores: Discord may create managed defaults at startup.
     // Stay below the observed reserved managed-overlay virtual ID 1001.
     // Only the version-pinned neutral template permits fresh ID creation.
     if(!calibration.AllowCanonicalAllocation||!allocatorSafe||!SameTuple(calibration.Shortcut,new Template{Key=124,Shortcut="[[0,124,\"0:0\"]]"})||calibration.Key!=124)
      return new Change(Status.NeedsKnownRow);
     string id=checked(maxId+1).ToString(System.Globalization.CultureInfo.InvariantCulture);
     if(maxId>=999||spans.ContainsKey(id))return new Change(Status.Conflict);
     string row="\""+id+"\":{\"id\":\""+id+"\",\"enabled\":true,\"action\":\"PUSH_TO_MUTE\",\"shortcut\":"+calibration.Shortcut+",\"managed\":false,\"params\":{}}";
     int insert=stateSpan.End-1;
     restored=restored.Substring(0,insert)+(spans.Count>0?",":"")+row+restored.Substring(insert);
    }
    byte[] restoredBytes=new[]{oldValue[0]}.Concat(encoding.GetBytes(restored)).ToArray();
    byte[] restoredMeta=UpdateMetadata(oldMeta,(long)restoredBytes.Length-oldValue.Length,utcNow,checked(oldValue.Length+9));
    return new Change(Status.Planned){Key=calibration.Key,Shortcut=calibration.Shortcut,Before=oldValue,After=restoredBytes,BeforeMeta=oldMeta,AfterMeta=restoredMeta};
   }
   if(chosen.Enabled)return new Change(Status.AlreadyConfigured){Key=chosen.Key,Shortcut=chosen.Shortcut};
   var fields=ParseAt(json,spans[chosen.Id].Start);Field flag;
   if(!fields.TryGetValue("enabled",out flag)||json.Substring(flag.Start,flag.End-flag.Start)!="false")return new Change(Status.UnknownSchema);
   // Exact existing action and tuple; edit only its disabled flag.
   // Fresh allocation is separately version-gated to the neutral observed tuple.
   string changed=json.Substring(0,flag.Start)+"true"+json.Substring(flag.End);
   byte[] after=new[]{oldValue[0]}.Concat(encoding.GetBytes(changed)).ToArray();
   byte[] meta=UpdateMetadata(oldMeta,(long)after.Length-oldValue.Length,utcNow,checked(oldValue.Length+9));
   return new Change(Status.Planned){Key=chosen.Key,Shortcut=chosen.Shortcut,Before=oldValue,After=after,BeforeMeta=oldMeta,AfterMeta=meta};
  }catch{return new Change(Status.UnknownSchema);}
 }
 static ulong ReadVarint(byte[] bytes,ref int p){
  ulong value=0;for(int i=0;i<10;i++){if(p>=bytes.Length)throw new FormatException();byte b=bytes[p++];if(i==9&&(b&0xfe)!=0)throw new FormatException();value|=(ulong)(b&127)<<(7*i);if((b&128)==0)return value;}throw new FormatException();
 }
 static void WriteVarint(List<byte> outBytes,ulong value){while(value>=128){outBytes.Add((byte)((value&127)|128));value>>=7;}outBytes.Add((byte)value);}
 sealed class ProtoField {internal int Start,End,Number;internal ulong Value;}
 static byte[] UpdateMetadata(byte[] before,long delta,DateTime now,int minimumBytes){
  if(before==null||before.Length==0||before.Length>65536)throw new FormatException();
  int p=0;var fields=new List<ProtoField>();bool hasTime=false,hasSize=false;ulong size=0;
  while(p<before.Length){
   int start=p;ulong tag=ReadVarint(before,ref p);if((tag>>3)==0||(tag>>3)>536870911)throw new FormatException();
   int number=(int)(tag>>3),wire=(int)(tag&7);ulong value=0;
   if(wire==0)value=ReadVarint(before,ref p);
   else if(wire==1)p=checked(p+8);
   else if(wire==5)p=checked(p+4);
   else if(wire==2){ulong len=ReadVarint(before,ref p);if(len>(ulong)(before.Length-p))throw new FormatException();p+=checked((int)len);}
   else throw new FormatException();
   if(p>before.Length)throw new FormatException();
   if(number==1){if(wire!=0||hasTime||value>Int64.MaxValue)throw new FormatException();hasTime=true;}
   if(number==2){if(wire!=0||hasSize)throw new FormatException();hasSize=true;size=value;}
   fields.Add(new ProtoField{Number=number,Start=start,End=p,Value=value});
  }
  if(!hasTime||!hasSize||size<(ulong)minimumBytes)throw new FormatException();
  ulong next=delta>=0?checked(size+(ulong)delta):checked(size-(ulong)(-delta));
  if(delta>0&&next>10UL*1024*1024)throw new FormatException();
  ulong stamp=checked((ulong)(now.ToUniversalTime().ToFileTimeUtc()/10));
  var result=new List<byte>();foreach(var field in fields){
   if(field.Number==1||field.Number==2){WriteVarint(result,(ulong)(field.Number<<3));WriteVarint(result,field.Number==1?stamp:next);}
   else for(int i=field.Start;i<field.End;i++)result.Add(before[i]);
  }
  return result.ToArray();
 }
 internal static bool Equal(byte[] a,byte[] b){return a!=null&&b!=null&&a.SequenceEqual(b);}
 internal interface IStore : IDisposable {
  byte[] GetVersion();byte[] GetKeybinds();byte[] GetMetadata();
  bool WritePair(byte[] keybinds,byte[] meta);
 }
 internal static Status Apply(IStore locked,Change plan,Func<Change,bool> exactBackup){
  if(plan==null||plan.Status!=Status.Planned)return plan==null?Status.UnknownSchema:plan.Status;
  if(!Equal(locked.GetVersion(),new[]{(byte)'1'})||!Equal(locked.GetKeybinds(),plan.Before)||!Equal(locked.GetMetadata(),plan.BeforeMeta))return Status.Conflict;
  if(!exactBackup(plan))return Status.BackupFailed;
  if(!Equal(locked.GetVersion(),new[]{(byte)'1'})||!Equal(locked.GetKeybinds(),plan.Before)||!Equal(locked.GetMetadata(),plan.BeforeMeta))return Status.Conflict;
  bool written=false;try{written=locked.WritePair(plan.After,plan.AfterMeta);}catch{}
  byte[] data,meta;try{data=locked.GetKeybinds();meta=locked.GetMetadata();}catch{return Status.RollbackFailed;}
  bool isAfter=Equal(data,plan.After)&&Equal(meta,plan.AfterMeta);
  if(written&&isAfter)return Status.Verified;
  if(Equal(data,plan.Before)&&Equal(meta,plan.BeforeMeta))return Status.WriteFailed;
  // Roll back only our exact verified after-image while the same lock is held.
  // Never overwrite unknown bytes, including an independently updated origin.
  if(!isAfter)return Status.RollbackFailed;
  try{if(!locked.WritePair(plan.Before,plan.BeforeMeta)||!Equal(locked.GetKeybinds(),plan.Before)||!Equal(locked.GetMetadata(),plan.BeforeMeta))return Status.RollbackFailed;}catch{return Status.RollbackFailed;}
  return Status.WriteFailed;
 }
}
