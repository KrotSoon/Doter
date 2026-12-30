using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

// Google LevelDB native C API, pinned 1.23 + Snappy. The app always opens an
// existing, offline database, and can get only the three specific storage keys.
internal sealed class DiscordLevelDb : DiscordOfflineRecord.IStore {
 const string Library="DoterLevelDb.dll";
 static IntPtr module;
 static bool nativeVerified;
 static readonly object importLock=new object();
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr LoadLibraryEx(string name,IntPtr file,uint flags);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern uint GetModuleFileName(IntPtr h,StringBuilder name,int size);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_options_create();
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_options_destroy(IntPtr options);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_options_set_create_if_missing(IntPtr options,byte yes);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_options_set_paranoid_checks(IntPtr options,byte yes);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_open(IntPtr options,byte[] filename,ref IntPtr error);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_close(IntPtr database);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_readoptions_create();
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_readoptions_destroy(IntPtr options);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_readoptions_set_verify_checksums(IntPtr options,byte yes);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_readoptions_set_fill_cache(IntPtr options,byte yes);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_get(IntPtr database,IntPtr options,byte[] key,UIntPtr keyLength,out UIntPtr valueLen,ref IntPtr error);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_free(IntPtr memory);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_writeoptions_create();
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_writeoptions_set_sync(IntPtr options,byte yes);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_writeoptions_destroy(IntPtr options);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr leveldb_writebatch_create();
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_writebatch_destroy(IntPtr batch);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_writebatch_put(IntPtr batch,byte[] key,UIntPtr keylen,byte[] value,UIntPtr vallen);
 [DllImport(Library,CallingConvention=CallingConvention.Cdecl)]static extern void leveldb_write(IntPtr database,IntPtr options,IntPtr batch,ref IntPtr error);
 static UIntPtr Len(byte[] b){return new UIntPtr((uint)b.Length);}
 static void ThrowIfError(IntPtr error){
  if(error!=IntPtr.Zero){leveldb_free(error);throw new IOException("LevelDB operation refused.");}
 }
 internal static bool LoadNative(){
  lock(importLock){
   if(module!=IntPtr.Zero)return nativeVerified;
   string path=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Library));
   if(!File.Exists(path)||(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return false;
   module=LoadLibraryEx(path,IntPtr.Zero,0x00000100u|0x00000800u);
   if(module==IntPtr.Zero)return false;
   var file=new StringBuilder(2048);
   nativeVerified=GetModuleFileName(module,file,file.Capacity)>0&&String.Equals(file.ToString(),path,StringComparison.OrdinalIgnoreCase);return nativeVerified;
  }
 }
 IntPtr db,read,write;
 DiscordLevelDb(){}
 // The pinned Windows Env uses CreateFileA. Do not truncate or reinterpret paths
 // from non-ASCII Windows profiles, and reject reparse-point components.
 internal static bool ValidDirectory(string path){
  try{
   string full=Path.GetFullPath(path);
   if(full.Length>200||full.Any(c=>c<32||c>126)||!String.Equals(full,path,StringComparison.OrdinalIgnoreCase)||!Directory.Exists(full))return false;
   for(var part=new DirectoryInfo(full);part!=null;part=part.Parent)if((part.Attributes&FileAttributes.ReparsePoint)!=0)return false;
   string current=Path.Combine(full,"CURRENT");
   if(!File.Exists(current)||(File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0||new FileInfo(current).Length>128)return false;
   string manifest=File.ReadAllText(current,Encoding.ASCII).Trim();
   if(!System.Text.RegularExpressions.Regex.IsMatch(manifest,@"\AMANIFEST-\d+\z"))return false;
   string man=Path.Combine(full,manifest);
   if(!File.Exists(man)||(File.GetAttributes(man)&FileAttributes.ReparsePoint)!=0)return false;
   // Refuse redirected LevelDB files. File names/attributes only; no unrelated values.
   foreach(string file in Directory.GetFiles(full))if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
   return true;
  }catch{return false;}
 }
 internal static DiscordLevelDb OpenExisting(string path){
  if(!ValidDirectory(path)||!LoadNative())return null;
  var store=new DiscordLevelDb();IntPtr opt=IntPtr.Zero;
  try{
   opt=leveldb_options_create();leveldb_options_set_create_if_missing(opt,0);leveldb_options_set_paranoid_checks(opt,1);
   IntPtr error=IntPtr.Zero;
   // Encoding.ASCII is confined to the validated filesystem path; key bytes below
   // use explicit lengths including the embedded NUL by design.
   store.db=leveldb_open(opt,Encoding.ASCII.GetBytes(path+"\0"),ref error);ThrowIfError(error);
   if(store.db==IntPtr.Zero)throw new IOException("LevelDB lock/open refused.");
   store.read=leveldb_readoptions_create();leveldb_readoptions_set_verify_checksums(store.read,1);leveldb_readoptions_set_fill_cache(store.read,0);
   store.write=leveldb_writeoptions_create();leveldb_writeoptions_set_sync(store.write,1);return store;
  }catch{store.Dispose();return null;}finally{if(opt!=IntPtr.Zero)leveldb_options_destroy(opt);}
 }
 byte[] Read(byte[] key,int limit){
  if(db==IntPtr.Zero)throw new ObjectDisposedException("LevelDB");
  IntPtr error=IntPtr.Zero;UIntPtr length;IntPtr p=leveldb_get(db,read,key,Len(key),out length,ref error);
  try{
   ThrowIfError(error);if(p==IntPtr.Zero)return null;
   ulong n=length.ToUInt64();if(n>(ulong)limit)throw new IOException("Unsupported record size.");
   byte[] result=new byte[(int)n];if(n>0)Marshal.Copy(p,result,0,result.Length);return result;
  }finally{if(p!=IntPtr.Zero)leveldb_free(p);}
 }
 public byte[] GetVersion(){return Read(DiscordOfflineRecord.Version,16);}
 public byte[] GetKeybinds(){return Read(DiscordOfflineRecord.Keybinds,1048576);}
 public byte[] GetMetadata(){return Read(DiscordOfflineRecord.Metadata,65536);}
 public bool WritePair(byte[] keybinds,byte[] meta){
  if(db==IntPtr.Zero||keybinds==null||keybinds.Length<2||keybinds.Length>1048576||meta==null||meta.Length==0||meta.Length>65536)return false;
  IntPtr batch=leveldb_writebatch_create();
  try{
   leveldb_writebatch_put(batch,DiscordOfflineRecord.Keybinds,Len(DiscordOfflineRecord.Keybinds),keybinds,Len(keybinds));
   leveldb_writebatch_put(batch,DiscordOfflineRecord.Metadata,Len(DiscordOfflineRecord.Metadata),meta,Len(meta));
   IntPtr error=IntPtr.Zero;leveldb_write(db,write,batch,ref error);
   if(error!=IntPtr.Zero){leveldb_free(error);return false;}return true;
  }finally{if(batch!=IntPtr.Zero)leveldb_writebatch_destroy(batch);}
 }
 public void Dispose(){
  if(read!=IntPtr.Zero){leveldb_readoptions_destroy(read);read=IntPtr.Zero;}
  if(write!=IntPtr.Zero){leveldb_writeoptions_destroy(write);write=IntPtr.Zero;}
  if(db!=IntPtr.Zero){leveldb_close(db);db=IntPtr.Zero;}
 }
}
