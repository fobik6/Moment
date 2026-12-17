using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
namespace Moment {
public class MemoryCategory {public string Id {get;set;} public string Color; public string Name {get;set;} public override string ToString(){return Name??"";}}
public partial class Library {
 public List<MemoryCategory> Categories=new List<MemoryCategory>();
 void LoadCategories(){string path=Path.Combine(Root,"categories.xml");if(File.Exists(path)){try{using(var stream=File.OpenRead(path))Categories=(List<MemoryCategory>)new XmlSerializer(typeof(List<MemoryCategory>)).Deserialize(stream);if(Categories==null||Categories.Any(c=>c==null||string.IsNullOrEmpty(c.Id)||string.IsNullOrWhiteSpace(c.Name))||Categories.Select(c=>c.Id).Distinct().Count()!=Categories.Count)throw new InvalidDataException();}catch(Exception ex){AppLog.Write("categories-load",ex);throw new IOException(Locale.Language=="en-US"?"Cannot read folders. Keep the library and restore categories.xml.bak.":"标签记录无法读取。请保留媒体库并恢复 categories.xml.bak 备份。");}}for(int i=0;i<Categories.Count;i++)if(!ValidColor(Categories[i].Color))Categories[i].Color=Palette[i%Palette.Length];
  var valid=new HashSet<string>(Categories.Select(c=>c.Id));
  foreach(var m in Items){
   if(!string.IsNullOrEmpty(m.CategoryId)&&!m.TagIds.Contains(m.CategoryId))m.TagIds.Insert(0,m.CategoryId);
   m.TagIds=m.TagIds.Where(valid.Contains).Distinct().ToList();
   m.CategoryId=m.TagIds.FirstOrDefault();
   m.ProjectId=m.ProjectId??m.CategoryId??"";if(!valid.Contains(m.ProjectId))m.ProjectId="";
  }}
 // Windows indexers may briefly hold metadata after a rapid sequence of saves.
 internal static void ReplaceMetadata(string temp,string path){
  for(int attempt=0;;attempt++){
   try{File.Replace(temp,path,path+".bak");return;}
   catch(IOException ex){
    if((System.Runtime.InteropServices.Marshal.GetHRForException(ex)&65535)!=32||attempt>=3)throw;
    System.Threading.Thread.Sleep(15<<attempt);
   }
  }
 }
 void SaveCategories(){try{string path=Path.Combine(Root,"categories.xml"),temp=path+".tmp";using(var stream=File.Create(temp))new XmlSerializer(typeof(List<MemoryCategory>)).Serialize(stream,Categories);if(File.Exists(path))ReplaceMetadata(temp,path);else File.Move(temp,path);}catch(Exception ex){AppLog.Write("categories-save",ex);throw;}}
 public string ValidateCategoryName(string name,string exceptId){name=(name??"").Trim();if(name.Length==0||name.Length>32)throw new ArgumentException(Locale.Language=="en-US"?"Enter a folder name of 1–32 characters.":"请输入 1–32 个字符的标签名称。");if(name.Any(char.IsControl))throw new ArgumentException(Locale.Language=="en-US"?"The name cannot contain line breaks or control characters.":"标签名称不能包含换行或控制字符。");if(Categories.Any(c=>c.Id!=exceptId&&string.Equals(c.Name,name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException(Locale.Language=="en-US"?"This folder name already exists.":"这个标签名称已经存在。");return name;}
 internal static readonly string[] Palette={"#3B82F6","#10B981","#F59E0B","#EF4444","#8B5CF6","#EC4899","#06B6D4","#F97316"};
 static bool ValidColor(string value){return value!=null&&value.Length==7&&value[0]=='#'&&value.Skip(1).All(Uri.IsHexDigit);}
 public string NextColor {get{return Palette[Categories.Count%Palette.Length];}}
 public MemoryCategory CreateCategory(string name,string color=null){
  if(color!=null&&!ValidColor(color))throw new ArgumentException("#RRGGBB");
  var category=new MemoryCategory{Color=color??NextColor,Id=Guid.NewGuid().ToString("N"),Name=ValidateCategoryName(name,null)};Categories.Add(category);try{SaveCategories();}catch{Categories.Remove(category);throw;}return category;}
 public void RenameCategory(string id,string name,string color=null){var category=Categories.FirstOrDefault(c=>c.Id==id);if(category==null)throw new ArgumentException("Category unavailable");if(color!=null&&!ValidColor(color))throw new ArgumentException("#RRGGBB");string previous=category.Name,oldColor=category.Color;category.Name=ValidateCategoryName(name,id);category.Color=color??oldColor;try{SaveCategories();}catch{category.Name=previous;category.Color=oldColor;throw;}}
 // The folder index is authoritative. Commit its removal once; older membership IDs
 // are normalized on load, so deleting a folder never requires a two-file transaction.
 public void DeleteCategory(string id){int index=Categories.FindIndex(c=>c.Id==id);if(index<0)throw new ArgumentException(Locale.Language=="en-US"?"Folder unavailable":"标签不存在");var category=Categories[index];Categories.RemoveAt(index);try{SaveCategories();}catch{Categories.Insert(index,category);throw;}foreach(var memory in Items){if(memory.ProjectId==id)memory.ProjectId="";if(memory.TagIds.Remove(id))memory.CategoryId=memory.TagIds.FirstOrDefault();}}
 public bool HasCategory(string id){return !string.IsNullOrEmpty(id)&&Categories.Any(c=>c.Id==id);}
 public void AssignCategory(Memory memory,string id){if(!Items.Contains(memory)||(!string.IsNullOrEmpty(id)&&!HasCategory(id)))throw new ArgumentException("Category or memory unavailable");SetTags(memory,string.IsNullOrEmpty(id)?new List<string>():new List<string>{id});}
 public void ToggleTag(Memory m,string id){
  if(!Items.Contains(m)||!HasCategory(id))throw new ArgumentException("Category or memory unavailable");
  var next=new List<string>(m.TagIds);
  if(!next.Remove(id))next.Add(id);
  SetTags(m,next);
 }
 void SetTags(Memory m,List<string> next){
  var previous=m.TagIds;
  m.TagIds=next;m.CategoryId=next.FirstOrDefault();
  try{Save();}catch{m.TagIds=previous;m.CategoryId=previous.FirstOrDefault();throw;}
 }
}
}
