using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Moment {
public partial class MainWindow {
 // ---- 侧栏闲置自动隐藏 ----
 DispatcherTimer railIdleTimer;
 bool railHidden;
 bool railAutoHideInstalled;
 double railExpandedWidth=RailWidth;
 const double RailRevealZone=18;

 void InstallRailAutoHide(){
  if(railAutoHideInstalled||railHost==null)return;
  railAutoHideInstalled=true;
  railIdleTimer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher);
  railIdleTimer.Tick+=(s,e)=>{if(CanHideRail())HideRail();};
  root.PreviewMouseMove+=(s,e)=>RailActivity();
  root.PreviewMouseDown+=(s,e)=>RailActivity();
  root.PreviewMouseWheel+=(s,e)=>RailActivity();
  root.PreviewKeyDown+=(s,e)=>RevealRail();
  windowSurface.PreviewMouseMove+=(s,e)=>{
   RailActivity();
   if(railHidden&&e.GetPosition(windowSurface).X<root.Margin.Left+RailRevealZone)RevealRail();
  };
  Loaded+=(s,e)=>ConfigureRailAutoHide();
  IsVisibleChanged+=(s,e)=>ConfigureRailAutoHide();
 }

 void ConfigureRailAutoHide(){
  if(railIdleTimer==null)return;
  double seconds=preferences==null?0:RailAutoHide.Seconds(preferences.RailAutoHideSeconds);
  railIdleTimer.Stop();
  if(!IsVisible){if(railHidden)ShowRail();return;}
  if(seconds<=0){if(railHidden)ShowRail();return;}
  railIdleTimer.Interval=TimeSpan.FromSeconds(seconds);
  railIdleTimer.Start();
 }

 bool CanHideRail(){
  if(!IsVisible||railHost==null||railHidden||!railIdleTimer.IsEnabled)return false;
  if(folderDrawerOpen||folderDrawer!=null&&folderDrawer.IsMouseOver)return false;
  if(railHost.IsMouseOver||navigation!=null&&navigation.IsMouseOver)return false;
  if(folderActionsPopup!=null&&folderActionsPopup.IsOpen)return false;
  var focused=Keyboard.FocusedElement as FrameworkElement;if(focused!=null&&railHost.IsAncestorOf(focused))return false;
  return true;
 }

 void RailActivity(){
  if(railIdleTimer==null)return;
  railIdleTimer.Stop();
  double seconds=preferences==null?0:RailAutoHide.Seconds(preferences.RailAutoHideSeconds);
  if(seconds>0&&IsVisible)railIdleTimer.Start();
 }

 void RevealRail(){if(railHidden)ShowRail();RailActivity();}

 void HideRail(){
  if(railHidden)return;
  if(folderDrawerOpen)return;
  if(root.ColumnDefinitions[0].Width.Value>1)railExpandedWidth=root.ColumnDefinitions[0].Width.Value;
  railHidden=true;
  railIdleTimer.Stop();
  root.ColumnDefinitions[0].Width=new GridLength(0);
  railHost.Visibility=Visibility.Collapsed;
  if(Interaction.Enabled&&navigation!=null){
   var shift=new TranslateTransform();navigation.RenderTransform=shift;
   shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,-railExpandedWidth,TimeSpan.FromMilliseconds(240)){FillBehavior=FillBehavior.Stop});
  }
  root.UpdateLayout();ResizeCards();
 }

 void ShowRail(){
  if(!railHidden)return;
  railHidden=false;
  double width=railExpandedWidth>0?railExpandedWidth:RailWidth;
  root.ColumnDefinitions[0].Width=new GridLength(width);
  railHost.Visibility=Visibility.Visible;
  if(Interaction.Enabled&&navigation!=null){
   var shift=new TranslateTransform();navigation.RenderTransform=shift;
   shift.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-width,0,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
  }
  root.UpdateLayout();ResizeCards();
  RailActivity();
 }
}
internal static class RailAutoHide {
 internal static double Seconds(double value){return double.IsNaN(value)||double.IsInfinity(value)?0:Math.Max(0,Math.Min(3600,value));}
}
}
