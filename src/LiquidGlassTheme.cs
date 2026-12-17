using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Moment {
 internal static class LiquidGlass {
  public static Brush SurfaceBrush(bool isLight) {
   var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
   if (isLight) {
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(228, 255, 255, 255), 0.0));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(196, 246, 249, 255), 0.55));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(212, 241, 245, 252), 1.0));
   } else {
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(204, 42, 45, 54), 0.0));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(178, 28, 30, 38), 0.55));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(198, 22, 24, 30), 1.0));
   }
   brush.Freeze();
   return brush;
  }

  public static Brush RimBrush(bool isLight) {
   var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
   if (isLight) {
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0.0));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(95, 200, 212, 230), 0.5));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(145, 255, 255, 255), 1.0));
   } else {
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(110, 255, 255, 255), 0.0));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(26, 255, 255, 255), 0.5));
    brush.GradientStops.Add(new GradientStop(Color.FromArgb(52, 255, 255, 255), 1.0));
   }
   brush.Freeze();
   return brush;
  }

  public static Effect AmbientShadow(bool isLight, bool elevated) {
   return new DropShadowEffect {
    Color = isLight ? Color.FromArgb(elevated ? (byte)36 : (byte)24, 15, 23, 42) : Color.FromArgb(elevated ? (byte)135 : (byte)96, 0, 0, 0),
    BlurRadius = GpuAdapter.Limit(elevated ? 26 : 18),
    ShadowDepth = elevated ? 6 : 3,
    Direction = 270
   };
  }

  public static void ApplyChrome(Border target, double radius, bool isLight, bool elevated) {
   if (target == null) return;
   target.CornerRadius = new CornerRadius(0);
   target.BorderThickness = new Thickness(0);
   target.BorderBrush = Brushes.Transparent;
   target.Effect = null;
   // Seamless borderless canvas: chrome bars stay transparent; only elevated drawers get a whisper-soft mist.
   if (radius == 22) {
    target.CornerRadius = new CornerRadius(18);
    var mist = new SolidColorBrush(isLight ? Color.FromArgb(132, 248, 250, 255) : Color.FromArgb(132, 22, 24, 30));
    mist.Freeze();
    target.Background = mist;
   } else {
    target.Background = Brushes.Transparent;
   }
  }
 }
}
