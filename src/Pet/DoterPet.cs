using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
[assembly: System.Reflection.AssemblyTitle("Doter Portable Pet")]
class Pet:Form{
const string Key="Local\\DoterPortablePetV1", Host="Local\\DoterPortableV1";
static bool? russianUi;static string L(string en,string ru){if(!russianUi.HasValue)try{russianUi=File.ReadAllText(Path.Combine(Data,"language.txt")).Trim()=="ru";}catch{russianUi=false;}return russianUi.Value?ru:en;}
static string Native=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,".."));
static string Data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DoterPortable","Data"); static string Label(){try{string s=File.ReadAllText(Path.Combine(Data,"pet-label.txt")).Trim();if(s.Length>0&&s.Length<=36&&s.IndexOfAny(new[]{'\r','\n'})<0)return s;}catch{}return "Doter";} static readonly int[] Counts={6,8,8,4,5,8,6,6,6,8,8};
Bitmap[][] frames=new Bitmap[11][],mirrored=new Bitmap[11][];
System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
NotifyIcon tray; ContextMenuStrip trayMenu; EventWaitHandle showEvent,toggleEvent,reloadEvent; Icon ownedTrayIcon;
bool userHidden=false,overFullscreen=false,menu=false,drag=false,pressed=false,faceRight=true; string faceMonitor=null; static Point? startPosition; DateTime lastDragAt=DateTime.MinValue;
int tick,row,frame,lastPaint=-1,hover=-1,size=108,dragRow=1;
Point downScreen,lastScreen,dragOrigin; DateTime gestureUntil=DateTime.MinValue,lastMove=DateTime.MinValue;
DateTime hoverUntil=DateTime.MinValue; string status="idle";
Font font=new Font("Segoe UI",10f),small=new Font("Segoe UI",9f),tiny=new Font("Segoe UI",8f),heading=new Font("Segoe UI",12f,FontStyle.Bold);
const int CW=272,CH=310; bool settingsPage=false,quickBar=true; int opacityPct=100,speedPct=100,settingsDrag=-1; Point? menuOrigin; double animPhase=0; static Point? savedPosition; static string PrefsPath=Path.Combine(Data,"pet-appearance.ini");
static readonly Color Panel=Color.FromArgb(245,29,30,32),Edge=Color.FromArgb(175,77,79,82);
Rectangle petRect,barRect;
[StructLayout(LayoutKind.Sequential)]struct PT{public int x,y;public PT(int a,int b){x=a;y=b;}}
[StructLayout(LayoutKind.Sequential)]struct SZ{public int cx,cy;public SZ(int a,int b){cx=a;cy=b;}}
[StructLayout(LayoutKind.Sequential,Pack=1)]struct Blend{public byte op,flags,alpha,format;}
[StructLayout(LayoutKind.Sequential)]struct R{public int l,t,r,b;}
[StructLayout(LayoutKind.Sequential)]struct MI{public int size;public R m,w;public int flags;}
[StructLayout(LayoutKind.Sequential)]struct BI{public int size,width,height;public short planes,bpp;public int compression,sizeImage,xpels,ypels,used,important;}
[DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr h);
[DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern void SHChangeNotify(uint eventId,uint flags,string item,IntPtr other);
[DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
[DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
[DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
[DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
[DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref BI b,uint u,out IntPtr bits,IntPtr s,uint offset);
[DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
[DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr o);
[DllImport("user32.dll")]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dst,ref PT pos,ref SZ size,IntPtr src,ref PT srcpos,int key,ref Blend blend,int flags);
[DllImport("user32.dll")]static extern bool SetProcessDPIAware();
[DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")]static extern IntPtr MonitorFromWindow(IntPtr h,uint flags);
[DllImport("user32.dll")]static extern bool GetMonitorInfo(IntPtr mon,ref MI info);
[DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out R rect);
[DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int id,out R rect,int n);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,System.Text.StringBuilder text,int n);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr h,string name);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetProp(IntPtr h,string name,IntPtr data);
[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr RemoveProp(IntPtr h,string name);
[DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
[DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
delegate bool EnumWindowsProc(IntPtr h,IntPtr data);
[DllImport("user32.dll")]static extern bool EnumWindows(EnumWindowsProc callback,IntPtr data);
protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80000|0x80|0x08000000;return p;}}
protected override bool ShowWithoutActivation{get{return true;}}
Rectangle lastAnchor=Rectangle.Empty;DateTime lastAnchorWrite=DateTime.MinValue;
protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);SetProp(Handle,"DoterPortablePetWindow",new IntPtr(1));}
protected override void OnHandleDestroyed(EventArgs e){ReleaseSurface();RemoveProp(Handle,"DoterPortablePetWindow");base.OnHandleDestroyed(e);}
void UpdateAnchor(bool force=false){if(!IsHandleCreated)return;Rectangle r=new Rectangle(Left+petRect.X,Top+petRect.Y,petRect.Width,petRect.Height);if(r==lastAnchor||(!force&&DateTime.Now-lastAnchorWrite<TimeSpan.FromMilliseconds(35)))return;try{string p=Path.Combine(Data,"pet-anchor.json"),tmp=p+".tmp";File.WriteAllText(tmp,"{\"x\":"+r.X+",\"y\":"+r.Y+",\"w\":"+r.Width+",\"h\":"+r.Height+"}");if(File.Exists(p))File.Replace(tmp,p,null);else File.Move(tmp,p);lastAnchor=r;lastAnchorWrite=DateTime.Now;}catch{}}

Pet(EventWaitHandle signal,EventWaitHandle toggle,EventWaitHandle reload){
showEvent=signal;toggleEvent=toggle;reloadEvent=reload;Text="Дотер — питомец";FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;Size=new Size(CW,CH);
LoadFrames();ReadPrefs();SetPetRect();Rectangle a=Screen.PrimaryScreen.WorkingArea;Location=startPosition.HasValue?startPosition.Value:savedPosition.HasValue?savedPosition.Value:new Point(a.Right-CW+petRect.Left-8,a.Bottom-barRect.Bottom-5);ClampPet();UpdateFacing();
trayMenu=new ContextMenuStrip();trayMenu.Items.Add("Open "+Label(),null,(s,e)=>SendHost("Show"));trayMenu.Items.Add("Показать питомца",null,(s,e)=>{userHidden=false;RefreshVisibility();});trayMenu.Items.Add("Настройки внешнего вида",null,(s,e)=>{userHidden=false;RefreshVisibility();OpenMenu(true);});trayMenu.Items.Add("Скрыть питомца",null,(s,e)=>{userHidden=true;if(menu)CloseMenu();RefreshVisibility();});trayMenu.Items.Add("Выход",null,(s,e)=>Close());
tray=new NotifyIcon();tray.Text="Дотер — питомец";tray.ContextMenuStrip=trayMenu;ownedTrayIcon=IconFromFrame(frames[0][0]);tray.Icon=ownedTrayIcon;tray.Visible=true;tray.DoubleClick+=(s,e)=>SendHost("Show");try{RefreshPetIcon();}catch{}trayMenu.Items.Insert(3,new ToolStripMenuItem(L("Pet artwork…","Питомец…"),null,(s,e)=>ManagePetAssets()));
MouseDown+=Down;MouseMove+=MovePet;MouseUp+=Up;
timer.Interval=60;timer.Tick+=(s,e)=>OnTick();dragPaintTimer.Interval=16;dragPaintTimer.Tick+=(s,e)=>{dragPaintTimer.Stop();if(dragPaintPending&&drag)PaintDrag();};Shown+=(s,e)=>{overFullscreen=Fullscreen();RefreshVisibility();Render();timer.Start();};
FormClosed+=(s,e)=>{timer.Stop();timer.Dispose();dragPaintTimer.Stop();dragPaintTimer.Dispose();ReleaseSurface();tray.Visible=false;tray.Dispose();if(ownedTrayIcon!=null)ownedTrayIcon.Dispose();DisposeFrames(frames);DisposeFrames(mirrored);};
}
static void DisposeFrames(Bitmap[][] set){if(set==null)return;foreach(var rr in set)if(rr!=null)foreach(var b in rr)if(b!=null)b.Dispose();}
static bool HasAlpha(Bitmap image){if(image.Width!=192||image.Height!=208)return false;if(image.GetPixel(0,0).A!=0||image.GetPixel(191,0).A!=0||image.GetPixel(0,207).A!=0||image.GetPixel(191,207).A!=0)return false;for(int y=0;y<208;y++)for(int x=0;x<192;x++)if(image.GetPixel(x,y).A>0)return true;return false;}
// Original geometric fallback mascot. No bundled platform assets or account data.
static Bitmap MakeFrame(int row,int col){var b=new Bitmap(192,208,PixelFormat.Format32bppPArgb);using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;double phase=2*Math.PI*col/Counts[row];int bounce=(int)Math.Round(Math.Sin(phase)*5);if(row==1||row==2)bounce*=2;int y=38+bounce;using(var shadow=new SolidBrush(Color.FromArgb(60,0,0,0)))g.FillEllipse(shadow,40,170,113,15);using(var body=RoundRect(new Rectangle(31,y,130,117),34))using(var fill=new SolidBrush(Color.FromArgb(64,148,142)))using(var edge=new Pen(Color.FromArgb(215,237,232),3)){g.FillPath(fill,body);g.DrawPath(edge,body);}using(var pen=new Pen(Color.FromArgb(89,180,167),11)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;g.DrawLine(pen,46,y+105,40,y+120);g.DrawLine(pen,139,y+105,145,y+120);}using(var face=RoundRect(new Rectangle(55,y+25,88,60),22))using(var bg=new SolidBrush(Color.FromArgb(28,48,54)))g.FillPath(bg,face);using(var light=new SolidBrush(Color.FromArgb(228,248,241))){int look=row==2?-8:8;int blink=(row==0&&col==4)?3:14;g.FillEllipse(light,76+look,y+43,13,blink);g.FillEllipse(light,108+look,y+43,13,blink);}using(var accent=new SolidBrush(Color.FromArgb(234,177,93)))g.FillEllipse(accent,96,y+105,10,10);}return b;}
static readonly int[] IconSizes={16,24,32,48,64,256};
static Rectangle VisibleBounds(Bitmap frame){
 int left=frame.Width,top=frame.Height,right=-1,bottom=-1;
 for(int y=0;y<frame.Height;y++)for(int x=0;x<frame.Width;x++)if(frame.GetPixel(x,y).A>=8){left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x);bottom=Math.Max(bottom,y);}
 if(right<left||bottom<top)throw new InvalidDataException("No visible pet icon pixels");
 return Rectangle.FromLTRB(left,top,right+1,bottom+1);
}
static Bitmap IconBitmap(Bitmap frame){return IconBitmap(frame,64);}
static Bitmap IconBitmap(Bitmap frame,int size){
 var bounds=VisibleBounds(frame);int padding=Math.Max(1,size/32),available=size-padding*2;
 float scale=Math.Min((float)available/bounds.Width,(float)available/bounds.Height);
 int w=Math.Max(1,(int)Math.Round(bounds.Width*scale)),h=Math.Max(1,(int)Math.Round(bounds.Height*scale));
 var small=new Bitmap(size,size,PixelFormat.Format32bppArgb);
 using(var g=Graphics.FromImage(small))using(var imageAttributes=new ImageAttributes()){
  g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceCopy;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
  imageAttributes.SetWrapMode(WrapMode.TileFlipXY);
  g.DrawImage(frame,new Rectangle((size-w)/2,(size-h)/2,w,h),bounds.X,bounds.Y,bounds.Width,bounds.Height,GraphicsUnit.Pixel,imageAttributes);
 }
 return small;
}
static byte[] IconDib(Bitmap image){
 int n=image.Width,andStride=((n+31)/32)*4;
 using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
  w.Write(40);w.Write(n);w.Write(n*2);w.Write((ushort)1);w.Write((ushort)32);w.Write(0);w.Write(n*n*4);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
  // Straight 32-bit BGRA, bottom-up. Never GetHicon/Save, which can quantize
  // partially transparent artwork to a 4-bit palette and a binary mask.
  for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++){Color c=image.GetPixel(x,y);w.Write(c.B);w.Write(c.G);w.Write(c.R);w.Write(c.A);}
  for(int y=n-1;y>=0;y--){var mask=new byte[andStride];for(int x=0;x<n;x++)if(image.GetPixel(x,y).A==0)mask[x/8]|=(byte)(0x80>>(x%8));w.Write(mask);}
  w.Flush();return stream.ToArray();
 }
}
static byte[] BuildIco(Bitmap frame){
 var payloads=new byte[IconSizes.Length][];
 for(int i=0;i<IconSizes.Length;i++)using(var image=IconBitmap(frame,IconSizes[i])){
  if(IconSizes[i]==256){using(var png=new MemoryStream()){image.Save(png,ImageFormat.Png);payloads[i]=png.ToArray();}}
  else payloads[i]=IconDib(image);
 }
 using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream)){
  w.Write((ushort)0);w.Write((ushort)1);w.Write((ushort)IconSizes.Length);
  int offset=6+16*IconSizes.Length;
  for(int i=0;i<IconSizes.Length;i++){int n=IconSizes[i];w.Write((byte)(n==256?0:n));w.Write((byte)(n==256?0:n));w.Write((byte)0);w.Write((byte)0);w.Write((ushort)1);w.Write((ushort)32);w.Write(payloads[i].Length);w.Write(offset);offset+=payloads[i].Length;}
  foreach(var payload in payloads)w.Write(payload);w.Flush();return stream.ToArray();
 }
}
static Icon IconFromFrame(Bitmap frame){using(var input=new MemoryStream(BuildIco(frame),false))return new Icon(input,SystemInformation.SmallIconSize.Width,SystemInformation.SmallIconSize.Height);}
static void AtomicFile(string stage,string dest){if(File.Exists(dest))File.Replace(stage,dest,null);else File.Move(stage,dest);}
static void WriteIcon(string data,Bitmap frame){
 string target=Path.Combine(data,"pet-icon.ico");if(File.Exists(target)&&(File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)throw new IOException("Icon target is a reparse point");
 string stage=Path.Combine(data,"pet-icon-"+Guid.NewGuid().ToString("N")+".tmp");
 try{using(var stream=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] ico=BuildIco(frame);stream.Write(ico,0,ico.Length);}
  using(var stream=File.OpenRead(stage))using(var icon=new Icon(stream)){if(icon.Width<=0||icon.Height<=0)throw new InvalidDataException("Invalid icon");}
  AtomicFile(stage,Path.Combine(data,"pet-icon.ico"));
 }finally{if(File.Exists(stage))File.Delete(stage);}
}
static bool ShortcutMatches(string target,string expected){
 try{return !String.IsNullOrWhiteSpace(target)&&Path.IsPathRooted(target)&&String.Equals(Path.GetFullPath(target),Path.GetFullPath(expected),StringComparison.OrdinalIgnoreCase);}catch{return false;}
}
static void UpdateInstalledShortcut(bool custom){
 // Never create a link, and never modify a different application or a test checkout.
 try{
  string installed=Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DoterPortable"));
  if(!String.Equals(Path.GetFullPath(Path.Combine(Native,"..")),installed,StringComparison.OrdinalIgnoreCase))return;
  string expected=Path.Combine(installed,"DoterLauncher.exe"),shortcut=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Doter.lnk");
  string icon=custom?Path.Combine(Data,"pet-icon.ico"):Path.Combine(Native,"Doter.ico");
  if(!File.Exists(expected)||!File.Exists(shortcut)||!File.Exists(icon))return;
  foreach(string p in new[]{expected,shortcut,icon,installed,Path.GetDirectoryName(shortcut),Path.GetDirectoryName(icon)})if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return;
  dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
  dynamic link=shell.CreateShortcut(shortcut);
  try{if(!ShortcutMatches((string)link.TargetPath,expected))return;link.IconLocation=icon+",0";link.Save();SHChangeNotify(0x00002000,5,shortcut,IntPtr.Zero);}
  finally{if(link!=null&&Marshal.IsComObject(link))Marshal.FinalReleaseComObject(link);if(shell!=null&&Marshal.IsComObject(shell))Marshal.FinalReleaseComObject(shell);}
 }catch{}
}
static int ReadCommittedAndDeriveIcon(string data,out Bitmap[][] f,out Bitmap[][] m){
 // Caller holds the directory mutex across read, derivation and publication.
 f=m=null;
 try{
  string atlas=Path.Combine(data,"pet-atlas.png");bool custom=File.Exists(atlas);
  int count=custom?ReadAtlas(atlas,out f,out m):MakeFallback(out f,out m);
  if(custom)WriteIcon(data,f[0][0]);else DeleteOwnAsset(data,"pet-icon.ico");
  return count;
 }catch{DisposeFrames(f);DisposeFrames(m);f=m=null;throw;}
}
int RefreshPetIcon(bool wait=true){
 using(var lease=wait?PetAssetMutex.Acquire(Data):PetAssetMutex.TryAcquire(Data,0)){
  if(lease==null)return -1;
  Bitmap[][] nf=null,nm=null;Icon next=null;
  try{
   int count=ReadCommittedAndDeriveIcon(Data,out nf,out nm);
   next=IconFromFrame(nf[0][0]);tray.Icon=next;
   var old=ownedTrayIcon;ownedTrayIcon=next;next=null;if(old!=null)old.Dispose();
   var oldf=frames;var oldm=mirrored;frames=nf;mirrored=nm;nf=nm=null;DisposeFrames(oldf);DisposeFrames(oldm);
   UpdateInstalledShortcut(File.Exists(Path.Combine(Data,"pet-atlas.png")));
   return count;
  }finally{if(next!=null)next.Dispose();DisposeFrames(nf);DisposeFrames(nm);}
 }
}
static void ResetPetAssets(string data,bool shortcut){
 using(var lease=PetAssetMutex.Acquire(data)){DeleteOwnAsset(data,"pet-atlas.png");DeleteOwnAsset(data,"pet-icon.ico");if(shortcut)UpdateInstalledShortcut(false);}
}
static void DeleteOwnAsset(string data,string name){
 if(name!="pet-atlas.png"&&name!="pet-icon.ico")throw new ArgumentException("Not a pet asset");
 string path=Path.Combine(data,name);if(File.Exists(path))File.Delete(path);
}
static int MakeFallback(out Bitmap[][] f,out Bitmap[][] m){f=new Bitmap[11][];m=new Bitmap[11][];int n=0;for(int r=0;r<11;r++){f[r]=new Bitmap[Counts[r]];m[r]=new Bitmap[Counts[r]];for(int c=0;c<Counts[r];c++){f[r][c]=MakeFrame(r,c);m[r][c]=(Bitmap)f[r][c].Clone();m[r][c].RotateFlip(RotateFlipType.RotateNoneFlipX);n++;}}return n;}
static int ReadAtlas(string path,out Bitmap[][] f,out Bitmap[][] m){f=m=null;using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){if(stream.Length<24||stream.Length>32L*1024*1024)throw new InvalidDataException("Atlas size invalid");byte[] header=new byte[24];if(stream.Read(header,0,24)!=24||header[0]!=137||header[1]!=80||header[2]!=78||header[3]!=71||header[4]!=13||header[5]!=10||header[6]!=26||header[7]!=10||header[12]!=73||header[13]!=72||header[14]!=68||header[15]!=82||header[16]!=0||header[17]!=0||header[18]!=6||header[19]!=0||header[20]!=0||header[21]!=0||!((header[22]==7&&header[23]==80)||(header[22]==8&&header[23]==240)))throw new InvalidDataException("Invalid PNG dimensions");stream.Position=0;using(var image=Image.FromStream(stream,true,true)){if(image.RawFormat.Guid!=ImageFormat.Png.Guid||image.Width!=1536||(image.Height!=1872&&image.Height!=2288))throw new InvalidDataException("Expected PNG atlas 1536x1872 or 1536x2288");int rows=image.Height/208;var nf=new Bitmap[rows][];var nm=new Bitmap[rows][];int n=0;try{for(int r=0;r<rows;r++){nf[r]=new Bitmap[Counts[r]];nm[r]=new Bitmap[Counts[r]];for(int c=0;c<Counts[r];c++){var cell=new Bitmap(192,208,PixelFormat.Format32bppPArgb);nf[r][c]=cell;using(var g=Graphics.FromImage(cell)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImage(image,new Rectangle(0,0,192,208),new Rectangle(c*192,r*208,192,208),GraphicsUnit.Pixel);}if(!HasAlpha(cell))throw new InvalidDataException("Invalid or opaque frame "+r+"-"+c);nm[r][c]=(Bitmap)cell.Clone();nm[r][c].RotateFlip(RotateFlipType.RotateNoneFlipX);n++;}}f=nf;m=nm;return n;}catch{DisposeFrames(nf);DisposeFrames(nm);throw;}}}}
static int ReadProfileFrames(out Bitmap[][] f,out Bitmap[][] m){string path=Path.Combine(Data,"pet-atlas.png");return File.Exists(path)?ReadAtlas(path,out f,out m):MakeFallback(out f,out m);}
static void ImportAtlasTo(string source,string data){
 using(var lease=PetAssetMutex.Acquire(data)){
 Directory.CreateDirectory(data);if((File.GetAttributes(data)&FileAttributes.ReparsePoint)!=0)throw new IOException("Pet data directory is a reparse point");string dest=Path.Combine(data,"pet-atlas.png"),stage=Path.Combine(data,"pet-atlas-"+Guid.NewGuid().ToString("N")+".tmp"),backup=Path.Combine(data,"pet-atlas-"+Guid.NewGuid().ToString("N")+".bak");
 Bitmap[][] f=null,m=null;bool replaced=false,hadOld=false;
 try{
  var info=new FileInfo(source);if(!info.Exists||info.Length<24||info.Length>32L*1024*1024)throw new InvalidDataException("Atlas size invalid");
  File.Copy(source,stage,false);ReadAtlas(stage,out f,out m);
  hadOld=File.Exists(dest);
  if(hadOld&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException("Atlas target is a reparse point");
  if(hadOld)File.Replace(stage,dest,backup);else File.Move(stage,dest);
  replaced=true;
  try{WriteIcon(data,f[0][0]);}
  catch{if(hadOld&&File.Exists(backup))File.Replace(backup,dest,null);else if(!hadOld&&File.Exists(dest))File.Delete(dest);replaced=false;throw;}
 }finally{DisposeFrames(f);DisposeFrames(m);if(File.Exists(stage))File.Delete(stage);if(replaced&&File.Exists(backup))File.Delete(backup);}
 }
}
static void ImportAtlas(string source){using(var lease=PetAssetMutex.Acquire(Data)){ImportAtlasTo(source,Data);UpdateInstalledShortcut(true);}try{using(var ev=EventWaitHandle.OpenExisting(Key+"Reload"))ev.Set();}catch(WaitHandleCannotBeOpenedException){}}
static string SyncRequest(){return PetSyncRequest.Text(L("en","ru")=="ru");}
void ShowSyncRequest(IWin32Window owner){
 using(var dialog=new Form{Text=L("Sync through your Dot","Синхронизация через Дота"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(500,320),Font=new Font("Segoe UI",10)}){
  var note=new Label{Dock=DockStyle.Top,Height=46,Text=L("Copy this request and send it to your own Dot. Doter does not contact it automatically.","Скопируйте запрос и отправьте своему Доту. Doter не отправляет сообщение автоматически.")};
  var text=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=SyncRequest()};
  var button=new Button{Dock=DockStyle.Bottom,Height=38,Text=L("Copy sync request","Скопировать запрос")};
  button.Click+=(s,e)=>{try{Clipboard.SetText(text.Text);button.Text=L("Copied","Скопировано");}catch{MessageBox.Show(dialog,L("Could not copy. Select the text manually.","Не удалось скопировать. Выделите текст вручную."));}};
  dialog.Controls.Add(text);dialog.Controls.Add(note);dialog.Controls.Add(button);dialog.ShowDialog(owner);
 }
}
void ManagePetAssets(){
 using(var dialog=new Form{Text=L("Pet artwork","Питомец"),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Font=new Font("Segoe UI",10)}){
  var rows=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,Padding=new Padding(16)};
  var note=new Label{AutoSize=true,MaximumSize=new Size(390,0),Text=L("Import your authorized transparent PNG sprite atlas. V1: 1536 × 1872; V2: 1536 × 2288. The pet and its icon update together.","Импортируйте разрешённый прозрачный PNG-атлас. V1: 1536 × 1872; V2: 1536 × 2288. Питомец и его иконка обновятся вместе.")};
  var sync=new Button{AutoSize=true,Text=L("Sync through your Dot…","Синхронизировать через своего Дота…")};
  var import=new Button{AutoSize=true,Text=L("Import PNG atlas…","Импортировать PNG-атлас…")};
  sync.Click+=(s,e)=>ShowSyncRequest(dialog);
  var reset=new Button{AutoSize=true,Text=L("Restore neutral mascot","Вернуть стандартного питомца")};
  var done=new Button{AutoSize=true,Text=L("Close","Закрыть"),DialogResult=DialogResult.Cancel};
  reset.Enabled=File.Exists(Path.Combine(Data,"pet-atlas.png"));
  import.Click+=(s,e)=>{
   using(var picker=new OpenFileDialog{Title=L("Select pet atlas","Выберите атлас питомца"),Filter=L("PNG atlas (*.png)|*.png","PNG-атлас (*.png)|*.png"),CheckFileExists=true,Multiselect=false,RestoreDirectory=true}){
    if(picker.ShowDialog(dialog)!=DialogResult.OK)return;
    try{ImportAtlas(picker.FileName);ReloadFrames();reset.Enabled=true;note.Text=L("Imported successfully.","Питомец импортирован.");}
    catch(InvalidDataException){MessageBox.Show(dialog,L("Invalid PNG atlas. Check dimensions and transparent required cells.","Некорректный PNG-атлас. Проверьте размер и прозрачность всех обязательных кадров."),"Doter",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    catch{MessageBox.Show(dialog,L("Could not read or save the local pet atlas. Check access and disk space.","Не удалось прочитать или сохранить локальный атлас. Проверьте доступ и место на диске."),"Doter",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
   }
  };
  reset.Click+=(s,e)=>{
   if(MessageBox.Show(dialog,L("Remove the imported local atlas and icon? The original PNG is not touched.","Удалить только локальную копию атласа и иконку? Исходный PNG останется без изменений."),"Doter",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
   try{ResetPetAssets(Data,true);ReloadFrames();reset.Enabled=false;note.Text=L("Neutral mascot restored.","Стандартный питомец восстановлен.");}
   catch{MessageBox.Show(dialog,L("Could not reset the local pet files.","Не удалось удалить локальные файлы питомца."),"Doter",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
  };
  rows.Controls.Add(note);rows.Controls.Add(sync);rows.Controls.Add(import);rows.Controls.Add(reset);rows.Controls.Add(done);dialog.Controls.Add(rows);dialog.CancelButton=done;dialog.ShowDialog(this);
 }
}
void LoadFrames(){try{using(var lease=PetAssetMutex.Acquire(Data))ReadProfileFrames(out frames,out mirrored);}catch{MakeFallback(out frames,out mirrored);}}
bool reloadPending;
void ReloadFrames(bool wait=true){try{int count=RefreshPetIcon(wait);if(count<0){reloadPending=true;return;}reloadPending=false;lastPaint=-1;tray.Text=Label()+" - pet";Render();File.WriteAllText(Path.Combine(Data,"pet-reload-result.txt"),"PASS "+count+" validated frames "+DateTime.Now.ToString("o"));}catch{reloadPending=false;try{File.WriteAllText(Path.Combine(Data,"pet-reload-result.txt"),"FAIL - invalid or unreadable local atlas "+DateTime.Now.ToString("o"));}catch{}}}
static bool Inward(int x,int monitorLeft,int monitorWidth,bool previous,bool fresh){double center=monitorLeft+monitorWidth/2.0;int band=18;if(fresh)return x<center;if(x<center-band)return true;if(x>center+band)return false;return previous;}
void UpdateFacing(){var p=new Point(Left+petRect.X+petRect.Width/2,Top+petRect.Y+petRect.Height/2);Screen sc=Screen.FromPoint(p);bool fresh=faceMonitor!=sc.DeviceName;faceRight=Inward(p.X,sc.Bounds.Left,sc.Bounds.Width,faceRight,fresh);faceMonitor=sc.DeviceName;}
static int Bound(int x,int lo,int hi){return Math.Max(lo,Math.Min(hi,x));}
static int Step(int v,int lo,int hi,int step){return Bound(lo+(int)Math.Round((v-lo)/(double)step)*step,lo,hi);}
static void ParsePrefs(string raw,out int z,out int a,out int sp,out bool bar,out Point? position){z=108;a=100;sp=100;bar=true;position=null;int? px=null,py=null;foreach(string line in raw.Replace("\r","").Split('\n')){var pair=line.Split(new[]{'='},2);if(pair.Length!=2)continue;int n;if(!int.TryParse(pair[1].Trim(),out n))continue;switch(pair[0].Trim()){case "size":z=Step(n,72,160,4);break;case "opacity":a=Step(n,25,100,5);break;case "speed":sp=Step(n,50,200,10);break;case "quickbar":bar=n!=0;break;case "x":px=n;break;case "y":py=n;break;}}if(px.HasValue&&py.HasValue)position=new Point(px.Value,py.Value);}
static string SerializePrefs(int z,int a,int sp,bool bar,Point pos){return "size="+z+"\r\nopacity="+a+"\r\nspeed="+sp+"\r\nquickbar="+(bar?1:0)+"\r\nx="+pos.X+"\r\ny="+pos.Y+"\r\n";}
void ReadPrefs(){try{if(File.Exists(PrefsPath))ParsePrefs(File.ReadAllText(PrefsPath),out size,out opacityPct,out speedPct,out quickBar,out savedPosition);}catch{size=108;opacityPct=speedPct=100;quickBar=true;}}
void SavePrefs(){try{Point p=menuOrigin.HasValue?menuOrigin.Value:Location;string temp=PrefsPath+".tmp";File.WriteAllText(temp,SerializePrefs(size,opacityPct,speedPct,quickBar,p));if(File.Exists(PrefsPath))File.Replace(temp,PrefsPath,null);else File.Move(temp,PrefsPath);}catch{}}
void SetPetRect(){int h=(int)Math.Round(size*208.0/192);petRect=new Rectangle((CW-size)/2,181-h,size,h);barRect=new Rectangle((CW-112)/2,186,112,34);}
Rectangle MenuBounds(){return settingsPage?new Rectangle(8,8,256,294):new Rectangle(36,18,200,108);}
void OpenMenu(bool settings){if(!menu)menuOrigin=Location;menu=true;settingsPage=settings;hover=-1;ClampMenu();Render();}
void ClampMenu(){var a=Screen.FromPoint(new Point(Left+petRect.Left+petRect.Width/2,Top+petRect.Top+petRect.Height/2)).WorkingArea;Location=new Point(Bound(Left,a.Left,Math.Max(a.Left,a.Right-CW)),Bound(Top,a.Top,Math.Max(a.Top,a.Bottom-CH)));}
void CloseMenu(){menu=false;settingsPage=false;hover=-1;settingsDrag=-1;if(menuOrigin.HasValue){Location=menuOrigin.Value;menuOrigin=null;}ClampPet();UpdateFacing();Render();}
int AnimFrame(int period,int count){return (int)(animPhase/period)%count;}
void ResetPrefs(){size=108;opacityPct=100;speedPct=100;quickBar=true;SetPetRect();SavePrefs();Render();}
Rectangle SliderHit(int i){return new Rectangle(24,57+i*48,224,33);}
int SliderValue(int i,int px){double f=(Bound(px,35,237)-35)/202.0;return i==0?Step((int)Math.Round(72+88*f),72,160,4):i==1?Step((int)Math.Round(25+75*f),25,100,5):Step((int)Math.Round(50+150*f),50,200,10);}
void SetSlider(int i,int px){int val=SliderValue(i,px);if(val==(i==0?size:i==1?opacityPct:speedPct))return;if(i==0){size=val;SetPetRect();}else if(i==1)opacityPct=val;else speedPct=val;Render();}

bool ControlsVisible(){if(!quickBar||menu)return false;var p=PointToClient(Cursor.Position);if(petRect.Contains(p)||barRect.Contains(p))hoverUntil=DateTime.Now.AddMilliseconds(360);return DateTime.Now<hoverUntil;}
void OnTick(){tick++;animPhase+=speedPct/100.0;if(reloadEvent!=null&&reloadEvent.WaitOne(0))reloadPending=true;if(reloadPending)ReloadFrames(false);if(showEvent!=null&&showEvent.WaitOne(0)){userHidden=false;if(menu)CloseMenu();RefreshVisibility();}if(toggleEvent!=null&&toggleEvent.WaitOne(0)){userHidden=!userHidden;if(menu)CloseMenu();RefreshVisibility();}if(!userHidden&&tick%4==0){{lastFullscreenWindow=GetForegroundWindow();overFullscreen=Fullscreen();RefreshVisibility(true);}}if(!Visible)return;UpdateFacing();if(tick%10==0)ReadStatus();Point c=PointToClient(Cursor.Position);bool over=ControlsVisible();if(menu&&!settingsPage&&!MenuBounds().Contains(c)&&!petRect.Contains(c)&&!barRect.Contains(c)){if(tick%10==0)CloseMenu();}if(!over&&!drag&&!menu)hover=-1;
if(drag&&DateTime.Now-lastDragAt<TimeSpan.FromMilliseconds(160)){row=dragRow;frame=AnimFrame(2,Counts[row]);}
else if(DateTime.Now<gestureUntil){row=3;frame=Math.Max(0,Math.Min(3,(int)((DateTime.Now-lastMove).TotalMilliseconds*speedPct/14500.0)));}
else if(status=="waiting"){row=6;frame=AnimFrame(3,6);}
else if(status=="running"){row=7;frame=AnimFrame(3,6);}
else if(status=="review"){row=8;frame=AnimFrame(3,6);}
else if(status=="failed"){row=5;frame=AnimFrame(3,8);}
else{row=0;frame=AnimFrame(3,6);}
int key=row*100+frame+1000*(over?1:0)+2000*(menu?1:0)+4000*(hover+1)+8000*size+2000000*(faceRight?1:0)+4000000*(settingsPage?1:0)+10000000*opacityPct;
if(key!=lastPaint){lastPaint=key;Render();}}
IntPtr lastFullscreenWindow; DateTime lastStatusWrite; int statusPoll; string statusPath=Path.Combine(Data,"pet-status.txt");
void ReadStatus(){try{
 var f=new FileInfo(statusPath); if(!f.Exists){status="idle";lastStatusWrite=DateTime.MinValue;return;}
 var stamp=f.LastWriteTimeUtc; if(stamp==lastStatusWrite&&++statusPoll%4!=0)return;
 var s=File.ReadAllText(statusPath).Trim().ToLowerInvariant();status=(s=="waiting"||s=="running"||s=="review"||s=="failed")?s:"idle";lastStatusWrite=stamp;
 }catch(IOException){lastStatusWrite=DateTime.MinValue;}catch(UnauthorizedAccessException){status="idle";lastStatusWrite=DateTime.MinValue;}}
void RefreshVisibility(bool sampled=false){if(!sampled&&!userHidden&&!Visible){lastFullscreenWindow=GetForegroundWindow();overFullscreen=Fullscreen();}bool wanted=!userHidden&&!overFullscreen;if(wanted&&!Visible){Show();Render();}else if(!wanted&&Visible){if(menu)CloseMenu();drag=false;dragPaintPending=false;dragPaintTimer.Stop();Hide();}}
bool Fullscreen(){IntPtr h=GetForegroundWindow();if(h==IntPtr.Zero||h==Handle)return false;var s=new System.Text.StringBuilder(100);GetClassName(h,s,s.Capacity);if(s.ToString()=="Progman"||s.ToString()=="WorkerW"||s.ToString()=="Shell_TrayWnd")return false;var m=MonitorFromWindow(h,2);var i=new MI();i.size=Marshal.SizeOf(typeof(MI));if(!GetMonitorInfo(m,ref i))return false;R r;if(DwmGetWindowAttribute(h,9,out r,Marshal.SizeOf(typeof(R)))!=0&&!GetWindowRect(h,out r))return false;return r.l<=i.m.l+2&&r.t<=i.m.t+2&&r.r>=i.m.r-2&&r.b>=i.m.b-2;}
static GraphicsPath RoundRect(Rectangle r,int rad){var p=new GraphicsPath();int d=rad*2;p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
void FillRound(Graphics g,Rectangle rr,int rad,Color c){using(var p=RoundRect(rr,rad))using(var b=new SolidBrush(c))g.FillPath(b,p);}
void StrokeRound(Graphics g,Rectangle rr,int rad,Color c){using(var p=RoundRect(rr,rad))using(var pen=new Pen(c,1))g.DrawPath(pen,p);}
void Draw(Bitmap b,bool controls,bool showMenu){using(var g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;using(var attr=new ImageAttributes()){var matrix=new ColorMatrix();matrix.Matrix33=opacityPct/100f;attr.SetColorMatrix(matrix);g.DrawImage((row==1||row==2||faceRight?frames:mirrored)[row][frame],petRect,0,0,192,208,GraphicsUnit.Pixel,attr);}if(controls&&!showMenu)DrawBar(g);if(showMenu){if(settingsPage)DrawSettings(g);else DrawMenu(g);}g.Flush(FlushIntention.Sync);}}
void DrawBar(Graphics g){FillRound(g,barRect,15,Color.FromArgb(250,34,34,34));StrokeRound(g,barRect,15,Color.FromArgb(130,68,68,68));for(int i=0;i<3;i++){Rectangle r=new Rectangle(barRect.X+4+i*35,barRect.Y+3,34,28);if(hover==i)FillRound(g,r,9,Color.FromArgb(255,57,57,57));float x=r.X+r.Width/2f,y=r.Y+r.Height/2f;using(var pen=new Pen(Color.FromArgb(249,249,247),1.65f)){pen.StartCap=LineCap.Round;pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
if(i==0){using(var p=new GraphicsPath()){p.StartFigure();p.AddArc(x-7,y-6,5,5,180,90);p.AddLine(x-4.5f,y-6,x+4.5f,y-6);p.AddArc(x+2,y-6,5,5,270,90);p.AddLine(x+7,y-3.5f,x+7,y+1.5f);p.AddArc(x+2,y-1,5,5,0,90);p.AddLine(x+4.5f,y+4,x-1,y+4);p.AddLine(x-1,y+4,x-4.5f,y+7);p.AddLine(x-4.5f,y+7,x-4.5f,y+4);p.AddArc(x-7,y-1,5,5,90,90);p.CloseFigure();g.DrawPath(pen,p);}}
else if(i==1){using(var p=RoundRect(new Rectangle((int)x-3,(int)y-8,6,11),3))g.DrawPath(pen,p);g.DrawArc(pen,x-6.5f,y-4,13,12,0,180);g.DrawLine(pen,x,y+8,x,y+11);g.DrawLine(pen,x-3.5f,y+11,x+3.5f,y+11);}
else{g.DrawLine(pen,x-7,y-5,x+7,y-5);g.DrawLine(pen,x-7,y,x+7,y);g.DrawLine(pen,x-7,y+5,x+7,y+5);using(var br=new SolidBrush(Color.FromArgb(249,249,247))){g.FillEllipse(br,x-2.5f,y-6.7f,3.4f,3.4f);g.FillEllipse(br,x+2,y-1.7f,3.4f,3.4f);g.FillEllipse(br,x-4.5f,y+3.3f,3.4f,3.4f);}}
}}if(status!="idle"){using(var c=new SolidBrush(status=="failed"?Color.FromArgb(238,117,118):status=="waiting"?Color.FromArgb(235,195,99):Color.FromArgb(118,216,159)))g.FillEllipse(c,barRect.Right-8,barRect.Y+2,5,5);}}
static string[] Items={"Внешний вид  ›","Скрыть питомца","Выход"}; static Rectangle ContextRow(int i){return new Rectangle(42,24+i*32,188,30);} static int ContextHit(Point p){for(int i=0;i<Items.Length;i++)if(ContextRow(i).Contains(p))return 13+i;return -1;}
void DrawContextIcon(Graphics g,int i,float x,float y){using(var p=new Pen(Color.FromArgb(229,229,227),1.45f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
if(i==0){g.DrawLine(p,x-7,y-4,x+7,y-4);g.DrawLine(p,x-7,y+3,x+7,y+3);g.DrawLine(p,x-2,y-7,x-2,y-1);g.DrawLine(p,x+3,y,x+3,y+6);}
else if(i==1){using(var shape=new GraphicsPath()){shape.AddBezier(x-8,y,x-3,y-7,x+3,y-7,x+8,y);shape.AddBezier(x+8,y,x+3,y+7,x-3,y+7,x-8,y);g.DrawPath(p,shape);}g.DrawEllipse(p,x-2.5f,y-2.5f,5,5);g.DrawLine(p,x-8,y+7,x+8,y-7);}
else{g.DrawLines(p,new PointF[]{new PointF(x+1,y-7),new PointF(x-7,y-7),new PointF(x-7,y+7),new PointF(x+1,y+7)});g.DrawLine(p,x-1,y,x+8,y);g.DrawLines(p,new PointF[]{new PointF(x+4,y-4),new PointF(x+8,y),new PointF(x+4,y+4)});}}}
void DrawMenu(Graphics g){var outer=MenuBounds();FillRound(g,outer,12,Color.FromArgb(255,47,47,47));StrokeRound(g,outer,12,Color.FromArgb(190,67,67,67));using(var menuFont=new Font("Segoe UI",10.5f,FontStyle.Regular)){for(int i=0;i<Items.Length;i++){var r=ContextRow(i);if(hover==i+13)FillRound(g,r,7,Color.FromArgb(255,64,64,64));DrawContextIcon(g,i,r.X+16,r.Y+15);using(var b=new SolidBrush(Color.FromArgb(249,249,247)))g.DrawString(Items[i].Replace("  >",""),menuFont,b,r.X+33,r.Y+5);if(i==0)using(var p=new Pen(Color.FromArgb(180,180,180),1.5f)){p.StartCap=LineCap.Round;p.EndCap=LineCap.Round;g.DrawLines(p,new Point[]{new Point(r.Right-13,r.Y+11),new Point(r.Right-9,r.Y+15),new Point(r.Right-13,r.Y+19)});}}}}
void LabelAt(Graphics g,string value,Font f,Color col,int x,int y){using(var b=new SolidBrush(col))g.DrawString(value,f,b,x,y);}
void RightLabel(Graphics g,string value,Font f,Color col,int right,int y){var z=g.MeasureString(value,f);LabelAt(g,value,f,col,right-(int)Math.Ceiling(z.Width),y);}
void DrawSettings(Graphics g){var outer=MenuBounds();FillRound(g,outer,12,Color.FromArgb(255,47,47,47));StrokeRound(g,outer,12,Color.FromArgb(190,67,67,67));
FillRound(g,new Rectangle(18,16,26,26),8,hover==25?Color.FromArgb(255,64,65,68):Color.FromArgb(255,42,43,45));LabelAt(g,"‹",heading,Color.White,25,15);
LabelAt(g,"Внешний вид",heading,Color.FromArgb(244,245,246),52,18);
LabelAt(g,"×",heading,hover==26?Color.White:Color.FromArgb(155,157,160),237,17);
string[] labels={"Размер","Прозрачность","Скорость"};string[] values={size+" px",opacityPct+" %",(speedPct/100.0).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+"×"};double[] fractions={(size-72)/88.0,(opacityPct-25)/75.0,(speedPct-50)/150.0};
for(int i=0;i<3;i++){int y=57+i*48;LabelAt(g,labels[i],small,Color.FromArgb(224,225,228),25,y-3);RightLabel(g,values[i],small,Color.FromArgb(173,176,181),247,y-3);int knob=35+(int)Math.Round(fractions[i]*202);FillRound(g,new Rectangle(35,y+21,202,5),2,Color.FromArgb(68,70,74));if(knob>35)FillRound(g,new Rectangle(35,y+21,Math.Max(5,knob-35),5),2,Color.FromArgb(205,205,205));using(var b=new SolidBrush(Color.FromArgb(247,248,249)))g.FillEllipse(b,knob-6,y+16,12,12);}
using(var p=new Pen(Color.FromArgb(61,62,64)))g.DrawLine(p,23,203,249,203);
LabelAt(g,"Быстрые действия",small,Color.FromArgb(232,233,235),25,215);LabelAt(g,"Показывать при наведении",tiny,Color.FromArgb(158,160,165),25,232);
var toggle=new Rectangle(212,218,32,18);FillRound(g,toggle,9,quickBar?Color.FromArgb(218,218,218):Color.FromArgb(69,72,77));using(var b=new SolidBrush(Color.White))g.FillEllipse(b,toggle.X+(quickBar?16:2),toggle.Y+2,14,14);
var artwork=new Rectangle(24,263,108,27);FillRound(g,artwork,8,hover==27?Color.FromArgb(63,65,68):Color.FromArgb(45,46,48));LabelAt(g,L("Pet artwork…","Питомец…"),small,Color.FromArgb(214,216,218),32,268);var reset=new Rectangle(140,263,108,27);FillRound(g,reset,8,hover==24?Color.FromArgb(63,65,68):Color.FromArgb(45,46,48));LabelAt(g,L("Reset","Сброс"),small,Color.FromArgb(214,216,218),168,268);}

int Hit(Point p){if(menu){if(settingsPage){if(new Rectangle(18,16,26,26).Contains(p))return 25;if(new Rectangle(230,12,28,30).Contains(p))return 26;for(int i=0;i<3;i++)if(SliderHit(i).Contains(p))return 20+i;if(new Rectangle(24,210,224,43).Contains(p))return 23;if(new Rectangle(24,263,108,27).Contains(p))return 27;if(new Rectangle(140,263,108,27).Contains(p))return 24;return -1;}if(MenuBounds().Contains(p)){return ContextHit(p);}return -1;}if(quickBar&&ControlsVisible()&&barRect.Contains(p)){int i=(p.X-barRect.X-4)/35;return Math.Max(0,Math.Min(2,i));}return petRect.Contains(p)?3:-1;}
void Down(object s,MouseEventArgs e){if(e.Button==MouseButtons.Right){if(menu)CloseMenu();else OpenMenu(false);return;}if(e.Button!=MouseButtons.Left)return;int h=Hit(e.Location);if(settingsPage&&h>=20&&h<=22){settingsDrag=h-20;Capture=true;SetSlider(settingsDrag,e.X);return;}if(h==3&&!menu){pressed=true;drag=false;downScreen=Cursor.Position;lastScreen=downScreen;dragOrigin=Location;Capture=true;}else{hover=h;}}
void MovePet(object s,MouseEventArgs e){if(settingsDrag>=0){SetSlider(settingsDrag,e.X);return;}if(pressed){Point p=Cursor.Position;int dx=p.X-downScreen.X,dy=p.Y-downScreen.Y;if(Math.Abs(dx)+Math.Abs(dy)>5)drag=true;if(drag){if(p!=lastScreen)lastDragAt=DateTime.Now;if(p.X!=lastScreen.X)dragRow=p.X>lastScreen.X?1:2;Location=new Point(dragOrigin.X+dx,dragOrigin.Y+dy);lastScreen=p;ScheduleDragPaint();return;}}int h=Hit(e.Location);if(h!=hover){hover=h;Cursor=h>=0?Cursors.Hand:Cursors.Default;Render();}}
void Up(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;if(settingsDrag>=0){SetSlider(settingsDrag,e.X);settingsDrag=-1;Capture=false;SavePrefs();return;}if(pressed){pressed=false;Capture=false;if(drag){drag=false;dragPaintPending=false;dragPaintTimer.Stop();ClampPet();UpdateFacing();SavePrefs();row=0;frame=AnimFrame(3,6);Render();return;}Gesture();SendHost("Show");return;}int h=Hit(e.Location);if(settingsPage){if(h==23){quickBar=!quickBar;SavePrefs();}else if(h==24)ResetPrefs();else if(h==27)ManagePetAssets();else if(h==25)OpenMenu(false);else if(h==26)CloseMenu();Render();return;}if(h==0){if(menu)CloseMenu();Gesture();SendHost("Show");}else if(h==1){if(menu)CloseMenu();SendHost("Voice");}else if(h==2){if(menu)CloseMenu();SendHost("Activity");}else if(h==13){OpenMenu(true);}else if(h==14){CloseMenu();userHidden=true;RefreshVisibility();}else if(h==15){Close();return;}else if(menu)CloseMenu();Render();}
void Gesture(){lastMove=DateTime.Now;gestureUntil=lastMove.AddMilliseconds(57000.0/speedPct);row=3;frame=0;Render();}
void ClampPet(){var center=new Point(Left+petRect.X+petRect.Width/2,Top+petRect.Y+petRect.Height/2);Rectangle a=Screen.FromPoint(center).WorkingArea;int x=Bound(Left,a.Left-petRect.Left,Math.Max(a.Left-petRect.Left,a.Right-petRect.Right));int bottom=quickBar?barRect.Bottom:petRect.Bottom;int y=Bound(Top,a.Top-petRect.Top,Math.Max(a.Top-petRect.Top,a.Bottom-bottom-3));Location=new Point(x,y);}
static bool NativeHostRunning(){string expected=Path.Combine(Native,"DoterNative.exe");foreach(var process in Process.GetProcessesByName("DoterNative")){using(process){try{if(!process.HasExited&&String.Equals(process.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase))return true;}catch(System.ComponentModel.Win32Exception){return true;}catch(InvalidOperationException){}}}return false;}
static ProcessStartInfo NativePrewarmInfo(){return new ProcessStartInfo(Path.Combine(Native,"DoterNative.exe"),"--prewarm"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=Native};}
static void PrewarmNativeHost(){try{if(NativeHostRunning())return;var info=NativePrewarmInfo();if(File.Exists(info.FileName)){using(var launched=Process.Start(info)){} }}catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}catch(IOException){} }
static IntPtr FindNative(){IntPtr found=IntPtr.Zero;EnumWindows((h,p)=>{if(GetProp(h,"DoterPortableNativeWindow")!=IntPtr.Zero){found=h;return false;}return true;},IntPtr.Zero);return found;}
readonly object intentGate=new object();readonly List<string> pendingModes=new List<string>();readonly Dictionary<string,long> intentSince=new Dictionary<string,long>();bool intentWorker;
static bool TrySignal(string mode){try{using(var ev=EventWaitHandle.OpenExisting(Host+mode))return ev.Set();}catch(WaitHandleCannotBeOpenedException){return false;}catch(UnauthorizedAccessException){return false;}}
void SendHost(string mode){UpdateAnchor(true);lock(intentGate){if(!intentWorker&&TrySignal(mode))return;if(!pendingModes.Contains(mode))pendingModes.Add(mode);intentSince[mode]=Stopwatch.GetTimestamp();if(intentWorker)return;intentWorker=true;ThreadPool.QueueUserWorkItem(DrainHostIntents);}}
void ReportIntentFailure(string mode){try{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)(()=>{if(!IsDisposed&&tray!=null)tray.ShowBalloonTip(4000,"Doter",L("Could not open ","Не удалось открыть ")+mode,ToolTipIcon.Warning);}));}catch(InvalidOperationException){}}
void DrainHostIntents(object ignored){try{PrewarmNativeHost();while(true){
 lock(intentGate){for(int j=0;j<pendingModes.Count;){string mode=pendingModes[j];bool sent=TrySignal(mode);if(sent||Stopwatch.GetTimestamp()-intentSince[mode]>=6L*Stopwatch.Frequency){if(!sent)ReportIntentFailure(mode);pendingModes.RemoveAt(j);intentSince.Remove(mode);}else j++;}
 if(pendingModes.Count==0){intentWorker=false;return;}}
 Thread.Sleep(100);}
 }catch{lock(intentGate){foreach(var mode in pendingModes)ReportIntentFailure(mode);pendingModes.Clear();intentSince.Clear();intentWorker=false;}}}
bool dragPaintPending;readonly System.Windows.Forms.Timer dragPaintTimer=new System.Windows.Forms.Timer();long lastDragPaint;
void PaintDrag(){dragPaintPending=false;lastDragPaint=Stopwatch.GetTimestamp();UpdateFacing();if(DateTime.Now-lastDragAt<TimeSpan.FromMilliseconds(160)){row=dragRow;frame=AnimFrame(2,Counts[row]);}Render();}
void ScheduleDragPaint(){dragPaintPending=true;if(Stopwatch.GetTimestamp()-lastDragPaint>=Stopwatch.Frequency*16/1000){dragPaintTimer.Stop();PaintDrag();}else if(!dragPaintTimer.Enabled)dragPaintTimer.Start();}
Bitmap surfaceBitmap;IntPtr surfaceDC,surfaceDib,surfaceOld;
[DllImport("gdi32.dll")]static extern bool GdiFlush();
void ReleaseSurface(){try{if(surfaceBitmap!=null)surfaceBitmap.Dispose();}finally{surfaceBitmap=null;
 if(surfaceDC!=IntPtr.Zero&&surfaceOld!=IntPtr.Zero&&surfaceOld!=new IntPtr(-1))SelectObject(surfaceDC,surfaceOld);
 if(surfaceDC!=IntPtr.Zero)DeleteDC(surfaceDC);if(surfaceDib!=IntPtr.Zero)DeleteObject(surfaceDib);
 surfaceDC=surfaceDib=surfaceOld=IntPtr.Zero;}}
bool EnsureSurface(){if(surfaceBitmap!=null)return true;
 try{surfaceDC=CreateCompatibleDC(IntPtr.Zero);if(surfaceDC==IntPtr.Zero)return false;
 var bi=new BI();bi.size=Marshal.SizeOf(typeof(BI));bi.width=CW;bi.height=-CH;bi.planes=1;bi.bpp=32;
 IntPtr bits;surfaceDib=CreateDIBSection(surfaceDC,ref bi,0,out bits,IntPtr.Zero,0);if(surfaceDib==IntPtr.Zero||bits==IntPtr.Zero)return false;
 surfaceOld=SelectObject(surfaceDC,surfaceDib);if(surfaceOld==IntPtr.Zero||surfaceOld==new IntPtr(-1))return false;
 surfaceBitmap=new Bitmap(CW,CH,CW*4,PixelFormat.Format32bppPArgb,bits);return true;
 }finally{if(surfaceBitmap==null)ReleaseSurface();}}
void Render(){if(!IsHandleCreated||!Visible)return;UpdateAnchor();try{if(!EnsureSurface()){lastPaint=-1;return;}
 GdiFlush();Draw(surfaceBitmap,ControlsVisible(),menu);PT pos=new PT(Left,Top),src=new PT(0,0);SZ z=new SZ(CW,CH);
 var blend=new Blend();blend.alpha=255;blend.format=1;
 if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref pos,ref z,surfaceDC,ref src,0,ref blend,2)){ReleaseSurface();lastPaint=-1;}
 }catch(ExternalException){ReleaseSurface();lastPaint=-1;}catch(OutOfMemoryException){ReleaseSurface();lastPaint=-1;}}

static void SelfTest(){Bitmap[][] f,m;int n=MakeFallback(out f,out m);foreach(var line in f)foreach(var image in line)if(!HasAlpha(image))throw new InvalidDataException("Fallback alpha invalid");DisposeFrames(f);DisposeFrames(m);if(n!=57&&n!=73)throw new InvalidDataException("Unexpected sprite count");bool[] orientation={Inward(100,0,1920,false,true),!Inward(1800,0,1920,true,true),Inward(970,0,1920,true,false),!Inward(950,0,1920,false,false),!Inward(979,0,1920,true,false),Inward(941,0,1920,false,false),Inward(-1800,-1920,1920,false,true),!Inward(-100,-1920,1920,true,true),Inward(1930,1920,1920,false,true),!Inward(3830,1920,1920,true,true)};
int passed=0;foreach(bool check in orientation)if(check)passed++;
if(passed!=orientation.Length)throw new InvalidDataException("Inward orientation test failed");
int z,alpha,sp;bool bar;Point? pos;ParsePrefs(SerializePrefs(132,70,150,false,new Point(-333,710)),out z,out alpha,out sp,out bar,out pos);bool roundTrip=z==132&&alpha==70&&sp==150&&!bar&&pos.HasValue&&pos.Value==new Point(-333,710);ParsePrefs("size=999\nopacity=-10\nspeed=bad\nquickbar=1",out z,out alpha,out sp,out bar,out pos);if(!roundTrip||z!=160||alpha!=25||sp!=100||!bar||pos.HasValue)throw new InvalidDataException("Prefs test failed");
if(Items.Length!=3||ContextHit(new Point(45,40))!=13||ContextHit(new Point(45,70))!=14||ContextHit(new Point(45,102))!=15||ContextHit(new Point(45,153))!=-1||ContextHit(new Point(10,40))!=-1)throw new InvalidDataException("Context menu row test failed"); var warm=NativePrewarmInfo();if(warm.Arguments!="--prewarm"||warm.UseShellExecute||!warm.CreateNoWindow||warm.WindowStyle!=ProcessWindowStyle.Hidden||warm.FileName!=Path.Combine(Native,"DoterNative.exe")||warm.WorkingDirectory!=Native)throw new InvalidDataException("Prewarm launch test failed"); RunAtlasSelfTest(); RunPetIconSelfTest();}
static void TestTrueColorIcon(){
 using(var image=new Bitmap(192,208,PixelFormat.Format32bppArgb)){
  using(var g=Graphics.FromImage(image)){g.Clear(Color.Transparent);using(var yellow=new SolidBrush(Color.FromArgb(253,252,191,12)))g.FillRectangle(yellow,24,28,144,152);using(var teal=new SolidBrush(Color.FromArgb(240,29,133,187)))g.FillRectangle(teal,73,55,50,45);}
  byte[] bytes=BuildIco(image);using(var input=new MemoryStream(bytes,false))using(var reader=new BinaryReader(input)){
   if(reader.ReadUInt16()!=0||reader.ReadUInt16()!=1||reader.ReadUInt16()!=IconSizes.Length)throw new InvalidDataException("ICO directory");
   for(int i=0;i<IconSizes.Length;i++){
    int size=IconSizes[i],n=reader.ReadByte();if(n!=(size==256?0:size)||reader.ReadByte()!=n||reader.ReadByte()!=0||reader.ReadByte()!=0||reader.ReadUInt16()!=1||reader.ReadUInt16()!=32)throw new InvalidDataException("ICO directory not 32 bpp");
    int length=reader.ReadInt32(),offset=reader.ReadInt32();if(length<=0||offset<6+IconSizes.Length*16||offset+length>bytes.Length)throw new InvalidDataException("ICO entry bounds");
    int strong=0,colored=0;
    if(size<256){
     if(BitConverter.ToInt32(bytes,offset)!=40||BitConverter.ToInt16(bytes,offset+14)!=32)throw new InvalidDataException("ICO DIB not 32 bpp");
     for(int k=offset+40;k<offset+40+size*size*4;k+=4){if(bytes[k+3]>=240){strong++;if(bytes[k+2]>=240&&bytes[k+1]>175&&bytes[k+1]<210&&bytes[k]>5&&bytes[k]<30)colored++;}}
    }else{
     using(var png=new MemoryStream(bytes,offset,length,false))using(var bitmap=new Bitmap(png)){
      if(bitmap.Width!=size||bitmap.Height!=size||bitmap.RawFormat.Guid!=ImageFormat.Png.Guid)throw new InvalidDataException("ICO PNG payload");
      for(int y=0;y<size;y++)for(int x=0;x<size;x++){Color c=bitmap.GetPixel(x,y);if(c.A>=240){strong++;if(c.R>=240&&c.G>175&&c.G<210&&c.B>5&&c.B<30)colored++;}}
     }
    }
    if(strong<size*size/3||colored<size*size/4)throw new InvalidDataException("ICO quantized or lost partially opaque color at "+size);
    // Framework Icon may select 64px instead of 256px PNG; PNG itself was decoded above.
    if(size<256)using(var iconStream=new MemoryStream(bytes,false))using(var icon=new Icon(iconStream,size,size))using(var decoded=icon.ToBitmap()){
     if(decoded.Width!=size||decoded.Height!=size||decoded.GetPixel(0,0).A!=0)throw new InvalidDataException("Windows ICO decode at "+size);
     int decodedSolid=0;for(int y=0;y<size;y++)for(int x=0;x<size;x++)if(decoded.GetPixel(x,y).A>=240)decodedSolid++;
     if(decodedSolid<size*size/3)throw new InvalidDataException("Windows ICO loses visible pixels at "+size);
    }
   }
  }
 }
}
static void RunPetIconSelfTest(){
 TestTrueColorIcon();
 foreach(bool ru in new[]{false,true}){string request=PetSyncRequest.Text(ru);if(!request.Contains("avatar_type")||!request.Contains("pet_id")||!request.Contains("Work Pets"))throw new InvalidDataException("Selected profile pet request missing exact ID guard");}
 string data=Path.Combine(Path.GetTempPath(),"DoterPetIcon-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(data);
 string source=Path.Combine(data,"source.png");
 try{
  using(var frame=new Bitmap(192,208,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(frame)){g.Clear(Color.Transparent);g.FillRectangle(Brushes.Blue,48,20,96,168);}
   using(var scaled=IconBitmap(frame)){var bounds=VisibleBounds(scaled);if(scaled.GetPixel(0,0).A!=0||scaled.GetPixel(32,32).B<100||Math.Abs((double)bounds.Width/bounds.Height-96.0/168)>0.08)throw new InvalidDataException("Icon alpha/aspect test failed");}
  }
  using(var sheet=new Bitmap(1536,1872,PixelFormat.Format32bppPArgb)){using(var g=Graphics.FromImage(sheet)){g.Clear(Color.Transparent);for(int r=0;r<9;r++)for(int c=0;c<Counts[r];c++)using(var cell=MakeFrame(r,c))g.DrawImageUnscaled(cell,c*192,r*208);}sheet.Save(source,ImageFormat.Png);}
  ImportAtlasTo(source,data);
  string ico=Path.Combine(data,"pet-icon.ico"),atlas=Path.Combine(data,"pet-atlas.png");
  using(var stream=File.OpenRead(ico))using(var icon=new Icon(stream,64,64))using(var image=icon.ToBitmap()){if(icon.Width!=64||icon.Height!=64||image.GetPixel(0,0).A!=0)throw new InvalidDataException("Stored icon invalid");}
  string before=Convert.ToBase64String(File.ReadAllBytes(ico));string atlasBefore=Convert.ToBase64String(File.ReadAllBytes(atlas));
  string bad=Path.Combine(data,"bad.png");using(var image=new Bitmap(32,32))image.Save(bad,ImageFormat.Png);
  bool rejected=false;try{ImportAtlasTo(bad,data);}catch(InvalidDataException){rejected=true;}
  if(!rejected||before!=Convert.ToBase64String(File.ReadAllBytes(ico))||atlasBefore!=Convert.ToBase64String(File.ReadAllBytes(atlas)))throw new InvalidDataException("Invalid import changed saved pet");
  File.Delete(bad);
  // A second v2 import changes both atlas and the actual idle-frame icon;
  // an old cloned runtime icon holds no file lock during replacement.
  Icon oldIcon;using(var input=File.OpenRead(ico))using(var loaded=new Icon(input,64,64))oldIcon=(Icon)loaded.Clone();
  try{
   string second=Path.Combine(data,"second.png");
   using(var sheet=new Bitmap(1536,2288,PixelFormat.Format32bppPArgb)){using(var g=Graphics.FromImage(sheet)){g.Clear(Color.Transparent);for(int r=0;r<11;r++)for(int c=0;c<Counts[r];c++)using(var cell=MakeFrame(r,c))g.DrawImageUnscaled(cell,c*192,r*208);g.FillRectangle(Brushes.Blue,80,40,30,30);}sheet.Save(second,ImageFormat.Png);}
   Exception workerError=null;bool workerRead=false;
   using(var entered=new ManualResetEvent(false))using(var done=new ManualResetEvent(false)){
    var worker=new Thread(()=>{try{entered.Set();using(var lease=PetAssetMutex.Acquire(data)){Bitmap[][] nf,nm;ReadCommittedAndDeriveIcon(data,out nf,out nm);try{workerRead=nf.Length==11;}finally{DisposeFrames(nf);DisposeFrames(nm);}}}catch(Exception ex){workerError=ex;}finally{done.Set();}});
    using(var lease=PetAssetMutex.Acquire(data)){
     worker.Start();if(!entered.WaitOne(2000)||done.WaitOne(50))throw new InvalidDataException("Concurrent refresh did not wait for asset lease");
     ImportAtlasTo(second,data);
    }
    if(!done.WaitOne(8000))throw new InvalidDataException("Concurrent refresh deadlocked");
    worker.Join();if(workerError!=null||!workerRead)throw new InvalidDataException("Concurrent refresh did not read committed v2 atlas",workerError);
   }
   if(before==Convert.ToBase64String(File.ReadAllBytes(ico))||atlasBefore==Convert.ToBase64String(File.ReadAllBytes(atlas)))throw new InvalidDataException("Reload icon did not change");
   using(var input=File.OpenRead(ico))using(var fresh=new Icon(input,64,64)){if(fresh.Width!=oldIcon.Width||fresh.Height!=oldIcon.Height)throw new InvalidDataException("Reload icon dimensions changed");}
   if(!File.Exists(second))throw new InvalidDataException("Import changed source");
  }finally{oldIcon.Dispose();if(File.Exists(Path.Combine(data,"second.png")))File.Delete(Path.Combine(data,"second.png"));}
  ResetPetAssets(data,false);if(!File.Exists(source))throw new InvalidDataException("Reset removed original");
  if(!ShortcutMatches(Path.Combine(data,"DoterLauncher.exe"),Path.Combine(data,"DoterLauncher.exe"))||ShortcutMatches(Path.Combine(data,"Other.exe"),Path.Combine(data,"DoterLauncher.exe")))throw new InvalidDataException("Shortcut target check failed");
 }finally{foreach(string file in new[]{source,Path.Combine(data,"bad.png"),Path.Combine(data,"pet-atlas.png"),Path.Combine(data,"pet-icon.ico")})if(File.Exists(file))File.Delete(file);Directory.Delete(data,false);}
}
static void RunAtlasSelfTest(){string temp=Path.Combine(Path.GetTempPath(),"DoterPortablePet-"+Guid.NewGuid().ToString("N")+".png");try{foreach(int rows in new[]{9,11}){using(var sheet=new Bitmap(1536,rows*208,PixelFormat.Format32bppPArgb)){using(var g=Graphics.FromImage(sheet)){g.Clear(Color.Transparent);for(int r=0;r<rows;r++)for(int c=0;c<Counts[r];c++)using(var cell=MakeFrame(r,c))g.DrawImageUnscaled(cell,c*192,r*208);}sheet.Save(temp,ImageFormat.Png);}Bitmap[][] f,m;int count=ReadAtlas(temp,out f,out m);DisposeFrames(f);DisposeFrames(m);if(count!=(rows==9?57:73))throw new InvalidDataException("Atlas count mismatch");File.Delete(temp);}using(var bad=new Bitmap(32,32))bad.Save(temp,ImageFormat.Png);bool rejected=false;try{Bitmap[][] f,m;ReadAtlas(temp,out f,out m);DisposeFrames(f);DisposeFrames(m);}catch(InvalidDataException){rejected=true;}if(!rejected)throw new InvalidDataException("Bad atlas accepted");}finally{if(File.Exists(temp))File.Delete(temp);}}
[STAThread]static int Main(string[] args){if(args.Length==2&&args[0]=="--export-icon"){try{using(var frame=MakeFrame(0,0))File.WriteAllBytes(args[1],BuildIco(frame));return 0;}catch{return 3;}}if(args.Length>0&&args[0]=="--selftest"){try{SelfTest();return 0;}catch{return 1;}}if(args.Length==2&&args[0]=="--import"){try{ImportAtlas(args[1]);return 0;}catch{return 2;}}Directory.CreateDirectory(Data);if(args.Length==3&&args[0]=="--position"){int x,y;if(int.TryParse(args[1],out x)&&int.TryParse(args[2],out y))startPosition=new Point(x,y);}using(var mutex=new Mutex(false,Key)){if(!mutex.WaitOne(0)){try{using(var ev=EventWaitHandle.OpenExisting(Key+"Show"))ev.Set();}catch{}return 0;}using(var ev=new EventWaitHandle(false,EventResetMode.AutoReset,Key+"Show"))using(var toggle=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\DoterPortablePetV1Toggle"))using(var reload=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\DoterPortablePetV1Reload")){PrewarmNativeHost();SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Pet(ev,toggle,reload));}mutex.ReleaseMutex();}return 0;}
}
