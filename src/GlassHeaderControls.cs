using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Moment {
 // Theme tokens supplied by the backend theme resolver (system light/dark + season + accent).
 internal sealed class HeaderGlassTheme {
  public Brush TrackBackground;
  public Brush TrackBorder;
  public Brush PillBackground;
  public Brush PillBorder;
  public Brush PillForeground;
  public Brush ActionBackground;
  public Brush ActionHoverBackground;
  public Brush ActionBorder;
  public Brush ActionHoverBorder;
  public Brush ActionForeground;
  public Brush InactiveForeground;
 }

 public partial class MainWindow {
  Border segTrackBorder;
  Button themeToggleButton;
  System.Windows.Shapes.Path themeToggleIcon;
  TextBlock themeToggleText;
  HeaderGlassTheme activeHeaderGlass;
  static ControlTemplate headerGlassTemplate;

  // Dynamic glassmorphism button template: translucent surface, top specular sheen,
  // smooth hover wash, and crisp pressed feedback without harsh focus rectangles.
  static ControlTemplate HeaderGlassButtonTemplate() {
   if (headerGlassTemplate != null) return headerGlassTemplate;
   string xaml =
    @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
    @"xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
    @"<Border x:Name='surface' CornerRadius='14' Background='{TemplateBinding Background}' " +
    @"BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' " +
    @"SnapsToDevicePixels='True' RenderTransformOrigin='0.5,0.5'>" +
    @"<Grid ClipToBounds='True'>" +
    @"<Border x:Name='sheen' Height='10' VerticalAlignment='Top' CornerRadius='13,13,0,0' IsHitTestVisible='False' Opacity='0.18'>" +
    @"<Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>" +
    @"<GradientStop Color='#40FFFFFF' Offset='0'/><GradientStop Color='#00FFFFFF' Offset='1'/>" +
    @"</LinearGradientBrush></Border.Background></Border>" +
    @"<Border x:Name='wash' CornerRadius='13' Background='#00FFFFFF' IsHitTestVisible='False'/>" +
    @"<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/>" +
    @"</Grid></Border>" +
    @"<ControlTemplate.Triggers>" +
    @"<Trigger Property='IsMouseOver' Value='True'>" +
    @"<Setter TargetName='wash' Property='Background' Value='#18FFFFFF'/>" +
    @"<Setter TargetName='sheen' Property='Opacity' Value='0.88'/>" +
    @"</Trigger>" +
    @"<Trigger Property='IsPressed' Value='True'>" +
    @"<Setter TargetName='wash' Property='Background' Value='#26FFFFFF'/>" +
    @"<Setter TargetName='surface' Property='RenderTransform'><Setter.Value><ScaleTransform ScaleX='0.965' ScaleY='0.965'/></Setter.Value></Setter>" +
    @"</Trigger>" +
    @"<Trigger Property='IsEnabled' Value='False'>" +
    @"<Setter TargetName='surface' Property='Opacity' Value='0.38'/>" +
    @"</Trigger>" +
    @"</ControlTemplate.Triggers></ControlTemplate>";
   headerGlassTemplate = (ControlTemplate)UiTheme.ParseMarkup(xaml);
   return headerGlassTemplate;
  }

  void StyleGlassActionButton(Button button) {
   if (button == null) return;
   button.Template = HeaderGlassButtonTemplate();
   button.BorderThickness = new Thickness(1);
   button.FocusVisualStyle = null;
   button.MouseEnter += (s, e) => AnimateGlassAction(button, true);
   button.MouseLeave += (s, e) => AnimateGlassAction(button, false);
  }

  static SolidColorBrush BrandInk(){return UiTheme.Brush(UiTheme.IsLight?"#214577":"#D4E7FF");}
  Button brandBadge;
  const double BrandSize=40;
  Button BuildBrandBadge(){
   var label=Text("映集",16,BrandInk());
   label.FontWeight=FontWeights.SemiBold;
   label.Margin=new Thickness(0,-1,0,0);
   label.TextWrapping=TextWrapping.NoWrap;
   label.VerticalAlignment=VerticalAlignment.Center;
   var surface=new FrameworkElementFactory(typeof(Border));
   surface.SetValue(Border.BackgroundProperty,Brushes.Transparent);
   var group=new FrameworkElementFactory(typeof(StackPanel));
   group.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
   group.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
   var icon=new FrameworkElementFactory(typeof(Image),"BrandIcon");
   icon.SetValue(Image.SourceProperty,BrandMark.Render(96,true));
   icon.SetValue(FrameworkElement.WidthProperty,BrandSize);
   icon.SetValue(FrameworkElement.HeightProperty,BrandSize);
   icon.SetValue(FrameworkElement.MarginProperty,new Thickness(0,0,(RailWidth-BrandSize)/2,0));
   icon.SetValue(RenderOptions.BitmapScalingModeProperty,BitmapScalingMode.HighQuality);
   group.AppendChild(icon);
   group.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
   surface.AppendChild(group);
   brandBadge=new Button{Content=label,Height=44,Background=Brushes.Transparent,
    BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand,
    Template=new ControlTemplate(typeof(Button)){VisualTree=surface}};
   brandBadge.Click+=(s,e)=>ShowRailHome();
   brandBadge.MouseEnter+=(s,e)=>brandBadge.Effect=new System.Windows.Media.Effects.DropShadowEffect{
    ShadowDepth=0,BlurRadius=7,Opacity=0.22,Color=Color.FromRgb(10,132,255)};
   brandBadge.MouseLeave+=(s,e)=>brandBadge.Effect=null;
   return brandBadge;
  }
  void UpdateMediaFilters(){
   foreach(var pair in filters){
    string key=pair.Key;
    pair.Value.Content=Locale.Get(key=="照片"?"图片":key);
    SelectGlassSegment(pair.Value,key==filter);
   }
  }
  void StyleGlassSegmentButton(Button button) {
   if (button == null) return;
   button.Template = HeaderGlassButtonTemplate();
   button.BorderThickness = new Thickness(1);
   button.FocusVisualStyle = null;
  }

  void AnimateGlassAction(Button button, bool hovered) {
   var theme = activeHeaderGlass;
   if (theme == null) return;
   button.Background = hovered ? theme.ActionHoverBackground : theme.ActionBackground;
   button.BorderBrush = hovered ? theme.ActionHoverBorder : theme.ActionBorder;
   button.Effect = null;
  }

  internal void ApplyHeaderGlassTheme(HeaderGlassTheme theme) {
   if (theme == null) return;
   activeHeaderGlass = theme;
   if (segTrackBorder != null) {
    segTrackBorder.Background = theme.TrackBackground;
    segTrackBorder.BorderBrush = theme.TrackBorder;
    segTrackBorder.CornerRadius = new CornerRadius(11);
    segTrackBorder.Padding = new Thickness(3);
   }
   if(brandBadge!=null){var label=(TextBlock)brandBadge.Content;label.Foreground=BrandInk();brandBadge.Effect=null;}
   UpdateMediaFilters();
   foreach (var action in new[] { libraryToggle, themeToggleButton }) {
    if (action == null) continue;
    action.Background = action.IsMouseOver ? theme.ActionHoverBackground : theme.ActionBackground;
    action.BorderBrush = action.IsMouseOver ? theme.ActionHoverBorder : theme.ActionBorder;
    action.Foreground = theme.ActionForeground;
    action.Effect = null;
   }
   if (themeToggleIcon != null) themeToggleIcon.Stroke = theme.ActionForeground;
   if (themeToggleText != null) themeToggleText.Foreground = theme.ActionForeground;
   RefreshCaptionVisuals();
   RefreshTactilePrimaryVisual();
  }

  Button BuildThemeToggleButton(Action onClick) {
   var button = Button("", onClick, false);
   button.Tag = null;
   button.Height = 30;
   button.Padding = new Thickness(12, 0, 12, 0);
   button.Margin = new Thickness(0, 0, 8, 0);
   StyleGlassActionButton(button);
   var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
   themeToggleIcon = new System.Windows.Shapes.Path {
    Width = 14,
    Height = 14,
    Stretch = Stretch.Uniform,
    StrokeThickness = 1.5,
    StrokeStartLineCap = PenLineCap.Round,
    StrokeEndLineCap = PenLineCap.Round,
    StrokeLineJoin = PenLineJoin.Round,
    Margin = new Thickness(0, 0, 6, 0),
    VerticalAlignment = VerticalAlignment.Center,
    Stroke = UiTheme.Text
   };
   themeToggleText = new TextBlock {
    FontSize = 12,
    VerticalAlignment = VerticalAlignment.Center,
    Foreground = UiTheme.Text
   };
   row.Children.Add(themeToggleIcon);
   row.Children.Add(themeToggleText);
   button.Content = row;
   return button;
  }

  internal void UpdateThemeToggleVisual(string mode, bool animate) {
   if (themeToggleButton == null || themeToggleIcon == null || themeToggleText == null) return;
   string normalized = VisualModes.Normalize(mode);
   string label;
   string geom;
   string tip;
   if (normalized == VisualModes.Light) {
    label = CategoryText("白天", "Light");
    // Sun icon
    geom = "M 8,4.5 A 3.5,3.5 0 1 0 8,11.5 A 3.5,3.5 0 1 0 8,4.5 M 8,1 L 8,2.5 M 8,13.5 L 8,15 M 1,8 L 2.5,8 M 13.5,8 L 15,8 M 3.05,3.05 L 4.1,4.1 M 11.9,11.9 L 12.95,12.95 M 12.95,3.05 L 11.9,4.1 M 4.1,11.9 L 3.05,12.95";
    tip = CategoryText("当前：白天主题（点击切换黑夜）", "Theme: Light (click for Dark)");
   } else if (normalized == VisualModes.Dark) {
    label = CategoryText("黑夜", "Dark");
    // Crescent moon icon
    geom = "M 13,9.8 A 5.5,5.5 0 1 1 6.2,3 A 4.4,4.4 0 0 0 13,9.8 Z";
    tip = CategoryText("当前：黑夜主题（点击跟随系统）", "Theme: Dark (click for System)");
   } else {
    label = CategoryText("系统", "System");
    // Contrast half-circle (system auto) icon
    geom = "M 8,1.5 A 6.5,6.5 0 1 0 8,14.5 A 6.5,6.5 0 1 0 8,1.5 M 8,1.5 L 8,14.5 M 8,4.2 L 11.2,4.2 M 8,8 L 12.4,8 M 8,11.8 L 11.2,11.8";
    tip = CategoryText("当前：跟随系统（点击切换白天）", "Theme: System (click for Light)");
   }
   themeToggleIcon.Data = Geometry.Parse(geom);
   themeToggleText.Text = label;
   themeToggleButton.ToolTip = tip;
   System.Windows.Automation.AutomationProperties.SetName(themeToggleButton, tip);
   if (animate && Interaction.Enabled) {
    themeToggleIcon.BeginAnimation(OpacityProperty, new DoubleAnimation(0.35, 1.0, TimeSpan.FromMilliseconds(180)));
   }
  }

  void SelectGlassSegment(Button button, bool active) {
   if (button == null) return;
   var theme = activeHeaderGlass;
   if (theme == null) {
    button.Background = active ? LiquidGlass.SurfaceBrush(UiTheme.IsLight) : Brushes.Transparent;
    button.BorderBrush = active ? UiTheme.Brush(UiTheme.IsLight ? "#180F172A" : "#26FFFFFF") : Brushes.Transparent;
    button.Foreground = active ? UiTheme.Text : Muted;
    button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
    button.Effect = null;
    return;
   }
   button.Background = active ? theme.PillBackground : Brushes.Transparent;
   button.BorderBrush = active ? theme.PillBorder : Brushes.Transparent;
   button.Foreground = active ? theme.PillForeground : theme.InactiveForeground;
   button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
   button.Effect = null;
   if (active && Interaction.Enabled) {
    button.BeginAnimation(OpacityProperty, new DoubleAnimation(0.76, 1.0, TimeSpan.FromMilliseconds(150)));
   }
  }
 }
}
