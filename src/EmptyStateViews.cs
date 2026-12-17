using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Moment {
 public partial class MainWindow {
  internal sealed class EmptyStateSpec {
   public RailAction Kind;
   public string Title;
   public string Hint;
   public string Tooltip;
   public string AccentHex;

  }

  internal static UIElement BuildEmptyStateArtwork(RailAction kind, string accentHex) {
   var accent = B(accentHex);
   var card = new Grid { Width = 96, Height = 96, HorizontalAlignment = HorizontalAlignment.Center };
   var backGlow = new Border {
    Width = 84, Height = 84, CornerRadius = new CornerRadius(24),
    RenderTransformOrigin = new Point(0.5, 0.5),
    RenderTransform = new RotateTransform(-6),
    Background = new SolidColorBrush(Color.FromArgb(UiTheme.IsLight ? (byte)26 : (byte)42, accent.Color.R, accent.Color.G, accent.Color.B))
   };
   var frontTile = new Border {
    Width = 84, Height = 84, CornerRadius = new CornerRadius(24),
    BorderThickness = new Thickness(1),
    BorderBrush = new SolidColorBrush(Color.FromArgb(UiTheme.IsLight ? (byte)70 : (byte)85, accent.Color.R, accent.Color.G, accent.Color.B)),
    Background = new LinearGradientBrush(
     UiTheme.IsLight ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(220, 38, 41, 50),
     UiTheme.IsLight ? Color.FromArgb(210, 242, 246, 255) : Color.FromArgb(200, 26, 28, 36),45)
   };
   if (kind == RailAction.Music) {
    frontTile.BorderBrush = UiTheme.Hairline;
    frontTile.Child = new Path {
     Width=36, Height=36, Stretch=Stretch.Uniform, Fill=accent,
     HorizontalAlignment=HorizontalAlignment.Center, VerticalAlignment=VerticalAlignment.Center,
     Data=Geometry.Parse("M7 5 Q7 4 8 3.8 L20 1.4 Q21.5 1.1 21.5 2.6 V16 C21.5 20 14 21.5 14 17.3 C14 15.1 17 13.8 19.5 14.4 V6.5 L9 8.6 V19 C9 23 1.5 24.5 1.5 20.3 C1.5 18.1 4.5 16.8 7 17.4 Z")
    };
    return frontTile;
   }
   var glyph = new RailGlyph { Kind = kind, Width = 38, Height = 38, Ink = accent };
   if (kind == RailAction.Favorites)
    glyph.Fill = new SolidColorBrush(Color.FromArgb(46, accent.Color.R, accent.Color.G, accent.Color.B));
   frontTile.Child = glyph;
   card.Children.Add(backGlow);
   card.Children.Add(frontTile);
   return card;
  }

  UIElement BuildContextualEmptyState(EmptyStateSpec spec) {
   var shell = new Border {
    Tag = "empty",
    CornerRadius = new CornerRadius(16),
    Background = EmptyCanvasSurface,
    BorderBrush = UiTheme.CardBorder,
    BorderThickness = new Thickness(1),
    Padding = new Thickness(36, 34, 36, 34)
   };
   var content = new StackPanel {
    HorizontalAlignment = HorizontalAlignment.Center,
    VerticalAlignment = VerticalAlignment.Center,
    MaxWidth = 400
   };

   var import = Button("＋ 导入回忆", Choose, false);
   import.Tag = null;
   emptyImportMotif = null;
   import.Content = BuildEmptyStateArtwork(spec.Kind, spec.AccentHex);
   import.Width = 120;
   import.Height = 112;
   import.Padding = new Thickness(8);
   import.BorderThickness = new Thickness(0);
   import.HorizontalAlignment = HorizontalAlignment.Center;
   import.Margin = new Thickness(0, 0, 0, 14);
   import.Background = Brushes.Transparent;
   import.BorderBrush = Brushes.Transparent;
   import.ToolTip = spec.Tooltip;
   ToolTipService.SetPlacement(import, System.Windows.Controls.Primitives.PlacementMode.Right);
   ToolTipService.SetInitialShowDelay(import, 400);
   System.Windows.Automation.AutomationProperties.SetName(import, Locale.Get("＋ 导入回忆"));
   content.Children.Add(import);

   var heading = Text(spec.Title, 19, UiTheme.Text);
   heading.Tag = null;
   heading.FontWeight = FontWeights.SemiBold;
   heading.TextAlignment = TextAlignment.Center;
   heading.Margin = new Thickness(0);
   content.Children.Add(heading);

   var hint = Text(spec.Hint, 12.5, Muted);
   hint.Tag = null; hint.TextWrapping = TextWrapping.Wrap;
   hint.TextAlignment = TextAlignment.Center;
   hint.Margin = new Thickness(0, 8, 0, 0);
   hint.LineHeight = 20;
   content.Children.Add(hint);

   shell.Child = content;
   shell.Width = Math.Max(300, Width - root.ColumnDefinitions[0].Width.Value - 110);
   shell.MinHeight = 360;
   return shell;
  }
 }
}
