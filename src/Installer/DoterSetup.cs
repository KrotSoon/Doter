using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

internal static class Setup {
    const string Product = "Doter";
    static string InstallRoot { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DoterPortable"); } }
    static string SafeChild(string root,string relative) {
        if (String.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':')>=0) throw new InvalidDataException("Unsafe payload path.");
        var p=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        var prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Payload path escapes install directory.");
        return p;
    }
    static void CheckPath(string root,string p) {
        var current=p;
        string basePath=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        while(true){
            if(File.Exists(current)||Directory.Exists(current)){
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new IOException("Refusing to install through a reparse point.");
            }
            if(String.Equals(current,basePath,StringComparison.OrdinalIgnoreCase))break;
            current=Path.GetDirectoryName(current);
            if(current==null||!current.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))throw new IOException("Invalid install destination.");
        }
    }
    static bool Running(string exe) {
        foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))using(p){
            try{if(String.Equals(p.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return true;}
            catch(System.ComponentModel.Win32Exception){}
            catch(InvalidOperationException){}
        }
        return false;
    }
    static string Hash(string path) {
        using(var stream=File.OpenRead(path))using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    static void CleanStage(string dir,string parent) {
        var p=Path.GetFullPath(dir);string prefix=Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(p).StartsWith(".DoterSetup-",StringComparison.Ordinal)&&Directory.Exists(p))
            Directory.Delete(p,true);
    }
    static void Install(string dest,bool createShortcut) {
        var parent=Path.GetDirectoryName(dest);Directory.CreateDirectory(parent);
        CheckPath(dest,dest);
        var native=Path.Combine(dest,@"Native\DoterNative.exe");var pet=Path.Combine(dest,@"Native\Pet\DoterPet.exe");
        if(Running(native)||Running(pet))throw new IOException("Close Doter and its pet before updating, then try again. Your login and settings will be kept.");
        string stage=Path.Combine(parent,".DoterSetup-"+Guid.NewGuid().ToString("N"));
        string payload=Path.Combine(stage,"payload");string backup=Path.Combine(stage,"backup");
        Directory.CreateDirectory(payload);
        var paths=new List<string>();var replaced=new List<string>();var created=new List<string>();
        bool successful=false,rollbackFailed=false;
        try{
            using(var embedded=Assembly.GetExecutingAssembly().GetManifestResourceStream("DoterPayload.zip")){
                if(embedded==null)throw new InvalidDataException("Installer payload is missing.");
                using(var archive=new ZipArchive(embedded,ZipArchiveMode.Read,false)){
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
                    foreach(var entry in archive.Entries){
                        if(String.IsNullOrEmpty(entry.Name))continue;
                        total+=entry.Length;if(total>100*1024*1024)throw new InvalidDataException("Payload is unexpectedly large.");
                        string rel=entry.FullName.Replace('\\','/');
                        if(rel.StartsWith("Data/",StringComparison.OrdinalIgnoreCase)||!names.Add(rel))throw new InvalidDataException("Invalid or duplicate payload file.");
                        string p=SafeChild(payload,rel);Directory.CreateDirectory(Path.GetDirectoryName(p));
                        using(var source=entry.Open())using(var target=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None))source.CopyTo(target);
                        paths.Add(rel);
                    }
                }
            }
            if(!paths.Contains("DoterLauncher.exe")||!paths.Contains("Native/DoterNative.exe")||!paths.Contains("Native/Pet/DoterPet.exe"))
                throw new InvalidDataException("Installer payload is incomplete.");
            string manifest=SafeChild(payload,"payload.sha256");
            if(!File.Exists(manifest))throw new InvalidDataException("Missing payload manifest.");
            var expected=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in File.ReadAllLines(manifest)){
                if(line.Length<67||line.Substring(64,2)!="  ")throw new InvalidDataException("Invalid manifest entry.");
                var hash=line.Substring(0,64);var rel=line.Substring(66);
                if(expected.ContainsKey(rel)||!String.Equals(Hash(SafeChild(payload,rel)),hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Payload integrity check failed.");
                expected.Add(rel,hash);
            }
            foreach(string path in paths)if(!String.Equals(path,"payload.sha256",StringComparison.OrdinalIgnoreCase)&&!expected.ContainsKey(path))throw new InvalidDataException("Unlisted payload file.");
            if(expected.Count!=paths.Count-1)throw new InvalidDataException("Mismatch in payload manifest.");
            // Update only payload files. No directory copy, no user Data or browser-profile changes.
            Directory.CreateDirectory(dest);
            foreach(var rel in paths){
                string source=SafeChild(payload,rel),target=SafeChild(dest,rel);CheckPath(dest,target);
                Directory.CreateDirectory(Path.GetDirectoryName(target));CheckPath(dest,target);
                if(File.Exists(target)){
                    string old=SafeChild(backup,rel);Directory.CreateDirectory(Path.GetDirectoryName(old));File.Copy(target,old,false);
                    replaced.Add(rel);
                } else created.Add(rel);
                File.Copy(source,target,true);
                if(!String.Equals(Hash(source),Hash(target),StringComparison.Ordinal))throw new IOException("Copy verification failed.");
            }
            successful=true;
        }catch{
            foreach(var rel in replaced)try{File.Copy(SafeChild(backup,rel),SafeChild(dest,rel),true);}catch{rollbackFailed=true;}
            foreach(var rel in created)try{File.Delete(SafeChild(dest,rel));}catch{rollbackFailed=true;}
            if(rollbackFailed)throw new IOException("Installation was interrupted; the recovery files were preserved at "+stage+".");
            throw;
        }finally{
            if(successful||!rollbackFailed)try{CleanStage(stage,parent);}catch{}
        }
        if(createShortcut)CreateShortcut();
    }
    static void CreateShortcut(){
        // The link is per-user. No startup or system-wide entries.
        var menu=Environment.GetFolderPath(Environment.SpecialFolder.Programs);
        if(String.IsNullOrWhiteSpace(menu))return;
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link=shell.CreateShortcut(Path.Combine(menu,"Doter.lnk"));
            link.TargetPath=Path.Combine(InstallRoot,"DoterLauncher.exe");link.WorkingDirectory=InstallRoot;
            link.Description="Compact desktop companion for your own ChatGPT Dot";link.Save();
        }catch{}
    }
    static int SelfTest(){
        string temp=Path.GetFullPath(Path.GetTempPath());
        string test=Path.Combine(temp,"DoterSetup-selftest-"+Guid.NewGuid().ToString("N"));
        string dest=Path.Combine(test,"DoterPortable");
        try{
            Directory.CreateDirectory(test);Install(dest,false);
            string data=SafeChild(dest,"Data");Directory.CreateDirectory(data);
            string marker=Path.Combine(data,"synthetic-test.txt");File.WriteAllText(marker,"synthetic data must survive");
            Install(dest,false);
            return File.Exists(marker)&&File.ReadAllText(marker)=="synthetic data must survive"&&File.Exists(SafeChild(dest,"DoterLauncher.exe"))?0:3;
        }catch{return 4;}
        finally{try{if(Path.GetFullPath(test).StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(test).StartsWith("DoterSetup-selftest-",StringComparison.Ordinal)&&Directory.Exists(test))Directory.Delete(test,true);}catch{}}
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--selftest")return SelfTest();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var window=new Form{Text="Doter Setup",StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(470,285),BackColor=Color.FromArgb(34,34,34),ForeColor=Color.White,Font=new Font("Segoe UI",10)};
        var title=new Label{Text="Doter",Font=new Font("Segoe UI",22,FontStyle.Bold),Location=new Point(24,18),AutoSize=true};
        var info=new Label{Text="Independent companion for your own ChatGPT Dot.\r\nInstalls for this Windows user only. Your existing ChatGPT account and other applications will not be modified.",Location=new Point(26,65),Size=new Size(420,84)};
        var loc=new Label{Text=InstallRoot.Replace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"%LOCALAPPDATA%"),Location=new Point(26,153),Size=new Size(420,25),ForeColor=Color.Silver};
        var status=new Label{Text="No administrator access required.",Location=new Point(26,184),Size=new Size(420,24),ForeColor=Color.Silver};
        var close=new Button{Text="Cancel",Location=new Point(252,232),Size=new Size(86,34),FlatStyle=FlatStyle.Flat};
        var install=new Button{Text="Install",Location=new Point(348,232),Size=new Size(96,34),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(56,88,122)};
        close.Click+=(s,e)=>window.Close();
        bool busy=false,done=false;
        window.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        install.Click+=async(s,e)=>{
            if(done){try{Process.Start(new ProcessStartInfo(Path.Combine(InstallRoot,@"Native\DoterNative.exe"),"--setup"){UseShellExecute=true,WorkingDirectory=Path.Combine(InstallRoot,"Native")});window.Close();}catch(Exception x){MessageBox.Show(x.Message,Product,MessageBoxButtons.OK,MessageBoxIcon.Error);}return;}
            busy=true;install.Enabled=false;close.Enabled=false;status.Text="Installing and verifying files…";
            try{await Task.Run(()=>Install(InstallRoot,true));done=true;status.Text="Installed. Set up your own Dot to continue.";install.Text="Set up";close.Text="Close";}
            catch(Exception x){status.Text="Installation not completed.";MessageBox.Show(x.Message,Product,MessageBoxButtons.OK,MessageBoxIcon.Error);}
            finally{busy=false;install.Enabled=true;close.Enabled=true;}
        };
        window.Controls.AddRange(new Control[]{title,info,loc,status,close,install});Application.Run(window);return 0;
    }
}
