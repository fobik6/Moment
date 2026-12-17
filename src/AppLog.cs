using System;
using System.IO;
using System.Text;

namespace Moment {
 // Lightweight, thread-safe error log. Writes best-effort to <Library>/moment.log and
 // never lets a logging failure interrupt the main workflow.
 static class AppLog {
  static readonly object sync=new object();
  static string logPath;
  const long MaxLogBytes=1024*1024;

  public static void Configure(string libraryRoot){
   try{
    if(string.IsNullOrEmpty(libraryRoot))return;
    lock(sync)logPath=Path.Combine(libraryRoot,"moment.log");
   }catch{}
  }

  public static void Write(string area,Exception error){
   if(error==null){Write(area);return;}
   Write(area+" | "+error.GetType().Name+": "+error.Message);
  }

  public static void Write(string message){
   try{
    string file;
    lock(sync){
     file=logPath;
     if(string.IsNullOrEmpty(file))file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Moment","moment.log");
    }
    string folder=Path.GetDirectoryName(file);
    if(!string.IsNullOrEmpty(folder))Directory.CreateDirectory(folder);
    lock(sync){
     try{var info=new FileInfo(file);if(info.Exists&&info.Length>MaxLogBytes)System.IO.File.Delete(file);}catch{}
     using(var writer=new StreamWriter(file,true,Encoding.UTF8))writer.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"  "+(message??""));
    }
   }catch{}
  }
 }
}
