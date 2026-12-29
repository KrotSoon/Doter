using System;
using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.Win32;

// Read local presentation settings only. No chat history, authentication or network.
public sealed class DoterThemePalette {
    public string Surface, Ink, Accent;
    public int Contrast, FontSize;
    public bool Dark;
    public string Mode;
    static readonly Regex Hex = new Regex("^#[0-9a-fA-F]{6}$");
    static string SafeHex(Dictionary<string,string> values, string key, string fallback) {
        string v; return values.TryGetValue(key,out v) && Hex.IsMatch(v) ? v.ToLowerInvariant() : fallback;
    }
    static int SafeInt(Dictionary<string,string> values, string key, int fallback, int low, int high) {
        string v; int r; return values.TryGetValue(key,out v) && int.TryParse(v,NumberStyles.Integer,CultureInfo.InvariantCulture,out r) ? Math.Max(low,Math.Min(high,r)) : fallback;
    }
    public static DoterThemePalette Read() {
        var main = new Dictionary<string,string>(); var dark = new Dictionary<string,string>(); var light = new Dictionary<string,string>();
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex", "config.toml");
        try {
            string section = "";
            using(var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var reader = new StreamReader(file)) {
                string row;
                while((row=reader.ReadLine())!=null) {
                    string text=row.Trim();
                    if(text.StartsWith("[")) { section=text; continue; }
                    Dictionary<string,string> dst=section=="[desktop]"?main:section=="[desktop.appearanceDarkChromeTheme]"?dark:section=="[desktop.appearanceLightChromeTheme]"?light:null;
                    if(dst==null) continue;
                    Match m=Regex.Match(text,"^([A-Za-z][A-Za-z0-9]*)\\s*=\\s*(?:\"([^\"]*)\"|([0-9]+))\\s*(?:#.*)?$");
                    if(!m.Success) continue;
                    string k=m.Groups[1].Value;
                    if((dst==main&&(k=="appearanceTheme"||k=="sansFontSize")) || (dst!=main&&(k=="surface"||k=="ink"||k=="accent"||k=="contrast")))
                        dst[k]=m.Groups[2].Success?m.Groups[2].Value:m.Groups[3].Value;
                }
            }
        } catch(IOException) { } catch(UnauthorizedAccessException) { }
        string mode; if(!main.TryGetValue("appearanceTheme",out mode) || (mode!="dark"&&mode!="light")) mode="system";
        bool useDark=mode!="light";
        if(mode=="system") {
            try {
                using(var reg=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",false)) {
                    if(reg!=null) { object x=reg.GetValue("AppsUseLightTheme"); if(x is int) useDark=(int)x==0; }
                }
            } catch(System.Security.SecurityException) { }
        }
        var v=useDark?dark:light;
        return new DoterThemePalette { Mode=mode, Dark=useDark, Surface=SafeHex(v,"surface",useDark?"#181818":"#ffffff"), Ink=SafeHex(v,"ink",useDark?"#ffffff":"#1a1c1f"), Accent=SafeHex(v,"accent","#339cff"), Contrast=SafeInt(v,"contrast",useDark?60:45,0,100), FontSize=SafeInt(main,"sansFontSize",14,11,16) };
    }
    public string Json() { return String.Format(CultureInfo.InvariantCulture,"{{\"surface\":\"{0}\",\"ink\":\"{1}\",\"accent\":\"{2}\",\"contrast\":{3},\"dark\":{4},\"fontSize\":{5}}}",Surface,Ink,Accent,Contrast,Dark?"true":"false",FontSize); }
    public string Script() { string json=Json(); return "window.__DoterDesktopPalette="+json+";typeof window.__DoterApplyTheme==='function' && window.__DoterApplyTheme(window.__DoterDesktopPalette);"; }
    public Color SurfaceColor { get { return ColorTranslator.FromHtml(Surface); } }
    public Color InkColor { get { return ColorTranslator.FromHtml(Ink); } }
    public Color AccentColor { get { return ColorTranslator.FromHtml(Accent); } }
    public Color Blend(Color from,Color to,double n) { n=Math.Max(0,Math.Min(1,n));return Color.FromArgb((int)Math.Round(from.R+(to.R-from.R)*n),(int)Math.Round(from.G+(to.G-from.G)*n),(int)Math.Round(from.B+(to.B-from.B)*n)); }
    public Color ControlColor { get { return Dark?Blend(SurfaceColor,InkColor,.09):Blend(SurfaceColor,Color.Black,.108); } }
    public Color ElevatedColor { get { return Dark?Blend(SurfaceColor,InkColor,.128):Blend(SurfaceColor,Color.Black,.214); } }
}
