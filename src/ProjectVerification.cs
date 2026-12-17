using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Moment {
public partial class MainWindow {
 internal static void VerifyProjects(string root){
  Directory.CreateDirectory(root);
  var lib=new Library(Path.Combine(root,Guid.NewGuid().ToString("N")));
  var a=lib.CreateCategory("旅行");var b=lib.CreateCategory("日常");
  string photo=Path.Combine(root,"photo.png");
  using(var bitmap=new System.Drawing.Bitmap(12,12))bitmap.Save(photo,System.Drawing.Imaging.ImageFormat.Png);
  var item=lib.Import(photo,b.Id);
  lib.ToggleTag(item,a.Id);
  var files=new[]{".mp4",".mp3",".pdf"}.Select(ext=>Path.Combine(root,"file"+ext)).ToArray();
  foreach(var file in files)File.WriteAllText(file,file);
  int failed,skipped;
  if(lib.ImportBatch(files,null,out failed,out skipped,null,a.Id)!=3)throw new Exception("Project import");
  var w=new MainWindow(lib);w.RemoveOpeningForPreview();
  w.ShowRailDocuments();
  Action<string> select=id=>w.cards.Children.OfType<Button>().Single(x=>(string)x.Tag==id).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  Action back=()=>((Button)w.boxHeader.Children[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(w.cards.Children.Count!=4)throw new Exception("Unexpected fixed boxes");
  select("");
  if(w.Visible().Count!=0||w.boxHeader.Visibility!=Visibility.Visible)throw new Exception("Uncategorized");
  back();
  if(w.cards.Children.Count!=4||w.boxHeader.Visibility!=Visibility.Collapsed)throw new Exception("Back");
  select(a.Id);
  if(w.Visible().Count!=3||!w.Visible().Any(x=>x.Audio)||!w.Visible().Any(x=>x.Video)||!w.Visible().Any(x=>x.Document))throw new Exception("Mixed box");
  w.SelectAttribute(2);
  if(!w.Visible().Single().Document)throw new Exception("PDF filter");
  back();select(b.Id);
  if(w.Visible().Count!=0)throw new Exception("Photo under PDF filter");
  w.SelectAttribute(0);
  if(w.Visible().Single()!=item)throw new Exception("Photo box");
  var menu=w.BuildCardContextMenu(item,delegate{});
  menu.RaiseEvent(new RoutedEventArgs(ContextMenu.OpenedEvent));
  var move=(MenuItem)menu.Items[1];
  ((MenuItem)move.Items[0]).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
  if(w.Visible().Count!=0||item.TagIds.Count!=2||new Library(lib.Root).Items.Single(x=>x.Id==item.Id).ProjectId!=a.Id)throw new Exception("Move or tag preservation");
  w.ShowRailHome();if(w.Visible().Count!=4)throw new Exception("Home");
  w.ShowRailPhotos();if(!w.Visible().Single().IsPhoto)throw new Exception("Photo");
  w.ShowRailVideos();if(!w.Visible().Single().Video)throw new Exception("Video");
  w.ShowRailDocuments();select(a.Id);
  if(w.Visible().Count!=4||!w.Visible().Contains(item))throw new Exception("Mixed move");
  using(File.Open(Path.Combine(lib.Root,"library.xml"),FileMode.Open,FileAccess.Read,FileShare.None)){
   try{lib.MoveToProject(item,b.Id);throw new Exception("Expected failed write");}catch(IOException){}
   if(item.ProjectId!=a.Id)throw new Exception("Rollback");
  }
  lib.RenameCategory(a.Id,"远行");w.Refresh();if(w.BoxTitle()!="远行")throw new Exception("Rename");
  w.CommitFolderDeletion(a.Id);w.Refresh();
  var reload=new Library(lib.Root);
  if(w.activeProject!=null||w.Visible().Count!=4||reload.Items.Any(m=>m.ProjectId!=""||!File.Exists(reload.PathOf(m)))||reload.Items.Single(m=>m.Id==item.Id).TagIds.Single()!=b.Id)throw new Exception("Delete fallback");
  w.Close();File.WriteAllText(Path.Combine(root,"project-tests.txt"),"PASS: mixed import, project boxes, click, back, empty state, card move, tags, type filters, rollback, rename, delete and reload");
 }
}
}
