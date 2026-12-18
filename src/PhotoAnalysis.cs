using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Moment {
public class PhotoColorCard {
 public List<string> Colors=new List<string>();public bool Gradient=true;public double Angle;
 public static string Normalize(string value){if(value==null||!Regex.IsMatch(value.Trim(),"^#[0-9a-fA-F]{6}$"))throw new ArgumentException("Use #RRGGBB");return value.Trim().ToUpperInvariant();}
 public static PhotoColorCard Validated(IEnumerable<string> colors,bool gradient,double angle){var values=colors.Select(Normalize).ToList();if(values.Count<1||values.Count>8||double.IsNaN(angle)||double.IsInfinity(angle)||angle<0||angle>360)throw new ArgumentException("Invalid color card");return new PhotoColorCard{Colors=values,Gradient=gradient,Angle=angle};}
}
internal class PhotoAnalysis {
 internal int Width,Height;internal long Bytes;internal double DpiX,DpiY;internal string Format,Camera,Captured,Exposure,Aperture,Iso,Focal,Error;
 internal List<string> Palette=new List<string>();
 static object Query(BitmapMetadata metadata,string path){if(metadata==null)return null;try{return metadata.GetQuery(path);}catch{return null;}}
 static object Exif(BitmapMetadata metadata,int tag,bool sub){string suffix=(sub?"/exif":"")+"/{ushort="+tag+"}";return Query(metadata,"/app1/ifd"+suffix)??Query(metadata,"/ifd"+suffix);}
 static string Value(object value){var array=value as Array;if(array!=null)value=array.Length>0?array.GetValue(0):null;return value==null?null:Convert.ToString(value,CultureInfo.InvariantCulture).Trim('\0',' ');}
 static double Rational(object value){if(value is ulong){ulong packed=(ulong)value;uint denominator=(uint)(packed>>32);return denominator==0?0:(double)(uint)packed/denominator;}try{return value==null?0:Convert.ToDouble(value,CultureInfo.InvariantCulture);}catch{return 0;}}
 internal static PhotoAnalysis Read(string path){
  var result=new PhotoAnalysis();try{
   var file=new FileInfo(path);result.Bytes=file.Length;result.Format=file.Extension.TrimStart('.').ToUpperInvariant();
   using(var stream=File.OpenRead(path)){
    var decoder=BitmapDecoder.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);var frame=decoder.Frames[0];result.Width=frame.PixelWidth;result.Height=frame.PixelHeight;result.DpiX=frame.DpiX;result.DpiY=frame.DpiY;
    BitmapMetadata metadata=null;try{metadata=frame.Metadata as BitmapMetadata;}catch(NotSupportedException){}result.Camera=string.Join(" ",new[]{Value(Exif(metadata,271,false)),Value(Exif(metadata,272,false))}.Where(s=>!string.IsNullOrWhiteSpace(s)));
    result.Captured=Value(Exif(metadata,36867,true))??Value(Exif(metadata,306,false));result.Iso=Value(Exif(metadata,34855,true));
    double exposure=Rational(Exif(metadata,33434,true)),aperture=Rational(Exif(metadata,33437,true)),focal=Rational(Exif(metadata,37386,true));
    if(exposure>0)result.Exposure=exposure<1?"1/"+Math.Round(1/exposure).ToString("0",CultureInfo.InvariantCulture)+" s":exposure.ToString("0.##",CultureInfo.InvariantCulture)+" s";
    if(aperture>0)result.Aperture="ƒ/"+aperture.ToString("0.#",CultureInfo.InvariantCulture);if(focal>0)result.Focal=focal.ToString("0.#",CultureInfo.InvariantCulture)+" mm";
   }
   var cached=LocalPhoto.Colors(path);
   if(cached!=null){result.Palette=cached;return result;}
   var sample=new BitmapImage();sample.BeginInit();sample.CacheOption=BitmapCacheOption.OnLoad;sample.UriSource=new Uri(path);if(result.Width>=result.Height)sample.DecodePixelWidth=Math.Min(128,result.Width);else sample.DecodePixelHeight=Math.Min(128,result.Height);sample.EndInit();sample.Freeze();
   result.Palette=Extract(sample);
  }catch(Exception ex){result.Error=ex is FileNotFoundException?"missing":"unreadable";}return result;
 }
 internal static List<string> Extract(BitmapSource source){
  var bitmap=new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0);int stride=bitmap.PixelWidth*4;var pixels=new byte[stride*bitmap.PixelHeight];bitmap.CopyPixels(pixels,stride,0);
  var count=new int[4096];var red=new long[4096];var green=new long[4096];var blue=new long[4096];
  for(int i=0;i<pixels.Length;i+=4){if(pixels[i+3]<24)continue;int r=pixels[i+2],g=pixels[i+1],b=pixels[i],bucket=(r>>4)*256+(g>>4)*16+(b>>4);count[bucket]++;red[bucket]+=r;green[bucket]+=g;blue[bucket]+=b;}
  var selected=new List<Color>();foreach(int bucket in Enumerable.Range(0,4096).Where(i=>count[i]>0).OrderByDescending(i=>count[i])){var color=Color.FromRgb((byte)(red[bucket]/count[bucket]),(byte)(green[bucket]/count[bucket]),(byte)(blue[bucket]/count[bucket]));if(selected.Any(c=>Math.Pow(c.R-color.R,2)+Math.Pow(c.G-color.G,2)+Math.Pow(c.B-color.B,2)<32*32))continue;selected.Add(color);if(selected.Count==5)break;}
  return selected.Select(c=>"#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2")).ToList();
 }
}
}
