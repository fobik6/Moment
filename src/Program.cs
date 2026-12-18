using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Xml;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace Moment {
public class Memory { public string Id; public string Name; public string File; public bool Video; public bool Audio; public bool Document;
 public bool IsPhoto { get { return !Video&&!Audio&&!Document; } }
 public bool External { get { return Audio||Document; } } public bool Favorite; public DateTime Added; public string ProjectId; public string CategoryId; public List<string> TagIds=new List<string>(); public PhotoColorCard ColorCard; public string ContentHash; }
public partial class Library {
 public volatile List<Memory> Items=new List<Memory>(); public string Root;
 readonly object sync=new object();
 readonly Dictionary<string,Memory> hashIndex=new Dictionary<string,Memory>(StringComparer.OrdinalIgnoreCase);
 public Library(string root){Root=root;AppLog.Configure(root);Directory.CreateDirectory(root);string path=Path.Combine(root,"library.xml");using(var s=Catalog.Open(path,"media"))if(s!=null){try{using(var reader=XmlReader.Create(s)){reader.MoveToContent();string nil=reader.GetAttribute("nil","http://www.w3.org/2001/XMLSchema-instance");if(nil=="true"||nil=="1")throw new InvalidDataException("Memory list is null");Items=(List<Memory>)new XmlSerializer(typeof(List<Memory>)).Deserialize(reader);}ValidateMemories();RebuildHashIndex();}catch(Exception ex){AppLog.Write("library-load",ex);throw new IOException(Locale.Language=="en-US"?"Cannot read memories. Keep the library and restore library.xml.bak.":"收藏记录无法读取。请保留媒体库并恢复 library.xml.bak 备份。",ex);}}LoadCategories();Catalog.Migrate(root,"library.xml","media");Catalog.Migrate(root,"categories.xml","category");if(File.Exists(Path.Combine(root,"music-library.xml")))new MusicLibrary(root);LoadTrash();if(Directory.Exists(Bin))Catalog.Bin(root,Trash);}
 void ValidateMemories(){if(Items==null||Items.Any(m=>m==null||string.IsNullOrWhiteSpace(m.Id)||string.IsNullOrWhiteSpace(m.File)||m.File.IndexOfAny(Path.GetInvalidFileNameChars())>=0||m.File=="."||m.File=="..")||Items.Select(m=>m.Id).Distinct().Count()!=Items.Count)throw new InvalidDataException("Invalid memory metadata");foreach(var memory in Items)if(string.IsNullOrWhiteSpace(memory.Name))memory.Name=Path.GetFileNameWithoutExtension(memory.File);}
 void RebuildHashIndex(){lock(sync){hashIndex.Clear();foreach(var item in Items)if(item!=null&&!string.IsNullOrEmpty(item.ContentHash))hashIndex[item.ContentHash]=item;}}
 // Item lists are replaced rather than mutated in place, so UI-thread enumerations
 // always read a stable snapshot while a background import is running.
 public void AddMemory(Memory memory){if(memory==null)return;lock(sync){var next=new List<Memory>(Items);next.Add(memory);Items=next;if(!string.IsNullOrEmpty(memory.ContentHash))hashIndex[memory.ContentHash]=memory;}}
 public void RemoveMemory(Memory memory){if(memory==null)return;lock(sync){if(!Items.Contains(memory))return;var next=new List<Memory>(Items);next.Remove(memory);Items=next;RemoveHash(memory);}}
 public int RemoveMemories(Predicate<Memory> match){if(match==null)return 0;lock(sync){var next=new List<Memory>();var removed=new List<Memory>();foreach(var memory in Items){if(match(memory))removed.Add(memory);else next.Add(memory);}if(removed.Count==0)return 0;Items=next;foreach(var memory in removed)RemoveHash(memory);return removed.Count;}}
 void RemoveHash(Memory memory){Memory mapped;if(!string.IsNullOrEmpty(memory.ContentHash)&&hashIndex.TryGetValue(memory.ContentHash,out mapped)&&ReferenceEquals(mapped,memory))hashIndex.Remove(memory.ContentHash);}
 public void Save(){lock(sync){try{Catalog.Save(Path.Combine(Root,"library.xml"),"media",Items);}catch(Exception ex){AppLog.Write("save",ex);throw;}}}
 static string ComputeHash(string path){using(var sha=System.Security.Cryptography.SHA256.Create())using(var stream=System.IO.File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""); }
 // Hash index lookup replaces the previous linear scan. Legacy records without a
 // cached hash are hashed once; later lookups stay O(1).
 public Memory FindDuplicate(string hash){if(string.IsNullOrEmpty(hash))return null;lock(sync){Memory found;if(hashIndex.TryGetValue(hash,out found))return found;foreach(var item in Items){if(item==null||!string.IsNullOrEmpty(item.ContentHash))continue;try{string existing=PathOf(item);if(System.IO.File.Exists(existing)){string computed=ComputeHash(existing);item.ContentHash=computed;hashIndex[computed]=item;if(string.Equals(computed,hash,StringComparison.OrdinalIgnoreCase))return item;}}catch(Exception ex){AppLog.Write("hash",ex);}}return null;}}
 internal static readonly string[] Images=".jpg .jpeg .png .bmp .gif .tif .tiff .webp .heic .heif".Split(' ');
 internal static readonly string[] Videos=".mp4 .m4v .mov .wmv .avi .mkv".Split(' ');
 internal static readonly string[] Sounds=".mp3 .wav .wma .m4a .aac .flac .ogg".Split(' ');
 internal static readonly string[] Documents=".pdf .doc .docx .wps .rtf .odt .pages .xls .xlsx .et .csv .tsv .ods .num .numbers .ppt .pptx .dps .odp .pps .key .txt .md .markdown .log .ini .cfg .conf .tex .org .epub .mobi .azw3 .djvu .fb2 .chm .json .xml .yaml .yml .toml .html .htm .css .js .ts .cs .py .java .c .cpp .h .sql .sh .ps1 .bat .zip .rar .7z .tar .gz .xmind .mmap .vsdx .psd .ai .fig .sketch .cad .dwg .ofd .caj".Split(' ');
 internal static readonly string[] Supported=Images.Concat(Documents).Concat(Videos).Concat(Sounds).ToArray();
 static string Pattern(string[] extensions){return "*"+string.Join(";*",extensions);}
 internal static string ImportFilter(){
  bool en=Locale.Language=="en-US";
  return (en?"Supported files":"全部支持文件")+"|"+Pattern(Supported)
   +(en?"|Documents|":"|文档|")+Pattern(Documents)+(en?"|Images|":"|图片|")+Pattern(Images)
   +(en?"|Video and audio|":"|视频与音频|")+Pattern(Videos.Concat(Sounds).ToArray())+(en?"|All files|":"|所有文件|")+"*.*";
 }
 Memory ImportCore(string source,string categoryId,out bool duplicate,bool deduplicate,bool persist,string projectId=null){duplicate=false;if(!string.IsNullOrEmpty(categoryId)&&!HasCategory(categoryId))throw new ArgumentException("Category unavailable");string ext=Path.GetExtension(source).ToLowerInvariant();if(!Supported.Contains(ext))return null;string hash=ComputeHash(source);if(deduplicate&&FindDuplicate(hash)!=null){duplicate=true;return null;}var m=new Memory{Id=Guid.NewGuid().ToString("N"),Name=Path.GetFileNameWithoutExtension(source),ProjectId=projectId??categoryId??"",CategoryId=string.IsNullOrEmpty(categoryId)?null:categoryId,Video=Videos.Contains(ext),Audio=Sounds.Contains(ext),Document=Documents.Contains(ext),Added=DateTime.Now,ContentHash=hash};if(m.CategoryId!=null)m.TagIds.Add(m.CategoryId);m.File=m.Id+ext;string dest=Path.Combine(Root,m.File);System.IO.File.Copy(source,dest);try{AddMemory(m);}catch{try{System.IO.File.Delete(dest);}catch{}throw;}if(persist){try{Save();}catch(Exception ex){RemoveMemory(m);try{System.IO.File.Delete(dest);}catch{}AppLog.Write("import",ex);throw;}}return m;}
 // Batch import adds every accepted file first and persists once at the end.
 // A failed save rolls the whole batch back (including copied media files).
 public int ImportBatch(string[] sources,string categoryId,out int failed,out int skipped,Action<int,int> progress,string projectId=null){failed=0;skipped=0;if(sources==null)return 0;if(!string.IsNullOrEmpty(categoryId)&&!HasCategory(categoryId)){failed=sources.Length;return 0;}var added=new List<Memory>();int processed=0;foreach(string source in sources){processed++;try{bool duplicate;var memory=ImportCore(source,categoryId,out duplicate,true,false,projectId);if(memory!=null)added.Add(memory);else if(duplicate)skipped++;else failed++;}catch(Exception ex){failed++;AppLog.Write("import",ex);}if(progress!=null){try{progress(processed,sources.Length);}catch{}}}if(added.Count>0){try{Save();}catch(Exception ex){AppLog.Write("import-save",ex);lock(sync){foreach(var memory in added){RemoveMemory(memory);try{System.IO.File.Delete(PathOf(memory));}catch{}}}failed+=added.Count;added.Clear();}}return added.Count;}
 public Memory Import(string source,string categoryId=null){bool duplicate;return Import(source,categoryId,out duplicate,false);}
 public Memory Import(string source,string categoryId,out bool duplicate,bool deduplicate=true){return ImportCore(source,categoryId,out duplicate,deduplicate,true);}
 public string PathOf(Memory m){return Path.Combine(Root,m.File);}
}
public partial class MainWindow:Window {
 static SolidColorBrush Ink=B(UiTheme.DefaultBackground),Panel=B("#1C2A2C"),Accent=B(UiTheme.DefaultAccent),Muted=UiTheme.Muted;
 public static SolidColorBrush B(string c){return (SolidColorBrush)new BrushConverter().ConvertFromString(c);}
 Library lib; WrapPanel cards=new WrapPanel();TextBlock status,title;string filter="全部";bool favorites,importing;Grid root,windowSurface;Border splash;
 public MainWindow(Library library){GpuAdapter.Start();lib=library;preferences=Preferences.Load(lib.Root);preferences.LibraryPath=lib.Root;Interaction.Enabled=preferences.Feedback;Locale.Language=preferences.Language;ConfigureVisualTheme();try{Accent.Color=SettingsWindow.ValidateColor(UiTheme.IsLight?preferences.LightInk:preferences.Accent);Ink.Color=SettingsWindow.ValidateColor(UiTheme.IsLight?preferences.LightBase:preferences.Background);}catch{preferences=new Preferences();Locale.Language=preferences.Language;}Title="映集 · MOMENT";Icon=BrandMark.Render(64,true);Width=1200;Height=820;MinWidth=1000;MinHeight=700;DesktopChrome.FitWorkArea(this);Background=Ink;Foreground=UiTheme.Text;FontFamily=new FontFamily("Microsoft YaHei UI");WindowStartupLocation=WindowStartupLocation.CenterScreen;AllowDrop=true;Drop+=OnDrop;
 BuildModernLayout();WatchSystemTheme();Closed+=(s,e)=>{if(thumbnailRound!=null){try{thumbnailRound.Cancel();}catch{}}StopSavedStatusHint();CloseMusicChannel();};} public static TextBlock Text(string t,double size,Brush color){return new TextBlock{Text=Locale.Get(t),Tag=t,FontSize=size,Foreground=ReferenceEquals(color,Accent)?LabelAccent:color,Margin=new Thickness(0,6,0,6),TextWrapping=TextWrapping.Wrap};}
 public static Button Button(string text,Action action,bool primary){return ModernButton(text,action,primary);}
 void BuildSplash(){if(!Interaction.Enabled)return;var effect=new OpeningEffect();var opening=new Border{Child=effect};splash=opening;windowSurface.Children.Add(opening);effect.Finished+=()=>{windowSurface.Children.Remove(opening);if(ReferenceEquals(splash,opening))splash=null;windowSurface.InvalidateVisual();};}
 List<Memory> Visible(){var q=CategoryScope().AsEnumerable();if(!string.IsNullOrWhiteSpace(libraryQuery)){string needle=libraryQuery.Trim();q=SearchTagsAndNames(q,needle);}if(filter=="文档"&&attributeIndex!=0)q=q.Where(m=>AttributeOf(m)==attributeIndex);if(sortOrder==1)return q.OrderBy(x=>x.Added).ToList();if(sortOrder==2)return q.OrderBy(x=>x.CategoryId==null).ThenBy(x=>x.CategoryId==null?"":lib.Categories.First(c=>c.Id==x.CategoryId).Name).ThenByDescending(x=>x.Added).ToList();if(sortOrder==3)return q.OrderBy(x=>x.Name,StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("zh-CN"),true)).ToList();return q.OrderByDescending(x=>x.Added).ToList();}
 public void Refresh(){if(title==null)return;BeginThumbnailRound();UpdateLibraryToggle();ResetStaleBox();RefreshCategoryNavigation();UpdateSelection();title.Text=filter=="文档"?CategoryText("文档","Documents"):selectedCategoryId==null&&!favorites&&!recentOnly&&filter!="全部"?Locale.Get(filter=="照片"?"图片":filter):CurrentCategoryTitle();UpdatePhotoCarousel();cards.Children.Clear();emptyImportMotif=null;RefreshAttributes();UpdateBrowseTools();var list=Visible();if(TagOverview){RenderTagOverview(list);ResizeCards();return;}if(libraryView){RefreshLibrary();ResizeCards();return;}if(visibleCount!=null)visibleCount.Text=list.Count+CategoryText(" 个项目"," items");if(RenderBoxes(list)){ResizeCards();return;}if(list.Count==0){cards.Children.Add(EmptyState());ResizeCards();return;}AddStreamCards(list);ResizeCards();}
 async void Remove(Memory m){if(removing)return;var shade=new Border{Background=new SolidColorBrush(Color.FromArgb(140,4,8,18)),IsHitTestVisible=true};Grid.SetColumnSpan(shade,3);root.Children.Add(shade);bool confirmed=false;try{confirmed=new RemoveDialog(lib,m){Owner=this}.ShowDialog()==true;}finally{root.Children.Remove(shade);}if(!confirmed)return;await RemoveTargets(new List<Memory>{m});}
 async void Choose(){if(importing)return;importing=true;var motif=emptyImportMotif;try{if(motif!=null)motif.SetExpanded(true);var dialog=new OpenFileDialog{Multiselect=true,Filter=Library.ImportFilter()};if(dialog.ShowDialog(this)==true){if(motif!=null&&Interaction.Enabled&&motif.Opening<.97)await Task.Delay(560);await Import(dialog.FileNames,motif);}else{bool wasHitTestVisible=root.IsHitTestVisible;root.IsHitTestVisible=false;try{await CloseImportVisual(motif);}finally{root.IsHitTestVisible=wasHitTestVisible;}}}finally{importing=false;}}
 async void OnDrop(object sender,DragEventArgs e){if(importing||!ExternalMediaDrop.CanAccept(e.Data))return;e.Handled=true;ExternalDropPayload payload=null;try{payload=ExternalMediaDrop.Read(e.Data);}catch{status.Text=Locale.Language=="en-US"?"This item could not be read from the other app.":"无法从其他软件读取这个内容。";return;}if(payload.Paths.Length==0){payload.Dispose();status.Text=Locale.Language=="en-US"?"Drop a supported file.":"请拖入支持的文件。";return;}importing=true;var motif=emptyImportMotif;try{if(motif!=null){motif.SetExpanded(true);if(Interaction.Enabled)await Task.Delay(560);}await Import(payload.Paths,motif);}finally{payload.Dispose();importing=false;}}
 async Task CloseImportVisual(MediaMotif motif){if(motif==null)return;motif.SetExpanded(false);if(Interaction.Enabled)await Task.Delay(430);}
 async Task Import(string[] paths,MediaMotif motif){int ok=0,bad=0,dup=0;bool finished=false;bool wasHitTestVisible=root.IsHitTestVisible;root.IsHitTestVisible=false;try{string categoryId=selectedCategoryId,project=activeProject;int total=paths==null?0:paths.Length;status.Text=(Locale.Language=="en-US"?"Storing memories… ":"正在存入回忆… ")+"(0/"+total+")";var result=await Task.Run(()=>{int failed=0,skipped=0,stored=0;try{stored=lib.ImportBatch(paths??new string[0],categoryId,out failed,out skipped,(done,count)=>{Dispatcher.BeginInvoke(new Action(()=>{if(!finished)status.Text=(Locale.Language=="en-US"?"Storing memories… ":"正在存入回忆… ")+"("+done+"/"+count+")";}));},project);}catch(Exception ex){AppLog.Write("import-batch",ex);failed=(paths==null?0:paths.Length)-stored-skipped;}return new[]{stored,failed,skipped};});ok=result[0];bad=result[1];dup=result[2];await CloseImportVisual(motif);}finally{finished=true;root.IsHitTestVisible=wasHitTestVisible;}Refresh();status.Text=Locale.Language=="en-US"?"Stored "+ok+(dup>0?" · Skipped "+dup+" duplicate(s)":"")+(bad>0?" · Failed: "+bad:""):"已存入 "+ok+" 个回忆"+(dup>0?" · 跳过重复 "+dup+" 个":"")+(bad>0?" · "+bad+" 个未能存入（格式不支持或文件不可读）":" · 已保存到本机");}
 void OpenFirst(){var list=Visible().Where(x=>!x.External).ToList();if(list.Count>0)Open(list[0],true);else status.Text=Locale.Get("先导入照片或视频，再开始幻灯片。");}
 void Open(Memory m,bool auto){
  if(m.Document){
   string path=lib.PathOf(m);
   if(!File.Exists(path)){status.Text=CategoryText("文件不存在","Missing file");return;}
   new AppleDocumentQuickLook(m,path,()=>OpenExternal(m),()=>RevealInExplorer(m)){Owner=this}.ShowDialog();
   return;
  }
  if(m.Audio){OpenExternal(m);return;}
  new Viewer(lib,Visible().Where(x=>!x.External).ToList(),m,auto){Owner=this}.ShowDialog();}
 void OpenExternal(Memory m){
   string path=lib.PathOf(m);
   if(!(m.Audio?Library.Sounds:Library.Documents).Contains(Path.GetExtension(path).ToLowerInvariant())||!File.Exists(path)){
    status.Text=CategoryText("文件不存在或格式不受支持","Missing or unsupported file");return;
   }
   string ext=Path.GetExtension(path).ToLowerInvariant();
   if(".bat .js .ps1 .sh .py .chm".Split(' ').Contains(ext) &&
      MessageBox.Show(this,CategoryText("此文件可能运行代码。仅在信任来源时继续。","This file may run code. Continue only if you trust its source.")+"\n"+m.Name+ext,"Moment",MessageBoxButton.OKCancel,MessageBoxImage.Warning,MessageBoxResult.Cancel)!=MessageBoxResult.OK)return;
   try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});}
   catch(Exception ex){status.Text=CategoryText("无法打开文件，请检查默认应用。","Check the default app for this file.");AppLog.Write("open",ex);}
 }
}
public partial class Viewer:Window {
 Library lib;List<Memory> items;int index;Grid stage=new Grid{ClipToBounds=true};TextBlock caption,counterLabel;MediaElement video;DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4.5)};bool autoplay;Button play,slideButton;WaveformTrack audioTrack;DispatcherTimer progress=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};bool playing;readonly object preloadLock=new object();readonly Dictionary<string,BitmapImage> preloadCache=new Dictionary<string,BitmapImage>(StringComparer.OrdinalIgnoreCase);
 BitmapImage LoadFullImage(string path){lock(preloadLock){BitmapImage cached;if(preloadCache.TryGetValue(path,out cached))return cached;}var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.UriSource=new Uri(path);image.EndInit();image.Freeze();lock(preloadLock){if(preloadCache.Count>6)preloadCache.Clear();preloadCache[path]=image;}return image;}
 void PreloadNeighbors(){if(items==null||items.Count<2)return;foreach(int offset in new[]{-1,1}){var neighbor=items[(index+offset+items.Count)%items.Count];if(neighbor.Video)continue;string nPath=lib.PathOf(neighbor);lock(preloadLock){if(preloadCache.ContainsKey(nPath))continue;}Task.Run(()=>{try{LoadFullImage(nPath);}catch{}});}}
 static Button ViewerButton(string text,Action action){var b=MainWindow.Button(text,action,false);b.Foreground=UiTheme.Text;b.Height=30;b.Padding=new Thickness(13,0,13,0);b.Margin=new Thickness(2,0,2,0);b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.BorderThickness=new Thickness(0);b.FontSize=12;return b;}
 void UpdateSlideButton(){if(slideButton==null)return;slideButton.Content=Locale.Get(autoplay?"停止轮播":"自动轮播");slideButton.Background=autoplay?MainWindow.AccentTint(44):Brushes.Transparent;slideButton.Foreground=autoplay?MainWindow.AccentTint(255):UiTheme.Text;}
 public Viewer(Library l,List<Memory> list,Memory first,bool auto){
  lib=l;items=list;index=items.IndexOf(first);MainWindow.ModernInputs(this);DesktopChrome.InstallFrameless(this,56);
  Title=Locale.Get("映集 · 查看回忆");Width=1120;Height=780;MinWidth=860;MinHeight=600;DesktopChrome.FitWorkArea(this);
  Background=UiTheme.Brush(UiTheme.IsLight?"#EEF2FA":"#13151B");Foreground=UiTheme.Text;WindowStartupLocation=WindowStartupLocation.CenterOwner;
  var dock=new DockPanel{Margin=new Thickness(0)};Content=dock;
  var topBar=new DockPanel{Height=56,Margin=new Thickness(22,0,14,0)};
  var buttons=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  DockPanel.SetDock(buttons,Dock.Right);topBar.Children.Add(buttons);
  bool en=Locale.Language=="en-US";
  buttons.Children.Add(MainWindow.MakeCaptionButton("M 2,7.5 H 12",en?"Minimize":"最小化",()=>WindowState=WindowState.Minimized,false));
  const string square="M 2.5,2.5 H 11.5 V 11.5 H 2.5 Z";
  var maximize=MainWindow.MakeCaptionButton(square,en?"Maximize":"最大化",()=>WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized,false);
  StateChanged+=(s,e)=>{
   bool full=WindowState==WindowState.Maximized;
   maximize.ToolTip=full?(en?"Restore":"还原"):(en?"Maximize":"最大化");
   ((System.Windows.Shapes.Path)maximize.Content).Data=Geometry.Parse(full?"M 4,2.5 H 11.5 V 10 M 2.5,4.5 H 10 V 12 H 2.5 Z":square);
  };
  buttons.Children.Add(maximize);
  buttons.Children.Add(MainWindow.MakeCaptionButton("M 2.5,2.5 L 11.5,11.5 M 11.5,2.5 L 2.5,11.5",en?"Close":"关闭",()=>Close(),true));
  var headerGrid=new Grid{HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
  headerGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  headerGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  caption=MainWindow.Text("",15,UiTheme.Text);caption.FontWeight=FontWeights.SemiBold;caption.Margin=new Thickness(0);caption.VerticalAlignment=VerticalAlignment.Center;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;
  headerGrid.Children.Add(caption);
  counterLabel=new TextBlock{FontSize=11,FontWeight=FontWeights.Medium,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center};
  var counterPill=new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(10,3,10,3),Margin=new Thickness(16,0,0,0),Background=LiquidGlass.SurfaceBrush(UiTheme.IsLight),BorderBrush=LiquidGlass.RimBrush(UiTheme.IsLight),BorderThickness=new Thickness(1),Child=counterLabel};
  Grid.SetColumn(counterPill,1);headerGrid.Children.Add(counterPill);
  topBar.Children.Add(headerGrid);
  DockPanel.SetDock(topBar,Dock.Top);dock.Children.Add(topBar);

  var bottom=new StackPanel{Margin=new Thickness(24,10,24,16)};DockPanel.SetDock(bottom,Dock.Bottom);dock.Children.Add(bottom);
  bottom.Children.Add(BuildAudioMixer());
  var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  var previous=ViewerButton("←",()=>Move(-1));previous.ToolTip=en?"Previous":"上一个";
  var next=ViewerButton("→",()=>Move(1));next.ToolTip=en?"Next":"下一个";
  previous.FontSize=next.FontSize=18;
  controls.Children.Add(previous);controls.Children.Add(next);
  controls.Children.Add(new Border{Width=1,Height=16,Margin=new Thickness(6,0,6,0),Background=UiTheme.Hairline,VerticalAlignment=VerticalAlignment.Center});
  controls.Children.Add(BuildPhotoTools());
  play=ViewerButton("暂停视频",TogglePlayback);controls.Children.Add(play);
  slideButton=ViewerButton("",()=>{autoplay=!autoplay;UpdateSlideButton();Schedule();});autoplay=auto;UpdateSlideButton();controls.Children.Add(slideButton);

  var controlPill=new Border{HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0),Padding=new Thickness(8,7,8,7),CornerRadius=new CornerRadius(24),Background=LiquidGlass.SurfaceBrush(UiTheme.IsLight),BorderBrush=LiquidGlass.RimBrush(UiTheme.IsLight),BorderThickness=new Thickness(1),Effect=MainWindow.CardShadow(),Child=controls};
  bottom.Children.Add(controlPill);
  stage.Margin=new Thickness(16,0,16,0);dock.Children.Add(stage);
  timer.Tick+=(s,e)=>Move(1);progress.Tick+=(s,e)=>UpdateAudioMixer();progress.Start();PreviewKeyDown+=MainWindow.ClosePreview;KeyDown+=ViewerKeys;
  Closed+=(s,e)=>{timer.Stop();progress.Stop();DisposeAudioMixer();if(video!=null)video.Close();};
  DisplayBrightness.Apply(this,DisplayBrightness.Current);ShowMedia();
 }
 void Schedule(){timer.Stop();if(autoplay&&!items[index].Video)timer.Start();}
 void Move(int direction){index=(index+direction+items.Count)%items.Count;ShowMedia();}
 void ShowMedia(){if(video!=null){video.Close();video=null;}stage.Children.Clear();photoSurface=null;var m=items[index];photoTools.Visibility=m.Video?Visibility.Collapsed:Visibility.Visible;slideButton.Visibility=m.Video?Visibility.Collapsed:Visibility.Visible;ResetAudioMixer(m);caption.Text=m.Name;if(counterLabel!=null)counterLabel.Text=(index+1)+" / "+items.Count;play.Visibility=m.Video?Visibility.Visible:Visibility.Collapsed;try{if(m.Video){string path=lib.PathOf(m);video=new MediaElement{Source=new Uri(path),LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Stretch=Stretch.Uniform,Volume=OriginalVolume};video.MediaOpened+=(s,e)=>{if(video.NaturalDuration.HasTimeSpan)SetAudioDuration(video.NaturalDuration.TimeSpan.TotalSeconds);};video.MediaEnded+=(s,e)=>{PauseAddedTracks();if(autoplay)Move(1);else{playing=false;play.Content=Locale.Get("播放视频");}};video.MediaFailed+=(s,e)=>{stage.Children.Clear();stage.Children.Add(MainWindow.Text((Locale.Language=="en-US"?"Cannot play this video. Try MP4 (H.264).\n":"无法播放该视频。建议使用 MP4（H.264）格式。\n")+e.ErrorException.Message,16,UiTheme.Text));};stage.Children.Add(video);video.Play();playing=true;play.Content=Locale.Get("暂停视频");}else{var image=LoadFullImage(lib.PathOf(m));photoSurface=new PhotoZoomSurface(image);var zoomPhoto=photoSurface;zoomPhoto.Changed+=()=>{zoomLabel.Text=Math.Round(zoomPhoto.Scale*100)+"%";};stage.Children.Add(photoSurface);PreloadNeighbors();}}catch(Exception ex){stage.Children.Add(MainWindow.Text((Locale.Language=="en-US"?"Cannot open file: ":"文件无法打开：")+ex.Message,16,UiTheme.Text));}if(Interaction.Enabled)stage.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(140)));Schedule();}
 internal static void VerifyPhotoFit(string root,string sample){var library=new Library(Path.Combine(root,"ViewerFillLibrary"));var memory=library.Import(sample);var viewer=new Viewer(library,new List<Memory>{memory},memory,false);try{var image=viewer.photoSurface;if(image==null||!image.ClipToBounds||!viewer.stage.ClipToBounds)throw new Exception("Missing photo surface or viewport clipping");SettingsVerification.Render(viewer,1200,820,Path.Combine(root,"viewer-photo-fit.png"));
 if(image.ActualWidth<=0||image.ActualHeight<=0||Math.Abs(image.Scale-Math.Min(image.ActualWidth/image.Source.PixelWidth,image.ActualHeight/image.Source.PixelHeight))>.00001)throw new Exception("Viewer must open the full photo at fit scale");
 }finally{viewer.Close();}File.WriteAllText(Path.Combine(root,"viewer-fit-tests.txt"),"PASS: photo viewer opens at the largest scale showing the entire image.");}
}
public class Program {
 static int reporting;
 static void ReportFailure(Exception error){
  Environment.ExitCode=1;
  if(System.Threading.Interlocked.Exchange(ref reporting,1)!=0)return;
  string log=null;
  foreach(bool fallback in new[]{false,true}){
   try{
    string dir=fallback?Path.Combine(Path.GetTempPath(),"Moment"):Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Library");
    Directory.CreateDirectory(dir);
    string path=Path.Combine(dir,"startup-error.log");
    File.AppendAllText(path,DateTime.Now.ToString("O")+" "+error+Environment.NewLine);
    log=path;break;
   }catch{}
  }
  try{MessageBox.Show("??????????????\n"+error.Message+"\n"+(log==null?"???????????????":"?????"+log),"??",MessageBoxButton.OK,MessageBoxImage.Error);}catch{}
 }
 static void RunDesktop(){
  AppDomain.CurrentDomain.UnhandledException+=(s,e)=>ReportFailure(e.ExceptionObject as Exception??new Exception("????"));
  var app=new Application();
  app.DispatcherUnhandledException+=(s,e)=>{e.Handled=true;ReportFailure(e.Exception);app.Shutdown(1);};
  string root=SystemOptions.ResolveLibrary();
  string key=Path.GetFullPath(root).TrimEnd('\\','/').ToUpperInvariant();
  using(var sha=System.Security.Cryptography.SHA256.Create())
   key=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(key)));
  bool first;
  using(var instance=new System.Threading.Mutex(false,@"Local\Moment-"+key,out first)){
   using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\MomentWake-"+key)){
    if(!first){wake.Set();return;}
    var window=new MainWindow(new Library(root));window.SetupTray();
    var waiter=System.Threading.ThreadPool.RegisterWaitForSingleObject(wake,(state,timeout)=>{
     if(!window.Dispatcher.HasShutdownStarted)window.Dispatcher.BeginInvoke(new Action(window.RestoreFromTray));
    },null,-1,false);
    try{Environment.ExitCode=app.Run(window);}finally{waiter.Unregister(null);}
   }
  }
 }
 [STAThread]public static void Main(string[] args){try{if(args.Length>1&&args[0]=="--trash-test"){try{Library.TestTrash(args[1]);}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"trash-error.txt"),ex.ToString());Environment.ExitCode=1;}return;}if(args.Length>0&&args[0]=="--project-test"){try{MainWindow.VerifyProjects(args[1]);}catch(Exception ex){File.WriteAllText(Path.Combine(args[1],"project-error.txt"),ex.ToString());Environment.ExitCode=1;}return;}if(args.Length>0&&args[0]=="--tags-test"){try{MainWindow.VerifyTags(Path.GetFullPath(args[1]));}catch(Exception error){File.WriteAllText(Path.Combine(args[1],"tags-error.txt"),error.ToString());Environment.ExitCode=1;}return;}if(args.Length>0&&args[0]=="--photo-test"){MainWindow.VerifyPhotoInspector(args[1]);return;}if(args.Length>0&&args[0]=="--opening-test"){OpeningVerification.Run(args[1]);return;}if(args.Length>0&&args[0]=="--debug-test"){WindowsDebugVerification.Run(args[1]);return;}if(args.Length>0&&args[0]=="--folder-test"){MainWindow.VerifyFolders(args[1]);MainWindow.VerifyUnifiedDesign(Path.Combine(args[1],"Design"));MainWindow.VerifyVisualModes(Path.Combine(args[1],"VisualModes"));return;}if(args.Length>0&&args[0]=="--category-test"){MainWindow.VerifyCategories(args[1]);return;}if(args.Length>0&&args[0]=="--scrollbar-test"){ScrollbarAutoHide.Verify(args[1]);return;}if(args.Length>0&&args[0]=="--export-brand"){BrandMark.Export(args[1]);return;}if(args.Length>0&&args[0]=="--self-test"){SelfTest(args[1]);return;}RunDesktop();}catch(Exception ex){if(args.Length>1&&(args[0]=="--photo-test"||args[0]=="--opening-test"||args[0]=="--debug-test"||args[0]=="--scrollbar-test"||args[0]=="--category-test"||args[0]=="--folder-test"||args[0]=="--self-test")){File.WriteAllText(Path.Combine(args[1],args[0]=="--photo-test"?"photo-error.txt":args[0]=="--opening-test"?"opening-error.txt":args[0]=="--debug-test"?"debug-error.txt":args[0]=="--self-test"?"self-error.txt":args[0]=="--folder-test"?"folder-error.txt":args[0]=="--category-test"?"category-error.txt":"scrollbar-error.txt"),ex.ToString());Environment.ExitCode=1;return;}MessageBox.Show(ex.Message,"映集无法启动");}}
 static void SelfTest(string root){GpuAdapter.Verify(Path.Combine(root,"GpuTest"));Directory.CreateDirectory(root);string sample=Path.Combine(root,"sample.png");var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){dc.DrawRectangle(Brushes.DarkOliveGreen,null,new Rect(0,0,640,400));dc.DrawEllipse(Brushes.PaleGoldenrod,null,new Point(440,110),45,45);}var bmp=new RenderTargetBitmap(640,400,96,96,PixelFormats.Pbgra32);bmp.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var stream=System.IO.File.Create(sample))encoder.Save(stream);var lib=new Library(Path.Combine(root,"Library"));var m=lib.Import(sample);if(m==null||!System.IO.File.Exists(lib.PathOf(m)))throw new Exception("Import failed");m.Favorite=true;lib.Save();var reloaded=new Library(lib.Root);if(reloaded.Items.Count!=lib.Items.Count||!reloaded.Items.Last().Favorite)throw new Exception("Persistence failed");if(lib.Import(Path.Combine(root,"unsupported.xyz"))!=null)throw new Exception("Format filter failed");foreach(double seconds in new[]{.5,1.1,1.8,2.4,OpeningEffect.ScatterStart,3.6,4.3,4.75,OpeningEffect.Duration}){var effect=new OpeningEffect();effect.Measure(new Size(1000,650));effect.Arrange(new Rect(0,0,1000,650));effect.Preview(seconds);effect.UpdateLayout();var frame=new RenderTargetBitmap(1000,650,96,96,PixelFormats.Pbgra32);frame.Render(effect);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));using(var output=System.IO.File.Create(Path.Combine(root,"opening-"+seconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+".png")))png.Save(output);}var window=new MainWindow(reloaded);window.Measure(new Size(1200,820));window.Arrange(new Rect(0,0,1200,820));window.UpdateLayout();System.IO.File.WriteAllText(Path.Combine(root,"test-results.txt"),"PASS: image import, copied media, favorites, XML persistence, unsupported format rejection, WPF layout.\r\nVideo playback requires interactive manual verification.");window.Close();SettingsVerification.Run(Path.Combine(root,"SettingsTest"),sample);SystemVerification.Run(Path.Combine(root,"SystemTest"),sample);RemoveDialog.Preview(root,sample);RemovalEffect.Verify(root,sample);MainWindow.VerifyCarousel(Path.Combine(root,"CarouselTest"),sample);Viewer.VerifyPhotoFit(root,sample);WaveformTrack.Verify(root);Viewer.VerifyAudioMixer(root);PhotoZoomSurface.Verify(root,sample);FeatureVerification.Run(root);var gallery=SettingsWindow.LoadImage(Path.Combine(root,"SettingsTest","modern-chinese-preview.png"));foreach(double seconds in new[]{3.6,4.3,4.75,OpeningEffect.Duration}){var canvas=new Grid{Width=1000,Height=650};canvas.Children.Add(new Image{Source=gallery,Stretch=Stretch.Fill});var animation=new OpeningEffect();animation.Preview(seconds);canvas.Children.Add(animation);canvas.Measure(new Size(1000,650));canvas.Arrange(new Rect(0,0,1000,650));canvas.UpdateLayout();var preview=new RenderTargetBitmap(1000,650,96,96,PixelFormats.Pbgra32);preview.Render(canvas);var encoded=new PngBitmapEncoder();encoded.Frames.Add(BitmapFrame.Create(preview));using(var stream=System.IO.File.Create(Path.Combine(root,"opening-scene-"+seconds.ToString("0.0",System.Globalization.CultureInfo.InvariantCulture)+".png")))encoded.Save(stream);}}
}

}