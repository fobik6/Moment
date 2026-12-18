using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Data;

namespace Moment {
 public partial class SettingsWindow {
  readonly System.Collections.Generic.List<Border> materialPanels=new System.Collections.Generic.List<Border>();
  void BuildSettingsFrame(DockPanel outer){
   var bar=new DockPanel{Height=48,Margin=new Thickness(20,0,14,0),LastChildFill=false};
   DockPanel.SetDock(bar,Dock.Top);outer.Children.Add(bar);
   bar.Children.Add(new Image{Source=BrandMark.Render(72,true),Width=24,Height=24,Margin=new Thickness(0,0,9,0)});
   bar.Children.Add(new TextBlock{Text=Title,FontSize=15,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,VerticalAlignment=VerticalAlignment.Center});
   var controls=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
   DockPanel.SetDock(controls,Dock.Right);bar.Children.Add(controls);
   controls.Children.Add(MainWindow.MakeCaptionButton("M2,7 H12",T("最小化","Minimize"),()=>WindowState=WindowState.Minimized,false));
   var max=MainWindow.MakeCaptionButton("M2,2 H12 V12 H2 Z",T("最大化","Maximize"),()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized,false);
   controls.Children.Add(max);
   controls.Children.Add(MainWindow.MakeCaptionButton("M2,2 L12,12 M12,2 L2,12",T("关闭","Close"),()=>Close(),true));
   StateChanged+=(s,e)=>{
    bool large=WindowState==WindowState.Maximized;
    outer.Margin=new Thickness(large?7:0);
    max.ToolTip=large?T("还原","Restore"):T("最大化","Maximize");
    ((System.Windows.Shapes.Path)max.Content).Data=Geometry.Parse(large?"M2,5 H10 V13 H2 Z M5,5 V2 H13 V10 H10":"M2,2 H12 V12 H2 Z");
   };
  }
  static void StyleSettingsScroll(ScrollViewer scroll){
   scroll.Resources.MergedDictionaries.Add((ResourceDictionary)UiTheme.ParseMarkup(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style TargetType='ScrollBar'>
     <Setter Property='MinWidth' Value='10'/><Setter Property='Width' Value='10'/><Setter Property='Foreground' Value='#808080'/>
     <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
      <Grid Background='Transparent'><Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
       <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>
       <Track.Thumb><Thumb MinHeight='28'><Thumb.Template><ControlTemplate TargetType='Thumb'>
        <Border Background='#758394' Opacity='0.46' Margin='3,1' CornerRadius='2'/>
       </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
       <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>
      </Track></Grid>
     </ControlTemplate></Setter.Value></Setter>
    </Style></ResourceDictionary>"));
  }
  static void DecorateSettingsTab(Button button,int index,string text){
   string[] shapes={
    "M10,1 A9,9 0 1 0 10,19 C15,19 9,13 14,13 H16 C22,13 19,1 10,1 Z M5,9 h.6 M9,5 h.6 M14,6 h.6",
    "M2,3 H18 Q19,3 19,5 V13 Q19,14 18,14 H2 Q1,14 1,13 V5 Q1,3 2,3 Z M10,14 V18 M6,18 H14",
    "M1,6 V4 Q1,3 3,3 H8 L10,6 H17 Q19,6 19,8 V15 Q19,17 17,17 H3 Q1,17 1,15 Z",
    "M9,2 Q10,10 17,11 Q10,12 9,19 Q8,12 1,11 Q8,10 9,2 Z M16,1 V6 M13.5,3.5 H18.5",
    "M1,10 A9,9 0 1 0 19,10 A9,9 0 1 0 1,10 M1,10 H19 M10,1 C4,5 4,15 10,19 C16,15 16,5 10,1 Z","M1 10 A6 6 0 1 0 13 10 A6 6 0 1 0 1 10 M7 10 A6 6 0 1 0 19 10 A6 6 0 1 0 7 10","M1 10 A9 9 0 1 0 19 10 A9 9 0 1 0 1 10 M10 9 V15 M10 5 V5.5","M1 4 H19 V16 H1 Z M4 8 H5 M8 8 H9 M12 8 H13 M16 8 H16.5 M6 12 H14"};
   var row=new StackPanel{Orientation=Orientation.Horizontal};
   var symbol=new System.Windows.Shapes.Path{Data=Geometry.Parse(shapes[index]),Width=20,Height=20,StrokeThickness=1.55,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Margin=new Thickness(0,0,10,0),VerticalAlignment=VerticalAlignment.Center};
   symbol.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new Binding("Foreground"){Source=button});
   row.Children.Add(symbol);row.Children.Add(new TextBlock{Text=text,VerticalAlignment=VerticalAlignment.Center});
   button.Content=row;System.Windows.Automation.AutomationProperties.SetName(button,text);
  }
 }
}