using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Moment {
public partial class MainWindow {
 const double RailWidth = 68, DrawerWidth = 214;
 Grid railHost;
 Border folderDrawer;
 Button folderHomeButton, folderRail, photoRail, videoRail, documentRail, recentRail, settingsRail;
 bool folderDrawerOpen, recentOnly;
 readonly Dictionary<RailAction, Button> railButtons = new Dictionary<RailAction, Button>();

 internal static bool IsRailButton(Button button) { return button.Tag is RailAction; }

 // Rail rows share the same wash-feedback template as every other button,
 // so hover never fights the accent-tinted selection pill.
 internal static ControlTemplate RailButtonTemplate() { return ButtonTemplate(); }

 string RailActionTitle(RailAction kind) {
  switch (kind) {
   case RailAction.Home: return Locale.Get("所有回忆");
   case RailAction.Photos: return Locale.Get("照片");
   case RailAction.Videos: return Locale.Get("视频");
   case RailAction.Documents: return CategoryText("文档","Documents");
   case RailAction.Recent: return CategoryText("最近 30 天", "Recent 30 days");
   case RailAction.Folders: return CategoryText("标签","Tags");
   case RailAction.Favorites: return Locale.Get("我的收藏");
   case RailAction.Music: return CategoryText("音乐频道", "Music");
   default: return Locale.Get("设置");
  }
 }

 Button RailButton(RailAction kind, Action action) {
  Button button = null;
  button = ModernButton("", () => { action(); if (kind != RailAction.Settings) AnimateRailNavigation(button); }, false);
  button.Tag = kind;
  button.Height = 42;
  button.Background = Brushes.Transparent;
  button.BorderBrush = Brushes.Transparent;
  button.Padding = new Thickness(0);
  button.Margin = new Thickness(0, 0, 0, 4);
  button.HorizontalAlignment = HorizontalAlignment.Stretch;
  button.HorizontalContentAlignment = HorizontalAlignment.Center;
  button.FocusVisualStyle = null;
  button.Template = RailButtonTemplate();

  var glyph = new RailGlyph { Kind = kind, Width = 22, Height = 22, Margin = new Thickness(0) };
  glyph.SetBinding(RailGlyph.InkProperty, new Binding("Foreground") { Source = button });
  button.Content = glyph;
  railButtons[kind] = button;
  return button;
 }

 void ToggleTagDrawerOnly() {
  if (preferences.TagDrawerEnabled && IsTagPageActive()) SetFolderDrawer(!folderDrawerOpen);
 }

 bool IsTagPageActive() {
  return !musicVisible && (folderRailSelected || (!favorites && !recentOnly && selectedCategoryId != null));
 }

 void LeaveTagPage() {
  folderRailSelected = false;
  if (folderDrawerOpen) SetFolderDrawer(false);
 }

 void ShowRailTags() {
  HideMusicChannel();
  libraryView = favorites = recentOnly = false;
  folderRailSelected = true;
  selectedCategoryId = null;
  filter = "全部";
  if (preferences.TagDrawerEnabled) {
   Refresh();
   return;
  }
  sortOrder = 2;
  sortButton.Content = SortOrderLabel();
  Refresh();
  status.Text = CategoryText("已按标签分组，可在设置中启用标签抽屉。", "Grouped by tag. Enable the tag drawer in Settings.");
 }

 void ShowRailHome() { LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = false; recentOnly = false; selectedCategoryId = null; filter = "全部"; Refresh(); }
 void ShowRailVideos() { LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = false; recentOnly = false; selectedCategoryId = null; filter = "视频"; Refresh(); }
 void ShowRailPhotos() { LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = false; recentOnly = false; selectedCategoryId = null; filter = "照片"; Refresh(); }
 void ShowRailDocuments() { ResetBox(); LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = false; recentOnly = false; selectedCategoryId = null; filter = "文档"; Refresh(); }
 void ShowRailRecent() { LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = false; recentOnly = true; selectedCategoryId = null; filter = "全部"; Refresh(); }
 void ShowRailFavorites() { LeaveTagPage(); HideMusicChannel(); libraryView = false; favorites = true; recentOnly = false; selectedCategoryId = null; filter = "全部"; Refresh(); }

 void BuildRailNavigation() {
  railHost = new Grid();
  railHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(RailWidth) });
  railHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
  railHost.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
  root.Children.Add(railHost);

  var railDock = new DockPanel();

  // Settings pinned to bottom with subtle separator
  var bottomBox = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
  bottomBox.Children.Add(new Border { Height = 1, Background = UiTheme.Hairline, Margin = new Thickness(4, 0, 4, 10) });
  settingsRail = RailButton(RailAction.Settings, ShowSettings);
  settingsRail.Margin = new Thickness(0);
  railSelectionStates[settingsRail] = false;
  settingsRail.BorderThickness = new Thickness(0);
  settingsRail.IsKeyboardFocusedChanged += (s,e) => UpdateSettingsFeedback();
  settingsRail.MouseEnter += (s,e) => UpdateSettingsFeedback();
  settingsRail.MouseLeave += (s,e) => UpdateSettingsFeedback();
  bottomBox.Children.Add(settingsRail);
  DockPanel.SetDock(bottomBox, Dock.Bottom);
  railDock.Children.Add(bottomBox);

  // Main navigation list
  var icons = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
  allNav = RailButton(RailAction.Home, ShowRailHome);
  photoRail = RailButton(RailAction.Photos, ShowRailPhotos);
  videoRail = RailButton(RailAction.Videos, ShowRailVideos);
  documentRail = RailButton(RailAction.Documents, ShowRailDocuments);
  recentRail = RailButton(RailAction.Recent, ShowRailRecent);
  folderRail = RailButton(RailAction.Folders, ShowRailTags);
  musicRail = RailButton(RailAction.Music, ShowMusicChannel);
  favoriteNav = RailButton(RailAction.Favorites, ShowRailFavorites);
  foreach (var button in new[] { allNav, photoRail, videoRail, documentRail, recentRail, folderRail, favoriteNav, musicRail })
   icons.Children.Add(button);

  railDock.Children.Add(new ScrollViewer { Content = icons, Focusable = false, FocusVisualStyle = null, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });

  navigation = new Border {
   Margin = new Thickness(0),
   Padding = new Thickness(12, 12, 12, 12),
   Child = railDock
  };
  LiquidGlass.ApplyChrome(navigation, 24, UiTheme.IsLight, true);
  railHost.Children.Add(navigation);

  folderDrawer = new Border {
   Margin = new Thickness(0, 18, 0, 20), Padding = new Thickness(10, 14, 10, 14),
   Child = BuildCategoryNavigation(),
   Visibility = Visibility.Collapsed
  };
  LiquidGlass.ApplyChrome(folderDrawer, 22, UiTheme.IsLight, true);
  Grid.SetColumn(folderDrawer, 2);
  railHost.Children.Add(folderDrawer);

  RefreshRailTips();
  InstallRailWave();
  InstallRailAutoHide();
  railHost.KeyDown += (s, e) => {
   if (e.Key == Key.Escape && folderDrawerOpen) {
    SetFolderDrawer(false);
    folderRail.Focus();
    e.Handled = true;
   }
  };
 }

 void UpdateRailLayout() {
  railExpandedWidth = RailWidth + (folderDrawerOpen ? 12 + DrawerWidth : 0);
  root.ColumnDefinitions[0].Width = new GridLength(railHidden ? 0 : railExpandedWidth);
  root.UpdateLayout();
  ResizeCards();
 }

 void SetFolderDrawer(bool open) {
  if (open) RevealRail();
  bool wasOpen = folderDrawerOpen;
  if (!open && folderEditor != null && folderEditor.Visibility == Visibility.Visible) CancelFolderEdit(false);
  folderDrawerOpen = open;
  // 12px breathing gap between rail and drawer so the drawer reads as a separate pane.
  railHost.ColumnDefinitions[1].Width = new GridLength(open ? 12 : 0);
  railHost.ColumnDefinitions[2].Width = new GridLength(open ? DrawerWidth : 0);
  folderDrawer.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
  if (open && !wasOpen && Interaction.Enabled)
   folderDrawer.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
  else
   folderDrawer.BeginAnimation(OpacityProperty, null);
  UpdateRailSelection();
  UpdateRailLayout();
  RailActivity();
 }

 void SelectRail(Button button, bool active) { SetRailSelection(button, active); }

 void UpdateSettingsFeedback() {
  bool highlight = settingsRail.IsMouseOver || settingsRail.IsKeyboardFocused;
  var c = LabelAccent.Color;
  SetRailBrush(settingsRail, Control.BackgroundProperty, Color.FromArgb((byte)(highlight ? 30 : 0), c.R, c.G, c.B), Interaction.Enabled);
  SetRailBrush(settingsRail, Control.ForegroundProperty, highlight ? c : Muted.Color, Interaction.Enabled);
 }

 bool folderRailSelected;
 void UpdateRailSelection() {
  if (folderRail == null) return;
  bool foldersActive = !musicVisible && IsTagPageActive();
  SelectRail(allNav, !foldersActive && !musicVisible && !favorites && !recentOnly && selectedCategoryId == null && filter != "照片" && filter != "视频" && filter != "文档");
  SelectRail(photoRail, !foldersActive && !musicVisible && !favorites && !recentOnly && selectedCategoryId == null && filter == "照片");
  SelectRail(videoRail, !foldersActive && !musicVisible && !favorites && !recentOnly && selectedCategoryId == null && filter == "视频");
  SelectRail(documentRail, !foldersActive && !musicVisible && !favorites && !recentOnly && selectedCategoryId == null && filter == "文档");
  SelectRail(recentRail, !foldersActive && !musicVisible && !favorites && recentOnly);
  SelectRail(folderRail, foldersActive);
  SelectRail(favoriteNav, !foldersActive && !musicVisible && favorites);
  SelectRail(musicRail, musicVisible);
  UpdateSettingsFeedback();
  RefreshDrawerPullHandle();
 }

 void RefreshRailTips() {
  foreach (var pair in railButtons) {
   var btn = pair.Value;
   var oldTip = btn.ToolTip as ToolTip;
   if (oldTip != null && oldTip.IsOpen) oldTip.IsOpen = false;
   string label = RailActionTitle(pair.Key);
   AutomationProperties.SetName(btn, label);
   var tip = new ToolTip {
    Style = (Style)FindResource(typeof(ToolTip)),
    Content = label,
    Placement = System.Windows.Controls.Primitives.PlacementMode.Right,
    HorizontalOffset = 8
   };
   // Detached popups cannot inherit the window's dynamic brush resources.
   tip.Resources.MergedDictionaries.Add((ResourceDictionary)Resources["Moment.InputStyles"]);
   btn.ToolTip = tip;
   ToolTipService.SetInitialShowDelay(btn, 120);
  }
 }
}
}
