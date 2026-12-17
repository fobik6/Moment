using System.Windows.Media;
namespace Moment {
 public partial class MainWindow {
  static SolidColorBrush DocumentTint(Color color, double opacity) {
   return new SolidColorBrush(color) { Opacity = opacity };
  }
  static string PreviewColor(Memory item) {
   if(item.Audio)return "#BD3983";
   if(item.Video)return "#5054BC";
   if(item.IsPhoto)return "#18838C";
   switch(DocumentCategoryOf(item)){
    case "pdf":return "#D73748";
    case "office":return "#176AD3";
    case "data":return "#10835D";
    case "slide":return "#CF531B";
    case "code":return "#8450C9";
    default:return "#526581";
   }
  }
 }
}
