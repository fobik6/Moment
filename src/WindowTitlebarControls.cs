using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;

namespace Moment {
 public partial class MainWindow {
  Button winMinBtn, winMaxBtn, winCloseBtn, importPrimaryBtn, drawerPullHandle;
  System.Windows.Shapes.Path winMaxIcon;
  static ControlTemplate tactilePrimaryTemplate, captionButtonTemplate, drawerPullTemplate;

  // Tactile keycap primary button: top 1px specular highlight, subtle depth shadow,
  // and crisp press-down feedback.
  static ControlTemplate TactilePrimaryButtonTemplate() {
   if (tactilePrimaryTemplate != null) return tactilePrimaryTemplate;
   string xaml =
    @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
    @"xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
    @"<Border x:Name='surface' CornerRadius='10' Background='{TemplateBinding Background}' " +
    @"BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' SnapsToDevicePixels='True' RenderTransformOrigin='0.5,0.5'>" +
    @"<Grid ClipToBounds='True'>" +
    @"<Border Height='1' VerticalAlignment='Top' Margin='1,0,1,0' Background='#18FFFFFF' IsHitTestVisible='False'/>" +
    @"<Border x:Name='sheen' Height='14' VerticalAlignment='Top' CornerRadius='9,9,0,0' IsHitTestVisible='False' Opacity='0.1'>" +
    @"<Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'>" +
    @"<GradientStop Color='#80FFFFFF' Offset='0'/><GradientStop Color='#00FFFFFF' Offset='1'/>" +
    @"</LinearGradientBrush></Border.Background></Border>" +
    @"<Border x:Name='wash' CornerRadius='9' Background='#00FFFFFF' IsHitTestVisible='False'/>" +
    @"<ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
    @"</Grid></Border>" +
    @"<ControlTemplate.Triggers>" +
    @"<Trigger Property='IsMouseOver' Value='True'>" +
    @"<Setter TargetName='wash' Property='Background' Value='#18FFFFFF'/>" +
    @"<Setter TargetName='sheen' Property='Opacity' Value='0.16'/>" +
    @"</Trigger>" +
    @"<Trigger Property='IsPressed' Value='True'>" +
    @"<Setter TargetName='wash' Property='Background' Value='#22000000'/>" +
    @"<Setter TargetName='surface' Property='RenderTransform'><Setter.Value><TranslateTransform Y='1'/></Setter.Value></Setter>" +
    @"</Trigger>" +
    @"<Trigger Property='IsEnabled' Value='False'>" +
    @"<Setter TargetName='surface' Property='Opacity' Value='0.40'/>" +
    @"</Trigger>" +
    @"</ControlTemplate.Triggers></ControlTemplate>";
   tactilePrimaryTemplate = (ControlTemplate)UiTheme.ParseMarkup(xaml);
   return tactilePrimaryTemplate;
  }

  static ControlTemplate CaptionButtonTemplate() {
   if (captionButtonTemplate != null) return captionButtonTemplate;
   string xaml =
    @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
    @"xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>" +
    @"<Border x:Name='surface' CornerRadius='8' Background='{TemplateBinding Background}' SnapsToDevicePixels='True'>" +
    @"<ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>" +
    @"</Border>" +
    @"<ControlTemplate.Triggers>" +
    @"<Trigger Property='IsMouseOver' Value='True'>" +
    @"<Setter TargetName='surface' Property='Opacity' Value='0.95'/>" +
    @"</Trigger>" +
    @"</ControlTemplate.Triggers></ControlTemplate>";
   captionButtonTemplate = (ControlTemplate)UiTheme.ParseMarkup(xaml);
   return captionButtonTemplate;
  }

  internal void StyleTactilePrimaryButton(Button button) {
   if (button == null) return;
   importPrimaryBtn = button;
   button.Template = TactilePrimaryButtonTemplate();
   button.FocusVisualStyle = null;
   WindowChrome.SetIsHitTestVisibleInChrome(button, true);
   RefreshTactilePrimaryVisual();
  }

  internal void RefreshTactilePrimaryVisual() {
   if (importPrimaryBtn == null) return;
   Color c = Accent.Color;
   c.A = 240;
   var bg = new SolidColorBrush(c);
   bg.Freeze();
   importPrimaryBtn.Background = bg;
   importPrimaryBtn.BorderBrush = UiTheme.Brush(UiTheme.IsLight ? "#180F172A" : "#30FFFFFF");
   importPrimaryBtn.Foreground = AccentText();
   importPrimaryBtn.Effect = null;
  }

