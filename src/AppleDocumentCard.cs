using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Moment {
 // Apple macOS Files / Quick Look inspired document visual & preview layer.
 internal static class AppleDocumentVisual {
  internal struct DocStyle {
   public string Category;
   public string Badge;
   public Color Accent;
   public Color SoftBgDark;
   public Color SoftBgLight;
  }

  internal static DocStyle Resolve(string filePath) {
   string ext = (Path.GetExtension(filePath) ?? "").TrimStart('.').ToLowerInvariant();
   string badge = string.IsNullOrEmpty(ext) ? "DOC" : ext.ToUpperInvariant();
   if (ext == "markdown") badge = "MD";

   // PDF / OFD / CAJ -> Apple System Red
   if (ext == "pdf" || ext == "ofd" || ext == "caj")
    return Make("PDF", badge, Color.FromRgb(255, 59, 48), Color.FromRgb(54, 24, 26), Color.FromRgb(255, 238, 237));
   // Word / WPS / Pages / RTF / ODT -> Apple System Blue
   if (ext == "doc" || ext == "docx" || ext == "wps" || ext == "rtf" || ext == "odt" || ext == "pages")
    return Make("DOC", badge, Color.FromRgb(0, 122, 255), Color.FromRgb(20, 36, 58), Color.FromRgb(234, 244, 255));
   // Excel / Numbers / CSV / ODS -> Apple System Green
   if (ext == "xls" || ext == "xlsx" || ext == "et" || ext == "csv" || ext == "tsv" || ext == "ods" || ext == "numbers")
    return Make("SHEET", badge, Color.FromRgb(52, 199, 89), Color.FromRgb(20, 48, 34), Color.FromRgb(234, 250, 239));
   // PowerPoint / Keynote / DPS / ODP -> Apple System Orange
   if (ext == "ppt" || ext == "pptx" || ext == "dps" || ext == "odp" || ext == "key")
    return Make("SLIDE", badge, Color.FromRgb(255, 149, 0), Color.FromRgb(56, 38, 18), Color.FromRgb(255, 245, 230));
   // E-books -> Apple System Purple
   if (ext == "epub" || ext == "mobi" || ext == "azw3" || ext == "djvu" || ext == "fb2" || ext == "chm")
    return Make("BOOK", badge, Color.FromRgb(175, 82, 222), Color.FromRgb(44, 26, 56), Color.FromRgb(247, 238, 253));
   // Code / Structured Data -> Apple System Cyan
   if (ext == "json" || ext == "xml" || ext == "yaml" || ext == "yml" || ext == "toml" || ext == "html" || ext == "htm" ||
       ext == "css" || ext == "js" || ext == "ts" || ext == "cs" || ext == "py" || ext == "java" || ext == "c" ||
       ext == "cpp" || ext == "h" || ext == "sql" || ext == "sh" || ext == "ps1" || ext == "bat")
    return Make("CODE", badge, Color.FromRgb(50, 173, 230), Color.FromRgb(18, 42, 54), Color.FromRgb(234, 248, 254));
   // Archive / Design / Mindmap -> Apple System Indigo
   if (ext == "zip" || ext == "rar" || ext == "7z" || ext == "tar" || ext == "gz" || ext == "xmind" || ext == "mmap" ||
       ext == "vsdx" || ext == "psd" || ext == "ai" || ext == "fig" || ext == "sketch" || ext == "cad" || ext == "dwg")
    return Make("FILE", badge, Color.FromRgb(88, 86, 214), Color.FromRgb(30, 28, 58), Color.FromRgb(240, 240, 255));
   // Plain text / Markdown / Notes -> Apple System Gray
   return Make("TEXT", badge, Color.FromRgb(142, 142, 147), Color.FromRgb(36, 38, 44), Color.FromRgb(242, 242, 247));
  }

  static DocStyle Make(string cat, string badge, Color accent, Color darkBg, Color lightBg) {
   return new DocStyle { Category = cat, Badge = badge, Accent = accent, SoftBgDark = darkBg, SoftBgLight = lightBg };
  }

  // Builds an Apple Files style dog-ear page sheet with crisp vector glyphs and format pill.
  internal static UIElement BuildCardCover(string filePath,System.Collections.Generic.List<Action> updates=null) {
   var style = Resolve(filePath);
   bool light = UiTheme.IsLight;
   Color bgTop = light ? style.SoftBgLight : style.SoftBgDark;
   Color bgBot = light ? Color.FromRgb(255, 255, 255) : Color.FromRgb(26, 28, 34);
   var backdrop = new LinearGradientBrush(bgTop, bgBot, 135);


   var root = new Grid { Background = backdrop };

   // Paper sheet (dog-ear folded corner)
   var paperHost = new Grid { Width = 72, Height = 88, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) };
   paperHost.Effect = new DropShadowEffect {
    Color = light ? Color.FromArgb(42, 0, 0, 0) : Color.FromArgb(140, 0, 0, 0),
    BlurRadius = 16,
    ShadowDepth = 5,
    Direction = 270
   };

   var pageFill = new SolidColorBrush(light ? Colors.White : Color.FromRgb(42, 44, 52));
   var pageStroke = new SolidColorBrush(light ? Color.FromArgb(32, 0, 0, 0) : Color.FromArgb(46, 255, 255, 255));
   var foldFill = new SolidColorBrush(light ? Color.FromRgb(235, 237, 242) : Color.FromRgb(58, 60, 70));


   // Main page silhouette with top-right 18px dog-ear fold
   var pageShape = new System.Windows.Shapes.Path {
    Data = Geometry.Parse("M 0,8 Q 0,0 8,0 L 52,0 L 72,20 L 72,80 Q 72,88 64,88 L 8,88 Q 0,88 0,80 Z"),
    Fill = pageFill,
    Stroke = pageStroke,
    StrokeThickness = 1
   };
   var foldShape = new System.Windows.Shapes.Path {
    Data = Geometry.Parse("M 52,0 L 52,14 Q 52,20 58,20 L 72,20 Z"),
    Fill = foldFill
   };
   paperHost.Children.Add(pageShape);
   paperHost.Children.Add(foldShape);

   // Subtle category-specific lines inside the paper
   var lineBrush = new SolidColorBrush(Color.FromArgb(light ? (byte)75 : (byte)95, style.Accent.R, style.Accent.G, style.Accent.B));
   var mutedLine = new SolidColorBrush(light ? Color.FromArgb(44, 60, 60, 67) : Color.FromArgb(52, 235, 235, 245));
   if(updates!=null)updates.Add(delegate{
    bool day=UiTheme.IsLight;
    backdrop.GradientStops[0].Color=day?style.SoftBgLight:style.SoftBgDark;
    backdrop.GradientStops[1].Color=day?Colors.White:Color.FromRgb(26,28,34);
    ((DropShadowEffect)paperHost.Effect).Color=Color.FromArgb(day?(byte)42:(byte)140,0,0,0);
    pageFill.Color=day?Colors.White:Color.FromRgb(42,44,52);
    pageStroke.Color=day?Color.FromArgb(32,0,0,0):Color.FromArgb(46,255,255,255);
    foldFill.Color=day?Color.FromRgb(235,237,242):Color.FromRgb(58,60,70);
    lineBrush.Color=Color.FromArgb(day?(byte)75:(byte)95,style.Accent.R,style.Accent.G,style.Accent.B);
    mutedLine.Color=day?Color.FromArgb(44,60,60,67):Color.FromArgb(52,235,235,245);
   });
   var lines = new StackPanel { Margin = new Thickness(12, 26, 14, 0), VerticalAlignment = VerticalAlignment.Top };
   lines.Children.Add(new Border { Height = 3.5, Width = 30, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2), Background = lineBrush, Margin = new Thickness(0, 0, 0, 6) });
   lines.Children.Add(new Border { Height = 2.5, CornerRadius = new CornerRadius(1.5), Background = mutedLine, Margin = new Thickness(0, 0, 0, 5) });
   lines.Children.Add(new Border { Height = 2.5, CornerRadius = new CornerRadius(1.5), Background = mutedLine, Margin = new Thickness(0, 0, 6, 5) });
   lines.Children.Add(new Border { Height = 2.5, CornerRadius = new CornerRadius(1.5), Background = mutedLine, Margin = new Thickness(0, 0, 14, 0) });
   paperHost.Children.Add(lines);

   // Crisp Apple-style colored extension badge anchored at bottom of sheet
   var badgeBrush = new SolidColorBrush(style.Accent);
   badgeBrush.Freeze();
   var badge = new Border {
    Background = badgeBrush,
    CornerRadius = new CornerRadius(6),
    Padding = new Thickness(8, 2.5, 8, 2.5),
    HorizontalAlignment = HorizontalAlignment.Center,
    VerticalAlignment = VerticalAlignment.Bottom,
    Margin = new Thickness(0, 0, 0, 12),
    Child = new TextBlock {
     Text = style.Badge,
     FontSize = 10,
     FontWeight = FontWeights.SemiBold,
     Foreground = Brushes.White
    }
   };

   root.Children.Add(paperHost);
   root.Children.Add(badge);
   return root;
  }
 }

 // Apple Quick Look style lightweight document preview window.
 internal sealed class AppleDocumentQuickLook : Window {
  internal AppleDocumentQuickLook(Memory memory, string filePath, Action openExternal, Action revealInExplorer) {
   MainWindow.ModernInputs(this);
   DesktopChrome.Install(this);
   Title = memory.Name;
   Width = 760;
   Height = 560;
   MinWidth = 540;
   MinHeight = 400;DesktopChrome.FitWorkArea(this);
   WindowStartupLocation = WindowStartupLocation.CenterOwner;
   Background = UiTheme.IsLight ? UiTheme.Brush("#F5F5F7") : UiTheme.Brush("#141518");
   Foreground = UiTheme.Text;
   FontFamily = new FontFamily("Microsoft YaHei UI");

   var style = AppleDocumentVisual.Resolve(filePath);
   var dock = new DockPanel();
   Content = dock;

   // Top Quick Look toolbar
   var header = new Grid { VerticalAlignment = VerticalAlignment.Center };
   header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
   header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

   var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
   var pill = new Border {
    Background = new SolidColorBrush(style.Accent),
    CornerRadius = new CornerRadius(5),
    Padding = new Thickness(7, 2, 7, 2),
    Margin = new Thickness(0, 0, 10, 0),
    VerticalAlignment = VerticalAlignment.Center,
    Child = new TextBlock { Text = style.Badge, FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White }
   };
   var nameBlock = new TextBlock {
    Text = memory.Name,
    FontSize = 15,
    FontWeight = FontWeights.SemiBold,
    Foreground = UiTheme.Text,
    VerticalAlignment = VerticalAlignment.Center,
    TextTrimming = TextTrimming.CharacterEllipsis
   };
   titleStack.Children.Add(pill);
   titleStack.Children.Add(nameBlock);
   header.Children.Add(titleStack);

   var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
   var openBtn = MainWindow.Button(Locale.Language == "en-US" ? "Open in App" : "用默认应用打开", () => { if (openExternal != null) openExternal(); }, true);
   openBtn.Height = 30; openBtn.Padding = new Thickness(12, 0, 12, 0);
   var revealBtn = MainWindow.Button(Locale.Language == "en-US" ? "Show in Explorer" : "定位文件", () => { if (revealInExplorer != null) revealInExplorer(); }, false);
   revealBtn.Height = 30; revealBtn.Padding = new Thickness(11, 0, 11, 0);
   var closeBtn = MainWindow.Button(Locale.Language == "en-US" ? "Close" : "关闭", () => Close(), false);
   closeBtn.Height = 30; closeBtn.Padding = new Thickness(11, 0, 11, 0); closeBtn.Margin = new Thickness(0);
   actions.Children.Add(openBtn);
   actions.Children.Add(revealBtn);
   actions.Children.Add(closeBtn);
   Grid.SetColumn(actions, 1);
   header.Children.Add(actions);

   var topBar = new Border {
    Height = 56,
    Padding = new Thickness(20, 0, 20, 0),
    Background = UiTheme.Surface,
    BorderBrush = UiTheme.Hairline,
    BorderThickness = new Thickness(0, 0, 0, 1),
    Child = header
   };
   DockPanel.SetDock(topBar, Dock.Top);
   dock.Children.Add(topBar);

   // Body: inline text preview for text/code/markdown files, or Apple Quick Look info card for binary docs
   string previewText;
   if (TryReadTextPreview(filePath, out previewText)) {
    var box = new TextBox {
     Text = previewText,
     IsReadOnly = true,
     TextWrapping = TextWrapping.Wrap,
     VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
     HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
     FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
     FontSize = 13,
     Padding = new Thickness(22, 18, 22, 18),
     BorderThickness = new Thickness(0),
     Background = UiTheme.Card,
     Foreground = UiTheme.Text
    };
    var card = new Border {
     Margin = new Thickness(20),
     CornerRadius = new CornerRadius(12),
     BorderBrush = UiTheme.CardBorder,
     BorderThickness = new Thickness(1),
     ClipToBounds = true,
     Child = box
    };
    dock.Children.Add(card);
   } else {
    var center = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    var iconBox = new Border { Width = 148, Height = 148, CornerRadius = new CornerRadius(24), ClipToBounds = true, Margin = new Thickness(0, 0, 0, 18), Child = AppleDocumentVisual.BuildCardCover(filePath) };
    center.Children.Add(iconBox);
    center.Children.Add(new TextBlock { Text = memory.Name, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = UiTheme.Text, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 6) });
    string meta = BuildFileMeta(filePath, style.Badge);
    center.Children.Add(new TextBlock { Text = meta, FontSize = 12, Foreground = UiTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 18) });
    var primaryOpen = MainWindow.Button(Locale.Language == "en-US" ? "Open Document" : "打开文档", () => { if (openExternal != null) openExternal(); }, true);
    primaryOpen.Height = 34; primaryOpen.Padding = new Thickness(18, 0, 18, 0); primaryOpen.HorizontalAlignment = HorizontalAlignment.Center;
    center.Children.Add(primaryOpen);
    dock.Children.Add(center);
   }

   PreviewKeyDown += MainWindow.ClosePreview;
  }

  static string BuildFileMeta(string filePath, string badge) {
   try {
    var info = new FileInfo(filePath);
    if (!info.Exists) return badge;
    string size = info.Length >= 1024 * 1024
     ? (info.Length / (1024.0 * 1024)).ToString("0.##") + " MB"
     : info.Length >= 1024 ? (info.Length / 1024.0).ToString("0.#") + " KB" : info.Length + " B";
    return badge + " · " + size + " · " + info.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
   } catch {
    return badge;
   }
  }

  static bool TryReadTextPreview(string path, out string content) {
   content = null;
   string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
   if (ext != ".txt" && ext != ".md" && ext != ".markdown" && ext != ".log" && ext != ".csv" && ext != ".tsv" &&
       ext != ".json" && ext != ".xml" && ext != ".yaml" && ext != ".yml" && ext != ".toml" && ext != ".ini" &&
       ext != ".cfg" && ext != ".conf" && ext != ".tex" && ext != ".org" && ext != ".html" && ext != ".htm" &&
       ext != ".css" && ext != ".js" && ext != ".ts" && ext != ".cs" && ext != ".py" && ext != ".java" &&
       ext != ".c" && ext != ".cpp" && ext != ".h" && ext != ".sql" && ext != ".sh" && ext != ".ps1" && ext != ".bat")
    return false;
   try {
    using (var fs = File.OpenRead(path)) {
     int max = (int)Math.Min(fs.Length, 65536);
     byte[] buf = new byte[max];
     int read = fs.Read(buf, 0, max);
     content = Encoding.UTF8.GetString(buf, 0, read);
     if (fs.Length > max) content += Locale.Language == "en-US" ? "\r\n\r\n… (First 64 KB only)" : "\r\n\r\n… (仅预览前 64 KB，点击右上角「用默认应用打开」查看完整文件)";
     return true;
    }
   } catch {
    return false;
   }
  }
 }
}
