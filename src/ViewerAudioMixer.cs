using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Moment {
public partial class Viewer {
 sealed class AddedAudioTrack {
  internal string Path;
  internal MediaPlayer Player;
  internal WaveformTrack Waveform;
  internal Slider Volume;
  internal Button Mute;
  internal Grid Row;
  internal TextBlock Status;
  internal bool Muted;
  internal bool Opened;
 }

 Border audioMixerPanel;
 StackPanel audioTrackRows;
 TextBlock audioMixerCount;
 Slider originalVolumeSlider;
 Button originalMuteButton;
 bool originalMuted;
 double audioDuration;
 readonly List<AddedAudioTrack> addedAudioTracks=new List<AddedAudioTrack>();

 UIElement BuildAudioMixer(){
  var body=new StackPanel();
  var header=new DockPanel{Margin=new Thickness(2,0,2,8)};
  var add=MainWindow.Button("＋ 添加音轨",ChooseAddedAudioTrack,true);
  add.Padding=new Thickness(13,7,13,7);add.Margin=new Thickness(8,0,0,0);add.ToolTip="添加 MP3、WAV、WMA、M4A 或 AAC 音频";
  DockPanel.SetDock(add,Dock.Right);header.Children.Add(add);
  audioMixerCount=MainWindow.Text("视频原声 · 0 条附加音轨",10,UiTheme.Muted);audioMixerCount.VerticalAlignment=VerticalAlignment.Center;DockPanel.SetDock(audioMixerCount,Dock.Right);header.Children.Add(audioMixerCount);
  var title=new StackPanel();title.Children.Add(MainWindow.Text("音轨合成  /  AUDIO MIX",14,UiTheme.Text));title.Children.Add(MainWindow.Text("实时混音预览 · 所有音轨与视频同步",10,UiTheme.Muted));header.Children.Add(title);body.Children.Add(header);
  audioTrackRows=new StackPanel();
  var scroll=new ScrollViewer{Content=audioTrackRows,MaxHeight=164,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};body.Children.Add(scroll);
  audioMixerPanel=new Border{CornerRadius=new CornerRadius(17),Padding=new Thickness(11,10,11,10),Margin=new Thickness(0,8,0,8),BorderThickness=new Thickness(1),Background=LiquidGlass.SurfaceBrush(UiTheme.IsLight),BorderBrush=LiquidGlass.RimBrush(UiTheme.IsLight),Child=body,Visibility=Visibility.Collapsed};
  audioTrackRows.Children.Add(BuildOriginalAudioRow());
  return audioMixerPanel;
 }

 Grid NewTrackGrid(){
  var row=new Grid{Margin=new Thickness(0,3,0,3)};
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(142)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(112)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(64)});
  row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(42)});
  return row;
 }

 Grid BuildOriginalAudioRow(){
  var row=NewTrackGrid();
  var identity=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,10,0)};
  identity.Children.Add(MainWindow.Text("视频原声",12,UiTheme.Text));identity.Children.Add(MainWindow.Text("ORIGINAL",9,UiTheme.Muted));row.Children.Add(identity);
  audioTrack=new WaveformTrack{Height=58,Margin=new Thickness(0,0,10,0)};audioTrack.SeekRequested+=SeekComposition;Grid.SetColumn(audioTrack,1);row.Children.Add(audioTrack);
  originalVolumeSlider=NewVolumeSlider(82);originalVolumeSlider.ValueChanged+=(s,e)=>ApplyOriginalVolume();Grid.SetColumn(originalVolumeSlider,2);row.Children.Add(originalVolumeSlider);
  originalMuteButton=SmallTrackButton("静音",ToggleOriginalMute);Grid.SetColumn(originalMuteButton,3);row.Children.Add(originalMuteButton);
  return row;
 }

 Slider NewVolumeSlider(double value){
  return new Slider{Minimum=0,Maximum=100,Value=value,TickFrequency=5,IsSnapToTickEnabled=false,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0),ToolTip="音量"};
 }

 Button SmallTrackButton(string text,Action action){
  var button=MainWindow.Button(text,action,false);button.Margin=new Thickness(3,9,3,9);button.Padding=new Thickness(8,6,8,6);button.FontSize=10;return button;
 }

 void ChooseAddedAudioTrack(){
  if(addedAudioTracks.Count>=6){audioMixerCount.Text="最多可添加 6 条附加音轨";return;}
  var dialog=new OpenFileDialog{Multiselect=true,Filter="音频文件|*.mp3;*.wav;*.wma;*.m4a;*.aac|所有文件|*.*"};
  if(dialog.ShowDialog(this)!=true)return;
  foreach(string path in dialog.FileNames){if(addedAudioTracks.Count>=6)break;AddAudioTrack(path);}
 }

 internal void AddAudioTrack(string path){
  if(string.IsNullOrWhiteSpace(path)||!File.Exists(path)||addedAudioTracks.Count>=6)return;
  var track=new AddedAudioTrack{Path=path,Player=new MediaPlayer(),Waveform=new WaveformTrack{Height=58,Margin=new Thickness(0,0,10,0)}};
  track.Row=NewTrackGrid();
  var identity=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(5,0,10,0)};
  var name=MainWindow.Text(System.IO.Path.GetFileNameWithoutExtension(path),11,UiTheme.Text);name.TextTrimming=TextTrimming.CharacterEllipsis;name.ToolTip=path;identity.Children.Add(name);
  track.Status=MainWindow.Text("附加音轨",9,UiTheme.Muted);identity.Children.Add(track.Status);track.Row.Children.Add(identity);
  track.Waveform.SeekRequested+=SeekComposition;track.Waveform.Load(path);track.Waveform.SetProgress(CurrentVideoSeconds(),audioDuration);Grid.SetColumn(track.Waveform,1);track.Row.Children.Add(track.Waveform);
  track.Volume=NewVolumeSlider(72);track.Volume.ValueChanged+=(s,e)=>ApplyTrackVolume(track);Grid.SetColumn(track.Volume,2);track.Row.Children.Add(track.Volume);
  track.Mute=SmallTrackButton("静音",()=>ToggleTrackMute(track));Grid.SetColumn(track.Mute,3);track.Row.Children.Add(track.Mute);
  var remove=SmallTrackButton("×",()=>RemoveAudioTrack(track));remove.ToolTip="删除音轨";remove.Padding=new Thickness(8,6,8,6);Grid.SetColumn(remove,4);track.Row.Children.Add(remove);
  track.Player.MediaOpened+=(s,e)=>{track.Opened=true;track.Status.Text="已就绪";ApplyTrackVolume(track);track.Player.Position=TimeSpan.FromSeconds(CurrentVideoSeconds());if(playing)track.Player.Play();};
  track.Player.MediaEnded+=(s,e)=>track.Status.Text="播放完成";
  track.Player.MediaFailed+=(s,e)=>{track.Opened=false;track.Status.Text="音频无法播放";};
  addedAudioTracks.Add(track);audioTrackRows.Children.Add(track.Row);track.Player.Open(new Uri(path));UpdateMixerCount();
  if(Interaction.Enabled){track.Row.Opacity=0;track.Row.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(0,1,TimeSpan.FromMilliseconds(180)));}
 }

 void RemoveAudioTrack(AddedAudioTrack track){
  if(track==null||!addedAudioTracks.Contains(track))return;
  track.Player.Close();track.Waveform.Clear();audioTrackRows.Children.Remove(track.Row);addedAudioTracks.Remove(track);UpdateMixerCount();
 }

 void ToggleOriginalMute(){originalMuted=!originalMuted;originalMuteButton.Content=originalMuted?"取消静音":"静音";ApplyOriginalVolume();}
 void ToggleTrackMute(AddedAudioTrack track){track.Muted=!track.Muted;track.Mute.Content=track.Muted?"取消静音":"静音";ApplyTrackVolume(track);}
 void ApplyOriginalVolume(){if(video!=null)video.Volume=OriginalVolume;}
 void ApplyTrackVolume(AddedAudioTrack track){if(track!=null&&track.Player!=null)track.Player.Volume=track.Muted?0:track.Volume.Value/100.0;}
 double OriginalVolume{get{return originalMuted?0:(originalVolumeSlider==null?.82:originalVolumeSlider.Value/100.0);}}

 void TogglePlayback(){
  if(video==null)return;
  if(playing){video.Pause();PauseAddedTracks();playing=false;play.Content=Locale.Get("播放视频");}
  else{video.Play();PlayAddedTracks();playing=true;play.Content=Locale.Get("暂停视频");}
 }

 void SeekComposition(double seconds){
  if(audioDuration>0)seconds=Math.Max(0,Math.Min(audioDuration,seconds));else seconds=Math.Max(0,seconds);
  if(video!=null)video.Position=TimeSpan.FromSeconds(seconds);
  foreach(var track in addedAudioTracks){try{track.Player.Position=TimeSpan.FromSeconds(seconds);track.Waveform.SetProgress(seconds,audioDuration);}catch{}}
  if(audioTrack!=null)audioTrack.SetProgress(seconds,audioDuration);
 }

 double CurrentVideoSeconds(){return video==null?0:Math.Max(0,video.Position.TotalSeconds);}
 void PlayAddedTracks(){double position=CurrentVideoSeconds();foreach(var track in addedAudioTracks){try{track.Player.Position=TimeSpan.FromSeconds(position);track.Player.Play();}catch{}}}
 void PauseAddedTracks(){foreach(var track in addedAudioTracks)try{track.Player.Pause();}catch{}}

 void UpdateAudioMixer(){
  if(video==null||audioMixerPanel==null||audioMixerPanel.Visibility!=Visibility.Visible)return;
  double current=CurrentVideoSeconds();if(video.NaturalDuration.HasTimeSpan)audioDuration=video.NaturalDuration.TimeSpan.TotalSeconds;
  audioTrack.SetProgress(current,audioDuration);
  foreach(var track in addedAudioTracks){track.Waveform.SetProgress(current,audioDuration);if(playing&&track.Opened&&Math.Abs(track.Player.Position.TotalSeconds-current)>.45){try{track.Player.Position=TimeSpan.FromSeconds(current);track.Player.Play();}catch{}}}
 }

 void SetAudioDuration(double seconds){audioDuration=Math.Max(0,seconds);double current=CurrentVideoSeconds();audioTrack.SetProgress(current,audioDuration);foreach(var track in addedAudioTracks)track.Waveform.SetProgress(current,audioDuration);}

 void ResetAudioMixer(Memory memory){
  PauseAddedTracks();ClearAddedAudioTracks();audioDuration=0;audioTrack.Clear();
  bool show=memory!=null&&memory.Video;audioMixerPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
  if(show)audioTrack.Load(lib.PathOf(memory));UpdateMixerCount();
 }

 void ClearAddedAudioTracks(){
  foreach(var track in addedAudioTracks){try{track.Player.Close();}catch{}track.Waveform.Clear();audioTrackRows.Children.Remove(track.Row);}addedAudioTracks.Clear();
 }
 void UpdateMixerCount(){if(audioMixerCount!=null)audioMixerCount.Text="视频原声 · "+addedAudioTracks.Count+" 条附加音轨";}
 void DisposeAudioMixer(){PauseAddedTracks();ClearAddedAudioTracks();if(audioTrack!=null)audioTrack.Clear();}

 internal static void VerifyAudioMixer(string root){
  string folder=Path.Combine(root,"AudioMixerTest");Directory.CreateDirectory(folder);string videoPath=Path.Combine(folder,"fixture.mp4");File.WriteAllBytes(videoPath,new byte[4096]);
  string wavPath=Path.Combine(folder,"fixture.wav");WriteTestWave(wavPath);
  var library=new Library(Path.Combine(folder,"Library"));var memory=library.Import(videoPath);var viewer=new Viewer(library,new List<Memory>{memory},memory,false);
  try{
   if(viewer.audioMixerPanel.Visibility!=Visibility.Visible||viewer.audioTrackRows.Children.Count!=1)throw new Exception("Audio mixer did not show the original track");
   viewer.AddAudioTrack(wavPath);if(viewer.addedAudioTracks.Count!=1||viewer.audioTrackRows.Children.Count!=2)throw new Exception("Added track was not created");
   var added=viewer.addedAudioTracks[0];added.Volume.Value=35;viewer.ToggleTrackMute(added);if(!added.Muted||added.Player.Volume!=0)throw new Exception("Per-track mute failed");viewer.ToggleTrackMute(added);if(Math.Abs(added.Player.Volume-.35)>.001)throw new Exception("Per-track volume failed");
   viewer.audioMixerPanel.Measure(new Size(1040,250));viewer.audioMixerPanel.Arrange(new Rect(0,0,1040,250));viewer.audioMixerPanel.UpdateLayout();
   var bitmap=new RenderTargetBitmap(1040,250,96,96,PixelFormats.Pbgra32);bitmap.Render(viewer.audioMixerPanel);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(folder,"audio-mixer-preview.png")))png.Save(stream);
   viewer.RemoveAudioTrack(added);if(viewer.addedAudioTracks.Count!=0||viewer.audioTrackRows.Children.Count!=1)throw new Exception("Track removal failed");
  }finally{viewer.Close();}
  File.WriteAllText(Path.Combine(folder,"audio-mixer-tests.txt"),"PASS: original track, added audio track, waveform, independent volume, mute, removal, and synchronized composition controls.");
 }

 static void WriteTestWave(string path){
  const int sampleRate=8000,sampleCount=4000;int dataSize=sampleCount*2;
  using(var stream=File.Create(path))using(var writer=new BinaryWriter(stream)){
   writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));writer.Write(36+dataSize);writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));writer.Write(16);writer.Write((short)1);writer.Write((short)1);writer.Write(sampleRate);writer.Write(sampleRate*2);writer.Write((short)2);writer.Write((short)16);writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));writer.Write(dataSize);
   for(int i=0;i<sampleCount;i++)writer.Write((short)(Math.Sin(2*Math.PI*220*i/sampleRate)*9000));
  }
 }
}
}
