using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
public partial class Library {
 public void MoveToProject(Memory item,string id){
  if(!Items.Contains(item)||id==null||(id!=""&&!HasCategory(id)))throw new ArgumentException("Invalid project or item");
  string old=item.ProjectId;
  item.ProjectId=id;
  try{Save();}catch{item.ProjectId=old;throw;}
 }
}
public partial class MainWindow {
 string activeProject;
 void EditProject(string id){
  var c=lib.Categories.FirstOrDefault(x=>x.Id==id);
  var dialog=new CategoryDialog(c==null?CategoryText("新建收纳盒","New box"):CategoryText("重命名收纳盒","Rename box"),CategoryText("收纳盒与标签共享名称。","Project folders share names with tags."),c==null?"":c.Name,null,value=>{
   if(c==null)activeProject=lib.CreateCategory(value).Id;else lib.RenameCategory(id,value);
  }){Owner=this};
  if(dialog.ShowDialog()==true)Refresh();
 }
 MenuItem ProjectAction(string label,Action action){
  var entry=new MenuItem{Header=new TextBlock{Text=label}};
  entry.Click+=(s,e)=>action();return entry;
 }
 MenuItem ProjectMenu(Memory m){
  var menu=new MenuItem{Header=CategoryText("移入收纳盒…","Move to box…")};
  Action<string> move=id=>{
   try{lib.MoveToProject(m,id);}catch(Exception ex){status.Text=ex.Message;return;}
   Refresh();
  };
  foreach(var c in lib.Categories){string id=c.Id;menu.Items.Add(ProjectAction(c.Name,()=>move(id)));}
  menu.Items.Add(ProjectAction(CategoryText("未归类","Uncategorized"),()=>move("")));
  return menu;
 }
}
}
