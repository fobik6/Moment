using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Automation;

namespace Moment {
 public partial class MainWindow {
  static FrameworkElement BinIcon(double size,Brush color){
   var path=new System.Windows.Shapes.Path{Data=Geometry.Parse("M3 6 H21 M9 6 V4 Q9 3 10 3 H14 Q15 3 15 4 V6 M5 6 L6 19 Q6 21 8 21 H16 Q18 21 18 19 L19 6 M10 10 L10.3 17 M14 10 L13.7 17"),
    Stroke=color,StrokeThickness=1.65,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Width=24,Height=24};
   return new Viewbox{Width=size,Height=size,Child=path};
  }
  internal Button TrashShortcut(){
   var b=Button("",ShowTrash,false);b.Tag=null;b.Width=34;b.Height=28;b.Margin=new Thickness(0,0,8,0);
   b.Padding=new Thickness(0);b.VerticalAlignment=VerticalAlignment.Center;b.BorderThickness=new Thickness(0);
   b.Background=Brushes.Transparent;b.FocusVisualStyle=null;b.HorizontalContentAlignment=HorizontalAlignment.Center;
   Action paint=()=>{
    bool active=b.IsMouseOver||b.IsKeyboardFocused;
    b.Content=BinIcon(22,active?LabelAccent:UiTheme.Muted);
    b.Background=active?AccentTint(26):Brushes.Transparent;
    b.ToolTip=CategoryText("最近删除","Recently deleted");
    AutomationProperties.SetName(b,b.ToolTip.ToString());
   };
   b.IsVisibleChanged+=(s,e)=>paint();b.MouseEnter+=(s,e)=>paint();b.MouseLeave+=(s,e)=>paint();b.IsKeyboardFocusedChanged+=(s,e)=>paint();paint();
   return b;
  }
  internal void ShowTrash(){
   if(removing||importing||(musicChannel!=null&&musicChannel.IsImporting))return;
   var w=BuildTrashWindow();w.Owner=this;w.ShowDialog();
  }
  Window BuildTrashWindow(){
   var w=new Window{Title=CategoryText("最近删除","Recently deleted"),Width=590,Height=424,MinWidth=490,MinHeight=320,
    WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,FontFamily=FontFamily,Foreground=UiTheme.Text,
    Background=preferences.Material.Backdrop(Ink.Color,false)};
   ModernInputs(w);DesktopChrome.InstallFrameless(w,44,preferences.Material.Radius);
   var panel=new DockPanel{Margin=new Thickness(22,10,22,20)};w.Content=panel;
   var bar=new DockPanel{Height=36};DockPanel.SetDock(bar,Dock.Top);panel.Children.Add(bar);
   var close=MakeCaptionButton("M2,2 L12,12 M12,2 L2,12",CategoryText("关闭","Close"),w.Close,true);
   DockPanel.SetDock(close,Dock.Right);bar.Children.Add(close);
   bar.Children.Add(BinIcon(24,LabelAccent));
   bar.Children.Add(new TextBlock{Text=w.Title,Foreground=UiTheme.Text,FontSize=18,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(9,0,0,0)});
   var hint=new TextBlock{FontSize=12,Foreground=UiTheme.Muted,Margin=new Thickness(2,6,0,16)};
   DockPanel.SetDock(hint,Dock.Top);panel.Children.Add(hint);
   var footer=new StackPanel{Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
   var notice=new TextBlock{Foreground=UiTheme.Text,TextWrapping=TextWrapping.Wrap,MaxHeight=54,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,0,10),Visibility=Visibility.Collapsed};
   footer.Children.Add(notice);
   var actions=new DockPanel{LastChildFill=false};footer.Children.Add(actions);
   var stack=new Grid();var surface=new Border{Child=stack,Padding=new Thickness(10)};
   preferences.Material.Apply(surface,false);panel.Children.Add(surface);
   var list=new ListBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=UiTheme.Text,HorizontalContentAlignment=HorizontalAlignment.Stretch};
   // Let the material panel paint the entire viewport, including unused rows.
   var viewport=new FrameworkElementFactory(typeof(ScrollViewer));
   viewport.SetValue(Control.BackgroundProperty,Brushes.Transparent);
   viewport.SetValue(Control.BorderThicknessProperty,new Thickness(0));
   viewport.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty,ScrollBarVisibility.Disabled);
   viewport.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
   viewport.SetValue(ScrollViewer.CanContentScrollProperty,true);
   viewport.SetValue(UIElement.FocusableProperty,false);
   viewport.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
   list.Template=new ControlTemplate(typeof(ListBox)){VisualTree=viewport};
   var template=new FrameworkElementFactory(typeof(Border));template.Name="row";
   template.SetValue(Border.CornerRadiusProperty,new CornerRadius(11));template.SetValue(Border.BackgroundProperty,Brushes.Transparent);
   template.SetValue(Border.PaddingProperty,new Thickness(14,10,14,10));template.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
   var rowTemplate=new ControlTemplate(typeof(ListBoxItem)){VisualTree=template};
   foreach(var prop in new[]{UIElement.IsMouseOverProperty,ListBoxItem.IsSelectedProperty}){
    var tr=new Trigger{Property=prop,Value=true};tr.Setters.Add(new Setter(Border.BackgroundProperty,AccentTint((byte)(prop==ListBoxItem.IsSelectedProperty?40:18)),"row"));rowTemplate.Triggers.Add(tr);
   }
   var itemStyle=new Style(typeof(ListBoxItem));itemStyle.Setters.Add(new Setter(Control.TemplateProperty,rowTemplate));list.ItemContainerStyle=itemStyle;
   stack.Children.Add(list);
   var empty=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
   empty.Children.Add(BinIcon(50,LabelAccent));
   empty.Children.Add(new TextBlock{Foreground=UiTheme.Text,Text=CategoryText("暂无最近删除的内容","No recently deleted items"),FontSize=17,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,15,0,6),TextAlignment=TextAlignment.Center});
   empty.Children.Add(new TextBlock{Text=CategoryText("移除的素材会显示在这里，可在 30 天内还原。","Removed items can be restored here for 30 days."),FontSize=12,Foreground=UiTheme.Muted,TextAlignment=TextAlignment.Center});
   stack.Children.Add(empty);
   int pending=0;
   Action reload=()=>{
    pending=0;notice.Visibility=Visibility.Collapsed;list.IsEnabled=true;list.Items.Clear();actions.Children.Clear();
    var items=lib.Trash.OrderByDescending(x=>x.DeletedAt).ToArray();
    bool none=items.Length==0;
    footer.Visibility=list.Visibility=hint.Visibility=none?Visibility.Collapsed:Visibility.Visible;
    empty.Visibility=none?Visibility.Visible:Visibility.Collapsed;
    hint.Text=items.Length+CategoryText(" 项   ·   移除 30 天后自动清理"," items   ·   Automatically removed after 30 days");
    foreach(var entry in items){
     var line=new DockPanel();int days=Math.Max(0,(int)Math.Ceiling((entry.DeletedAt.AddDays(30)-DateTime.UtcNow).TotalDays));
     var remaining=new TextBlock{Text=days+CategoryText(" 天后清理"," days left"),Foreground=UiTheme.Muted,FontSize=12,VerticalAlignment=VerticalAlignment.Center};
     DockPanel.SetDock(remaining,Dock.Right);line.Children.Add(remaining);
     var info=new StackPanel{Margin=new Thickness(0,0,12,0)};
     info.Children.Add(new TextBlock{Text=entry.Item.Name,Foreground=UiTheme.Text,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=entry.Item.Name});
     info.Children.Add(new TextBlock{Text=entry.DeletedAt.ToLocalTime().ToString("yyyy-MM-dd  HH:mm"),Foreground=UiTheme.Muted,Margin=new Thickness(0,3,0,0),FontSize=11});
     line.Children.Add(info);list.Items.Add(new ListBoxItem{Content=line,Tag=entry});
    }
    if(!none)list.SelectedIndex=0;
   };
   Action reset=null;
   Action<int> run=null;run=mode=>{
    var row=list.SelectedItem as ListBoxItem;if(row==null)return;
    var entry=(DeletedMemory)row.Tag;
    if(mode!=0&&pending!=mode){
     pending=mode;list.IsEnabled=false;actions.Children.Clear();notice.Visibility=Visibility.Visible;
     notice.Text=mode==1?CategoryText("永久删除后无法还原。确认删除 ","This cannot be undone. Delete ")+entry.Item.Name+"？":CategoryText("清空后所有项目都将永久删除，无法还原。","All items will be permanently deleted.");
     var confirm=Button(CategoryText("确认删除","Delete permanently"),()=>run(mode),false);
     confirm.Background=UiTheme.Brush("#C83945");confirm.Foreground=Brushes.White;
     var cancel=Button(CategoryText("取消","Cancel"),()=>reset(),false);
     foreach(var b in new[]{confirm,cancel}){DockPanel.SetDock(b,Dock.Right);actions.Children.Add(b);}
     cancel.Focus();return;
    }
    string error=null;
    try{
     if(mode==0){lib.Restore(new[]{entry});if(entry.Music&&musicChannel!=null)musicChannel.ReloadMusic();Refresh();}
     else foreach(var x in mode==1?new[]{entry}:lib.Trash.ToArray())lib.Purge(x);
     if(undoEntries!=null&&(mode==2||undoEntries.Contains(entry)))ForgetUndo();
    }catch(Exception ex){error=ex.Message;}
    reset();
    if(error!=null){footer.Visibility=notice.Visibility=Visibility.Visible;notice.Text=error;}
   };
   reset=()=>{
    reload();if(list.Items.Count==0)return;
    var clear=Button(CategoryText("清空回收站","Empty trash"),()=>run(2),false);
    clear.Background=Brushes.Transparent;clear.BorderThickness=new Thickness(0);clear.Foreground=UiTheme.Muted;
    actions.Children.Add(clear);
    foreach(var b in new[]{Button(CategoryText("还原","Restore"),()=>run(0),true),Button(CategoryText("彻底删除","Delete forever"),()=>run(1),false)}){
     DockPanel.SetDock(b,Dock.Right);actions.Children.Add(b);
    }
   };
   w.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){if(pending!=0)reset();else w.Close();e.Handled=true;}};
   reset();return w;
  }
 }
}
