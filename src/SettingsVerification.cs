using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Moment {
public partial class MainWindow {
 public void RemoveOpeningForPreview(){if(splash!=null){windowSurface.Children.Remove(splash);splash=null;}}
}
public static class SettingsVerification {
 public static void Run(string root,string sample){Directory.CreateDirectory(root);var prefs=new Preferences{Language="en-US",Accent="#83B8FF",Background="#111827",Image=sample,ImageOpacity=.35,Brightness=.65,Interface="frosted"};prefs.Save(root);var loaded=Preferences.Load(root);if(Math.Abs(loaded.Brightness-.65)>.001||loaded.Interface!="frosted"||loaded.Language!="en-US"||loaded.Accent!="#83B8FF"||loaded.Image!=sample||Math.Abs(loaded.ImageOpacity-.35)>.001)throw new Exception("Settings did not persist");SettingsWindow.LoadImage(loaded.Image);bool rejected=false;try{SettingsWindow.ValidateColor("invalid");}catch{rejected=true;}if(!rejected)throw new Exception("Invalid color accepted");Locale.Language=loaded.Language;if(Locale.Get("⚙  设置")!="⚙  Settings")throw new Exception("Language failed");var settings=new SettingsWindow(loaded);Render(settings,820,640,Path.Combine(root,"settings-preview.png"));settings.Close();
bool savedLight=UiTheme.IsLight;
try{Locale.Language="zh-CN";UiTheme.SetLight(true);var lightSettings=new SettingsWindow(loaded);DisplayBrightness.Apply(lightSettings,1);Render(lightSettings,820,640,Path.Combine(root,"settings-light.png"));lightSettings.Close();
SettingsWindow.VerifyUpdateVersion();SeasonalBackdrop.VerifyTermMotion(root);SeasonPreview.Verify(root);
for(int year=1900;year<=2100;year++)for(int t=0;t<24;t++){
 var day=new DateTime(year,t/2+1,SolarDates.Day(year,t));
 if(SolarDates.Term(day)!=t||SolarDates.Term(day.AddDays(-1))!=(t+23)%24)throw new Exception("Solar term boundary");
}
if(SolarDates.Caption(SolarDates.Term(new DateTime(2026,12,17)))!="冬 · 大雪"||SolarDates.Term(new DateTime(2026,12,22))!=23)throw new Exception("Solar date fixture");
var themeTest=new SettingsWindow(loaded);var themeDir=Path.Combine(root,"ThemeTest");Directory.CreateDirectory(themeDir);themeTest.VerifyThemes(themeDir);DisplayBrightness.Apply(themeTest,1);Render(themeTest,820,640,Path.Combine(root,"themes.png"));themeTest.Close();
var customSettings=new SettingsWindow(loaded);var customRoot=Path.Combine(root,"material-custom");Directory.CreateDirectory(customRoot);customSettings.VerifyCustomMaterial(customRoot);customSettings.Close();
for(int i=0;i<8;i++){
 var preview=new SettingsWindow(loaded);
 DisplayBrightness.Apply(preview,1);
 preview.VerifyMaterial((i+1)%8);preview.VerifyMaterial(i);
 var picked=preview.ReadPreferences();var path=Path.Combine(root,"style-"+i);Directory.CreateDirectory(path);picked.Save(path);
 if(Preferences.Load(path).Interface!=MaterialStyle.Keys[i])throw new Exception("Material did not persist");
 Render(preview,820,i==4?1230:640,Path.Combine(root,"material-"+i+".png"));preview.Close();
}}
finally{Locale.Language=loaded.Language;UiTheme.SetLight(savedLight);}
var library=new Library(root);var main=new MainWindow(library);main.RemoveOpeningForPreview();Render(main,1200,820,Path.Combine(root,"english-background-preview.png"));main.Close();library.Import(sample);var populated=new MainWindow(library);populated.RemoveOpeningForPreview();Render(populated,1200,820,Path.Combine(root,"glass-library-preview.png"));populated.Close();new Preferences().Save(root);if(Preferences.Load(root).Brightness!=1||Preferences.Load(root).Language!="zh-CN")throw new Exception("Reset did not persist");Locale.Language="zh-CN";var fresh=new MainWindow(new Library(root));fresh.RemoveOpeningForPreview();Render(fresh,1200,820,Path.Combine(root,"modern-chinese-preview.png"));fresh.Close();File.WriteAllText(Path.Combine(root,"settings-tests.txt"),"PASS: brightness persistence, brightness reset, language, color validation, image decoding, settings persistence, reset persistence, English main layout, settings layout.");}
 internal static void Render(FrameworkElement element,int width,int height,string path){var window=element as Window;if(window!=null){var content=(FrameworkElement)window.Content;window.Content=null;var host=new System.Windows.Controls.Border{Background=window.Background,Child=content};host.Resources.MergedDictionaries.Add(window.Resources);element=host;}element.Measure(new Size(width,height));element.Arrange(new Rect(0,0,width,height));element.UpdateLayout();var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(path))encoder.Save(stream);if(Path.GetFileName(path)=="themes.png")Render(element,680,500,Path.Combine(Path.GetDirectoryName(path),"themes-min.png"));}
}
}








