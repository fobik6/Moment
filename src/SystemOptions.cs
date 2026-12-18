using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Win32;
namespace Moment {
public static class SystemOptions {
 public static string Home=AppDomain.CurrentDomain.BaseDirectory;
 public static string Pointer {get{return Path.Combine(Home,"library-path.txt");}}
 public static string ResolveLibrary(){if(!File.Exists(Pointer))return Path.Combine(Home,"Library");string path=File.ReadAllText(Pointer).Trim();if(!Path.IsPathRooted(path)||!Directory.Exists(path))throw new IOException(Locale.Get("媒体库路径不可用，请连接磁盘或恢复原路径。"));return path;}
 public static string Command {get{return "\""+Path.Combine(Home,"Moment.exe")+"\"";}}
 const string RunKey="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
 public static string StartupValue(){using(var key=Registry.CurrentUser.OpenSubKey(RunKey))return key==null?null:key.GetValue("MomentGallery") as string;}
 public static void SetStartupValue(string command){using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){if(command==null)key.DeleteValue("MomentGallery",false);else key.SetValue("MomentGallery",command,RegistryValueKind.String);}}
 public static string Normalize(string path){return Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;}
 public static Library PrepareLibrary(Library source,string destination,Preferences settings){
  string old=Normalize(source.Root),target=Normalize(destination);
  if(string.Equals(old,target,StringComparison.OrdinalIgnoreCase)){settings.LibraryPath=source.Root;return source;}
  if(target.StartsWith(old,StringComparison.OrdinalIgnoreCase)||old.StartsWith(target,StringComparison.OrdinalIgnoreCase))throw new IOException(Locale.Get("新旧文件夹不能互相包含。"));
  bool existed=Directory.Exists(target);
  if(existed&&Directory.GetFileSystemEntries(target).Length>0)throw new IOException(Locale.Get("请选择空文件夹，避免覆盖已有文件。"));
  string stage=Path.Combine(target,".moment-migrate-"+Guid.NewGuid().ToString("N"));
  var staged=new List<string>();var published=new List<string>();bool committed=false;
  Directory.CreateDirectory(stage);
  try{
   var files=new List<string>(Directory.GetFiles(old));
   var bin=Path.Combine(old,".trash");
   if(Directory.Exists(bin)){
    Directory.CreateDirectory(Path.Combine(stage,".trash"));
    files.AddRange(Directory.GetFiles(bin));
   }
   foreach(string file in files){
    string copied=Path.Combine(stage,file.Substring(old.Length));staged.Add(copied);File.Copy(file,copied,false);
    using(var hash=System.Security.Cryptography.SHA256.Create())using(var original=File.OpenRead(file))using(var copy=File.OpenRead(copied))
     if(!System.Linq.Enumerable.SequenceEqual(hash.ComputeHash(original),hash.ComputeHash(copy)))throw new IOException(Locale.Get("迁移校验失败，原媒体库保持不变。"));
   }
   var checkedLibrary=new Library(stage);
   foreach(var item in checkedLibrary.Items)if(!File.Exists(checkedLibrary.PathOf(item)))throw new IOException(Locale.Get("迁移校验失败，原媒体库保持不变。"));
   string nextImage=settings.Image;
   if(!string.IsNullOrEmpty(nextImage)&&string.Equals(Normalize(Path.GetDirectoryName(nextImage)),old,StringComparison.OrdinalIgnoreCase))nextImage=Path.Combine(target,Path.GetFileName(nextImage));
   var stagedBin=Path.Combine(stage,".trash");
   if(Directory.Exists(stagedBin))Directory.CreateDirectory(Path.Combine(target,".trash"));
   staged=new List<string>(Directory.GetFiles(stage,"*",SearchOption.AllDirectories));
   foreach(string file in staged){string final=Path.Combine(target,file.Substring(stage.Length+1));File.Move(file,final);published.Add(final);}
   if(Directory.Exists(stagedBin))Directory.Delete(stagedBin);
   var result=new Library(target);Directory.Delete(stage);committed=true;
   settings.Image=nextImage;settings.LibraryPath=target;return result;
  }finally{
   if(!committed){
    // Only files staged or published by this operation are eligible for cleanup.
    foreach(string file in staged)try{if(File.Exists(file))File.Delete(file);}catch{}
    foreach(string file in published)try{if(File.Exists(file))File.Delete(file);}catch{}
    try{Directory.Delete(Path.Combine(stage,".trash"));}catch{}
    try{Directory.Delete(Path.Combine(target,".trash"));}catch{}
    try{if(Directory.Exists(stage))Directory.Delete(stage);}catch{}
    if(!existed)try{Directory.Delete(target);}catch{}
   }
  }
 }
 public static void SavePointer(string path){string temp=Pointer+".tmp";File.WriteAllText(temp,path);if(File.Exists(Pointer))File.Replace(temp,Pointer,Pointer+".bak");else File.Move(temp,Pointer);}
}
}

