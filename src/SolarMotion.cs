using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Moment {
 internal sealed partial class SeasonalBackdrop {
  internal static void VerifyTermMotion(string folder){
   var sheet=new DrawingVisual();
   using(var grid=sheet.RenderOpen()){
    for(int i=0;i<24;i++){
     int t=(i+2)%24;
     var scene=new TermLandscape(t,true);
     var frames=new int[2][];
     for(int f=0;f<2;f++){
      var v=new DrawingVisual();
      using(var dc=v.RenderOpen())scene.Draw(dc,360,200,f*1.3,true);
      var bmp=new RenderTargetBitmap(360,200,96,96,PixelFormats.Pbgra32);bmp.Render(v);
      frames[f]=new int[360*200];bmp.CopyPixels(frames[f],1440,0);
      if(f==1){
       double x=(i%4)*270,y=(i/4)*175;
       grid.DrawImage(bmp,new Rect(x,y,268,149));
       grid.DrawRectangle(Brushes.White,null,new Rect(x,y+149,268,26));
       grid.DrawText(new FormattedText(SolarDates.Names[t],System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),14,Brushes.Black,1),new Point(x+119,y+151));
      }
     }
     if(System.Linq.Enumerable.SequenceEqual(frames[0],frames[1]))throw new Exception("No motion: "+SolarDates.Names[t]);
    }
   }
   var image=new RenderTargetBitmap(1080,1050,96,96,PixelFormats.Pbgra32);image.Render(sheet);
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
   using(var file=System.IO.File.Create(System.IO.Path.Combine(folder,"solar-scenes.png")))png.Save(file);
  }
 }
}