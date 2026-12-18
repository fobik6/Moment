using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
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
  sealed class EditState {
   public BitmapSource Working;
   public int Turns,CropIndex;
   public bool Mirror;
   public double Light,Contrast,Saturation,Warmth;
   public bool SameAs(EditState o){
    return o!=null&&ReferenceEquals(Working,o.Working)&&Turns==o.Turns&&CropIndex==o.CropIndex&&Mirror==o.Mirror
     &&Math.Abs(Light-o.Light)<0.01&&Math.Abs(Contrast-o.Contrast)<0.01&&Math.Abs(Saturation-o.Saturation)<0.01&&Math.Abs(Warmth-o.Warmth)<0.01;
   }
  }
  public sealed class TonePreset {
   public string Name {get;set;}
   public double Light {get;set;}
   public double Contrast {get;set;}
   public double Saturation {get;set;}
   public double Warmth {get;set;}
   public bool BuiltIn {get;set;}
   public override string ToString(){return Name;}
  }

  readonly Preferences prefs;
  readonly string name;
  readonly Image image=new Image{Stretch=Stretch.Uniform};
  readonly StackPanel tools=new StackPanel();
  readonly TextBlock status=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center};
  readonly Slider[] sliders=new Slider[4];
  readonly ComboBox crop=new ComboBox{ItemsSource=new[]{"原始比例","1 : 1","4 : 3","3 : 4","16 : 9","9 : 16"},SelectedIndex=0};
  readonly ComboBox presetBox=new ComboBox{Margin=new Thickness(0,2,0,6)};
  readonly DispatcherTimer delay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(65)};
  readonly Button save,cancelOp,undoBtn,redoBtn;
  readonly List<EditState> history=new List<EditState>();
  readonly List<TonePreset> presets=new List<TonePreset>();
  int historyIndex=-1;
  BitmapSource original,working,small;
  int turns;
  bool mirror,closed,comparing,suppressHistory;
  PhotoRestorer service;
  CancellationTokenSource activeCts;

  static string PresetPath(){
   string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Moment");
   Directory.CreateDirectory(dir);
   return Path.Combine(dir,"editor-presets.json");
  }

  void LoadPresets(){
   presets.Clear();
   presets.Add(new TonePreset{Name="默认还原",Light=0,Contrast=0,Saturation=0,Warmth=0,BuiltIn=true});
   presets.Add(new TonePreset{Name="胶片暖调",Light=6,Contrast=14,Saturation=-8,Warmth=24,BuiltIn=true});
   presets.Add(new TonePreset{Name="清透日系",Light=14,Contrast=-6,Saturation=-12,Warmth=-10,BuiltIn=true});
   presets.Add(new TonePreset{Name="通透鲜明",Light=8,Contrast=18,Saturation=20,Warmth=4,BuiltIn=true});
   presets.Add(new TonePreset{Name="质感黑白",Light=4,Contrast=24,Saturation=-100,Warmth=0,BuiltIn=true});
   try{
    string p=PresetPath();
    if(File.Exists(p)){
     var custom=new JavaScriptSerializer().Deserialize<List<TonePreset>>(File.ReadAllText(p));
     if(custom!=null)foreach(var c in custom)if(c!=null&&!string.IsNullOrWhiteSpace(c.Name)){c.BuiltIn=false;presets.Add(c);}
    }
   }catch{}
   presetBox.ItemsSource=null;
   presetBox.ItemsSource=presets;
   presetBox.SelectedIndex=0;
  }

  void SaveCustomPresets(){
   try{
    var custom=presets.Where(x=>!x.BuiltIn).ToList();
    File.WriteAllText(PresetPath(),new JavaScriptSerializer().Serialize(custom));
   }catch{}
  }

  Button ActionButton(string label,Action action){
   var b=MainWindow.Button(label,action,false);b.Margin=new Thickness(0,3,4,3);return b;
  }
  void Heading(string label){
   var t=MainWindow.Text(label,14,UiTheme.Text);t.FontWeight=FontWeights.SemiBold;t.Margin=new Thickness(0,12,0,6);tools.Children.Add(t);
  }
  internal PhotoEditor(string path,string title,Preferences settings){
   prefs=settings;name=title;Title="照片编辑";Width=1060;Height=760;MinWidth=760;MinHeight=540;DesktopChrome.FitWorkArea(this);
   WindowStartupLocation=WindowStartupLocation.CenterOwner;FontFamily=new FontFamily("Microsoft YaHei UI");
   Foreground=UiTheme.Text;Background=prefs.Material.Backdrop(UiTheme.Brush(UiTheme.DefaultBackground).Color,false);
   MainWindow.ModernInputs(this);DesktopChrome.InstallFrameless(this,44,prefs.Material.Radius);
   var panel=new DockPanel{Margin=new Thickness(18,6,18,14)};Content=panel;
   var top=new DockPanel{Height=40};DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
   var close=MainWindow.MakeCaptionButton("M2,2 L12,12 M12,2 L2,12","关闭",Close,true);
   DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
   var header=MainWindow.Text("修图   ·   "+title,16,UiTheme.Text);header.VerticalAlignment=VerticalAlignment.Center;header.TextTrimming=TextTrimming.CharacterEllipsis;top.Children.Add(header);
   var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
   save=MainWindow.Button("另存副本",SaveCopy,true);DockPanel.SetDock(save,Dock.Right);footer.Children.Add(save);
   cancelOp=MainWindow.Button("取消处理",CancelActiveWork,false);cancelOp.Visibility=Visibility.Collapsed;cancelOp.Margin=new Thickness(0,0,8,0);
   DockPanel.SetDock(cancelOp,Dock.Right);footer.Children.Add(cancelOp);
   footer.Children.Add(status);
   var side=new Border{Width=276,Margin=new Thickness(14,0,0,0),Padding=new Thickness(16,4,12,12),Child=new ScrollViewer{Content=tools,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled}};
   prefs.Material.Apply(side,false);DockPanel.SetDock(side,Dock.Right);panel.Children.Add(side);
   panel.Children.Add(new Border{Background=UiTheme.Sunken,CornerRadius=new CornerRadius(16),Padding=new Thickness(12),Child=image});

   Heading("历史记录");
   var histRow=new WrapPanel();tools.Children.Add(histRow);
   undoBtn=ActionButton("撤销",Undo);histRow.Children.Add(undoBtn);
   redoBtn=ActionButton("重做",Redo);histRow.Children.Add(redoBtn);
   var holdCompare=ActionButton("按住对比原图",()=>{});
   holdCompare.PreviewMouseLeftButtonDown+=(s,e)=>{if(original==null)return;comparing=true;Update();status.Text="正在对比原图（松开返回编辑）";};
   holdCompare.PreviewMouseLeftButtonUp+=(s,e)=>{if(!comparing)return;comparing=false;Update();status.Text="已返回编辑视图";};
   holdCompare.MouseLeave+=(s,e)=>{if(comparing&&Mouse.LeftButton==MouseButtonState.Pressed){comparing=false;Update();}};
   histRow.Children.Add(holdCompare);

   Heading("构图");
   var row=new WrapPanel();tools.Children.Add(row);
   row.Children.Add(ActionButton("右转 90°",()=>{turns=(turns+1)%4;Update();RecordHistory();}));
   row.Children.Add(ActionButton("水平翻转",()=>{mirror=!mirror;Update();RecordHistory();}));
   tools.Children.Add(MainWindow.Text("居中裁剪",12,UiTheme.Muted));tools.Children.Add(crop);
   crop.SelectionChanged+=(s,e)=>{if(!suppressHistory){Queue();RecordHistory();}};

   Heading("调色预设");
   tools.Children.Add(presetBox);
   var presetRow=new WrapPanel();tools.Children.Add(presetRow);
   presetRow.Children.Add(ActionButton("应用预设",ApplySelectedPreset));
   presetRow.Children.Add(ActionButton("存为预设",SaveCurrentAsPreset));
   presetRow.Children.Add(ActionButton("删除预设",DeleteSelectedPreset));
   LoadPresets();

   Heading("色彩与光线");
   var labels=new[]{"亮度","对比度","饱和度","色温"};
   for(int i=0;i<4;i++){
    var label=MainWindow.Text(labels[i],12,UiTheme.Text);tools.Children.Add(label);
    var slider=new Slider{Minimum=-100,Maximum=100,Margin=new Thickness(0,3,0,7),TickFrequency=1,IsSnapToTickEnabled=true};
    string caption=labels[i];
    slider.ValueChanged+=(s,e)=>{label.Text=caption+"   "+slider.Value.ToString("+0;-0;0");if(!suppressHistory)Queue();};
    slider.PreviewMouseLeftButtonUp+=(s,e)=>{if(!suppressHistory)RecordHistory();};
    slider.KeyUp+=(s,e)=>{if(!suppressHistory)RecordHistory();};
    sliders[i]=slider;tools.Children.Add(slider);
   }

   Heading("本地处理");
   tools.Children.Add(ActionButton("降噪与细节增强",()=>EnhanceLocal(false)));
   tools.Children.Add(ActionButton("老照片 · 2× 超分辨率",()=>EnhanceLocal(true)));
   Heading("AI 照片修复");
   tools.Children.Add(ActionButton("老照片增强",()=>Repair(false)));
   tools.Children.Add(ActionButton("划痕与破损修复",()=>Repair(true)));
   tools.Children.Add(ActionButton("恢复原始照片",()=>{comparing=false;SetSource(original,true);status.Text="已恢复原图";}));

   KeyDown+=(s,e)=>{
    if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Z){Undo();e.Handled=true;}
    else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.Y){Redo();e.Handled=true;}
   };

   delay.Tick+=(s,e)=>Update();
   Closed+=(s,e)=>{closed=true;delay.Stop();CancelActiveWork();};
   Busy(true,"正在加载原图…");
   Loaded+=async(s,e)=>{
    try{original=await Task.Run(()=>LocalPhoto.Load(path));
     if(!closed){SetSource(original,true);Busy(false,"本机编辑 · Ctrl+Z 撤销 · 保存为 PNG 副本，原图保持不变");}}
    catch(Exception ex){
     AppLog.Write("photo-editor-load",ex);
     status.Text=ex is FileNotFoundException?"原图已移动或删除。":ex is UnauthorizedAccessException?"没有读取原图的权限。":"无法生成照片预览，请检查图片格式或可用内存。";
    }
   };
  }

  EditState CaptureState(){
   return new EditState{Working=working,Turns=turns,Mirror=mirror,CropIndex=Math.Max(0,crop.SelectedIndex),
    Light=sliders[0].Value,Contrast=sliders[1].Value,Saturation=sliders[2].Value,Warmth=sliders[3].Value};
  }

  void RecordHistory(){
   if(suppressHistory||working==null)return;
   var st=CaptureState();
   if(historyIndex>=0&&historyIndex<history.Count&&history[historyIndex].SameAs(st))return;
   if(historyIndex<history.Count-1)history.RemoveRange(historyIndex+1,history.Count-historyIndex-1);
   history.Add(st);
   if(history.Count>40){history.RemoveAt(0);}
   historyIndex=history.Count-1;
   UpdateHistoryButtons();
  }

  void ApplyHistoryState(EditState st){
   suppressHistory=true;
   try{
    if(!ReferenceEquals(working,st.Working)){working=st.Working;small=PhotoAdjustments.Preview(working);}
    turns=st.Turns;mirror=st.Mirror;crop.SelectedIndex=st.CropIndex;
    sliders[0].Value=st.Light;sliders[1].Value=st.Contrast;sliders[2].Value=st.Saturation;sliders[3].Value=st.Warmth;
    Update();
   }finally{suppressHistory=false;}
   UpdateHistoryButtons();
  }

  void UpdateHistoryButtons(){
   if(undoBtn!=null)undoBtn.IsEnabled=historyIndex>0;
   if(redoBtn!=null)redoBtn.IsEnabled=historyIndex>=0&&historyIndex<history.Count-1;
  }

  void Undo(){
   if(historyIndex<=0)return;
   historyIndex--;ApplyHistoryState(history[historyIndex]);
   status.Text="已撤销（第 "+(historyIndex+1)+"/"+history.Count+" 步）";
  }

  void Redo(){
   if(historyIndex<0||historyIndex>=history.Count-1)return;
   historyIndex++;ApplyHistoryState(history[historyIndex]);
   status.Text="已重做（第 "+(historyIndex+1)+"/"+history.Count+" 步）";
  }

  void ApplySelectedPreset(){
   var p=presetBox.SelectedItem as TonePreset;
   if(p==null)return;
   suppressHistory=true;
   try{sliders[0].Value=p.Light;sliders[1].Value=p.Contrast;sliders[2].Value=p.Saturation;sliders[3].Value=p.Warmth;Update();}
   finally{suppressHistory=false;}
   RecordHistory();
   status.Text="已应用预设「"+p.Name+"」";
  }

  void SaveCurrentAsPreset(){
   string presetName="自定义 "+(presets.Count(x=>!x.BuiltIn)+1);
   var dlg=new Window{Owner=this,Title="保存调色预设",Width=360,Height=170,ResizeMode=ResizeMode.NoResize,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily,Foreground=UiTheme.Text,
    Background=prefs.Material.Backdrop(UiTheme.Brush(UiTheme.DefaultBackground).Color,false)};
   MainWindow.ModernInputs(dlg);DesktopChrome.InstallFrameless(dlg,36,prefs.Material.Radius);
   var box=new StackPanel{Margin=new Thickness(18,12,18,14)};dlg.Content=box;
   box.Children.Add(MainWindow.Text("输入调色预设名称",14,UiTheme.Text));
   var input=new TextBox{Text=presetName,Margin=new Thickness(0,10,0,12),Padding=new Thickness(8,6,8,6),MaxLength=24};
   box.Children.Add(input);
   var btns=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
   bool ok=false;
   btns.Children.Add(MainWindow.Button("取消",()=>{dlg.Close();},false));
   btns.Children.Add(MainWindow.Button("保存",()=>{ok=true;dlg.Close();},true));
   box.Children.Add(btns);
   dlg.ContentRendered+=(s,e)=>{input.Focus();input.SelectAll();};
   dlg.ShowDialog();
   string finalName=(input.Text??"").Trim();
   if(!ok||finalName.Length==0)return;
   var existing=presets.FirstOrDefault(x=>!x.BuiltIn&&string.Equals(x.Name,finalName,StringComparison.OrdinalIgnoreCase));
   if(existing!=null){existing.Light=sliders[0].Value;existing.Contrast=sliders[1].Value;existing.Saturation=sliders[2].Value;existing.Warmth=sliders[3].Value;}
   else{presets.Add(new TonePreset{Name=finalName,Light=sliders[0].Value,Contrast=sliders[1].Value,Saturation=sliders[2].Value,Warmth=sliders[3].Value,BuiltIn=false});}
   SaveCustomPresets();
   presetBox.ItemsSource=null;presetBox.ItemsSource=presets;presetBox.SelectedIndex=presets.Count-1;
   status.Text="已保存调色预设「"+finalName+"」";
  }

  void DeleteSelectedPreset(){
   var p=presetBox.SelectedItem as TonePreset;
   if(p==null||p.BuiltIn){status.Text="内置预设不可删除，仅可删除自定义预设。";return;}
   presets.Remove(p);SaveCustomPresets();
   presetBox.ItemsSource=null;presetBox.ItemsSource=presets;presetBox.SelectedIndex=0;
   status.Text="已删除预设「"+p.Name+"」";
  }

  void CancelActiveWork(){
   if(activeCts!=null){try{activeCts.Cancel();}catch{}}
   if(service!=null){try{service.Stop();}catch{}}
  }

  void Busy(bool busy,string text,bool cancellable=false){
   tools.IsEnabled=save.IsEnabled=!busy;
   cancelOp.Visibility=busy&&cancellable?Visibility.Visible:Visibility.Collapsed;
   status.Text=text;
   if(!busy)UpdateHistoryButtons();
  }

  void SetSource(BitmapSource source,bool record){
   suppressHistory=true;
   try{
    working=source;small=PhotoAdjustments.Preview(source);
    turns=0;mirror=false;crop.SelectedIndex=0;foreach(var s in sliders)s.Value=0;Update();
   }finally{suppressHistory=false;}
   if(record)RecordHistory();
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
   var cts=new CancellationTokenSource();activeCts=cts;
   Busy(true,upscale?"正在本机执行 2× 超分辨率…":"正在本机降噪并增强细节，照片不会上传…",true);
   try{
    var result=await Task.Run(()=>LocalPhoto.Enhance(options.Render(source),upscale,(done,total)=>{
     if(!closed)Dispatcher.BeginInvoke(new Action(()=>{status.Text="正在 2× 超分辨率处理（"+done+" / "+total+" 块）…";}));
    },cts.Token));
    if(!closed){SetSource(result,true);Busy(false,"本地增强完成 · "+result.PixelWidth+" × "+result.PixelHeight+" · 可撤销或另存副本");}
   }catch(OperationCanceledException){if(!closed)Busy(false,"已取消本地增强处理");
   }catch{if(!closed)Busy(false,"本地增强未完成，请检查 Python、OpenCV 和可用内存。");}
   finally{if(ReferenceEquals(activeCts,cts))activeCts=null;cts.Dispose();}
  }

  async void Repair(bool damage){
   if(comparing){status.Text="请先返回编辑。";return;}
   try{service=new PhotoRestorer(prefs);}catch{status.Text="请在设置 → AI 模型中填写图像编辑接口与模型。";return;}
   if(!service.Endpoint.IsLoopback&&string.IsNullOrWhiteSpace(prefs.ApiKey)){status.Text="请先在设置 → AI 模型中填写 API Key 和照片修复模型。";return;}
   var notice="将当前编辑的照片发送至 "+service.Endpoint.Host+"，使用 "+prefs.ImageEditModel+" 修复。服务可能收费，生成的细节可能与原貌不同。是否继续？";
   if(MessageBox.Show(this,notice,"确认发送照片",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   var opts=Options();var source=working;var api=service;
   Busy(true,"AI 正在修复，可点击取消停止等待…",true);
   try{
    var result=await Task.Run(()=>api.Repair(opts.Render(source),damage));
    if(!closed){SetSource(result,true);Busy(false,"AI 修复预览 · "+result.PixelWidth+" × "+result.PixelHeight+" · 请核对面部和细节后另存");}
   }catch(IOException ex){if(!closed)Busy(false,"修复未完成："+ex.Message);
   }catch{if(!closed)Busy(false,"修复失败，接口需支持 images/edits 并返回 b64_json 图片。");}
  }
 }
}
