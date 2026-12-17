using System.Windows.Media;

namespace Moment {
 internal static class HeaderThemeService {
  static readonly Color[] seasons = {
   Color.FromRgb(237,158,184), Color.FromRgb(93,204,179),
   Color.FromRgb(235,166,91), Color.FromRgb(138,183,240)
  };

  static Color Mix(Color a, Color b, int percent) {
   int keep=100-percent;
   return Color.FromRgb((byte)((a.R*keep+b.R*percent)/100),
                        (byte)((a.G*keep+b.G*percent)/100),
                        (byte)((a.B*keep+b.B*percent)/100));
  }

  static SolidColorBrush Fill(Color color, int alpha) {
   color.A=(byte)alpha;
   var brush=new SolidColorBrush(color);
   brush.Freeze();
   return brush;
  }

  static LinearGradientBrush Sheen(Color top, Color bottom, int alpha) {
   top.A=bottom.A=(byte)alpha;
   var brush=new LinearGradientBrush(top,bottom,90);
   brush.Freeze();
   return brush;
  }

  internal static HeaderGlassTheme Resolve(bool light, string style, Color accent, int season) {
   bool solid=style=="solid";
   int opacity=solid ? 255 : style=="frosted" ? 222 : 170;
   Color tint=solid ? accent : Mix(accent,seasons[season],32);
   Color edge=Mix(light ? Color.FromRgb(57,68,90) : Colors.White,tint,35);
   Color pill=Mix(light ? Colors.White : Color.FromRgb(48,53,65),tint,light ? 18 : 24);
   Color action=Mix(light ? Colors.White : Color.FromRgb(39,43,55),tint,7);
   var text=Fill(light ? Color.FromRgb(22,30,47) : Colors.White,255);
   return new HeaderGlassTheme {
    TrackBackground=LiquidGlass.SurfaceBrush(light),
    TrackBorder=Fill(edge,light ? 23 : 32),
    PillBackground=Sheen(Mix(pill,Colors.White,light ? 65 : 13),pill,solid ? 255 : 244),
    PillBorder=Fill(edge,light ? 30 : 43),
    PillForeground=text,
    ActionBackground=Fill(action,opacity),
    ActionHoverBackground=Fill(Mix(action,tint,light ? 16 : 23),solid ? 255 : 240),
    ActionBorder=Fill(edge,light ? 28 : 40),
    ActionHoverBorder=Fill(edge,light ? 49 : 65),
    ActionForeground=text,
    InactiveForeground=Fill(light ? Color.FromRgb(59,68,84) : Color.FromRgb(215,220,231),255)
   };
  }
 }
}
