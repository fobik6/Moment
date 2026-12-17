using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Moment {
internal static class FeatureVerification {
 sealed class TestSwitch:CheckBox{internal void Activate(){OnClick();}}
 internal static void Run(string root){
  string folder=Path.Combine(root,"InteractionMusicTest");Directory.CreateDirectory(folder);
  bool feedback=Interaction.Enabled,light=UiTheme.IsLight;string language=Locale.Language;
  try{
   Interaction.Enabled=false;Locale.Language="zh-CN";
   foreach(bool mode in new[]{false,true}){
    UiTheme.SetLight(mode);var host=new Window();MainWindow.ModernInputs(host);var column=new StackPanel{Margin=new Thickness(20)};host.Content=column;
    var checkbox=new TestSwitch{Content="互动反馈",IsChecked=false,Style=(Style)host.FindResource(typeof(CheckBox))};int clicks=0;checkbox.Click+=(s,e)=>clicks++;column.Children.Add(checkbox);column.Measure(new Size(380,120));column.Arrange(new Rect(0,0,380,120));column.UpdateLayout();checkbox.ApplyTemplate();
    var track=checkbox.Template.FindName("track",checkbox) as Border;var knob=checkbox.Template.FindName("knob",checkbox) as System.Windows.Shapes.Ellipse;if(track==null||knob==null||checkbox.ActualHeight<36)throw new Exception("Switch template or hit area missing");
    checkbox.Activate();Pump();if(checkbox.IsChecked!=true||clicks!=1||knob.Margin.Left!=22)throw new Exception("Switch on interaction failed");
    var disabled=new CheckBox{Content="禁用状态",IsChecked=true,IsEnabled=false};column.Children.Add(disabled);
    SettingsVerification.Render(host,420,160,Path.Combine(folder,mode?"switch-light.png":"switch-dark.png"));
    checkbox.Activate();Pump();if(checkbox.IsChecked!=false||clicks!=2||knob.Margin.Left!=2)throw new Exception("Switch off interaction failed");host.Close();
   }
   UiTheme.SetLight(false);
   string wav=Path.Combine(root,"AudioMixerTest","fixture.wav");var library=new MusicLibrary(Path.Combine(folder,"MusicLibrary"));var item=library.Import(wav);if(item==null||!File.Exists(library.PathOf(item)))throw new Exception("Music import failed");var reopened=new MusicLibrary(library.Root);if(reopened.Items.Count!=1||reopened.Items[0].Name!=item.Name)throw new Exception("Music persistence failed");if(library.Import(Path.Combine(folder,"unsupported.txt"))!=null)throw new Exception("Unsupported music format accepted");library.Remove(item);if(!File.Exists(wav)||File.Exists(library.PathOf(item))||new MusicLibrary(library.Root).Items.Count!=0)throw new Exception("Music removal touched source or did not persist");
   library.Import(wav);var channel=new MusicChannel(library.Root);try{channel.VerifyPlayback();channel.VerifyMusicRemovalDialog(folder);channel.VerifyStageTheme();SettingsVerification.Render(channel,1000,700,Path.Combine(folder,"music-channel.png"));}finally{channel.Dispose();}
   var gallery=new MainWindow(new Library(Path.Combine(folder,"Gallery")));gallery.RemoveOpeningForPreview();try{gallery.VerifyMusicNavigation();gallery.VerifyMusicTheme(folder);SettingsVerification.Render(gallery,1200,820,Path.Combine(folder,"music-in-sidebar.png"));}finally{gallery.Close();}
   File.WriteAllText(Path.Combine(folder,"feature-tests.txt"),"PASS: switch click toggles both ways with thumb alignment, 36px hit area, dark/light and disabled rendering; music import, persistence, unsupported rejection, source-safe removal, native Windows WAV playback clock, pause/resume, channel layout and sidebar navigation.");
  }finally{Interaction.Enabled=feedback;Locale.Language=language;UiTheme.SetLight(light);}
 }
 static void Pump(){var frame=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>frame.Continue=false));Dispatcher.PushFrame(frame);}
}
public partial class MainWindow {
 internal void VerifyMusicTheme(string folder){
  string mode=preferences.VisualMode,accent=preferences.Accent;
  try{
   preferences.VisualMode="light";preferences.Accent="#C02968";ApplyAppearance();
   SettingsVerification.Render(this,1200,820,Path.Combine(folder,"music-light.png"));
   musicChannel.VerifyStageTheme();
   if(!UiTheme.IsLight||MusicAccent!=SettingsWindow.ValidateColor(preferences.Accent))throw new Exception("Music accent did not update");
  }finally{preferences.VisualMode=mode;preferences.Accent=accent;ApplyAppearance();}
  musicChannel.VerifyStageTheme();
 }
 internal void VerifyMusicNavigation(){ShowMusicChannel();if(!musicVisible||musicChannel==null||mainView.Visibility!=Visibility.Collapsed)throw new Exception("Music navigation did not open");ShowRailPhotos();if(musicVisible||mainView.Visibility!=Visibility.Visible||musicChannel.Visibility!=Visibility.Collapsed)throw new Exception("Gallery navigation did not restore content");ShowMusicChannel();}
}
}


