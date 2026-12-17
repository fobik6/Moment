using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading.Tasks;

namespace Moment {
public class DeletedMemory {
 public Memory Item;
 public bool Music;
 public DateTime DeletedAt;
 public int Position;
 public override string ToString(){return DeletedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+"    "+Item.Name;}
}
public partial class Library {
 internal readonly List<DeletedMemory> Trash=new List<DeletedMemory>();
 string Bin {get{return Path.Combine(Root,".trash");}}
 string Stored(Memory m){return Path.Combine(Bin,m.File);}
 string Record(Memory m){return Stored(m)+".deleted.xml";}
 static readonly XmlSerializer trashXml=new XmlSerializer(typeof(DeletedMemory));
 void LoadTrash(){
  if(!Directory.Exists(Bin))return;
  MusicLibrary music=null;
  foreach(string file in Directory.GetFiles(Bin,"*.deleted.xml")){
   try{
    DeletedMemory d;
    using(var stream=File.OpenRead(file))d=(DeletedMemory)trashXml.Deserialize(stream);
    var m=d.Item;
    if(string.IsNullOrEmpty(m.File)||m.File=="."||m.File==".."||m.File.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Record(m)!=file||d.DeletedAt==default(DateTime))continue;
    // The active index decides which side owns a file after an interrupted move.
    if(d.Music&&music==null)music=new MusicLibrary(Root);
    if(d.Music?music.Items.Any(x=>x.Id==m.Id&&x.File==m.File):Items.Any(x=>x.Id==m.Id&&x.File==m.File)){
     if(!File.Exists(PathOf(m)))File.Move(Stored(m),PathOf(m));
     if(!File.Exists(Stored(m)))File.Delete(file);
     continue;
    }
    if(!File.Exists(Stored(m))){
     if(File.Exists(PathOf(m))&&!Items.Any(x=>String.Equals(x.File,m.File,StringComparison.OrdinalIgnoreCase)))File.Move(PathOf(m),Stored(m));
     else continue;
    }
    Trash.Add(d);
    if(d.DeletedAt<DateTime.UtcNow.AddDays(-30))Purge(d);
   }catch(Exception ex){AppLog.Write("trash-load",ex);}
  }
 }
 internal Memory TrashMusic(MusicLibrary music,MusicItem item,int index){
  lock(sync){
   Directory.CreateDirectory(Bin);
   var m=new Memory{Id=item.Id,Name=item.Name,File=item.File,Audio=true};
   var d=new DeletedMemory{Item=m,Music=true,Position=index,DeletedAt=DateTime.UtcNow};
   using(var stream=new FileStream(Record(m),FileMode.CreateNew,FileAccess.Write))trashXml.Serialize(stream,d);
   try{File.Move(PathOf(m),Stored(m));}
   catch{File.Delete(Record(m));throw;}
   music.Items.RemoveAt(index);
   try{music.Save();}
   catch{music.Items.Insert(index,item);File.Move(Stored(m),PathOf(m));File.Delete(Record(m));throw;}
   Trash.Add(d);return m;
  }
 }
 void RestoreMusic(DeletedMemory d){
  var music=new MusicLibrary(Root);var m=d.Item;
  music.Items.Insert(Math.Max(0,Math.Min(d.Position,music.Items.Count)),new MusicItem{Id=m.Id,File=m.File,Name=m.Name});
  File.Move(Stored(m),PathOf(m));
  try{music.Save();}catch{File.Move(PathOf(m),Stored(m));throw;}
  Trash.Remove(d);
  try{File.Delete(Record(m));}catch(Exception ex){AppLog.Write("trash-record",ex);}
 }
 internal void CommitRemoval(HashSet<Memory> targets){
  lock(sync){
   Directory.CreateDirectory(Bin);
   var before=Items;
   var staged=new List<DeletedMemory>();
   try{
    for(int i=0;i<before.Count;i++){
     var m=before[i];
     if(!targets.Contains(m))continue;
     var d=new DeletedMemory{Item=m,DeletedAt=DateTime.UtcNow,Position=i};
     using(var stream=new FileStream(Record(m),FileMode.CreateNew,FileAccess.Write)){
      staged.Add(d);
      trashXml.Serialize(stream,d);
     }
     File.Move(PathOf(m),Stored(m));
    }
    if(RemoveMemories(targets.Contains)==0)return;
    Save();
    Trash.AddRange(staged);
   }catch{
    Items=before;RebuildHashIndex();
    foreach(var d in staged)try{
     var m=d.Item;
     if(!File.Exists(PathOf(m)))File.Move(Stored(m),PathOf(m));
     File.Delete(Record(m));
    }catch(Exception ex){AppLog.Write("trash-rollback",ex);}
    throw;
   }
  }
 }
 internal void Restore(IEnumerable<DeletedMemory> entries){
  lock(sync){
   var before=Items;
   var track=entries.FirstOrDefault(d=>d.Music&&Trash.Contains(d));
   if(track!=null){RestoreMusic(track);return;}
   var next=new List<Memory>(before);
   var moved=new List<DeletedMemory>();
   try{
    foreach(var d in entries.Where(Trash.Contains).OrderBy(x=>x.Position)){
     var m=d.Item;
     if(next.Any(x=>x.Id==m.Id))throw new IOException("项目已存在");
     File.Move(Stored(m),PathOf(m));moved.Add(d);
     next.Insert(Math.Max(0,Math.Min(d.Position,next.Count)),m);
    }
    Items=next;RebuildHashIndex();Save();
   }catch{
    Items=before;RebuildHashIndex();
    foreach(var d in moved)try{File.Move(PathOf(d.Item),Stored(d.Item));}catch(Exception ex){AppLog.Write("restore-rollback",ex);}
    throw;
   }
   foreach(var d in moved){
    Trash.Remove(d);
    try{File.Delete(Record(d.Item));}catch(Exception ex){AppLog.Write("trash-record",ex);}
   }
  }
 }
 internal void Purge(DeletedMemory d){
  lock(sync){
   if(!Trash.Contains(d))return;
   File.Delete(Stored(d.Item));File.Delete(Record(d.Item));Trash.Remove(d);
  }
 }
 internal static void TestTrash(string root){
  Directory.CreateDirectory(root);
  var sample=Path.Combine(root,"sample.png");File.WriteAllText(sample,"test");
  var l=new Library(Path.Combine(root,"Library"));var m=l.Import(sample);
  var tag=l.CreateCategory("tag").Id;var project=l.CreateCategory("project").Id;m.CategoryId=tag;m.TagIds.Add(tag);m.ProjectId=project;m.Favorite=true;
  l.CommitRemoval(new HashSet<Memory>{m});
  if(File.Exists(l.PathOf(m))||!File.Exists(l.Stored(m)))throw new Exception("move");
  var block=Path.Combine(l.Root,"library.xml.tmp");Directory.CreateDirectory(block);
  try{l.Restore(l.Trash.ToArray());throw new Exception("expected failure");}catch(UnauthorizedAccessException){}
  Directory.Delete(block);
  if(!File.Exists(l.Stored(m))||l.Items.Count!=0)throw new Exception("rollback");
  l.Restore(l.Trash.ToArray());
  l=new Library(l.Root);m=l.Items.Single();
  if(!m.Favorite||m.ProjectId!=project||m.CategoryId!=tag||!m.TagIds.Contains(tag)||File.ReadAllText(l.PathOf(m))!="test")throw new Exception("undo");
  l.CommitRemoval(new HashSet<Memory>{m});l=new Library(l.Root);
  l.Purge(l.Trash.Single());l=new Library(l.Root);
  if(l.Items.Count+l.Trash.Count!=0||Directory.GetFiles(l.Bin).Length!=0||!File.Exists(sample))throw new Exception("purge");
  var wav=Path.Combine(root,"sample.wav");File.Copy(sample,wav);
  var music=new MusicLibrary(l.Root){Owner=l};music.Remove(music.Import(wav));
  l=new Library(l.Root);l.Restore(l.Trash.ToArray());
  if(new MusicLibrary(l.Root).Items.Count!=1)throw new Exception("music");
  m=l.Import(sample);l.CommitRemoval(new HashSet<Memory>{m});
  var expired=l.Trash.Single();expired.DeletedAt=DateTime.UtcNow.AddDays(-31);
  using(var stream=File.Create(l.Record(m)))trashXml.Serialize(stream,expired);
  if(new Library(l.Root).Trash.Count!=0||File.Exists(l.Stored(m)))throw new Exception("expiry");
  File.WriteAllText(Path.Combine(root,"trash-tests.txt"),"PASS");
 }
}
public partial class MainWindow {
 Button undoButton;
 DispatcherTimer undoTimer=new DispatcherTimer();
 DateTime undoUntil;
 Library undoLibrary;
 DeletedMemory[] undoEntries;
 void SetupTrash(DockPanel row){
  var recent=Button(CategoryText("最近删除","Recently deleted"),ShowTrash,false);
  undoButton=Button(CategoryText("已移入最近删除 · 撤销","Moved to trash · Undo"),UndoRemoval,false);
  foreach(var b in new[]{recent,undoButton}){
   b.Height=26;b.Padding=new Thickness(9,0,9,0);b.Margin=new Thickness(0,0,8,0);
   DockPanel.SetDock(b,Dock.Left);row.Children.Add(b);
  }
  undoTimer.Tick+=(s,e)=>ForgetUndo();Closed+=(s,e)=>ForgetUndo();ForgetUndo();
 }
 void ForgetUndo(){undoTimer.Stop();if(musicChannel!=null)musicChannel.UndoMusic.Visibility=Visibility.Collapsed;undoButton.Visibility=Visibility.Collapsed;undoEntries=null;undoLibrary=null;}
 internal void OfferUndo(Library library,HashSet<Memory> set){
  ForgetUndo();undoLibrary=library;undoEntries=library.Trash.Where(d=>set.Contains(d.Item)).ToArray();
  undoUntil=DateTime.UtcNow.AddSeconds(5);undoButton.Visibility=Visibility.Visible;if(musicChannel!=null)musicChannel.UndoMusic.Visibility=Visibility.Visible;
  undoTimer.Interval=TimeSpan.FromSeconds(5);undoTimer.Start();
 }
 internal async void UndoRemoval(){
  if(removing||importing||(musicChannel!=null&&musicChannel.IsImporting)||undoLibrary!=lib||DateTime.UtcNow>=undoUntil)return;
  var entries=undoEntries;var library=lib;ForgetUndo();removing=true;root.IsHitTestVisible=false;
  try{await Task.Factory.StartNew(()=>library.Restore(entries),System.Threading.CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);if(musicChannel!=null&&entries.Any(d=>d.Music))musicChannel.ReloadMusic();Refresh();status.Text=CategoryText("已还原","Restored");}
  catch(Exception ex){MessageBox.Show(this,ex.Message);}
  finally{removing=false;root.IsHitTestVisible=true;}
 }
 internal void ShowTrash(){
  if(removing||importing||(musicChannel!=null&&musicChannel.IsImporting))return;
  var w=new Window{Owner=this,Title=CategoryText("最近删除 · 保留 30 天","Recently deleted · 30 days"),Width=550,Height=430,WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=UiTheme.IsLight?System.Windows.Media.Brushes.White:UiTheme.Brush("#202124")};
  var panel=new DockPanel{Margin=new Thickness(16)};w.Content=panel;
  var list=new ListBox{FontSize=14,Background=UiTheme.Wash,Foreground=UiTheme.Text};
  var actions=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
  DockPanel.SetDock(actions,Dock.Bottom);panel.Children.Add(actions);panel.Children.Add(list);
  Action reload=()=>{list.ItemsSource=lib.Trash.OrderByDescending(d=>d.DeletedAt).ToList();list.SelectedIndex=0;};
  Action<int> run=mode=>{
   var d=list.SelectedItem as DeletedMemory;if(d==null)return;
   if(mode!=0&&MessageBox.Show(w,mode==1?CategoryText("彻底删除？","Delete permanently?")+" "+d.Item.Name:CategoryText("清空回收站？全部项目将永久删除。","Permanently delete all items?"),w.Title,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   try{
    if(mode==0){lib.Restore(new[]{d});if(d.Music&&musicChannel!=null)musicChannel.ReloadMusic();Refresh();}
    else foreach(var x in mode==1?new[]{d}:lib.Trash.ToArray())lib.Purge(x);
   }catch(Exception ex){MessageBox.Show(w,ex.Message);}
   reload();
  };
  actions.Children.Add(Button(CategoryText("还原","Restore"),()=>run(0),true));
  actions.Children.Add(Button(CategoryText("彻底删除","Delete forever"),()=>run(1),false));
  actions.Children.Add(Button(CategoryText("清空回收站","Empty trash"),()=>run(2),false));
  reload();w.ShowDialog();
 }
}
}
