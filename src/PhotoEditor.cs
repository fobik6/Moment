using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Moment {
 public partial class MainWindow {
  void EditPhoto(Memory photo){
   if(!photo.IsPhoto||removing||importing)return;
   new PhotoEditor(lib.PathOf(photo),photo.Name,preferences){Owner=this}.ShowDialog();
  }
 }
 public partial class Viewer {
  void EditCurrentPhoto(){
   timer.Stop();
   try{new PhotoEditor(lib.PathOf(items[index]),items[index].Name,Preferences.Load(lib.Root)){Owner=this}.ShowDialog();}
   finally{Schedule();}
  }
 }
 internal sealed class PhotoEditor:Window {
  readonly Preferences prefs;
  readonly string name;
  readonly Image image=new Image{Stretch=Stretch.Uniform};
  readonly StackPanel tools=new StackPanel();
  readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center};
  readonly Slider[] sliders=new Slider[4];
  readonly ComboBox crop=new ComboBox{ItemsSource=new[]{"原始比例","1 : 1","4 : 3","3 : 4","16 : 9","9 : 16"},SelectedIndex=0};
  readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
  readonly Button save;
  BitmapSource original,working,small;
  int turns;
  bool mirror,closed,comparing;
  PhotoRestorer service;
  Button ActionButton(string label,Action action){
   var b=MainWindow.Button(label,action,false);b.Margin=new Thickness(0,3,4,3);return b;
  }
  void Heading(string label){
   var t=MainWindow.Text(label,14,UiTheme.Text);t.FontWeight=FontWeights.SemiBold;t.Margin=new Thickness(0,12,0,6);tools.Children.Add(t);
  }
  internal PhotoEditor(string path,string title,Preferences settings){
   prefs=settings;name=title;Title="照片编辑";Width=1040;Height=740;MinWidth=740;MinHeight=530;DesktopChrome.FitWorkArea(this);
   WindowStartupLocation=WindowStartupLocation.CenterOwner;FontFamily=new FontFamily("Microsoft YaHei UI");
   Foreground=UiTheme.Text;Background=prefs.Material.Backdrop(UiTheme.Brush(UiTheme.DefaultBackground).Color,false);
   MainWindow.ModernInputs(this);DesktopChrome.InstallFrameless(this,44,prefs.Material.Radius);
   var panel=new DockPanel{Margin=new Thickness(18,6,18,14)};Content=panel;
   var top=new DockPanel{Height=40};DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
   var close=MainWindow.MakeCaptionButton("M2,2 L12,12 M12,2 L2,12","关闭",Close,true);
   DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
   var header=MainWindow.Text("修图   ·   "+title,16,UiTheme.Text);header.VerticalAlignment=VerticalAlignment.Center;header.TextTrimming=TextTrimming.CharacterEllipsis;top.Children.Add(header);
   var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
   save=MainWindow.Button("另存副本",SaveCopy,true);DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);footer.Children.Add(status);
   var side=new Border{Width=266,Margin=new Thickness(14,0,0,0),Padding=new Thickness(16,4,12,12),Child=new ScrollViewer{Content=tools,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}};
   prefs.Material.Apply(side,false);DockPanel.SetDock(side,Dock.Right);panel.Children.Add(side);
   panel.Children.Add(new Border{Background=UiTheme.Sunken,CornerRadius=new CornerRadius(16),Padding=new Thickness(12),Child=image});
   Heading("构图");
   var row=new WrapPanel();tools.Children.Add(row);
   row.Children.Add(ActionButton("右转 90°",()=>{turns=(turns+1)%4;Update();}));
   row.Children.Add(ActionButton("水平翻转",()=>{mirror=!mirror;Update();}));
   tools.Children.Add(MainWindow.Text("居中裁剪",12,UiTheme.Muted));tools.Children.Add(crop);
   crop.SelectionChanged+=(s,e)=>Queue();
   Heading("色彩与光线");
   var labels=new[]{"亮度","对比度","饱和度","色温"};
   for(int i=0;i<4;i++){
    var label=MainWindow.Text(labels[i],12,UiTheme.Text);tools.Children.Add(label);
    var slider=new Slider{Minimum=-100,Maximum=100,Margin=new Thickness(0,3,0,7),TickFrequency=1,IsSnapToTickEnabled=true};
    string caption=labels[i];slider.ValueChanged+=(s,e)=>{label.Text=caption+"   "+slider.Value.ToString("+0;-0;0");Queue();};
    sliders[i]=slider;tools.Children.Add(slider);
   }
   Heading("本地处理");
   tools.Children.Add(ActionButton("降噪与细节增强",()=>EnhanceLocal(false)));
   tools.Children.Add(ActionButton("老照片 · 2× 超分辨率",()=>EnhanceLocal(true)));
   Heading("AI 照片修复");
   tools.Children.Add(ActionButton("老照片增强",()=>Repair(false)));
   tools.Children.Add(ActionButton("划痕与破损修复",()=>Repair(true)));
   var compare=ActionButton("查看原图",()=>{});compare.Click+=(s,e)=>{comparing=!comparing;compare.Content=comparing?"返回编辑":"查看原图";Update();};
   tools.Children.Add(compare);
   tools.Children.Add(ActionButton("恢复原始照片",()=>{comparing=false;compare.Content="查看原图";SetSource(original);status.Text="已恢复原图";}));
   delay.Tick+=(s,e)=>Update();
   Closed+=(s,e)=>{closed=true;delay.Stop();if(service!=null)service.Stop();};
   Busy(true,"正在加载原图…");
   Loaded+=async(s,e)=>{
    try{original=await Task.Run(()=>LocalPhoto.Load(path));
     if(!closed){SetSource(original);Busy(false,"本机编辑 · 保存为 PNG 副本，原图保持不变");}}
    catch(Exception ex){
     AppLog.Write("photo-editor-load",ex);
     status.Text=ex is FileNotFoundException?"原图已移动或删除。":ex is UnauthorizedAccessException?"没有读取原图的权限。":"无法生成照片预览，请检查图片格式或可用内存。";
    }
   };
  }
  void Busy(bool busy,string text){tools.IsEnabled=save.IsEnabled=!busy;status.Text=text;}
  void SetSource(BitmapSource source){
   working=source;small=PhotoAdjustments.Preview(source);
   turns=0;mirror=false;crop.SelectedIndex=0;foreach(var s in sliders)s.Value=0;Update();
  }
  PhotoAdjustments Options(){
   return new PhotoAdjustments{Turns=turns,Mirror=mirror,Ratio=new[]{0,1,4.0/3,3.0/4,16.0/9,9.0/16}[Math.Max(0,crop.SelectedIndex)],
    Light=sliders[0].Value,Contrast=sliders[1].Value,Saturation=sliders[2].Value,Warmth=sliders[3].Value};
  }
  void Queue(){delay.Stop();delay.Start();}
  void Update(){delay.Stop();if(small!=null)image.Source=comparing?original:Options().Render(small);}
  async void SaveCopy(){
   if(comparing){status.Text="请先返回编辑，确认副本效果。";return;}
   var dlg=new Microsoft.Win32.SaveFileDialog{FileName=name+"-修图.png",Filter="PNG 图片|*.png",DefaultExt=".png",OverwritePrompt=false};
   if(dlg.ShowDialog(this)!=true)return;
   var path=dlg.FileName;var opts=Options();var source=working;
   Busy(true,"正在保存…");
   try{
    await Task.Run(()=>{
     using(var buffer=new MemoryStream()){
      PhotoAdjustments.Encode(opts.Render(source),buffer);
      using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write))buffer.WriteTo(f);
     }
    });
    Busy(false,"已保存到 "+path);
   }catch{Busy(false,"未保存。请使用新的文件名，并检查文件夹权限和磁盘空间。");}
  }
  async void EnhanceLocal(bool upscale){
   if(comparing){status.Text="请先返回编辑。";return;}
   var source=working;var options=Options();
   if(upscale&&(long)working.PixelWidth*working.PixelHeight>12000000){status.Text="两倍超分辨率支持 1200 万像素以内的原图。";return;}
   Busy(true,"正在本机降噪并增强细节，照片不会上传…");
   try{
    var result=await Task.Run(()=>LocalPhoto.Enhance(options.Render(source),upscale));
    if(!closed){SetSource(result);Busy(false,"本地增强完成 · "+result.PixelWidth+" × "+result.PixelHeight+" · 可另存副本");}
   }catch{Busy(false,"本地增强未完成，请检查 Python、OpenCV 和可用内存。");}
  }
  async void Repair(bool damage){
   if(comparing){status.Text="请先返回编辑。";return;}
   try{service=new PhotoRestorer(prefs);}catch{status.Text="请在设置 → AI 模型中填写图像编辑接口与模型。";return;}
   if(!service.Endpoint.IsLoopback&&string.IsNullOrWhiteSpace(prefs.ApiKey)){status.Text="请先在设置 → AI 模型中填写 API Key 和照片修复模型。";return;}
   var notice="将当前编辑的照片发送至 "+service.Endpoint.Host+"，使用 "+prefs.ImageEditModel+" 修复。服务可能收费，生成的细节可能与原貌不同。是否继续？";
   if(MessageBox.Show(this,notice,"确认发送照片",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   var opts=Options();var source=working;var api=service;
   Busy(true,"AI 正在修复，关闭窗口可停止等待…");
   try{
    var result=await Task.Run(()=>api.Repair(opts.Render(source),damage));
    if(!closed){SetSource(result);Busy(false,"AI 修复预览 · "+result.PixelWidth+" × "+result.PixelHeight+" · 请核对面部和细节后另存");}
   }catch(IOException ex){Busy(false,"修复未完成："+ex.Message);
   }catch{Busy(false,"修复失败，接口需支持 images/edits 并返回 b64_json 图片。");}
  }
 }
}
