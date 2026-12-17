using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace Moment {
public partial class MainWindow {
 // ---- 资源库视图：参考 iOS App 资源库的分组卡片布局 ----
 // true = 分组资源库（默认）；false = 经典照片流
 bool libraryView=false;
 Button libraryToggle;
 Border librarySearchBar;
 TextBox librarySearchBox;
 TextBlock librarySearchHint;
 DispatcherTimer librarySearchTimer;
 string libraryQuery="";

 sealed class LibrarySection {public string Id;public string Name;public List<Memory> Items;}

 // Refined iOS-style collection tints: deep but vivid, harmonious in both themes
 // (white labels always sit on the tile, like the App Library).
 static readonly string[][] Tints=new[]{
  new[]{"#4E7FB8","#2C4F82"},new[]{"#6A5AA8","#43386E"},new[]{"#B0567E","#7C3358"},new[]{"#C08A45","#8A5C24"},
  new[]{"#4E9A78","#2E6B51"},new[]{"#7D6BB8","#54448A"},new[]{"#B4655F","#7F3F3A"},new[]{"#4E97A6","#2C6672"}
 };
 static Brush TintBrush(int index){var p=Tints[index%Tints.Length];var a=(Color)ColorConverter.ConvertFromString(p[0]);var b=(Color)ColorConverter.ConvertFromString(p[1]);return new LinearGradientBrush(Color.FromArgb(235,a.R,a.G,a.B),Color.FromArgb(235,b.R,b.G,b.B),70);}

 // Gentle scale lift used on library tiles (and reusable elsewhere).
 static readonly TimeSpan LiftDuration=TimeSpan.FromMilliseconds(150);
 void AnimateLift(Border card,bool on){
  if(card==null)return;
  var scale=card.RenderTransform as ScaleTransform;
  if(scale==null){scale=new ScaleTransform(1,1);card.RenderTransform=scale;card.RenderTransformOrigin=new Point(.5,.5);}
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
  scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);
  double target=on?1.03:1.0;
  if(Interaction.Enabled){
   var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(scale.ScaleX,target,LiftDuration){EasingFunction=ease});
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(scale.ScaleY,target,LiftDuration){EasingFunction=ease});
  }else{scale.ScaleX=scale.ScaleY=target;}
  if(on&&Interaction.Enabled)card.Effect=CardShadow();else card.Effect=null;
 }

 UIElement BuildLibrarySearchBar(){
  librarySearchHint=new TextBlock{Text=CategoryText("搜索名称与标签","Search names and tags"),FontSize=12,Foreground=UiTheme.Muted,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,0,0)};
  librarySearchBox=new TextBox{Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=UiTheme.Text,CaretBrush=UiTheme.Text,FontSize=12,VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(0),Margin=new Thickness(0)};
  AutomationProperties.SetName(librarySearchBox,CategoryText("搜索名称与标签","Search names and tags"));
  // 180 ms debounce: rebuilding every card on each keystroke is expensive.
  librarySearchTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
  librarySearchTimer.Tick+=(s,e)=>{librarySearchTimer.Stop();Refresh();};
  var clearSearch=Button("×",()=>{librarySearchBox.Clear();librarySearchBox.Focus();},false);clearSearch.Tag=null;clearSearch.Width=22;clearSearch.Height=22;clearSearch.Padding=new Thickness(0);clearSearch.Margin=new Thickness(0);clearSearch.Template=CircleButtonTemplate(11);clearSearch.Background=Brushes.Transparent;clearSearch.BorderBrush=Brushes.Transparent;clearSearch.BorderThickness=new Thickness(0);clearSearch.Foreground=UiTheme.Muted;clearSearch.FontSize=13;clearSearch.ToolTip=CategoryText("清除搜索","Clear search");clearSearch.Visibility=Visibility.Collapsed;AutomationProperties.SetName(clearSearch,clearSearch.ToolTip as string);
  librarySearchBox.TextChanged+=(s,e)=>{
   libraryQuery=librarySearchBox.Text??"";
   librarySearchHint.Visibility=string.IsNullOrEmpty(libraryQuery)?Visibility.Visible:Visibility.Collapsed;
   clearSearch.Visibility=string.IsNullOrEmpty(libraryQuery)?Visibility.Collapsed:Visibility.Visible;
   librarySearchTimer.Stop();
   librarySearchTimer.Start();
  };
  var input=new Grid();input.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(26)});input.ColumnDefinitions.Add(new ColumnDefinition());input.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(26)});
  var glass=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 10,10 m -6,0 a 6,6 0 1,0 12,0 a 6,6 0 1,0 -12,0 M 14.5,14.5 L 19,19"),Stroke=UiTheme.Muted,StrokeThickness=1.6,Width=18,Height=18,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
  Grid.SetColumn(glass,0);input.Children.Add(glass);
  var cell=new Grid();cell.Children.Add(librarySearchHint);cell.Children.Add(librarySearchBox);Grid.SetColumn(cell,1);input.Children.Add(cell);
  Grid.SetColumn(clearSearch,2);input.Children.Add(clearSearch);
  var shell=new Border{Child=input,CornerRadius=new CornerRadius(19),Background=UiTheme.Raised,BorderBrush=UiTheme.Hairline,BorderThickness=new Thickness(1),Padding=new Thickness(12,0,4,0),Height=38};
  // Crisp accent ring while focused — matches the TextBox focus style.
  librarySearchBox.GotKeyboardFocus+=(s,e)=>shell.BorderBrush=LabelAccent;
  librarySearchBox.LostKeyboardFocus+=(s,e)=>shell.BorderBrush=UiTheme.Hairline;
  var bar=new Grid{HorizontalAlignment=HorizontalAlignment.Center,Width=560,Margin=new Thickness(0,0,0,14)};bar.ColumnDefinitions.Add(new ColumnDefinition());bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(440)});bar.ColumnDefinitions.Add(new ColumnDefinition());Grid.SetColumn(shell,1);bar.Children.Add(shell);
  librarySearchBar=new Border{Child=bar,BorderThickness=new Thickness(0),Background=Brushes.Transparent};
  return librarySearchBar;
 }

 List<LibrarySection> LibrarySections(){
  var result=new List<LibrarySection>();
  IEnumerable<Memory> pool=CategoryScope();
  if(!string.IsNullOrWhiteSpace(libraryQuery)){string q=libraryQuery.Trim();pool=SearchTagsAndNames(pool,q).ToList();}
  var all=pool.OrderByDescending(x=>x.Added).ToList();
  AddSection(result,"suggest",CategoryText("建议","Suggested"),all.Take(4).ToList());
  AddSection(result,"recent",CategoryText("最近添加","Recently added"),all.Where(x=>x.Added>=DateTime.Now.AddDays(-30)).Take(4).ToList());
  AddSection(result,"favorites",CategoryText("我的收藏","Favorites"),all.Where(x=>x.Favorite).Take(4).ToList());
  foreach(var cat in lib.Categories)AddSection(result,cat.Id,cat.Name,all.Where(x=>x.TagIds.Contains(cat.Id)).Take(4).ToList());
  AddSection(result,"unclassified",CategoryText("未分类","Uncategorized"),all.Where(x=>!lib.HasCategory(x.CategoryId)).Take(4).ToList());
  if(!string.IsNullOrWhiteSpace(libraryQuery)){string q=libraryQuery.Trim();result=result.Where(s=>s.Name.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0||s.Items.Count>0).ToList();}
  return result;
 }
 void AddSection(List<LibrarySection> list,string id,string name,List<Memory> items){list.Add(new LibrarySection{Id=id,Name=name,Items=items});}

 void RefreshLibrary(){
  if(librarySearchBar==null)return;
  if(lib.Items.Count==0){cards.Children.Add(EmptyState());return;}
  var sections=LibrarySections();
  if(visibleCount!=null)visibleCount.Text=sections.Count+CategoryText(" 个分组 · 点击卡片查看"," groups · Click a card to open");
  int index=0;
  foreach(var section in sections){var card=BuildLibraryCard(section,index);cards.Children.Add(card);if(Interaction.Enabled)card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)){BeginTime=TimeSpan.FromMilliseconds(Math.Min(index++*18,150))});}
 }

 UIElement PlaceholderGlyph(){return new RailGlyph{Kind=RailAction.Folders,Ink=new SolidColorBrush(Color.FromArgb(120,255,255,255)),Width=22,Height=22,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};}
 static UIElement VideoBadge(){return new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,0 L 0,18 L 14,9 Z"),Fill=UiTheme.OverlayText,Width=14,Height=18,Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Opacity=.85};}

 Border BuildLibraryCard(LibrarySection section,int index){
  var card=new Border{Tag="librarycard",Width=176,Height=158,Margin=new Thickness(0,0,12,12),CornerRadius=new CornerRadius(20),Padding=new Thickness(10,10,10,9),Background=TintBrush(index),BorderBrush=new SolidColorBrush(Color.FromArgb(60,255,255,255)),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};
  card.SizeChanged+=(s,e)=>card.Clip=new RectangleGeometry(new Rect(0,0,card.ActualWidth,card.ActualHeight),20,20);
  card.ToolTip=section.Name+" · "+section.Items.Count+CategoryText(" 个回忆（点击进入）"," memories (click to open)");
  var body=new StackPanel();var grid=new Grid{Height=102};
  grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
  grid.RowDefinitions.Add(new RowDefinition());grid.RowDefinitions.Add(new RowDefinition());
  for(int k=0;k<4;k++){
   var cell=new Border{CornerRadius=new CornerRadius(9),Background=new SolidColorBrush(Color.FromArgb(40,0,0,0)),Margin=new Thickness(2.5)};
   cell.SizeChanged+=(s,e)=>cell.Clip=new RectangleGeometry(new Rect(0,0,cell.ActualWidth,cell.ActualHeight),9,9);
   if(k<section.Items.Count){
    var m=section.Items[k];
    string path=lib.PathOf(m);
    string key=ThumbKey(path);
    var cached=TryGetThumbnail(key);
    if(m.External)cell.Child=FileCover(m,documentThemeUpdates);else if(m.Video){
     // Keep the play badge as the fallback; the shell thumbnail is layered beneath it.
     var layer=new Grid();layer.Children.Add(VideoBadge());cell.Child=layer;
     if(cached!=null)layer.Children.Insert(0,new Image{Source=cached,Stretch=Stretch.UniformToFill});
     else LoadThumbnailAsync(path,key,true,480,340,source=>{if(source!=null)layer.Children.Insert(0,new Image{Source=source,Stretch=Stretch.UniformToFill});});
    }else{
     var image=new Image{Stretch=Stretch.UniformToFill};cell.Child=image;
     if(cached!=null)image.Source=cached;
     else LoadThumbnailAsync(path,key,false,480,0,source=>{if(source!=null)image.Source=source;else cell.Child=PlaceholderGlyph();});
    }
   }else cell.Child=PlaceholderGlyph();
   Grid.SetRow(cell,k/2);Grid.SetColumn(cell,k%2);grid.Children.Add(cell);
  }
  body.Children.Add(grid);
  // Title row: name left, count pill right (App Library style).
  var labelRow=new DockPanel{Margin=new Thickness(2,8,2,0)};
  var countPill=new Border{CornerRadius=new CornerRadius(8),Padding=new Thickness(6,1,6,1),Background=new SolidColorBrush(Color.FromArgb(45,255,255,255)),VerticalAlignment=VerticalAlignment.Center,Child=new TextBlock{Text=section.Items.Count.ToString(),FontSize=10.5,Foreground=Brushes.White,Opacity=.9}};
  DockPanel.SetDock(countPill,Dock.Right);labelRow.Children.Add(countPill);
  var label=new TextBlock{Text=section.Name,FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=Brushes.White,TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,0,8,0),ToolTip=section.Name};
  labelRow.Children.Add(label);
  body.Children.Add(labelRow);card.Child=body;
  AutomationProperties.SetName(card,section.Name+CategoryText(" 分组"," group"));
  card.MouseLeftButtonUp+=(s,e)=>{OpenLibrarySection(section);e.Handled=true;};
  card.MouseEnter+=(s,e)=>{card.BorderBrush=new SolidColorBrush(Color.FromArgb(235,255,255,255));AnimateLift(card,true);};
  card.MouseLeave+=(s,e)=>{card.BorderBrush=new SolidColorBrush(Color.FromArgb(60,255,255,255));AnimateLift(card,false);};
  return card;
 }

 void ResizeLibraryCards(){
  var scroll=libraryPanel==null?null:libraryPanel.Child as ScrollViewer;
  double available=scroll!=null&&scroll.ViewportWidth>0?scroll.ViewportWidth:Math.Max(440,(root.ActualWidth>0?root.ActualWidth:Width-32)-root.ColumnDefinitions[0].Width.Value-root.ColumnDefinitions[1].Width.Value-54);
  int columns=Math.Max(1,(int)((available+12)/188));
  double w=Math.Max(150,(available-12*(columns-1))/columns-8);
  foreach(FrameworkElement c in cards.Children){string tag=c.Tag as string;if(tag=="librarycard")c.Width=w;else if(tag=="empty"){c.Width=Math.Max(300,available-2);c.MinHeight=Math.Max(320,scroll!=null&&scroll.ViewportHeight>0?scroll.ViewportHeight-2:400);}}
 }

 void UpdateLibraryToggle(){if(sortButton!=null)sortButton.Visibility=libraryView?Visibility.Collapsed:Visibility.Visible;if(libraryToggle==null)return;libraryToggle.Content=CategoryText(libraryView?"照片流":"资源库",libraryView?"Photo stream":"Library");}
 void ToggleLibraryView(){libraryView=!libraryView;if(libraryView){selectedCategoryId=null;favorites=false;recentOnly=false;filter="全部";LeaveTagPage();}UpdateLibraryToggle();Refresh();}
 void OpenLibrarySection(LibrarySection section){
  libraryView=false;UpdateLibraryToggle();
  switch(section.Id){
   case "suggest":ShowRailHome();break;
   case "recent":ShowRailRecent();break;
   case "favorites":ShowRailFavorites();break;
   case "unclassified":SelectFolder("");break;
   default:SelectFolder(section.Id);break;
  }
 }
}
}
