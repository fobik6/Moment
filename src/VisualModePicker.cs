using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Moment {
public partial class SettingsWindow {
 internal string selectedVisualMode;
 readonly Dictionary<string,Button> modeButtons=new Dictionary<string,Button>();
 internal Grid BuildVisualModePicker(string initial){
  var grid=new Grid{Margin=new Thickness(-3,2,-3,0)};foreach(var mode in new[]{"system","light","dark"}){
   grid.ColumnDefinitions.Add(new ColumnDefinition());string value=mode;var button=MainWindow.Button("",()=>SelectVisualMode(value,true),false);button.Tag=null;button.Margin=new Thickness(3);button.Padding=new Thickness(6,11,6,10);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
   var body=new StackPanel();body.Children.Add(new VisualModePreview{Mode=mode,Width=104,Height=57,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,9)});
   string label=mode=="system"?T("跟随系统","System"):mode=="light"?T("简洁模式","Minimal"):T("黑夜模式","Dark");
   body.Children.Add(new TextBlock{Text=label,FontSize=12,Foreground=UiTheme.Text,TextAlignment=TextAlignment.Center});button.Content=body;button.ToolTip=label;AutomationProperties.SetName(button,T("视觉模式：","Visual mode: ")+label);
   button.KeyDown+=(s,e)=>{if(e.Key!=Key.Left&&e.Key!=Key.Right)return;string[] modes={"system","light","dark"};int index=Array.IndexOf(modes,value);string next=modes[(index+(e.Key==Key.Right?1:2))%3];SelectVisualMode(next,true);modeButtons[next].Focus();e.Handled=true;};
   Grid.SetColumn(button,modeButtons.Count);grid.Children.Add(button);modeButtons[mode]=button;
  }SelectVisualMode(initial);return grid;
 }
 internal void SelectVisualMode(string mode){SelectVisualMode(mode,false);}
 internal void SelectVisualMode(string mode,bool animate){string next=VisualModes.Normalize(mode);bool changed=selectedVisualMode!=next;selectedVisualMode=next;foreach(var pair in modeButtons){bool active=pair.Key==selectedVisualMode;pair.Value.BorderBrush=active?MainWindow.AccentTint(105):Brushes.Transparent;pair.Value.BorderThickness=new Thickness(1);pair.Value.Background=active?MainWindow.AccentTint(26):Brushes.Transparent;AutomationProperties.SetItemStatus(pair.Value,active?T("已选择","Selected"):"");var body=pair.Value.Content as FrameworkElement;if(body!=null){body.BeginAnimation(UIElement.OpacityProperty,null);if(active&&changed&&animate&&feedback!=null&&feedback.IsChecked==true)body.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(200)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});}}}
}
internal sealed class VisualModePreview:FrameworkElement {
 internal string Mode;
 protected override void OnRender(DrawingContext dc){dc.PushClip(new RectangleGeometry(new Rect(0,0,104,57),7,7));Draw(dc,false);if(Mode!="dark"){if(Mode=="system")dc.PushClip(new RectangleGeometry(new Rect(0,0,52,57)));Draw(dc,true);if(Mode=="system")dc.Pop();}dc.Pop();}
 void Draw(DrawingContext dc,bool light){
  var background=new SolidColorBrush(light?Color.FromRgb(242,242,247):Color.FromRgb(0,0,0));var panel=new SolidColorBrush(light?Color.FromRgb(255,255,255):Color.FromRgb(28,28,30));var line=new SolidColorBrush(light?Color.FromRgb(229,229,234):Color.FromRgb(56,56,58));var accent=new SolidColorBrush(light?Color.FromRgb(0,122,255):Color.FromRgb(10,132,255));
  dc.DrawRectangle(background,null,new Rect(0,0,104,57));dc.DrawRectangle(panel,null,new Rect(0,0,22,57));dc.DrawLine(new Pen(line,.8),new Point(22,0),new Point(22,57));dc.DrawRoundedRectangle(null,new Pen(line,1),new Rect(.5,.5,103,56),7,7);
  for(int i=0;i<3;i++)dc.DrawRoundedRectangle(i==0?accent:line,null,new Rect(5,10+i*12,12,4),2,2);
  dc.DrawRoundedRectangle(accent,null,new Rect(30,9,32,3.5),1.5,1.5);dc.DrawRoundedRectangle(line,null,new Rect(30,16,56,2),1,1);
  for(int i=0;i<2;i++){dc.DrawRoundedRectangle(panel,new Pen(line,.7),new Rect(30+i*32,24,27,24),4,4);dc.DrawEllipse(null,new Pen(accent,1.1),new Point(43.5+i*32,36),5,5);}
 }
}
}
