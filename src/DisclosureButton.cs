using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
namespace Moment {
// A borderless disclosure control with a consistent vector stroke at every DPI.
internal sealed class DisclosureButton:Button {
 internal static Path Arrow(Button owner,string data) {
  var arrow=new Path {Width=12,Height=12,Data=Geometry.Parse(data),StrokeThickness=1.7,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
   StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
  arrow.SetBinding(Shape.StrokeProperty,new Binding("Foreground"){Source=owner});
  return arrow;
 }
 static ControlTemplate feedbackTemplate,quietTemplate;
 readonly RotateTransform rotation=new RotateTransform();
 bool? expanded;
 internal static void ResetTemplates(){feedbackTemplate=quietTemplate=null;}
 internal DisclosureButton(Action toggle){
  Width=28;Height=28;Padding=new Thickness(0);Margin=new Thickness(0);
  Background=Brushes.Transparent;BorderThickness=new Thickness(0);Foreground=UiTheme.Muted;
  Cursor=Cursors.Hand;FocusVisualStyle=null;Template=TemplateForFeedback();
  var chevron=new Path{Width=16,Height=16,Data=Geometry.Parse("M 3,6 L 8,11 L 13,6"),StrokeThickness=1.5,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,RenderTransformOrigin=new Point(.5,.5),RenderTransform=rotation,IsHitTestVisible=false};
  chevron.SetBinding(Shape.StrokeProperty,new Binding("Foreground"){Source=this});Content=chevron;
  Click+=(s,e)=>toggle();
 }
 internal static ControlTemplate TemplateForFeedback(){
  string markup=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='surface' CornerRadius='8' Background='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers>{HOVER}<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='Background' Value='#2D443B'/><Setter Property='Foreground' Value='#D5EEE2'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.35'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";
  if(Interaction.Enabled){if(feedbackTemplate==null)feedbackTemplate=(ControlTemplate)UiTheme.ParseMarkup(markup.Replace("{HOVER}","<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Background' Value='#283D36'/><Setter Property='Foreground' Value='#CFE8DC'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='surface' Property='Background' Value='#344E43'/><Setter TargetName='surface' Property='Opacity' Value='0.75'/></Trigger>"));return feedbackTemplate;}
  if(quietTemplate==null)quietTemplate=(ControlTemplate)UiTheme.ParseMarkup(markup.Replace("{HOVER}",""));return quietTemplate;
 }
 internal void SetExpanded(bool value){
  double target=value?180:0;
  if(!Interaction.Enabled||!expanded.HasValue){rotation.BeginAnimation(RotateTransform.AngleProperty,null);rotation.Angle=target;}
  else if(expanded.Value!=value){double previous=rotation.Angle;rotation.Angle=target;rotation.BeginAnimation(RotateTransform.AngleProperty,new DoubleAnimation(previous,target,TimeSpan.FromMilliseconds(160)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});}
  expanded=value;
 }
}
}
