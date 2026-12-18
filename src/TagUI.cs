using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Moment {
public partial class MainWindow {
 TextBox folderColor;
 static UIElement TagDot(string hex){
  return new Border{Width=9,Height=9,Background=UiTheme.Brush(hex),CornerRadius=new CornerRadius(5),Margin=new Thickness(0,0,7,0),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
 }
 UIElement ColorChoices(out TextBox field){
  var panel=new StackPanel{Margin=new Thickness(0,7,0,0)};
  var colors=new UniformGrid{Columns=8};
  var box=new TextBox{Background=UiTheme.Sunken,Foreground=UiTheme.Text,CaretBrush=UiTheme.Text,BorderBrush=UiTheme.Line,Text=lib.NextColor,MaxLength=7,Padding=new Thickness(5,3,5,3),ToolTip=CategoryText("自定义颜色 #RRGGBB","Custom color #RRGGBB")};
  field=box;
  foreach(string hex in Library.Palette){
   var dot=Button("",()=>box.Text=hex,false);
   dot.Tag=null;dot.ToolTip=hex;dot.Width=18;dot.Height=18;dot.Margin=new Thickness(0,2,0,6);
   dot.Padding=new Thickness(0);dot.Background=UiTheme.Brush(hex);dot.Template=CircleButtonTemplate(9);
   Action mark=()=>dot.BorderBrush=String.Equals(box.Text,hex,StringComparison.OrdinalIgnoreCase)?UiTheme.Text:Brushes.Transparent;
   dot.BorderThickness=new Thickness(2);box.TextChanged+=(s,e)=>mark();mark();colors.Children.Add(dot);
  }
  panel.Children.Add(colors);panel.Children.Add(box);return panel;
 }
 WrapPanel BuildTagChips(Memory m){
  var chips=new WrapPanel{Margin=new Thickness(12,0,6,9)};
  FillTagChips(chips,m);return chips;
 }
 void FillTagChips(WrapPanel chips,Memory m){
  chips.Children.Clear();
  foreach(var id in m.TagIds.Concat(new string[]{null})){
   var tag=lib.Categories.FirstOrDefault(c=>c.Id==id);
   string label=tag==null?(m.TagIds.Count==0?CategoryText("未分类 ▾","Uncategorized ▾"):"＋"):tag.Name;
   var content=new StackPanel{Orientation=Orientation.Horizontal};
   if(tag!=null)content.Children.Add(TagDot(tag.Color));
   content.Children.Add(new TextBlock{Text=label,Foreground=UiTheme.Text,FontSize=11,MaxWidth=112,TextTrimming=TextTrimming.CharacterEllipsis});
   Button chip=null;
   chip=Button("",()=>OpenTags(chips,m,chip),false);
   if(tag==null && m.TagIds.Count==0)content.Children.Add(DisclosureButton.Arrow(chip,"M 3,5 L 6,8 L 9,5"));
   chip.Content=content;chip.Tag=null;chip.ToolTip=label;chip.Template=CircleButtonTemplate(11);
   chip.Background=tag==null?UiTheme.Wash:UiTheme.Brush("#28"+tag.Color.Substring(1));
   chip.BorderThickness=new Thickness(0);chip.Padding=new Thickness(8,3,8,3);chip.Margin=new Thickness(0,0,5,4);
   chips.Children.Add(chip);
  }
 }
 void OpenTags(WrapPanel chips,Memory m,Button anchor){
  var popup=new Popup{Placement=PlacementMode.Bottom,PlacementTarget=chips,HorizontalOffset=anchor.TranslatePoint(new Point(),chips).X,StaysOpen=false,AllowsTransparency=true};
  bool dirty=false;popup.Child=BuildTagMenu(chips,m,()=>dirty=true);
  popup.Child.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;}};
  popup.Closed+=(s,e)=>{if(dirty)Refresh();};
  popup.IsOpen=true;
 }
 Border BuildTagMenu(WrapPanel chips,Memory m,Action onChange=null){
  var panel=new StackPanel();
  var rows=new StackPanel();
  panel.Children.Add(new ScrollViewer{Content=rows,MaxHeight=205,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  panel.Children.Add(new TextBlock{Text=CategoryText("新建标签","New tag"),Foreground=Muted,FontSize=11,Margin=new Thickness(0,8,0,5)});
  var line=new DockPanel();
  var input=new TextBox{Background=UiTheme.Sunken,Foreground=UiTheme.Text,CaretBrush=UiTheme.Text,BorderBrush=UiTheme.Line,MaxLength=32,Padding=new Thickness(6),ToolTip=CategoryText("新标签名称","New tag name")};
  input.Loaded+=(s,e)=>input.Focus();
  TextBox color;
  var palette=ColorChoices(out color);
  var error=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=UiTheme.Brush("#EF6666"),FontSize=11};
  Action changed=()=>{if(onChange!=null)onChange();error.Text="";FillTagChips(chips,m);RefreshCategoryNavigation();};
  Action<MemoryCategory> addRow=tag=>{
   var row=new DockPanel();row.Children.Add(TagDot(tag.Color));
   row.Children.Add(new TextBlock{Text=tag.Name,Foreground=UiTheme.Text,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=172});
   var check=new CheckBox{Content=row,IsChecked=m.TagIds.Contains(tag.Id),Padding=new Thickness(5,4,0,4),VerticalContentAlignment=VerticalAlignment.Center,ToolTip=tag.Name};
   check.Click+=(s,e)=>{try{lib.ToggleTag(m,tag.Id);changed();}catch(Exception ex){check.IsChecked=m.TagIds.Contains(tag.Id);error.Text=ex.Message;}};
   rows.Children.Add(check);
  };
  foreach(var tag in lib.Categories)addRow(tag);
  Action create=()=>{
   try{
    var tag=lib.CreateCategory(input.Text,color.Text);
    addRow(tag);if(onChange!=null)onChange();
    lib.ToggleTag(m,tag.Id);changed();
    ((CheckBox)rows.Children[rows.Children.Count-1]).IsChecked=true;
    ((CheckBox)rows.Children[rows.Children.Count-1]).BringIntoView();
    input.Clear();color.Text=lib.NextColor;input.Focus();
   }catch(Exception ex){error.Text=ex.Message;}
  };
  var submit=Button(CategoryText("创建","Create"),create,true);submit.Tag=null;submit.Margin=new Thickness(6,0,0,0);
  DockPanel.SetDock(submit,Dock.Right);line.Children.Add(submit);line.Children.Add(input);
  panel.Children.Add(line);panel.Children.Add(palette);panel.Children.Add(error);
  panel.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter&&(input.IsKeyboardFocused||color.IsKeyboardFocused)){create();e.Handled=true;}};
  return new Border{Width=254,Background=UiTheme.Raised,BorderBrush=UiTheme.Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(12),Padding=new Thickness(12),Child=panel};

 }
 IEnumerable<Memory> SearchTagsAndNames(IEnumerable<Memory> source,string query){
  var matches=new HashSet<string>(lib.Categories.Where(c=>c.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0).Select(c=>c.Id));
  return source.Where(m=>(m.Name??"").IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0||m.TagIds.Any(matches.Contains));
 }
 void AddStreamCards(List<Memory> list){
  var pending=new List<Action>();
  if(sortOrder==3){
   foreach(var m in list){var item=m;pending.Add(()=>cards.Children.Add(BuildMemoryCard(item)));}
  }else{
   foreach(var group in list.GroupBy(m=>sortOrder==2?m.CategoryId:m.Added.ToString("yyyyMMdd"))){
    var g=group.ToList();
    string key=group.Key;
    pending.Add(()=>{
     var header=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,cards.Children.Count==0?0:16,0,13)};
     string label;
     if(sortOrder==2){
      var tag=lib.Categories.FirstOrDefault(c=>c.Id==key);
      label=tag==null?CategoryText("未分类","Uncategorized"):tag.Name;
      if(tag!=null)header.Children.Add(TagDot(tag.Color));
     }else label=g[0].Added.ToString(CategoryText("yyyy年M月d日","MMMM d, yyyy"));
     header.Children.Add(new TextBlock{Text=label,FontSize=16,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text});
     header.Children.Add(new TextBlock{Text=g.Count.ToString(),FontSize=12,Foreground=Muted,Margin=new Thickness(10,4,0,0)});
     cards.Children.Add(header);
    });
    foreach(var m in g){var item=m;pending.Add(()=>cards.Children.Add(BuildMemoryCard(item)));}
   }
  }
  const int initialBatch=48;
  int index=0;
  while(index<pending.Count&&index<initialBatch)pending[index++]();
  if(index>=pending.Count)return;
  var token=thumbnailToken;
  Action pump=null;
  pump=()=>{
   if(token.IsCancellationRequested)return;
   int end=Math.Min(pending.Count,index+32);
   while(index<end)pending[index++]();
   ResizeCards();
   if(index<pending.Count)Dispatcher.BeginInvoke(pump,System.Windows.Threading.DispatcherPriority.Background);
  };
  Dispatcher.BeginInvoke(pump,System.Windows.Threading.DispatcherPriority.Background);
 }
}
}