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

    // Language is chosen before any installation writes. The selected value is used by
    // both this installer and the separately installed Core setup.
    static string Language="en";
    static string L(string english,string russian){return Language=="ru"?russian:english;}
    sealed class SetupFailure:IOException {public SetupFailure(string message):base(message){}}
    static string LanguagePath(string dest){return SafeChild(dest,"Data/language.txt");}
    static string ReadLanguage(string dest){
        try{string path=LanguagePath(dest);CheckPath(dest,path);if(!File.Exists(path))return null;
            if(new FileInfo(path).Length>16)return null;string text=File.ReadAllText(path,Encoding.UTF8).Trim();return text=="ru"||text=="en"?text:null;
        }catch{return null;}
    }
    static void SaveLanguage(string dest,string choice){
        if(choice!="ru"&&choice!="en")throw new SetupFailure(L("Invalid language selection.","Недопустимый выбор языка."));
        string path=LanguagePath(dest);CheckPath(dest,path);if(ReadLanguage(dest)==choice)return;
        var data=Path.GetDirectoryName(path);Directory.CreateDirectory(data);CheckPath(dest,path);
        string temp=SafeChild(dest,"Data/language."+Guid.NewGuid().ToString("N")+".tmp");
        try{using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                byte[] bytes=new UTF8Encoding(false).GetBytes(choice);file.Write(bytes,0,bytes.Length);file.Flush(true);
            }
            CheckPath(dest,path);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    static string ChooseLanguage(){
        string saved=ReadLanguage(InstallRoot);
        string initial=saved??(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="ru"?"ru":"en");
        using(var form=new Form{Text="Doter — Язык / Language",StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(405,210),BackColor=Color.FromArgb(34,34,34),ForeColor=Color.White,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Font}){
            var title=new Label{Text="Язык установки / Setup language",Location=new Point(24,18),Size=new Size(360,31),Font=new Font("Segoe UI",15,FontStyle.Bold)};
            var hint=new Label{Text="Выберите язык / Select your language",Location=new Point(24,55),Size=new Size(355,23),ForeColor=Color.Silver};
            var ru=new RadioButton{Text="Русский",Location=new Point(26,86),Size=new Size(330,25),Checked=initial=="ru"};
            var en=new RadioButton{Text="English",Location=new Point(26,117),Size=new Size(330,25),Checked=initial=="en"};
            var cancel=new Button{Text="Отмена / Cancel",Location=new Point(24,163),Size=new Size(155,32),FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel};
            var next=new Button{Text="Продолжить / Continue",Location=new Point(192,163),Size=new Size(190,32),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(56,88,122),DialogResult=DialogResult.OK};
            form.Controls.AddRange(new Control[]{title,hint,ru,en,cancel,next});form.AcceptButton=next;form.CancelButton=cancel;
            return form.ShowDialog()==DialogResult.OK?(ru.Checked?"ru":"en"):null;
        }
    }
    static string ExplainError(Exception error){
        // Expected validation errors are fully localized. Unexpected system errors may
        // use the OS language or contain private paths; show a localized summary and code.
        if(error is SetupFailure)return error.Message;
        return L("The operation could not be completed. Error code: ","Не удалось завершить операцию. Код ошибки: ")+"0x"+error.HResult.ToString("X8")+".";
    }
    static string SafeChild(string root,string relative) {
        if (String.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative) || relative.IndexOf(':')>=0) throw new SetupFailure(L("Unsafe payload path.","Недопустимый путь к файлу установки."));
        var p=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        var prefix=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!p.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))throw new SetupFailure(L("Payload path escapes install directory.","Путь к файлу выходит за пределы каталога установки."));
        return p;
    }
    static void CheckPath(string root,string p) {
        var current=p;
        string basePath=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        while(true){
            if(File.Exists(current)||Directory.Exists(current)){
                if((File.GetAttributes(current)&FileAttributes.ReparsePoint)!=0)throw new SetupFailure(L("Refusing to install through a reparse point.","Установка через символическую ссылку или точку повторного анализа запрещена."));
            }
            if(String.Equals(current,basePath,StringComparison.OrdinalIgnoreCase))break;
            current=Path.GetDirectoryName(current);
            if(current==null||!current.StartsWith(basePath,StringComparison.OrdinalIgnoreCase))throw new SetupFailure(L("Invalid install destination.","Недопустимый каталог установки."));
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
        if(Running(native)||Running(pet))throw new SetupFailure(L("Close Doter and its pet before updating, then try again. Your login and settings will be kept.","Перед обновлением закройте Дотера и его питомца, затем повторите попытку. Вход в аккаунт и настройки сохранятся."));
        string stage=Path.Combine(parent,".DoterSetup-"+Guid.NewGuid().ToString("N"));
        string payload=Path.Combine(stage,"payload");string backup=Path.Combine(stage,"backup");
        Directory.CreateDirectory(payload);
        var paths=new List<string>();var replaced=new List<string>();var created=new List<string>();
        bool successful=false,rollbackFailed=false;
        try{
            using(var embedded=Assembly.GetExecutingAssembly().GetManifestResourceStream("DoterPayload.zip")){
                if(embedded==null)throw new SetupFailure(L("Installer payload is missing.","В установщике отсутствуют файлы приложения."));
                using(var archive=new ZipArchive(embedded,ZipArchiveMode.Read,false)){
                    var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
                    foreach(var entry in archive.Entries){
                        if(String.IsNullOrEmpty(entry.Name))continue;
                        total+=entry.Length;if(total>100*1024*1024)throw new SetupFailure(L("Payload is unexpectedly large.","Размер файлов установки превышает допустимый предел."));
                        string rel=entry.FullName.Replace('\\','/');
                        if(rel.StartsWith("Data/",StringComparison.OrdinalIgnoreCase)||!names.Add(rel))throw new SetupFailure(L("Invalid or duplicate payload file.","Недопустимый или повторяющийся файл установки."));
                        string p=SafeChild(payload,rel);Directory.CreateDirectory(Path.GetDirectoryName(p));
                        using(var source=entry.Open())using(var target=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.None))source.CopyTo(target);
                        paths.Add(rel);
                    }
                }
            }
            if(!paths.Contains("DoterLauncher.exe")||!paths.Contains("Native/DoterNative.exe")||!paths.Contains("Native/Pet/DoterPet.exe"))
                throw new SetupFailure(L("Installer payload is incomplete.","В установщике не хватает обязательных файлов приложения."));
            string manifest=SafeChild(payload,"payload.sha256");
            if(!File.Exists(manifest))throw new SetupFailure(L("Missing payload manifest.","Отсутствует список контрольных сумм файлов."));
            var expected=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(string line in File.ReadAllLines(manifest)){
                if(line.Length<67||line.Substring(64,2)!="  ")throw new SetupFailure(L("Invalid manifest entry.","Недопустимая запись в списке контрольных сумм."));
                var hash=line.Substring(0,64);var rel=line.Substring(66);
                if(expected.ContainsKey(rel)||!String.Equals(Hash(SafeChild(payload,rel)),hash,StringComparison.OrdinalIgnoreCase))throw new SetupFailure(L("Payload integrity check failed.","Не удалось проверить целостность файлов установки."));
                expected.Add(rel,hash);
            }
            foreach(string path in paths)if(!String.Equals(path,"payload.sha256",StringComparison.OrdinalIgnoreCase)&&!expected.ContainsKey(path))throw new SetupFailure(L("Unlisted payload file.","Обнаружен файл, отсутствующий в списке установки."));
            if(expected.Count!=paths.Count-1)throw new SetupFailure(L("Mismatch in payload manifest.","Список контрольных сумм не соответствует файлам установки."));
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
                if(!String.Equals(Hash(source),Hash(target),StringComparison.Ordinal))throw new SetupFailure(L("Copy verification failed.","Не удалось проверить целостность скопированного файла."));
            }
            successful=true;
        }catch{
            foreach(var rel in replaced)try{File.Copy(SafeChild(backup,rel),SafeChild(dest,rel),true);}catch{rollbackFailed=true;}
            foreach(var rel in created)try{File.Delete(SafeChild(dest,rel));}catch{rollbackFailed=true;}
            if(rollbackFailed)throw new SetupFailure(L("Installation was interrupted; the recovery files were preserved at ","Установка прервана. Файлы восстановления сохранены здесь: ")+stage+".");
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
            link.Description=L("Compact desktop companion for your own ChatGPT Dot","Компактный помощник для вашего ChatGPT Dot");link.Save();
        }catch{}
    }
    static int SelfTest(){
        string temp=Path.GetFullPath(Path.GetTempPath());
        string test=Path.Combine(temp,"DoterSetup-selftest-"+Guid.NewGuid().ToString("N"));
        string dest=Path.Combine(test,"DoterPortable");
        try{
            Directory.CreateDirectory(test);Language="ru";Install(dest,false);SaveLanguage(dest,"ru");if(ReadLanguage(dest)!="ru")return 5;
            string data=SafeChild(dest,"Data");Directory.CreateDirectory(data);
            string marker=Path.Combine(data,"synthetic-test.txt");File.WriteAllText(marker,"synthetic data must survive");
            Language="en";Install(dest,false);if(ReadLanguage(dest)!="ru")return 6;SaveLanguage(dest,"en");if(ReadLanguage(dest)!="en")return 7;
            bool rejected=false;try{SaveLanguage(dest,"invalid");}catch(SetupFailure){rejected=true;}if(!rejected||ReadLanguage(dest)!="en")return 8;
            return File.Exists(marker)&&File.ReadAllText(marker)=="synthetic data must survive"&&File.Exists(SafeChild(dest,"DoterLauncher.exe"))?0:3;
        }catch{return 4;}
        finally{try{if(Path.GetFullPath(test).StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(test).StartsWith("DoterSetup-selftest-",StringComparison.Ordinal)&&Directory.Exists(test))Directory.Delete(test,true);}catch{}}
    }
    [STAThread] static int Main(string[] args){
        if(args.Length==1&&args[0]=="--selftest")return SelfTest();
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        string chosen=ChooseLanguage();if(chosen==null)return 0;Language=chosen;
        var window=new Form{Text=L("Doter Setup","Установка Дотера"),StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(500,315),BackColor=Color.FromArgb(34,34,34),ForeColor=Color.White,Font=new Font("Segoe UI",10),AutoScaleMode=AutoScaleMode.Font};
        var title=new Label{Text="Doter",Font=new Font("Segoe UI",22,FontStyle.Bold),Location=new Point(24,18),AutoSize=true};
        var info=new Label{Text=L("Independent companion for your own ChatGPT Dot.\r\nInstalls for this Windows user only. Your existing ChatGPT account and other applications will not be modified.","Самостоятельное приложение для вашего ChatGPT Dot.\r\nУстанавливается только для текущего пользователя Windows. Ваш аккаунт ChatGPT и другие приложения не будут изменены."),Location=new Point(26,65),Size=new Size(448,85)};
        var loc=new Label{Text=InstallRoot.Replace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"%LOCALAPPDATA%"),Location=new Point(26,153),Size=new Size(448,25),ForeColor=Color.Silver};
        var status=new Label{Text=L("No administrator access required.","Права администратора не требуются."),Location=new Point(26,184),Size=new Size(448,67),ForeColor=Color.Silver};
        var close=new Button{Text=L("Cancel","Отмена"),Location=new Point(242,264),Size=new Size(110,34),FlatStyle=FlatStyle.Flat};
        var install=new Button{Text=L("Install","Установить"),Location=new Point(362,264),Size=new Size(112,34),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(56,88,122)};
        close.Click+=(s,e)=>window.Close();
        bool busy=false,done=false,languageSaved=false;
        window.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
        install.Click+=async(s,e)=>{
            if(done){try{
                    if(!languageSaved){SaveLanguage(InstallRoot,chosen);languageSaved=true;}
                    Process.Start(new ProcessStartInfo(Path.Combine(InstallRoot,@"Native\DoterNative.exe"),"--setup"){UseShellExecute=true,WorkingDirectory=Path.Combine(InstallRoot,"Native")});window.Close();
                }catch(Exception x){MessageBox.Show(window,ExplainError(x),L("Doter Setup","Установка Дотера"),MessageBoxButtons.OK,MessageBoxIcon.Error);}return;}
            busy=true;install.Enabled=false;close.Enabled=false;status.Text=L("Installing and verifying files…","Установка и проверка файлов…");
            try{
                await Task.Run(()=>Install(InstallRoot,true));done=true;
                install.Text=L("Set up","Настроить");close.Text=L("Close","Закрыть");
                try{SaveLanguage(InstallRoot,chosen);languageSaved=true;status.Text=L("Installed. Set up your own Dot to continue.","Установка завершена. Настройте своего Dot, чтобы продолжить.");}
                catch(Exception x){status.Text=L("Installed, but the language preference could not be saved. Set up retries saving it.","Приложение установлено, но не удалось сохранить язык. Нажмите «Настроить», чтобы повторить сохранение.");MessageBox.Show(window,ExplainError(x),L("Doter Setup","Установка Дотера"),MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            }catch(Exception x){status.Text=L("Installation not completed.","Установка не завершена.");MessageBox.Show(window,ExplainError(x),L("Doter Setup","Установка Дотера"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
            finally{busy=false;install.Enabled=true;close.Enabled=true;}
        };
        window.Controls.AddRange(new Control[]{title,info,loc,status,close,install});Application.Run(window);return 0;
    }
}