  UIElement BuildWindowCaptionButtons() {
   var strip = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) };
   strip.Children.Add(new Border { Width = 1, Height = 16, Margin = new Thickness(0, 0, 8, 0), Background = UiTheme.Hairline, VerticalAlignment = VerticalAlignment.Center });
   winMinBtn = MakeCaptionButton("M 2,7.5 H 12", CategoryText("最小化", "Minimize"), () => { WindowState = WindowState.Minimized; }, false);
   winMaxBtn = MakeCaptionButton("M 2.5,2.5 H 11.5 V 11.5 H 2.5 Z", CategoryText("最大化", "Maximize"), () => { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }, false);
   winMaxIcon = winMaxBtn.Content as System.Windows.Shapes.Path;
   winCloseBtn = MakeCaptionButton("M 2.5,2.5 L 11.5,11.5 M 11.5,2.5 L 2.5,11.5", CategoryText("关闭", "Close"), () => Close(), true);
   strip.Children.Add(winMinBtn);
   strip.Children.Add(winMaxBtn);
   strip.Children.Add(winCloseBtn);
   return strip;
  }

  internal static Button MakeCaptionButton(string geom, string tip, Action action, bool isClose) {
   var icon = new System.Windows.Shapes.Path {
    Width = 11,
    Height = 11,
    Stretch = Stretch.Uniform,
    StrokeThickness = 1.35,
    StrokeStartLineCap = PenLineCap.Round,
    StrokeEndLineCap = PenLineCap.Round,
    Data = Geometry.Parse(geom),
    Stroke = UiTheme.Text
   };
   var btn = new Button {
    Width = 30,
    Height = 28,
    Margin = new Thickness(2, 0, 0, 0),
    Background = Brushes.Transparent,
    BorderThickness = new Thickness(0),
    Template = CaptionButtonTemplate(),
    Content = icon,
    ToolTip = tip,
    Cursor = System.Windows.Input.Cursors.Hand,
    FocusVisualStyle = null
   };
   WindowChrome.SetIsHitTestVisibleInChrome(btn, true);
   btn.Click += (s, e) => action();
   btn.MouseEnter += (s, e) => {
    btn.Background = isClose ? new SolidColorBrush(Color.FromRgb(220, 53, 69)) : (UiTheme.IsLight ? new SolidColorBrush(Color.FromArgb(24, 24, 24, 27)) : new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)));
    if (isClose) icon.Stroke = Brushes.White;
   };
   btn.MouseLeave += (s, e) => {
    btn.Background = Brushes.Transparent;
    icon.Stroke = UiTheme.Text;
   };
   return btn;
  }

  internal void RefreshCaptionVisuals() {
   if (winMaxIcon != null) {
    winMaxBtn.ToolTip = WindowState == WindowState.Maximized ? CategoryText("还原", "Restore") : CategoryText("最大化", "Maximize");
    winMaxIcon.Data = Geometry.Parse(WindowState == WindowState.Maximized
     ? "M 4,2.5 H 11.5 V 10 M 2.5,4.5 H 10 V 12 H 2.5 Z"
     : "M 2.5,2.5 H 11.5 V 11.5 H 2.5 Z");
   }
   foreach (var b in new[] { winMinBtn, winMaxBtn, winCloseBtn }) {
    if (b == null) continue;
    var p = b.Content as System.Windows.Shapes.Path;
    if (p != null && !b.IsMouseOver) p.Stroke = UiTheme.Text;
   }
   RefreshDrawerPullHandle();
  }

  internal sealed class SidebarHandle : Button {
   readonly System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path {
    Width=20, Height=20, StrokeThickness=1.55, StrokeLineJoin=PenLineJoin.Round,
    StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round
   };
   public SidebarHandle(){
    Width=32; Height=36; VerticalAlignment=VerticalAlignment.Center;
    FocusVisualStyle=null; Cursor=System.Windows.Input.Cursors.Hand;
    Template=DrawerPullTemplate(); Content=icon;
    icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=this});
   }
   public void Sync(bool open){
    Foreground=UiTheme.Muted;

    Background=DocumentTint(LabelAccent.Color,UiTheme.IsLight?.13:.22);
    icon.Data=Geometry.Parse("M4,3 H16 Q19,3 19,6 V14 Q19,17 16,17 H4 Q1,17 1,14 V6 Q1,3 4,3 Z M7,3 V17 "+
     (open?"M14.5,7 L11.5,10 L14.5,13":"M11.5,7 L14.5,10 L11.5,13"));
   }
  }

  static ControlTemplate DrawerPullTemplate() {
   if(drawerPullTemplate!=null)return drawerPullTemplate;
   string xaml=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
    <Grid Background='Transparent'>
     <Border x:Name='tint' CornerRadius='9' Background='{TemplateBinding Background}' Opacity='0'/>
     <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
    </Grid>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='tint' Property='Opacity' Value='0.7'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='tint' Property='Opacity' Value='1'/></Trigger>
     <Trigger Property='IsPressed' Value='True'><Setter TargetName='tint' Property='Opacity' Value='1'/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate>";
   drawerPullTemplate=(ControlTemplate)UiTheme.ParseMarkup(xaml);
   return drawerPullTemplate;
  }

  Button BuildDrawerPullHandle() {
   var btn=new SidebarHandle{HorizontalAlignment=HorizontalAlignment.Left};
   btn.Click += (s, e) => ToggleTagDrawerOnly();
   drawerPullHandle = btn;
   RefreshDrawerPullHandle();
   return btn;
  }

  internal void RefreshDrawerPullHandle() {
   if (drawerPullHandle == null) return;
   bool enabled = (preferences == null || preferences.TagDrawerEnabled) && IsTagPageActive();
   drawerPullHandle.Visibility = enabled ? Visibility.Visible : Visibility.Collapsed;
   ((SidebarHandle)drawerPullHandle).Sync(folderDrawerOpen);
   drawerPullHandle.ToolTip = folderDrawerOpen ? CategoryText("收起标签面板 · Esc", "Close tag drawer · Esc") : CategoryText("展开标签面板", "Open tag drawer");
   System.Windows.Automation.AutomationProperties.SetName(drawerPullHandle, drawerPullHandle.ToolTip.ToString());
  }
 }
}
