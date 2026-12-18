using System;
using System.IO;
using System.Net;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
 internal sealed class PhotoAdjustments {
  internal int Turns;
  internal bool Mirror;
  internal double Ratio,Light,Contrast,Saturation,Warmth;
  internal static BitmapSource Decode(Stream stream){
   var b=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
   // Detach the pixels from WPF's thread-affine BitmapDecoder before dispatch.
   int stride=checked(b.PixelWidth*4);
   var pixels=new byte[checked(stride*b.PixelHeight)];
   new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0).CopyPixels(pixels,stride,0);
   var copy=BitmapSource.Create(b.PixelWidth,b.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);
   copy.Freeze();return copy;
  }
  internal static BitmapSource Preview(BitmapSource source){
   double scale=1000.0/Math.Max(source.PixelWidth,source.PixelHeight);
   if(scale>=1)return source;
   var small=new TransformedBitmap(source,new ScaleTransform(scale,scale));small.Freeze();return small;
  }
  internal BitmapSource Render(BitmapSource source){
   var mat=Matrix.Identity;mat.Rotate(90*Turns);if(Mirror)mat.Scale(-1,1);
   if(!mat.IsIdentity)source=new TransformedBitmap(source,new MatrixTransform(mat));
   int w=source.PixelWidth,h=source.PixelHeight;
   if(Ratio>0){
    int cw=Math.Max(1,Math.Min(w,(int)Math.Round(h*Ratio)));
    int ch=Math.Max(1,Math.Min(h,(int)Math.Round(w/Ratio)));
    source=new CroppedBitmap(source,new Int32Rect((w-cw)/2,(h-ch)/2,cw,ch));w=cw;h=ch;
   }
   if(Light==0&&Contrast==0&&Saturation==0&&Warmth==0){source.Freeze();return source;}
   var pixels=new byte[checked(w*h*4)];
   new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0).CopyPixels(pixels,w*4,0);
   double gain=1+Contrast/100,offset=Light*1.28+128*(1-gain),sat=1+Saturation/100,tint=Warmth*.58;
   for(int i=0;i<pixels.Length;i+=4){
    double y=pixels[i]*.0722+pixels[i+1]*.7152+pixels[i+2]*.2126;
    for(int k=0;k<3;k++){
     double v=(y+(pixels[i+k]-y)*sat)*gain+offset+(k-1)*tint;
     pixels[i+k]=(byte)(v<0?0:v>255?255:v+.5);
    }
   }
   var output=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);output.Freeze();return output;
  }
  internal static void Encode(BitmapSource source,Stream target){
   var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(source,null,null,null));png.Save(target);
  }
 }
 internal sealed class PhotoRestorer {
  readonly Preferences prefs;
  internal readonly Uri Endpoint;
  readonly AiJob job=new AiJob();

  internal PhotoRestorer(Preferences p){
   prefs=p;
   string url=(p.ApiBaseUrl??"").Trim().TrimEnd('/');
   Endpoint=new Uri(url+(url.EndsWith("/images/edits")?"":"/images/edits"));
   if(Endpoint.UserInfo!=""||Endpoint.Query!=""||Endpoint.Fragment!=""||
     (Endpoint.Scheme!="https"&&!(Endpoint.IsLoopback&&Endpoint.Scheme=="http"))||
     string.IsNullOrWhiteSpace(p.ImageEditModel)||p.ImageEditModel.IndexOfAny(new[]{'\r','\n'})>=0)throw new ArgumentException();
  }
  internal void Stop(){job.Cancel();}
  internal BitmapSource Repair(BitmapSource source,bool damage){
   using(var png=new MemoryStream()){
    PhotoAdjustments.Encode(source,png);
    var bytes=job.Run(new{task="repair",url=Endpoint.AbsoluteUri,key=prefs.ApiKey,model=prefs.ImageEditModel,damage},png.ToArray());
    using(var stream=new MemoryStream(bytes))return PhotoAdjustments.Decode(stream);
   }
  }
 }
}
