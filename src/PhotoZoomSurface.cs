using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
internal sealed class PhotoZoomSurface:FrameworkElement {
 internal BitmapSource Source;
 internal double Scale=1;
 double offsetX,offsetY;Point last;bool dragging;string sizing="fit";
 internal event Action Changed;
 internal PhotoZoomSurface(BitmapSource source){Source=source;ClipToBounds=true;Focusable=true;Cursor=Cursors.Hand;ToolTip="滚轮缩放 · 按住鼠标拖动 · 双击放大/还原";SizeChanged+=(s,e)=>{if(sizing!="custom")ApplySizing();Clamp();InvalidateVisual();Notify();};}
 internal void SetSizing(string mode){sizing=mode;ApplySizing();offsetX=offsetY=0;Clamp();InvalidateVisual();Notify();}
 void ApplySizing(){if(Source==null||ActualWidth<=0||ActualHeight<=0)return;double fit=Math.Min(ActualWidth/Source.PixelWidth,ActualHeight/Source.PixelHeight),fill=Math.Max(ActualWidth/Source.PixelWidth,ActualHeight/Source.PixelHeight);Scale=sizing=="fit"?fit:sizing=="actual"?1:fill;}
 internal void Zoom(double factor,Point anchor){if(Source==null||ActualWidth<=0||ActualHeight<=0)return;double before=Scale;double minimum=Math.Min(ActualWidth/Source.PixelWidth,ActualHeight/Source.PixelHeight)*.1;Scale=Math.Max(Math.Min(.1,minimum),Math.Min(Math.Max(16,Math.Max(ActualWidth/Source.PixelWidth,ActualHeight/Source.PixelHeight)*12),Scale*factor));double ratio=Scale/before;offsetX=(anchor.X-ActualWidth/2)*(1-ratio)+offsetX*ratio;offsetY=(anchor.Y-ActualHeight/2)*(1-ratio)+offsetY*ratio;sizing="custom";Clamp();InvalidateVisual();Notify();}
 internal void Pan(double x,double y){offsetX+=x;offsetY+=y;Clamp();InvalidateVisual();}
 void Clamp(){if(Source==null)return;double x=Math.Max(0,(Source.PixelWidth*Scale-ActualWidth)/2),y=Math.Max(0,(Source.PixelHeight*Scale-ActualHeight)/2);offsetX=Math.Max(-x,Math.Min(x,offsetX));offsetY=Math.Max(-y,Math.Min(y,offsetY));}
 void Notify(){if(Changed!=null)Changed();}
 protected override void OnRender(DrawingContext dc){dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));if(Source==null)return;double w=Source.PixelWidth*Scale,h=Source.PixelHeight*Scale;dc.DrawImage(Source,new Rect((ActualWidth-w)/2+offsetX,(ActualHeight-h)/2+offsetY,w,h));}
 protected override void OnMouseWheel(MouseWheelEventArgs e){Zoom(Math.Pow(1.2,e.Delta/120.0),e.GetPosition(this));e.Handled=true;}
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();if(e.ClickCount==2){if(sizing=="custom")SetSizing("fit");else Zoom(2,e.GetPosition(this));}else{last=e.GetPosition(this);dragging=CaptureMouse();Cursor=Cursors.SizeAll;}e.Handled=true;}
 protected override void OnMouseMove(MouseEventArgs e){if(!dragging||!IsMouseCaptured)return;Point point=e.GetPosition(this);Pan(point.X-last.X,point.Y-last.Y);last=point;e.Handled=true;}
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){dragging=false;ReleaseMouseCapture();Cursor=Cursors.Hand;e.Handled=true;}
 protected override void OnLostMouseCapture(MouseEventArgs e){dragging=false;Cursor=Cursors.Hand;}
 internal static void Verify(string root,string sample){var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen()){dc.DrawRectangle(Brushes.Ivory,null,new Rect(0,0,1000,4000));for(int i=0;i<20;i++)dc.DrawRectangle(i%2==0?Brushes.PaleGreen:Brushes.DarkOliveGreen,null,new Rect(100,100+i*190,800,100));}var image=new RenderTargetBitmap(1000,4000,96,96,PixelFormats.Pbgra32);image.Render(drawing);var surface=new PhotoZoomSurface(image);surface.Measure(new Size(800,500));surface.Arrange(new Rect(0,0,800,500));surface.UpdateLayout();
 if(Math.Abs(surface.Scale-.125)>.0001)throw new Exception("Tall photo must fit by default");
 surface.Measure(new Size(200,1000));surface.Arrange(new Rect(0,0,200,1000));surface.UpdateLayout();
 if(Math.Abs(surface.Scale-.2)>.0001||surface.offsetX!=0||surface.offsetY!=0)throw new Exception("Resize must fit and center by width");
 surface.Measure(new Size(800,500));surface.Arrange(new Rect(0,0,800,500));surface.UpdateLayout();
 if(Math.Abs(surface.Scale-.125)>.0001)throw new Exception("Resize must fit by height");
 surface.SetSizing("fill");if(Math.Abs(surface.Scale-.8)>.0001)throw new Exception("Manual fill failed");
 double initial=surface.Scale;Point anchor=new Point(200,150);double sourceX=(anchor.X-400)/surface.Scale;surface.Zoom(2,anchor);if(Math.Abs((anchor.X-400-surface.offsetX)/surface.Scale-sourceX)>.001)throw new Exception("Pointer-anchored zoom moved the target");if(Math.Abs(surface.Scale-initial*2)>.0001)throw new Exception("Photo zoom failed");surface.Pan(10000,-10000);if(Math.Abs(surface.offsetX)>Math.Max(0,(image.PixelWidth*surface.Scale-800)/2)+.001)throw new Exception("Photo drag escaped bounds");surface.SetSizing("actual");if(surface.Scale!=1||surface.offsetX!=0||surface.offsetY!=0)throw new Exception("Original size reset failed");surface.SetSizing("fit");if(image.PixelWidth*surface.Scale>800.01||image.PixelHeight*surface.Scale>500.01)throw new Exception("Fit lost image edges");SettingsVerification.Render(surface,800,500,Path.Combine(root,"photo-zoom-preview.png"));File.WriteAllText(Path.Combine(root,"photo-zoom-tests.txt"),"PASS: zoom ratio and pointer anchor, pan bounds, actual-size reset, fit shows complete tall image.");}
}
public partial class Viewer {
 PhotoZoomSurface photoSurface;System.Windows.Controls.StackPanel photoTools;System.Windows.Controls.TextBlock zoomLabel;
 UIElement BuildPhotoTools(){photoTools=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};
  photoTools.Children.Add(ViewerButton("−",()=>ZoomPhoto(1/1.2)));zoomLabel=MainWindow.Text("100%",12,UiTheme.Text);zoomLabel.Width=60;zoomLabel.TextAlignment=TextAlignment.Center;zoomLabel.VerticalAlignment=VerticalAlignment.Center;
  photoTools.Children.Add(zoomLabel);
  photoTools.Children.Add(ViewerButton("+",()=>ZoomPhoto(1.2)));
  foreach(string mode in new[]{"fit","fill","actual"}){string selected=mode;
  photoTools.Children.Add(ViewerButton(mode=="fit"?"适应窗口":mode=="fill"?"填满":"1:1",()=>{if(photoSurface!=null)photoSurface.SetSizing(selected);}));}
 photoTools.Children.Add(ViewerButton(Locale.Language=="en-US"?"Edit":"修图",EditCurrentPhoto));
 return photoTools;}
 void ZoomPhoto(double factor){if(photoSurface!=null)photoSurface.Zoom(factor,new Point(photoSurface.ActualWidth/2,photoSurface.ActualHeight/2));}
 void ViewerKeys(object sender,KeyEventArgs e){if(e.Handled)return;if(e.Key==Key.Escape){Close();e.Handled=true;return;}if(photoSurface!=null){if(e.Key==Key.Add||e.Key==Key.OemPlus){ZoomPhoto(1.2);e.Handled=true;}else if(e.Key==Key.Subtract||e.Key==Key.OemMinus){ZoomPhoto(1/1.2);e.Handled=true;}else if(e.Key==Key.D0||e.Key==Key.NumPad0){photoSurface.SetSizing("fit");e.Handled=true;}}if(e.OriginalSource is System.Windows.Controls.Slider)return;if(e.Key==Key.Right){Move(1);e.Handled=true;}if(e.Key==Key.Left){Move(-1);e.Handled=true;}}
}
}
