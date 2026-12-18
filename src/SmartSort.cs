using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
 internal sealed class SortAgent {
  readonly Preferences settings;
  readonly Uri endpoint;
  readonly bool cloud;
  readonly AiJob job=new AiJob();
  public void Cancel(){job.Cancel();}
  public SortAgent(Preferences p){
   settings=p;cloud=p.AiProvider=="api";
   string url=(cloud?p.ApiBaseUrl:p.LocalLlmEndpoint).Trim().TrimEnd('/');
   endpoint=new Uri(url+(url.EndsWith("/chat/completions")?"":"/chat/completions"));
   if(endpoint.UserInfo!="" || (endpoint.Scheme!="https" && !(endpoint.IsLoopback && endpoint.Scheme=="http")))throw new ArgumentException();
  }
  public string Host {get{return endpoint.Host;}}
  static string Kind(Memory m){return m.Document?"document":m.Audio?"audio":m.Video?"video":"photo";}
  public string[] Sort(Memory[] batch,string instruction){
   var files=batch.Select(m=>new{kind=Kind(m),name=m.Name+Path.GetExtension(m.File)}).ToArray();
   var bytes=job.Run(new{task="sort",url=endpoint.AbsoluteUri,key=cloud?settings.ApiKey:null,
    model=cloud?settings.ApiModel:settings.LocalLlmModel,instruction,files});
   var tags=new JavaScriptSerializer().Deserialize<string[]>(Encoding.UTF8.GetString(bytes));
   if(tags==null||tags.Length!=files.Length||tags.Any(tag=>string.IsNullOrWhiteSpace(tag)||tag.Length>32||tag.Any(char.IsControl)))throw new InvalidDataException();
   return tags;
  }
 }
 public partial class MainWindow {
  async void StartSmartSort(){
   if(importing||removing)return;
   var scope=Visible();
   var batch=scope.Where(m=>selectedIds.Count>0?selectedIds.Contains(m.Id):m.TagIds.Count==0).Take(24).ToArray();
   if(batch.Length==0){
    var dlg=new Microsoft.Win32.OpenFileDialog{Multiselect=true,Filter=Library.ImportFilter(),Title="导入到本机后智能整理"};
    if(dlg.ShowDialog(this)!=true)return;
    if(dlg.FileNames.Length>24){status.Text="智能整理一次最多导入 24 项，请分批选择。";return;}
    var before=lib.Items.Select(m=>m.Id).ToList();
    importing=true;
    try{await Import(dlg.FileNames,null);}finally{importing=false;}
    batch=lib.Items.Where(m=>!before.Contains(m.Id)).Take(24).ToArray();
    if(batch.Length==0)return;
   }
   SortAgent agent;
   try{agent=new SortAgent(preferences);}catch{status.Text="请在设置的 AI 模型中检查地址，远程接口需使用 HTTPS。";return;}
   var w=new Window{Owner=this,Title="智能整理",Width=560,Height=490,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Background=preferences.Material.Backdrop(Ink.Color,false),Foreground=UiTheme.Text,FontFamily=FontFamily};
   ModernInputs(w);DesktopChrome.InstallFrameless(w,46,preferences.Material.Radius);w.ResizeMode=ResizeMode.NoResize;
   var panel=new DockPanel{Margin=new Thickness(22,12,22,18)};w.Content=panel;
   var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
   top.Children.Add(Text("智能整理",19,UiTheme.Text));
   var note=Text("本批 "+batch.Length+" 项（每批最多 24 项） · 仅发送整理要求、文件名和类型至 "+agent.Host+"，不上传原文件。",12,UiTheme.Muted);
   note.TextWrapping=TextWrapping.Wrap;note.Margin=new Thickness(0,12,0,10);top.Children.Add(note);
   var input=new TextBox{Text="按项目或主题分类，同一项目的不同素材使用相同标签",MaxLength=300,Padding=new Thickness(9),Margin=new Thickness(0,0,0,10)};
   top.Children.Add(input);
   var bottom=new StackPanel();DockPanel.SetDock(bottom,Dock.Bottom);panel.Children.Add(bottom);
   var info=Text("先预览，再确认添加标签。已有标签会保留。",12,UiTheme.Muted);info.Margin=new Thickness(0,10,0,10);info.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(info);
   var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};bottom.Children.Add(buttons);
   var rows=new StackPanel();var surface=new Border{Padding=new Thickness(12),Child=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
   preferences.Material.Apply(surface,false);panel.Children.Add(surface);
   var fields=batch.Select(m=>{
    var row=new DockPanel{Margin=new Thickness(0,3,0,3)};
    var field=new TextBox{Width=154,Padding=new Thickness(6),MaxLength=32,IsReadOnly=true};
    DockPanel.SetDock(field,Dock.Right);row.Children.Add(field);
    var title=Text(m.Name+Path.GetExtension(m.File),13,UiTheme.Text);title.TextTrimming=TextTrimming.CharacterEllipsis;title.VerticalAlignment=VerticalAlignment.Center;
    row.Children.Add(title);rows.Children.Add(row);return field;
   }).ToArray();
   var cancel=Button("取消",w.Close,false);buttons.Children.Add(cancel);
   var run=Button("识别并分类",()=>{},true);run.Margin=new Thickness(10,0,0,0);buttons.Children.Add(run);
   bool preview=false;
   run.Click+=async(s,e)=>{
    if(!preview){
     run.IsEnabled=input.IsEnabled=false;info.Text="正在识别意图并分派分类任务…";
     try{
      string request=input.Text;
      var tags=await Task.Run(()=>agent.Sort(batch,request));
      if(!w.IsVisible)return;
      for(int i=0;i<fields.Length;i++){fields[i].Text=tags[i];fields[i].IsReadOnly=false;}
      preview=true;run.Content="应用标签";info.Text="可直接修改右侧标签，留空则跳过。";
     }catch{info.Text="未获得有效分类，请检查 AI 模型地址、模型名称、密钥或 JSON 输出。";input.IsEnabled=true;}
     finally{run.IsEnabled=true;}
     return;
    }
    int applied=0;
    try{
     for(int i=0;i<batch.Length;i++){
      var tag=fields[i].Text.Trim();if(tag.Length==0||!lib.Items.Contains(batch[i]))continue;
      var category=lib.Categories.FirstOrDefault(c=>string.Equals(c.Name,tag,StringComparison.OrdinalIgnoreCase))??lib.CreateCategory(tag);
      if(!batch[i].TagIds.Contains(category.Id)){lib.ToggleTag(batch[i],category.Id);applied++;}
     }
     w.Close();Refresh();status.Text="已添加 "+applied+" 个标签关联";
    }catch{Refresh();info.Text="已添加 "+applied+" 项，其余未完成，请检查标签名称和存储空间。";}
   };
   w.Closed+=(s,e)=>agent.Cancel();
   w.ShowDialog();
  }
 }
}
