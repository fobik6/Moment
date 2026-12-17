using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace Moment {
public partial class MainWindow {
 sealed class FolderInputSource:PresentationSource {
  public override Visual RootVisual {get;set;}
  public override bool IsDisposed {get{return false;}}
  protected override CompositionTarget GetCompositionTargetCore(){return null;}
 }
 static void SendFolderKey(UIElement target,Key key){var input=new KeyEventArgs(Keyboard.PrimaryDevice,new FolderInputSource(),Environment.TickCount,key){RoutedEvent=Keyboard.PreviewKeyDownEvent};target.RaiseEvent(input);if(!input.Handled)throw new Exception("Folder shortcut not handled: "+key);}
 static void VerifyFolderEditor(MainWindow window,FrameworkElement host,string root){
  int originalCount=window.lib.Categories.Count;window.SetFolderDrawer(true);
  bool dismissed=false;var context=(Border)window.BuildFolderActions(null,()=>dismissed=true);var create=((StackPanel)context.Child).Children.OfType<Button>().Single();create.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(!dismissed)throw new Exception("Context menu creation did not dismiss menu");
  if(window.folderEditor.Visibility!=Visibility.Visible)throw new Exception("New folder did not open inline editor");
  window.folderNameInput.Text=" ";window.folderSave.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.folderEditorError.Visibility!=Visibility.Visible||window.lib.Categories.Count!=originalCount)throw new Exception("Blank inline folder name accepted");
  window.folderNameInput.Text=window.lib.Categories[0].Name;window.folderSave.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.folderEditorError.Visibility!=Visibility.Visible||window.lib.Categories.Count!=originalCount)throw new Exception("Duplicate inline folder name accepted");
  SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-editor-error-preview.png"));
  window.folderCancel.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.folderEditor.Visibility!=Visibility.Collapsed||window.lib.Categories.Count!=originalCount)throw new Exception("Cancel created a folder");
  window.NewCategory();window.folderNameInput.Text="  周末散步  ";SendFolderKey(window.folderNameInput,Key.Enter);
  string id=window.selectedCategoryId;var created=window.lib.Categories.Single(c=>c.Id==id);
  if(created.Name!="周末散步"||window.lib.Categories.Count!=originalCount+1||window.folderEditor.Visibility!=Visibility.Collapsed||window.Visible().Count!=0)throw new Exception("Inline create/trim/selection failed");
  SendFolderKey(window.folderRowButtons[id],Key.F2);window.folderNameInput.Text="取消的名字";SendFolderKey(window.folderNameInput,Key.Escape);
  if(!window.folderDrawerOpen||window.folderEditor.Visibility!=Visibility.Collapsed)throw new Exception("Esc should cancel editor and retain drawer");
  if(created.Name!="周末散步")throw new Exception("Cancel renamed a folder");
  var folderActions=(Border)window.BuildFolderActions(id,()=>{});var commands=((StackPanel)folderActions.Child).Children.OfType<Button>().ToList();if(commands.Count!=3)throw new Exception("Folder context menu must offer create, rename and delete");commands[1].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));window.folderNameInput.Text="光影日记";
  SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-inline-rename-preview.png"));
  window.folderSave.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(created.Name!="光影日记"||created.Id!=id||new Library(window.lib.Root).Categories.Single(c=>c.Id==id).Name!="光影日记")throw new Exception("Inline rename did not persist");
  window.RenameCategory(id);window.folderNameInput.Text="失败的名字";
  using(var locked=File.Open(Path.Combine(window.lib.Root,"categories.xml"),FileMode.Open,FileAccess.Read,FileShare.None))window.folderSave.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(created.Name!="光影日记"||window.folderEditor.Visibility!=Visibility.Visible||window.folderEditorError.Visibility!=Visibility.Visible)throw new Exception("Write failure did not retain inline editor");
  window.SetFolderDrawer(false);
  if(window.folderEditor.Visibility!=Visibility.Collapsed||created.Name!="光影日记")throw new Exception("Closing drawer committed draft");
  window.SetFolderDrawer(true);window.filter="全部";window.folderRowButtons["__all"].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.selectedCategoryId!=null||window.Visible().Count!=window.lib.Items.Count)throw new Exception("All memories row failed");
  window.folderRowButtons[""].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.selectedCategoryId!=""||window.Visible().Any(m=>window.lib.HasCategory(m.CategoryId)))throw new Exception("Uncategorized row failed");
  var populated=window.lib.Categories.First(c=>window.lib.Items.Any(m=>m.CategoryId==c.Id));window.folderRowButtons[populated.Id].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
  if(window.selectedCategoryId!=populated.Id||window.Visible().Any(m=>m.CategoryId!=populated.Id))throw new Exception("Folder row click failed");
  SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-redesign-preview.png"));var blankMenu=(FrameworkElement)window.BuildFolderActions(null,()=>{});SettingsVerification.Render(blankMenu,184,88,Path.Combine(root,"folder-blank-context-preview.png"));
  window.CommitFolderDeletion(id);window.Refresh();
  var temporary=window.lib.Categories.ToList();foreach(var category in temporary)window.lib.Categories.Remove(category);window.Refresh();
  SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-empty-preview.png"));
  window.NewCategory();SettingsVerification.Render(host,1000,700,Path.Combine(root,"folder-small-editor-preview.png"));window.CancelFolderEdit(false);
  window.lib.Categories.AddRange(temporary);window.Refresh();
  window.preferences.Language="en-US";window.ApplyAppearance();window.NewCategory();SettingsVerification.Render(host,1200,820,Path.Combine(root,"folder-english-preview.png"));window.CancelFolderEdit(false);
  if(window.folderSave.Content as string!="Create"||((StackPanel)((Border)window.BuildFolderActions(null,()=>{})).Child).Children.OfType<Button>().Single().Content as string!="New tag")throw new Exception("Folder editor localization failed");
  window.preferences.Language="zh-CN";window.ApplyAppearance();
  File.WriteAllText(Path.Combine(root,"folder-editor-tests.txt"),"PASS: blank-area context menu creates folders, folder context menu offers create/rename/delete, inline creation, trim, blank/duplicate validation, cancel create/rename, Enter saves, F2 opens rename, Esc cancels editor without closing drawer, stable rename ID and restart persistence, failed-write rollback with draft retained, drawer close cancels draft, all/uncategorized/custom folder navigation, empty state, minimum-size editor, English interface.");
 }
}
}
