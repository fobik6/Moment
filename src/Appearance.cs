using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
public partial class MainWindow {
 Preferences preferences;Image wallpaper;
 System.Windows.Threading.DispatcherTimer savedStatusTimer;
 void StopSavedStatusHint(){if(savedStatusTimer!=null)savedStatusTimer.Stop();}
 void ShowSettingsSaved(){
  StopSavedStatusHint();status.Tag=null;status.Text=Locale.Get("设置已保存");string message=status.Text;
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};savedStatusTimer=timer;
  timer.Tick+=(s,e)=>{timer.Stop();if(status.Text==message)status.Text="";};timer.Start();
 }
 static Brush AccentText(){var c=Accent.Color;return .2126*c.R+.7152*c.G+.0722*c.B>145?Brushes.Black:Brushes.White;}
 async void ShowSettings(){if(musicChannel!=null&&musicChannel.IsImporting){status.Text="音乐正在导入，请完成后再打开设置。";return;}FlushModeSave();preferences.LibraryPath=lib.Root;var dialog=new SettingsWindow(preferences){Owner=this};dialog.BrightnessPreview=value=>SetBrightness(value);bool accepted=dialog.ShowDialog()==true;SetBrightness(preferences.Brightness);if(!accepted)return;var updated=dialog.Result;string copied=null;Library prepared=null;string oldStartup=null;bool startupChanged=false;IsEnabled=false;status.Text=Locale.Language=="en-US"?"Applying settings, please wait…":"正在应用设置与校验媒体，请稍候…";try{prepared=await System.Threading.Tasks.Task.Run(()=>SystemOptions.PrepareLibrary(lib,updated.LibraryPath,updated));if(!string.IsNullOrEmpty(updated.Image)&&updated.Image!=preferences.Image&&!System.IO.File.Exists(updated.Image))throw new IOException("Background image unavailable");if(!string.IsNullOrEmpty(updated.Image)&&!string.Equals(Path.GetDirectoryName(updated.Image).TrimEnd('\\'),prepared.Root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)){SettingsWindow.LoadImage(updated.Image);copied=Path.Combine(prepared.Root,"background-"+Guid.NewGuid().ToString("N")+Path.GetExtension(updated.Image));File.Copy(updated.Image,copied);updated.Image=copied;}updated.Save(prepared.Root);if(updated.StartWithWindows!=preferences.StartWithWindows||(updated.StartWithWindows&&SystemOptions.StartupValue()!=SystemOptions.Command)){oldStartup=SystemOptions.StartupValue();SystemOptions.SetStartupValue(updated.StartWithWindows?SystemOptions.Command:null);startupChanged=true;}SystemOptions.SavePointer(prepared.Root);if(!string.Equals(lib.Root,prepared.Root,StringComparison.OrdinalIgnoreCase))CloseMusicChannel();lib=prepared;preferences=updated;ApplyAppearance();ShowSettingsSaved();}catch(Exception ex){if(startupChanged)try{SystemOptions.SetStartupValue(oldStartup);}catch{}try{preferences.Save(lib.Root);}catch{}if(copied!=null)try{File.Delete(copied);}catch{}MessageBox.Show(this,ex.Message,Locale.Get("设置"));status.Text=Locale.Language=="en-US"?"Settings were not applied. Original library is retained.":"设置未应用，原媒体库已保留。";}finally{IsEnabled=true;}}
 Brush EmptyCanvasSurface { get { return preferences.Material.Panel(); } }
 public void ApplyAppearance(){ApplyAppearance(false);}
 string loadedWallpaper;
 void ApplyAppearance(bool modeOnly){GpuAdapter.Mode=GpuAdapter.Resolve(preferences.PerformanceMode);if(!preferences.TagDrawerEnabled&&folderDrawerOpen)SetFolderDrawer(false);if(modeOnly&&visualModeTransition!=null)visualModeTransition.Stop();var modeSnapshot=modeOnly?null:PrepareVisualModeTransition();ConfigureVisualTheme();Interaction.Enabled=preferences.Feedback;ModernInputs(this);if(!modeOnly){SetBrightness(preferences.Brightness);CancelRailTransitions();Interaction.Reset(root);}Locale.Language=preferences.Language;Accent.Color=SettingsWindow.ValidateColor(UiTheme.IsLight?preferences.LightInk:preferences.Accent);Ink.Color=SettingsWindow.ValidateColor(UiTheme.IsLight?preferences.LightBase:preferences.Background);Background=Ink;LabelAccent.Color=UiTheme.IsLight?Accent.Color:Color.FromRgb((byte)Math.Min(255,(int)Accent.Color.R+10),(byte)Math.Min(255,(int)Accent.Color.G+10),(byte)Math.Min(255,(int)Accent.Color.B+10));
 if(wallpaper==null){wallpaper=new Image{Stretch=Stretch.UniformToFill,IsHitTestVisible=false};Grid.SetColumnSpan(wallpaper,3);root.Children.Insert(0,wallpaper);}
 if(!modeOnly||loadedWallpaper!=preferences.Image||wallpaper.Source==null){
  try{wallpaper.Source=string.IsNullOrEmpty(preferences.Image)?null:SettingsWindow.LoadImage(preferences.Image);loadedWallpaper=preferences.Image;}
  catch{wallpaper.Source=null;loadedWallpaper=null;}
 }
 wallpaper.Opacity=preferences.Interface=="solid"?0:preferences.ImageOpacity;if(!modeOnly)wallpaper.Effect=preferences.Material.Blur>0?new System.Windows.Media.Effects.BlurEffect{Radius=GpuAdapter.Limit(preferences.Material.Blur)}:null;
 ApplySeasonalAppearance(modeOnly);
 preferences.Material.Apply(libraryPanel,false);libraryPanel.BorderBrush=Brushes.Transparent;
 System.Windows.Shell.WindowChrome.GetWindowChrome(this).CornerRadius=new CornerRadius(preferences.Material.Radius);
 if(musicChannel!=null)musicChannel.RefreshTheme();DesktopChrome.Apply(this);
 if(modeOnly){
  foreach(var update in documentThemeUpdates)update();
  UpdateRailSelection();
  UpdateThemeToggleVisual(preferences.VisualMode,false);
  return;
 }
 Translate(root);if(topBar!=null)Translate(topBar);UpdateThemeToggleVisual(preferences.VisualMode,false);Refresh();ConfigureRailAutoHide();Title=Locale.Language=="en-US"?"MOMENT · Gallery":"映集 · MOMENT";RefreshRailTips();FinishVisualModeTransition(modeSnapshot);
 }
 void Translate(DependencyObject node){var text=node as TextBlock;if(text!=null&&text.Tag is string){text.Text=Locale.Get((string)text.Tag);}var button=node as Button;if(button!=null&&button.Tag is string){button.Content=Locale.Get((string)button.Tag);if(ReferenceEquals(button.Background,Accent))button.Foreground=AccentText();}for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Translate(VisualTreeHelper.GetChild(node,i));}
}
}






