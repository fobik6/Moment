using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
public partial class MainWindow {
 internal static void VerifyOpeningCoverage(string folder){
  Directory.CreateDirectory(folder);bool originalLight=UiTheme.IsLight;bool feedback=Interaction.Enabled;string language=Locale.Language;
  try{foreach(string mode in new[]{"light","dark"}){
   string libraryRoot=Path.Combine(folder,mode);Directory.CreateDirectory(libraryRoot);new Preferences{VisualMode=mode,Feedback=true}.Save(libraryRoot);var window=new MainWindow(new Library(libraryRoot));var surface=window.windowSurface;var content=(UIElement)window.Content;window.Content=null;var host=new Border{Background=window.Background,Child=content};host.Resources.MergedDictionaries.Add(window.Resources);
   try{foreach(var size in new[]{new Size(1000,700),new Size(1780,1174),new Size(2560,1440)}){
    host.Measure(size);host.Arrange(new Rect(new Point(),size));host.UpdateLayout();var effect=(OpeningEffect)window.splash.Child;effect.Preview(1.1);host.UpdateLayout();Point origin=window.splash.TranslatePoint(new Point(),host);
    if(Math.Abs(origin.X)>.01||Math.Abs(origin.Y)>.01||Math.Abs(window.splash.ActualWidth-size.Width)>.01||Math.Abs(window.splash.ActualHeight-size.Height)>.01)throw new Exception("Opening does not cover the full client area: "+mode+" "+size);
    var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);bitmap.Render(host);var reference=new RenderTargetBitmap(bitmap.PixelWidth,bitmap.PixelHeight,96,96,PixelFormats.Pbgra32);reference.Render(effect);var expected=new byte[4];var pixel=new byte[4];foreach(var corner in new[]{new Int32Rect(0,0,1,1),new Int32Rect((int)size.Width-1,0,1,1),new Int32Rect(0,(int)size.Height-1,1,1),new Int32Rect((int)size.Width-1,(int)size.Height-1,1,1)}){bitmap.CopyPixels(corner,pixel,4,0);reference.CopyPixels(corner,expected,4,0);if(pixel[3]!=255||expected[3]!=255||pixel[0]!=expected[0]||pixel[1]!=expected[1]||pixel[2]!=expected[2])throw new Exception("Gallery border leaked around opening: "+mode+" "+size);}
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(folder,"opening-full-window-"+mode+"-"+(int)size.Width+".png")))png.Save(stream);
   }
   window.RemoveOpeningForPreview();if(window.splash!=null||surface.Children.Count!=2||!surface.Children.Contains(window.ambient)||!surface.IsAncestorOf(window.root)||window.root.Margin!=new Thickness(0))throw new Exception("Opening cleanup changed gallery spacing");
   }finally{window.Close();}
  }File.WriteAllText(Path.Combine(folder,"opening-coverage-results.txt"),"PASS: opening covers client area with no exposed border in light/dark mode at 1000x700, 1780x1174 and 2560x1440; resize preserves coverage; cleanup retains gallery spacing.");}
  finally{Interaction.Enabled=feedback;Locale.Language=language;UiTheme.SetLight(originalLight);}
 }
}
}
