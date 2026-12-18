using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace Moment {
 public partial class SettingsWindow {
  MaterialStyle[] styles;
  int styleIndex;
  bool loadingStyle;
  Button materialExpand;
  readonly Border[] samples=new Border[8],choices=new Border[8];
  readonly Border[] lights=new Border[8];
  readonly Slider[] knobs=new Slider[5];
  readonly TextBlock[] values=new TextBlock[5];
  readonly ComboBox speed=new ComboBox();
  readonly CheckBox follow=new CheckBox(),seasons=new CheckBox();
  readonly TextBlock styleHint=new TextBlock{FontSize=11,Foreground=UiTheme.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,10)};
  void BuildMaterials(StackPanel host,Preferences initial){
   styles=MaterialStyle.Copy(initial.Materials);
   styleIndex=MaterialStyle.Index(initial.Interface);
   var names=Locale.Language=="en-US"?new[]{"Clear glass","Frosted","Solid","Liquid glass","Soft mist","Floating","Aurora","Ceramic"}:new[]{"通透玻璃","磨砂玻璃","简洁纯色","液态玻璃","云雾柔光","空气悬浮","极光流彩","陶瓷质感"};
   host.Children.Add(new TextBlock{Text=T("界面风格","Interface style"),FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,Margin=new Thickness(2,14,0,8)});
   var grid=new UniformGrid{Columns=4,Rows=2,Margin=new Thickness(-3,0,-3,2)};
   host.Children.Add(grid);
   for(int i=0;i<8;i++){
    int k=i;
    var choice=choices[i]=new Border{CornerRadius=new CornerRadius(12),BorderThickness=new Thickness(1.5),Padding=new Thickness(5),Margin=new Thickness(3)};
    var button=MainWindow.Button("",()=>SelectStyle(k),false);
    button.FocusVisualStyle=null;
    var hit=new FrameworkElementFactory(typeof(Border));hit.SetValue(Border.BackgroundProperty,Brushes.Transparent);
    hit.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
    button.Template=new ControlTemplate(typeof(Button)){VisualTree=hit};
    button.MouseEnter+=(sender,args)=>choice.BorderBrush=MainWindow.LabelAccent;
    button.MouseLeave+=(sender,args)=>choice.BorderBrush=k==styleIndex?MainWindow.LabelAccent:Brushes.Transparent;
    button.IsKeyboardFocusedChanged+=(sender,args)=>choice.BorderBrush=button.IsKeyboardFocused||k==styleIndex?MainWindow.LabelAccent:Brushes.Transparent;
    button.Tag=null;button.Padding=new Thickness(0);button.Margin=new Thickness(0);button.BorderThickness=new Thickness(0);button.Background=Brushes.Transparent;
    button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
    System.Windows.Automation.AutomationProperties.SetName(button,names[i]);
    var column=new StackPanel();
    var tile=new Border{Height=43,CornerRadius=new CornerRadius(8),Background=styles[i].Backdrop(UiTheme.IsLight?Color.FromRgb(224,232,250):Color.FromRgb(29,34,52),false)};
    var art=new Grid();
    art.Children.Add(lights[i]=new Border{Background=MainWindow.AccentTint(178),Width=26,Height=26,CornerRadius=new CornerRadius(13),Margin=new Thickness(9,0,0,5),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom});
    samples[i]=new Border{Margin=new Thickness(17,7,10,7),BorderBrush=new SolidColorBrush(Color.FromArgb(120,255,255,255)),BorderThickness=new Thickness(1)};
    art.Children.Add(samples[i]);tile.Child=art;column.Children.Add(tile);
    column.Children.Add(new TextBlock{Text=names[i],Foreground=UiTheme.Text,FontSize=12,Margin=new Thickness(0,4,0,0),HorizontalAlignment=HorizontalAlignment.Center});
    button.Content=column;choice.Child=button;grid.Children.Add(choice);
   }
   host.Children.Add(styleHint);
   var body=new StackPanel{Margin=new Thickness(2,5,2,10)};
   body.Visibility=Visibility.Collapsed;
   var expand=MainWindow.Button("",()=>body.Visibility=body.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible,false);
   materialExpand=expand;
   expand.Tag=null;expand.FocusVisualStyle=null;expand.BorderThickness=new Thickness(0);expand.Background=Brushes.Transparent;
   expand.HorizontalAlignment=HorizontalAlignment.Left;expand.Padding=new Thickness(6,5,9,5);
   var caption=T("自定义材质","Customize material");
   System.Windows.Automation.AutomationProperties.SetName(expand,caption);
   var tab=new StackPanel{Orientation=Orientation.Horizontal};
   var arrow=DisclosureButton.Arrow(expand,"M 4,2 L 8,6 L 4,10");tab.Children.Add(arrow);
   tab.Children.Add(new TextBlock{Text=caption,Margin=new Thickness(7,0,0,0)});expand.Content=tab;
   expand.Click+=(s,e)=>arrow.Data=Geometry.Parse(body.Visibility==Visibility.Visible?"M 2,4 L 6,8 L 10,4":"M 4,2 L 8,6 L 4,10");
   var commands=new DockPanel{LastChildFill=false,Margin=new Thickness(0,0,0,10)};
   var preview=MainWindow.Button(T("预览四季与节气","Preview seasons"),()=>new SeasonPreview(styles[styleIndex]){Owner=this}.ShowDialog(),false);
   preview.Background=MainWindow.AccentTint(28);preview.Foreground=MainWindow.LabelAccent;preview.BorderThickness=new Thickness(0);
   DockPanel.SetDock(preview,Dock.Right);commands.Children.Add(preview);commands.Children.Add(expand);
   host.Children.Add(commands);host.Children.Add(body);
   string[] labels={T("材质透明度","Transparency"),T("背景模糊","Background blur"),T("光泽强度","Gloss"),T("阴影深度","Shadow"),T("圆角程度","Corner radius")};
   for(int i=0;i<5;i++){
    var line=new DockPanel{Margin=new Thickness(0,5,0,5)};
    line.Children.Add(new TextBlock{Text=labels[i],Foreground=UiTheme.Text,Width=125,VerticalAlignment=VerticalAlignment.Center});
    var value=values[i]=new TextBlock{Width=58,TextAlignment=TextAlignment.Right,Foreground=UiTheme.Muted,VerticalAlignment=VerticalAlignment.Center};
    DockPanel.SetDock(value,Dock.Right);line.Children.Add(value);
    var slider=knobs[i]=new Slider{Maximum=MaterialStyle.Limits[i],TickFrequency=1,IsSnapToTickEnabled=true};
    System.Windows.Automation.AutomationProperties.SetName(slider,labels[i]);slider.ValueChanged+=(s,e)=>EditStyle();
    line.Children.Add(slider);body.Children.Add(line);
   }
   speed.ItemsSource=new[]{T("静止","Still"),T("缓慢","Slow"),T("标准","Normal")};speed.Width=130;
   speed.SelectionChanged+=(s,e)=>EditStyle();
   body.Children.Add(SettingRow(T("动态效果速度","Motion speed"),T("控制流光与季节动画","Controls lighting and seasons"),speed,false));
   follow.Content=T("鼠标光影跟随","Pointer glow");seasons.Content=T("四季主题联动","Seasonal backdrop");
   var toggles=new WrapPanel();
   foreach(var toggle in new[]{follow,seasons}){
    toggle.Margin=new Thickness(0,4,18,6);toggle.Foreground=UiTheme.Text;
    toggle.Checked+=(s,e)=>EditStyle();toggle.Unchecked+=(s,e)=>EditStyle();toggles.Children.Add(toggle);
   }
   body.Children.Add(toggles);
   var calendar=new StackPanel{Margin=new Thickness(0,6,0,8)};
   var today=SolarDates.Today;int term=SolarDates.Term(today);
   calendar.Children.Add(new TextBlock{Text=T("二十四节气","Solar terms")+"   "+SolarDates.Caption(term)+"     "+T("下一个","Next")+"  "+SolarDates.Next(today),Foreground=MainWindow.LabelAccent,FontSize=12});
   for(int row=0;row<4;row++){
    var line=new UniformGrid{Columns=7,Margin=new Thickness(0,6,0,0)};
    line.Children.Add(new TextBlock{Text="春夏秋冬"[row].ToString(),Foreground=UiTheme.Text,FontWeight=FontWeights.SemiBold});
    for(int col=0;col<6;col++){
     int t=(2+row*6+col)%24;
     line.Children.Add(new TextBlock{Text=SolarDates.Names[t],Foreground=t==term?MainWindow.LabelAccent:UiTheme.Muted,ToolTip=today.Year+" / "+(t/2+1)+" / "+SolarDates.Day(today.Year,t)});
    }
    calendar.Children.Add(line);
   }
   calendar.SetBinding(VisibilityProperty,new System.Windows.Data.Binding("IsChecked"){Source=seasons,Converter=new BooleanToVisibilityConverter()});
   body.Children.Add(calendar);
   var reset=MainWindow.Button(T("恢复当前风格默认值","Reset this material"),()=>{styles[styleIndex]=MaterialStyle.Preset(styleIndex);SelectStyle(styleIndex);},false);
   reset.HorizontalAlignment=HorizontalAlignment.Left;body.Children.Add(reset);
   PreviewMouseMove+=(s,e)=>MaterialStyle.MoveLight(Background,this,e);
  }
  void SelectStyle(int i){
   loadingStyle=true;styleIndex=i;
   var m=styles[i];var v=m.Values();
   for(int j=0;j<5;j++)knobs[j].Value=v[j];
   speed.SelectedIndex=m.Speed;follow.IsChecked=m.Follow;seasons.IsChecked=m.Season;
   loadingStyle=false;EditStyle();
  }
  void EditStyle(){
   if(loadingStyle)return;
   var m=styles[styleIndex];var v=m.Values();
   for(int j=0;j<5;j++){
    v[j]=(int)knobs[j].Value;values[j].Text=v[j]+(j==1||j==4?" px":"%");
   }
   v[5]=speed.SelectedIndex;m.Set(v);m.Follow=follow.IsChecked==true;m.Season=seasons.IsChecked==true;
   var seasonColors=new[]{Colors.PaleVioletRed,Colors.DeepSkyBlue,Colors.DarkOrange,Colors.CornflowerBlue};
   for(int j=0;j<8;j++){
    choices[j].BorderBrush=j==styleIndex?MainWindow.LabelAccent:Brushes.Transparent;
    choices[j].Background=j==styleIndex?MainWindow.AccentTint(24):Brushes.Transparent;

    lights[j].Background=styles[j].Season?new SolidColorBrush(seasonColors[SolarDates.Season(SolarDates.Term(SolarDates.Today))]):MainWindow.AccentTint(178);
    lights[j].Effect=styles[j].Blur==0?null:new System.Windows.Media.Effects.BlurEffect{Radius=styles[j].Blur*.32};
    styles[j].Apply(samples[j],false);
    samples[j].CornerRadius=new CornerRadius(styles[j].Radius*.45);
   }
   string[] hints=Locale.Language=="en-US"?new[]{"Clear panels with subtle reflections","Softened backdrop and milky panels","Flat surfaces without wallpaper","Curved highlights with a moving glow","Soft pools of light over a blurred backdrop","Light panels lifted by soft shadows","Slow violet and turquoise gradients","Satin surfaces with gently shaded edges"}:new[]{"轻透面板，保留背景细节","柔化背景，增强面板遮盖力","平整色块，默认隐藏壁纸与季节背景","弧形高光，光影随指针移动","柔和光晕与弥散背景","轻盈面板与悬浮投影","紫色与青绿交融的流动渐变","细腻哑光与柔和明暗过渡"};
   styleHint.Text=hints[styleIndex];
   Background=m.Backdrop(UiTheme.Brush(UiTheme.DefaultBackground).Color,dynamicRendering.IsChecked==true);
   System.Windows.Shell.WindowChrome.GetWindowChrome(this).CornerRadius=new CornerRadius(m.Radius);
   foreach(var p in materialPanels){
    m.Apply(p,true);
    p.BorderThickness=new Thickness(1);
    p.BorderBrush=new SolidColorBrush(Color.FromArgb((byte)(m.Gloss*(UiTheme.IsLight?1.9:.8)),255,255,255));
   }
  }
  internal void VerifyCustomMaterial(string root){
   SelectStyle(3);
   for(int i=0;i<5;i++)knobs[i].Value=11+i;
   speed.SelectedIndex=0;follow.IsChecked=false;seasons.IsChecked=false;
   SelectStyle(6);
   if(knobs[0].Value!=styles[6].Transparency||knobs[0].Value==11)throw new Exception("Material settings leaked");
   SelectStyle(3);
   dynamicRendering.IsChecked=false;
   var edited=ReadPreferences();edited.Save(root);
   var loaded=Preferences.Load(root);var m=loaded.Material;
   if(loaded.DynamicRendering||m.Key!="liquid"||m.Transparency!=11||m.Blur!=12||m.Gloss!=13||m.Shadow!=14||m.Radius!=15||m.Speed!=0||m.Follow||m.Season)throw new Exception("Custom material round trip");
   ResetControls(loaded);
   if(dynamicRendering.IsChecked!=true||styleIndex!=0||styles[3].Transparency!=MaterialStyle.Preset(3).Transparency||loaded.Material.Transparency!=11)throw new Exception("Material reset changed saved data");
  }
  internal void VerifyMaterial(int index){
   SelectStyle(index);
   if(index==4)materialExpand.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   if(materialPanels.Count<2||styles[index].Key!=MaterialStyle.Keys[index]||materialPanels[0].Background==null)throw new Exception("Material preview mismatch");
  }
 }
}