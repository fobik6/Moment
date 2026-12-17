using System;
using System.Linq;

namespace Moment {
 public partial class MainWindow {
  static EmptyStateSpec EmptySpec(RailAction kind, string color, string title, string hint) {
   return new EmptyStateSpec {
    Kind = kind, AccentHex = color, Title = title, Hint = hint,
    Tooltip = kind == RailAction.Music ? CategoryText("导入音乐", "Import music") : CategoryText("导入文件", "Import files")
   };
  }

  internal static EmptyStateSpec MusicEmptySpec() {
   return EmptySpec(RailAction.Music, "#AF52DE",
    CategoryText("把喜欢的旋律，收藏在这里", "Keep your favorite music here"),
    CategoryText("导入音乐，或把音频文件拖进音乐频道。", "Import music or drop audio files into this channel."));
  }

  EmptyStateSpec DocumentEmptySpec() {
   return EmptySpec(RailAction.Documents, "#5856D6",CategoryText("收纳盒里还没有文件","This box is empty"),
    CategoryText("点击导入或拖入文档、照片、视频和音频。","Import or drop documents, photos, videos and audio here."));
  }

  EmptyStateSpec ResolveEmptyStateSpec() {
   if (musicVisible) return MusicEmptySpec();
   EmptyStateSpec spec;
   if (IsTagPageActive())
    spec = EmptySpec(RailAction.Folders, "#0A84FF", CategoryText("当前标签下还没有内容", "No items under this tag"),
     CategoryText("右键任意卡片即可添加标签，或使用左侧抽拉把手管理标签。", "Right-click a card to add tags, or use the handle on the left to manage tags."));
   else if (favorites)
    spec = EmptySpec(RailAction.Favorites, "#FF3B30", CategoryText("还没有收藏的内容", "No favorites yet"),
     CategoryText("点击卡片星标或右键收藏，把最珍贵的瞬间留在这里。", "Click the star or right-click a card to save your favorite moments here."));
   else if (recentOnly)
    spec = EmptySpec(RailAction.Recent, "#FF9500", CategoryText("最近 30 天暂无新内容", "Nothing new in the last 30 days"),
     CategoryText("最近一个月内导入的照片、视频或文档会优先展示在这里。", "Photos, videos and documents imported in the last 30 days appear here."));
   else if (filter == "文档") spec = DocumentEmptySpec();
   else if (filter == "视频")
    spec = EmptySpec(RailAction.Videos, "#FF2D55", CategoryText("视频库还是空的", "No videos yet"),
     CategoryText("拖入 MP4、MOV、MKV 等视频文件，或点击上方图标导入。", "Drop MP4, MOV, MKV or other video files here, or click the icon above to import."));
   else if (filter == "照片")
    spec = EmptySpec(RailAction.Photos, "#34C759", CategoryText("照片墙还是空的", "Your photo wall is empty"),
     CategoryText("拖入图片或点击上方图标导入，珍藏每一张照片。", "Drop photos here or click the icon above to import them."));
   else if (lib.Items.Count > 0)
    spec = EmptySpec(RailAction.Home, "#007AFF", CategoryText("当前筛选下没有内容", "No items match this filter"),
     CategoryText("切换筛选条件，或拖入文件导入。", "Change filters or drop files here to import them."));
   else
    spec = EmptySpec(RailAction.Home, "#007AFF", CategoryText("还没有任何回忆", "No memories yet"),
     CategoryText("拖入照片、视频或文档，或点击上方图标导入。", "Drop photos, videos or documents here, or click the icon above to import."));
   if (lib.Items.Count > 0 && !string.IsNullOrWhiteSpace(libraryQuery)) {
    spec.Title = CategoryText("当前搜索下没有内容", "No search results");
    spec.Hint = CategoryText("更换关键词或清除搜索条件。", "Try another keyword or clear the search.");
   }
   return spec;
  }
 }
}
