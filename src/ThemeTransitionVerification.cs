using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace Moment {
public partial class SettingsWindow {
 internal static void VerifyModeFeedback(string root){
  var settings=new SettingsWindow(new Preferences{VisualMode="dark",Feedback=true,LibraryPath=root});
  var light=(FrameworkElement)settings.modeButtons["light"].Content;var dark=(FrameworkElement)settings.modeButtons["dark"].Content;
  if(light.HasAnimatedProperties||dark.HasAnimatedProperties)throw new Exception("Initial visual mode selection animates");
  settings.modeButtons["light"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(settings.selectedVisualMode!="light"||!light.HasAnimatedProperties)throw new Exception("Mode click has no short feedback");
  settings.modeButtons["dark"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  if(light.HasAnimatedProperties||!dark.HasAnimatedProperties||settings.ReadPreferences().VisualMode!="dark")throw new Exception("Rapid mode selection retained stale feedback");
  settings.feedback.IsChecked=false;if(dark.HasAnimatedProperties)throw new Exception("Feedback toggle did not clear mode animation");
  settings.modeButtons["light"].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));if(light.HasAnimatedProperties||settings.selectedVisualMode!="light")throw new Exception("Quiet mode selection failed");
  settings.Close();
 }
}
public partial class MainWindow {
 static void VerifyVisualModeTransitions(MainWindow window,Border previousHost,string root){
  SettingsWindow.VerifyModeFeedback(root);
  var content=previousHost.Child;previousHost.Child=null;window.Content=content;
  window.preferences.Feedback=true;window.preferences.VisualMode="light";window.ApplyAppearance();
  var surface=window.Content as Grid;
  if(window.visualModeTransition==null||!window.visualModeTransition.Running)throw new Exception("Applied mode change did not blend palettes");
  int children=surface.Children.Count;var overlay=surface.Children[children-1] as Image;
  if(overlay==null||overlay.IsHitTestVisible||overlay.Focusable||overlay.Source==null)throw new Exception("Theme transition captures input or has no snapshot");
  window.preferences.VisualMode="dark";window.ApplyAppearance();if(!window.visualModeTransition.Running||surface.Children.Count!=children)throw new Exception("Rapid theme changes accumulated snapshots");
  overlay=(Image)surface.Children[surface.Children.Count-1];overlay.BeginAnimation(UIElement.OpacityProperty,null);overlay.Opacity=.5;
  var midpoint=ThemeCrossfade.Capture(surface,window.Background);SettingsVerification.Render(midpoint,1200,820,Path.Combine(root,"theme-transition-midpoint.png"));midpoint.Source=null;
  var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(320)};timer.Tick+=(s,e)=>{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
  if(window.visualModeTransition.Running||surface.Children.Count!=children-1)throw new Exception("Short theme transition did not release snapshot");
  window.preferences.VisualMode="light";window.ApplyAppearance();window.preferences.Feedback=false;window.ApplyAppearance();
  if(window.visualModeTransition.Running)throw new Exception("Disabling feedback retained theme transition");
  window.preferences.VisualMode="dark";window.ApplyAppearance();if(window.visualModeTransition.Running)throw new Exception("Quiet theme change animated");
  window.preferences.Feedback=true;window.preferences.VisualMode="light";window.ApplyAppearance();
  overlay=surface.Children[surface.Children.Count-1] as Image;overlay.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
  if(window.visualModeTransition.Running||overlay.Source!=null)throw new Exception("Unloaded transition retained snapshot");
  window.preferences.Feedback=false;window.preferences.VisualMode="dark";window.ApplyAppearance();
  File.WriteAllText(Path.Combine(root,"theme-transition-tests.txt"),"PASS: 200 ms transition; initial card selection stays still; click feedback; rapid card selection cancels old effect; disabling feedback clears active card effect; quiet selection works; applied palette change creates snapshot; overlay never intercepts input; rapid changes reuse one overlay; hidden-window timer releases image; feedback toggle cancels blend; quiet theme switch is immediate; unload releases snapshot. No media or system settings modified.");
 }
}
}
