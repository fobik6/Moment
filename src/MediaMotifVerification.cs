using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Moment {
internal static class MediaMotifVerification {
 static void Pump(int milliseconds){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
 static byte[] Draw(MediaMotif motif,double progress,string path){motif.Preview(progress);motif.Measure(new Size(440,320));motif.Arrange(new Rect(0,0,440,320));motif.UpdateLayout();var bitmap=new RenderTargetBitmap(440,320,96,96,PixelFormats.Pbgra32);bitmap.Render(motif);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(path))png.Save(stream);var pixels=new byte[440*320*4];bitmap.CopyPixels(pixels,440*4,0);return pixels;}
 internal static void Run(string root){
  Directory.CreateDirectory(root);bool feedback=Interaction.Enabled,light=UiTheme.IsLight;var motif=new MediaMotif();
  try{
   Interaction.Enabled=true;foreach(bool mode in new[]{false,true}){UiTheme.SetLight(mode);string name=mode?"light":"dark";byte[] closed=Draw(motif,0,Path.Combine(root,name+"-closed.png"));Draw(motif,.5,Path.Combine(root,name+"-opening.png"));byte[] opened=Draw(motif,1,Path.Combine(root,name+"-opened.png"));int changed=0;for(int i=0;i<closed.Length;i+=4)if(Math.Abs(closed[i]-opened[i])+Math.Abs(closed[i+1]-opened[i+1])+Math.Abs(closed[i+2]-opened[i+2])+Math.Abs(closed[i+3]-opened[i+3])>50)changed++;if(changed<1500)throw new Exception("Box opening did not change lids or reveal cards");}
   motif.Preview(0);motif.SetExpanded(true);Pump(180);if(motif.Opening<=0||motif.Opening>=1)throw new Exception("Opening skipped intermediate frames");double before=motif.Opening;motif.SetExpanded(false);if(Math.Abs(motif.Opening-before)>.04)throw new Exception("Reversing import motion snapped to an endpoint");Pump(480);if(Math.Abs(motif.Opening)>.001||motif.HasAnimatedProperties)throw new Exception("Closing did not settle or left an animation clock");
   for(int i=0;i<8;i++){motif.SetExpanded(i%2==0);Pump(20);}Pump(480);if(motif.HasAnimatedProperties)throw new Exception("Rapid import state changes left clocks active");
   motif.SetExpanded(true);Pump(80);motif.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));if(motif.HasAnimatedProperties)throw new Exception("Unloaded motif kept animating");
   motif.Preview(0);motif.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));Pump(100);if(Math.Abs(motif.Opening)>.001||motif.HasAnimatedProperties)throw new Exception("Idle box opened without an import");Interaction.Enabled=false;Interaction.Reset(motif);if(motif.HasAnimatedProperties||Math.Abs(motif.Opening)>.001)throw new Exception("Disabling feedback did not leave the idle box closed");motif.SetExpanded(true);if(motif.HasAnimatedProperties||Math.Abs(motif.Opening-1)>.001)throw new Exception("Quiet mode did not show the active import state immediately");motif.SetExpanded(false);if(motif.HasAnimatedProperties||Math.Abs(motif.Opening)>.001)throw new Exception("Quiet mode did not close after import");
   File.WriteAllText(Path.Combine(root,"box-results.txt"),"PASS: opening/closed/intermediate rendering in light and dark themes; box stays closed while idle; timed opening only during import; closes after completion; reversal without snapping; no lingering clocks; unload cleanup; quiet mode updates state without animation.");
  }finally{motif.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));Interaction.Enabled=feedback;UiTheme.SetLight(light);}
 }
}
}
