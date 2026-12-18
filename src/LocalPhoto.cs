using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Media.Imaging;

namespace Moment {
 internal static class LocalPhoto {
  static string Python(){
   foreach(string folder in Environment.GetEnvironmentVariable("PATH").Split(';')){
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
    RedirectStandardInput=file==null,RedirectStandardOutput=true};
  }
  internal static System.Collections.Generic.List<string> Colors(string path){
   try{
    using(var process=Process.Start(Worker("palette",path))){
     var line=process.StandardOutput.ReadToEnd().Trim();process.WaitForExit();
     if(process.ExitCode!=0)return null;
     var colors=new System.Collections.Generic.List<string>();
     if(line.Length>0)foreach(var value in line.Split(','))colors.Add(PhotoColorCard.Normalize(value));
     return colors.Count<=5?colors:null;
    }
   }catch(Exception){return null;}
  }
  internal static BitmapSource Load(string path){
   try{return ReadPython(path);}
   catch(Exception ex){
    if(!(ex is IOException || ex is System.ComponentModel.Win32Exception || ex is InvalidDataException))throw;
    using(var f=File.OpenRead(path))return PhotoAdjustments.Decode(f);
   }
  }
  static BitmapSource ReadPython(string path){
   var start=Worker("decode",path);
   using(var process=Process.Start(start))
   using(var reader=new BinaryReader(process.StandardOutput.BaseStream)){
    int w=reader.ReadInt32(),h=reader.ReadInt32();
    if(w<=0||h<=0||(long)w*h>100000000)throw new InvalidDataException();
    var pixels=reader.ReadBytes(w*h*4);
    process.WaitForExit();
    if(process.ExitCode!=0||pixels.Length!=w*h*4)throw new InvalidDataException();
    var result=BitmapSource.Create(w,h,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,w*4);
    result.Freeze();return result;
   }
  }
  internal static BitmapSource Enhance(BitmapSource source,bool upscale=false){
   var start=Worker(upscale?"upscale":"enhance");
   using(var process=Process.Start(start))
   using(var output=new MemoryStream()){
    using(var input=new MemoryStream()){
     PhotoAdjustments.Encode(source,input);
     using(var pipe=process.StandardInput.BaseStream)input.WriteTo(pipe);
    }
    process.StandardOutput.BaseStream.CopyTo(output);
    process.WaitForExit();
    if(process.ExitCode!=0)throw new InvalidDataException();
    output.Position=0;return PhotoAdjustments.Decode(output);
   }
  }
 }
}
