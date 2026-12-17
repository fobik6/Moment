using System;
using System.IO;
using System.Xml;
using System.Xml.Serialization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
namespace Moment {
 public sealed class MomentPalette {
  public string Name,DayInk,DayBase,NightInk,NightBase;
  public MomentPalette(){}
  internal MomentPalette(string name,string a,string b,string c,string d){
   Name=name;DayInk=a;DayBase=b;NightInk=c;NightBase=d;
  }
  internal void Validate(){
   if(string.IsNullOrWhiteSpace(Name)||Name.Length>32)throw new FormatException();
   foreach(string value in new[]{DayInk,DayBase,NightInk,NightBase}){
    if(value==null||value.Length!=7)throw new FormatException();
    SettingsWindow.ValidateColor(value);
   }
  }
  internal static MomentPalette Import(string file){
   using(var reader=XmlReader.Create(file,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8192})){
    var p=(MomentPalette)new XmlSerializer(typeof(MomentPalette)).Deserialize(reader);p.Validate();return p;
   }
  }
  internal void Export(string file){
   Validate();using(var stream=File.Create(file))new XmlSerializer(typeof(MomentPalette)).Serialize(stream,this);
  }
 }
 public partial class SettingsWindow {
  readonly UniformGrid paletteGrid=new UniformGrid{Columns=3};
  readonly List<MomentPalette> palettes=new List<MomentPalette>();
  readonly StackPanel editor=new StackPanel();
  readonly TextBox paletteName=new TextBox{MaxLength=32,Padding=new Thickness(6,3,6,3)};
  readonly TextBlock paletteStatus=new TextBlock{Foreground=UiTheme.Muted,Margin=new Thickness(0,5,0,10),TextWrapping=TextWrapping.Wrap};
  TextBox dayInk,dayBase;
  bool loadingPalette;
  Action showThemes;
  static Color BlendColor(Color a,Color b,double t){return Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));}
  sealed class EditorialOrbElement : FrameworkElement {
   readonly Color ink, paper;
   readonly bool day, isLightUi;
   public EditorialOrbElement(Color ink, Color paper, bool day, bool isLightUi) {
    this.ink = ink; this.paper = paper; this.day = day; this.isLightUi = isLightUi;
    Width = 58; Height = 58; SnapsToDevicePixels = false;
   }
   protected override void OnRender(DrawingContext dc) {
    double w = ActualWidth > 0 ? ActualWidth : 58;
    double h = ActualHeight > 0 ? ActualHeight : 58;
    double cx = w * 0.5, cy = h * 0.5;
    double outerR = Math.Min(w, h) * 0.5 - 0.75;
    double fillR = outerR - 1.75;

    // 1. Perfect anti-aliased circular clip for the multi-tone editorial mesh
    dc.PushClip(new EllipseGeometry(new Point(cx, cy), fillR, fillR));
    var bounds = new Rect(cx - fillR, cy - fillR, fillR * 2, fillR * 2);

    // Base silk wash
    var baseEnd = day ? BlendColor(paper, ink, 0.16) : BlendColor(paper, Color.FromRgb(6, 8, 14), 0.52);
    dc.DrawRectangle(new LinearGradientBrush(paper, baseEnd, 135), null, bounds);

    // Primary color bloom (off-center top-right, rich silk diffusion)
    var b1 = new RadialGradientBrush {
     Center = new Point(day ? 0.68 : 0.58, day ? 0.28 : 0.40),
     GradientOrigin = new Point(day ? 0.68 : 0.58, day ? 0.28 : 0.40),
     RadiusX = 0.82, RadiusY = 0.82
    };
    b1.GradientStops.Add(new GradientStop(Color.FromArgb(day ? (byte)235 : (byte)220, ink.R, ink.G, ink.B), 0.0));
    b1.GradientStops.Add(new GradientStop(Color.FromArgb(day ? (byte)135 : (byte)108, ink.R, ink.G, ink.B), 0.48));
    b1.GradientStops.Add(new GradientStop(Color.FromArgb(0, ink.R, ink.G, ink.B), 1.0));
    dc.DrawRectangle(b1, null, bounds);

    // Secondary soft mist bloom (bottom-left)
    var mist = day ? BlendColor(paper, Colors.White, 0.72) : BlendColor(ink, paper, 0.50);
    var b2 = new RadialGradientBrush {
     Center = new Point(0.22, 0.82), GradientOrigin = new Point(0.22, 0.82),
     RadiusX = 0.74, RadiusY = 0.74
    };
    b2.GradientStops.Add(new GradientStop(Color.FromArgb(day ? (byte)205 : (byte)110, mist.R, mist.G, mist.B), 0.0));
    b2.GradientStops.Add(new GradientStop(Color.FromArgb(0, mist.R, mist.G, mist.B), 1.0));
    dc.DrawRectangle(b2, null, bounds);
    dc.Pop();

    // 2. Crisp white inner bezel ring + whisper-thin outer hairline (zero clipping!)
    var innerPen = new Pen(new SolidColorBrush(isLightUi ? Color.FromArgb(242, 255, 255, 255) : Color.FromArgb(84, 255, 255, 255)), 1.6);
    dc.DrawEllipse(null, innerPen, new Point(cx, cy), fillR + 0.7, fillR + 0.7);
    var outerPen = new Pen(new SolidColorBrush(isLightUi ? Color.FromArgb(30, 15, 23, 42) : Color.FromArgb(42, 255, 255, 255)), 1.0);
    dc.DrawEllipse(null, outerPen, new Point(cx, cy), outerR, outerR);
   }
  }
  static UIElement BuildEditorialOrb(string ink,string paper,bool day){
   return new EditorialOrbElement(ValidateColor(ink),ValidateColor(paper),day,UiTheme.IsLight);
  }
  static ControlTemplate CleanFlatButtonTemplate(){
   return (ControlTemplate)UiTheme.ParseMarkup("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'><Border Name='bg' Background='Transparent' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bg' Property='Opacity' Value='0.82'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='bg' Property='Opacity' Value='0.65'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
  }
  static Button PaletteButton(string label,Action action){
   var b=MainWindow.Button(label,action,false);b.Tag=null;b.Margin=new Thickness(2);b.Padding=new Thickness(8,5,8,5);b.BorderThickness=new Thickness(0);b.Background=Brushes.Transparent;
   b.Foreground=UiTheme.Text;b.FontSize=12;return b;
  }
  void ApplyPair(MomentPalette p,int side){
   loadingPalette=true;
   if(side!=2){dayInk.Text=p.DayInk;dayBase.Text=p.DayBase;}
   if(side!=1){accent.Text=p.NightInk;background.Text=p.NightBase;}
   loadingPalette=false;
   paletteStatus.Text=p.Name+"  ·  "+(side==1?T("已选为浅色主题","Light selected"):side==2?T("已选为深色主题","Dark selected"):T("已选用于浅色和深色","Selected for both modes"));
   RefreshPalettes();
  }
  void RefreshPalettes(){
   paletteGrid.Children.Clear();
   foreach(var item in palettes){
    var p=item;
    var body=new StackPanel();
    var swatches=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
    for(int n=1;n<=2;n++){
     int side=n;bool day=n==1;
     string color=day?p.DayInk:p.NightInk,baseHex=day?p.DayBase:p.NightBase;
     bool selected=String.Equals(color,day?dayInk.Text:accent.Text,StringComparison.OrdinalIgnoreCase)&&String.Equals(baseHex,day?dayBase.Text:background.Text,StringComparison.OrdinalIgnoreCase);
     var b=PaletteButton("",()=>ApplyPair(p,side));b.Padding=new Thickness(0);b.Template=CleanFlatButtonTemplate();b.Margin=new Thickness(3,0,3,0);
     b.ToolTip=p.Name+" · "+(day?T("浅色模式","Light mode"):T("深色模式","Dark mode"));
     System.Windows.Automation.AutomationProperties.SetName(b,b.ToolTip.ToString());
     System.Windows.Automation.AutomationProperties.SetItemStatus(b,selected?T("已选","Selected"):"");
     var orb=new Grid{Width=70,Height=70,UseLayoutRounding=false,SnapsToDevicePixels=false};
     orb.Children.Add(new Border{CornerRadius=new CornerRadius(35),BorderThickness=new Thickness(2),BorderBrush=selected?MainWindow.LabelAccent:Brushes.Transparent,Padding=new Thickness(4),Child=BuildEditorialOrb(color,baseHex,day)});
     if(selected){
      var mark=new System.Windows.Shapes.Path{Width=11,Height=11,Stretch=Stretch.Uniform,Stroke=UiTheme.Text,StrokeThickness=1.35,Data=Geometry.Parse(day?"M5 0 V2 M5 8 V10 M0 5 H2 M8 5 H10 M2 2 L2.7 2.7 M7.3 7.3 L8 8 M2 8 L2.7 7.3 M7.3 2.7 L8 2 M2.7 5 A2.3 2.3 0 1 0 7.3 5 A2.3 2.3 0 1 0 2.7 5":"M4 1 A5 5 0 1 0 10 7 A5 5 0 0 1 4 1 Z")};
      orb.Children.Add(new Border{Background=UiTheme.Surface,BorderBrush=new SolidColorBrush(UiTheme.IsLight?Color.FromArgb(30,15,23,42):Color.FromArgb(50,255,255,255)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Width=20,Height=20,RenderTransform=new TranslateTransform(2,2),Child=mark,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom});
     }
     b.Content=orb;swatches.Children.Add(b);
    }
    body.Children.Add(new Viewbox{Child=swatches,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,HorizontalAlignment=HorizontalAlignment.Center});
    var line=new DockPanel{Margin=new Thickness(2,14,2,0)};
    var copy=PaletteButton("",()=>{ApplyPair(p,0);OpenEditor(p.Name+T(" 副本"," copy"));});copy.Template=CleanFlatButtonTemplate();copy.Padding=new Thickness(4);
    copy.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse("M5 5 H14 V14 H5 Z M2 10 H1 V1 H10 V2"),Stroke=UiTheme.Muted,StrokeThickness=1.2,Width=16,Height=16,Opacity=0.72};
    copy.ToolTip=T("复制并编辑","Duplicate and edit");DockPanel.SetDock(copy,Dock.Right);line.Children.Add(copy);
    var name=PaletteButton("",()=>ApplyPair(p,0));name.Template=CleanFlatButtonTemplate();name.HorizontalContentAlignment=HorizontalAlignment.Left;name.Padding=new Thickness(2,2,4,2);
    name.Content=new TextBlock{Text=p.Name,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.Medium,FontSize=14};
    name.ToolTip=p.Name+" · "+T("同时用于浅色和深色模式","Use for both modes");line.Children.Add(name);body.Children.Add(line);
    var card=new Border{Child=body,Background=SettingsGlassFill(),CornerRadius=new CornerRadius(16),Padding=new Thickness(8,18,8,12),Margin=new Thickness(6),BorderBrush=new SolidColorBrush(UiTheme.IsLight?Color.FromArgb(24,15,23,42):Color.FromArgb(32,255,255,255)),BorderThickness=new Thickness(1)};
    var menu=new ContextMenu();
    var export=new MenuItem{Header=T("导出主题","Export theme")};export.Click+=(s,e)=>{
     var dlg=new SaveFileDialog{Filter="Moment theme|*.xml",FileName="Moment-theme.xml"};
     if(dlg.ShowDialog(this)==true)try{p.Export(dlg.FileName);paletteStatus.Text=T("主题已导出","Theme exported");}catch(Exception ex){paletteStatus.Text=ex.Message;}
    };menu.Items.Add(export);
    if(palettes.IndexOf(p)>=6){
     var remove=new MenuItem{Header=T("从列表移除","Remove from list")};remove.Click+=(s,e)=>{palettes.Remove(p);RefreshPalettes();paletteStatus.Text=T("已移除，当前配色保留","Removed. Current colors retained.");};menu.Items.Add(remove);
    }
    card.ContextMenu=menu;paletteGrid.Children.Add(card);
   }
  }
  static Brush SettingsGlassFill(){return new SolidColorBrush(UiTheme.IsLight?Color.FromArgb(116,255,255,255):Color.FromArgb(66,27,32,47));}
  void OpenEditor(string name){paletteName.Text=name;editor.Visibility=Visibility.Visible;paletteName.Focus();paletteName.SelectAll();editor.BringIntoView();}
  void AddPalette(MomentPalette p){
   p.Validate();
   string original=p.Name.Trim();p.Name=original;
   int suffix=2;
   while(palettes.Exists(x=>string.Equals(x.Name,p.Name,StringComparison.OrdinalIgnoreCase)))p.Name=original.Substring(0,Math.Min(original.Length,25))+" "+suffix++;
   palettes.Add(p);ApplyPair(p,0);editor.Visibility=Visibility.Collapsed;
  }

  StackPanel BuildThemes(Preferences initial){
   var page=Page(T("主题","Themes"),T("左球设浅色，右球设深色。点击名称同时应用，右键可导出。","Left for light, right for dark. Select a name for both. Right-click to export."));
   palettes.AddRange(new[]{
    new MomentPalette(T("映集","Moment"),"#007AFF","#F2F2F7","#007AFF","#000000"),
    new MomentPalette(T("春樱","Sakura"),"#C83975","#FFF1F5","#FF81AF","#2C1323"),
    new MomentPalette(T("青岚","Grove"),"#087961","#E8F5EE","#61D6AF","#0D241F"),
    new MomentPalette(T("潮汐","Tide"),"#096EAF","#E5F4FD","#60C8FF","#0D2035"),
    new MomentPalette(T("秋焰","Ember"),"#B4501C","#FFF1E5","#FFA468","#301B15"),
    new MomentPalette(T("暮紫","Iris"),"#7044CA","#F3EFFF","#BC99FF","#211930")});
   if(initial.Themes!=null)foreach(var p in initial.Themes)if(p!=null){try{p.Validate();palettes.Add(p);}catch(FormatException){}}
   var tools=new WrapPanel();
   var create=PaletteButton(T("＋ 创建主题","Create theme"),()=>OpenEditor(""));
   create.Background=MainWindow.AccentTint(30);tools.Children.Add(create);
   tools.Children.Add(PaletteButton(T("导入主题","Import theme"),()=>{
    var dlg=new OpenFileDialog{Filter="Moment theme|*.xml"};
    if(dlg.ShowDialog(this)==true)try{AddPalette(MomentPalette.Import(dlg.FileName));}catch{paletteStatus.Text=T("无法读取，请选择映集导出的主题文件。","Choose a valid Moment theme file.");}
   }));
   tools.Children.Add(PaletteButton(T("编辑当前配色","Edit colors"),()=>OpenEditor("")));
   page.Children.Add(tools);
   paletteStatus.Text=T("调整后点击「保存并应用」生效。","Save to apply your selection.");page.Children.Add(paletteStatus);
   page.Children.Add(paletteGrid);
   editor.Children.Add(MainWindow.Text(T("主题名称","Theme name"),13,UiTheme.Text));editor.Children.Add(paletteName);
   dayInk=ColorRow(editor,T("浅色 · 强调色","Light accent"),initial.LightInk);
   dayBase=ColorRow(editor,T("浅色 · 背景色","Light background"),initial.LightBase);
   accent=ColorRow(editor,T("深色 · 强调色","Dark accent"),initial.Accent);
   background=ColorRow(editor,T("深色 · 背景色","Dark background"),initial.Background);
   foreach(var field in new[]{dayInk,dayBase,accent,background})field.TextChanged+=(s,e)=>{if(!loadingPalette)RefreshPalettes();};
   var add=PaletteButton(T("添加到主题库","Add to themes"),()=>{
    try{AddPalette(new MomentPalette(paletteName.Text.Trim(),dayInk.Text.Trim(),dayBase.Text.Trim(),accent.Text.Trim(),background.Text.Trim()));paletteGrid.BringIntoView();}
    catch{paletteStatus.Text=T("请填写名称并使用 #RRGGBB 格式的颜色。","Enter a name and #RRGGBB colors.");paletteStatus.BringIntoView();}
   });add.Background=MainWindow.AccentTint(36);editor.Children.Add(add);
   editor.Visibility=Visibility.Collapsed;page.Children.Add(editor);
   RefreshPalettes();return page;
  }
  internal void VerifyThemes(string root){
   showThemes();ApplyPair(palettes[3],1);ApplyPair(palettes[5],2);
   var file=Path.Combine(root,"theme.xml");palettes[1].Export(file);AddPalette(MomentPalette.Import(file));
   ApplyPair(palettes[3],1);ApplyPair(palettes[5],2);
   var saved=ReadPreferences();saved.Save(root);var check=Preferences.Load(root);
   if(check.LightInk!=palettes[3].DayInk||check.Background!=palettes[5].NightBase||check.Themes.Length!=1)throw new Exception("Theme persistence failed");
  }
 }
}