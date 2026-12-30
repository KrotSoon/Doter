using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

// Synthetic geometry/render fixture, no real Doter profile or app window shown.
static class PortableConfig {
 internal static bool Russian;
 public static string Data{get{return Path.GetTempPath();}}
 public static string Text(string en,string ru){return Russian?ru:en;}
}
class SettingsRenderFixture {
 static void CreateHandles(Control c){var handle=c.Handle;foreach(Control child in c.Controls)CreateHandles(child);}
 [STAThread] static int Main(string[] args){
  try{
   if(args.Length!=1||!Path.GetFullPath(args[0]).Contains("r8-settings-fixture-"))return 2;
   string output=Path.GetFullPath(args[0]);Directory.CreateDirectory(output);
   Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
   foreach(bool ru in new[]{false,true})foreach(string mode in new[]{"on","off","fallback"}){
    PortableConfig.Russian=ru;
    DictationSettings.EditorState state;
    using(var form=DictationSettings.CreateEditor(new DictationSettings{Enabled=true,Discord=mode=="on",Modifiers=7},p=>null,out state,mode!="fallback",(message,caption)=>false)){
     if(mode=="fallback"){
      var action=(Button)form.Controls.Find("configureDiscord",true)[0];
      typeof(ButtonBase).GetMethod("OnClick",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(action,new object[]{EventArgs.Empty});
     }
     form.CreateControl();CreateHandles(form);form.PerformLayout();
     Size preferred=form.GetPreferredSize(Size.Empty);
     form.Size=preferred;form.PerformLayout();
     Console.WriteLine((ru?"RU":"EN")+" "+mode+" preferred "+preferred.Width+"×"+preferred.Height+", client "+form.ClientSize.Width+"×"+form.ClientSize.Height);
     if(preferred.Width<350||preferred.Height<300||preferred.Width>660||preferred.Height>780)return 3;
     using(var body=new Bitmap(form.Width,form.Height)){
      form.DrawToBitmap(body,new Rectangle(0,0,body.Width,body.Height));
      foreach(var screen in new[]{new Size(1440,900),new Size(1920,1080)}){
       using(var canvas=new Bitmap(screen.Width,screen.Height))using(var g=Graphics.FromImage(canvas)){
        g.Clear(Color.FromArgb(12,12,12));g.DrawImageUnscaled(body,(screen.Width-body.Width)/2,(screen.Height-body.Height)/2);
        canvas.Save(Path.Combine(output,(ru?"ru":"en")+"-"+mode+"-"+screen.Width+".png"));
       }
      }
     }
    }
   }
   return 0;
  }catch(Exception e){Console.WriteLine(e.GetType().Name+": "+e.Message);return 1;}
 }
}
