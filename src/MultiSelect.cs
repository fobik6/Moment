using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Moment {
public partial class MainWindow {
 readonly HashSet<string> selectedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 Border batchBar;
 TextBlock batchCount;
 int sortOrder;
 Button sortButton;

 string SortOrderLabel() {
  if (sortOrder == 1) return CategoryText("最早优先 ⇅", "Oldest first ⇅");
  if (sortOrder == 2) return CategoryText("按标签分组 ⇅","By tag ⇅");
  if (sortOrder == 3) return CategoryText("按名称排序 ⇅", "By name ⇅");
  return CategoryText("最新优先 ⇅", "Newest first ⇅");
 }

 void CycleSortOrder() {
  sortOrder = (sortOrder + 1) % 4;
  if (sortButton != null) sortButton.Content = SortOrderLabel();
  Refresh();
 }

 ContextMenu BuildCardContextMenu(Memory memory, Action toggleFavorite) {
  var menu = new ContextMenu();
  var openItem = new MenuItem { Header = memory.External ? CategoryText("使用默认应用打开","Open with default app") : memory.Video ? CategoryText("播放视频", "Play video") : CategoryText("查看大图", "Open photo") };
  openItem.Click += (s, e) => { if(memory.External) OpenExternal(memory); else Open(memory, false); };
  menu.Items.Add(openItem);
  menu.Opened += (s,e) => {
   if(menu.Items.Count>1 && menu.Items[1] is MenuItem && ((MenuItem)menu.Items[1]).Tag==memory)menu.Items.RemoveAt(1);
   var move=ProjectMenu(memory);move.Tag=memory;menu.Items.Insert(1,move);
  };

  var favItem = new MenuItem { Header = memory.Favorite ? CategoryText("取消收藏", "Unfavorite") : CategoryText("收藏", "Favorite") };
  favItem.Click += (s, e) => toggleFavorite();
  menu.Items.Add(favItem);

  var renameItem = new MenuItem { Header = CategoryText("重命名…", "Rename…") };
  renameItem.Click += (s, e) => RenameMemory(memory);
  menu.Items.Add(renameItem);

  var revealItem = new MenuItem { Header = CategoryText("在文件资源管理器中显示", "Show in Explorer") };
  revealItem.Click += (s, e) => RevealInExplorer(memory);
  menu.Items.Add(revealItem);

  menu.Items.Add(new Separator());

  var removeItem = new MenuItem { Header = Locale.Get("移除") };
  removeItem.SetResourceReference(MenuItem.ForegroundProperty,"Moment.Menu.Danger");
  removeItem.Click += (s, e) => Remove(memory);
  menu.Items.Add(removeItem);
  return menu;
 }

 void RenameMemory(Memory memory) {
  var dlg = new Window {
   Owner = this,
   Title = CategoryText("重命名", "Rename"),
   Width = 380,
   Height = 170,
   WindowStartupLocation = WindowStartupLocation.CenterOwner,
   ResizeMode = ResizeMode.NoResize,
   Background = UiTheme.Brush(UiTheme.DefaultBackground),
   Foreground = UiTheme.Text,
   FontFamily = new FontFamily("Microsoft YaHei UI")
  };
  ModernInputs(dlg);
  DesktopChrome.Install(dlg);
  var box = new TextBox { Text = memory.Name, Padding = new Thickness(9), Margin = new Thickness(0, 0, 0, 14) };
  box.SelectAll();
  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = Button("取消", () => dlg.Close(), false);
  cancel.IsCancel = true;
  var ok = Button("保存并应用", () => {
   string next = (box.Text ?? "").Trim();
   if (string.IsNullOrEmpty(next)) return;
   string old = memory.Name;
   memory.Name = next;
   try {
    lib.Save();
    dlg.DialogResult = true;
   } catch (Exception ex) {
    memory.Name = old;
    MessageBox.Show(dlg, ex.Message, dlg.Title);
   }
  }, true);
  ok.IsDefault = true;
  actions.Children.Add(cancel);
  actions.Children.Add(ok);
  var body = new StackPanel { Margin = new Thickness(18) };
  body.Children.Add(box);
  body.Children.Add(actions);
  dlg.Content = body;
  dlg.Loaded += (s, e) => box.Focus();
  if (dlg.ShowDialog() == true) {
   Refresh();
   status.Text = CategoryText("已重命名为：", "Renamed to: ") + memory.Name;
  }
 }

 void RevealInExplorer(Memory memory) {
  try {
   string path = lib.PathOf(memory);
   if (System.IO.File.Exists(path))
    System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + path + "\"");
  } catch (Exception ex) {
   status.Text = ex.Message;
  }
 }

 void SelectAllVisible() {
  var list = Visible();
  if (list.Count == 0) return;
  selectedIds.Clear();
  foreach (var m in list) selectedIds.Add(m.Id);
  foreach (FrameworkElement el in cards.Children) {
   var card = el as Border;
   if (card != null && card.Tag is string && selectedIds.Contains((string)card.Tag)) {
    card.BorderBrush = Accent;
    card.BorderThickness = new Thickness(2);
   }
  }
  UpdateBatchBar();
 }


 bool TryHandleCardSelection(Memory memory, Border card) {
  bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control;
  if (!ctrl && selectedIds.Count == 0) return false;
  if (selectedIds.Contains(memory.Id)) {
   selectedIds.Remove(memory.Id);
   card.BorderBrush = PhotoCardBorder(memory);
   card.BorderThickness = new Thickness(1);
  } else {
   selectedIds.Add(memory.Id);
   card.BorderBrush = Accent;
   card.BorderThickness = new Thickness(2);
  }
  UpdateBatchBar();
  return true;
 }

 void ClearSelection() {
  if (selectedIds.Count == 0) return;
  selectedIds.Clear();
  foreach (FrameworkElement el in cards.Children) {
   var card = el as Border;
   if (card != null && card.Tag is string) {
    string id = (string)card.Tag;
    var m = lib.Items.FirstOrDefault(x => x.Id == id);
    if (m != null) {
     card.BorderBrush = PhotoCardBorder(m);
     card.BorderThickness = new Thickness(1);
    }
   }
  }
  UpdateBatchBar();
 }

 void UpdateBatchBar() {
  if (batchBar == null) return;
  if (selectedIds.Count == 0) {
   batchBar.Visibility = Visibility.Collapsed;
   return;
  }
  batchCount.Text = Locale.Language == "en-US" ? ("Selected " + selectedIds.Count + " item(s)") : ("已选 " + selectedIds.Count + " 项");
  batchBar.Visibility = Visibility.Visible;
 }

 Border BuildBatchActionBar() {
  var row = new DockPanel();
  batchCount = Text("", 12, UiTheme.Text);
  batchCount.FontWeight = FontWeights.SemiBold;
  batchCount.Foreground = LabelAccent;
  batchCount.VerticalAlignment = VerticalAlignment.Center;
  batchCount.Margin = new Thickness(4, 0, 12, 0);
  row.Children.Add(batchCount);

  var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
  DockPanel.SetDock(actions, Dock.Right);
  actions.Children.Add(Button(CategoryText("批量收藏", "Favorite"), BatchToggleFavorite, false));
  actions.Children.Add(Button(CategoryText("批量移除", "Remove"), BatchRemoveSelected, false));
  var cancel = Button(CategoryText("取消选择", "Clear"), ClearSelection, false);
  cancel.Margin = new Thickness(0, 2, 0, 2);
  actions.Children.Add(cancel);
  row.Children.Add(actions);

  batchBar = new Border {
   Visibility = Visibility.Collapsed,
   CornerRadius = new CornerRadius(12),
   Padding = new Thickness(14, 8, 14, 8),
   Margin = new Thickness(0, 10, 0, 0),
   Background = UiTheme.Card,
   BorderBrush = Accent,
   BorderThickness = new Thickness(1),
   Child = row
  };
  batchBar.Effect = CardShadow();
  return batchBar;
 }

 void BatchToggleFavorite() {
  var targets = lib.Items.Where(m => selectedIds.Contains(m.Id)).ToList();
  if (targets.Count == 0) return;
  bool setFav = targets.Any(m => !m.Favorite);
  foreach (var m in targets) m.Favorite = setFav;
  try {
   lib.Save();
   ClearSelection();
   Refresh();
   status.Text = Locale.Language == "en-US" ? ("Updated " + targets.Count + " item(s)") : ("已更新 " + targets.Count + " 项收藏状态");
  } catch (Exception ex) {
   MessageBox.Show(this, ex.Message, Locale.Get("我的收藏"));
  }
 }

 async void BatchRemoveSelected() {
  var targets = lib.Items.Where(m => selectedIds.Contains(m.Id)).ToList();
  if (targets.Count == 0) return;
  string msg = Locale.Language == "en-US"
   ? ("Remove " + targets.Count + " selected item(s) from the library?")
   : ("确定要从媒体库中移除选中的 " + targets.Count + " 个项目吗？");
  if (MessageBox.Show(this, msg, Locale.Get("移除"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
  await RemoveTargets(targets);
 }

 internal static void ClosePreview(object sender,KeyEventArgs e){
  if(Keyboard.FocusedElement is TextBox || Keyboard.FocusedElement is PasswordBox)return;
  if(e.Key==Key.Escape || (e.Key==Key.Space && Keyboard.Modifiers==ModifierKeys.None)){
   e.Handled=true;if(!e.IsRepeat)((Window)sender).Close();
  }
 }
 async void HandleMainShortcuts(KeyEventArgs e) {
  if (librarySearchBox!=null && librarySearchBox.IsKeyboardFocused && Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.F){librarySearchBox.SelectAll();e.Handled=true;return;}
  if (removing || Keyboard.FocusedElement is PasswordBox || Keyboard.FocusedElement is TextBox) return;
  var mods = Keyboard.Modifiers;
  if (mods == ModifierKeys.Control && e.Key == Key.O) {
   if (musicVisible && musicChannel != null) musicChannel.Choose(); else Choose();
   e.Handled = true;
  } else if (mods == ModifierKeys.Control && e.Key == Key.A) {
   SelectAllVisible();
   e.Handled = true;
  } else if (mods == ModifierKeys.Control && e.Key == Key.F) {
   librarySearchBox.Focus();librarySearchBox.SelectAll();
   e.Handled=true;
  } else if(mods==ModifierKeys.Control && e.Key==Key.Z){
   UndoRemoval();
   e.Handled = true;
  } else if (e.Key == Key.F5) {
   Refresh();
   status.Text = Locale.Language == "en-US" ? "Refreshed" : "已刷新";
   e.Handled = true;
  } else if (e.Key == Key.Escape && selectedIds.Count > 0) {
   ClearSelection();
   e.Handled = true;
  } else if (mods==ModifierKeys.None && e.Key == Key.Delete && selectedIds.Count > 0) {
   if(!e.IsRepeat){e.Handled=true;await RemoveTargets(lib.Items.Where(m=>selectedIds.Contains(m.Id)).ToList());}
   e.Handled = true;
  } else if (mods==ModifierKeys.None && e.Key == Key.Space && selectedIds.Count == 1) {
   var m = lib.Items.FirstOrDefault(x => selectedIds.Contains(x.Id));
   if (!e.IsRepeat && m != null) Open(m, false);
   e.Handled = true;
  }
 }
}
}
