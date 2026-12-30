using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;

// This fixture constructs only hidden WinForms editors with injected preferences.
// No Doter host, WebView2, network, real profile, or save implementation is called.
internal static class SetupUiTests {
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
 static int n;
 static void Check(bool success,string what){
  if(!success)throw new Exception(what);
  Console.WriteLine("PASS "+(++n)+": "+what);
 }
 static IEnumerable<Control> All(Control c){
  foreach(Control x in c.Controls){yield return x;foreach(Control y in All(x))yield return y;}
 }
 static List<T> All<T>(Form f) where T:Control{
  var matches=new List<T>();
  foreach(Control c in All(f))if(c is T)matches.Add((T)c);
  return matches;
 }
 static T First<T>(Form f,Predicate<T> predicate) where T:Control{
  foreach(T c in All<T>(f))if(predicate(c))return c;
  throw new Exception("Missing "+typeof(T).Name);
 }
 // Invoke the real button handler without showing a window or injecting input.
 static void Click(Button b){
  typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(b,new object[]{EventArgs.Empty});
 }
 static void Layout(Form f){
  IntPtr handle=f.Handle;
  foreach(Control x in All(f)){IntPtr h=x.Handle;x.PerformLayout();}
  f.PerformLayout();
 }
 static void Snapshot(Form f, string output,string name){
  try{
   using(var b=new Bitmap(f.Width,f.Height)){
    f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
    b.Save(Path.Combine(output,name));
   }
   Console.WriteLine("SYNTHETIC SNAPSHOT "+name);
  }catch(Exception e){
   // A headless runner may not support GDI captures; don't claim visual acceptance.
   Console.WriteLine("SNAPSHOT UNAVAILABLE "+name+": "+e.Message);
  }
 }
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length!=1||!Directory.Exists(args[0]))throw new ArgumentException("Expected an existing test output directory.");
   SetProcessDPIAware();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   Check(PortableConfig.SelfTest()==0,"validated Dot routes/restart conditions");
   const string url="https://chatgpt.com/dots?id=fixture";
   foreach(bool ru in new[]{false,true}){
    string language=ru?"RU":"EN";
    int authorized=0,stored=0,dict=0;
    bool guardValue=false,usageValue=false,deny=true,saveAvailable=false;
    Uri result=null;
    using(Form f=PortableConfig.CreateSetupDialog(true,url,true,true,ru,w=>dict++,
     (w,id,g)=>{authorized++;Check(id=="fixture","consent checks canonical selected ID");guardValue=g;return !deny;},
     (u,g,q)=>{stored++;result=u;guardValue=g;usageValue=q;return saveAvailable;},null)){
     Layout(f);
     var boxes=All<CheckBox>(f);
     var input=First<TextBox>(f,x=>true);var confirm=(Button)f.AcceptButton;var cancel=(Button)f.CancelButton;
     Check(boxes.Count==2&&boxes[0].Checked&&boxes[1].Checked,"existing preferences shown "+language);
     Check(cancel.DialogResult==DialogResult.Cancel,"Cancel remains non-saving");
     input.Text="https://example.test/dots?id=fixture";
     Check(!boxes[1].Checked,"URL edit clears same-account confirmation");
     Click(confirm);Check(authorized==0&&stored==0,"invalid URL never reaches authorization/save");
     input.Text=url;boxes[1].Checked=true;
     Click(confirm);Check(authorized==1&&stored==0&&f.DialogResult==DialogResult.None,"user denial never saves");
     var dictButton=First<Button>(f,x=>x!=confirm&&x!=cancel);Click(dictButton);
     Check(dict==1&&stored==0,"dictation button only invokes settings callback");
     deny=false;Click(confirm);
     Check(authorized==2&&stored==1&&f.DialogResult==DialogResult.None,"failed preference write leaves dialog open");
     saveAvailable=true;Click(confirm);
     Check(authorized==3&&stored==2&&result.AbsoluteUri==url&&guardValue&&usageValue&&f.DialogResult==DialogResult.OK,"authorized save preserves flags");
    }
    // First-run flow: unavailable existing preferences are never implicitly enabled.
    int firstSaved=0;
    using(Form f=PortableConfig.CreateSetupDialog(false,"",true,true,ru,null,null,
     (u,g,q)=>{Check(u.AbsoluteUri==url&&!g&&!q,"first-run save retains opt-outs");firstSaved++;return true;},null)){
     Layout(f);
     var boxes=All<CheckBox>(f);
     Check(boxes.Count==2&&!boxes[0].Checked&&!boxes[1].Checked,"first-run optional settings remain off "+language);
     Check(All<Button>(f).Count==2,"no voice action without a dictation callback");
     First<TextBox>(f,x=>true).Text=url;
     Click((Button)f.AcceptButton);
     Check(firstSaved==1&&f.DialogResult==DialogResult.OK,"first-run valid address saved with injected writer");
    }
    using(Form f=PortableConfig.CreateSetupDialog(false,"",false,false,ru,w=>{},(w,id,g)=>true,(u,g,q)=>true,null)){
     Layout(f);
     foreach(Size size in new[]{new Size(690,790),new Size(500,420),new Size(800,700)}){
      f.ClientSize=size;Layout(f);
      var main=First<Panel>(f,x=>x.Dock==DockStyle.Fill&&x.AutoScroll);var footer=First<Panel>(f,x=>x.Dock==DockStyle.Bottom);
      var confirm=(Button)f.AcceptButton;var cancel=(Button)f.CancelButton;
      string state=language+" "+size;
      Check(footer.Bounds.Bottom<=f.ClientSize.Height&&footer.Bounds.Top>=0,"footer fits "+state);
      Check(main.Bounds.Bottom<=footer.Bounds.Top&&main.ClientSize.Width>0,"scroll does not overlap footer "+state);
      Rectangle actions=footer.RectangleToScreen(footer.ClientRectangle);
      Rectangle apply=confirm.RectangleToScreen(confirm.ClientRectangle),back=cancel.RectangleToScreen(cancel.ClientRectangle);
      Check(apply.Width>0&&back.Width>0&&actions.Contains(apply)&&actions.Contains(back)&&!apply.IntersectsWith(back),"actions fit footer without overlap "+state);
      if(size.Width!=800){
       string name=(ru?"setup-ru":"setup-en")+(size.Width==500?"-compact":"")+".png";
       Snapshot(f,args[0],name);
      }
     }
    }
   }
   Console.WriteLine("TOTAL "+n);return 0;
  }catch(Exception e){Console.Error.WriteLine(e);return 1;}
 }
}
