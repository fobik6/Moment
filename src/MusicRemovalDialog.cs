using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Moment {
 internal sealed partial class MusicChannel {
  Window MusicRemovalDialog(MusicItem item){
   bool en=Locale.Language=="en-US";
   string title=en?"Remove from music library?":"从音乐库移除？";
   var dialog=new Window{
    Title=title,Width=408,SizeToContent=SizeToContent.Height,WindowStyle=WindowStyle.None,
    AllowsTransparency=true,Background=Brushes.Transparent,ResizeMode=ResizeMode.NoResize,
    ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    FontFamily=new FontFamily("Microsoft YaHei UI"),UseLayoutRounding=true
   };
   var body=new StackPanel();
   var card=new Border{Margin=new Thickness(20),Padding=new Thickness(24),CornerRadius=new CornerRadius(22),
    Background=new LinearGradientBrush(Mix(SurfaceColor,AccentColor,UiTheme.IsLight?.09:.16),SurfaceColor,65),
    Effect=new DropShadowEffect{BlurRadius=18,ShadowDepth=4,Opacity=.22},Child=body};
   dialog.Content=card;
   var heading=new DockPanel();
   var note=Icon("M7 5 L22 1 V18 C22 24 12 25 12 20 C12 17 16 15 19 16 V7 L10 9 V21 C10 27 0 28 0 23 C0 20 4 18 7 19 Z",19);
   note.Fill=new SolidColorBrush(AccentColor);note.Margin=new Thickness(0,0,10,0);
   heading.Children.Add(note);
   heading.Children.Add(new TextBlock{Text=title,Foreground=UiTheme.Text,FontSize=18,FontWeight=FontWeights.SemiBold});
   body.Children.Add(heading);
   body.Children.Add(new TextBlock{Text=item.Name,ToolTip=item.Name,TextWrapping=TextWrapping.Wrap,
    TextTrimming=TextTrimming.CharacterEllipsis,LineHeight=22,MaxHeight=66,FontSize=14,
    Margin=new Thickness(0,16,0,5),Foreground=UiTheme.Text});
   body.Children.Add(new TextBlock{Text=en?"The original audio file will be kept.":"原始音乐文件会保留。",
    FontSize=13,Foreground=UiTheme.Muted,TextWrapping=TextWrapping.Wrap});
   var actions=new System.Windows.Controls.Primitives.UniformGrid{Rows=1,Columns=2,Margin=new Thickness(0,24,0,0)};
   var cancel=new Button{Content=en?"Cancel":"取消",IsCancel=true,Background=Tint(UiTheme.Text.Color,20),
    Foreground=UiTheme.Text,Margin=new Thickness(0,0,5,0)};
   var remove=new Button{Content=en?"Remove":"移除",Background=new SolidColorBrush(AccentColor),
    Foreground=Contrast,Margin=new Thickness(5,0,0,0)};
   foreach(var button in new[]{cancel,remove}){
    button.Template=transportTemplate;button.Height=38;button.FontSize=14;
    button.Cursor=Cursors.Hand;button.FontWeight=FontWeights.SemiBold;actions.Children.Add(button);
   }
   cancel.Click+=(s,e)=>dialog.DialogResult=false;
   remove.Click+=(s,e)=>dialog.DialogResult=true;
   dialog.Loaded+=(s,e)=>cancel.Focus();
   body.Children.Add(actions);
   return dialog;
  }
  bool ConfirmMusicRemoval(MusicItem item){
   var dialog=MusicRemovalDialog(item);
   dialog.Owner=Window.GetWindow(this);
   return dialog.ShowDialog()==true;
  }
  internal void VerifyMusicRemovalDialog(string folder){
   var dialog=MusicRemovalDialog(new MusicItem{Name="王冕 - 勉为其难"});
   var card=(Border)dialog.Content;dialog.Content=null;
   SettingsVerification.Render(card,408,240,System.IO.Path.Combine(folder,"music-remove.png"));
   dialog.Close();
  }
 }
}