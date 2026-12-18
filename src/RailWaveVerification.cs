using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace Moment {
public partial class MainWindow {
 static ScaleTransform RailFlipScale(MainWindow window,Button button){
  var glyph=window.RailGlyphOf(button);return glyph==null?null:glyph.RenderTransform as ScaleTransform;
 }
 static bool RailFlipActive(MainWindow window,Button button){
  var scale=RailFlipScale(window,button);
  return scale!=null&&scale.HasAnimatedProperties&&(double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)==1.0;
 }
 static bool RailFlipsReset(MainWindow window){
  if(window.railButtons==null)return true;
  foreach(var pair in window.railButtons){
   var scale=RailFlipScale(window,pair.Value);
   if(scale!=null&&(scale.HasAnimatedProperties||Math.Abs(scale.ScaleX-1)>0.001||Math.Abs(scale.ScaleY-1)>0.001))return false;
  }
  return true;
 }
 static bool RailTipMatches(Button button,string label){
  var tip=button==null?null:button.ToolTip as ToolTip;
  if(tip==null || (tip.Content as string)!=label || tip.Placement!=System.Windows.Controls.Primitives.PlacementMode.Right)return false;
  tip.ApplyTemplate();
  if(VisualTreeHelper.GetChildrenCount(tip)!=1)return false;
  var frame=VisualTreeHelper.GetChild(tip,0) as Border;
  if(frame==null || !(frame.Child is ContentPresenter) || tip.HasDropShadow)return false;
  var background=frame.Background as SolidColorBrush;
  var outline=frame.BorderBrush as SolidColorBrush;
  return frame.CornerRadius==new CornerRadius(10) && frame.Padding==new Thickness(12,6,12,6)
   && background!=null && background.Color==UiTheme.Brush("#F52C2C2E").Color
   && outline!=null && outline.Color==UiTheme.Brush("#3B5447").Color;
 }
 static void VerifyIconRailSync(MainWindow window){
  string oldLanguage=window.preferences.Language;string oldMode=window.preferences.VisualMode;
  try{
   VerifyIconRail(window);
   if(!RailTipMatches(window.settingsRail,"设置"))throw new Exception("Icon rail capsule tooltip missing or not themed");
   window.preferences.Language="en-US";window.ApplyAppearance();
   if(!RailTipMatches(window.settingsRail,"Settings"))throw new Exception("Icon rail capsule did not sync language");
   window.preferences.VisualMode="light";window.ApplyAppearance();
   if(!RailTipMatches(window.settingsRail,"Settings")||!UiTheme.IsLight)throw new Exception("Icon rail capsule did not sync light theme");
   window.photoRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
   VerifyIconRail(window);
   if(window.filter!="照片")throw new Exception("Icon rail navigation failed");
   foreach(var pair in window.railButtons){
    if(!RailTipMatches(pair.Value,window.RailActionTitle(pair.Key)))throw new Exception("Selection refresh clobbered icon rail capsule tooltip: "+pair.Key);
   }
   window.preferences.Language="zh-CN";window.ApplyAppearance();
   if(!RailTipMatches(window.settingsRail,"设置"))throw new Exception("Icon rail capsule did not restore Chinese labels");
   window.preferences.Language="en-US";window.preferences.VisualMode="dark";window.ApplyAppearance();
   if(!RailTipMatches(window.settingsRail,"Settings")||UiTheme.IsLight)throw new Exception("Icon rail capsule did not follow dark theme");
   VerifyIconRail(window);
  }finally{
   window.preferences.Language=oldLanguage;window.preferences.VisualMode=oldMode;window.ShowRailHome();window.preferences.Feedback=false;window.ApplyAppearance();
  }
  VerifyIconRail(window);
 }
 static void VerifyRailWave(MainWindow window,FrameworkElement host,string root){
  window.preferences.Feedback=true;window.ApplyAppearance();int overlays=window.railHost.Children.Count;
  window.allNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  window.photoRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.railWave.Running||window.railWave.IsHitTestVisible||window.filter!="照片")throw new Exception("Rail click should flip the icon without starting the legacy wave overlay");
  VerifyIconRail(window);
  var glyph=window.RailGlyphOf(window.photoRail);
  var photoScale=RailFlipScale(window,window.photoRail);
  if(glyph==null||photoScale==null||!photoScale.HasAnimatedProperties||(double)photoScale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)!=1.0||Math.Abs(glyph.RenderTransformOrigin.X-0.5)>0.001||Math.Abs(glyph.RenderTransformOrigin.Y-0.5)>0.001)throw new Exception("Rail click did not start centered icon flip animation");
  window.favoriteNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  window.folderRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(!window.folderRailSelected||window.favorites||window.filter!="全部"||window.railHost.Children.Count!=overlays)throw new Exception("Rapid navigation accumulated overlays or stale selection");
  if(!RailFlipActive(window,window.folderRail))throw new Exception("Rapid navigation lost icon flip feedback");
  window.Refresh();if(!RailFlipActive(window,window.folderRail))throw new Exception("Refresh interrupted icon flip feedback");
  // Hidden windows do not produce render frames; the legacy overlay must still stay idle.
  var frame=new DispatcherFrame();var timeout=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(850)};timeout.Tick+=(s,e)=>{timeout.Stop();frame.Continue=false;};timeout.Start();Dispatcher.PushFrame(frame);
  if(window.railWave.Running)throw new Exception("Legacy wave overlay started during icon flip navigation");
  window.CancelRailTransitions();
  if(!RailFlipsReset(window)||window.railWave.Running)throw new Exception("CancelRailTransitions did not reset icon flip transforms");
  window.allNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.filter!="全部"||window.recentOnly||!RailFlipActive(window,window.allNav))throw new Exception("Home navigation failed");
  VerifyIconRail(window);
  window.CancelRailTransitions();
  window.folderRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.folderDrawerOpen||!RailFlipActive(window,window.folderRail)||window.railWave.Running)throw new Exception("Folder action lost flip feedback");
  window.preferences.Feedback=false;window.ApplyAppearance();
  if(window.railWave.Running||window.mainView.Opacity!=1||!RailFlipsReset(window))throw new Exception("Disabling feedback left active flip or dim content");
  window.allNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));window.photoRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.filter!="照片"||window.mainView.Opacity!=1||!RailFlipsReset(window)||RailFlipActive(window,window.photoRail))throw new Exception("Quiet navigation still animates or fails to switch");
  window.preferences.Feedback=true;window.ApplyAppearance();window.favoriteNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(!RailFlipActive(window,window.favoriteNav))throw new Exception("Re-enabling feedback did not restore icon flip");
  window.CancelRailTransitions();
  if(!RailFlipsReset(window))throw new Exception("CancelRailTransitions left an active icon flip");
  Interaction.Enabled=false;window.UpdateRailSelection();Interaction.Enabled=true;
  double from=window.allNav.TranslatePoint(new Point(0,window.allNav.ActualHeight/2),window.railHost).Y;
  double to=window.favoriteNav.TranslatePoint(new Point(0,window.favoriteNav.ActualHeight/2),window.railHost).Y;
  foreach(double progress in new[]{.18,.45,.72}){window.railWave.Preview(from,to,LabelAccent.Color,progress);SettingsVerification.Render(host,1200,820,Path.Combine(root,"navigation-wave-"+progress.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+".png"));}
  window.railWave.Play(to,from,LabelAccent.Color);window.railWave.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));if(window.railWave.Running)throw new Exception("Unloaded wave retained rendering listener");
  window.preferences.Feedback=false;window.ApplyAppearance();window.ShowRailHome();
  VerifyIconRailSync(window);
  File.WriteAllText(Path.Combine(root,"navigation-wave-tests.txt"),"PASS: click flips icon without starting legacy wave overlay, centered icons without inline labels, rapid navigation shows latest selection and reuses overlay, refresh preserves flip, cancel resets flip transforms, folder action feedback, disabling feedback clears flip and content fade, quiet navigation works immediately, deterministic wave frames, unload cleanup, rail capsule tooltips sync language/theme/selection.");
 }
}
}
