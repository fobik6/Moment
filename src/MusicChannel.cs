using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace Moment {
public class MusicItem {public string Id;public string Name;public string File;}
internal sealed class MusicLibrary {
 internal readonly string Root;
 internal List<MusicItem> Items=new List<MusicItem>();
 internal MusicLibrary(string root){Root=root;Directory.CreateDirectory(root);string index=Path.Combine(root,"music-library.xml");if(File.Exists(index)){using(var stream=File.OpenRead(index))Items=(List<MusicItem>)new XmlSerializer(typeof(List<MusicItem>)).Deserialize(stream);if(Items==null||Items.Any(x=>x==null||string.IsNullOrWhiteSpace(x.Id)||string.IsNullOrWhiteSpace(x.File)||Path.GetFileName(x.File)!=x.File||x.File.IndexOfAny(Path.GetInvalidFileNameChars())>=0)||Items.Select(x=>x.Id).Distinct().Count()!=Items.Count)throw new IOException("音乐记录损坏，请保留媒体库并恢复 music-library.xml.bak。");}}
 internal static bool Supports(string path){return new[]{".mp3",".wav",".wma",".m4a",".aac"}.Contains(Path.GetExtension(path).ToLowerInvariant());}
 internal string PathOf(MusicItem item){return Path.Combine(Root,item.File);}
 internal void Save(){string path=Path.Combine(Root,"music-library.xml"),temp=path+".tmp";using(var stream=File.Create(temp))new XmlSerializer(typeof(List<MusicItem>)).Serialize(stream,Items);if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);}
 internal MusicItem Import(string path){if(!Supports(path))return null;var item=new MusicItem{Id=Guid.NewGuid().ToString("N"),Name=Path.GetFileNameWithoutExtension(path)};item.File="music-"+item.Id+Path.GetExtension(path).ToLowerInvariant();File.Copy(path,PathOf(item));Items.Add(item);try{Save();}catch{Items.Remove(item);File.Delete(PathOf(item));throw;}return item;}
 internal Library Owner;
 internal Action<Memory> Removed;
 internal void Remove(MusicItem item){
  int index=Items.IndexOf(item);if(index<0)return;
  var owner=Owner??new Library(Root);
  var memory=owner.TrashMusic(this,item,index);
  if(Removed!=null)Removed(memory);
 }
}

