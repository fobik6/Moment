using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
namespace Moment {
public partial class MainWindow {
 static void VerifyGlassChrome(MainWindow window){
  foreach(var panel in new[]{window.topBar,window.bottomBar,window.navigation,window.folderDrawer}){
   bool side=panel==window.folderDrawer||panel==window.navigation;
   bool solid=window.preferences.Interface=="solid";
   bool clear=!solid&&window.preferences.Interface!="frosted";
   bool correct=side?(clear?panel.Background is GradientBrush:panel.Background is SolidColorBrush):panel.Background==Brushes.Transparent;
   if(!correct||panel.BorderThickness!=new Thickness(0)||panel.CornerRadius!=new CornerRadius(side?window.preferences.Material.Radius:0)||(!side&&panel.Effect!=null))
    throw new Exception("Borderless chrome or drawer tint lost during theme change");
  }
  if(window.root.Background!=Brushes.Transparent||((DockPanel)window.root.Parent).Background!=Brushes.Transparent)throw new Exception("Seasonal backdrop obscured");
  string[] keys={"Glass","Border","Text","Hover","Danger","Divider"};
  string[] colors=UiTheme.IsLight?new[]{"#FFFCFDFF","#220F172A","#FF1C1C1E","#16007AFF","#FFFF3B30","#18000000"}:new[]{"#FF24262E","#2EFFFFFF","#FFF5F5F7","#24FFFFFF","#FFFF453A","#28FFFFFF"};
  for(int i=0;i<keys.Length;i++){
   string key="Moment.Menu."+keys[i];
   var brush=window.Resources[key] as SolidColorBrush;
   if(brush==null||brush.Color.ToString()!=colors[i]||(Application.Current!=null&&Application.Current.Resources[key]!=brush))
    throw new Exception("Menu theme mismatch: "+key);
  }
  var badge=window.brandBadge;
  var wordmark=badge.Content as TextBlock;
  if(badge.Background!=Brushes.Transparent||badge.BorderThickness!=new Thickness(0)||
     wordmark==null||wordmark.FontWeight!=FontWeights.SemiBold||wordmark.Foreground.ToString()!=BrandInk().ToString()||wordmark.Margin.Left!=0||badge.MinWidth!=0)
   throw new Exception("Brand wordmark lost transparency, weight or theme color");
 }
 internal static void VerifyVisualModes(string root){
  Directory.CreateDirectory(root);var prefs=new Preferences{TagDrawerEnabled=true,Feedback=false,Accent="#80C0E0",Background="#112233",LibraryPath=root};prefs.Save(root);
  string xml=File.ReadAllText(Path.Combine(root,"settings.xml"));File.WriteAllText(Path.Combine(root,"settings.xml"),Regex.Replace(xml,@"\s*<VisualMode>.*?</VisualMode>",""));if(Preferences.Load(root).VisualMode!="dark")throw new Exception("Legacy settings must preserve dark appearance");
  foreach(string mode in new[]{"system","light","dark"}){prefs.VisualMode=mode;prefs.Save(root);if(Preferences.Load(root).VisualMode!=mode)throw new Exception("Visual mode did not persist: "+mode);}
  if(!VisualModes.Resolve("system",true)||VisualModes.Resolve("system",false)||!VisualModes.Resolve("light",false)||VisualModes.Resolve("dark",true))throw new Exception("Visual mode resolution failed");
  var library=new Library(root);var memory=library.Import(Path.Combine(Path.GetDirectoryName(root),"sample.png"));var category=library.CreateCategory("光影日记");library.AssignCategory(memory,category.Id);prefs.VisualMode="dark";prefs.Save(root);
  var window=new MainWindow(library);window.RemoveOpeningForPreview();var content=(UIElement)window.Content;window.Content=null;var host=new Border{Child=content};host.Resources.MergedDictionaries.Add(window.Resources);
  window.preferences.Feedback=true;
  for(int pass=0;pass<8;pass++){
   host.Measure(new Size(1200,820));host.Arrange(new Rect(0,0,1200,820));host.UpdateLayout();
   window.preferences.VisualMode=pass%2==0?"light":"dark";
   var round=window.thumbnailRound;var first=window.cards.Children[0];
   var timer=System.Diagnostics.Stopwatch.StartNew();
   window.QueueModeSave();window.ApplyAppearance(true);window.UpdateThemeToggleVisual(window.preferences.VisualMode,true);
   timer.Stop();
   if(round!=window.thumbnailRound||first!=window.cards.Children[0])throw new Exception("Theme switch rebuilt gallery");
   VerifyGlassChrome(window);
   File.AppendAllText(Path.Combine(root,"theme-ms.txt"),window.preferences.VisualMode+" "+timer.Elapsed.TotalMilliseconds+" ms"+Environment.NewLine);
  }
  window.FlushModeSave();window.preferences.Feedback=false;
  window.preferences.Interface="liquid";
  window.preferences.DynamicRendering=false;window.ApplyAppearance();
  var still=window.Background as LinearGradientBrush;
  if(window.seasonRendering||window.weather==null||still==null||still.GradientStops[1].HasAnimatedProperties)throw new Exception("Static background failed");
  window.preferences.DynamicRendering=true;window.ApplyAppearance();
  if(!(window.Background is DrawingBrush)||window.preferences.Feedback)throw new Exception("Rendering toggle not independent");
  window.preferences.Interface="glass";window.ApplyAppearance();
  window.selectedCategoryId=category.Id;window.Refresh();if(window.folderDrawerOpen||window.drawerPullHandle.Visibility!=Visibility.Visible)throw new Exception("Expected collapsed drawer with visible handle");window.ToggleTagDrawerOnly();int dictionaries=window.Resources.MergedDictionaries.Count;
  foreach(string mode in new[]{"light","dark"}){
   window.preferences.VisualMode=mode;window.ApplyAppearance();host.Background=window.Background;VerifyGlassChrome(window);
   if(UiTheme.IsLight!=(mode=="light")||window.selectedCategoryId!=category.Id||window.Visible().Count!=1||window.Resources.MergedDictionaries.Count!=dictionaries)throw new Exception("Live theme switch lost selection or accumulated styles");
   var text=UiTheme.Text.Color;if((UiTheme.IsLight&&text.R>100)||(!UiTheme.IsLight&&text.R<180))throw new Exception("Theme text contrast not updated");
   SettingsVerification.Render(host,1200,820,Path.Combine(root,mode+"-gallery-preview.png"));
   var settings=new SettingsWindow(window.preferences);if(!settings.ReadPreferences().TagDrawerEnabled||settings.ReadPreferences().VisualMode!=mode)throw new Exception("Mode picker initial selection failed");
   bool currentPalette=UiTheme.IsLight;settings.SelectVisualMode("system");var read=settings.ReadPreferences();if(read.VisualMode!="system"||read.Accent!="#80C0E0"||read.Background!="#112233"||read.LibraryPath!=root||UiTheme.IsLight!=currentPalette)throw new Exception("Mode picker discarded custom appearance or changed unsaved palette");settings.ResetControls(window.preferences);if(!settings.ReadPreferences().TagDrawerEnabled||settings.ReadPreferences().VisualMode!="dark")throw new Exception("Reset defaults retained old visual mode");settings.SelectVisualMode(mode);
   SettingsVerification.Render(settings,620,820,Path.Combine(root,mode+"-settings-preview.png"));settings.Close();
   var dialog=window.BuildFolderDeleteDialog(category.Id);RenderCategoryDialog(dialog,Path.Combine(root,mode+"-dialog-preview.png"));dialog.Close();
  }
  if(Preferences.Load(root).VisualMode!="dark")throw new Exception("Cancelled settings changed persisted mode");
  window.preferences.VisualMode="system";window.ApplyAppearance();
  bool systemLight=VisualModes.SystemLight();UiTheme.SetLight(!systemLight);window.SystemThemeChanged(null,new UserPreferenceChangedEventArgs(UserPreferenceCategory.General));
  var frame=new DispatcherFrame();window.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);
  if(UiTheme.IsLight!=systemLight)throw new Exception("System-theme notification did not refresh appearance");
  window.preferences.VisualMode="dark";window.ApplyAppearance();VerifyVisualModeTransitions(window,host,root);window.preferences.VisualMode="dark";
  window.CycleVisualMode();window.CycleVisualMode();window.CycleVisualMode();window.CycleVisualMode();
  window.Close();
  if(Preferences.Load(root).VisualMode!="system")throw new Exception("Rapid theme changes lost on close");
  if(window.watchingSystemTheme)throw new Exception("Closed window retained system-theme listener");
  File.WriteAllText(Path.Combine(root,"visual-mode-tests.txt"),"PASS: legacy dark compatibility, three-mode persistence, system/light/dark resolution, live palette and text contrast, folder selection and media retained, input resources do not accumulate, picker initial selection and custom values retained, cancelled settings not saved, system notification dispatch refreshes theme (registry read only), system listener removed on close, light/dark gallery/settings/dialog snapshots. Actual Windows theme toggling was not performed.");
 }
}
}
