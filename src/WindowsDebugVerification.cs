using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Xml.Serialization;
namespace Moment {
internal static class WindowsDebugVerification {
 internal static void Run(string root){
  Directory.CreateDirectory(root);var results=new List<string>();int failures=0;
  Action<string,Action> check=(name,work)=>{try{work();results.Add("PASS: "+name);}catch(Exception ex){failures++;results.Add("FAIL: "+name+" — "+ex.Message);}};
  string sample=Path.Combine(root,"sample.png");var visual=new DrawingVisual();using(var dc=visual.RenderOpen())dc.DrawRectangle(Brushes.SteelBlue,null,new Rect(0,0,128,80));var image=new RenderTargetBitmap(128,80,96,96,PixelFormats.Pbgra32);image.Render(visual);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using(var file=File.Create(sample))png.Save(file);
  check("failed migration leaves destination reusable and source unchanged",()=>{
   var source=new Library(Path.Combine(root,"MigrationLock","Source"));var first=source.Import(sample);var second=source.Import(sample);byte[] before=File.ReadAllBytes(source.PathOf(first));string destination=Path.Combine(root,"MigrationLock","Target");var prefs=new Preferences{LibraryPath=source.Root,Image=source.PathOf(first)};bool rejected=false;
   using(var locked=File.Open(Directory.GetFiles(source.Root).Last(),FileMode.Open,FileAccess.Read,FileShare.None))try{SystemOptions.PrepareLibrary(source,destination,prefs);}catch(IOException){rejected=true;}
   if(!rejected)throw new Exception("Locked source was not rejected");
   if(!File.ReadAllBytes(source.PathOf(first)).SequenceEqual(before)||source.Items.Count!=2)throw new Exception("Source changed after failure");
   if(Directory.Exists(destination)&&Directory.GetFileSystemEntries(destination).Length!=0)throw new Exception("Failed copy left partial files and prevents retry");
   var migrated=SystemOptions.PrepareLibrary(source,destination,prefs);if(migrated.Items.Count!=2||Directory.GetDirectories(destination).Length!=0)throw new Exception("Migration retry failed or left staging folders");
  });
  check("missing-media migration does not rewrite settings or leave copied files",()=>{
   var source=new Library(Path.Combine(root,"MissingMedia","Source"));var first=source.Import(sample);var missing=source.Import(sample);File.Delete(source.PathOf(missing));string destination=Path.Combine(root,"MissingMedia","Target");var prefs=new Preferences{LibraryPath=source.Root,Image=source.PathOf(first)};string previousPath=prefs.LibraryPath,previousImage=prefs.Image;bool rejected=false;
   try{SystemOptions.PrepareLibrary(source,destination,prefs);}catch(IOException){rejected=true;}
   if(!rejected)throw new Exception("Missing media was accepted");if(prefs.LibraryPath!=previousPath||prefs.Image!=previousImage)throw new Exception("Failed migration rewrote preferences");
   if(Directory.Exists(destination)&&Directory.GetFileSystemEntries(destination).Length!=0)throw new Exception("Failed validation left copied files");
  });
  check("invalid display preferences recover independently without losing user choices",()=>{
   string folder=Path.Combine(root,"InvalidPreferences");Directory.CreateDirectory(folder);new Preferences{ImageOpacity=double.NaN,Brightness=double.PositiveInfinity,Accent="invalid",Background="#112233",Language="en-US",Feedback=false,VisualMode="light"}.Save(folder);var loaded=Preferences.Load(folder);
   if(double.IsNaN(loaded.ImageOpacity)||double.IsInfinity(loaded.ImageOpacity)||loaded.ImageOpacity<.05||loaded.ImageOpacity>.65)throw new Exception("Invalid wallpaper opacity survives loading");
   if(loaded.Brightness<.4||loaded.Brightness>1||double.IsNaN(loaded.Brightness))throw new Exception("Invalid brightness survives loading");
   if(loaded.Accent!=UiTheme.DefaultAccent||loaded.Background!="#112233"||loaded.Language!="en-US"||loaded.Feedback||loaded.VisualMode!="light")throw new Exception("Recovery discarded valid settings");
   var window=new MainWindow(new Library(folder));window.Close();
  });
  check("damaged memory records report a readable library error without rewriting data",()=>{
   foreach(string kind in new[]{"null-list","null-item","duplicate-id","escaped-path"}){
    string folder=Path.Combine(root,"InvalidMetadata",kind);Directory.CreateDirectory(folder);var valid=new Memory{Id="safe",Name="test",File="safe.png",Added=DateTime.Now};List<Memory> records=kind=="null-list"?null:kind=="null-item"?new List<Memory>{null}:kind=="duplicate-id"?new List<Memory>{valid,valid}:new List<Memory>{new Memory{Id="safe",File="..\\outside.png"}};
    string path=Path.Combine(folder,"library.xml");using(var stream=File.Create(path))new XmlSerializer(typeof(List<Memory>)).Serialize(stream,records);byte[] original=File.ReadAllBytes(path);bool rejected=false;try{new Library(folder);}catch(IOException){rejected=true;}
    if(!rejected)throw new Exception("Invalid record accepted: "+kind);if(!File.ReadAllBytes(path).SequenceEqual(original))throw new Exception("Damaged metadata was overwritten");
   }
  });
  check("theme snapshot freezes old pixels and overlay does not block input",()=>{
   var brush=new SolidColorBrush(Colors.White);var surface=new Grid{Width=400,Height=220,Background=brush};surface.Measure(new Size(400,220));surface.Arrange(new Rect(0,0,400,220));surface.UpdateLayout();var snapshot=ThemeCrossfade.Capture(surface,Brushes.Black);if(snapshot==null)throw new Exception("No snapshot");var bitmap=(BitmapSource)snapshot.Source;brush.Color=Colors.Red;byte[] pixel=new byte[4];bitmap.CopyPixels(new Int32Rect(bitmap.PixelWidth/2,bitmap.PixelHeight/2,1,1),pixel,4,0);if(pixel[0]!=255||pixel[1]!=255||pixel[2]!=255)throw new Exception("Snapshot followed mutable theme brushes");
   var transition=new ThemeCrossfade();transition.Play(surface,snapshot);snapshot.BeginAnimation(UIElement.OpacityProperty,null);snapshot.Opacity=.5;surface.UpdateLayout();var midpoint=new RenderTargetBitmap(400,220,96,96,PixelFormats.Pbgra32);midpoint.Render(surface);midpoint.CopyPixels(new Int32Rect(200,100,1,1),pixel,4,0);if(pixel[0]<120||pixel[0]>135||pixel[1]<120||pixel[1]>135||pixel[2]!=255)throw new Exception("Theme blend pixels are incorrect");if(snapshot.IsHitTestVisible||snapshot.Focusable)throw new Exception("Transition intercepts input");transition.Stop();if(transition.Running||snapshot.Source!=null||surface.Children.Count!=0)throw new Exception("Snapshot was not released");
  });
  File.WriteAllLines(Path.Combine(root,"windows-debug-tests.txt"),results);if(failures>0)throw new Exception(failures+" Windows regression checks failed. See windows-debug-tests.txt.");
 }
}
}