internal sealed partial class MusicChannel:Border {
 readonly MusicLibrary library;readonly MediaPlayer player=new MediaPlayer();readonly DispatcherTimer progress=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
 readonly StackPanel rows=new StackPanel();readonly TextBlock now,titleCount,message;readonly WaveformTrack waveform;readonly Button play;readonly CheckBox repeat;
 MusicItem current;bool playing,importing,disposed;double duration;
 internal bool IsImporting{get{return importing;}}
 internal Button UndoMusic;
 internal void ReloadMusic(){
  var fresh=new MusicLibrary(library.Root);
  library.Items=fresh.Items.Select(x=>library.Items.FirstOrDefault(y=>y.Id==x.Id)??x).ToList();
  RefreshList();
 }
 internal MusicChannel(string root,MainWindow host=null,Library owner=null){
  library=new MusicLibrary(root);Background=Brushes.Transparent;Padding=new Thickness(22);AllowDrop=true;
  var dock=new DockPanel();Child=dock;
  var top=new DockPanel{Margin=new Thickness(0,0,0,20)};DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
  if(host!=null){
   library.Owner=owner;library.Removed=m=>host.OfferUndo(owner,new HashSet<Memory>{m});
   var recent=MainWindow.Button("最近删除",host.ShowTrash,false);
   UndoMusic=MainWindow.Button("已移入最近删除 · 撤销",host.UndoRemoval,false);
   UndoMusic.Visibility=Visibility.Collapsed;
   foreach(var b in new[]{recent,UndoMusic}){DockPanel.SetDock(b,Dock.Right);top.Children.Add(b);}
  }
  var heading=new StackPanel();heading.Children.Add(eyebrow);label.FontWeight=FontWeights.SemiBold;heading.Children.Add(label);titleCount=MainWindow.Text("",11,UiTheme.Muted);titleCount.Tag=null;heading.Children.Add(titleCount);top.Children.Add(heading);
  var bottom=new StackPanel();
  stage.Child=bottom;DockPanel.SetDock(stage,Dock.Bottom);dock.Children.Add(stage);
  var info=new DockPanel();bottom.Children.Add(info);
  info.Children.Add(cover);
  DockPanel.SetDock(clock,Dock.Right);info.Children.Add(clock);
  var metadata=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(18,0,12,0)};
  now=MainWindow.Text("选择一首音乐，开始聆听",19,UiTheme.Text);now.FontWeight=FontWeights.SemiBold;
  message=MainWindow.Text("支持拖入本地音乐 · 收藏在本机，随时聆听",12,UiTheme.Muted);
  message.Margin=new Thickness(0,5,0,0);
  foreach(var line in new[]{now,message}){line.Tag=null;line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;metadata.Children.Add(line);}
  info.Children.Add(metadata);
  waveform=new WaveformTrack{Height=52,Margin=new Thickness(-10,8,-10,8),ToolTip="点击或拖动跳转"};
  waveform.SeekRequested+=seconds=>{if(current!=null&&duration>0){player.Position=TimeSpan.FromSeconds(Math.Min(seconds,duration));UpdateProgress();}};
  bottom.Children.Add(waveform);
  var controls=new DockPanel();bottom.Children.Add(controls);
  var volumeGroup=new StackPanel{Orientation=Orientation.Horizontal};
  DockPanel.SetDock(volumeGroup,Dock.Right);controls.Children.Add(volumeGroup);
  volumeGroup.Children.Add(speaker);volumeGroup.Children.Add(volume);
  volume.Style=VolumeStyle();NameControl(volume,"播放音量");
  volume.ValueChanged+=(s,e)=>player.Volume=volume.Value;player.Volume=volume.Value;
  repeat=new CheckBox{Content="单曲循环",Width=84,Height=32,Style=null,Template=Pill(typeof(CheckBox)),FontSize=12,Margin=new Thickness(10,0,16,0)};
  NameControl(repeat,"单曲循环");repeat.Checked+=(s,e)=>PaintRepeat();repeat.Unchecked+=(s,e)=>PaintRepeat();
  DockPanel.SetDock(repeat,Dock.Right);controls.Children.Add(repeat);
  var transport=new StackPanel{Orientation=Orientation.Horizontal};
  previous=Transport("上一首",36,()=>Move(-1));play=Transport("播放",44,Toggle);next=Transport("下一首",36,()=>Move(1));
  play.Margin=new Thickness(12,0,12,0);
  foreach(var button in new[]{previous,play,next})transport.Children.Add(button);
  controls.Children.Add(transport);
  dock.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,0,0,16)});
  player.MediaOpened+=(s,e)=>{if(disposed||current==null)return;duration=player.NaturalDuration.HasTimeSpan?player.NaturalDuration.TimeSpan.TotalSeconds:0;mediaReady=true;if(playing)player.Play();SyncRecord();UpdateProgress();};
  player.MediaEnded+=(s,e)=>{if(repeat.IsChecked==true){player.Position=TimeSpan.Zero;player.Play();}else if(library.Items.IndexOf(current)<library.Items.Count-1)Move(1);else{playing=false;PaintPlay();}};
  player.MediaFailed+=(s,e)=>{mediaReady=false;playing=false;PaintPlay();message.Text="无法播放此音乐，请检查文件或尝试 MP3 / WAV 格式。";};
  play.Tag=null;progress.Tick+=(s,e)=>UpdateProgress();progress.Start();
  DragOver+=(s,e)=>{e.Effects=CanDrop(e.Data)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};Drop+=(s,e)=>{e.Handled=true;if(CanDrop(e.Data))ImportPaths((string[])e.Data.GetData(DataFormats.FileDrop));};
  PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Space&&!(e.OriginalSource is Button)&&!(e.OriginalSource is CheckBox)){Toggle();e.Handled=true;}};
  RefreshTheme();
 }
 bool CanDrop(IDataObject data){return !importing&&data.GetDataPresent(DataFormats.FileDrop)&&((string[])data.GetData(DataFormats.FileDrop)).Any(MusicLibrary.Supports);}
 internal void Choose(){if(importing)return;var picker=new OpenFileDialog{Multiselect=true,Filter="音乐文件|*.mp3;*.wav;*.wma;*.m4a;*.aac"};if(picker.ShowDialog(Window.GetWindow(this))==true)ImportPaths(picker.FileNames);}
 async void ImportPaths(string[] paths){if(importing||disposed)return;importing=true;IsEnabled=false;message.Text="正在收藏音乐…";int ok=0,bad=0;try{await Task.Run(()=>{foreach(string path in paths)try{if(library.Import(path)!=null)ok++;else bad++;}catch{bad++;}});if(disposed)return;RefreshList();message.Text="已收藏 "+ok+" 首音乐"+(bad>0?" · "+bad+" 个文件未能导入":" · 保存在本机");}finally{importing=false;IsEnabled=true;}}
 internal sealed class MusicImportButton : Button {
  internal MusicImportButton(MainWindow.EmptyStateSpec spec){
   Width=Height=96;
   HorizontalAlignment=HorizontalAlignment.Center;
   Cursor=System.Windows.Input.Cursors.Hand;
   FocusVisualStyle=null;
   ToolTip=spec.Tooltip;
   ToolTipService.SetPlacement(this,System.Windows.Controls.Primitives.PlacementMode.Right);
   var surface=new FrameworkElementFactory(typeof(Border));
   surface.SetValue(Border.BackgroundProperty,System.Windows.Media.Brushes.Transparent);
   var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
   presenter.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
   presenter.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
   surface.AppendChild(presenter);
   Template=new ControlTemplate(typeof(Button)){VisualTree=surface};
   Content=MainWindow.BuildEmptyStateArtwork(spec.Kind,spec.AccentHex);
   Action update=()=>((UIElement)Content).Opacity=IsMouseOver||IsKeyboardFocused?1:.86;
   MouseEnter+=(s,e)=>update();MouseLeave+=(s,e)=>update();
   IsKeyboardFocusedChanged+=(s,e)=>update();update();
  }
 }
 readonly SolidColorBrush activeRow=new SolidColorBrush(),idleRow=new SolidColorBrush();
 void RefreshList(){
  SyncRecord();
  rows.Children.Clear();titleCount.Text=library.Items.Count+" 首音乐 · 本地音乐库";
  if(library.Items.Count==0){var empty=new StackPanel{Margin=new Thickness(20,45,20,35),HorizontalAlignment=HorizontalAlignment.Center};var spec=MainWindow.MusicEmptySpec();
   var importButton=new MusicImportButton(spec);
   importButton.Click+=(s,e)=>Choose();
   System.Windows.Automation.AutomationProperties.SetName(importButton,spec.Tooltip);
   empty.Children.Add(importButton);
   empty.Children.Add(MainWindow.Text(spec.Title,19,UiTheme.Text));
   empty.Children.Add(MainWindow.Text(spec.Hint,11,UiTheme.Muted));
   rows.Children.Add(empty);return;}
  int index=0;foreach(var entry in library.Items){var item=entry;var row=new Grid{Margin=new Thickness(0,3,0,3)};row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(62)});var button=MainWindow.Button("",()=>Start(item),false);button.Tag=null;button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.Padding=new Thickness(14,12,14,12);button.Background=item==current?activeRow:idleRow;var label=new DockPanel();var number=MainWindow.Text((++index).ToString("00")+"   ",11,UiTheme.Muted);DockPanel.SetDock(number,Dock.Left);label.Children.Add(number);var format=MainWindow.Text(Path.GetExtension(item.File).TrimStart('.').ToUpperInvariant(),10,UiTheme.Muted);DockPanel.SetDock(format,Dock.Right);label.Children.Add(format);label.Children.Add(new TextBlock{Text=item.Name,FontSize=13,Foreground=UiTheme.Text,TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center});button.Content=label;row.Children.Add(button);var remove=MainWindow.Button("×",()=>Remove(item),false);remove.ToolTip="从音乐库移除";Grid.SetColumn(remove,1);row.Children.Add(remove);rows.Children.Add(row);}
 }
 void Start(MusicItem item){if(disposed)return;mediaReady=false;player.Close();current=item;duration=0;playing=true;now.Text=item.Name;PaintPlay();waveform.Clear();clock.Text="0:00 / --:--";waveform.Load(library.PathOf(item));player.Open(new Uri(library.PathOf(item)));player.Play();message.Text="本地音乐 · "+Path.GetExtension(item.File).TrimStart('.').ToUpperInvariant();RefreshList();}
 void Toggle(){if(current==null){if(library.Items.Count>0)Start(library.Items[0]);else Choose();return;}if(playing){player.Pause();playing=false;PaintPlay();}else{if(duration>0&&player.Position.TotalSeconds>=duration-.15)player.Position=TimeSpan.Zero;player.Play();playing=true;PaintPlay();}}
 void Move(int direction){if(library.Items.Count==0)return;int index=library.Items.IndexOf(current);Start(library.Items[(index+direction+library.Items.Count)%library.Items.Count]);}
 void Remove(MusicItem item){if(!ConfirmMusicRemoval(item))return;try{if(current==item)player.Close();library.Remove(item);if(current==item){player.Close();current=null;playing=false;duration=0;waveform.Clear();clock.Text="0:00 / --:--";message.Text="支持拖入本地音乐 · 收藏在本机，随时聆听";now.Text="选择一首音乐，开始聆听";PaintPlay();}RefreshList();}catch(Exception ex){message.Text="移除失败："+ex.Message;}}
 void UpdateProgress(){if(current==null)return;double position=player.Position.TotalSeconds;waveform.SetProgress(position,duration);clock.Text=WaveformTrack.Format(position)+" / "+(duration>0?WaveformTrack.Format(duration):"--:--");}
 internal void Pause(){if(playing){player.Pause();playing=false;PaintPlay();}}
 internal void Dispose(){disposed=true;SyncRecord();progress.Stop();player.Close();waveform.Clear();}
 
 internal void VerifyPlayback(){
  if(library.Items.Count==0)throw new Exception("Music playback fixture missing");bool opened=false;string error=null;player.MediaOpened+=(s,e)=>opened=true;player.MediaFailed+=(s,e)=>error=e.ErrorException.Message;player.Volume=0;
  var frame=new DispatcherFrame();var timeout=DateTime.UtcNow.AddSeconds(4);var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
  check.Tick+=(s,e)=>{if(error!=null||(opened&&player.Position.TotalSeconds>.05)||DateTime.UtcNow>=timeout)frame.Continue=false;};
  try{Start(library.Items[0]);check.Start();Dispatcher.PushFrame(frame);if(error!=null||!opened||player.Position.TotalSeconds<=.05)throw new Exception("Windows music playback verification failed: "+(error??"decoder or playback clock did not start"));if(!showingRecord||!rotation.HasAnimatedProperties)throw new Exception("Record did not spin");Toggle();if(playing||rotation.HasAnimatedProperties)throw new Exception("Music pause failed");Toggle();if(!playing||!rotation.HasAnimatedProperties)throw new Exception("Music resume failed");Pause();}finally{check.Stop();}
 }
}

public partial class MainWindow {
 internal static Brush MusicContrast{get{return AccentText();}}
 internal static Color MusicAccent{get{return Accent.Color;}}
 MusicChannel musicChannel;bool musicVisible;Button musicRail;
 void ShowMusicChannel(){try{LeaveTagPage();if(musicChannel==null){musicChannel=new MusicChannel(lib.Root,this,lib);Grid.SetColumn(musicChannel,2);root.Children.Add(musicChannel);}musicVisible=true;mainView.Visibility=Visibility.Collapsed;musicChannel.Visibility=Visibility.Visible;UpdateRailSelection();}catch(Exception ex){MessageBox.Show(this,ex.Message,"音乐频道");}}
 void HideMusicChannel(){if(!musicVisible)return;musicVisible=false;mainView.Visibility=Visibility.Visible;if(musicChannel!=null){musicChannel.Visibility=Visibility.Collapsed;musicChannel.Pause();}}
 void CloseMusicChannel(){HideMusicChannel();if(musicChannel!=null){musicChannel.Dispose();root.Children.Remove(musicChannel);musicChannel=null;}}
}
}

