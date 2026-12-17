using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
public partial class MainWindow {
 static void VerifyIconRail(MainWindow window){
  if(window.railHost.ColumnDefinitions[0].Width.Value!=68||window.railButtons.Count!=9)throw new Exception("Expected nine icons in a 68px rail");
  foreach(var pair in window.railButtons){
   var button=pair.Value;
   var glyph=button.Content as RailGlyph;
   if(glyph==null||glyph.Kind!=pair.Key||glyph.Margin!=new Thickness(0)||button.Padding!=new Thickness(0)||button.HorizontalContentAlignment!=HorizontalAlignment.Center)
    throw new Exception("Expected a centered icon without a label: "+pair.Key);
   if(!RailTipMatches(button,window.RailActionTitle(pair.Key))||ToolTipService.GetInitialShowDelay(button)!=120)
    throw new Exception("Invalid rail capsule: "+pair.Key);
  }
 }
 static void VerifyRailControls(MainWindow window,FrameworkElement host,string root){VerifyIconRail(window);window.allNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));VerifyIconRail(window);if(window.favorites||window.recentOnly||window.selectedCategoryId!=null||window.filter!="全部"||window.folderDrawerOpen||window.Visible().Count!=window.lib.Items.Count)throw new Exception("Home navigation failed");host.UpdateLayout();SettingsVerification.Render(host,1200,820,Path.Combine(root,"icon-rail-preview.png"));window.photoRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));VerifyIconRail(window);if(window.filter!="照片"||window.Visible().Any(m=>m.Video)||window.Visible().Count!=window.lib.Items.Count(m=>m.IsPhoto))throw new Exception("Photo navigation failed");
 window.videoRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
 if(window.filter!="视频"||window.Visible().Any(m=>!m.Video)||window.Visible().Count!=window.lib.Items.Count(m=>m.Video)||
    !window.railSelectionStates[window.videoRail]||window.railButtons.Values.Count(b=>window.railSelectionStates[b])!=1)
  throw new Exception("Video navigation failed");
 var old=window.lib.Items.First();DateTime added=old.Added;old.Added=DateTime.Now.AddDays(-60);window.recentRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(!window.recentOnly||window.Visible().Any(m=>m.Id==old.Id)||window.Visible().Count!=window.lib.Items.Count-1)throw new Exception("Recent navigation failed");old.Added=added;window.favoriteNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(!window.favorites||window.recentOnly||window.Visible().Any(m=>!m.Favorite)||window.Visible().Count!=window.lib.Items.Count(m=>m.Favorite))throw new Exception("Favorites navigation failed");
 window.SetFolderDrawer(false);window.folderRail.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));VerifyIconRail(window);window.drawerPullHandle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(!window.folderDrawerOpen)throw new Exception("Drawer open failed");window.drawerPullHandle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));if(window.folderDrawerOpen||window.root.ColumnDefinitions[0].Width.Value!=RailWidth||window.railHost.ColumnDefinitions[2].Width.Value!=0)throw new Exception("Drawer close failed");
 window.preferences.Language="en-US";window.preferences.Feedback=true;window.preferences.Interface="frosted";window.ApplyAppearance();VerifyIconRail(window);if(window.railButtons.Values.Any(b=>!ReferenceEquals(b.Template,RailButtonTemplate())))throw new Exception("Language or feedback reset replaced rail glyphs");VerifyGlassChrome(window);window.preferences.Language="zh-CN";window.preferences.Feedback=false;window.preferences.Interface="glass";window.ApplyAppearance();if(window.railButtons.Values.Any(b=>!ReferenceEquals(b.Template,RailButtonTemplate())))throw new Exception("Quiet rail feedback template failed");
 window.allNav.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));window.SetFolderDrawer(true);SettingsVerification.Render(host,1000,700,Path.Combine(root,"rail-small-window-preview.png"));if(window.libraryPanel.ActualWidth<480)throw new Exception("Drawer leaves insufficient gallery width");var cardList=window.cards.Children.OfType<Border>().ToList();string cardInfo="";if(cardList.Count>0){var p0=cardList[0].TranslatePoint(new Point(0,0),host);cardInfo=" count="+cardList.Count+" w0="+cardList[0].ActualWidth+" y0="+p0.Y+(cardList.Count>1?" y1="+cardList[1].TranslatePoint(new Point(0,0),host).Y:"");}if(cardList.Count>1&&Math.Abs(cardList[0].TranslatePoint(new Point(0,0),host).Y-cardList[1].TranslatePoint(new Point(0,0),host).Y)>1)throw new Exception("Minimum-window cards should fit two columns"+cardInfo);SettingsVerification.Render(host,1200,820,Path.Combine(root,"rail-expanded-home-preview.png"));window.SetFolderDrawer(false);VerifyRailWave(window,host,root);File.WriteAllText(Path.Combine(root,"rail-tests.txt"),"PASS: eight sidebar vector glyphs and tooltips; home/photo/recent/favorites actions, drawer open/close and width recovery, language changes, feedback on/off preserves templates, theme preserves unified dark rail, minimum-window gallery width.");
 }
}
}
