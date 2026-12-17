using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Moment {
public sealed class MediaMotif : FrameworkElement {
 int motionVersion;
 internal static readonly DependencyProperty OpeningProperty = DependencyProperty.Register(
  "Opening", typeof(double), typeof(MediaMotif),
  new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
 internal double Opening { get { return (double)GetValue(OpeningProperty); } set { SetValue(OpeningProperty, value); } }

 internal MediaMotif() {
  IsHitTestVisible = false;
  Focusable = false;
  Unloaded += (s, e) => StopMotion(false);
 }

 internal void SetExpanded(bool value) {
  if (!Interaction.Enabled) { StopMotion(false); Opening = value ? 1 : 0; InvalidateVisual(); return; }
  AnimateTo(value ? 1 : 0, value ? 420 : 320);
 }

 void AnimateTo(double target, int milliseconds) {
  double from = Opening;
  int version = ++motionVersion;
  BeginAnimation(OpeningProperty, null);
  Opening = from;
  var animation = new DoubleAnimation(from, target, TimeSpan.FromMilliseconds(milliseconds)) {
   EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
  };
  animation.Completed += (s, e) => {
   if (version != motionVersion) return;
   BeginAnimation(OpeningProperty, null);
   Opening = target;
  };
  BeginAnimation(OpeningProperty, animation);
 }

 internal void ResetMotion() { StopMotion(true); }

 void StopMotion(bool reset) {
  double current = Opening;
  motionVersion++;
  BeginAnimation(OpeningProperty, null);
  Opening = reset ? 0 : current;
 }

 internal void Preview(double progress) {
  StopMotion(false);
  Opening = Math.Max(0, Math.Min(1, progress));
  InvalidateVisual();
 }

 static Brush BrushOf(string hex) { return MainWindow.B(hex); }

 protected override void OnRender(DrawingContext dc) {
  base.OnRender(dc);
  if (ActualWidth <= 0 || ActualHeight <= 0) return;
  double p = Math.Max(0, Math.Min(1, Opening));
  dc.PushTransform(new ScaleTransform(ActualWidth / 220.0, ActualHeight / 160.0));

  bool light = UiTheme.IsLight;
  var shadow = new RadialGradientBrush(Color.FromArgb(light ? (byte)22 : (byte)64, 0, 0, 0), Colors.Transparent);
  dc.DrawEllipse(shadow, null, new Point(110, 140), 74, 9);

  var cardBackBg = BrushOf(light ? "#EFEFEC" : "#1C1C20");
  var cardMidBg = BrushOf(light ? "#F7F7F5" : "#222227");
  var cardFrontBg = BrushOf(light ? "#FFFFFF" : "#1B1B1F");
  var borderMuted = new Pen(BrushOf(light ? "#D8D8D2" : "#34343B"), 1.2);
  var borderFront = new Pen(BrushOf(light ? "#C8C8C0" : "#3E3E47"), 1.4);
  var innerWell = BrushOf(light ? "#F4F4F1" : "#141417");
  var accentBrush = BrushOf(light ? "#9A6B3E" : "#D4A373");
  var bracketPen = new Pen(BrushOf(light ? "#52525B" : "#B8B8C0"), 1.6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
  var accentPen = new Pen(accentBrush, 1.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

  // Back photo print (fans left on expand)
  dc.PushTransform(new TranslateTransform(-14 * p, -8 * p));
  dc.PushTransform(new RotateTransform(-7 - 9 * p, 110, 88));
  dc.DrawRoundedRectangle(cardBackBg, borderMuted, new Rect(56, 30, 108, 96), 8, 8);
  dc.DrawRoundedRectangle(innerWell, null, new Rect(64, 38, 92, 66), 4, 4);
  dc.Pop();
  dc.Pop();

  // Middle photo print (fans right on expand)
  dc.PushTransform(new TranslateTransform(14 * p, -6 * p));
  dc.PushTransform(new RotateTransform(6 + 8 * p, 110, 88));
  dc.DrawRoundedRectangle(cardMidBg, borderMuted, new Rect(56, 30, 108, 96), 8, 8);
  dc.DrawRoundedRectangle(innerWell, null, new Rect(64, 38, 92, 66), 4, 4);
  dc.Pop();
  dc.Pop();

  // Front primary optical frame
  dc.PushTransform(new TranslateTransform(0, -4 * p));
  dc.DrawRoundedRectangle(cardFrontBg, borderFront, new Rect(54, 28, 112, 98), 9, 9);
  dc.DrawRoundedRectangle(innerWell, null, new Rect(63, 37, 94, 66), 5, 5);

  // Precision viewfinder corner brackets inside the frame
  double bx1 = 74, bx2 = 146, by1 = 46, by2 = 94, arm = 9;
  dc.DrawLine(bracketPen, new Point(bx1, by1 + arm), new Point(bx1, by1));
  dc.DrawLine(bracketPen, new Point(bx1, by1), new Point(bx1 + arm, by1));
  dc.DrawLine(bracketPen, new Point(bx2 - arm, by1), new Point(bx2, by1));
  dc.DrawLine(bracketPen, new Point(bx2, by1), new Point(bx2, by1 + arm));
  dc.DrawLine(bracketPen, new Point(bx1, by2 - arm), new Point(bx1, by2));
  dc.DrawLine(bracketPen, new Point(bx1, by2), new Point(bx1 + arm, by2));
  dc.DrawLine(bracketPen, new Point(bx2 - arm, by2), new Point(bx2, by2));
  dc.DrawLine(bracketPen, new Point(bx2, by2), new Point(bx2, by2 - arm));

  // Center warm-sandstone aperture ring + minimal '+' import cue
  double cx = 110, cy = 70;
  double ringR = 14 + 3 * p;
  dc.DrawEllipse(null, accentPen, new Point(cx, cy), ringR, ringR);
  dc.DrawLine(accentPen, new Point(cx - 5, cy), new Point(cx + 5, cy));
  dc.DrawLine(accentPen, new Point(cx, cy - 5), new Point(cx, cy + 5));

  // Subtle editorial caption bars at the bottom of the print frame
  var barBrush = BrushOf(light ? "#D8D8D2" : "#32323A");
  dc.DrawRoundedRectangle(barBrush, null, new Rect(66, 111, 46, 4.5), 2, 2);
  dc.DrawRoundedRectangle(accentBrush, null, new Rect(142, 111, 12, 4.5), 2, 2);

  dc.Pop();
  dc.Pop();
 }
}
}
