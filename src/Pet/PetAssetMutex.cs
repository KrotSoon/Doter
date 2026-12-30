using System;
using System.IO;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

// Per user AND normalized data directory; synthetic tests never acquire the
// installed profile's lock. The global namespace also serializes logon sessions.
internal sealed class PetAssetMutex:IDisposable {
 readonly Mutex mutex;
 PetAssetMutex(Mutex m){mutex=m;}
 internal static PetAssetMutex TryAcquire(string data,int timeout){
  string sid;using(var identity=WindowsIdentity.GetCurrent())sid=identity.User.Value;
  string path=Path.GetFullPath(data).TrimEnd(Path.DirectorySeparatorChar).ToUpperInvariant();
  string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-","");
  var mutex=new Mutex(false,@"Global\DoterPetAssetsV1-"+sid+"-"+hash);
  try{
   bool ok;try{ok=mutex.WaitOne(timeout);}catch(AbandonedMutexException){ok=true;}
   if(ok)return new PetAssetMutex(mutex);
  }catch{mutex.Dispose();throw;}
  mutex.Dispose();return null;
 }
 internal static PetAssetMutex Acquire(string data){
  var lease=TryAcquire(data,8000);if(lease==null)throw new IOException("Pet assets are busy");return lease;
 }
 public void Dispose(){try{mutex.ReleaseMutex();}finally{mutex.Dispose();}}
}
