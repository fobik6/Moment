using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Moment {
// A single temporary snapshot blends the old palette into the new one without moving content.
internal sealed class ThemeCrossfade {
 internal const int DurationMilliseconds=200;
 Grid host;Image overlay;DispatcherTimer cleanup;
 internal bool Running{get{return overlay!=null;}}
 internal static Image Capture(Grid surface,Brush background){
  if(surface==null||surface.ActualWidth<1||surface.ActualHeight<1)return null;
  try{
   // Cap snapshot rasterization to a lightweight resolution so theme crossfade stays instant and fluid.
   double scale=Math.Min(0.5, 960.0/Math.Max(surface.ActualWidth,surface.ActualHeight));
   var drawing=new DrawingVisual();var bounds=new Rect(0,0,surface.ActualWidth,surface.ActualHeight);
   using(var dc=drawing.RenderOpen()){dc.DrawRectangle(background,null,bounds);dc.DrawRectangle(new VisualBrush(surface){Stretch=Stretch.Fill},null,bounds);}
   var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(bounds.Width*scale)),Math.Max(1,(int)Math.Ceiling(bounds.Height*scale)),96*scale,96*scale,PixelFormats.Pbgra32);bitmap.Render(drawing);bitmap.Freeze();
   var img=new Image{Source=bitmap,Stretch=Stretch.Fill,IsHitTestVisible=false,Focusable=false};
   RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.LowQuality);
   return img;
  }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}
 }
 internal void Play(Grid surface,Image snapshot){
  Stop();if(surface==null||snapshot==null)return;host=surface;overlay=snapshot;overlay.Opacity=0;
  Grid.SetRowSpan(overlay,Math.Max(1,host.RowDefinitions.Count));Grid.SetColumnSpan(overlay,Math.Max(1,host.ColumnDefinitions.Count));Panel.SetZIndex(overlay,int.MaxValue);host.Children.Add(overlay);overlay.Unloaded+=OverlayUnloaded;
  overlay.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(DurationMilliseconds)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  cleanup=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(DurationMilliseconds)};cleanup.Tick+=Cleanup;cleanup.Start();
 }
 void Cleanup(object sender,EventArgs e){Stop();}
 void OverlayUnloaded(object sender,RoutedEventArgs e){Stop();}
 internal void Stop(){
  if(cleanup!=null){cleanup.Stop();cleanup.Tick-=Cleanup;cleanup=null;}
  if(overlay!=null){var image=overlay;overlay=null;image.Unloaded-=OverlayUnloaded;image.BeginAnimation(UIElement.OpacityProperty,null);if(host!=null)host.Children.Remove(image);image.Source=null;}host=null;
 }
}
public partial class MainWindow {
 bool appearanceInitialized;ThemeCrossfade visualModeTransition;
 Image PrepareVisualModeTransition(){
  if(visualModeTransition!=null)visualModeTransition.Stop();
  if(!appearanceInitialized||!preferences.Feedback||UiTheme.IsLight==VisualModes.Resolve(preferences.VisualMode))return null;
  return ThemeCrossfade.Capture(Content as Grid,Background);
 }
 void FinishVisualModeTransition(Image snapshot){
  appearanceInitialized=true;if(snapshot==null)return;
  if(visualModeTransition==null){visualModeTransition=new ThemeCrossfade();Closed+=(s,e)=>visualModeTransition.Stop();}
  visualModeTransition.Play(Content as Grid,snapshot);
 }
}
}
