using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Moment {
internal sealed class ExternalDropPayload:IDisposable {
 internal readonly string[] Paths;
 readonly List<string> temporary;
 internal ExternalDropPayload(IEnumerable<string> paths,IEnumerable<string> temporaryPaths){Paths=paths.Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();temporary=temporaryPaths.ToList();}
 public void Dispose(){foreach(string path in temporary)try{if(File.Exists(path))File.Delete(path);}catch{}}
}

internal static class ExternalMediaDrop {
 static readonly string[] Extensions=Library.Supported;
 internal static bool IsSupported(string path){return !string.IsNullOrWhiteSpace(path)&&Extensions.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);}
 internal static bool CanAccept(IDataObject data){
  if(data==null)return false;
  try{
   if(data.GetDataPresent(DataFormats.FileDrop)){var files=data.GetData(DataFormats.FileDrop) as string[];if(files!=null&&files.Any(IsSupported))return true;}
   if(data.GetDataPresent(DataFormats.Bitmap)||data.GetDataPresent("PNG")||data.GetDataPresent("image/png"))return true;
   if((data.GetDataPresent("FileGroupDescriptorW")||data.GetDataPresent("FileGroupDescriptor"))&&data.GetDataPresent("FileContents")){string name=ReadVirtualName(data);if(IsSupported(name))return true;}
   return LocalTextPaths(data).Any(IsSupported);
  }catch{return false;}
 }
 internal static ExternalDropPayload Read(IDataObject data){
  var paths=new List<string>();var temporary=new List<string>();
  try{
   if(data.GetDataPresent(DataFormats.FileDrop)){var files=data.GetData(DataFormats.FileDrop) as string[];if(files!=null)paths.AddRange(files.Where(x=>File.Exists(x)&&IsSupported(x)));}
   if(paths.Count==0&&data.GetDataPresent(DataFormats.Bitmap)){string path=SaveBitmap(data.GetData(DataFormats.Bitmap));if(path!=null){paths.Add(path);temporary.Add(path);}}
   if(paths.Count==0){foreach(string format in new[]{"PNG","image/png"}){if(!data.GetDataPresent(format))continue;string path=SaveStream(data.GetData(format),".png");if(path!=null){paths.Add(path);temporary.Add(path);break;}}}
   if(paths.Count==0&&(data.GetDataPresent("FileGroupDescriptorW")||data.GetDataPresent("FileGroupDescriptor"))&&data.GetDataPresent("FileContents")){string name=ReadVirtualName(data);if(IsSupported(name)){string path=SaveStream(data.GetData("FileContents"),Path.GetExtension(name));if(path!=null){paths.Add(path);temporary.Add(path);}}}
   if(paths.Count==0)paths.AddRange(LocalTextPaths(data).Where(x=>File.Exists(x)&&IsSupported(x)));
   return new ExternalDropPayload(paths,temporary);
  }catch{foreach(string path in temporary)try{if(File.Exists(path))File.Delete(path);}catch{}throw;}
 }
 static IEnumerable<string> LocalTextPaths(IDataObject data){
  object value=null;if(data.GetDataPresent(DataFormats.UnicodeText))value=data.GetData(DataFormats.UnicodeText);else if(data.GetDataPresent(DataFormats.Text))value=data.GetData(DataFormats.Text);string text=value as string;if(string.IsNullOrWhiteSpace(text))yield break;
  foreach(string raw in text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries)){string item=raw.Trim().Trim('"');Uri uri;if(Uri.TryCreate(item,UriKind.Absolute,out uri)&&uri.IsFile)item=uri.LocalPath;if(Path.IsPathRooted(item))yield return item;}
 }
 static string SaveBitmap(object value){
  var source=value as BitmapSource;if(source!=null){string path=TempPath(".png");var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(source));using(var stream=File.Create(path))encoder.Save(stream);return path;}
  var drawing=value as System.Drawing.Image;if(drawing!=null){string path=TempPath(".png");drawing.Save(path,System.Drawing.Imaging.ImageFormat.Png);return path;}
  return null;
 }
 static string SaveStream(object value,string extension){
  var bytes=value as byte[];var source=value as Stream;if(bytes==null&&source==null)return null;string path=TempPath(extension);using(var output=File.Create(path)){if(bytes!=null)output.Write(bytes,0,bytes.Length);else{if(source.CanSeek)source.Position=0;source.CopyTo(output);}}return path;
 }
 static string TempPath(string extension){return Path.Combine(Path.GetTempPath(),"moment-drop-"+Guid.NewGuid().ToString("N")+extension.ToLowerInvariant());}
 static string ReadVirtualName(IDataObject data){
  bool unicode=data.GetDataPresent("FileGroupDescriptorW");object value=data.GetData(unicode?"FileGroupDescriptorW":"FileGroupDescriptor");var bytes=value as byte[];var stream=value as Stream;if(bytes==null&&stream!=null){long old=stream.CanSeek?stream.Position:0;if(stream.CanSeek)stream.Position=0;using(var copy=new MemoryStream()){stream.CopyTo(copy);bytes=copy.ToArray();}if(stream.CanSeek)stream.Position=old;}if(bytes==null||bytes.Length<77)return null;int offset=4+72;int max=Math.Min(bytes.Length-offset,unicode?520:260);string name=unicode?Encoding.Unicode.GetString(bytes,offset,max):Encoding.Default.GetString(bytes,offset,max);int zero=name.IndexOf('\0');if(zero>=0)name=name.Substring(0,zero);return Path.GetFileName(name.Trim());
 }
}
}
