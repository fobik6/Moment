using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
 internal static class LocalPhoto {
  static readonly HashSet<string> NativeExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".jpg",".jpeg",".png",".bmp",".gif",".tif",".tiff",".jfif",".wdp",".hdp"};
  static readonly object DaemonLock=new object();
  static Process daemon;
  static Timer idleTimer;
  static bool exitHooked;

  static string Python(){
   foreach(string folder in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
    string dir=folder.Trim().Trim('"');
    if(dir.Length<3||dir[1]!=':'||dir[2]!='\\')continue;
    string candidate=Path.Combine(dir,"python.exe");
    if(File.Exists(candidate))return candidate;
   }
   throw new FileNotFoundException();
  }

  internal static ProcessStartInfo Worker(string operation,string file=null){
   var root=Path.GetDirectoryName(typeof(LocalPhoto).Assembly.Location);
   var exe=Path.Combine(root,"PhotoWorker","PhotoWorker.exe");
   var args=operation+(file==null?"":" \""+file+"\"");
   if(!File.Exists(exe)){
    var script=Path.Combine(root,"backend","photo.py");
    if(!File.Exists(script))throw new FileNotFoundException();
    exe=Python();args="-I \""+script+"\" "+args;
   }
   return new ProcessStartInfo(exe,args){UseShellExecute=false,CreateNoWindow=true,
    RedirectStandardInput=file==null||operation=="serve",RedirectStandardOutput=true};
  }

  static void StopDaemonLocked(){
   try{if(idleTimer!=null){idleTimer.Dispose();idleTimer=null;}}catch{}
   if(daemon!=null){
    try{if(!daemon.HasExited)daemon.Kill();}catch{}
    try{daemon.Dispose();}catch{}
    daemon=null;
   }
  }

  internal static void Shutdown(){
   lock(DaemonLock)StopDaemonLocked();
  }

  static void ResetIdleTimerLocked(){
   if(idleTimer==null)idleTimer=new Timer(_=>{lock(DaemonLock)StopDaemonLocked();},null,120000,Timeout.Infinite);
   else idleTimer.Change(120000,Timeout.Infinite);
  }

  static Process EnsureDaemonLocked(){
   if(!exitHooked){exitHooked=true;AppDomain.CurrentDomain.ProcessExit+=(s,e)=>Shutdown();}
   if(daemon!=null&&!daemon.HasExited){ResetIdleTimerLocked();return daemon;}
   StopDaemonLocked();
   daemon=Process.Start(Worker("serve"));
   ResetIdleTimerLocked();
   return daemon;
  }

  static byte[] ReadExact(Stream stream,int count){
   var buffer=new byte[count];
   int offset=0;
   while(offset<count){
    int read=stream.Read(buffer,offset,count-offset);
    if(read<=0)throw new EndOfStreamException();
    offset+=read;
   }
   return buffer;
  }

  static byte[] CallDaemon(string op,string path,byte[] payload,Action<int,int> onProgress,CancellationToken token){
   lock(DaemonLock){
    token.ThrowIfCancellationRequested();
    Process p=EnsureDaemonLocked();
    using(var reg=token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}})){
     try{
      var headerJson=new JavaScriptSerializer().Serialize(new{op,path,payload_len=payload==null?0:payload.Length});
      var headerBytes=Encoding.UTF8.GetBytes(headerJson);
      var stdin=p.StandardInput.BaseStream;
      var stdout=p.StandardOutput.BaseStream;
      var lenPrefix=BitConverter.GetBytes(headerBytes.Length);
      stdin.Write(lenPrefix,0,4);
      stdin.Write(headerBytes,0,headerBytes.Length);
      if(payload!=null&&payload.Length>0)stdin.Write(payload,0,payload.Length);
      stdin.Flush();
      while(true){
       var frameHdr=ReadExact(stdout,5);
       byte status=frameHdr[0];
       int bodyLen=BitConverter.ToInt32(frameHdr,1);
       var body=bodyLen>0?ReadExact(stdout,bodyLen):new byte[0];
       if(status==2){
        if(onProgress!=null){
         try{
          var dict=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(body));
          onProgress(Convert.ToInt32(dict["done"]),Convert.ToInt32(dict["total"]));
         }catch{}
        }
        continue;
       }
       ResetIdleTimerLocked();
       if(status==0)return body;
       throw new InvalidDataException(Encoding.UTF8.GetString(body));
      }
     }catch{
      StopDaemonLocked();
      token.ThrowIfCancellationRequested();
      throw;
     }
    }
   }
  }

  internal static List<string> Colors(string path){
   try{
    var bytes=CallDaemon("palette",path,null,null,CancellationToken.None);
    var line=Encoding.UTF8.GetString(bytes).Trim();
    var colors=new List<string>();
    if(line.Length>0)foreach(var value in line.Split(','))colors.Add(PhotoColorCard.Normalize(value));
    return colors.Count<=5?colors:null;
   }catch{
    try{
     using(var process=Process.Start(Worker("palette",path))){
      var line=process.StandardOutput.ReadToEnd().Trim();process.WaitForExit();
      if(process.ExitCode!=0)return null;
      var colors=new List<string>();
      if(line.Length>0)foreach(var value in line.Split(','))colors.Add(PhotoColorCard.Normalize(value));
      return colors.Count<=5?colors:null;
     }
    }catch(Exception){return null;}
   }
  }

  static BitmapSource DecodeNativeWithExif(string path){
   using(var f=File.OpenRead(path)){
    var frame=BitmapFrame.Create(f,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
    int orientation=1;
    try{
     var meta=frame.Metadata as BitmapMetadata;
     if(meta!=null&&meta.ContainsQuery("System.Photo.Orientation")){
      object val=meta.GetQuery("System.Photo.Orientation");
      if(val!=null)orientation=Convert.ToInt32(val);
     }
    }catch{}
    BitmapSource src=frame;
    Transform tx=null;
    switch(orientation){
     case 2:tx=new ScaleTransform(-1,1);break;
     case 3:tx=new RotateTransform(180);break;
     case 4:tx=new ScaleTransform(1,-1);break;
     case 5:var g5=new TransformGroup();g5.Children.Add(new RotateTransform(90));g5.Children.Add(new ScaleTransform(-1,1));tx=g5;break;
     case 6:tx=new RotateTransform(90);break;
     case 7:var g7=new TransformGroup();g7.Children.Add(new RotateTransform(270));g7.Children.Add(new ScaleTransform(-1,1));tx=g7;break;
     case 8:tx=new RotateTransform(270);break;
    }
    if(tx!=null)src=new TransformedBitmap(src,tx);
    int stride=checked(src.PixelWidth*4);
    var pixels=new byte[checked(stride*src.PixelHeight)];
    new FormatConvertedBitmap(src,PixelFormats.Bgra32,null,0).CopyPixels(pixels,stride,0);
    var copy=BitmapSource.Create(src.PixelWidth,src.PixelHeight,96,96,PixelFormats.Bgra32,null,pixels,stride);
    copy.Freeze();return copy;
   }
  }

  internal static BitmapSource Load(string path){
   if(!File.Exists(path))throw new FileNotFoundException("Image not found",path);
   string ext=Path.GetExtension(path)??"";
   if(NativeExts.Contains(ext)){
    try{return DecodeNativeWithExif(path);}
    catch(UnauthorizedAccessException){throw;}
    catch{}
   }
   try{return ReadPython(path);}
   catch(Exception ex){
    if(!(ex is IOException||ex is System.ComponentModel.Win32Exception||ex is InvalidDataException))throw;
    return DecodeNativeWithExif(path);
   }
  }

  static BitmapSource DecodeRawBgra(byte[] data){
   if(data==null||data.Length<8)throw new InvalidDataException();
   int w=BitConverter.ToInt32(data,0),h=BitConverter.ToInt32(data,4);
   if(w<=0||h<=0||(long)w*h>100000000||data.Length!=8+w*h*4)throw new InvalidDataException();
   var pixels=new byte[w*h*4];
   Buffer.BlockCopy(data,8,pixels,0,pixels.Length);
   var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
   result.Freeze();return result;
  }

  static BitmapSource ReadPython(string path){
   try{
    return DecodeRawBgra(CallDaemon("decode",path,null,null,CancellationToken.None));
   }catch{
    var start=Worker("decode",path);
    using(var process=Process.Start(start))
    using(var reader=new BinaryReader(process.StandardOutput.BaseStream)){
     int w=reader.ReadInt32(),h=reader.ReadInt32();
     if(w<=0||h<=0||(long)w*h>100000000)throw new InvalidDataException();
     var pixels=reader.ReadBytes(w*h*4);
     process.WaitForExit();
     if(process.ExitCode!=0||pixels.Length!=w*h*4)throw new InvalidDataException();
     var result=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4);
     result.Freeze();return result;
    }
   }
  }

  internal static BitmapSource Enhance(BitmapSource source,bool upscale=false,Action<int,int> onProgress=null,CancellationToken token=default(CancellationToken)){
   byte[] pngBytes;
   using(var input=new MemoryStream()){PhotoAdjustments.Encode(source,input);pngBytes=input.ToArray();}
   try{
    var outBytes=CallDaemon(upscale?"upscale":"enhance",null,pngBytes,onProgress,token);
    using(var output=new MemoryStream(outBytes))return PhotoAdjustments.Decode(output);
   }catch(OperationCanceledException){throw;}
   catch{
    token.ThrowIfCancellationRequested();
    var start=Worker(upscale?"upscale":"enhance");
    using(var process=Process.Start(start))
    using(var reg=token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}}))
    using(var output=new MemoryStream()){
     var writeTask=Task.Run(()=>{
      try{using(var pipe=process.StandardInput.BaseStream){pipe.Write(pngBytes,0,pngBytes.Length);pipe.Flush();}}
      catch{}
     });
     process.StandardOutput.BaseStream.CopyTo(output);
     writeTask.Wait();
     process.WaitForExit();
     token.ThrowIfCancellationRequested();
     if(process.ExitCode!=0)throw new InvalidDataException();
     output.Position=0;return PhotoAdjustments.Decode(output);
    }
   }
  }
 }
}
