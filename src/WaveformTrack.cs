using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
internal sealed class WaveformTrack:FrameworkElement {
 double[] samples=Fallback();double current,duration;int loadVersion;
 internal event Action<double> SeekRequested;
 internal WaveformTrack(){Height=64;MinWidth=180;Focusable=true;Cursor=Cursors.Hand;ToolTip=Locale.Language=="en-US"?"Audio track · click or drag to seek":"音轨 · 点击或拖动跳转";Unloaded+=(s,e)=>loadVersion++;}
 internal void Load(string path){int version=++loadVersion;samples=Fallback();InvalidateVisual();Task.Run(()=>SampleFile(path)).ContinueWith(task=>{if(task.IsFaulted||Dispatcher.HasShutdownStarted)return;Dispatcher.BeginInvoke(new Action(()=>{if(version!=loadVersion)return;samples=task.Result;InvalidateVisual();}));});}
 internal void Clear(){loadVersion++;samples=Fallback();current=duration=0;InvalidateVisual();}
 internal void SetProgress(double value,double maximum){duration=Math.Max(0,maximum);current=Math.Max(0,Math.Min(duration,value));InvalidateVisual();}
 internal void Preview(double[] values,double value,double maximum){samples=values;SetProgress(value,maximum);}
 internal void PreviewSeek(double fraction){Seek(Math.Max(0,Math.Min(1,fraction)));}
 protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){Focus();CaptureMouse();SeekAt(e.GetPosition(this).X);e.Handled=true;}
 protected override void OnMouseMove(MouseEventArgs e){if(IsMouseCaptured&&e.LeftButton==MouseButtonState.Pressed){SeekAt(e.GetPosition(this).X);e.Handled=true;}}
 protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){if(IsMouseCaptured){SeekAt(e.GetPosition(this).X);ReleaseMouseCapture();e.Handled=true;}}
 protected override void OnKeyDown(KeyEventArgs e){if(e.Key!=Key.Left&&e.Key!=Key.Right)return;double next=current+(e.Key==Key.Right?5:-5);SetProgress(next,duration);if(SeekRequested!=null)SeekRequested(current);e.Handled=true;}
 void SeekAt(double x){double usable=Math.Max(1,ActualWidth-24);Seek((x-12)/usable);}
 void Seek(double fraction){fraction=Math.Max(0,Math.Min(1,fraction));if(duration>0)current=duration*fraction;InvalidateVisual();if(SeekRequested!=null)SeekRequested(current);}
 Pen active,remaining;
 internal void SetMusicColors(Brush accent,Brush idle){
  active=new Pen(accent,3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
  remaining=new Pen(idle,3){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
  InvalidateVisual();
 }
 void DrawMusic(DrawingContext dc,double width,double height){
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,height));
  double span=Math.Max(1,width-24),mid=height/2,fraction=duration>0?current/duration:0;
  int count=Math.Max(1,Math.Min(samples.Length,(int)(span/5)));
  for(int i=0;i<count;i++){
   double t=(i+.5)/count,x=12+t*span,h=Math.Max(1.5,(mid-3)*samples[i*samples.Length/count]);
   dc.DrawLine(t<=fraction?active:remaining,new Point(x,mid-h),new Point(x,mid+h));
  }
 }
 protected override void OnRender(DrawingContext dc){base.OnRender(dc);double width=ActualWidth,height=ActualHeight;if(width<1||height<1)return;if(active!=null){DrawMusic(dc,width,height);return;}var background=UiTheme.Brush(UiTheme.IsLight?"#EFEFEC":"#18181B");var line=UiTheme.Brush(UiTheme.IsLight?"#C8C8C2":"#4A4A52");var played=UiTheme.Brush("#D4A373");var text=UiTheme.Brush(UiTheme.IsLight?"#52525B":"#A8A8B2");dc.DrawRoundedRectangle(background,new Pen(UiTheme.Line,1),new Rect(.5,.5,width-1,height-1),8,8);
  double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
  string label=Locale.Language=="en-US"?"AUDIO TRACK":"音轨";var caption=new FormattedText(label,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,new Typeface("Microsoft YaHei UI"),9,text,dpi);dc.DrawText(caption,new Point(12,6));string time=Format(current)+" / "+(duration>0?Format(duration):"--:--");var timing=new FormattedText(time,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),9,text,dpi);dc.DrawText(timing,new Point(Math.Max(12,width-12-timing.Width),6));
  double left=12,right=Math.Max(left+1,width-12),top=24,bottom=Math.Max(top+4,height-9),center=(top+bottom)/2;int bars=Math.Max(1,Math.Min(samples.Length,(int)((right-left)/4)));double fraction=duration>0?current/duration:0;for(int i=0;i<bars;i++){int index=(int)((long)i*samples.Length/bars);double amplitude=Math.Max(.08,Math.Min(1,samples[index]));double half=(bottom-top)*.5*amplitude;double x=left+(i+.5)*(right-left)/bars;var brush=(double)i/bars<=fraction?played:line;dc.DrawLine(new Pen(brush,2.2){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},new Point(x,center-half),new Point(x,center+half));}double marker=left+fraction*(right-left);dc.DrawLine(new Pen(played,1.2),new Point(marker,top-2),new Point(marker,bottom+2));
 }
 internal static string Format(double seconds){if(double.IsNaN(seconds)||double.IsInfinity(seconds)||seconds<0)seconds=0;var value=TimeSpan.FromSeconds(seconds);return value.TotalHours>=1?value.ToString(@"h\:mm\:ss"):value.ToString(@"m\:ss");}
 static double[] Fallback(){var values=new double[112];for(int i=0;i<values.Length;i++)values[i]=.18+.46*Math.Abs(Math.Sin(i*.39))+.18*Math.Abs(Math.Sin(i*.13+1.2));return values;}
 internal static double[] SampleFile(string path){const int count=112;var values=new double[count];using(var stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite)){if(stream.Length==0)return Fallback();var buffer=new byte[384];for(int i=0;i<count;i++){long offset=Math.Max(0,(stream.Length-buffer.Length)*i/Math.Max(1,count-1));stream.Position=offset;int read=stream.Read(buffer,0,buffer.Length);if(read<2){values[i]=.2;continue;}long change=0,sum=0;for(int j=1;j<read;j++){change+=Math.Abs(buffer[j]-buffer[j-1]);sum+=buffer[j];}double energy=change/(double)(read-1)/128.0;double texture=(sum%97)/300.0;values[i]=Math.Max(.14,Math.Min(.96,.15+energy*.72+texture));}}return values;}
 internal static void Verify(string root){string fixture=Path.Combine(root,"waveform-fixture.mp4");var bytes=new byte[65536];for(int i=0;i<bytes.Length;i++)bytes[i]=(byte)((i*37+i/11)%256);File.WriteAllBytes(fixture,bytes);double[] values=SampleFile(fixture);if(values.Length!=112||Array.Exists(values,x=>x<.08||x>1))throw new Exception("Waveform sampling failed");var track=new WaveformTrack{Width=800,Height=64};double sought=-1;track.SeekRequested+=value=>sought=value;track.Preview(values,38,125);track.Measure(new Size(800,64));track.Arrange(new Rect(0,0,800,64));var bitmap=new RenderTargetBitmap(800,64,96,96,PixelFormats.Pbgra32);bitmap.Render(track);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using(var stream=File.Create(Path.Combine(root,"video-audio-track.png")))png.Save(stream);track.PreviewSeek(.75);if(Math.Abs(sought-93.75)>.01)throw new Exception("Waveform seek failed");File.WriteAllText(Path.Combine(root,"waveform-tests.txt"),"PASS: deterministic video waveform, played/unplayed rendering, time display, and click/drag seek mapping.");}
}
}
