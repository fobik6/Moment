using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
public static class DisplayBrightness {
 static readonly DependencyProperty OverlayProperty=DependencyProperty.RegisterAttached("BrightnessOverlay",typeof(Border),typeof(DisplayBrightness));
 public static double Current=1;
 public static double Clamp(double value){return double.IsNaN(value)||double.IsInfinity(value)?1:Math.Max(.4,Math.Min(1,value));}
 public static void Apply(Window window,double value){value=Clamp(value);var overlay=(Border)window.GetValue(OverlayProperty);if(overlay==null){var content=window.Content as UIElement;if(content==null)return;window.Content=null;var container=new Grid();container.Children.Add(content);overlay=new Border{Background=Brushes.Black,IsHitTestVisible=false,Focusable=false};var rounded=content as Border;if(window.AllowsTransparency&&rounded!=null){overlay.CornerRadius=rounded.CornerRadius;overlay.Margin=rounded.Margin;}container.Children.Add(overlay);window.Content=container;window.SetValue(OverlayProperty,overlay);}overlay.Opacity=1-value;}
}
public partial class MainWindow {
 void SetBrightness(double value){DisplayBrightness.Current=DisplayBrightness.Clamp(value);DisplayBrightness.Apply(this,DisplayBrightness.Current);}
}
}
