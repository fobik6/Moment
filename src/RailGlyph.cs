using System.Windows;
using System.Windows.Media;
namespace Moment {
internal enum RailAction {Home,Photos,Videos,Documents,Recent,Folders,Favorites,Settings,Music}
internal class RailGlyph:FrameworkElement {
 static readonly Geometry SettingsOutline=Geometry.Parse("M10.8,2 H13.2 Q14,2 14.2,2.8 L14.6,4.5 Q15.8,4.9 16.8,5.8 L18.5,5.3 Q19.3,5.1 19.7,5.8 L21,8 Q21.4,8.7 20.8,9.3 L19.5,10.6 Q19.8,12 19.5,13.4 L20.8,14.7 Q21.4,15.3 21,16 L19.7,18.2 Q19.3,18.9 18.5,18.7 L16.8,18.2 Q15.8,19.1 14.6,19.5 L14.2,21.2 Q14,22 13.2,22 H10.8 Q10,22 9.8,21.2 L9.4,19.5 Q8.2,19.1 7.2,18.2 L5.5,18.7 Q4.7,18.9 4.3,18.2 L3,16 Q2.6,15.3 3.2,14.7 L4.5,13.4 Q4.2,12 4.5,10.6 L3.2,9.3 Q2.6,8.7 3,8 L4.3,5.8 Q4.7,5.1 5.5,5.3 L7.2,5.8 Q8.2,4.9 9.4,4.5 L9.8,2.8 Q10,2 10.8,2 Z");
 public RailAction Kind;
 public static readonly DependencyProperty InkProperty=DependencyProperty.Register("Ink",typeof(Brush),typeof(RailGlyph),new FrameworkPropertyMetadata(Brushes.Gray,FrameworkPropertyMetadataOptions.AffectsRender));
 public Brush Ink {get{return (Brush)GetValue(InkProperty);}set{SetValue(InkProperty,value);}}
 public static readonly DependencyProperty FillProperty=DependencyProperty.Register("Fill",typeof(Brush),typeof(RailGlyph),new FrameworkPropertyMetadata(null,FrameworkPropertyMetadataOptions.AffectsRender));
 public Brush Fill {get{return (Brush)GetValue(FillProperty);}set{SetValue(FillProperty,value);}}
 protected override void OnRender(DrawingContext dc){base.OnRender(dc);dc.PushTransform(new ScaleTransform(ActualWidth/24,ActualHeight/24));var pen=new Pen(Ink,1.7){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
  switch(Kind){
   case RailAction.Home:foreach(var rectangle in new[]{new Rect(2,2,8,8),new Rect(14,2,8,8),new Rect(2,14,8,8),new Rect(14,14,8,8)})dc.DrawRoundedRectangle(null,pen,rectangle,2,2);break;
   case RailAction.Photos:dc.PushTransform(new RotateTransform(8,15,9));dc.DrawRoundedRectangle(null,pen,new Rect(9,2,12,14),2.5,2.5);dc.Pop();dc.PushTransform(new RotateTransform(-10,9,15));dc.DrawRoundedRectangle(null,pen,new Rect(2,8,14,13),2.5,2.5);dc.DrawEllipse(Ink,null,new Point(6,12),1.3,1.3);dc.DrawGeometry(null,pen,Geometry.Parse("M 3,19 L 8,14 L 12,18 L 15,15"));dc.Pop();break;
   case RailAction.Videos:dc.DrawRoundedRectangle(null,pen,new Rect(2,4,20,16),3.5,3.5);dc.DrawGeometry(Fill,pen,Geometry.Parse("M 10,8.5 L 16,12 L 10,15.5 Z"));break;
   case RailAction.Documents:dc.DrawGeometry(null,pen,Geometry.Parse("M 5,2 L 14,2 L 19,7 L 19,20 Q 19,22 17,22 L 7,22 Q 5,22 5,20 Z"));dc.DrawGeometry(null,pen,Geometry.Parse("M 14,2 L 14,7 L 19,7"));dc.DrawLine(pen,new Point(8.5,12),new Point(15.5,12));dc.DrawLine(pen,new Point(8.5,16),new Point(13.5,16));break;
   case RailAction.Recent:dc.DrawEllipse(null,pen,new Point(12,12),10,10);dc.DrawGeometry(null,pen,Geometry.Parse("M 12,6 L 12,12 L 8,15"));break;
   case RailAction.Folders:dc.DrawGeometry(null,pen,Geometry.Parse("M 2,6 Q 2,4 4,4 L 9,4 L 12,7 L 20,7 Q 22,7 22,9 L 22,19 Q 22,21 20,21 L 4,21 Q 2,21 2,19 Z"));break;
   case RailAction.Favorites:{var heart=Geometry.Parse("M 12,21 C 9,18 2,13 2,8 Q 2,3 7,3 Q 10,3 12,6 Q 14,3 17,3 Q 22,3 22,8 C 22,13 15,18 12,21 Z");dc.DrawGeometry(Fill,null,heart);dc.DrawGeometry(null,pen,heart);break;}
   case RailAction.Music:dc.DrawGeometry(null,pen,Geometry.Parse("M 8,18 L 8,5 L 21,2 L 21,15 M 8,8 L 21,5"));dc.DrawEllipse(Ink,null,new Point(5,19),3,2.5);dc.DrawEllipse(Ink,null,new Point(18,16),3,2.5);break;
   case RailAction.Settings:
    dc.DrawGeometry(null,pen,SettingsOutline);
    dc.DrawEllipse(null,pen,new Point(12,12),3.1,3.1);
    break;
  }dc.Pop();
 }
}
}
