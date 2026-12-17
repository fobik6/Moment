using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
internal static class ExternalMediaDropVerification {
 internal static void Run(string root){
  Directory.CreateDirectory(root);string local=Path.Combine(root,"external.jpg");File.WriteAllBytes(local,new byte[]{1,2,3});
  var files=new DataObject();files.SetData(DataFormats.FileDrop,new[]{local});if(!ExternalMediaDrop.CanAccept(files))throw new Exception("External file drop was rejected");using(var payload=ExternalMediaDrop.Read(files)){if(payload.Paths.Length!=1||payload.Paths[0]!=local)throw new Exception("External file path changed");}
  var bitmap=new RenderTargetBitmap(12,12,96,96,PixelFormats.Pbgra32);var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())dc.DrawRectangle(Brushes.SeaGreen,null,new Rect(0,0,12,12));bitmap.Render(drawing);var image=new DataObject();image.SetData(DataFormats.Bitmap,bitmap);string temporary;using(var payload=ExternalMediaDrop.Read(image)){if(payload.Paths.Length!=1||!File.Exists(payload.Paths[0]))throw new Exception("Dragged bitmap was not materialized");temporary=payload.Paths[0];}if(File.Exists(temporary))throw new Exception("Dragged bitmap temporary file was not cleaned");
  var descriptor=new MemoryStream(new byte[4+592]);using(var writer=new BinaryWriter(descriptor,Encoding.Unicode,true)){writer.Write(1);descriptor.Position=4+72;writer.Write(Encoding.Unicode.GetBytes("clip.mp4\0"));}descriptor.Position=0;var virtualFile=new DataObject();virtualFile.SetData("FileGroupDescriptorW",descriptor);virtualFile.SetData("FileContents",new MemoryStream(new byte[]{9,8,7}));using(var payload=ExternalMediaDrop.Read(virtualFile)){if(payload.Paths.Length!=1||Path.GetExtension(payload.Paths[0])!=".mp4"||File.ReadAllBytes(payload.Paths[0]).Length!=3)throw new Exception("Virtual video attachment was not materialized");temporary=payload.Paths[0];}if(File.Exists(temporary))throw new Exception("Virtual attachment temporary file was not cleaned");
  var text=new DataObject();text.SetData(DataFormats.UnicodeText,new Uri(local).AbsoluteUri);using(var payload=ExternalMediaDrop.Read(text)){if(payload.Paths.Length!=1||payload.Paths[0]!=local)throw new Exception("Local file link drop failed: got='"+string.Join("|",payload.Paths)+"' want='"+local+"'");}
  File.WriteAllText(Path.Combine(root,"external-drop-results.txt"),"PASS: external file paths, dragged image bitmaps, virtual video attachments, local file links, and temporary-file cleanup.");
 }
}
}
