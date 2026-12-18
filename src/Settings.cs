using System;
using System.IO;
using System.Collections.Generic;
using System.Xml.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
namespace Moment {
public class Preferences {
 
 public string DayAccent,DayBackground;
 public MomentPalette[] Themes;
 internal string LightInk{get{return DayAccent??Accent;}}
 internal string LightBase{get{return DayBackground??"#F2F2F7";}}
 public MaterialStyle[] Materials;
 internal MaterialStyle Material {get{int i=MaterialStyle.Index(Interface);return Materials!=null&&Materials.Length==8&&Materials[i]!=null&&Materials[i].Key==Interface?Materials[i]:MaterialStyle.Preset(i);}}
 public string Language="zh-CN",Accent=UiTheme.DefaultAccent,Background=UiTheme.DefaultBackground,Image="",Interface="glass",VisualMode="dark";public double ImageOpacity=.25;public double Brightness=1;public bool DynamicRendering=true;public int BackgroundFps;public bool Feedback=true,StartWithWindows=false,CloseToTray=false;public string LibraryPath="";public double RailAutoHideSeconds=0;public bool RailDelayConfigured;public bool TagDrawerEnabled=true;
 public string Shortcuts="";
 public string ImageEditModel="gpt-image-1";
 public string AiProvider="local",LocalLlmEndpoint="http://localhost:11434/v1",LocalLlmModel="qwen2.5:7b",ApiBaseUrl="https://api.openai.com/v1",ApiKey="",ApiModel="gpt-4o-mini";
 public static Preferences Load(string root){try{using(var s=File.OpenRead(Path.Combine(root,"settings.xml"))){var preferences=(Preferences)new XmlSerializer(typeof(Preferences)).Deserialize(s);if(preferences==null)return new Preferences();if(preferences.DayAccent==null&&(preferences.Accent=="#A9B7FF"||preferences.Accent=="#B0D9C5"||preferences.Accent=="#D4A373"))preferences.Accent=UiTheme.DefaultAccent;if(preferences.DayBackground==null&&(preferences.Background=="#101322"||preferences.Background=="#101719"||preferences.Background=="#141416"))preferences.Background=UiTheme.DefaultBackground;preferences.VisualMode=VisualModes.Normalize(preferences.VisualMode);preferences.Brightness=DisplayBrightness.Clamp(preferences.Brightness);preferences.ImageOpacity=double.IsNaN(preferences.ImageOpacity)||double.IsInfinity(preferences.ImageOpacity)?.25:Math.Max(.05,Math.Min(.65,preferences.ImageOpacity));try{SettingsWindow.ValidateColor(preferences.Accent);}catch{preferences.Accent=UiTheme.DefaultAccent;}try{SettingsWindow.ValidateColor(preferences.Background);}catch{preferences.Background=UiTheme.DefaultBackground;}try{SettingsWindow.ValidateColor(preferences.LightInk);SettingsWindow.ValidateColor(preferences.LightBase);}catch{preferences.DayAccent=preferences.DayBackground=null;}preferences.Language=preferences.Language=="en-US"?"en-US":"zh-CN";preferences.Interface=MaterialStyle.Keys[MaterialStyle.Index(preferences.Interface)];preferences.Materials=MaterialStyle.Copy(preferences.Materials);preferences.RailAutoHideSeconds=!preferences.RailDelayConfigured&&preferences.RailAutoHideSeconds==30?0:RailAutoHide.Seconds(preferences.RailAutoHideSeconds);return preferences;}}catch{return new Preferences();}}
 internal Preferences Snapshot(){var copy=(Preferences)MemberwiseClone();copy.Materials=MaterialStyle.Copy(Materials);return copy;}
 public void Save(string root){string path=Path.Combine(root,"settings.xml"),temp=path+".tmp";using(var s=File.Create(temp))new XmlSerializer(typeof(Preferences)).Serialize(s,this);if(File.Exists(path))Library.ReplaceMetadata(temp,path);else File.Move(temp,path);}
}
public static class Locale {
 public static string Language="zh-CN";
 static Dictionary<string,string> words=new Dictionary<string,string>{{"文件夹","Folders"},
 {"界面亮度","Interface brightness"},{"实时预览，保存后保留；取消会恢复原亮度。","Preview instantly; save to keep, cancel to restore."},{"仅调整软件显示亮度，不修改照片和视频原文件。","Adjusts app display only; original photos and videos are unchanged."},{"系统与存储","System & storage"},{"启用互动反馈","Enable interaction feedback"},{"开机自动启动","Launch at Windows sign-in"},{"媒体库文件夹","Media library folder"},{"选择文件夹","Choose folder"},{"切换路径时复制现有媒体，原文件夹保留。","Copies existing media to the new folder; keeps the original."},{"请选择空文件夹，避免覆盖已有文件。","Choose an empty folder to avoid overwriting existing files."},{"新旧文件夹不能互相包含。","The old and new folders cannot contain each other."},{"媒体库路径不可用，请连接磁盘或恢复原路径。","Library unavailable. Connect the drive or restore the path."},{"迁移校验失败，原媒体库保持不变。","Migration verification failed. The original library is unchanged."},{"界面风格","Interface style"},{"通透玻璃","Clear glass"},{"磨砂玻璃","Frosted glass"},{"简洁纯色","Solid minimal"},{"你的影像，井然有序。","Your memories, beautifully organized."},{"从第一个瞬间开始","Start with a moment"},{"拖入照片或视频，建立你的私人影像库。","Drop photos or videos to build your private gallery."},{"试试其他筛选，或收藏喜欢的影像。","Try another filter or favorite your memories."},{"映集","MOMENT"},{"▦  所有回忆","▦  All memories"},{"♡  我的收藏","♡  Favorites"},{"⚙  设置","⚙  Settings"},{"本地私人空间","Private local library"},{"照片与视频保存在\n软件旁的 Library 文件夹。\n\n可拖放文件到窗口导入。","Photos and videos are stored in the Library folder beside the app.\n\nDrop files here to import."},{"▷ 幻灯片","▷ Slideshow"},{"＋ 导入回忆","＋ Import"},{"把瞬间，留给时间。","Keep your moments."},{"收藏沿途的风景，也收藏平凡日子的光。","Collect the views, and the light in everyday life."},{"图片","Images"},{"音频","Audio"},{"文档","Documents"},{"全部","All"},{"照片","Photos"},{"视频","Videos"},{"就绪 · 内容保存在本机","Ready · Stored on this device"},{"预览不可用","Preview unavailable"},{"移除","Remove"},{"＋  你的故事，从第一张照片开始\n\n点击「导入回忆」，或拖入照片和视频。","＋  Your story starts with a photo\n\nClick Import, or drop photos and videos here."},{"这里还没有匹配的回忆。","No matching memories yet."},{"先导入照片或视频，再开始幻灯片。","Import photos or videos to start a slideshow."},{"← 上一个","← Previous"},{"下一个 →","Next →"},{"暂停视频","Pause video"},{"播放视频","Play video"},{"停止轮播","Stop slideshow"},{"自动轮播","Start slideshow"},{"关闭 ✕","Close ✕"},{"设置","Settings"},{"语言","Language"},{"背景图","Background image"},{"选择图片","Choose image"},{"清除背景图","Clear image"},{"背景图明亮度","Background image brightness"},{"主题强调色","Accent color"},{"窗口背景色","Window background color"},{"选择颜色","Pick color"},{"恢复默认","Reset defaults"},{"保存并应用","Save & apply"},{"取消","Cancel"},{"未选择背景图","No background image"},{"颜色格式：#RRGGBB","Color format: #RRGGBB"},{"设置已保存","Settings saved"},{"我的收藏","Favorites"},{"所有回忆","All memories"},{"我的空间","My space"},{"张照片","photos"},{"段影片","videos"},{"个收藏","favorites"},{"搜索照片和视频名称","Search photo and video names"},{"映集 · 查看回忆","MOMENT · Viewer"},{"让 每 一 个 瞬 间 ， 都 有 归 处","A HOME FOR EVERY MOMENT"}};
 public static string Get(string t){string value;return Language=="en-US"&&words.TryGetValue(t,out value)?value:t;}
}
public partial class SettingsWindow:Window {
 public Action<double> BrightnessPreview;public Preferences Result;string selectedImage;TextBox accent,background;TextBlock imageName,errorLine;ComboBox language,railAutoHide,aiProviderChoice;Slider opacity,brightnessSlider,fpsSlider;CheckBox autoFps;CheckBox dynamicRendering,feedback,startup,tagDrawerToggle;TextBox libraryPath,localLlmEndpoint,localLlmModel,apiBaseUrl,apiModel,imageEditModel;PasswordBox apiKeyBox;
 public SettingsWindow(Preferences initial){
  MainWindow.ModernInputs(this);DesktopChrome.InstallFrameless(this,42);
  Title=Locale.Get("设置");Width=820;Height=640;MinWidth=680;MinHeight=500;DesktopChrome.FitWorkArea(this);
  WindowStartupLocation=WindowStartupLocation.CenterOwner;
  Background=UiTheme.Brush(UiTheme.DefaultBackground);Foreground=UiTheme.Text;
  FontFamily=new FontFamily("Microsoft YaHei UI");selectedImage=initial.Image;

  var outer=new DockPanel();Content=outer;BuildSettingsFrame(outer);

  // Fixed 56px commercial footer
  var footerInner=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
  errorLine=MainWindow.Text("",11,UiTheme.Brush("#EAB8AE"));errorLine.Visibility=Visibility.Collapsed;errorLine.Margin=new Thickness(0,0,0,6);
  var footerWrap=new StackPanel();footerWrap.Children.Add(errorLine);footerWrap.Children.Add(footerInner);
  var actions=new StackPanel{Orientation=Orientation.Horizontal};DockPanel.SetDock(actions,Dock.Right);footerInner.Children.Add(actions);
  var cancel=MainWindow.Button("取消",()=>Close(),false);cancel.IsCancel=true;actions.Children.Add(cancel);
  var save=MainWindow.Button("保存并应用",()=>{try{Result=ReadPreferences();DialogResult=true;}catch(Exception ex){errorLine.Text=ex is FormatException?Locale.Get("颜色格式：#RRGGBB"):ex.Message;errorLine.Visibility=Visibility.Visible;}},true);
  save.Margin=new Thickness(0,2,0,2);actions.Children.Add(save);
  var reset=MainWindow.Button("恢复默认",()=>ResetControls(initial),false);reset.FontSize=12;reset.Padding=new Thickness(10,6,10,6);reset.Background=Brushes.Transparent;reset.BorderBrush=Brushes.Transparent;reset.Foreground=UiTheme.Muted;reset.HorizontalAlignment=HorizontalAlignment.Left;footerInner.Children.Add(reset);
  var footerBar=new Border{Padding=new Thickness(20,12,20,12),Background=Brushes.Transparent,Child=footerWrap};
  DockPanel.SetDock(footerBar,Dock.Bottom);outer.Children.Add(footerBar);

  // Two-pane split body: Left 188px category nav + Right content host
  var split=new Grid();
  split.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(188)});
  split.ColumnDefinitions.Add(new ColumnDefinition());
  outer.Children.Add(split);

