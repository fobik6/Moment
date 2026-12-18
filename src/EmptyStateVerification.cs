using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Moment {
 public partial class MainWindow {
  void VerifyEmptyStates(string root) {
   var actions = new Action[] { ShowRailHome, ShowRailPhotos, ShowRailVideos, ShowRailDocuments, ShowRailRecent, ShowRailTags, ShowRailFavorites, ShowMusicChannel };
   var kinds = new[] { RailAction.Home, RailAction.Photos, RailAction.Videos, RailAction.Documents, RailAction.Recent, RailAction.Folders, RailAction.Favorites, RailAction.Music };

   var colors = new[] { "#007AFF", "#34C759", "#FF2D55", "#5856D6", "#FF9500", "#0A84FF", "#FF3B30", "#AF52DE" };
   string original = Locale.Language;
   try {
    foreach (string language in new[] { "zh-CN", "en-US" }) {
     Locale.Language = language;
     for (int i = 0; i < kinds.Length; i++) {
      actions[i]();
      if(kinds[i]==RailAction.Documents) OpenBox("");
      var spec = ResolveEmptyStateSpec();
      if (spec.Kind != kinds[i] || spec.AccentHex != colors[i] || string.IsNullOrWhiteSpace(spec.Tooltip) ||
          spec.Title.Any(c => c > 255) != (language == "zh-CN")) throw new Exception("Bad empty state " + kinds[i]);
      if (kinds[i] == RailAction.Videos && (spec.Title != CategoryText("视频库还是空的", "No videos yet") ||
          !spec.Hint.Contains("MKV") || CurrentCategoryTitle() != CategoryText("视频", "Videos"))) throw new Exception("Video localization failed");
      FrameworkElement view;
      if (musicVisible) {
       musicChannel.RefreshTheme();
       view = musicChannel;
      } else view = (FrameworkElement)cards.Children[0];
      SettingsVerification.Render(view, 1000, 650, Path.Combine(root, "empty-" + language + "-" + kinds[i] + ".png"));
      if(kinds[i]==RailAction.Folders){
       if(!TagOverview || cards.Children.Count!=lib.Categories.Count+1 || !HasEmptyText(cards.Children[cards.Children.Count-1],CategoryText("未分类","Uncategorized")))throw new Exception("Missing tag overview");
       SelectFolder("");
       view=(FrameworkElement)cards.Children[0];
      }
      if (!HasEmptyText(view, spec.Title) || !HasEmptyText(view, spec.Hint)) throw new Exception("Missing empty text " + kinds[i]);
     }

    }
   } finally { Locale.Language = original; ShowRailHome(); }
   File.WriteAllText(Path.Combine(root, "empty-tests.txt"), "PASS: Home, Photos, Videos, Documents, Recent, Folders, Favorites, Music in zh-CN and en-US, empty project box.");
  }

  static bool HasEmptyText(DependencyObject node, string expected) {
   var label = node as TextBlock;
   if (label != null && label.Text == expected) return true;
   for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(node); i++)
    if (HasEmptyText(System.Windows.Media.VisualTreeHelper.GetChild(node, i), expected)) return true;
   return false;
  }
 }
}
