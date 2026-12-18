using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
 internal sealed partial class SeasonalBackdrop : Grid {
  // Spring, summer, autumn, winter. Each row has two washes and a highlight.
  static readonly string[,] palette = {
   {"#EF87AB","#71C897","#FFCF83"},
   {"#409EED","#3DCBAF","#90DCFF"},
   {"#E88732","#C65943","#F9C35A"},
   {"#649EEB","#AAA1EC","#B9D1E3"}
  };

  internal static int Season(int month) {
   if(month<1 || month>12) throw new ArgumentOutOfRangeException("month");
   return (month%12+9)%12/3;
  }

  readonly int season;
  readonly TermLandscape landscape;
  internal bool Showcase;
  readonly TranslateTransform[] drift=new TranslateTransform[3];
  static readonly RenderTargetBitmap[][] shapeCache=new RenderTargetBitmap[8][];
  readonly RenderTargetBitmap[] shapes;
  readonly ParticleLayer layer;
  readonly double contrast;

  sealed class ParticleLayer : FrameworkElement {
   readonly SeasonalBackdrop owner;
   internal ParticleLayer(SeasonalBackdrop owner){this.owner=owner;}
   protected override void OnRender(DrawingContext d){owner.DrawParticles(d);}
  }

  readonly Pen ripple;
  readonly Particle[] particles;
  double time;

  sealed class Particle {
   internal double x,y,depth,phase,speed;
   internal readonly MatrixTransform transform=new MatrixTransform();
  }

  internal SeasonalBackdrop(int month,bool light,int term=-1,int blur=0) {
   IsHitTestVisible=false;
   ClipToBounds=true;
   season=term<0?Season(month):SolarDates.Season(term);

   if(term>=0)landscape=new TermLandscape(term,light);
   int key=season*2+(light?1:0);
   lock(shapeCache){
    shapes=shapeCache[key]??(shapeCache[key]=new[]{Shape(0,light),Shape(1,light),Shape(2,light)});
   }
   contrast=light ? .68 : 1;
   var random=new Random(842+season);
   particles=new Particle[new[]{38,54,34,44}[season]];
   for(int i=0;i<particles.Length;i++) {
    particles[i]=new Particle{x=random.NextDouble(),y=random.NextDouble(),depth=.48+.52*random.NextDouble(),
     phase=random.NextDouble()*Math.PI*2,speed=.8+.4*random.NextDouble()};
   }
   ripple=new Pen(new SolidColorBrush(light ? Color.FromRgb(28,124,180) : Color.FromRgb(148,226,255)),1.1);
   ripple.Freeze();
   for(int i=0;i<3;i++) {
    Color c=(Color)ColorConverter.ConvertFromString(palette[season,i]);
    var b=new RadialGradientBrush{RadiusX=(i==2 ? .62 : .82)/1.24,RadiusY=.88/1.2};
    b.GradientStops.Add(new GradientStop(c,0));
    c.A=116;
    b.GradientStops.Add(new GradientStop(c,.55));
    c.A=0;
    b.GradientStops.Add(new GradientStop(c,1));
    b.Center=b.GradientOrigin=new Point(((i==0 ? .21 : i==1 ? .91 : .32)+.12)/1.24,
      ((i==0 ? .09 : i==1 ? .69 : 1.01)+.10)/1.2);
    b.Opacity=(.26-.045*i)*(term<0?1:((term+1)%3==i?1.32:.88));
    b.Freeze();
    drift[i]=new TranslateTransform();
    var wash=new Border{Background=b,RenderTransform=drift[i],CacheMode=new BitmapCache(.5)};
    if(blur>0)wash.Effect=new System.Windows.Media.Effects.BlurEffect{Radius=GpuAdapter.Limit(blur),RenderingBias=System.Windows.Media.Effects.RenderingBias.Performance};
    Children.Add(wash);

   }
   layer=new ParticleLayer(this);
   Children.Add(layer);
   Advance(0);
  }

  static Color ColorOf(string hex) {return (Color)ColorConverter.ConvertFromString(hex);}

  RenderTargetBitmap Shape(int i,bool light) {
   var g=new DrawingVisual();
   using(var d=g.RenderOpen()) {
    d.PushTransform(new TranslateTransform(20,20));
    if(season==0) {
     var petal=Geometry.Parse("M0,11 C-5,7 -12,-4 -3,-10 Q-1,-9 0,-6 Q2,-10 4,-10 C12,-4 5,8 0,11Z");
     d.DrawGeometry(new LinearGradientBrush(ColorOf(i==0 ? "#FFF8FC" : "#FFCEDD"),
      ColorOf(light ? "#DF3977" : "#FF719E"),65),new Pen(new SolidColorBrush(ColorOf("#9FED6798")),.65),petal);
    } else if(season==1) {
     Color rain=ColorOf(light ? "#197EB9" : "#98E6FF");
     Color clear=rain;clear.A=0;
     d.DrawGeometry(new LinearGradientBrush(clear,rain,90),null,Geometry.Parse("M5,-17 L-3,16 Q-4,19 -5,16Z"));
    } else if(season==2) {
     var leaf=Geometry.Parse("M0,-14 L3,-7 6,-9 5,-2 11,-6 10,-2 14,-1 7,5 9,8 1,7 0,13 -1,13 0,7 -9,8 -7,5 -14,-1 -10,-2 -11,-6 -5,-2 -6,-9 -3,-7Z");
     d.DrawGeometry(new LinearGradientBrush(ColorOf(new[]{"#FF9356","#FFBD49","#FFE479"}[i]),
      ColorOf(new[]{"#C53624","#E46214","#DF9413"}[i]),75),null,leaf);
     d.DrawGeometry(null,new Pen(new SolidColorBrush(ColorOf("#95FFF2B9")),.7),Geometry.Parse("M0,7 L0,-9 M-8,0 L0,5 8,0"));
    } else {
     Color ice=ColorOf(light ? "#649ACA" : "#F5FCFF");
     Color clear=ice;clear.A=0;
     d.DrawEllipse(new RadialGradientBrush(ice,clear),null,new Point(),i==0 ? 7 : 5,i==0 ? 7 : 5);
     if(i!=0) {
      var arm=Geometry.Parse("M0,0 L0,-10 M-3,-7 L0,-4 3,-7");
      for(int k=0;k<6;k++) {
       d.PushTransform(new RotateTransform(k*60));
       d.DrawGeometry(null,new Pen(new SolidColorBrush(ice),1.35),arm);
       d.Pop();
      }
     }
    }
    d.Pop();
   }
   var bitmap=new RenderTargetBitmap(80,80,192,192,PixelFormats.Pbgra32);
   bitmap.Render(g);
   bitmap.Freeze();
   return bitmap;
  }

  // Overscan keeps the cached edges outside the viewport throughout the drift.
  protected override Size ArrangeOverride(Size size) {
   double w=size.Width,h=size.Height;
   for(int i=0;i<3;i++)Children[i].Arrange(new Rect(-.12*w,-.1*h,1.24*w,1.2*h));
   layer.Arrange(new Rect(size));
   UpdateLight(w,h);
   return size;
  }

  internal void Preview(double seconds) {Advance(seconds);}

  internal void Advance(double seconds) {
   time=seconds*.65;
   UpdateLight(ActualWidth,ActualHeight);
   layer.InvalidateVisual();
  }

  void UpdateLight(double w,double h) {
   double a=time*.17;
   for(int i=0;i<3;i++) {
    drift[i].X=.11*w*Math.Sin(a+i*2);
    drift[i].Y=.09*h*Math.Cos(a*.8+i);
   }
  }

  double VisibilityAt(double x,double y) {
   double dx=(x-.5)/.49,dy=(y-.5)/.46;
   double u=Math.Max(0,Math.Min(1,(Math.Sqrt(dx*dx+dy*dy)-.42)/.58));
   return contrast*(.09+.91*u*u*(3-2*u));
  }

  static double Wrap(double n,double span) {return n-span*Math.Floor(n/span);}

  void DrawParticles(DrawingContext d) {
   double w=layer.ActualWidth,h=layer.ActualHeight;
   if(landscape!=null){
    landscape.Draw(d,w,h,time,Showcase);
    if(Showcase)return;
   }
   if(w<=0 || h<=0)return;

   int count=(int)Math.Round(particles.Length*GpuAdapter.Density);
   for(int i=0;i<count;i++) {
    var p=particles[i];
    double z=p.depth,t=time*p.speed,phase=t*.83+p.phase;
    double fall=t*z*(season==1 ? 375 : season==3 ? 22 : 34);
    double x=season==1 ? -.28*fall : (season==2 ? 24 : 7)*t+(season==3 ? 13 : 32)*Math.Sin(phase);
    double angle=season==1 ? 0 : p.phase*57+t*(season==3 ? 12 : 38)+24*Math.Sin(phase);
    var m=Matrix.Identity;
    m.Scale(z*(season==0 || season==2 ? .76+.24*Math.Cos(phase) : 1),z);
    m.Rotate(angle);
    double px=Wrap(p.x*(w+44)+x,w+44)-22,py=Wrap(p.y*(h+44)+fall,h+44)-22;
    m.Translate(px,py);
    p.transform.Matrix=m;
    d.PushTransform(p.transform);
    d.PushOpacity(VisibilityAt(px/w,py/h)*z*(season==1 ? .46 : .42));
    d.DrawImage(shapes[season==3 && z<.68 ? 0 : i%3],new Rect(-16,-16,32,32));
    d.Pop();d.Pop();
    if(season==1 && i<6) {
     double life=Wrap(t*.55+p.phase,1);
     double radius=3+life*28;
     d.PushOpacity(.22*(1-life)*VisibilityAt(p.x,.38+.59*p.y));
     d.DrawEllipse(null,ripple,new Point(p.x*w,(.38+.59*p.y)*h),radius,radius*.28);
     d.Pop();
    }
   }
  }
 }

 public partial class MainWindow {
  bool seasonRendering;
  readonly System.Diagnostics.Stopwatch seasonTime=new System.Diagnostics.Stopwatch();
  SeasonalBackdrop weather;

  bool seasonInitialized,seasonClosed;
  readonly System.Windows.Threading.DispatcherTimer seasonCheck=new System.Windows.Threading.DispatcherTimer { Interval=TimeSpan.FromMinutes(1) };
  void CheckSeason() {
   int month=SolarDates.Today.Month;
   if(!preferences.Material.Season || currentTerm==SolarDates.Term(SolarDates.Today))return;
   if(weather!=null)RefreshSeason(month);
   else RefreshHeaderTheme(month);
  }

  void RefreshHeaderTheme(int month) {
   UpdateTerm();
   activeSeason=SolarDates.Season(currentTerm);
   ApplyHeaderGlassTheme(HeaderThemeService.Resolve(UiTheme.IsLight,preferences.Interface,Accent.Color,activeSeason));
  }


  void SyncSeasonClock() {
   bool run=preferences.DynamicRendering && preferences.Material.Speed>0 && !seasonClosed && weather!=null && IsVisible && WindowState!=WindowState.Minimized;
   if(run==seasonRendering)return;
   seasonRendering=run;
   if(run) {
    seasonTime.Start();
    seasonFrame.Tick+=TickSeason;
    seasonFrame.Interval=TimeSpan.FromMilliseconds(1000.0/GpuAdapter.Fps(IsActive || GpuAdapter.AppForeground(),preferences.BackgroundFps));
    seasonFrame.Start();
   } else {
    seasonFrame.Stop();
    seasonFrame.Tick-=TickSeason;
    seasonTime.Stop();
   }
  }

  readonly System.Windows.Threading.DispatcherTimer seasonFrame=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background);
  readonly System.Windows.Threading.DispatcherTimer powerCheck=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(5)};
  void CheckPower(){
   powerCheck.IsEnabled=IsVisible && !seasonClosed && WindowState!=WindowState.Minimized;
   if(!powerCheck.IsEnabled)return;
   GpuAdapter.Refresh(new System.Windows.Interop.WindowInteropHelper(this).Handle);
   TrimThumbnails(0);
  }
  void TickSeason(object sender,EventArgs e) {
   if(!preferences.DynamicRendering || weather==null){SyncSeasonClock();return;}
   double seconds=seasonTime.Elapsed.TotalSeconds;
   var interval=TimeSpan.FromMilliseconds(1000.0/GpuAdapter.Fps(IsActive || GpuAdapter.AppForeground(),preferences.BackgroundFps));
   if(seasonFrame.Interval!=interval)seasonFrame.Interval=interval;
   weather.Advance(seconds*(preferences.Material.Speed==1?.4:1));
  }

  int activeSeason;
  SeasonalBackdrop alternateWeather;
  bool weatherLight;
  void RefreshSeason(int month,bool reuse=false) {
   int previousTerm=currentTerm;
   RefreshHeaderTheme(month);
   ambient.Children.Clear();
   if(!reuse||previousTerm!=currentTerm){alternateWeather=null;weather=null;}
   if(weather!=null&&weatherLight!=UiTheme.IsLight){
    var previous=weather;weather=alternateWeather;alternateWeather=previous;
   }
   if(weather==null)weather=new SeasonalBackdrop(month,UiTheme.IsLight,currentTerm,preferences.Material.Blur);
   weatherLight=UiTheme.IsLight;
   ambient.Children.Add(weather);
  }

  void ApplySeasonalAppearance(bool modeOnly=false) {
   if(!seasonInitialized) {
    seasonInitialized=true;
    PreviewMouseMove+=(sender,args)=>MaterialStyle.MoveLight(Background,this,args);
    powerCheck.Tick+=delegate {CheckPower();};
    StateChanged+=delegate {CheckPower();SyncSeasonClock();};
    seasonCheck.Tick+=delegate {CheckSeason();};
    IsVisibleChanged+=delegate {
     SyncSeasonClock();
     CheckPower();
     seasonCheck.IsEnabled=IsVisible && !seasonClosed;
     if(seasonCheck.IsEnabled)CheckSeason();
    };
    Closed+=delegate {seasonClosed=true;powerCheck.Stop();seasonCheck.Stop();SyncSeasonClock();};
   }
   bool solid=preferences.Interface=="solid";
   bool custom=!string.IsNullOrEmpty(preferences.Image);
   var material=preferences.Material;
   bool seasonal=material.Season;
   Background=material.Backdrop(Ink.Color,preferences.DynamicRendering);

   ambient.Opacity=custom&&!solid?.7:1;
   ambient.Visibility=seasonal ? Visibility.Visible : Visibility.Collapsed;
   if(!seasonal){weather=alternateWeather=null;ambient.Children.Clear();}

   material.Apply(photoInspector,false);
   photoInspector.BorderBrush=UiTheme.Hairline;
   LiquidGlass.ApplyChrome(topBar,20,UiTheme.IsLight,true);
   LiquidGlass.ApplyChrome(bottomBar,14,UiTheme.IsLight,false);
   LiquidGlass.ApplyChrome(navigation,24,UiTheme.IsLight,true);
   LiquidGlass.ApplyChrome(folderDrawer,22,UiTheme.IsLight,true);
   material.Apply(navigation,true);material.Apply(folderDrawer,true);

   if(seasonal)RefreshSeason(SolarDates.Today.Month,modeOnly);
   else RefreshHeaderTheme(DateTime.Now.Month);
   SyncSeasonClock();
   photoInspector.BorderThickness=new Thickness(solid ? 0 : 1,0,0,0);
  }

 }
}


