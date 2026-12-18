using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
namespace Moment {
 public sealed class MaterialStyle {
  internal static readonly string[] Keys={"glass","frosted","solid","liquid","cloud","air","aurora","ceramic"};
  internal static readonly int[] Limits={100,60,100,100,32,2};
  static readonly int[,] Defaults={
   {61,0,45,0,18,2},{15,24,12,24,18,1},{0,0,0,0,10,0},{53,6,95,22,24,2},
   {34,35,40,16,26,1},{76,0,20,55,20,2},{52,12,62,12,22,1},{4,0,64,32,16,0}};
  public string Key;
  public int Transparency,Blur,Gloss,Shadow,Radius,Speed;
  public bool Follow,Season;
  internal static int Index(string key){return Math.Max(0,Array.IndexOf(Keys,key));}
  internal static MaterialStyle Preset(int i){
   return new MaterialStyle{Key=Keys[i],Transparency=Defaults[i,0],Blur=Defaults[i,1],Gloss=Defaults[i,2],Shadow=Defaults[i,3],Radius=Defaults[i,4],Speed=Defaults[i,5],Follow=i==3,Season=true};
  }
  internal int[] Values(){return new[]{Transparency,Blur,Gloss,Shadow,Radius,Speed};}
  internal void Set(int[] v){
   for(int i=0;i<6;i++)v[i]=Math.Max(0,Math.Min(Limits[i],v[i]));
   Transparency=v[0];Blur=v[1];Gloss=v[2];Shadow=v[3];Radius=v[4];Speed=v[5];
  }
  internal static MaterialStyle[] Copy(MaterialStyle[] saved){
   var result=new MaterialStyle[Keys.Length];
   for(int i=0;i<result.Length;i++)result[i]=Preset(i);
   if(saved!=null)foreach(var m in saved)if(m!=null&&Array.IndexOf(Keys,m.Key)>=0){
    var c=(MaterialStyle)m.MemberwiseClone();c.Set(c.Values());result[Index(c.Key)]=c;
   }
   return result;
  }
  static Color Mix(Color a,Color b,double t){
   return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
  }
  static Color Alpha(Color c,double a){c.A=(byte)Math.Max(0,Math.Min(255,a));return c;}
  internal Brush Panel(){
   var baseInk=((SolidColorBrush)UiTheme.Card).Color;
   var milk=UiTheme.IsLight?Colors.White:Color.FromRgb(38,42,53);
   var accent=MainWindow.LabelAccent.Color;
   double a=255*(100-Transparency)/100.0,g=Gloss/100.0;
   if(Key=="solid"||Key=="frosted")return new SolidColorBrush(Alpha(Mix(Key=="solid"?baseInk:milk,accent,g*.11),a));
   var b=new LinearGradientBrush{StartPoint=new Point(.04,0),EndPoint=new Point(.93,1)};
   Action<double,Color,double> stop=(at,c,opacity)=>b.GradientStops.Add(new GradientStop(Alpha(c,opacity),at));
   var highlight=Mix(milk,Colors.White,g*(UiTheme.IsLight?1:.36));
   if(Key=="liquid"){
    stop(0,highlight,a+100*g);stop(.13,highlight,a+50*g);stop(.42,milk,a*.48);
    stop(.8,Mix(milk,accent,.28),a);stop(1,highlight,a+105*g);
   }else if(Key=="cloud"){
    return new RadialGradientBrush(Alpha(highlight,a+60*g),Alpha(Mix(milk,accent,.22),a*.65)){Center=new Point(.3,.2),GradientOrigin=new Point(.3,.2),RadiusX=.85,RadiusY=.85};
   }else if(Key=="aurora"){
    stop(0,Mix(milk,accent,.45),a);stop(.48,Mix(milk,Colors.MediumPurple,.38),a+50*g);stop(1,Mix(milk,Colors.Turquoise,.38),a);
   }else if(Key=="ceramic"){
    stop(0,highlight,a);stop(.45,milk,a);stop(1,Mix(milk,UiTheme.IsLight?Colors.SlateGray:Colors.Black,.19),a);
   }else{
    stop(0,highlight,a+110*g);stop(.57,milk,a*.55);stop(1,Mix(milk,accent,.08),a);
   }
   b.Freeze();return b;
  }
  internal void Apply(Border panel,bool shadow){
   panel.Background=Panel();panel.CornerRadius=new CornerRadius(Radius);
   if(shadow)panel.Effect=Shadow==0||GpuAdapter.Eco?null:new DropShadowEffect{BlurRadius=GpuAdapter.Limit(8+Shadow*.22),ShadowDepth=Shadow*.105,Opacity=Shadow*.004,Color=UiTheme.IsLight?Color.FromRgb(40,57,86):Colors.Black};
  }
  internal Brush Backdrop(Color baseColor,bool animate){
   if(Key=="solid"&&!Follow)return new SolidColorBrush(baseColor);
   var tint=MainWindow.LabelAccent.Color;
   double strength=UiTheme.IsLight?.33:.22;
   if(Key=="ceramic")strength=.075;
   if(Key=="air")strength=.18;
   if(Key=="cloud")strength=.28;
   var b=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(.9,1)};
   b.GradientStops.Add(new GradientStop(Mix(baseColor,tint,strength),0));
   var stop=new GradientStop(Key=="aurora"?Mix(baseColor,Colors.MediumPurple,.37):baseColor,.62);
   b.GradientStops.Add(stop);
   b.GradientStops.Add(new GradientStop(Mix(baseColor,Key=="aurora"?Colors.Turquoise:tint,Key=="aurora"?.36:strength*.3),1));
   if(animate&&Speed>0&&Key!="solid"){
    stop.BeginAnimation(GradientStop.OffsetProperty,new DoubleAnimation(.32,.8,TimeSpan.FromSeconds(Speed==1?14:7)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
   }
   if(!Follow||!animate)return b;
   var layers=new DrawingGroup();
   var glow=new RadialGradientBrush(Alpha(tint,68),Alpha(tint,0)){RadiusX=.35,RadiusY=.42};
   using(var dc=layers.Open()){
    dc.DrawRectangle(b,null,new Rect(0,0,1,1));dc.DrawRectangle(glow,null,new Rect(0,0,1,1));
   }
   return new DrawingBrush(layers);
  }
  internal static void MoveLight(Brush brush,FrameworkElement host,System.Windows.Input.MouseEventArgs e){if(GpuAdapter.Eco)return;
   var drawing=brush as DrawingBrush;if(drawing==null||host.ActualWidth<1||host.ActualHeight<1)return;
   var point=e.GetPosition(host);
   var glow=(RadialGradientBrush)((GeometryDrawing)((DrawingGroup)drawing.Drawing).Children[1]).Brush;
   glow.Center=glow.GradientOrigin=new Point(point.X/host.ActualWidth,point.Y/host.ActualHeight);
  }
 }
}