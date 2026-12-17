using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Media3D;
using System.Windows.Media.Animation;

namespace Moment {
internal sealed partial class MusicChannel {
 readonly Border stage=new Border{CornerRadius=new CornerRadius(24),Padding=new Thickness(22,18,22,18),BorderThickness=new Thickness(1)};
 readonly Border cover=new Border{Width=88,Height=88,CornerRadius=new CornerRadius(20)};
 readonly TextBlock eyebrow=MainWindow.Text("MOMENT / MUSIC",10,UiTheme.Muted),label=MainWindow.Text("音乐频道",25,UiTheme.Text);
 readonly TextBlock clock=new TextBlock{Text="0:00 / --:--",FontFamily=new FontFamily("Segoe UI"),FontSize=14,VerticalAlignment=VerticalAlignment.Center};
 readonly Slider volume=new Slider{Minimum=0,Maximum=1,Value=.8,Width=100,VerticalAlignment=VerticalAlignment.Center};
 readonly Path speaker=Icon("M0 6 H4 L10 1 V17 L4 12 H0 Z M13 4 Q18 9 13 14 L12 13 Q16 9 12 5 Z",16);
 readonly Button previous,next;
 static readonly ControlTemplate transportTemplate=Pill(typeof(Button));
 static Color AccentColor{get{return MainWindow.MusicAccent;}}
 static Color SurfaceColor{get{return ((SolidColorBrush)UiTheme.Surface).Color;}}
 static SolidColorBrush Tint(Color color,byte alpha){color.A=alpha;return new SolidColorBrush(color);}
 static Color Mix(Color a,Color b,double f){
  return Color.FromRgb((byte)(a.R+(b.R-a.R)*f),(byte)(a.G+(b.G-a.G)*f),(byte)(a.B+(b.B-a.B)*f));
 }
 static Brush Contrast{get{return MainWindow.MusicContrast;}}
 static Path Icon(string data,double size){
  return new Path{Data=Geometry.Parse(data),Stretch=Stretch.Uniform,Width=size,Height=size,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
 }
 static void NameControl(Control control,string name){control.ToolTip=name;AutomationProperties.SetName(control,name);}
 static ControlTemplate Pill(Type type){
  var border=new FrameworkElementFactory(typeof(Border));
  border.SetValue(Border.CornerRadiusProperty,new CornerRadius(24));
  border.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
  var content=new FrameworkElementFactory(typeof(ContentPresenter));
  content.SetValue(ContentPresenter.ContentProperty,new TemplateBindingExtension(ContentControl.ContentProperty));
  content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
  content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
  border.AppendChild(content);
  var template=new ControlTemplate(type){VisualTree=border};
  var hover=new Trigger{Property=IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(OpacityProperty,.78));template.Triggers.Add(hover);
  return template;
 }
 static Button Transport(string name,int size,Action action){
  var button=new Button{Height=size,Width=size,Template=transportTemplate,Cursor=System.Windows.Input.Cursors.Hand};
  NameControl(button,name);button.Click+=(s,e)=>action();return button;
 }
 void PaintPlay(){
  SyncRecord();
  var glyph=Icon(playing?"M0 0 H6 V18 H0 Z M10 0 H16 V18 H10 Z":"M1 0 L17 10 L1 20 Z",18);
  if(!playing)glyph.Margin=new Thickness(3,0,0,0);
  glyph.Fill=Contrast;play.Content=glyph;NameControl(play,playing?"暂停":"播放");
 }
 void PaintRepeat(){
  bool enabled=repeat.IsChecked==true;
  repeat.Background=enabled?new SolidColorBrush(AccentColor):Tint(UiTheme.Text.Color,18);
  repeat.Foreground=enabled?Contrast:UiTheme.Text;
 }
 readonly AxisAngleRotation3D rotation=new AxisAngleRotation3D(new Vector3D(0,0,-1),0);
 bool showingRecord,mediaReady;
 void SyncRecord(){
  if(showingRecord!=(current!=null||library.Items.Count>0))PaintCover();
  bool spin=playing&&mediaReady&&!disposed;
  if(spin==rotation.HasAnimatedProperties)return;
  double angle=rotation.Angle%360;
  rotation.BeginAnimation(AxisAngleRotation3D.AngleProperty,null);
  rotation.Angle=angle;
  if(spin)rotation.BeginAnimation(AxisAngleRotation3D.AngleProperty,new DoubleAnimation(angle,angle+360,TimeSpan.FromSeconds(6)){RepeatBehavior=RepeatBehavior.Forever});
 }
 // Revolve a bevel profile around the spindle. UVs map the printed face to the disc.
 static GeometryModel3D RecordBand(double r,double z,double next,double depth,Brush paint,double gloss){
  var mesh=new MeshGeometry3D();
  for(int i=0;i<=96;i++){
   double t=i*Math.PI/48,x=Math.Cos(t),y=Math.Sin(t);
   mesh.Positions.Add(new Point3D(r*x,r*y,z));
   mesh.Positions.Add(new Point3D(next*x,next*y,depth));
   mesh.TextureCoordinates.Add(new Point(.5+.5*r*x,.5-.5*r*y));
   mesh.TextureCoordinates.Add(new Point(.5+.5*next*x,.5-.5*next*y));
   if(i==0)continue;
   int j=2*i;
   foreach(int k in new[]{j-2,j-1,j+1,j-2,j+1,j})mesh.TriangleIndices.Add(k);
  }
  mesh.Freeze();
  var material=new MaterialGroup();
  material.Children.Add(new DiffuseMaterial(paint));
  material.Children.Add(new SpecularMaterial(Tint(Colors.White,(byte)gloss),32));
  return new GeometryModel3D(mesh,material);
 }
 void PaintCover(){
  showingRecord=current!=null||library.Items.Count>0;
  cover.Background=Brushes.Transparent;
  var face=new DrawingGroup();
  bool light=UiTheme.IsLight;
  var accent=AccentColor;
  var pearl=Mix(SurfaceColor,Colors.White,light?.75:.12);
  var edge=Mix(SurfaceColor,accent,light?.33:.43);
  var ink=Mix(accent,light?Colors.Black:Colors.White,light?.16:.48);
  var faceBrush=new LinearGradientBrush{StartPoint=new Point(.12,0),EndPoint=new Point(.85,1)};
  faceBrush.GradientStops.Add(new GradientStop(pearl,0));
  faceBrush.GradientStops.Add(new GradientStop(Mix(pearl,edge,.68),.48));
  faceBrush.GradientStops.Add(new GradientStop(edge,.76));
  faceBrush.GradientStops.Add(new GradientStop(pearl,1));
  using(var dc=face.Open()){
   var center=new Point(50,50);
   dc.DrawRectangle(faceBrush,null,new Rect(0,0,100,100));
   if(showingRecord){
    var graphite=Mix(Color.FromRgb(30,34,44),accent,.12);
    var lacquer=new LinearGradientBrush(graphite,Mix(graphite,Colors.White,.20),45);
    lacquer.GradientStops.Add(new GradientStop(Mix(graphite,Colors.White,.22),.3));
    lacquer.GradientStops.Add(new GradientStop(graphite,.58));
    dc.DrawEllipse(lacquer,null,center,44,44);
    foreach(double r in new[]{26d,30,37,40})dc.DrawEllipse(null,new Pen(Tint(Colors.White,34),.85),center,r,r);
    dc.DrawEllipse(faceBrush,new Pen(Tint(Colors.White,155),1),center,21,21);
    dc.DrawEllipse(new SolidColorBrush(ink),null,new Point(50,36),2.6,2.6);
    dc.DrawEllipse(new SolidColorBrush(graphite),new Pen(Brushes.White,1),center,3.8,3.8);
   }else{
    dc.DrawEllipse(Tint(Colors.White,light?(byte)85:(byte)18),new Pen(Tint(Colors.White,125),1.2),center,37,37);
    var note=Geometry.Parse("M40 34 Q40 31 44 30 L65 26 Q69 25 69 29 V58 C69 68 52 71 52 62 C52 57 58 54 64 54 V38 L45 42 V64 C45 74 28 77 28 68 C28 63 34 60 40 60 Z");
    dc.PushTransform(new TranslateTransform(0,1.6));
    dc.DrawGeometry(Tint(Colors.White,175),null,note);
    dc.Pop();
    dc.DrawGeometry(new LinearGradientBrush(Mix(ink,Colors.White,.25),ink,65),null,note);
   }
   dc.DrawGeometry(null,new Pen(Tint(Colors.White,175),1.4),Geometry.Parse("M10 34 A43 43 0 0 1 57 7"));
  }
  var rim=new LinearGradientBrush(Mix(pearl,Colors.White,.55),edge,65);
  var body=new Model3DGroup();
  body.Children.Add(RecordBand(0,.075,.94,.075,new DrawingBrush(face),10));
  body.Children.Add(RecordBand(.94,.075,.985,.055,rim,145));
  body.Children.Add(RecordBand(.985,.055,1,.015,rim,180));
  body.Children.Add(RecordBand(1,.015,1,-.048,rim,90));
  body.Children.Add(RecordBand(1,-.048,.96,-.07,rim,70));
  if(showingRecord)body.Transform=new RotateTransform3D(rotation);
  var scene=new Model3DGroup();
  scene.Children.Add(new AmbientLight(Color.FromRgb(169,169,169)));
  scene.Children.Add(new DirectionalLight(Color.FromRgb(114,114,114),new Vector3D(.45,-.8,-1)));
  scene.Children.Add(new DirectionalLight(Color.FromRgb(48,48,48),new Vector3D(-1,.4,-.2)));
  scene.Children.Add(body);
  var view=new Viewport3D{IsHitTestVisible=false,Camera=new OrthographicCamera(new Point3D(.3,-1.45,5),new Vector3D(-.3,1.45,-5),new Vector3D(0,1,0),2.28)};
  view.Children.Add(new ModelVisual3D{Content=scene});
  var stack=new Grid();
  stack.Children.Add(new Ellipse{Width=74,Height=18,VerticalAlignment=VerticalAlignment.Bottom,Fill=new RadialGradientBrush(Tint(Mix(accent,Colors.Black,.45),68).Color,Tint(accent,0).Color)});
  stack.Children.Add(view);
  cover.Child=stack;
 }
 internal void RefreshTheme(){
  var accent=AccentColor;var ink=UiTheme.Text.Color;
  var glass=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,.7)};
  glass.GradientStops.Add(new GradientStop(Tint(Mix(SurfaceColor,accent,UiTheme.IsLight ? .15 : .24),222).Color,0));
  glass.GradientStops.Add(new GradientStop(Tint(SurfaceColor,196).Color,.63));
  glass.GradientStops.Add(new GradientStop(Tint(Mix(SurfaceColor,accent,.09),205).Color,1));
  stage.Background=glass;stage.BorderBrush=Tint(ink,26);
  label.Foreground=now.Foreground=UiTheme.Text;
  eyebrow.Foreground=titleCount.Foreground=message.Foreground=clock.Foreground=UiTheme.Muted;
  waveform.SetMusicColors(new SolidColorBrush(accent),Tint(Mix(ink,accent,.4),76));
  previous.Template=play.Template=next.Template=transportTemplate;
  play.Background=new SolidColorBrush(accent);
  previous.Background=next.Background=Tint(ink,20);
  var back=Icon("M0 0 H3 V16 H0 Z M4 8 L16 0 V16 Z",15);
  var forward=Icon("M0 0 L12 8 L0 16 Z M13 0 H16 V16 H13 Z",15);
  back.Fill=forward.Fill=speaker.Fill=UiTheme.Text;previous.Content=back;next.Content=forward;
  speaker.Margin=new Thickness(0,0,8,0);
  volume.Resources["MusicFill"]=play.Background;volume.Resources["MusicRest"]=Tint(ink,44);
  activeRow.Color=Tint(accent,55).Color;
  idleRow.Color=Tint(SurfaceColor,115).Color;
  PaintCover();PaintPlay();PaintRepeat();
  if(!importing&&(library.Items.Count==0||rows.Children.Count==0))RefreshList();
  else SyncRecord();
 }
 internal void VerifyStageTheme(){
  if(play.Template!=transportTemplate||previous.Template!=transportTemplate||next.Template!=transportTemplate||Background!=Brushes.Transparent||!(stage.Background is LinearGradientBrush)||
     ((SolidColorBrush)play.Background).Color!=AccentColor||titleCount.Text.Length==0||
     AutomationProperties.GetName(play)!=(playing?"暂停":"播放")||!(play.Content is Path))
   throw new Exception("Music stage theme or accessible controls lost");
 }
 static Style VolumeStyle(){
  return (Style)XamlReader.Parse(@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
<Setter Property='IsMoveToPointEnabled' Value='True'/>
<Setter Property='Template'>
<Setter.Value>
<ControlTemplate TargetType='Slider'>
<Grid Height='26' Background='Transparent'>
<Track x:Name='PART_Track' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' IsDirectionReversed='{TemplateBinding IsDirectionReversed}' Orientation='{TemplateBinding Orientation}' Value='{Binding Value,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
<Track.DecreaseRepeatButton>
<RepeatButton Command='{x:Static Slider.DecreaseLarge}' Focusable='False'>
<RepeatButton.Template>
<ControlTemplate TargetType='RepeatButton'>
<Border Height='3' CornerRadius='2' Background='{DynamicResource MusicFill}' VerticalAlignment='Center'/>
</ControlTemplate>
</RepeatButton.Template>
</RepeatButton>
</Track.DecreaseRepeatButton>
<Track.Thumb>
<Thumb Width='12' Height='12'>
<Thumb.Template>
<ControlTemplate TargetType='Thumb'>
<Ellipse Fill='{DynamicResource MusicFill}' Stroke='{DynamicResource MusicFill}' StrokeThickness='1'/>
</ControlTemplate>
</Thumb.Template>
</Thumb>
</Track.Thumb>
<Track.IncreaseRepeatButton>
<RepeatButton Command='{x:Static Slider.IncreaseLarge}' Focusable='False'>
<RepeatButton.Template>
<ControlTemplate TargetType='RepeatButton'>
<Border Height='3' CornerRadius='2' Background='{DynamicResource MusicRest}' VerticalAlignment='Center'/>
</ControlTemplate>
</RepeatButton.Template>
</RepeatButton>
</Track.IncreaseRepeatButton>
</Track>
</Grid>
</ControlTemplate>
</Setter.Value>
</Setter>
</Style>");
 }
}
}