  var navList=new StackPanel{Margin=new Thickness(9,12,9,12)};
  var sidebar=new Border{Margin=new Thickness(12,4,0,0),CornerRadius=new CornerRadius(18),Child=navList};
  materialPanels.Add(sidebar);Grid.SetColumn(sidebar,0);split.Children.Add(sidebar);

  var contentHost=new Grid();
  var scroller=new ScrollViewer{Content=contentHost,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(20,8,18,8)};
  StyleSettingsScroll(scroller);Grid.SetColumn(scroller,1);split.Children.Add(scroller);

  // Build 4 clean iOS Inset Grouped pages
  var appearancePage=Page(T("外观","Appearance"),T("主题、界面风格与个性化配色","Theme, surface style, and custom colors"));
  var modeCard=GroupedCard();
  modeCard.Children.Add(BuildVisualModePicker(initial.VisualMode));
  var modeHint=MainWindow.Text(T("跟随系统会自动切换 Windows 的浅色与深色外观。","System mode follows Windows light and dark appearance."),11,UiTheme.Muted);modeHint.Margin=new Thickness(2,8,2,4);modeCard.Children.Add(modeHint);
  appearancePage.Children.Add(WrapGroupedCard(modeCard,new Thickness(14,14,14,10)));

  var styleCard=GroupedCard();
  BuildMaterials(styleCard,initial);
  imageName=MainWindow.Text(string.IsNullOrEmpty(selectedImage)?"未选择背景图":Path.GetFileName(selectedImage),11,UiTheme.Muted);imageName.Margin=new Thickness(0);
  var imgBtns=new StackPanel{Orientation=Orientation.Horizontal};
  imgBtns.Children.Add(MainWindow.Button("选择图片",()=>{var picker=new OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png;*.bmp"};if(picker.ShowDialog(this)==true){try{LoadImage(picker.FileName);selectedImage=picker.FileName;imageName.Text=Path.GetFileName(selectedImage);}catch(Exception ex){errorLine.Text=ex is FormatException?Locale.Get("颜色格式：#RRGGBB"):ex.Message;errorLine.Visibility=Visibility.Visible;}}},false));
  var clearImg=MainWindow.Button("清除背景图",()=>{selectedImage="";imageName.Text=Locale.Get("未选择背景图");},false);clearImg.Margin=new Thickness(0,2,0,2);imgBtns.Children.Add(clearImg);
  styleCard.Children.Add(SettingRow(Locale.Get("背景图"),imageName,imgBtns,true));
  opacity=new Slider{Minimum=.05,Maximum=.65,Value=initial.ImageOpacity,TickFrequency=.05,IsSnapToTickEnabled=true,Width=168,VerticalAlignment=VerticalAlignment.Center};
  styleCard.Children.Add(SettingRow(T("背景图透明度","Background opacity"),T("调整自定义背景图的可见程度","Adjust custom wallpaper visibility"),opacity,true));
  appearancePage.Children.Add(WrapGroupedCard(styleCard,new Thickness(16,2,16,2)));

  var themePage=BuildThemes(initial);
  var themeLink=MainWindow.Button(T("主题配色","Theme colors"),()=>showThemes(),false);
  themeLink.HorizontalAlignment=HorizontalAlignment.Left;appearancePage.Children.Add(themeLink);
  var displayPage=Page(T("显示与互动","Display & interaction"),T("亮度、微动效与侧边栏行为","Brightness, feedback, and sidebar behavior"));
  var dispCard=GroupedCard();
  var brightnessBox=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  var brightnessValue=MainWindow.Text(((int)Math.Round(DisplayBrightness.Clamp(initial.Brightness)*100))+"%",12,UiTheme.Muted);brightnessValue.Width=42;brightnessValue.TextAlignment=TextAlignment.Right;brightnessValue.Margin=new Thickness(8,0,0,0);
  brightnessSlider=new Slider{Minimum=40,Maximum=100,Value=DisplayBrightness.Clamp(initial.Brightness)*100,TickFrequency=5,IsSnapToTickEnabled=true,Width=150,VerticalAlignment=VerticalAlignment.Center,ToolTip=Locale.Get("仅调整软件显示亮度，不修改照片和视频原文件。")};
  brightnessSlider.ValueChanged+=(s,e)=>{brightnessValue.Text=((int)Math.Round(brightnessSlider.Value))+"%";DisplayBrightness.Apply(this,brightnessSlider.Value/100);if(BrightnessPreview!=null)BrightnessPreview(brightnessSlider.Value/100);};
  brightnessBox.Children.Add(brightnessSlider);brightnessBox.Children.Add(brightnessValue);
  dispCard.Children.Add(SettingRow(Locale.Get("界面亮度"),Locale.Get("实时预览，保存后保留；取消会恢复原亮度。"),brightnessBox,false));
  dynamicRendering=new CheckBox{Content="",IsChecked=initial.DynamicRendering,VerticalAlignment=VerticalAlignment.Center};
  string renderLabel=T("动态渲染","Dynamic rendering");
  System.Windows.Automation.AutomationProperties.SetName(dynamicRendering,renderLabel);
  dispCard.Children.Add(SettingRow(renderLabel,T("控制四季、节气、流光和鼠标跟随。关闭后保留静态背景。","Animate seasonal effects, lighting and pointer glow. Turn off for a static background."),dynamicRendering,true));
  dynamicRendering.Checked+=(s,e)=>EditStyle();
  dynamicRendering.Unchecked+=(s,e)=>EditStyle();
  var fpsBox=new StackPanel{Orientation=Orientation.Horizontal,IsEnabled=initial.DynamicRendering};
  bool custom=initial.BackgroundFps>=10 && initial.BackgroundFps<=60;
  autoFps=new CheckBox{Content=T("自动","Auto"),IsChecked=!custom,VerticalAlignment=VerticalAlignment.Center,Foreground=UiTheme.Muted};
  fpsSlider=new Slider{Minimum=10,Maximum=60,Value=custom?initial.BackgroundFps:30,TickFrequency=1,IsSnapToTickEnabled=true,Width=110,Margin=new Thickness(10,0,6,0),VerticalAlignment=VerticalAlignment.Center,IsEnabled=custom};
  string fpsLabel=T("背景帧率","Background FPS");
  System.Windows.Automation.AutomationProperties.SetName(fpsSlider,fpsLabel);
  var fpsText=MainWindow.Text(custom?initial.BackgroundFps+" FPS":"-",12,UiTheme.Muted);
  fpsText.Width=50;fpsText.VerticalAlignment=VerticalAlignment.Center;
  autoFps.Checked+=(s,e)=>{fpsSlider.IsEnabled=false;fpsText.Text="-";};
  autoFps.Unchecked+=(s,e)=>{fpsSlider.IsEnabled=true;fpsText.Text=(int)fpsSlider.Value+" FPS";};
  fpsSlider.ValueChanged+=(s,e)=>{if(fpsSlider.IsEnabled && autoFps.IsChecked!=true)fpsText.Text=(int)fpsSlider.Value+" FPS";};
  dynamicRendering.Checked+=(s,e)=>fpsBox.IsEnabled=true;
  dynamicRendering.Unchecked+=(s,e)=>fpsBox.IsEnabled=false;
  fpsBox.Children.Add(autoFps);fpsBox.Children.Add(fpsSlider);fpsBox.Children.Add(fpsText);
  dispCard.Children.Add(SettingRow(fpsLabel,T("关闭自动后可设置 10-60 FPS，切到后台时自动降帧。","Turn off Auto to set 10-60 FPS. Reduced in the background."),fpsBox,true));
  feedback=new CheckBox{Content="",IsChecked=initial.Feedback,VerticalAlignment=VerticalAlignment.Center};
  dispCard.Children.Add(SettingRow(Locale.Get("启用互动反馈"),T("开启界面过渡动画与悬停反馈","Enable transitions and hover feedback"),feedback,true));
  railAutoHide=new ComboBox{ItemsSource=new[]{T("从不","Never"),T("10 秒","10 seconds"),T("20 秒","20 seconds"),T("30 秒","30 seconds"),T("1 分钟","1 minute"),T("2 分钟","2 minutes"),T("5 分钟","5 minutes")},SelectedIndex=RailAutoHideIndex(initial.RailAutoHideSeconds),Padding=new Thickness(9,6,9,6),Width=168};
  dispCard.Children.Add(SettingRow(T("侧栏自动隐藏","Auto-hide sidebar"),T("闲置后自动收起，鼠标移至左缘唤出","Folds away when idle; move pointer to left edge"),railAutoHide,true));
  tagDrawerToggle=new CheckBox{Content="",IsChecked=initial.TagDrawerEnabled,VerticalAlignment=VerticalAlignment.Center};
  dispCard.Children.Add(SettingRow(T("启用标签抽屉","Enable tag drawer"),T("开启后可抽拉左侧标签栏；关闭时点击标签不自动弹出抽屉","Allow sliding tag drawer; when off, clicking Tags won't auto-open drawer"),tagDrawerToggle,true));
  displayPage.Children.Add(WrapGroupedCard(dispCard,new Thickness(16,10,16,4)));
  var storagePage=Page(T("媒体库与启动","Library & startup"),T("本地存储位置与系统启动项","Local storage folder and Windows startup"));
  var storeCard=GroupedCard();
  var pathRow=new DockPanel{Margin=new Thickness(0,6,0,6)};
  libraryPath=new TextBox{Text=initial.LibraryPath,Padding=new Thickness(9,7,9,7),IsReadOnly=true,ToolTip=initial.LibraryPath,VerticalContentAlignment=VerticalAlignment.Center};
  var browse=MainWindow.Button("选择文件夹",()=>{using(var picker=new System.Windows.Forms.FolderBrowserDialog()){picker.Description=Locale.Get("请选择空文件夹，避免覆盖已有文件。");picker.SelectedPath=libraryPath.Text;if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK){libraryPath.Text=picker.SelectedPath;libraryPath.ToolTip=picker.SelectedPath;}}},false);
  browse.Margin=new Thickness(8,0,0,0);DockPanel.SetDock(browse,Dock.Right);pathRow.Children.Add(browse);pathRow.Children.Add(libraryPath);
  storeCard.Children.Add(MainWindow.Text("媒体库文件夹",13,UiTheme.Text));
  storeCard.Children.Add(pathRow);
  var pathHint=MainWindow.Text("切换路径时复制现有媒体，原文件夹保留。",11,UiTheme.Muted);pathHint.Margin=new Thickness(0,0,0,8);storeCard.Children.Add(pathHint);
  startup=new CheckBox{Content="",IsChecked=initial.StartWithWindows,VerticalAlignment=VerticalAlignment.Center};
  storeCard.Children.Add(SettingRow(Locale.Get("开机自动启动"),T("登录 Windows 时自动运行映集","Launch Moment when signing into Windows"),startup,true));
  closeToTray=new CheckBox{Content="",IsChecked=initial.CloseToTray,VerticalAlignment=VerticalAlignment.Center};
  storeCard.Children.Add(SettingRow(T("关闭时最小化到托盘","Close to tray"),T("音乐继续播放，右键托盘图标切歌或退出，双击恢复窗口。","Keep music playing. Right-click for playback and exit, double-click to restore."),closeToTray,true));
  storagePage.Children.Add(WrapGroupedCard(storeCard,new Thickness(16,10,16,4)));

  var aiPage=Page(T("AI 模型","AI Models"),T("配置本地大模型（Ollama / LM Studio）与云端 API 接口","Configure local LLM (Ollama / LM Studio) and cloud API"));
  var aiModeCard=GroupedCard();
  aiProviderChoice=new ComboBox{ItemsSource=new[]{T("本地大模型","Local LLM"),T("大模型 API 接口","Cloud LLM API")},SelectedIndex=initial.AiProvider=="api"?1:0,Padding=new Thickness(9,6,9,6),Width=176};
  aiModeCard.Children.Add(SettingRow(T("默认推理方式","Default provider"),T("选择优先使用的模型来源","Choose which model backend to use"),aiProviderChoice,false));
  aiPage.Children.Add(WrapGroupedCard(aiModeCard,new Thickness(16,2,16,2)));

  var localCard=GroupedCard();
  localCard.Children.Add(new TextBlock{Text=T("本地大模型","Local LLM"),FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,Margin=new Thickness(0,8,0,6)});
  localLlmEndpoint=new TextBox{Text=string.IsNullOrWhiteSpace(initial.LocalLlmEndpoint)?"http://localhost:11434/v1":initial.LocalLlmEndpoint,Padding=new Thickness(9,6,9,6),Width=250,VerticalContentAlignment=VerticalAlignment.Center};
  localCard.Children.Add(SettingRow(T("服务地址","Endpoint URL"),T("兼容 OpenAI 接口，如 Ollama / LM Studio","OpenAI-compatible URL (Ollama / LM Studio)"),localLlmEndpoint,false));
  localLlmModel=new TextBox{Text=string.IsNullOrWhiteSpace(initial.LocalLlmModel)?"qwen2.5:7b":initial.LocalLlmModel,Padding=new Thickness(9,6,9,6),Width=250,VerticalContentAlignment=VerticalAlignment.Center};
  localCard.Children.Add(SettingRow(T("模型名称","Model name"),T("例如 qwen2.5:7b、llama3.2-vision","e.g. qwen2.5:7b, llama3.2-vision"),localLlmModel,true));
  var localStatus=new TextBlock{Text="",FontSize=11,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  Button testLocalBtn=null;
  testLocalBtn=MainWindow.Button(T("测试连接","Test"),async()=>{testLocalBtn.IsEnabled=false;localStatus.Text=T("正在测试连接…","Testing…");localStatus.Text=await AiService.TestConnectionAsync(localLlmEndpoint.Text,"",Locale.Language=="en-US");testLocalBtn.IsEnabled=true;},false);
  testLocalBtn.Tag=null;testLocalBtn.Padding=new Thickness(12,6,12,6);testLocalBtn.Margin=new Thickness(0);
  localCard.Children.Add(SettingRow(T("连接状态","Connection"),localStatus,testLocalBtn,true));
  aiPage.Children.Add(WrapGroupedCard(localCard,new Thickness(16,4,16,4)));

  var apiCard=GroupedCard();
  apiCard.Children.Add(new TextBlock{Text=T("大模型 API 接口","Cloud LLM API"),FontSize=13,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,Margin=new Thickness(0,8,0,6)});
  apiBaseUrl=new TextBox{Text=string.IsNullOrWhiteSpace(initial.ApiBaseUrl)?"https://api.openai.com/v1":initial.ApiBaseUrl,Padding=new Thickness(9,6,9,6),Width=250,VerticalContentAlignment=VerticalAlignment.Center};
  apiCard.Children.Add(SettingRow(T("API 地址","Base URL"),T("支持 OpenAI / DeepSeek 等兼容接口","OpenAI / DeepSeek compatible base URL"),apiBaseUrl,false));
  apiKeyBox=new PasswordBox{Password=initial.ApiKey??"",Padding=new Thickness(9,6,9,6),Width=250,VerticalContentAlignment=VerticalAlignment.Center,Background=UiTheme.Brush("#142022"),Foreground=UiTheme.Text,BorderBrush=UiTheme.Line,BorderThickness=new Thickness(1)};
  apiCard.Children.Add(SettingRow("API Key",T("仅保存在本机 settings.xml 中","Stored locally in settings.xml only"),apiKeyBox,true));
  apiModel=new TextBox{Text=string.IsNullOrWhiteSpace(initial.ApiModel)?"gpt-4o-mini":initial.ApiModel,Padding=new Thickness(9,6,9,6),Width=250,VerticalContentAlignment=VerticalAlignment.Center};
  apiCard.Children.Add(SettingRow(T("模型名称","Model name"),T("例如 gpt-4o-mini、deepseek-chat","e.g. gpt-4o-mini, deepseek-chat"),apiModel,true));
  var apiStatus=new TextBlock{Text="",FontSize=11,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  Button testApiBtn=null;
  imageEditModel=new TextBox{Text=initial.ImageEditModel,Padding=new Thickness(9,6,9,6),Width=250};
  apiCard.Children.Add(SettingRow(T("照片修复模型","Photo restoration model"),T("使用上方 API 地址与密钥，需要支持 /images/edits","Uses the API URL and key above. Requires /images/edits."),imageEditModel,true));
  testApiBtn=MainWindow.Button(T("测试连接","Test"),async()=>{testApiBtn.IsEnabled=false;apiStatus.Text=T("正在测试连接…","Testing…");apiStatus.Text=await AiService.TestConnectionAsync(apiBaseUrl.Text,apiKeyBox.Password,Locale.Language=="en-US");testApiBtn.IsEnabled=true;},false);
  testApiBtn.Tag=null;testApiBtn.Padding=new Thickness(12,6,12,6);testApiBtn.Margin=new Thickness(0);
  apiCard.Children.Add(SettingRow(T("连接状态","Connection"),apiStatus,testApiBtn,true));
  aiPage.Children.Add(WrapGroupedCard(apiCard,new Thickness(16,4,16,4)));

  var langPage=Page(T("语言","Language"),T("切换界面显示语言","Choose display language"));
  var langCard=GroupedCard();
  language=new ComboBox{ItemsSource=new[]{"简体中文","English"},SelectedIndex=initial.Language=="en-US"?1:0,Padding=new Thickness(9,6,9,6),Width=168};
  langCard.Children.Add(SettingRow(Locale.Get("语言"),T("保存后立即生效","Takes effect immediately after saving"),language,false));
  langPage.Children.Add(WrapGroupedCard(langCard,new Thickness(16,2,16,2)));

  var pages=new[]{appearancePage,themePage,displayPage,storagePage,aiPage,langPage,ShortcutPage(initial),AboutPage()};
  var navTitles=new[]{T("外观","Appearance"),T("主题","Themes"),T("显示与互动","Display"),T("媒体库与启动","Storage"),T("AI 模型","AI Models"),T("语言","Language"),T("快捷键","Shortcuts"),T("关于","About")};
  var navButtons=new List<Button>();
  Action<int> selectPage=idx=>{
   for(int i=0;i<pages.Length;i++){
    pages[i].Visibility=i==idx?Visibility.Visible:Visibility.Collapsed;
    navButtons[i].Background=i==idx?MainWindow.AccentTint(40):Brushes.Transparent;
    navButtons[i].BorderBrush=i==idx?MainWindow.AccentTint(90):Brushes.Transparent;
    navButtons[i].Foreground=i==idx?MainWindow.LabelAccent:UiTheme.Muted;
    navButtons[i].FontWeight=i==idx?FontWeights.SemiBold:FontWeights.Normal;
   }
   scroller.ScrollToTop();
  };
  for(int i=0;i<pages.Length;i++){
   int captured=i;
   contentHost.Children.Add(pages[i]);
   var navBtn=MainWindow.Button(navTitles[i],()=>selectPage(captured),false);
   navBtn.Tag=null;navBtn.HorizontalContentAlignment=HorizontalAlignment.Left;
   navBtn.Padding=new Thickness(10,0,12,0);navBtn.Height=39;navBtn.Margin=new Thickness(0,0,0,2);
   navBtn.BorderThickness=new Thickness(0);navBtn.FontSize=13;
   DecorateSettingsTab(navBtn,i==7?6:i==6?7:i==1?5:i>1?i-1:0,navTitles[i]);navButtons.Add(navBtn);navList.Children.Add(navBtn);
  }
  showThemes=()=>selectPage(1);
  SelectStyle(styleIndex);
  selectPage(0);

  DisplayBrightness.Apply(this,initial.Brightness);
  feedback.Unchecked+=(s,e)=>SelectVisualMode(selectedVisualMode);
  Closed+=(s,e)=>SelectVisualMode(selectedVisualMode);
 }
 static StackPanel Page(string title,string subtitle){
  var p=new StackPanel();
  var h=new TextBlock{Text=title,FontSize=18,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,Margin=new Thickness(0,0,0,4)};
  var sub=new TextBlock{Text=subtitle,FontSize=12,Foreground=UiTheme.Muted,Margin=new Thickness(0,0,0,16)};
  p.Children.Add(h);p.Children.Add(sub);return p;
 }
 static StackPanel GroupedCard(){return new StackPanel();}
 Border WrapGroupedCard(StackPanel content,Thickness padding){var panel=new Border{CornerRadius=new CornerRadius(17),Padding=padding,Margin=new Thickness(0,0,0,12),Child=content};materialPanels.Add(panel);return panel;}
 static Border SettingRow(string label,string description,UIElement control,bool topBorder=true){
  var desc=new TextBlock{Text=description,FontSize=11,Foreground=UiTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,2,0,0)};
  return SettingRow(label,desc,control,topBorder);
 }
 static Border SettingRow(string label,UIElement description,UIElement control,bool topBorder=true){
  var dock=new DockPanel{Margin=new Thickness(0,12,0,12)};
  if(control is FrameworkElement)((FrameworkElement)control).VerticalAlignment=VerticalAlignment.Center;
  DockPanel.SetDock(control,Dock.Right);dock.Children.Add(control);
  var left=new StackPanel{Margin=new Thickness(0,0,16,0),VerticalAlignment=VerticalAlignment.Center};
  left.Children.Add(new TextBlock{Text=label,FontSize=13,FontWeight=FontWeights.Medium,Foreground=UiTheme.Text});
  left.Children.Add(description);dock.Children.Add(left);
  return new Border{BorderBrush=UiTheme.Hairline,BorderThickness=new Thickness(0,topBorder?1:0,0,0),Child=dock};
 }
 static string T(string zh,string en){return Locale.Language=="en-US"?en:zh;}
 static double[] RailAutoHideOptions(){return new double[]{0,10,20,30,60,120,300};}
 static int RailAutoHideIndex(double seconds){double value=RailAutoHide.Seconds(seconds);var options=RailAutoHideOptions();for(int i=0;i<options.Length;i++)if(Math.Abs(options[i]-value)<.5)return i;return 0;}
 static double RailAutoHideSeconds(int index){var options=RailAutoHideOptions();return index>=0&&index<options.Length?options[index]:0;}
 static StackPanel Group(StackPanel parent,string title){var body=new StackPanel();var heading=MainWindow.Text(title,14,UiTheme.Text);heading.FontWeight=FontWeights.SemiBold;heading.Margin=new Thickness(0,0,0,12);body.Children.Add(heading);var section=UiTheme.Section(body,new Thickness(17));section.Margin=new Thickness(0,0,0,13);parent.Children.Add(section);return body;}
 internal void ResetControls(Preferences initial){ResetKeys();SelectVisualMode("dark");brightnessSlider.Value=100;autoFps.IsChecked=true;fpsSlider.Value=30;dynamicRendering.IsChecked=true;feedback.IsChecked=true;startup.IsChecked=false;closeToTray.IsChecked=false;tagDrawerToggle.IsChecked=true;language.SelectedIndex=0;ApplyPair(palettes[0],0);styles=MaterialStyle.Copy(null);SelectStyle(0);selectedImage="";opacity.Value=.25;imageName.Text=Locale.Get("未选择背景图");railAutoHide.SelectedIndex=0;if(aiProviderChoice!=null)aiProviderChoice.SelectedIndex=0;if(localLlmEndpoint!=null)localLlmEndpoint.Text="http://localhost:11434/v1";if(localLlmModel!=null)localLlmModel.Text="qwen2.5:7b";if(apiBaseUrl!=null)apiBaseUrl.Text="https://api.openai.com/v1";if(apiKeyBox!=null)apiKeyBox.Password="";imageEditModel.Text="gpt-image-1";if(apiModel!=null)apiModel.Text="gpt-4o-mini";}
 internal Preferences ReadPreferences(){ValidateColor(dayInk.Text);ValidateColor(dayBase.Text);ValidateColor(accent.Text);ValidateColor(background.Text);return new Preferences{Shortcuts=string.Join("|",bindings),Themes=palettes.GetRange(6,palettes.Count-6).ToArray(),DayAccent=dayInk.Text.Trim().ToUpperInvariant(),DayBackground=dayBase.Text.Trim().ToUpperInvariant(),VisualMode=selectedVisualMode,Brightness=brightnessSlider.Value/100,DynamicRendering=dynamicRendering.IsChecked==true,BackgroundFps=autoFps.IsChecked==true?0:(int)fpsSlider.Value,Feedback=feedback.IsChecked==true,StartWithWindows=startup.IsChecked==true,CloseToTray=closeToTray.IsChecked==true,TagDrawerEnabled=tagDrawerToggle.IsChecked==true,LibraryPath=libraryPath.Text,Language=language.SelectedIndex==1?"en-US":"zh-CN",Accent=accent.Text.Trim().ToUpperInvariant(),Background=background.Text.Trim().ToUpperInvariant(),Image=selectedImage,ImageOpacity=opacity.Value,Interface=styles[styleIndex].Key,Materials=MaterialStyle.Copy(styles),RailDelayConfigured=true,RailAutoHideSeconds=RailAutoHideSeconds(railAutoHide.SelectedIndex),AiProvider=aiProviderChoice!=null&&aiProviderChoice.SelectedIndex==1?"api":"local",LocalLlmEndpoint=localLlmEndpoint!=null?localLlmEndpoint.Text.Trim():"http://localhost:11434/v1",LocalLlmModel=localLlmModel!=null?localLlmModel.Text.Trim():"qwen2.5:7b",ApiBaseUrl=apiBaseUrl!=null?apiBaseUrl.Text.Trim():"https://api.openai.com/v1",ApiKey=apiKeyBox!=null?apiKeyBox.Password.Trim():"",ImageEditModel=imageEditModel.Text.Trim(),ApiModel=apiModel!=null?apiModel.Text.Trim():"gpt-4o-mini"};}
 static TextBox ColorRow(StackPanel panel,string name,string value){panel.Children.Add(MainWindow.Text(name,12,UiTheme.Text));var row=new DockPanel();var swatch=new Border{Width=34,Height=34,CornerRadius=new CornerRadius(8),Margin=new Thickness(0,3,9,3),Background=MainWindow.B(value),BorderBrush=UiTheme.Hairline,BorderThickness=new Thickness(1)};DockPanel.SetDock(swatch,Dock.Left);row.Children.Add(swatch);var box=new TextBox{Text=value,Padding=new Thickness(8,5,8,5),VerticalContentAlignment=VerticalAlignment.Center};box.TextChanged+=(s,e)=>{try{swatch.Background=new SolidColorBrush(ValidateColor(box.Text));}catch{}};var pick=MainWindow.Button("选择颜色",()=>{using(var dialog=new System.Windows.Forms.ColorDialog()){try{var c=ValidateColor(box.Text);dialog.Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B);}catch{}dialog.FullOpen=true;if(dialog.ShowDialog()==System.Windows.Forms.DialogResult.OK)box.Text=String.Format("#{0:X2}{1:X2}{2:X2}",dialog.Color.R,dialog.Color.G,dialog.Color.B);}},false);DockPanel.SetDock(pick,Dock.Right);row.Children.Add(pick);row.Children.Add(box);panel.Children.Add(row);return box;}
 public static Color ValidateColor(string s){s=s.Trim();if(s.Length!=7||s[0]!='#')throw new FormatException();return (Color)ColorConverter.ConvertFromString(s);}
 public static BitmapImage LoadImage(string path){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.DecodePixelWidth=2400;image.UriSource=new Uri(path);image.EndInit();image.Freeze();return image;}
}
}





