using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
namespace Moment {
public static class ScrollbarAutoHide {
 public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(ScrollbarAutoHide),new PropertyMetadata(false,Changed));
 static readonly DependencyProperty StateProperty=DependencyProperty.RegisterAttached("State",typeof(State),typeof(ScrollbarAutoHide));
 public static void SetEnabled(DependencyObject node,bool value){node.SetValue(EnabledProperty,value);}
 public static bool GetEnabled(DependencyObject node){return (bool)node.GetValue(EnabledProperty);}
 static void Changed(DependencyObject node,DependencyPropertyChangedEventArgs e){var bar=node as ScrollBar;if(bar==null)return;var old=bar.GetValue(StateProperty) as State;if(old!=null)old.Dispose();bar.ClearValue(StateProperty);if((bool)e.NewValue)bar.SetValue(StateProperty,new State(bar));}
 sealed class State {
  readonly ScrollBar bar;readonly DispatcherTimer timer;ScrollViewer owner;UIElement surface;bool attached;
  public State(ScrollBar value){bar=value;timer=new DispatcherTimer(DispatcherPriority.Background,bar.Dispatcher){Interval=TimeSpan.FromSeconds(1)};timer.Tick+=Hide;bar.Loaded+=Loaded;bar.Unloaded+=Unloaded;if(bar.IsLoaded)Attach();}
  void Loaded(object sender,RoutedEventArgs e){Attach();}
  void Unloaded(object sender,RoutedEventArgs e){Detach();}
  void Attach(){if(attached)return;attached=true;bar.ApplyTemplate();surface=VisualTreeHelper.GetChildrenCount(bar)>0?VisualTreeHelper.GetChild(bar,0) as UIElement:null;DependencyObject parent=VisualTreeHelper.GetParent(bar);while(parent!=null&&!(parent is ScrollViewer))parent=VisualTreeHelper.GetParent(parent);owner=parent as ScrollViewer;bar.MouseEnter+=Activity;bar.MouseLeave+=Activity;bar.PreviewMouseMove+=Activity;bar.PreviewMouseLeftButtonDown+=Activity;bar.LostMouseCapture+=Activity;if(owner!=null){owner.PreviewMouseMove+=Activity;owner.PreviewMouseWheel+=Activity;owner.PreviewKeyDown+=KeyActivity;owner.ScrollChanged+=Scrolled;}Wake();}
  void Detach(){timer.Stop();if(!attached)return;attached=false;bar.MouseEnter-=Activity;bar.MouseLeave-=Activity;bar.PreviewMouseMove-=Activity;bar.PreviewMouseLeftButtonDown-=Activity;bar.LostMouseCapture-=Activity;if(owner!=null){owner.PreviewMouseMove-=Activity;owner.PreviewMouseWheel-=Activity;owner.PreviewKeyDown-=KeyActivity;owner.ScrollChanged-=Scrolled;}owner=null;Fade(1);surface=null;}
  public void Dispose(){Detach();bar.Loaded-=Loaded;bar.Unloaded-=Unloaded;timer.Tick-=Hide;}
  void Activity(object sender,MouseEventArgs e){Wake();}
  void KeyActivity(object sender,KeyEventArgs e){if(e.Key==Key.Up||e.Key==Key.Down||e.Key==Key.Left||e.Key==Key.Right||e.Key==Key.PageUp||e.Key==Key.PageDown||e.Key==Key.Home||e.Key==Key.End)Wake();}
  void Scrolled(object sender,ScrollChangedEventArgs e){Wake();}
  void Wake(){Fade(1);timer.Stop();timer.Start();}
  void Hide(object sender,EventArgs e){if(bar.IsMouseOver||bar.IsMouseCaptureWithin)return;timer.Stop();Fade(0);}
  void Fade(double target){if(surface==null)return;double from=surface.Opacity;surface.BeginAnimation(UIElement.OpacityProperty,null);surface.Opacity=target;if(Interaction.Enabled&&Math.Abs(from-target)>.001)surface.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(from,target,TimeSpan.FromMilliseconds(target==0?280:140)){FillBehavior=FillBehavior.Stop});}
 }
 // Exercise the actual scrollbar template and dispatcher timeout without opening a window.
 internal static void Verify(string folder){Directory.CreateDirectory(folder);var window=new Window();MainWindow.ModernInputs(window);var viewer=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Content=new Border{Height=1200,Background=Brushes.SlateGray}};var host=new Border{Child=viewer,Width=320,Height=220};host.Resources.MergedDictionaries.Add(window.Resources);host.Measure(new Size(320,220));host.Arrange(new Rect(0,0,320,220));host.UpdateLayout();var bar=FindBar(host);if(bar==null)throw new Exception("Scrollbar template missing");bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));var surface=(UIElement)VisualTreeHelper.GetChild(bar,0);double width=viewer.ViewportWidth;Pump(350);if(surface.Opacity<.99)throw new Exception("Scrollbar must initially show");SettingsVerification.Render(host,320,220,Path.Combine(folder,"scrollbar-visible.png"));Pump(1400);if(surface.Opacity>.01)throw new Exception("Idle scrollbar did not hide");SettingsVerification.Render(host,320,220,Path.Combine(folder,"scrollbar-hidden.png"));viewer.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,-120){RoutedEvent=UIElement.PreviewMouseWheelEvent});Pump(200);if(surface.Opacity<.99)throw new Exception("Wheel did not reveal scrollbar");viewer.ScrollToVerticalOffset(300);host.UpdateLayout();if(viewer.VerticalOffset<299||Math.Abs(width-viewer.ViewportWidth)>.01)throw new Exception("Auto-hide changed scrolling or layout");bool previous=Interaction.Enabled;try{Interaction.Enabled=false;Pump(1400);if(surface.Opacity>.01)throw new Exception("Disabled-feedback idle hide failed");viewer.ScrollToVerticalOffset(600);host.UpdateLayout();if(surface.Opacity<.99)throw new Exception("Disabled-feedback reveal failed");}finally{Interaction.Enabled=previous;bar.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));}Pump(1400);if(surface.Opacity<.99)throw new Exception("Unloaded scrollbar kept its timer");File.WriteAllText(Path.Combine(folder,"scrollbar-tests.txt"),"PASS: initial visibility, one-second idle hide, wheel reveal, scrolling reveal, stable viewport, feedback disabled, unloaded timer cleanup.");}
 static ScrollBar FindBar(DependencyObject node){var bar=node as ScrollBar;if(bar!=null&&bar.Orientation==Orientation.Vertical)return bar;for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++){var found=FindBar(VisualTreeHelper.GetChild(node,i));if(found!=null)return found;}return null;}
 static void Pump(int milliseconds){var frame=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(milliseconds)};timer.Tick+=delegate{timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);}
}
}
