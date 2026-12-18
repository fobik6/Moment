using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace Moment {
public partial class MainWindow {
 static readonly object thumbLock=new object();
 static readonly Dictionary<string,BitmapSource> thumbCache=new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
 static readonly Queue<string> thumbOrder=new Queue<string>();
 const int MaxThumbCache=256;
 sealed class ThumbnailGate {
  int running;
  internal void Wait(CancellationToken token){
   lock(this){
    while(running>=GpuAdapter.Workers){
     token.ThrowIfCancellationRequested();
     Monitor.Wait(this,100);
    }
    token.ThrowIfCancellationRequested();
    running++;
   }
  }
  internal void Release(){lock(this){running--;Monitor.PulseAll(this);}}
 }
 readonly ThumbnailGate thumbnailGate=new ThumbnailGate();
 readonly List<Action> documentThemeUpdates=new List<Action>();
 CancellationTokenSource thumbnailRound;
 CancellationToken thumbnailToken=CancellationToken.None;
 static BitmapSource TryGetThumbnail(string key){lock(thumbLock){BitmapSource bmp;return thumbCache.TryGetValue(key,out bmp)?bmp:null;}}
 static long thumbBytes;
 static long ImageBytes(BitmapSource bmp){
  return (long)bmp.PixelWidth*bmp.PixelHeight*Math.Max(4,(bmp.Format.BitsPerPixel+7)/8);
 }
 static void TrimThumbnails(long incoming){
  lock(thumbLock){
   while(thumbOrder.Count>0 && (thumbOrder.Count>=MaxThumbCache || thumbBytes+incoming>GpuAdapter.CacheBudget)){
    string oldest=thumbOrder.Dequeue();
    thumbBytes-=ImageBytes(thumbCache[oldest]);
    thumbCache.Remove(oldest);
   }
  }
 }
 static void PutThumbnail(string key,BitmapSource bmp){
  lock(thumbLock){
   long bytes=ImageBytes(bmp);
   if(thumbCache.ContainsKey(key)||bytes>GpuAdapter.CacheBudget)return;
   TrimThumbnails(bytes);
   thumbCache[key]=bmp;thumbOrder.Enqueue(key);thumbBytes+=bytes;
  }
 }
 static BitmapSource DecodeThumbnail(string path,int width){var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;if(width>0)image.DecodePixelWidth=width;image.UriSource=new Uri(path);image.EndInit();image.Freeze();return image;}
 static string ThumbKey(string path){try{return path+"|"+File.GetLastWriteTimeUtc(path).Ticks;}catch{return path;}}
 // Cancels the previous round of thumbnail decodes on every Refresh so switching
 // folders, filters or search queries does not waste thread-pool work.
 CancellationToken BeginThumbnailRound(){
  documentThemeUpdates.Clear();
  CancellationTokenSource previous=thumbnailRound;
  thumbnailRound=new CancellationTokenSource();
  thumbnailToken=thumbnailRound.Token;
  if(previous!=null){try{previous.Cancel();}catch{}}
  return thumbnailToken;
 }
 // Shared async thumbnail pipeline: bounded concurrency, cancellation per Refresh,
 // reuse of the gallery thumbnail cache for both grid and library cards.
 void LoadThumbnailAsync(string path,string key,bool video,int width,int height,Action<BitmapSource> apply){
  CancellationToken token=thumbnailToken;
  System.Windows.Threading.Dispatcher dispatcher=Dispatcher;
  ThumbnailGate gate=thumbnailGate;
  Task.Run(()=>{
   try{
    if(token.IsCancellationRequested)return;
    try{gate.Wait(token);}catch(OperationCanceledException){return;}
    try{
     if(token.IsCancellationRequested)return;
     BitmapSource decoded=TryGetThumbnail(key);
     if(decoded==null){
      decoded=video?VideoThumbnail.Extract(path,width,height):DecodeThumbnail(path,width);
      if(decoded!=null)PutThumbnail(key,decoded);
     }
     if(token.IsCancellationRequested)return;
     dispatcher.BeginInvoke(new Action(()=>{if(!token.IsCancellationRequested&&apply!=null)apply(decoded);}));
    }finally{gate.Release();}
   }catch(Exception ex){
    AppLog.Write("thumbnail",ex);
    try{if(!token.IsCancellationRequested&&apply!=null)dispatcher.BeginInvoke(new Action(()=>{if(!token.IsCancellationRequested)apply(null);}));}catch{}
   }
  });
 }
 static readonly Dictionary<double,ControlTemplate> circleTemplates=new Dictionary<double,ControlTemplate>();
 // Perfectly circular variant of the wash button template for overlay controls
 // (favorite heart, clear button). Cache is cleared on theme change so the
 // resolved wash color stays theme-correct.
 static ControlTemplate CircleButtonTemplate(double radius){ControlTemplate existing;if(circleTemplates.TryGetValue(radius,out existing))return existing;string radiusText=radius.ToString(System.Globalization.CultureInfo.InvariantCulture);var template=(ControlTemplate)UiTheme.ParseMarkup(@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='surface' CornerRadius='"+radiusText+@"' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'><Grid><Border x:Name='wash' CornerRadius='"+radiusText+@"' Background='#14FFFFFF' Visibility='Collapsed' IsHitTestVisible='False'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='wash' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.38'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");circleTemplates[radius]=template;return template;}
 internal static UIElement FileCover(Memory memory,List<Action> updates=null){
  if(memory.Document)return AppleDocumentVisual.BuildCardCover(memory.File,updates);
  string ext=Path.GetExtension(memory.File).TrimStart('.').ToUpperInvariant();
  string color=memory.Audio?"#7655CD":ext=="PDF"?"#C44749":ext.StartsWith("DOC")?"#316FC5":
   ext.StartsWith("XLS")||ext=="CSV"?"#188363":ext.StartsWith("PPT")?"#C65C27":"#546579";
  var tint=UiTheme.Brush(color);
  var panel=new StackPanel{Width=112,Margin=new Thickness(8)};
  var glyph=new System.Windows.Shapes.Path{
   Data=Geometry.Parse(memory.Audio?
    "M3,26 V38 M13,18 V46 M23,8 V56 M33,20 V44 M43,3 V61 M53,15 V49 M63,24 V40":
    "M6,3 H36 L53,20 V61 H6 Z M36,3 V20 H53 M17,30 H42 M17,40 H42 M17,50 H32"),
   Stroke=Brushes.White,StrokeThickness=memory.Audio?5:3,StrokeLineJoin=PenLineJoin.Round,
   StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
   Stretch=Stretch.Uniform,Width=76,Height=60,HorizontalAlignment=HorizontalAlignment.Center};
  panel.Children.Add(glyph);
  panel.Children.Add(new Border{HorizontalAlignment=HorizontalAlignment.Center,Background=Brushes.White,
   Padding=new Thickness(10,3,10,3),Margin=new Thickness(0,12,0,0),CornerRadius=new CornerRadius(6),
   Child=new TextBlock{Text=ext,Foreground=tint,FontWeight=FontWeights.Bold,FontSize=13}});
  return new Border{Background=new LinearGradientBrush(tint.Color,Color.FromRgb(27,34,55),55),
   Child=new Viewbox{Child=panel,StretchDirection=StretchDirection.DownOnly}};
 }
 Border BuildMemoryCard(Memory memory){var card=new Border{Tag=memory.Id,Width=250,Margin=new Thickness(0,0,14,14),CornerRadius=new CornerRadius(12),Background=UiTheme.Card,BorderBrush=PhotoCardBorder(memory),BorderThickness=new Thickness(1),Cursor=Cursors.Hand};card.SizeChanged+=(s,e)=>card.Clip=new RectangleGeometry(new Rect(0,0,card.ActualWidth,card.ActualHeight),12,12);var body=new StackPanel();card.Child=body;
  var preview=new Grid{Height=176,Background=UiTheme.Sunken};
  string path=lib.PathOf(memory);
  var img=new Image{Stretch=Stretch.UniformToFill};RenderOptions.SetBitmapScalingMode(img,BitmapScalingMode.HighQuality);preview.Children.Add(img);
  int pixels=GpuAdapter.ThumbnailWidth;
  string key=ThumbKey(path)+"|"+pixels;
  var cached=TryGetThumbnail(key);
  if(memory.External)preview.Children.Add(FileCover(memory,documentThemeUpdates));else if(cached!=null){img.Source=cached;}
  else if(!memory.Video){
   LoadThumbnailAsync(path,key,false,pixels,0,source=>{
    if(source!=null){img.Source=source;return;}
    var missing=Text("预览不可用",11,Muted);missing.HorizontalAlignment=HorizontalAlignment.Center;missing.VerticalAlignment=VerticalAlignment.Center;preview.Children.Add(missing);
   });
  }else{
   LoadThumbnailAsync(path,key,true,pixels,pixels*17/24,source=>{if(source!=null)img.Source=source;});
  }
  if(memory.Video){preview.Children.Add(new Border{Width=44,Height=44,CornerRadius=new CornerRadius(22),Background=new SolidColorBrush(Color.FromArgb(150,8,10,14)),BorderBrush=new SolidColorBrush(Color.FromArgb(60,255,255,255)),BorderThickness=new Thickness(1),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,IsHitTestVisible=false,Child=new System.Windows.Shapes.Path{Data=Geometry.Parse("M 0,0 L 0,16 L 13,8 Z"),Fill=UiTheme.OverlayText,Width=13,Height=16,Stretch=Stretch.Fill,Margin=new Thickness(3,0,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}});}
  var open=Button("",()=>{if(TryHandleCardSelection(memory,card))return;if(!memory.Video&&filter=="照片")SelectInspectorPhoto(memory);else Open(memory,false);},false);open.MouseDoubleClick+=(s,e)=>{if(!memory.Video&&filter=="照片"){Open(memory,false);e.Handled=true;}};open.Tag=null;open.ToolTip=!memory.Video&&filter=="照片"?CategoryText("选择照片 · 双击查看大图 · Ctrl点击多选：","Select photo · Double-click to open · Ctrl+Click multi-select: ")+memory.Name:CategoryText("打开 · Ctrl点击多选：","Open · Ctrl+Click multi-select: ")+memory.Name;open.Background=Brushes.Transparent;open.BorderBrush=Brushes.Transparent;open.Padding=new Thickness(0);open.Margin=new Thickness(0);preview.Children.Add(open);
  // Frosted circular favorite — filled accent heart when favorite, white outline otherwise.
  var favGlyph=new RailGlyph{Kind=RailAction.Favorites,Width=15,Height=15,Ink=UiTheme.OverlayText,Fill=memory.Favorite?Accent:null};
  Button favorite=null;
  Action toggleFavorite=()=>{memory.Favorite=!memory.Favorite;try{lib.Save();if(favorites){Refresh();}else{favGlyph.Ink=memory.Favorite?Accent:UiTheme.OverlayText;favGlyph.Fill=memory.Favorite?Accent:null;favorite.Opacity=memory.Favorite?1.0:0.85;favorite.ToolTip=memory.Favorite?CategoryText("取消收藏","Unfavorite"):CategoryText("收藏","Favorite");}}catch(Exception ex){memory.Favorite=!memory.Favorite;MessageBox.Show(this,ex.Message,Locale.Get("我的收藏"));}};
  favorite=Button("",toggleFavorite,false);favorite.Tag=null;favorite.ToolTip=memory.Favorite?CategoryText("取消收藏","Unfavorite"):CategoryText("收藏","Favorite");favorite.Width=30;favorite.Height=30;favorite.Padding=new Thickness(0);favorite.Margin=new Thickness(0,10,10,0);favorite.Template=CircleButtonTemplate(15);favorite.Background=new SolidColorBrush(Color.FromArgb(110,10,12,16));favorite.BorderBrush=new SolidColorBrush(Color.FromArgb(45,255,255,255));favorite.BorderThickness=new Thickness(1);favorite.HorizontalAlignment=HorizontalAlignment.Right;favorite.VerticalAlignment=VerticalAlignment.Top;favorite.Opacity=memory.Favorite?1.0:0.85;favorite.Content=favGlyph;preview.Children.Add(favorite);
  card.MouseEnter+=(s,e)=>{if(Interaction.Enabled){if(!selectedIds.Contains(memory.Id))card.BorderBrush=LabelAccent;card.Effect=CardShadow();favorite.Opacity=1.0;}};
  card.MouseLeave+=(s,e)=>{card.Effect=null;if(!selectedIds.Contains(memory.Id))card.BorderBrush=PhotoCardBorder(memory);favorite.Opacity=memory.Favorite?1.0:0.85;};
  card.ContextMenu=BuildCardContextMenu(memory,toggleFavorite);
  if(memory.Video){var type=new Border{CornerRadius=new CornerRadius(7),Padding=new Thickness(7,3,7,3),Background=new SolidColorBrush(Color.FromArgb(120,8,10,14)),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(8)};type.Child=new TextBlock{Text=Locale.Get("视频"),FontSize=9.5,Foreground=UiTheme.OverlayText};preview.Children.Add(type);}
  body.Children.Add(preview);
  // Two-tier footer: name, then date + folder chip with ghost remove on the right.
  var name=new TextBlock{Text=memory.Name,FontSize=13,FontWeight=FontWeights.Medium,Foreground=UiTheme.Text,TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=memory.Name,Margin=new Thickness(12,9,12,0)};var titleRow=new DockPanel();
  var edit=Button("",()=>RenameMemory(memory),false);
  edit.Tag=null;edit.ToolTip=CategoryText("重命名","Rename");edit.Width=28;edit.Height=26;
  edit.Margin=new Thickness(0,5,8,0);edit.Padding=new Thickness(5);edit.BorderThickness=new Thickness(0);
  var pen=new System.Windows.Shapes.Path{Data=Geometry.Parse("M2,14 L2,18 6,18 18,6 14,2 Z M11,5 L15,9"),Stroke=Muted,StrokeThickness=1.5,Stretch=Stretch.Uniform,StrokeLineJoin=PenLineJoin.Round};
  edit.Content=pen;edit.MouseEnter+=(s,e)=>pen.Stroke=LabelAccent;edit.MouseLeave+=(s,e)=>pen.Stroke=Muted;
  DockPanel.SetDock(edit,Dock.Right);titleRow.Children.Add(edit);titleRow.Children.Add(name);body.Children.Add(titleRow);
  var meta=new DockPanel{Margin=new Thickness(12,0,10,4)};
  var remove=Button("移除",()=>Remove(memory),false);remove.Tag=null;remove.FontSize=10.5;remove.Padding=new Thickness(5,2,5,2);remove.Margin=new Thickness(8,0,0,0);remove.Background=Brushes.Transparent;remove.BorderBrush=Brushes.Transparent;remove.Foreground=Muted;DockPanel.SetDock(remove,Dock.Right);meta.Children.Add(remove);
  if(memory.IsPhoto){
   var retouch=Button(CategoryText("修图","Edit"),()=>EditPhoto(memory),false);
   retouch.Tag=null;retouch.ToolTip=CategoryText("修图与 AI 照片修复","Edit and restore photo");
   retouch.FontSize=12;retouch.Padding=new Thickness(7,2,7,2);retouch.Margin=new Thickness(0);
   retouch.Foreground=LabelAccent;retouch.Background=AccentTint(24);retouch.BorderThickness=new Thickness(0);
   DockPanel.SetDock(retouch,Dock.Right);meta.Children.Add(retouch);
  }
  var metaLeft=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
  metaLeft.Children.Add(new TextBlock{Text=memory.Added.ToString("yyyy.MM.dd"),FontSize=11,Foreground=Muted,VerticalAlignment=VerticalAlignment.Center});
  meta.Children.Add(metaLeft);
  body.Children.Add(meta);body.Children.Add(BuildTagChips(memory));
  return card;
 }
}
}
