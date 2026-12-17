using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace Moment {
 internal sealed class SeasonPreview : Window {
  readonly MaterialStyle style;
  readonly Grid canvas=new Grid{ClipToBounds=true};
  readonly Button[] seasons=new Button[4],terms=new Button[7];
  readonly TextBlock heading=new TextBlock{FontSize=26,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,TextAlignment=TextAlignment.Center};
  readonly TextBlock detail=new TextBlock{FontSize=13,Foreground=UiTheme.Muted,TextAlignment=TextAlignment.Center,Margin=new Thickness(0,7,0,0)};
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(33)};
  readonly Stopwatch clock=new Stopwatch();
  readonly Button pause;
  SeasonalBackdrop scene;
  int season,term;
  static string L(string zh,string en){return Locale.Language=="en-US"?en:zh;}
  static Button ActionButton(string name,Action action){
   var b=MainWindow.Button(name,action,false);
   b.Tag=null;b.Height=34;b.Margin=new Thickness(3);b.Padding=new Thickness(8,0,8,0);
   b.BorderThickness=new Thickness(0);b.Background=Brushes.Transparent;b.Foreground=UiTheme.Text;
   return b;
  }
  static Border Tray(UIElement content){
   return new Border{Child=content,Background=new SolidColorBrush(UiTheme.IsLight?Color.FromArgb(174,255,255,255):Color.FromArgb(182,30,32,41)),CornerRadius=new CornerRadius(16),Padding=new Thickness(4)};
  }
  internal SeasonPreview(MaterialStyle material){
   style=material;Title=L("四季与节气预览","Season preview");Width=860;Height=600;MinWidth=620;MinHeight=420;
   WindowStartupLocation=WindowStartupLocation.CenterOwner;ShowInTaskbar=false;
   FontFamily=new FontFamily("Microsoft YaHei UI");DesktopChrome.InstallFrameless(this,40);
   Background=material.Backdrop(UiTheme.Brush(UiTheme.DefaultBackground).Color,false);
   var root=new Grid();Content=root;root.Children.Add(canvas);
   var dock=new DockPanel{Margin=new Thickness(22,6,22,20)};root.Children.Add(dock);
   var title=new DockPanel{Height=36,Margin=new Thickness(0,0,0,10)};
   var close=MainWindow.MakeCaptionButton("M2,2 L12,12 M12,2 L2,12",L("关闭","Close"),Close,true);
   DockPanel.SetDock(close,Dock.Right);title.Children.Add(close);
   title.Children.Add(new TextBlock{Text=Title,Foreground=UiTheme.Text,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,FontSize=15});
   DockPanel.SetDock(title,Dock.Top);dock.Children.Add(title);
   var tabs=new UniformGrid{Rows=1,Columns=4};
   for(int i=0;i<4;i++){
    int k=i;seasons[i]=ActionButton(new[]{L("春季","Spring"),L("夏季","Summer"),L("秋季","Autumn"),L("冬季","Winter")}[i],()=>Select(k,-1));
    tabs.Children.Add(seasons[i]);
   }
   var top=Tray(tabs);top.Width=368;DockPanel.SetDock(top,Dock.Top);dock.Children.Add(top);
   var footer=new StackPanel();
   var strip=new UniformGrid{Rows=1,Columns=7};
   for(int i=0;i<7;i++){
    int k=i;terms[i]=ActionButton("",()=>Select(season,k==0?-1:(season*6+1+k)%24));strip.Children.Add(terms[i]);
   }
   footer.Children.Add(strip);
   var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,0)};
   controls.Children.Add(ActionButton(L("上一节气","Previous"),()=>Step(-1)));
   pause=ActionButton(L("暂停","Pause"),Toggle);controls.Children.Add(pause);
   controls.Children.Add(ActionButton(L("下一节气","Next"),()=>Step(1)));
   controls.Children.Add(ActionButton(L("回到今天","Today"),Today));
   footer.Children.Add(controls);var bottom=Tray(footer);DockPanel.SetDock(bottom,Dock.Bottom);dock.Children.Add(bottom);
   var center=new StackPanel{Margin=new Thickness(0,0,0,56),VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false};
   center.Children.Add(heading);center.Children.Add(detail);dock.Children.Add(center);
   timer.Tick+=(s,e)=>scene.Advance(clock.Elapsed.TotalSeconds*(style.Speed==1?.4:1));
   Loaded+=(s,e)=>{clock.Start();timer.Start();};
   Closed+=(s,e)=>{timer.Stop();clock.Stop();};
   PreviewKeyDown+=(s,e)=>{
    if(e.Key==Key.Escape)Close();else if(e.Key==Key.Left)Step(-1);else if(e.Key==Key.Right)Step(1);else return;
    e.Handled=true;
   };
   Today();
  }
  void Toggle(){
   if(clock.IsRunning){clock.Stop();timer.Stop();pause.Content=L("继续","Resume");}
   else{clock.Start();timer.Start();pause.Content=L("暂停","Pause");}
  }
  void Today(){int t=SolarDates.Term(SolarDates.Today);Select(SolarDates.Season(t),t);}
  void Step(int direction){
   int next=(term<0?season*6+(direction>0?2:7):(term+direction+24)%24);
   Select(SolarDates.Season(next),next);
  }
  static void Mark(Button b,bool active){
   b.Background=active?MainWindow.AccentTint(42):Brushes.Transparent;
   b.Foreground=active?MainWindow.LabelAccent:UiTheme.Text;
   b.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
  }
  void Select(int s,int t){
   season=s;term=t;
   for(int i=0;i<4;i++)Mark(seasons[i],i==s);
   for(int i=0;i<7;i++){
    int index=i==0?-1:(s*6+1+i)%24;
    terms[i].Content=i==0?L("仅四季","Season"):SolarDates.Names[index];Mark(terms[i],index==t);
   }
   bool dim=!UiTheme.IsLight||t==4||t==12||t==18;
   heading.Foreground=detail.Foreground=dim?Brushes.White:new SolidColorBrush(Color.FromRgb(34,52,65));
   heading.Text=t<0?seasons[s].Content.ToString():SolarDates.Caption(t);
   string[] effects={"寒江飞雪","冰面闪光","落英随风","细雨斜落","春雷破云","花瓣轻舞","薄雾飘花","雨落涟漪","青叶翻飞","水满微澜","金波闪烁","日光流转","萤火浮动","热浪升腾","清风过境","轻岚流动","晨露滑落","秋叶翩飞","寒露凝珠","霜光流转","初冬薄雾","细雪轻旋","雪晶翻飞","冬阳初升"};
   detail.Text=t<0?L("仅展示季节背景","Season only"):effects[t]+"   ·   "+(t/2+1)+"月"+SolarDates.Day(SolarDates.Today.Year,t)+"日";
   canvas.Children.Clear();scene=new SeasonalBackdrop(3+s*3,UiTheme.IsLight,t,style.Blur){Showcase=true};canvas.Children.Add(scene);
   clock.Restart();if(!timer.IsEnabled)clock.Stop();scene.Advance(0);
  }
  internal static void Verify(string path){
   var preview=new SeasonPreview(MaterialStyle.Preset(0));
   for(int s=0;s<4;s++){
    preview.seasons[s].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    if(preview.term!=-1||preview.season!=s)throw new Exception("Season selection");
    for(int i=1;i<=6;i++){
     preview.terms[i].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
     if(preview.term!=(s*6+1+i)%24)throw new Exception("Term selection");
    }
   }
   preview.Step(1);if(preview.term!=2)throw new Exception("Season wrap");
   preview.Toggle();preview.Toggle();preview.Today();
   if(preview.timer.IsEnabled||preview.term!=SolarDates.Term(SolarDates.Today))throw new Exception("Preview controls");
   SettingsVerification.Render(preview,860,600,System.IO.Path.Combine(path,"season-preview.png"));preview.Close();
  }
 }
}