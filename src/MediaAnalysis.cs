using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading.Tasks;
namespace Moment {
 public partial class MainWindow {
  void MediaAnalysis(){
   if(importing||removing)return;
   string caption=CategoryText("\u641c\u7d22\u4e0e\u5a92\u4f53\u5206\u6790","Search and media analysis");
   var w=new Window{Owner=this,Title=caption,Width=640,Height=580,MinWidth=500,MinHeight=400,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,Foreground=UiTheme.Text,
    Background=preferences.Material.Backdrop(Ink.Color,false)};
   ModernInputs(w);DesktopChrome.InstallFrameless(w,46,preferences.Material.Radius);
   var layout=new DockPanel{Margin=new Thickness(20,10,20,20)};w.Content=layout;
   var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);layout.Children.Add(top);
   var titleBar=new DockPanel{Height=36};top.Children.Add(titleBar);
   var close=MakeCaptionButton("M2,2 L12,12 M12,2 L2,12","关闭",w.Close,true);
   DockPanel.SetDock(close,Dock.Right);titleBar.Children.Add(close);titleBar.Children.Add(Text(caption,18,UiTheme.Text));
   var mode=new ComboBox{ItemsSource=new[]{"重复文件检测","相似人脸分组","照片与视频识别","音频转文字","语义搜索",CategoryText("\u540d\u79f0\u4e0e\u6807\u7b7e\u641c\u7d22","Search names and tags"),"媒体库健康体检","后台任务与增量索引"},SelectedIndex=5,Margin=new Thickness(0,12,0,8)};
   top.Children.Add(mode);
   var page=new ComboBox{Margin=new Thickness(0,0,0,8)};
   top.Children.Add(page);
   var query=new TextBox{Text=libraryQuery??"",Padding=new Thickness(8),Margin=new Thickness(0,0,0,8),MaxLength=240};
   top.Children.Add(query);
   var hint=new TextBlock{Foreground=UiTheme.Text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)};top.Children.Add(hint);
   var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);layout.Children.Add(footer);
   var run=Button("开始分析",()=>{},true);DockPanel.SetDock(run,Dock.Right);footer.Children.Add(run);
   var note=new TextBlock{Foreground=UiTheme.Text,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};footer.Children.Add(note);
   var results=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
    Foreground=UiTheme.Text,Background=Brushes.Transparent,BorderThickness=new Thickness(0),Padding=new Thickness(12)};
   var surface=new Border{Child=results};preferences.Material.Apply(surface,false);layout.Children.Add(surface);
   bool cloud=preferences.AiProvider=="api";
   var all=lib.Items.ToList();
   if(selectedIds.Count>0)all=all.Where(x=>selectedIds.Contains(x.Id)).ToList();
   else try{
    var music=new MusicLibrary(lib.Root);
    all.AddRange(music.Items.Select(m=>new Memory{Audio=true,Name=m.Name,File=m.File,Id=m.Id}));
   }catch(IOException){note.Text="音乐索引不可用";}
   var options=new[]{"duplicates","faces","vision","audio","search","","health","tasks"};
   Memory[] batch=null;string endpoint=null;AiJob active=null;
   bool rebuilding=false;
   Action update=()=>{
    int k=mode.SelectedIndex;
    query.Visibility=(k==4||k==5)?Visibility.Visible:Visibility.Collapsed;
    results.Clear();note.Text="";run.IsEnabled=true;
    if(k==5){
     page.Visibility=Visibility.Collapsed;
     hint.Text=CategoryText("\u672c\u5730\u641c\u7d22\u540d\u79f0\u4e0e\u6807\u7b7e\uff0c\u6309 Enter \u5728\u5f53\u524d\u89c6\u56fe\u67e5\u770b\u7ed3\u679c\u3002","Search names and tags locally. Press Enter to apply to the current view.");
     run.Content=CategoryText("\u67e5\u770b\u7ed3\u679c","Show results");
     var scopeItems=CategoryScope().AsEnumerable();
     if(!string.IsNullOrWhiteSpace(query.Text))scopeItems=SearchTagsAndNames(scopeItems,query.Text.Trim());
     var names=scopeItems.Take(61).Select(x=>x.Name).ToArray();
     results.Text=names.Length==0?CategoryText("\u65e0\u5339\u914d\u9879","No matches"):string.Join("\r\n",names.Take(60))+(names.Length>60?"\r\n...":"");
     return;
    }
    var candidates=all.Where(m=>k==1?m.IsPhoto:k==2?m.IsPhoto||m.Video:k==3?m.Audio:true).ToArray();
    batch=candidates;
    string scope=selectedIds.Count>0?"已选":"全库";
    string text=new[]{"本机按文件大小、头尾指纹、SHA-256 与感知哈希核对，增量缓存提速，只列出结果，不删除文件。","本机按正脸复合特征分组并持久化缓存，结果可能误分，不判断身份。","将发送照片缩略图或每段视频最多 4 张抽帧，需要视觉模型。","将发送完整音频到 API 进行语音转写，使用 whisper-1，超过 24 MB 跳过。","输入要找的内容。已配置模型时发送名称/标签，未配置时本机离线检索文档正文(FTS5)、EXIF、标签与主色调。","","本机扫描死链、孤儿文件、损坏图片、重复空间占用，并自动清理失效索引缓存与压缩数据库（不删除任何素材）。","将全库照片特征（dHash/EXIF）与文档 FTS5 索引加入持久化后台任务队列，关闭窗口也会继续执行并支持断点续传。"}[k];
    if(k>=2&&k<=4){
     endpoint=null;
     try{
      string url=(k==3||cloud?preferences.ApiBaseUrl:preferences.LocalLlmEndpoint).Trim().TrimEnd('/');
      if(string.IsNullOrWhiteSpace(url))throw new UriFormatException();
      if(url.EndsWith("/chat/completions"))url=url.Substring(0,url.Length-17);
      var uri=new Uri(url+(k==3?"/audio/transcriptions":"/chat/completions"));
      endpoint=uri.AbsoluteUri;text+=" 目标 "+uri.Host+"，可能收费。";
     }catch{
      if(k==4){text="未配置外部模型，将使用本机离线全文与语义检索（支持文档正文 FTS5、EXIF、中英文同义词、标签与主色调）。";}
      else{text+=" 请检查模型地址。";run.IsEnabled=false;}
     }
    }
    bool paged=(k==2||k==3)&&candidates.Length>12;
    page.Visibility=paged?Visibility.Visible:Visibility.Collapsed;
    if(paged)batch=candidates.Skip(Math.Max(0,page.SelectedIndex)*12).Take(12).ToArray();
    if(batch.Length==0&&k!=6&&k!=7)run.IsEnabled=false;
    hint.Text=scope+" · "+batch.Length+" 项   "+text;
    run.Content=k<2?"开始分析":(k==6?"开始体检":(k==7?"启动后台索引":(k==4&&endpoint==null?"离线语义搜索":"确认发送")));
    results.Text=string.Join("\r\n",batch.Take(60).Select(x=>x.Name+Path.GetExtension(x.File)))+(batch.Length>60?"\r\n…":"");
   };
   string localQuery=query.Text,semanticQuery="";
   int previousMode=5;
   mode.SelectionChanged+=(s,e)=>{
    if(previousMode==5)localQuery=query.Text;
    if(previousMode==4)semanticQuery=query.Text;
    previousMode=mode.SelectedIndex;
    query.Text=previousMode==5?localQuery:semanticQuery;
    rebuilding=true;
    int count=all.Count(m=>mode.SelectedIndex==3?m.Audio:m.IsPhoto||m.Video);
    page.ItemsSource=Enumerable.Range(0,(count+11)/12).Select(i=>"本次发送第 "+(i*12+1)+" – "+Math.Min(count,(i+1)*12)+" 项").ToArray();
    page.SelectedIndex=count>0?0:-1;
    rebuilding=false;update();
   };
   page.SelectionChanged+=(s,e)=>{if(!rebuilding)update();};update();
   var delay=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
   delay.Tick+=(s,e)=>{delay.Stop();if(mode.SelectedIndex==5)update();};
   query.TextChanged+=(s,e)=>{delay.Stop();if(mode.SelectedIndex==5)delay.Start();};
   Action applySearch=()=>{libraryQuery=query.Text.Trim();w.Close();Refresh();};
   query.KeyDown+=(s,e)=>{if(mode.SelectedIndex==5 && e.Key==System.Windows.Input.Key.Enter){e.Handled=true;applySearch();}};
   w.ContentRendered+=(s,e)=>{query.Focus();query.SelectAll();};
   var clear=Button(CategoryText("\u6e05\u9664\u641c\u7d22","Clear search"),()=>{query.Clear();applySearch();},false);
   footer.Children.Insert(1,clear);DockPanel.SetDock(clear,Dock.Right);
   mode.SelectionChanged+=(s,e)=>clear.Visibility=mode.SelectedIndex==5?Visibility.Visible:Visibility.Collapsed;
   w.Closed+=(s,e)=>delay.Stop();
   w.Closed+=(s,e)=>{if(active!=null)active.Cancel();};
   run.Click+=async(s,e)=>{
    if(active!=null){active.Cancel();return;}
    int k=mode.SelectedIndex;
    if(k==5){applySearch();return;}
    if(k==4&&string.IsNullOrWhiteSpace(query.Text)){note.Text="请先输入搜索词";return;}
    var job=new AiJob();active=job;
    page.IsEnabled=mode.IsEnabled=query.IsEnabled=false;run.Content="停止";note.Text="正在处理…";
    try{
     var files=batch.Select(x=>new{path=lib.PathOf(x),name=x.Name,kind=x.IsPhoto?"photo":x.Video?"video":x.Audio?"audio":"document",
      tags=lib.Categories.Where(c=>x.TagIds.Contains(c.Id)).Select(c=>c.Name).ToArray()}).ToArray();
     if(k==7){
      await Task.Run(()=>BackendService.PostJson("/tasks/enqueue",new{kind="index_all",payload=new{files,root=lib.Root}}));
      var listJson=await Task.Run(()=>BackendService.GetJson("/tasks"));
      if(!w.IsVisible)return;
      var dict=new JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(listJson);
      var arr=dict["tasks"] as System.Collections.IEnumerable;
      var items=arr==null?Enumerable.Empty<System.Collections.Generic.Dictionary<string,object>>():arr.OfType<System.Collections.Generic.Dictionary<string,object>>();
      results.Text=string.Join("\r\n\r\n",items.Select(t=>
       "["+t["status"]+"] "+t["kind"]+" ("+t["cursor"]+"/"+t["total"]+")  #"+t["id"]+"\r\n"+t["message"]));
      note.Text="后台增量索引已入队，可安全关闭窗口，任务将在后台持续运行";
      return;
     }
     var request=new{task="media",mode=options[k],url=k<=4?endpoint:null,query=query.Text,files,root=lib.Root,repair=true,
      key=k>=2&&k<=4&&(cloud||k==3)?preferences.ApiKey:null,model=cloud?preferences.ApiModel:preferences.LocalLlmModel};
     var bytes=await Task.Run(()=>job.Run(request));
     if(!w.IsVisible)return;
     var rows=new JavaScriptSerializer{MaxJsonLength=32000000}.Deserialize<object[][]>(Encoding.UTF8.GetString(bytes));
     results.Text=string.Join("\r\n\r\n",rows.Select(row=>{int idx=Convert.ToInt32(row[0]);if(idx<0||idx>=files.Length)return "【体检总览】\r\n"+row[1];var f=files[idx];return f.name+"   ·   "+Path.GetFileName(f.path)+"\r\n"+row[1];}));
     note.Text=rows.Length==0?"未找到匹配项":(k==6?"媒体库健康体检完成 · 可选中文字复制":rows.Length+" 条结果 · 可选中文字复制");
    }catch(Exception ex){note.Text=ex is IOException?ex.Message:"分析已停止或服务不可用";}
    finally{active=null;page.IsEnabled=mode.IsEnabled=query.IsEnabled=true;run.Content=k<2?"重新分析":(k==6?"再次体检":(k==7?"刷新 / 再次入队":(k==4&&endpoint==null?"离线语义搜索":"再次发送")));}
   };
   w.ShowDialog();
  }
 }
}
