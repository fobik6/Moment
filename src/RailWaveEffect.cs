using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
namespace Moment {
internal sealed class RailWaveEffect:FrameworkElement {
 readonly Stopwatch elapsed=new Stopwatch();
 readonly DispatcherTimer cleanup=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(700)};
 double fromY,toY,progress=1;
 Color tint;
 internal bool Running {get;private set;}
 internal double Destination {get{return toY;}}
 internal RailWaveEffect(){IsHitTestVisible=false;Focusable=false;Unloaded+=(s,e)=>Stop();cleanup.Tick+=(s,e)=>Stop();}
 internal void Play(double from,double to,Color color){
  // Reuse one overlay and one rendering subscription even during rapid clicks.
  if(Running)from=fromY+(toY-fromY)*Ease(progress);
  fromY=from;toY=to;tint=color;progress=0;elapsed.Restart();cleanup.Stop();cleanup.Start();
  if(!Running){Running=true;CompositionTarget.Rendering+=Frame;}
  InvalidateVisual();
 }
 static double Ease(double value){return 1-Math.Pow(1-value,3);}
 void Frame(object sender,EventArgs e){
  if(!Interaction.Enabled){Stop();return;}
  progress=Math.Min(1,elapsed.Elapsed.TotalMilliseconds/640.0);
  if(progress>=1){Stop();return;}InvalidateVisual();
 }
 internal void Stop(){if(Running)CompositionTarget.Rendering-=Frame;Running=false;elapsed.Stop();cleanup.Stop();progress=1;InvalidateVisual();}
 internal void Preview(double from,double to,Color color,double fraction){Stop();fromY=from;toY=to;tint=color;progress=Math.Max(0,Math.Min(1,fraction));InvalidateVisual();}
 SolidColorBrush Ink(double opacity){var brush=new SolidColorBrush(Color.FromArgb((byte)Math.Max(0,Math.Min(255,255*opacity)),tint.R,tint.G,tint.B));brush.Freeze();return brush;}
 protected override void OnRender(DrawingContext dc){
  base.OnRender(dc);if(progress>=1||ActualWidth<=0||ActualHeight<=0)return;
  dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),18,18));
  double p=progress,y=fromY+(toY-fromY)*Ease(p),center=ActualWidth/2,energy=Math.Sin(Math.PI*p);
  var glow=new RadialGradientBrush(Color.FromArgb((byte)(58*energy),tint.R,tint.G,tint.B),Colors.Transparent);
  dc.DrawEllipse(glow,null,new Point(center,y),31,32);
  // Three curved wave fronts travel between the old and new selections.
  for(int band=-1;band<=1;band++){
   var wave=new StreamGeometry();using(var line=wave.Open()){
    for(int step=0;step<=32;step++){
     double u=step/32.0,x=7+u*(ActualWidth-14);
     double bend=Math.Sin(u*Math.PI*2-p*Math.PI*3)*8*energy*Math.Sin(u*Math.PI);
     var point=new Point(x,y+band*5+bend);
     if(step==0)line.BeginFigure(point,false,false);else line.LineTo(point,true,false);
    }
   }wave.Freeze();
   dc.DrawGeometry(null,new Pen(Ink(energy*(band==0?.48:.19)),band==0?1.4:1),wave);
  }
  // The arriving wave releases quiet concentric ripples around the target icon.
  for(int ring=0;ring<3;ring++){
   double phase=(p-.13-ring*.105)/(.87-ring*.105);if(phase<=0||phase>=1)continue;
   double radius=9+30*Ease(phase),alpha=.38*Math.Sin(Math.PI*phase)*(1-phase);
   dc.DrawEllipse(null,new Pen(Ink(alpha),1.15),new Point(center,toY),radius,radius);
  }
  dc.Pop();
 }
}
}
