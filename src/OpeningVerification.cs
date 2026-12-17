using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Moment {
internal static class OpeningVerification {
 static void Require(bool value,string message){if(!value)throw new Exception(message);}
 static RenderTargetBitmap Frame(OpeningEffect effect,int width,int height,double seconds){effect.Preview(seconds);effect.UpdateLayout();var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(effect);return bitmap;}
 static byte[] Pixels(BitmapSource bitmap){var pixels=new byte[bitmap.PixelWidth*bitmap.PixelHeight*4];bitmap.CopyPixels(pixels,bitmap.PixelWidth*4,0);return pixels;}
 static void Save(BitmapSource bitmap,string path){var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(path))png.Save(stream);}
 internal static void Run(string folder){
  Directory.CreateDirectory(folder);MainWindow.VerifyOpeningCoverage(Path.Combine(folder,"WindowCoverage"));var results=new List<string>();
  foreach(var size in new[]{new Size(1200,820),new Size(1780,1220),new Size(2560,1440)}){
   var effect=new OpeningEffect();effect.Preview(0);var watch=Stopwatch.StartNew();effect.Measure(size);effect.Arrange(new Rect(new Point(),size));effect.UpdateLayout();watch.Stop();
   Require(effect.ScatterPreparations==1,"Scatter must be prepared before playback");Require(effect.FragmentCount>0&&effect.FragmentCount<=OpeningEffect.MaximumFragments,"Unbounded fragment count");
   double preparation=watch.Elapsed.TotalMilliseconds,total=0,maximum=0;var visual=new DrawingVisual();var render=typeof(OpeningEffect).GetMethod("OnRender",BindingFlags.Instance|BindingFlags.NonPublic);
   for(int i=0;i<180;i++){effect.Preview(OpeningEffect.ScatterStart-.01+i*(OpeningEffect.Duration-OpeningEffect.ScatterStart+.01)/179);watch.Restart();using(var dc=visual.RenderOpen())render.Invoke(effect,new object[]{dc});watch.Stop();total+=watch.Elapsed.TotalMilliseconds;maximum=Math.Max(maximum,watch.Elapsed.TotalMilliseconds);}
   Require(effect.ScatterPreparations==1,"Playback rebuilt scatter resources");effect.Arrange(new Rect(0,0,size.Width*.8,size.Height*.8));effect.Preview(OpeningEffect.ScatterStart+(OpeningEffect.Duration-OpeningEffect.ScatterStart)*.4);using(var dc=visual.RenderOpen())render.Invoke(effect,new object[]{dc});Require(effect.ScatterPreparations==1,"Resize rebuilt scatter resources during playback");
   results.Add("PASS: "+size+" fragments="+effect.FragmentCount+", prepare="+preparation.ToString("F2")+"ms, mean drawing commands="+(total/180).ToString("F2")+"ms, max="+maximum.ToString("F2")+"ms; no rebuild during playback/resize");
  }
  var scene=new OpeningEffect();scene.Measure(new Size(1200,820));scene.Arrange(new Rect(0,0,1200,820));
  var before=Frame(scene,1200,820,OpeningEffect.ScatterStart);var after=Frame(scene,1200,820,OpeningEffect.ScatterStart+.000001);byte[] a=Pixels(before),b=Pixels(after);int changed=0;
  for(int i=0;i<a.Length;i+=4)if(Math.Abs(a[i]-b[i])>18||Math.Abs(a[i+1]-b[i+1])>18||Math.Abs(a[i+2]-b[i+2])>18||Math.Abs(a[i+3]-b[i+3])>18)changed++;
  Require(changed<1200*820*.001,"Visible jump at scatter boundary (including missing title)");int titlePixels=0;int titleMinX=int.MaxValue,titleMaxX=0,titleMinY=int.MaxValue,titleMaxY=0;for(int y=0;y<820;y++)for(int x=0;x<1200;x++){int offset=(y*1200+x)*4;if(y>=428&&y<466&&x>=520&&x<680&&b[offset]<150&&b[offset+1]<150&&b[offset+2]<150){titlePixels++;if(x<titleMinX)titleMinX=x;if(x>titleMaxX)titleMaxX=x;if(y<titleMinY)titleMinY=y;if(y>titleMaxY)titleMaxY=y;}}Require(titlePixels>200,"Scatter snapshot lost the wordmark: dark="+titlePixels+" bounds="+titleMinX+","+titleMinY+"-"+titleMaxX+","+titleMaxY);Save(before,Path.Combine(folder,"opening-boundary-before.png"));Save(after,Path.Combine(folder,"opening-boundary-after.png"));
  foreach(double seconds in new[]{1.1,2.4,3.6,4.3,OpeningEffect.Duration}){var bitmap=Frame(scene,1200,820,seconds);Save(bitmap,Path.Combine(folder,"opening-"+seconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+".png"));if(seconds==OpeningEffect.Duration){byte[] end=Pixels(bitmap);for(int i=3;i<end.Length;i+=4)Require(end[i]==0,"Final frame covers the gallery");}}
  results.Add("PASS: rotation/travel/scatter frames rendered; scatter boundary changed pixels="+changed+"; final frame fully transparent");
  var lifecycle=new OpeningEffect();lifecycle.Measure(new Size(320,220));lifecycle.Arrange(new Rect(0,0,320,220));Require(lifecycle.ScatterPreparations==0,"Native startup prepared text inside layout");int completed=0;double completionSeconds=0;var playbackClock=new Stopwatch();lifecycle.Finished+=()=>{completed++;completionSeconds=playbackClock.Elapsed.TotalSeconds;};
  try{
   lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));Require(lifecycle.Running,"Loaded did not start playback");lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));Require(lifecycle.ScatterPreparations==1,"Duplicate load prepared resources again");
   lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));Require(!lifecycle.Running&&completed==0,"Unload leaked rendering or reported completion");playbackClock.Restart();lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));Require(lifecycle.Running,"Reload did not resume playback");
   lifecycle.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonDownEvent});
   Require(lifecycle.Running&&completed==0,"Mouse click skipped opening");
   var pump=new DispatcherFrame();var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(OpeningEffect.Duration+.35)};timeout.Tick+=(s,e)=>{timeout.Stop();pump.Continue=false;};timeout.Start();Dispatcher.PushFrame(pump);
   Require(completed==1&&!lifecycle.Running,"Hidden playback must complete once and stop callbacks");Require(completionSeconds>=OpeningEffect.Duration-.02&&completionSeconds<OpeningEffect.Duration+.35,"Playback duration differs from five-second opening");lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));Require(!lifecycle.Running&&completed==1,"Finished animation restarted");
  }finally{lifecycle.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));}
  results.Add("PASS: duplicate load, unload, reload, hidden completion and callback cleanup; completion="+completionSeconds.ToString("F2")+"s");results.Add("Offscreen command timing excludes actual display FPS; no phone testing performed.");File.WriteAllLines(Path.Combine(folder,"opening-results.txt"),results);
 }
}
}
