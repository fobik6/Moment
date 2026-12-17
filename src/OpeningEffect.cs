using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Moment {
public class OpeningEffect : FrameworkElement {
 public event Action Finished;
 public const double Duration = 2.25;
 internal const int MaximumFragments = 384;
 internal const double ScatterStart = 1.65;
 const double LockEnd = 0.55, WordmarkStart = 0.28, WordmarkEnd = 0.80;

 readonly Stopwatch clock = new Stopwatch();
 readonly DispatcherTimer completionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
 readonly Brush background = Frozen(new LinearGradientBrush(Color.FromRgb(255, 255, 255), Color.FromRgb(245, 245, 248), 90));
 readonly Pen ripplePen = Frozen(new Pen(new SolidColorBrush(Color.FromArgb(72, 0, 122, 255)), 1.4));
 readonly Brush trackBrush = Frozen(new SolidColorBrush(Color.FromRgb(229, 229, 234)));
 readonly Brush titleBrush = Frozen(new SolidColorBrush(Color.FromRgb(28, 28, 30)));
 readonly Brush subBrush = Frozen(new SolidColorBrush(Color.FromRgb(142, 142, 147)));
 readonly Typeface titleFace = new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
 readonly Typeface subFace = new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);

 BitmapSource markBitmap;
 double time;
 bool running, finished;

 internal int ScatterPreparations { get; private set; }
 internal int FragmentCount { get { return ScatterPreparations > 0 ? 1 : 0; } }
 internal bool Running { get { return running; } }

 public OpeningEffect() {
  IsHitTestVisible = true;
  ClipToBounds = true;
  UseLayoutRounding = true;
  SnapsToDevicePixels = true;
  Cursor = Cursors.Arrow;
  RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
  TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
  TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
  completionTimer.Tick += CheckCompletion;
  Loaded += (s, e) => Start();
  Unloaded += (s, e) => Stop();
 }

 static T Frozen<T>(T value) where T : Freezable { value.Freeze(); return value; }
 static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
 static double EaseOutExpo(double t) { t = Clamp(t); return t >= 1 ? 1 : 1 - Math.Pow(2, -8 * t); }
 static double EaseInOutCubic(double t) { t = Clamp(t); return t < 0.5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2; }

 void Start() {
  if (running || finished) return;
  PrepareSprites();
  PrepareScatter(ActualWidth, ActualHeight);
  running = true;
  clock.Restart();
  CompositionTarget.Rendering += Rendering;
  completionTimer.Start();
 }

 void Stop() {
  if (running) CompositionTarget.Rendering -= Rendering;
  completionTimer.Stop();
  clock.Stop();
  running = false;
 }

 void Rendering(object sender, EventArgs e) {
  if (!running) return;
  time = clock.Elapsed.TotalSeconds;
  if (time >= Duration) { Complete(); return; }
  InvalidateVisual();
 }

 void CheckCompletion(object sender, EventArgs e) {
  if (running && clock.Elapsed.TotalSeconds >= Duration) Complete();
 }

 void Complete() {
  if (finished) return;
  time = Duration;
  Stop();
  finished = true;
  IsHitTestVisible = false;
  InvalidateVisual();
  if (Finished != null) Finished();
 }

 public void Preview(double seconds) {
  PrepareSprites();
  PrepareScatter(ActualWidth, ActualHeight);
  time = double.IsNaN(seconds) ? 0 : Math.Max(0, seconds);
  InvalidateVisual();
 }

 protected override void OnRenderSizeChanged(SizeChangedInfo info) {
  base.OnRenderSizeChanged(info);
  if (markBitmap != null) PrepareScatter(info.NewSize.Width, info.NewSize.Height);
 }

 void PrepareSprites() {
  if (markBitmap != null) return;
  // 3x supersampled high-DPI logo for razor-sharp rendering on 125%/150%/200% displays
  markBitmap = BrandMark.Render(336, true);
 }

 void PrepareScatter(double w, double h) {
  if (ScatterPreparations > 0 || w < 1 || h < 1) return;
  ScatterPreparations++;
 }

 protected override void OnRender(DrawingContext dc) {
  base.OnRender(dc);
  if (time >= Duration || ActualWidth < 1 || ActualHeight < 1) return;
  if (markBitmap == null) {
   dc.DrawRectangle(background, null, new Rect(0, 0, ActualWidth, ActualHeight));
   return;
  }

  double w = ActualWidth, h = ActualHeight;
  double cx = w * 0.5, cy = h * 0.42;
  double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
  double lockT = EaseOutExpo(time / LockEnd);
  double wordT = EaseOutExpo((time - WordmarkStart) / (WordmarkEnd - WordmarkStart));
  double loadP = EaseInOutCubic(time / ScatterStart);
  double exitT = EaseInOutCubic((time - ScatterStart) / (Duration - ScatterStart));

  double sceneAlpha = 1.0 - exitT;
  if (sceneAlpha <= 0.005) return;

  dc.PushOpacity(sceneAlpha);
  dc.DrawRectangle(background, null, new Rect(0, 0, w, h));

  // Keep the light and the expanding outlines in the emblem's local coordinates.
  double size = 92 * (0.86 + 0.14 * lockT);
  double half = size / 2;
  dc.PushTransform(new TranslateTransform(cx, cy + Math.Sin(time * 3) * 1.5));
  dc.PushOpacity(lockT);
  double glow = size * (1.02 + 0.06 * Math.Sin(time * 3.8));
  var halo = new RadialGradientBrush(Color.FromArgb(62, 10, 132, 255), Color.FromArgb(0, 94, 92, 230));
  dc.DrawEllipse(halo, null, new Point(), glow, glow);
  for (int i = 0; i < 2; i++) {
   double phase = Clamp((time - 0.1 - i * 0.4) / 1.15);
   if (phase <= 0 || phase >= 1) continue;
   double spread = 22 * (1 - Math.Pow(1 - phase, 2));
   double edge = half + spread;
   double radius = size * 0.24 + spread;
   dc.PushOpacity(Math.Sin(Math.PI * phase) * 0.75);
   dc.DrawRoundedRectangle(null, ripplePen, new Rect(-edge, -edge, edge * 2, edge * 2), radius, radius);
   dc.Pop();
  }
  dc.DrawImage(markBitmap, new Rect(-half, -half, size, size));
  dc.Pop();
  dc.Pop();

  // Native HiDPI vector wordmark (zero bitmap blur)
  if (wordT > 0.005) {
   double yOffset = (1 - wordT) * 8;
   dc.PushOpacity(wordT);
   var title = new FormattedText("映  集", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, titleFace, 26, titleBrush, dpi);
   var sub = new FormattedText("M O M E N T", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, subFace, 10, subBrush, dpi);
   dc.DrawText(title, new Point(cx - title.Width / 2, cy + 88 + yOffset));
   dc.DrawText(sub, new Point(cx - sub.Width / 2, cy + 126 + yOffset));
   dc.Pop();
  }

  // Clean progress bar ONLY (no numbers) with dynamic luminous shimmer sweep
  double barW = 204, barH = 4.5;
  double barX = cx - barW / 2, barY = cy + 162;
  dc.DrawRoundedRectangle(trackBrush, null, new Rect(barX, barY, barW, barH), 2.25, 2.25);

  double fillW = Math.Max(barH, barW * loadP);
  double sweep = (time * 1.35) % 1.4 - 0.2;
  var barBrush = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
  barBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 122, 255), 0.0));
  barBrush.GradientStops.Add(new GradientStop(Color.FromRgb(90, 200, 250), Clamp(sweep)));
  barBrush.GradientStops.Add(new GradientStop(Color.FromRgb(0, 122, 255), 1.0));
  dc.DrawRoundedRectangle(barBrush, null, new Rect(barX, barY, fillW, barH), 2.25, 2.25);

  dc.Pop();
 }
}
}
