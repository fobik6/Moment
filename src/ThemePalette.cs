using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
namespace Moment {
public static partial class UiTheme {
 public static bool IsLight {get;private set;}
 public static readonly Brush OverlayText=new SolidColorBrush(Colors.White);
 static readonly Dictionary<string,SolidColorBrush> brushes=new Dictionary<string,SolidColorBrush>(StringComparer.OrdinalIgnoreCase);
 static readonly Dictionary<string,LinearGradientBrush> gradients=new Dictionary<string,LinearGradientBrush>(StringComparer.OrdinalIgnoreCase);
 // ---- 映集商业级表面系统 · Moment surface system ----
 // Dark ramp  : window #000000 > bar #17171A > card #1F1F23 > sunken #232327 > raised #2C2C2E > hover #3A3A3C > active #48484A
 // Light ramp : window #F2F2F7 > bar #FBFBFD > card #FFFFFF > sunken #ECECF0 > raised #FFFFFF > hover #F2F2F7 > active #FFFFFF
 // Every literal used across the app must appear in BOTH tables so light/dark stay coherent.
 static readonly Dictionary<string,string> dark=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  // window & bars
  {"#000000","#000000"},{"#1C1C1E","#17171A"},{"#101719","#000000"},{"#141416","#17171A"},{"#1C2A2C","#17171A"},{"#1B1B1E","#17171A"},{"#1A272A","#17171A"},{"#142123","#17171A"},
  // cards, wells, raised surfaces
  {"#1E1E22","#1F1F23"},{"#172428","#232327"},{"#222226","#2C2C2E"},{"#223432","#232327"},{"#1A292A","#232327"},{"#152224","#1F1F23"},{"#203B36","#1F1F23"},{"#2A4036","#1F1F23"},{"#142124","#232327"},{"#142022","#2C2C2E"},{"#142225","#1F1F23"},{"#152023","#232327"},{"#18181B","#232327"},
  // interaction states & ramps
  {"#2A3B35","#3A3A3C"},{"#354E40","#48484A"},{"#2E4238","#3A3A3C"},{"#30473C","#3A3A3C"},{"#344640","#3A3A3C"},{"#354B43","#3A3A3C"},{"#39393D","#48484A"},
  // ramp literals (usable directly in code)
  {"#17171A","#17171A"},{"#1F1F23","#1F1F23"},{"#232327","#232327"},{"#26262A","#26262A"},{"#2C2C2E","#2C2C2E"},{"#3A3A3C","#3A3A3C"},{"#48484A","#48484A"},{"#C7C7CC","#48484A"},{"#D1D1D6","#48484A"},
  // hairlines & borders
  {"#344743","#38383A"},{"#2A2A2F","#38383A"},{"#38383A","#38383A"},{"#E5E5EA","#38383A"},{"#374D45","#3A3A3C"},{"#3F574C","#48484A"},{"#3E574C","#48484A"},{"#3B5447","#3A3A3C"},{"#283D36","#48484A"},{"#2D443B","#48484A"},{"#819D91","#48484A"},
  // text tones
  {"#F1F5F3","#F5F5F7"},{"#F0F0F2","#F5F5F7"},{"#FFFFFF","#FFFFFF"},{"#DFEAE4","#F5F5F7"},{"#F5F5F7","#F5F5F7"},{"#CCDDD2","#F5F5F7"},
  {"#93A9A2","#98989F"},{"#8E8E96","#98989F"},{"#8E8E93","#98989F"},{"#9AB4A7","#98989F"},{"#9CB4A7","#98989F"},{"#BBC7DF","#98989F"},{"#B3CABE","#98989F"},{"#AEAEB2","#98989F"},{"#789487","#98989F"},{"#98989F","#98989F"},{"#6E6E74","#6E6E74"},{"#344E43","#6E6E74"},
  // accent family -> refined default accent
  {"#B0D9C5","#0A84FF"},{"#D4A373","#0A84FF"},{"#007AFF","#0A84FF"},{"#0A84FF","#0A84FF"},{"#8DB99E","#0A84FF"},{"#709B87","#0A84FF"},{"#7CAC8C","#0A84FF"},{"#8AB69B","#0A84FF"},{"#D5EEE2","#0A84FF"},{"#CFE8DC","#0A84FF"},{"#C5E4CF","#0A84FF"},{"#A9B7FF","#0A84FF"},
  // destructive
  {"#F0AAAA","#FF453A"},{"#FFB6BA","#FF453A"},{"#EAB8AE","#FF453A"},{"#F3ABAE","#FF453A"},{"#FF453A","#FF453A"},{"#FF3B30","#FF453A"},{"#351C26","#FFFFFF"},
  // misc legacy
  {"#172A20","#3A3A3C"},{"#4A4A52","#4A4A52"}
 };
 static readonly Dictionary<string,string> light=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
  // window & bars
  {"#000000","#F2F2F7"},{"#1C1C1E","#FBFBFD"},{"#101719","#F2F2F7"},{"#141416","#17171A"},{"#1C2A2C","#FBFBFD"},{"#1B1B1E","#FBFBFD"},{"#1A272A","#FBFBFD"},{"#142123","#FBFBFD"},
  // cards, wells, raised surfaces
  {"#1E1E22","#FFFFFF"},{"#172428","#ECECF0"},{"#222226","#FFFFFF"},{"#223432","#ECECF0"},{"#1A292A","#FFFFFF"},{"#152224","#FFFFFF"},{"#203B36","#FFFFFF"},{"#2A4036","#FFFFFF"},{"#142124","#FFFFFF"},{"#142022","#FFFFFF"},{"#142225","#FFFFFF"},{"#152023","#ECECF0"},{"#18181B","#ECECF0"},
  // interaction states & ramps
  {"#2A3B35","#F2F2F7"},{"#354E40","#E5E5EA"},{"#2E4238","#F2F2F7"},{"#30473C","#E5F0FF"},{"#344640","#D1D1D6"},{"#354B43","#D1D1D6"},{"#39393D","#D1D1D6"},
  // ramp literals
  {"#17171A","#FBFBFD"},{"#1F1F23","#FFFFFF"},{"#232327","#ECECF0"},{"#26262A","#ECECF0"},{"#2C2C2E","#FFFFFF"},{"#3A3A3C","#E5E5EA"},{"#48484A","#FFFFFF"},{"#C7C7CC","#C7C7CC"},{"#D1D1D6","#D1D1D6"},
  // hairlines & borders
  {"#344743","#E5E5EA"},{"#2A2A2F","#E5E5EA"},{"#38383A","#E5E5EA"},{"#E5E5EA","#E5E5EA"},{"#374D45","#D1D1D6"},{"#3F574C","#D1D1D6"},{"#3E574C","#D1D1D6"},{"#3B5447","#D1D1D6"},{"#283D36","#C7C7CC"},{"#2D443B","#C7C7CC"},{"#819D91","#C7C7CC"},
  // text tones
  {"#F1F5F3","#1C1C1E"},{"#F0F0F2","#1C1C1E"},{"#FFFFFF","#1C1C1E"},{"#DFEAE4","#1C1C1E"},{"#F5F5F7","#1C1C1E"},{"#CCDDD2","#1C1C1E"},
  {"#93A9A2","#6E6E73"},{"#8E8E96","#6E6E73"},{"#8E8E93","#6E6E73"},{"#9AB4A7","#6E6E73"},{"#9CB4A7","#6E6E73"},{"#BBC7DF","#6E6E73"},{"#B3CABE","#6E6E73"},{"#AEAEB2","#6E6E73"},{"#789487","#98989F"},{"#98989F","#6E6E73"},{"#6E6E74","#98989F"},{"#344E43","#98989F"},
  // accent family -> refined default accent
  {"#B0D9C5","#007AFF"},{"#D4A373","#007AFF"},{"#007AFF","#007AFF"},{"#0A84FF","#007AFF"},{"#8DB99E","#007AFF"},{"#709B87","#007AFF"},{"#7CAC8C","#007AFF"},{"#8AB69B","#007AFF"},{"#D5EEE2","#007AFF"},{"#CFE8DC","#007AFF"},{"#C5E4CF","#007AFF"},{"#A9B7FF","#007AFF"},
  // destructive
  {"#F0AAAA","#FF3B30"},{"#FFB6BA","#FF3B30"},{"#EAB8AE","#FF3B30"},{"#F3ABAE","#FF3B30"},{"#FF453A","#FF3B30"},{"#FF3B30","#FF3B30"},{"#351C26","#FFFFFF"},
  // misc legacy
  {"#172A20","#FFFFFF"},{"#4A4A52","#C7C7CC"}
 };
 static Color Parse(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
 public static string ResolveHex(string hex){var map=IsLight?light:dark;string value;if(map.TryGetValue(hex,out value))return value;if(hex.Length==9&&map.TryGetValue("#"+hex.Substring(3),out value))return hex.Substring(0,3)+value.Substring(1);return hex;}
 public static SolidColorBrush Brush(string hex){SolidColorBrush brush;if(!brushes.TryGetValue(hex,out brush)){brush=new SolidColorBrush(Parse(ResolveHex(hex)));brushes[hex]=brush;}return brush;}
 public static string Markup(string source){return Regex.Replace(source,@"#[0-9A-Fa-f]{8}\b|#[0-9A-Fa-f]{6}\b",m=>ResolveHex(m.Value));}
 public static object ParseMarkup(string source){return XamlReader.Parse(Markup(source));}
 public static LinearGradientBrush Gradient(string first,string last,double angle){string key=first+"|"+last+"|"+angle.ToString(System.Globalization.CultureInfo.InvariantCulture);LinearGradientBrush brush;if(!gradients.TryGetValue(key,out brush)){brush=new LinearGradientBrush(Parse(ResolveHex(first)),Parse(ResolveHex(last)),angle);gradients[key]=brush;}return brush;}
 // Named surface tokens — one source of truth for hierarchy in both themes.
 public static Brush Surface {get{return Brush("#1C1C1E");}}        // bars: rail / top / status
 public static Brush Card {get{return Brush("#1E1E22");}}           // gallery cards, group cards, sheets
 public static Brush Sunken {get{return Brush("#232327");}}         // inset wells: seg track, placeholders
 public static Brush Raised {get{return Brush("#2C2C2E");}}         // popups, inputs
 public static Brush Hairline {get{return Brush("#26262A");}}       // faint separators
 public static Brush Faint {get{return Brush("#6E6E74");}}          // tertiary text
 public static Brush Wash {get{return Brush("#14FFFFFF");}}         // hover wash (white on dark, black on light)
 public static Brush CardBorder {get{return Brush("#0FFFFFFF");}}   // card hairline outline
 public static Brush PressWash {get{return Brush("#24FFFFFF");}}    // pressed wash
 public static Brush Glass(byte opacity){return Brush("#"+opacity.ToString("X2")+"1C1C1E");}
 public static Border Section(UIElement child,Thickness padding){return new Border{CornerRadius=new CornerRadius(12),Padding=padding,Background=Surface,BorderBrush=Hairline,BorderThickness=new Thickness(1),Child=child};}
 public static bool SetLight(bool value){
  if(IsLight==value)return false;IsLight=value;Text.Color=Parse(ResolveHex("#F5F5F7"));Muted.Color=Parse(ResolveHex("#98989F"));Line.Color=Parse(ResolveHex("#38383A"));
  foreach(var entry in brushes)entry.Value.Color=Parse(ResolveHex(entry.Key));
  foreach(var entry in gradients){var parts=entry.Key.Split('|');entry.Value.GradientStops[0].Color=Parse(ResolveHex(parts[0]));entry.Value.GradientStops[1].Color=Parse(ResolveHex(parts[1]));}
  return true;
 }
}
}
