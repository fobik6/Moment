using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Moment {
public partial class MainWindow {
 Grid photoWorkspace;Border photoInspector;StackPanel inspectorBody,colorEditor,colorRows,metaBody;Border colorPreview;TextBlock colorMessage;WrapPanel colorLegend;Button saveColor;CheckBox gradientChoice;Slider gradientAngle;
 Image inspectorPreview;
 Memory inspectorPhoto;PhotoAnalysis inspectorAnalysis;List<string> draftColors;bool rebuildingColors,inspectorClosed,inspectorVisible;int inspectorRequest;
 readonly Dictionary<string,PhotoAnalysis> photoAnalysisCache=new Dictionary<string,PhotoAnalysis>();
 UIElement BuildPhotoWorkspace(DockPanel gallery){
  photoWorkspace=new Grid();photoWorkspace.ColumnDefinitions.Add(new ColumnDefinition());photoWorkspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});photoWorkspace.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});photoWorkspace.Children.Add(gallery);
  inspectorSplitter=new GridSplitter{
   Width=6,HorizontalAlignment=HorizontalAlignment.Stretch,VerticalAlignment=VerticalAlignment.Stretch,
   ResizeDirection=GridResizeDirection.Columns,ResizeBehavior=GridResizeBehavior.PreviousAndNext,
   ShowsPreview=false,Cursor=System.Windows.Input.Cursors.SizeWE,Background=Brushes.Transparent,Visibility=Visibility.Collapsed
  };
  inspectorSplitter.MouseEnter+=(s,e)=>inspectorSplitter.Background=UiTheme.Hairline;
  inspectorSplitter.MouseLeave+=(s,e)=>inspectorSplitter.Background=Brushes.Transparent;
  Grid.SetColumn(inspectorSplitter,1);photoWorkspace.Children.Add(inspectorSplitter);
  inspectorBody=new StackPanel{Margin=new Thickness(16,0,16,18)};
  inspectorContent=new StackPanel();
  inspectorScroll=new ScrollViewer{Content=inspectorContent,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  photoInspector=Glass(inspectorScroll,new Thickness(0));photoInspector.Visibility=Visibility.Collapsed;
  Grid.SetColumn(photoInspector,2);photoWorkspace.Children.Add(photoInspector);
  Closed+=(s,e)=>{inspectorClosed=true;inspectorRequest++;photoAnalysisCache.Clear();};return photoWorkspace;
 }
 GridSplitter inspectorSplitter;
 StackPanel inspectorContent;
 ScrollViewer inspectorScroll;
 double inspectorWidth=280;
 void UpdateInspectorWidth(){
  if(photoWorkspace==null)return;
  bool show=filter=="照片"&&inspectorVisible;
  var column=photoWorkspace.ColumnDefinitions[2];
  if(show==(photoInspector.Visibility==Visibility.Visible))return;
  if(!show)inspectorWidth=column.Width.Value;
  photoInspector.Visibility=inspectorSplitter.Visibility=show?Visibility.Visible:Visibility.Collapsed;
  photoWorkspace.ColumnDefinitions[1].Width=new GridLength(show?6:0);
  column.MinWidth=show?260:0;column.MaxWidth=560;
  column.Width=new GridLength(show?inspectorWidth:0);
 }
 void HidePhotoInspector(){inspectorVisible=false;inspectorPhoto=null;inspectorAnalysis=null;inspectorPreview=null;inspectorRequest++;inspectorBody.Children.Clear();inspectorContent.Children.Clear();UpdateInspectorWidth();UpdatePhotoCardSelection();}
 TextBlock InspectorText(string value,double size,Brush brush){var text=Text(value,size,brush);text.Tag=null;return text;}
 Button InspectorCloseButton(){
  var close=new Button{Width=30,Height=30,Margin=new Thickness(10),HorizontalAlignment=HorizontalAlignment.Right,
   VerticalAlignment=VerticalAlignment.Top,Cursor=System.Windows.Input.Cursors.Hand,ToolTip=CategoryText("收起图片信息","Hide photo details")};
  var circle=new FrameworkElementFactory(typeof(Border));
  circle.SetValue(Border.CornerRadiusProperty,new CornerRadius(15));
  circle.SetValue(Border.BackgroundProperty,new SolidColorBrush(Color.FromArgb(170,15,20,25)));
  circle.SetValue(Border.BorderBrushProperty,new SolidColorBrush(Color.FromArgb(180,255,255,255)));
  circle.SetValue(Border.BorderThicknessProperty,new Thickness(1));
  var glyph=new FrameworkElementFactory(typeof(TextBlock));
  glyph.SetValue(TextBlock.TextProperty,"×");glyph.SetValue(TextBlock.FontSizeProperty,18.0);
  glyph.SetValue(TextBlock.ForegroundProperty,Brushes.White);
  glyph.SetValue(HorizontalAlignmentProperty,HorizontalAlignment.Center);
  glyph.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
  circle.AppendChild(glyph);close.Template=new ControlTemplate(typeof(Button)){VisualTree=circle};
  System.Windows.Automation.AutomationProperties.SetName(close,close.ToolTip as string);
  close.Click+=(s,e)=>HidePhotoInspector();return close;
 }
  void AddInspectorPreview(Memory photo){
  inspectorContent.Children.Clear();inspectorBody.Children.Clear();
  var stage=new Grid{Height=150,Margin=new Thickness(0,0,0,12),Background=UiTheme.Brush("#101719"),ClipToBounds=true};
  try{var source=LoadPhotoPreview(lib.PathOf(photo),720);inspectorPreview=new Image{Source=source,Stretch=Stretch.UniformToFill,IsHitTestVisible=false};stage.Children.Add(inspectorPreview);}
  catch{inspectorPreview=new Image{IsHitTestVisible=false};stage.Children.Add(inspectorPreview);var unavailable=InspectorText(CategoryText("预览不可用","Preview unavailable"),11,Muted);unavailable.HorizontalAlignment=HorizontalAlignment.Center;unavailable.VerticalAlignment=VerticalAlignment.Center;stage.Children.Add(unavailable);}
  var open=Button("",()=>Open(photo,false),false);open.Tag=null;open.Margin=new Thickness(0);open.Padding=new Thickness(0);open.Background=Brushes.Transparent;open.BorderBrush=Brushes.Transparent;open.ToolTip=CategoryText("点击查看大图","Click to open full image");System.Windows.Automation.AutomationProperties.SetName(open,open.ToolTip as string);stage.Children.Add(open);if(Interaction.Enabled)stage.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(220)));stage.Children.Add(InspectorCloseButton());
  var editPhoto=Button(CategoryText("修图与 AI 修复","Edit & restore"),()=>EditPhoto(photo),true);
  editPhoto.Tag=null;editPhoto.Margin=new Thickness(0,0,0,12);
  inspectorContent.Children.Add(stage);inspectorContent.Children.Add(editPhoto);inspectorContent.Children.Add(inspectorBody);
 }
 async void RefreshPhotoInspector(){
  if(photoInspector==null||inspectorClosed)return;int request=++inspectorRequest;
  if(filter!="照片"||carouselPhotos.Count==0||(inspectorPhoto!=null&&!carouselPhotos.Contains(inspectorPhoto))){HidePhotoInspector();return;}
  UpdateInspectorWidth();if(!inspectorVisible)return;
  inspectorPhoto=carouselPhotos[photoIndex];UpdatePhotoCardSelection();inspectorScroll.ScrollToTop();
  var photo=inspectorPhoto;AddInspectorPreview(photo);inspectorBody.Children.Add(InspectorText(photo.Name,13,UiTheme.Text));inspectorBody.Children.Add(InspectorText(CategoryText("正在读取参数与色彩…","Reading metadata and colors…"),11,Muted));
  string path=lib.PathOf(photo),key=null;PhotoAnalysis analysis=null;try{var file=new FileInfo(path);key=path+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;photoAnalysisCache.TryGetValue(key,out analysis);}catch{}
  if(analysis==null){try{analysis=await Task.Run(()=>PhotoAnalysis.Read(path)).ConfigureAwait(false);}catch{analysis=new PhotoAnalysis{Error="unreadable"};}QueuePhotoAnalysis(request,photo,key,analysis);return;}
  ApplyPhotoAnalysis(request,photo,key,analysis);
 }
 void QueuePhotoAnalysis(int request,Memory photo,string key,PhotoAnalysis analysis){if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(()=>ApplyPhotoAnalysis(request,photo,key,analysis)));}
 void ApplyPhotoAnalysis(int request,Memory photo,string key,PhotoAnalysis analysis){if(inspectorClosed||!inspectorVisible||request!=inspectorRequest||!lib.Items.Contains(photo))return;if(key!=null){if(photoAnalysisCache.Count>=32)photoAnalysisCache.Clear();photoAnalysisCache[key]=analysis;}inspectorAnalysis=analysis;RenderPhotoInspector();}
 void InfoRow(string label,string value){var row=new Grid{Margin=new Thickness(0,4,0,4)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(60)});row.ColumnDefinitions.Add(new ColumnDefinition());var name=InspectorText(label,10.5,UiTheme.Faint);name.Margin=new Thickness(0);row.Children.Add(name);var text=InspectorText(string.IsNullOrWhiteSpace(value)?CategoryText("未记录","Not recorded"):value,12,UiTheme.Text);text.Margin=new Thickness(4,0,0,0);Grid.SetColumn(text,1);row.Children.Add(text);(metaBody==null?inspectorBody:metaBody).Children.Add(row);}
 void RenderPhotoInspector(){
  var analysis=inspectorAnalysis;AddInspectorPreview(inspectorPhoto);inspectorBody.Children.Add(InspectorText(inspectorPhoto.Name,13,UiTheme.Text));
  if(analysis.Error!=null){inspectorBody.Children.Add(InspectorText(CategoryText("无法读取图片，请检查文件是否存在或可打开。","Cannot read this photo. Check that the file is available."),12,Muted));return;}
  var dims=InspectorText(analysis.Width+" × "+analysis.Height,21,UiTheme.Text);dims.FontWeight=FontWeights.SemiBold;dims.Margin=new Thickness(0,0,0,2);inspectorBody.Children.Add(dims);
  // Metadata grouped inside a soft card with hairlines, like an iOS info sheet.
  metaBody=new StackPanel();
  inspectorBody.Children.Add(new Border{CornerRadius=new CornerRadius(10),Background=UiTheme.Card,BorderBrush=UiTheme.CardBorder,BorderThickness=new Thickness(1),Padding=new Thickness(12,6,12,6),Margin=new Thickness(0,10,0,0),Child=metaBody});
  InfoRow(CategoryText("文件","File"),analysis.Format+" · "+FormatBytes(analysis.Bytes));InfoRow("DPI",analysis.DpiX.ToString("0.#")+" × "+analysis.DpiY.ToString("0.#"));InfoRow(CategoryText("相机","Camera"),analysis.Camera);InfoRow(CategoryText("拍摄时间","Captured"),analysis.Captured);InfoRow(CategoryText("快门","Shutter"),analysis.Exposure);InfoRow(CategoryText("光圈","Aperture"),analysis.Aperture);InfoRow("ISO",analysis.Iso);InfoRow(CategoryText("焦距","Focal"),analysis.Focal);
  metaBody=null;
  inspectorBody.Children.Add(new Border{Height=1,Background=UiTheme.Hairline,Margin=new Thickness(0,16,0,12)});var palettePanel=new StackPanel();
  inspectorBody.Children.Add(new Border{Child=palettePanel,Padding=new Thickness(11,9,11,6),CornerRadius=new CornerRadius(12),Background=UiTheme.Card,Margin=new Thickness(0,0,0,6)});
  var colorTitle=InspectorText(CategoryText("影像色彩","Photo colors"),14,UiTheme.Text);colorTitle.FontWeight=FontWeights.SemiBold;palettePanel.Children.Add(colorTitle);palettePanel.Children.Add(InspectorText(CategoryText("点击色号复制，调色请使用「修图」。","Click a color to copy it. Use Edit to adjust the photo."),11,UiTheme.Muted));
  if(analysis.Palette.Count==0){palettePanel.Children.Add(InspectorText(CategoryText("未提取到可见颜色，可添加自定义颜色。","No visible colors found. Add custom colors below."),10,Muted));}
  PhotoColorCard card=null;try{if(inspectorPhoto.ColorCard!=null)card=PhotoColorCard.Validated(inspectorPhoto.ColorCard.Colors,inspectorPhoto.ColorCard.Gradient,inspectorPhoto.ColorCard.Angle);}catch{}
  draftColors=new List<string>(card==null?analysis.Palette:card.Colors);if(draftColors.Count==0)draftColors.Add("#B0D9C5");
  colorPreview=new Border{Height=66,CornerRadius=new CornerRadius(10),Margin=new Thickness(0,10,0,10)};colorPreview.SizeChanged+=(s,e)=>{var preview=(Border)s;if(e.WidthChanged&&e.NewSize.Width>0)preview.Height=Math.Round(e.NewSize.Width/3);};palettePanel.Children.Add(colorPreview);
  colorLegend=new WrapPanel{Margin=new Thickness(0,0,0,6)};palettePanel.Children.Add(colorLegend);colorMessage=InspectorText(card==null?CategoryText("已提取主要颜色","Main colors extracted"):CategoryText("已保存自定义色彩","Custom color card saved"),10,Muted);
  var edit=Button(CategoryText("编辑色彩","Edit colors"),()=>{colorEditor.Visibility=colorEditor.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;},false);edit.Tag=null;edit.Foreground=LabelAccent;edit.Background=AccentTint(24);edit.BorderThickness=new Thickness(0);edit.Margin=new Thickness(0,0,0,8);palettePanel.Children.Add(edit);
  colorEditor=new StackPanel{Visibility=Visibility.Collapsed};colorRows=new StackPanel();colorEditor.Children.Add(colorRows);var add=Button(CategoryText("＋ 添加颜色（最多 8 个）","＋ Add color (up to 8)"),()=>{if(draftColors.Count>=8){colorMessage.Text=CategoryText("最多添加 8 个颜色","Use up to 8 colors");return;}draftColors.Add("#B0D9C5");RebuildColorRows();UpdateColorPreview(true);},false);add.Tag=null;add.Margin=new Thickness(0,3,0,9);colorEditor.Children.Add(add);inspectorBody.Children.Add(colorEditor);
  gradientChoice=new CheckBox{Content=CategoryText("渐变显示","Gradient"),IsChecked=card==null||card.Gradient,Margin=new Thickness(0,8,0,8)};inspectorBody.Children.Add(gradientChoice);gradientAngle=new Slider{Minimum=0,Maximum=360,TickFrequency=15,Value=card==null?135:card.Angle,ToolTip=CategoryText("渐变方向（0°–360°）","Gradient direction (0°–360°)"),Margin=new Thickness(0,4,0,10)};inspectorBody.Children.Add(gradientAngle);
  var actions=new WrapPanel();saveColor=Button(CategoryText("保存色彩卡","Save colors"),SavePhotoColors,true);saveColor.Tag=null;saveColor.Padding=new Thickness(10,8,10,8);var cancel=Button(CategoryText("取消","Cancel"),RenderPhotoInspector,false);cancel.Tag=null;cancel.Padding=new Thickness(9,8,9,8);actions.Children.Add(saveColor);actions.Children.Add(cancel);inspectorBody.Children.Add(actions);
  var reset=Button(CategoryText("恢复图片提取色","Use extracted colors"),()=>{draftColors=new List<string>(analysis.Palette);if(draftColors.Count==0)draftColors.Add("#B0D9C5");RebuildColorRows();UpdateColorPreview(true);},false);reset.Tag=null;reset.Background=Brushes.Transparent;reset.BorderBrush=Brushes.Transparent;reset.Padding=new Thickness(0,6,0,6);reset.HorizontalContentAlignment=HorizontalAlignment.Left;inspectorBody.Children.Add(reset);inspectorBody.Children.Add(colorMessage);
  gradientChoice.Checked+=(s,e)=>UpdateColorPreview(true);gradientChoice.Unchecked+=(s,e)=>UpdateColorPreview(true);gradientAngle.ValueChanged+=(s,e)=>UpdateColorPreview(true);RebuildColorRows();UpdateColorPreview(false);
 }
 static string FormatBytes(long bytes){return bytes>=1024*1024?(bytes/(1024.0*1024)).ToString("0.##")+" MB":bytes>=1024?(bytes/1024.0).ToString("0.#")+" KB":bytes+" B";}
 void RebuildColorRows(){rebuildingColors=true;colorRows.Children.Clear();for(int i=0;i<draftColors.Count;i++){int index=i;var row=new Grid{Margin=new Thickness(0,3,0,3)};row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(32)});row.ColumnDefinitions.Add(new ColumnDefinition());row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});var swatch=Button("",()=>PickPhotoColor(index),false);swatch.Tag=null;swatch.Width=28;swatch.Height=28;swatch.Margin=new Thickness(0,0,6,0);swatch.Padding=new Thickness(0);swatch.BorderBrush=UiTheme.Hairline;swatch.BorderThickness=new Thickness(1);swatch.ToolTip=CategoryText("选择颜色","Choose color");try{swatch.Background=B(PhotoColorCard.Normalize(draftColors[i]));}catch{swatch.Background=Brushes.Transparent;}row.Children.Add(swatch);var input=new TextBox{Text=draftColors[i],Padding=new Thickness(7,4,7,4),FontSize=11,ToolTip="#RRGGBB",VerticalContentAlignment=VerticalAlignment.Center};Grid.SetColumn(input,1);row.Children.Add(input);input.TextChanged+=(s,e)=>{draftColors[index]=input.Text;try{swatch.Background=B(PhotoColorCard.Normalize(input.Text));input.BorderBrush=UiTheme.Line;}catch{input.BorderBrush=UiTheme.Brush("#F0AAAA");}UpdateColorPreview(true);};var remove=Button("×",()=>{draftColors.RemoveAt(index);RebuildColorRows();UpdateColorPreview(true);},false);remove.Tag=null;remove.IsEnabled=draftColors.Count>1;remove.Margin=new Thickness(3,0,0,0);remove.Padding=new Thickness(0);remove.Background=Brushes.Transparent;remove.BorderBrush=Brushes.Transparent;remove.ToolTip=CategoryText("移除此颜色","Remove color");Grid.SetColumn(remove,2);row.Children.Add(remove);colorRows.Children.Add(row);}rebuildingColors=false;}
 void PickPhotoColor(int index){using(var picker=new System.Windows.Forms.ColorDialog()){picker.FullOpen=true;try{var c=(Color)ColorConverter.ConvertFromString(PhotoColorCard.Normalize(draftColors[index]));picker.Color=System.Drawing.Color.FromArgb(c.R,c.G,c.B);}catch{}if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK){draftColors[index]="#"+picker.Color.R.ToString("X2")+picker.Color.G.ToString("X2")+picker.Color.B.ToString("X2");RebuildColorRows();UpdateColorPreview(true);}}}
 void UpdateColorPreview(bool edited){if(rebuildingColors||saveColor==null)return;try{var card=PhotoColorCard.Validated(draftColors,gradientChoice.IsChecked==true,gradientAngle.Value);saveColor.IsEnabled=true;gradientAngle.Visibility=card.Gradient?Visibility.Visible:Visibility.Collapsed;
   var brush=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5),RelativeTransform=new RotateTransform(card.Gradient?card.Angle:0,.5,.5)};for(int i=0;i<card.Colors.Count;i++){var color=(Color)ColorConverter.ConvertFromString(card.Colors[i]);if(card.Gradient){brush.GradientStops.Add(new GradientStop(color,card.Colors.Count==1?0:(double)i/(card.Colors.Count-1)));}else{brush.GradientStops.Add(new GradientStop(color,(double)i/card.Colors.Count));brush.GradientStops.Add(new GradientStop(color,(double)(i+1)/card.Colors.Count));}}brush.Freeze();colorPreview.Background=brush;colorPreview.ToolTip=string.Join(" · ",card.Colors);if(colorLegend.Tag as string!=colorPreview.ToolTip as string){
    colorLegend.Tag=colorPreview.ToolTip;colorLegend.Children.Clear();
    foreach(string hex in card.Colors){
     var pair=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,8,6)};
     pair.Children.Add(new Border{Background=B(hex),Width=13,Height=13,CornerRadius=new CornerRadius(4),BorderThickness=new Thickness(1),BorderBrush=UiTheme.Line,VerticalAlignment=VerticalAlignment.Center});
     pair.Children.Add(new TextBlock{Text=hex,Foreground=UiTheme.Text,FontFamily=new FontFamily("Consolas"),FontSize=12,Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center});
     var copy=Button("",()=>{
      try{Clipboard.SetText(hex);colorMessage.Text=CategoryText("已复制 ","Copied ")+hex;}
      catch(System.Runtime.InteropServices.COMException){colorMessage.Text=CategoryText("剪贴板正忙，请重试","Clipboard busy. Try again.");}
     },false);
     copy.Tag=null;copy.Content=pair;copy.Padding=new Thickness(0);copy.Margin=new Thickness(0);
     copy.Background=Brushes.Transparent;copy.BorderThickness=new Thickness(0);
     copy.ToolTip=CategoryText("复制色号 ","Copy ")+hex;
     System.Windows.Automation.AutomationProperties.SetName(copy,(string)copy.ToolTip);
     colorLegend.Children.Add(copy);
    }
   }if(edited)colorMessage.Text=CategoryText("预览中 · 保存后保留","Preview · Save to keep");
  }catch{saveColor.IsEnabled=false;colorMessage.Text=CategoryText("颜色格式应为 #RRGGBB","Use #RRGGBB colors");}}
 void SavePhotoColors(){var previous=inspectorPhoto.ColorCard;try{var card=PhotoColorCard.Validated(draftColors,gradientChoice.IsChecked==true,gradientAngle.Value);inspectorPhoto.ColorCard=card;lib.Save();colorMessage.Text=CategoryText("色彩卡已保存","Color card saved");}catch(Exception){inspectorPhoto.ColorCard=previous;colorMessage.Text=CategoryText("保存失败，请检查颜色或媒体库权限。","Could not save. Check colors and library permissions.");}}
 Brush PhotoCardBorder(Memory photo){return inspectorVisible&&filter=="照片"&&photo.Id==selectedPhotoId?LabelAccent:UiTheme.CardBorder;}
 void UpdatePhotoCardSelection(){foreach(var card in cards.Children.OfType<Border>()){card.BorderBrush=inspectorVisible&&filter=="照片"&&(string)card.Tag==selectedPhotoId?LabelAccent:UiTheme.CardBorder;}}
 void SelectInspectorPhoto(Memory photo){int found=carouselPhotos.FindIndex(m=>m.Id==photo.Id);if(found<0)return;inspectorVisible=true;photoIndex=found;ShowPhoto(true);}
}
}
