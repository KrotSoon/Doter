using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Collections.Generic;
using System.Web.Script.Serialization;

// Optional account limit lookup. Only the installed, signature-verified official CLI
// may run; no PATH search, downloaded executables, account login, model or thread calls.
internal static class UsageRefresh {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct TrustFile {
  public uint size; [MarshalAs(UnmanagedType.LPWStr)] public string path; public IntPtr file,knownSubject;
 }
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct TrustData {
  public uint size;public IntPtr policy,sip;public uint ui,revocation,choice;public IntPtr info;public uint stateAction;public IntPtr stateData;[MarshalAs(UnmanagedType.LPWStr)]public string url;public uint flags,uiContext;
 }
 [DllImport("wintrust.dll",ExactSpelling=true,CharSet=CharSet.Unicode)] static extern int WinVerifyTrust(IntPtr hwnd,[MarshalAs(UnmanagedType.LPStruct)]Guid action,ref TrustData data);
 static bool IsOfficial(string path){
  IntPtr ptr=IntPtr.Zero;
  try{
   if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
   var file=new TrustFile{size=(uint)Marshal.SizeOf(typeof(TrustFile)),path=path};ptr=Marshal.AllocHGlobal(Marshal.SizeOf(typeof(TrustFile)));Marshal.StructureToPtr(file,ptr,false);
   // No trust UI or network retrieval. Windows validates the signed file digest and chain.
   var trust=new TrustData{size=(uint)Marshal.SizeOf(typeof(TrustData)),ui=2,choice=1,info=ptr,flags=0x1010};
   if(WinVerifyTrust(new IntPtr(-1),new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE"),ref trust)!=0)return false;
   using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path))){return String.Equals(cert.GetNameInfo(X509NameType.SimpleName,false),"OpenAI OpCo, LLC",StringComparison.Ordinal);}
  }catch{return false;}finally{if(ptr!=IntPtr.Zero){Marshal.DestroyStructure(ptr,typeof(TrustFile));Marshal.FreeHGlobal(ptr);}}
 }
 static string OfficialCli(){
  try{
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"OpenAI","Codex","bin");if(!Directory.Exists(root))return null;
   var candidates=new List<string>();string direct=Path.Combine(root,"codex.exe");if(File.Exists(direct))candidates.Add(direct);
   foreach(string dir in Directory.GetDirectories(root)){if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)continue;string path=Path.Combine(dir,"codex.exe");if(File.Exists(path))candidates.Add(path);}
   foreach(string path in candidates.OrderByDescending(File.GetLastWriteTimeUtc))if(IsOfficial(path))return path;
  }catch{}return null;
 }
 static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=1024*1024};
 static Dictionary<string,object> Dict(object v){return v as Dictionary<string,object>;}
 static object Get(Dictionary<string,object> d,string key){object result;return d!=null&&d.TryGetValue(key,out result)?result:null;}
 static void Send(Process p,object data){p.StandardInput.WriteLine(Json.Serialize(data));p.StandardInput.Flush();}
 static Dictionary<string,object> Response(Process p,int id){
  var deadline=DateTime.UtcNow.AddSeconds(15);
  while(DateTime.UtcNow<deadline){var pending=p.StandardOutput.ReadLineAsync();var remaining=deadline-DateTime.UtcNow;if(remaining<=TimeSpan.Zero||!pending.Wait(remaining))return null;string line=pending.Result;if(line==null||line.Length>1024*1024)return null;
   Dictionary<string,object> data;try{data=Dict(Json.DeserializeObject(line));}catch{continue;}
   object responseId=Get(data,"id");if(!(responseId is int)||(int)responseId!=id)continue;return Get(data,"error")!=null?null:Dict(Get(data,"result"));
  }return null;
 }
 static Dictionary<string,object> Window(Dictionary<string,object> limits,int duration){
  foreach(string key in new[]{"primary","secondary"}){var node=Dict(Get(limits,key));object minutes=Get(node,"windowDurationMins"),used=Get(node,"usedPercent");if(!(minutes is int)||(int)minutes!=duration||!(used is int||used is decimal||used is double||used is long))continue;
   double pct=Convert.ToDouble(used,System.Globalization.CultureInfo.InvariantCulture);if(Double.IsNaN(pct)||Double.IsInfinity(pct)||pct<0||pct>100)continue;
   string reset=null;object raw=Get(node,"resetsAt");if(raw is int||raw is long||raw is decimal||raw is double){try{reset=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddSeconds(Convert.ToDouble(raw,System.Globalization.CultureInfo.InvariantCulture)).ToString("o");}catch{}}
   return new Dictionary<string,object>{{"remainingPercent",100-pct},{"resetAtUtc",reset}};
  }return new Dictionary<string,object>{{"remainingPercent",null},{"resetAtUtc",null}};
 }
 public static bool Run(){
  if(!PortableConfig.Usage)return false;string exe=OfficialCli();if(exe==null)return false;
  Process p=null;string temp=null;
  try {
   var start=new ProcessStartInfo(exe,"app-server --listen stdio://"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=PortableConfig.Data,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
   p=Process.Start(start);if(p==null)return false;p.ErrorDataReceived+=(s,e)=>{};p.BeginErrorReadLine();
   Send(p,new{id=0,method="initialize",@params=new{clientInfo=new{name="doter_local_usage",title="Doter usage display",version="1.0"},capabilities=new{explicitGatewayOauth=true,optOutNotificationMethods=new[]{"thread/started","account/rateLimits/updated"}}}});
   if(Response(p,0)==null)return false;Send(p,new{method="initialized",@params=new Dictionary<string,object>()});
   Send(p,new{id=1,method="account/rateLimits/read",@params=new{excludeResetCreditDetails=true}});
   var result=Response(p,1);if(result==null)return false;
   var limits=Dict(Get(Dict(Get(result,"rateLimitsByLimitId")),"codex"))??Dict(Get(result,"rateLimits"));if(limits==null)return false;
   var five=Window(limits,300);var weekly=Window(limits,10080);if(Get(five,"remainingPercent")==null&&Get(weekly,"remainingPercent")==null)return false;
   if(!PortableConfig.Usage)return false;
   string path=Path.Combine(PortableConfig.Data,"usage.json");temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   File.WriteAllText(temp,Json.Serialize(new{updatedUtc=DateTime.UtcNow.ToString("o"),source="Codex app-server account/rateLimits/read",fiveHour=five,weekly=weekly}),new UTF8Encoding(false));
   if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);temp=null;return true;
  }catch{return false;}finally{
   if(p!=null){try{p.StandardInput.Close();if(!p.WaitForExit(2000)){p.Kill();p.WaitForExit(2000);}}catch{}p.Dispose();}
   if(temp!=null)try{File.Delete(temp);}catch{}
  }
 }
}
