using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Moment {
public partial class Library {
 internal void CommitRemoval(HashSet<Memory> targets) {
  lock(sync) {
   var before=Items;
   if(RemoveMemories(targets.Contains)==0)return;
   try { Save(); }
   catch { Items=before; RebuildHashIndex(); throw; }
  }
  foreach(var item in targets) {
   try { File.Delete(PathOf(item)); }
   catch(Exception ex) { AppLog.Write("remove-file",ex); }
  }
 }
}

public static class RemovalEffect {
 const int Milliseconds=180;
 internal static Task Play(Border card) {
  var done=new TaskCompletionSource<bool>();
  var scale=new ScaleTransform();
  card.RenderTransformOrigin=new Point(.5,.5);
  card.RenderTransform=scale;
  var duration=TimeSpan.FromMilliseconds(Milliseconds);
  var shrink=new DoubleAnimation(1,.84,duration){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}};
  var fade=new DoubleAnimation(card.Opacity,0,duration);
  fade.Completed+=(s,e)=>done.TrySetResult(true);
  card.Unloaded+=(s,e)=>done.TrySetResult(true);
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,shrink);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,shrink);
  card.BeginAnimation(UIElement.OpacityProperty,fade);
  return done.Task;
 }
 public static void Verify(string root,string sample) {
  var card=new Border();
  var watch=Stopwatch.StartNew();
  var task=Play(card);
  var pump=new DispatcherFrame();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(10)};
  bool middle=false;
  timer.Tick+=(s,e)=>{
   if(card.Opacity>0 && card.Opacity<1)middle=true;
   if(task.IsCompleted || watch.ElapsedMilliseconds>1500)pump.Continue=false;
  };
  timer.Start(); Dispatcher.PushFrame(pump); timer.Stop(); watch.Stop();
  if(!middle || !task.IsCompleted || card.Opacity>.001 || ((ScaleTransform)card.RenderTransform).ScaleX>.85 || Milliseconds>220)
   throw new Exception("Removal fade failed");
  MainWindow.VerifyRemoval(root,sample);
  File.WriteAllText(Path.Combine(root,"removal-animation-tests.txt"),"PASS: scale and fade "+watch.ElapsedMilliseconds+" ms, card reuse, batch removal, persistence and rollback.");
 }
}

public partial class MainWindow {
 bool removing;
 async Task RemoveTargets(List<Memory> targets) {
  if(removing || importing || targets.Count==0)return;
  removing=true;
  var library=lib;
  var set=new HashSet<Memory>(targets);
  var ids=new HashSet<string>(targets.Select(m=>m.Id));
  bool enabled=root.IsHitTestVisible;
  root.IsHitTestVisible=false;
  try {
   var card=targets.Count==1?cards.Children.OfType<Border>().FirstOrDefault(c=>ids.Contains(c.Tag as string)):null;
   var commit=Task.Factory.StartNew(()=>library.CommitRemoval(set),System.Threading.CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);
   if(Interaction.Enabled && card!=null && card.IsLoaded)await RemovalEffect.Play(card);
   if(!libraryView)RemoveVisibleCards(ids);
   try { await commit; }
   catch(Exception ex) { Refresh(); MessageBox.Show(this,ex.Message); return; }
   selectedIds.ExceptWith(ids);
   UpdateBatchBar();
   if(libraryView||filter=="文档")Refresh();
   else {
    RefreshCategoryNavigation();
    UpdatePhotoCarousel();
    
   }
   status.Text=CategoryText("已移除 "+targets.Count+" 个项目","Removed "+targets.Count+" item(s)");
  } finally { root.IsHitTestVisible=enabled; removing=false; }
 }

 void RemoveVisibleCards(HashSet<string> ids) {
  int groupCount=0,total=0;
  for(int i=cards.Children.Count-1;i>=0;i--) {
   var header=cards.Children[i] as StackPanel;
   if(header!=null) {
    if(groupCount==0)cards.Children.RemoveAt(i);
    else ((TextBlock)header.Children[header.Children.Count-1]).Text=groupCount.ToString();
    groupCount=0;
   } else {
    var card=cards.Children[i] as Border;
    if(card==null || card.Tag as string=="empty")continue;
    if(ids.Contains(card.Tag as string))cards.Children.RemoveAt(i);
    else {groupCount++;total++;}
   }
  }
  if(visibleCount!=null)visibleCount.Text=total+CategoryText(" 个项目"," items");
  if(cards.Children.Count==0){cards.Children.Add(EmptyState());ResizeCards();}
  else if(cards.Children[0] is StackPanel)((StackPanel)cards.Children[0]).Margin=new Thickness(0,0,0,13);
 }

 internal static void VerifyRemoval(string folder,string sample) {
  var library=new Library(Path.Combine(folder,"RemovalTest"));
  new Preferences{Feedback=false}.Save(library.Root);
  var first=library.Import(sample);
  var second=library.Import(sample);
  var last=library.Import(sample);
  var window=new MainWindow(library);
  var kept=window.cards.Children.OfType<Border>().First(c=>c.Tag as string==last.Id);
  window.RemoveVisibleCards(new HashSet<string>{first.Id});
  library.CommitRemoval(new HashSet<Memory>{first});
  if(!window.cards.Children.Contains(kept) || File.Exists(library.PathOf(first)) || new Library(library.Root).Items.Count!=2)throw new Exception("Single removal failed");
  var batch=new HashSet<Memory>{second,last};
  Directory.CreateDirectory(Path.Combine(library.Root,"library.xml.tmp"));
  try { library.CommitRemoval(batch); throw new Exception("Expected write failure"); }
  catch(UnauthorizedAccessException) {}
  Directory.Delete(Path.Combine(library.Root,"library.xml.tmp"));
  if(library.Items.Count!=2 || !File.Exists(library.PathOf(second)))throw new Exception("Rollback failed");
  library.CommitRemoval(batch);
  window.RemoveVisibleCards(new HashSet<string>{second.Id,last.Id});
  if(new Library(library.Root).Items.Count!=0 || File.Exists(library.PathOf(last)) || window.cards.Children.Count!=1 || ((Border)window.cards.Children[0]).Tag as string!="empty")throw new Exception("Batch removal failed");
  window.Close();
 }
}
}
