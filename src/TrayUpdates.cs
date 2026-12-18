using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Forms=System.Windows.Forms;
[assembly:System.Reflection.AssemblyVersion("1.0.1.0")]
namespace Moment {
 internal sealed partial class MusicChannel {
  internal bool TrayReady {get{return !disposed&&!importing&&library.Items.Count>0;}}
  internal bool IsPlaying {get{return playing;}}
  internal string TrackTitle {get{return current==null?"":current.Name;}}
  internal void Transport(int direction){
   if(!TrayReady)return;
   if(direction==0)Toggle();
   else if(current==null)Start(library.Items[direction<0?library.Items.Count-1:0]);
   else Move(direction);
  }
 }
 public partial class MainWindow {
  Forms.NotifyIcon tray;
  Forms.ContextMenuStrip trayMenu;
  System.Drawing.Icon trayIcon;
  bool exiting;
  internal void SetupTray(){
   Closing+=(s,e)=>{
    if(exiting||!preferences.CloseToTray||!IsVisible||Application.Current.Dispatcher.HasShutdownStarted)return;
    try{
     if(tray==null)CreateTray();
     tray.Visible=true;
     e.Cancel=true;Hide();
    }catch{e.Cancel=false;}
   };
   Application.Current.SessionEnding+=(s,e)=>exiting=true;
   Closed+=(s,e)=>{
    if(tray!=null){tray.Visible=false;tray.Dispose();}
    if(trayMenu!=null)trayMenu.Dispose();
    if(trayIcon!=null)trayIcon.Dispose();
   };
  }
  internal void RestoreFromTray(){
   if(exiting)return;
   if(!IsVisible)Show();
   if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
   Activate();
   if(tray!=null)tray.Visible=false;
  }
  void CreateTray(){
   trayIcon=System.Drawing.Icon.ExtractAssociatedIcon(typeof(MainWindow).Assembly.Location);
   if(trayIcon==null)throw new InvalidOperationException();
   trayMenu=new Forms.ContextMenuStrip();
   var open=trayMenu.Items.Add("映集",null,(s,e)=>RestoreFromTray());
   var track=trayMenu.Items.Add("");track.Enabled=false;
   trayMenu.Items.Add(new Forms.ToolStripSeparator());
   var controls=new Forms.ToolStripItem[3];
   for(int i=0;i<3;i++){
    int direction=i-1;
    controls[i]=trayMenu.Items.Add("",null,(s,e)=>{if(musicChannel!=null)musicChannel.Transport(direction);});
   }
   trayMenu.Items.Add(new Forms.ToolStripSeparator());
   var exit=trayMenu.Items.Add("",null,(s,e)=>Dispatcher.BeginInvoke(new Action(()=>{exiting=true;Close();})));
   trayMenu.Opening+=(s,e)=>{
    bool ready=musicChannel!=null&&musicChannel.TrayReady;
    open.Text=CategoryText("打开映集","Open Moment");
    string title=ready?musicChannel.TrackTitle:"";
    track.Text=title.Length==0?CategoryText("尚未选择音乐","No track selected"):(title.Length>36?title.Substring(0,35)+"…":title).Replace("&","&&");
    controls[0].Text=CategoryText("上一首","Previous");
    controls[1].Text=ready&&musicChannel.IsPlaying?CategoryText("暂停","Pause"):CategoryText("播放","Play");
    controls[2].Text=CategoryText("下一首","Next");
    foreach(var button in controls)button.Enabled=ready;
    exit.Text=CategoryText("退出映集","Exit Moment");
   };
   tray=new Forms.NotifyIcon{Icon=trayIcon,Text="映集 · Moment",ContextMenuStrip=trayMenu};
   tray.DoubleClick+=(s,e)=>RestoreFromTray();
  }
 }
 public partial class SettingsWindow {
  CheckBox closeToTray;
  const string ReleaseRoot="https://github.com/fobik6/ones_workflow/releases/";
  static Version ReleaseVersion(Uri uri){
   if(uri==null||!uri.AbsoluteUri.StartsWith(ReleaseRoot+"tag/v",StringComparison.Ordinal))throw new InvalidDataException();
   Version v;
   if(!Version.TryParse(uri.Segments[uri.Segments.Length-1].Substring(1),out v)||v.Build<0)throw new InvalidDataException();
   return v;
  }
  static Version LatestRelease(){
   var req=(HttpWebRequest)WebRequest.Create(ReleaseRoot+"latest");
   req.Method="HEAD";req.UserAgent="Moment-Windows";req.AllowAutoRedirect=false;req.Timeout=10000;
   using(var response=(HttpWebResponse)req.GetResponse()){
    return ReleaseVersion(new Uri(req.RequestUri,response.Headers["Location"]));
   }
  }
  StackPanel AboutPage(){
   var page=Page(T("关于","About"),T("版本与更新","Version and updates"));
   var body=new StackPanel();
   body.Children.Add(new Image{Source=BrandMark.Render(192,true),Width=76,Height=76,Margin=new Thickness(0,15,0,8)});
   var version=typeof(SettingsWindow).Assembly.GetName().Version;
   body.Children.Add(new TextBlock{Text="映集  Moment",FontSize=22,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,HorizontalAlignment=HorizontalAlignment.Center});
   var info=new TextBlock{Text=T("当前版本  ","Current version  ")+version,Foreground=UiTheme.Muted,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,16)};
   body.Children.Add(info);
   var state=new TextBlock{Text=T("手动检查 GitHub 正式版更新，不会自动安装。","Check GitHub releases manually. Nothing installs automatically."),TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,Foreground=UiTheme.Muted,Margin=new Thickness(0,12,0,12)};
   var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
   var check=MainWindow.Button(T("检查更新","Check for updates"),()=>{},true);
   var visit=MainWindow.Button(T("查看发布页","Releases"),()=>{
    try{Process.Start(new ProcessStartInfo(ReleaseRoot+"latest"){UseShellExecute=true});}
    catch{state.Text=ReleaseRoot+"latest";}
   },false);
   check.Click+=async(s,e)=>{
    if(!check.IsEnabled)return;
    check.IsEnabled=false;state.Text=T("正在检查…","Checking…");
    try{
     var latest=await Task.Factory.StartNew<Version>(LatestRelease,CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default);
     state.Text=latest>version?T("发现新版本 v","Update available: v")+latest:T("暂无更新，最新正式版为 v","No update available. Latest release: v")+latest;
     visit.Content=latest>version?T("前往下载","Download"):T("查看发布页","Releases");
    }catch{state.Text=T("暂时无法检查更新，请重试或访问发布页。","Unable to check. Retry or open Releases.");}
    finally{check.IsEnabled=true;}
   };
   buttons.Children.Add(check);buttons.Children.Add(visit);body.Children.Add(buttons);body.Children.Add(state);
   page.Children.Add(WrapGroupedCard(body,new Thickness(16)));
   return page;
  }
  internal static void VerifyUpdateVersion(){
   if(ReleaseVersion(new Uri(ReleaseRoot+"tag/v1.10.0"))<=new Version(1,9,9))throw new Exception("Version ordering");
   try{ReleaseVersion(new Uri("https://example.org/tag/v9.0.0"));throw new Exception("Invalid release host");}catch(InvalidDataException){}
  }
 }
}