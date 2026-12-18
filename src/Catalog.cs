using System;
using System.IO;
using System.Text;
using System.Xml;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace Moment {
 // Windows SQLite, one short-lived connection per transaction. XML snapshots
 // remain available to earlier versions and for recovery.
 internal sealed class Catalog : IDisposable {
  const string dll="winsqlite3.dll";
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
  delegate int Callback(IntPtr context,int count,IntPtr values,IntPtr columns);
  [DllImport(dll,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int sqlite3_open16(string path,out IntPtr db);
  [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_close(IntPtr db);
  [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern int sqlite3_exec(IntPtr db,byte[] sql,Callback callback,IntPtr context,IntPtr error);
  [DllImport(dll,CallingConvention=CallingConvention.Cdecl)]static extern IntPtr sqlite3_errmsg16(IntPtr db);
  IntPtr db;
  static string FileName(string root){return Path.Combine(root,"moment.sqlite");}
  internal static bool Exists(string root){return File.Exists(FileName(root));}
  Catalog(string root){
   if(sqlite3_open16(FileName(root),out db)!=0){Dispose();throw new IOException("无法打开媒体库数据库");}
   try{
    Exec("PRAGMA busy_timeout=3500;PRAGMA synchronous=FULL;PRAGMA trusted_schema=OFF;");
    var version=Query("PRAGMA user_version")[0];
    if(version=="0")Exec(@"BEGIN IMMEDIATE;
CREATE TABLE IF NOT EXISTS collections(kind TEXT PRIMARY KEY,root TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS records(kind TEXT,id TEXT,ordinal INTEGER,name TEXT,file TEXT,project TEXT,hash TEXT,payload TEXT NOT NULL,PRIMARY KEY(kind,id));
CREATE INDEX IF NOT EXISTS by_position ON records(kind,ordinal);
CREATE INDEX IF NOT EXISTS by_project ON records(project);
CREATE INDEX IF NOT EXISTS by_hash ON records(hash);
CREATE TABLE IF NOT EXISTS tags(media_id TEXT,category_id TEXT,PRIMARY KEY(media_id,category_id));
PRAGMA user_version=1;COMMIT;");
    else if(version!="1")throw new InvalidDataException("不支持的媒体库版本");
   }catch{Dispose();throw;}
  }
  public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
  void Exec(string sql,Callback cb=null){
   if(sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),cb,IntPtr.Zero,IntPtr.Zero)!=0)
    throw new IOException(Marshal.PtrToStringUni(sqlite3_errmsg16(db)));
  }
  List<string> Query(string sql){
   var rows=new List<string>();
   Exec(sql,delegate(IntPtr ctx,int n,IntPtr values,IntPtr names){
    var p=Marshal.ReadIntPtr(values);int len=0;while(Marshal.ReadByte(p,len)!=0)len++;
    var bytes=new byte[len];Marshal.Copy(p,bytes,0,len);rows.Add(Encoding.UTF8.GetString(bytes));return 0;
   });
   return rows;
  }
  static string Q(string value){return "'"+(value??"").Replace("'","''")+"'";}
  static string Field(XmlNode node,string name){var v=node[name];return Q(v==null?"":v.InnerText);}
  void Replace(string kind,Stream stream){
   var doc=new XmlDocument{XmlResolver=null};
   using(var reader=XmlReader.Create(stream))doc.Load(reader);
   var root=doc.DocumentElement;
   Exec("DELETE FROM records WHERE kind="+Q(kind)+";INSERT OR REPLACE INTO collections VALUES("+Q(kind)+","+Q(root.Name)+");");
   if(kind=="media")Exec("DELETE FROM tags");
   int index=0;
   foreach(XmlNode node in root.ChildNodes){
    if(node.NodeType!=XmlNodeType.Element)continue;
    var item=kind=="trash"?node["Item"]:node;
    var id=Field(item,"Id");
    Exec("INSERT INTO records VALUES("+Q(kind)+","+id+","+(index++)+","+Field(item,"Name")+","+Field(item,"File")+","+Field(item,"ProjectId")+","+Field(item,"ContentHash")+","+Q(node.OuterXml)+")");
    if(kind=="media")foreach(XmlNode tag in item.SelectNodes("TagIds/string"))
     Exec("INSERT OR IGNORE INTO tags VALUES("+id+","+Q(tag.InnerText)+")");
   }
  }
  internal static Stream Open(string path,string kind){
   return Read(Path.GetDirectoryName(path),kind)??(File.Exists(path)?File.OpenRead(path):null);
  }
  internal static Stream Read(string root,string kind){
   if(Exists(root))using(var c=new Catalog(root)){
    c.Exec("BEGIN");
    var names=c.Query("SELECT root FROM collections WHERE kind="+Q(kind));
    if(names.Count!=0){
     var name=XmlConvert.VerifyNCName(names[0]);
     var rows=c.Query("SELECT payload FROM records WHERE kind="+Q(kind)+" ORDER BY ordinal");
     return new MemoryStream(Encoding.UTF8.GetBytes("<"+name+" xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance'>"+string.Concat(rows)+"</"+name+">"));
    }
   }
   return null;
  }
  internal static void Migrate(string root,string file,string kind){
   var path=Path.Combine(root,file);if(!File.Exists(path))return;
   using(var c=new Catalog(root)){
    c.Exec("BEGIN IMMEDIATE");
    if(c.Query("SELECT root FROM collections WHERE kind="+Q(kind)).Count==0){
     using(var input=File.OpenRead(path))c.Replace(kind,input);
    }
    c.Exec("COMMIT");
   }
  }
  internal static void Save<T>(string path,string kind,List<T> items){
   using(var c=new Catalog(Path.GetDirectoryName(path))){
    c.Exec("BEGIN IMMEDIATE");
    string temp=path+".tmp";
    using(var output=File.Create(temp))new XmlSerializer(typeof(List<T>)).Serialize(output,items);
    using(var input=File.OpenRead(temp))c.Replace(kind,input);
    bool existed=File.Exists(path);
    if(existed)Library.ReplaceMetadata(temp,path);else File.Move(temp,path);
    try{c.Exec("COMMIT");}
    catch{if(existed)File.Copy(path+".bak",path,true);else File.Delete(path);throw;}
   }
  }
  internal static void Bin(string root,List<DeletedMemory> entries){
   try{
    using(var c=new Catalog(root))
    using(var stream=new MemoryStream()){
     new XmlSerializer(typeof(List<DeletedMemory>)).Serialize(stream,entries);stream.Position=0;
     c.Exec("BEGIN IMMEDIATE");c.Replace("trash",stream);c.Exec("COMMIT");
    }
   }catch(Exception ex){AppLog.Write("trash-index",ex);}
  }
 }
}
