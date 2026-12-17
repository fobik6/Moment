using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Moment {
public partial class MainWindow {
 internal static void VerifyTags(string folder){
  Directory.CreateDirectory(folder);
  var library=new Library(Path.Combine(folder,Guid.NewGuid().ToString("N")));
  new Preferences{RailAutoHideSeconds=30}.Save(library.Root);
  if(Preferences.Load(library.Root).RailAutoHideSeconds!=0)throw new Exception("Legacy rail preference");
  new Preferences{RailAutoHideSeconds=30,RailDelayConfigured=true}.Save(library.Root);
  if(Preferences.Load(library.Root).RailAutoHideSeconds!=30)throw new Exception("Explicit rail preference");
  var trip=library.CreateCategory("旅行");
  var nature=library.CreateCategory("自然","#10B981");
  var light=library.CreateCategory("光影","#F59E0B");
  var files=Directory.GetFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Web","Screen"),"*.jpg");
  for(int i=0;i<6;i++){
   var m=library.Import(files[i%files.Length],i<3?trip.Id:i<5?nature.Id:null);
   m.Name=new[]{"远行","初见","漫游","暮色","晴空","周末"}[i];
   m.Added=new DateTime(2026,12,15).AddDays(-(i/3)).AddMinutes(-i+30);
   if(i==0||i==2)library.ToggleTag(m,nature.Id);
   if(i==0||i==4)library.ToggleTag(m,light.Id);
   PutThumbnail(ThumbKey(library.PathOf(m)),DecodeThumbnail(library.PathOf(m),480));
  }
  library.Save();
  string xml=Path.Combine(library.Root,"library.xml");
  File.WriteAllText(xml,File.ReadAllText(xml).Replace("<TagIds>\r\n      <string>"+trip.Id+"</string>\r\n    </TagIds>",""));
  library=new Library(library.Root);
  var first=library.Items.First(m=>m.Name=="远行");
  if(first.TagIds.Count!=3||library.Items.First(m=>m.Name=="初见").TagIds.Single()!=trip.Id)throw new Exception("Tag reload failed");
  new Preferences{Feedback=false}.Save(library.Root);
  var w=new MainWindow(library);w.RemoveOpeningForPreview();
  if(w.libraryView||w.folderDrawerOpen)throw new Exception("Defaults");
  w.selectedCategoryId=light.Id;if(w.Visible().Count!=2)throw new Exception("Secondary filter");w.selectedCategoryId=null;
  var child=(FrameworkElement)w.Content;w.Content=null;
  var host=new Border{Child=child,Background=w.Background};host.Resources.MergedDictionaries.Add(w.Resources);
  for(int i=0;i<4;i++){
   w.sortOrder=i;w.sortButton.Content=w.SortOrderLabel();w.Refresh();
   if(i==0||i==2)SettingsVerification.Render(host,1440,i==2?1190:900,Path.Combine(folder,i==0?"dates.png":"tags.png"));
   if(w.cards.Children.OfType<StackPanel>().Count()!=(i==3?0:i==2?3:2))throw new Exception("Grouping");
  }
  var menu=w.BuildTagMenu(w.BuildTagChips(first),first);
  SettingsVerification.Render(menu,254,216,Path.Combine(folder,"menu.png"));
  var panel=(StackPanel)menu.Child;
  var entries=(StackPanel)((ScrollViewer)panel.Children[0]).Content;
  var check=(CheckBox)entries.Children[1];
  check.IsChecked=false;check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
  if(first.TagIds.Contains(nature.Id))throw new Exception("Uncheck "+((TextBlock)panel.Children[4]).Text);
  check.IsChecked=true;check.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
  if(first.TagIds.Last()!=nature.Id)throw new Exception("Recheck");
  library.ToggleTag(first,light.Id);
  var create=(DockPanel)panel.Children[2];
  ((TextBox)create.Children[1]).Text="测试";
  ((Button)create.Children[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(library.Categories.Count!=4||first.TagIds.Last()!=library.Categories.Last().Id)throw new Exception("Quick creation: "+((TextBlock)panel.Children[4]).Text+" count "+library.Categories.Count);
  w.Close();library.DeleteCategory(trip.Id);
  if(first.CategoryId!=nature.Id||new Library(library.Root).Items.First(m=>m.Id==first.Id).CategoryId!=nature.Id)throw new Exception("Primary fallback");
  File.WriteAllText(Path.Combine(folder,"pass.txt"),"PASS");
 }
}
}
