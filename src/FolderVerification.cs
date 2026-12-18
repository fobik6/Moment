using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace Moment {
public partial class MainWindow {
 internal static void VerifyFolders(string root){if(!new System.Collections.Generic.HashSet<string>(Library.Documents).SetEquals(documentFormats.Keys))throw new Exception("Document format coverage mismatch");VerifyProjects(Path.Combine(root,"Projects"));VerifyCategories(root);var library=new Library(Path.Combine(root,"Library"));var travel=library.Categories.First(c=>c.Name=="山海之间 & 2026");var memories=library.Items.Where(m=>m.CategoryId==travel.Id).ToList();var hashes=library.Items.ToDictionary(m=>m.Id,m=>File.ReadAllBytes(library.PathOf(m)));int originalCount=library.Items.Count;
 var window=new MainWindow(library);window.RemoveOpeningForPreview();
 var trashPreview=window.BuildTrashWindow();SettingsVerification.Render(trashPreview,590,424,Path.Combine(root,"trash-empty.png"));trashPreview.Close();
 library.Trash.Add(new DeletedMemory{Item=library.Items.First(),DeletedAt=DateTime.UtcNow.AddDays(-2)});
 var filledPreview=window.BuildTrashWindow();SettingsVerification.Render(filledPreview,590,424,Path.Combine(root,"trash-list.png"));filledPreview.Close();
 library.Trash.RemoveAt(library.Trash.Count-1);
 if(!window.preferences.TagDrawerEnabled||window.drawerPullHandle.Visibility!=Visibility.Collapsed)throw new Exception("Unexpected home handle");
 Action<Button> click=button=>button.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
 foreach(int days in new[]{1,7,30}){
  window.dateDays=days;
  if(!window.MatchesImportDate(DateTime.Today.AddDays(1-days))||window.MatchesImportDate(DateTime.Today.AddDays(-days)))throw new Exception("Import day boundary");
 }
 window.dateDays=0;
 if(!window.MatchesImportDate(window.fromDate)||!window.MatchesImportDate(window.toDate.AddHours(23))||window.MatchesImportDate(window.toDate.AddDays(1)))throw new Exception("Custom date boundary");
 click(window.documentRail);
 foreach(Button handle in new Button[]{window.attributeHandle,window.drawerPullHandle}){
  Interaction.Reset(handle);
  if(handle.FocusVisualStyle!=null||handle.Template!=DrawerPullTemplate())throw new Exception("Sidebar handle style lost");
 }
 click(window.attributeHandle);
 if(window.attributePanel.Visibility!=Visibility.Collapsed||window.attributeHandle.Visibility!=Visibility.Visible)throw new Exception("Document collapse failed");
 click(window.attributeHandle);
 if(window.attributePanel.Visibility!=Visibility.Visible)throw new Exception("Document reopen failed");
 if(window.cards.Children.Count!=library.Categories.Count+2)throw new Exception("Unexpected project boxes");
 click(window.allNav);
 if(window.attributeHandle.Visibility!=Visibility.Collapsed)throw new Exception("Document handle leaked");
 foreach(var page in new[]{window.allNav,window.photoRail,window.videoRail,window.documentRail,window.favoriteNav,window.musicRail}){
  click(window.folderRail);
  if(window.musicVisible||window.folderDrawerOpen||window.drawerPullHandle.Visibility!=Visibility.Visible)throw new Exception("Tags must start closed");
  foreach(bool open in new[]{true,false,true}){
   click(window.drawerPullHandle);
   if(window.folderDrawerOpen!=open||window.drawerPullHandle.Visibility!=Visibility.Visible)throw new Exception("Handle toggle failed");
  }
  click(page);
  if(window.folderDrawerOpen||window.drawerPullHandle.Visibility!=Visibility.Collapsed)throw new Exception("Drawer leaked to "+page.Tag);
  click(window.drawerPullHandle);
  if(window.folderDrawerOpen)throw new Exception("Hidden handle still active");
 }
 click(window.folderRail);
 if(window.musicVisible||window.folderDrawerOpen||window.drawerPullHandle.Visibility!=Visibility.Visible)throw new Exception("Tags did not exit music");
 window.preferences.TagDrawerEnabled=false;window.ApplyAppearance();
 window.drawerPullHandle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
 if(window.drawerPullHandle.Visibility!=Visibility.Collapsed||window.folderDrawerOpen||window.musicVisible)throw new Exception("Disabled handle must be inactive");
 for(int i=0;i<2;i++){
  window.folderRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.folderDrawerOpen||!window.TagOverview||window.selectedCategoryId!=null||window.root.ColumnDefinitions[0].Width.Value!=RailWidth)throw new Exception("Disabled drawer must show tag covers");
 }
 window.preferences.TagDrawerEnabled=true;window.ApplyAppearance();
 if(window.folderDrawerOpen)throw new Exception("Enabling should wait for a click");
 click(window.drawerPullHandle);
 if(!window.folderDrawerOpen)throw new Exception("Manual open failed");
 window.preferences.TagDrawerEnabled=false;window.ApplyAppearance();
 if(window.folderDrawerOpen||window.folderDrawer.Visibility!=Visibility.Collapsed)throw new Exception("Disabling must close drawer");
 window.preferences.TagDrawerEnabled=true;window.sortOrder=0;window.sortButton.Content=window.SortOrderLabel();window.selectedCategoryId=travel.Id;window.ApplyAppearance();
 var content=(UIElement)window.Content;window.Content=null;var host=new Border{Child=content,Background=window.Background};host.Resources.MergedDictionaries.Add(window.Resources);host.Measure(new Size(1200,820));host.Arrange(new Rect(0,0,1200,820));host.UpdateLayout();Action verifyHandleGap=()=>{
  var handle=window.drawerPullHandle;
  if(handle.ActualWidth<=0||handle.TranslatePoint(new Point(handle.ActualWidth,0),host).X>=window.libraryPanel.TranslatePoint(new Point(),host).X)
   throw new Exception("Tag handle overlaps gallery");
 };
 verifyHandleGap();
 SettingsVerification.Render(host,1200,820,Path.Combine(root,"icon-rail-preview.png"));click(window.drawerPullHandle);host.UpdateLayout();verifyHandleGap();if(!window.folderDrawerOpen||window.folderDrawer.Visibility!=Visibility.Visible||window.root.ColumnDefinitions[0].Width.Value!=RailWidth+12+DrawerWidth)throw new Exception("Handle did not open drawer");if(window.categoryRows.TranslatePoint(new Point(0,0),host).Y<=window.folderHomeButton.TranslatePoint(new Point(0,0),host).Y)throw new Exception("Folders are not under All memories");window.categoryToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));host.UpdateLayout();if(window.folderTree.Visibility!=Visibility.Collapsed)throw new Exception("Collapse failed");if(window.folderTree.BorderThickness.Left!=0)throw new Exception("Folder guide line still present");window.categoryToggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));host.UpdateLayout();if(window.folderTree.Visibility!=Visibility.Visible)throw new Exception("Expand failed");SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-hierarchy-preview.png"));var actions=(FrameworkElement)window.BuildFolderActions(travel.Id,()=>{});SettingsVerification.Render(actions,184,205,Path.Combine(root,"folder-actions-preview.png"));
 VerifyRailControls(window,host,root);VerifyFolderEditor(window,host,root);window.selectedCategoryId=travel.Id;window.favorites=false;window.recentOnly=false;window.Refresh();var cancelled=window.BuildFolderDeleteDialog(travel.Id);if(cancelled.NameInput!=null||cancelled.CategoryInput!=null||cancelled.SaveButton.IsDefault)throw new Exception("Deletion confirmation must have no editor and default to cancel");RenderCategoryDialog(cancelled,Path.Combine(root,"delete-folder-preview.png"));cancelled.Close();if(!library.HasCategory(travel.Id)||memories.Any(m=>m.CategoryId!=travel.Id))throw new Exception("Cancelled deletion changed data");
 using(var locked=File.Open(Path.Combine(library.Root,"categories.xml"),FileMode.Open,FileAccess.Read,FileShare.None)){bool rejected=false;try{window.CommitFolderDeletion(travel.Id);}catch(IOException){rejected=true;}if(!rejected||!library.HasCategory(travel.Id)||window.selectedCategoryId!=travel.Id||memories.Any(m=>m.CategoryId!=travel.Id))throw new Exception("Failed deletion did not roll back folder and selection");}
 // Lock media metadata to prove deletion only atomically commits the folder index.
 using(var locked=File.Open(Path.Combine(library.Root,"library.xml"),FileMode.Open,FileAccess.Read,FileShare.None))window.CommitFolderDeletion(travel.Id);
 window.Refresh();if(window.selectedCategoryId!=""||window.Visible().Count!=library.Items.Count||library.HasCategory(travel.Id)||memories.Any(m=>m.CategoryId!=null))throw new Exception("Deleted-folder media did not return to Uncategorized");var restarted=new Library(library.Root);if(restarted.HasCategory(travel.Id)||restarted.Items.Any(m=>m.CategoryId==travel.Id)||restarted.Items.Count!=originalCount)throw new Exception("Deletion did not persist across restart");foreach(var memory in restarted.Items)if(!File.ReadAllBytes(restarted.PathOf(memory)).SequenceEqual(hashes[memory.Id]))throw new Exception("Folder deletion changed media files");var blank=restarted.CreateCategory("空文件夹");restarted.DeleteCategory(blank.Id);if(new Library(restarted.Root).HasCategory(blank.Id))throw new Exception("Empty folder deletion failed");var reused=restarted.CreateCategory(travel.Name);if(reused.Id==travel.Id||restarted.Items.Any(m=>m.CategoryId==reused.Id))throw new Exception("Reused folder name reattached old memories");restarted.Save();var final=new Library(restarted.Root);if(final.Items.Any(m=>!string.IsNullOrEmpty(m.CategoryId)))throw new Exception("Uncategorized membership was not saved");window.Close();File.WriteAllText(Path.Combine(root,"folder-tests.txt"),"PASS: project boxes, compact icon rail, folder drawer, hierarchy under All memories, expand/collapse, no guide line, folder actions menu, modern deletion confirmation, cancellation, failed-delete rollback, atomic deletion with media metadata locked, selected-folder fallback, photo/video bytes preserved, restart persistence, empty folder deletion, reused name gets fresh ID.");
 }
}
}
