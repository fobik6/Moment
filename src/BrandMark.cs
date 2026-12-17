using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Moment {
public class BrandMark : FrameworkElement {
 protected override void OnRender(DrawingContext dc) {
  base.OnRender(dc);
  double size = Math.Min(ActualWidth, ActualHeight);
  dc.PushTransform(new TranslateTransform((ActualWidth - size) / 2, (ActualHeight - size) / 2));
  dc.PushTransform(new ScaleTransform(size / 128.0, size / 128.0));

  // 2026 iOS 26 Liquid Glass emblem: overlapping crystal layers ("映" + "集") + luminous moment spark
  var backGlass = new LinearGradientBrush(Color.FromArgb(128, 255, 255, 255), Color.FromArgb(52, 224, 240, 255), 45);
  var backRim = new Pen(new SolidColorBrush(Color.FromArgb(145, 255, 255, 255)), 2.4);
  dc.PushTransform(new RotateTransform(-10, 64, 64));
  dc.DrawRoundedRectangle(backGlass, backRim, new Rect(26, 28, 66, 66), 17, 17);
  dc.Pop();

  var frontGlass = new LinearGradientBrush(Color.FromArgb(248, 255, 255, 255), Color.FromArgb(222, 232, 244, 255), 55);
  var frontRim = new Pen(new SolidColorBrush(Color.FromArgb(240, 255, 255, 255)), 2.2);
  dc.PushTransform(new RotateTransform(6, 68, 66));
  dc.DrawRoundedRectangle(frontGlass, frontRim, new Rect(36, 34, 66, 66), 17, 17);

  // Radiant 4-point "Moment" starlight spark centered in the crystal card
  var sparkBrush = new LinearGradientBrush(Color.FromRgb(10, 132, 255), Color.FromRgb(99, 102, 241), 45);
  var spark = Geometry.Parse("M 69,48 Q 69,67 88,67 Q 69,67 69,86 Q 69,67 50,67 Q 69,67 69,48 Z");
  dc.DrawGeometry(sparkBrush, null, spark);

  // Crisp subtle secondary glint
  dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(220, 56, 189, 248)), null, new Point(84, 52), 3.6, 3.6);
  dc.Pop();

  dc.Pop();
  dc.Pop();
 }

 public static BitmapSource Render(int size, bool tile) {
  var visual = new DrawingVisual();
  using (var dc = visual.RenderOpen()) {
   if (tile) {
    var tileBg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
    tileBg.GradientStops.Add(new GradientStop(Color.FromRgb(76, 195, 255), 0.0));
    tileBg.GradientStops.Add(new GradientStop(Color.FromRgb(10, 132, 255), 0.52));
    tileBg.GradientStops.Add(new GradientStop(Color.FromRgb(94, 92, 230), 1.0));
    var rimBrush = new LinearGradientBrush(Color.FromArgb(190, 255, 255, 255), Color.FromArgb(45, 255, 255, 255), 90);
    var tileBorder = new Pen(rimBrush, Math.Max(1, size * 0.022));
    double inset = Math.Max(0.5, size * 0.015);
    double r = size * 0.24;
    dc.DrawRoundedRectangle(tileBg, tileBorder, new Rect(inset, inset, size - inset * 2, size - inset * 2), r, r);
    // Top liquid-glass specular sheen
    var sheen = new LinearGradientBrush(Color.FromArgb(105, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90);
    dc.DrawRoundedRectangle(sheen, null, new Rect(inset * 2, inset * 2, size - inset * 4, size * 0.44), r * 0.85, r * 0.85);
   }
   var mark = new BrandMark();
   double pad = tile ? size * 0.03 : 0;
   mark.Measure(new Size(size - pad * 2, size - pad * 2));
   mark.Arrange(new Rect(0, 0, size - pad * 2, size - pad * 2));
   var bitmap = new RenderTargetBitmap(Math.Max(1, (int)(size - pad * 2)), Math.Max(1, (int)(size - pad * 2)), 96, 96, PixelFormats.Pbgra32);
   bitmap.Render(mark);
   dc.DrawImage(bitmap, new Rect(pad, pad, size - pad * 2, size - pad * 2));
  }
  var output = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
  output.Render(visual);
  output.Freeze();
  return output;
 }

 static byte[] EncodeBmpIconEntry(BitmapSource source, int size) {
  int stride = size * 4;
  var pixels = new byte[stride * size];
  source.CopyPixels(pixels, stride, 0);
  int andStride = ((size + 31) / 32) * 4;
  using (var ms = new MemoryStream())
  using (var w = new BinaryWriter(ms)) {
   w.Write(40); // BITMAPINFOHEADER size
   w.Write(size);
   w.Write(size * 2); // height * 2 (XOR + AND mask)
   w.Write((ushort)1); // planes
   w.Write((ushort)32); // bpp
   w.Write(0); // BI_RGB
   w.Write(pixels.Length + andStride * size);
   w.Write(0); w.Write(0); w.Write(0); w.Write(0);
   for (int y = size - 1; y >= 0; y--)
    w.Write(pixels, y * stride, stride);
   w.Write(new byte[andStride * size]);
   return ms.ToArray();
  }
 }

 public static void Export(string root) {
  Directory.CreateDirectory(root);
  var sizes = new[] { 16, 24, 32, 48, 64, 128, 256 };
  var data = new byte[sizes.Length][];
  for (int i = 0; i < sizes.Length; i++) {
   var bmp = Render(sizes[i], true);
   if (sizes[i] == 256) {
    var png = new PngBitmapEncoder();
    png.Frames.Add(BitmapFrame.Create(bmp));
    using (var stream = new MemoryStream()) { png.Save(stream); data[i] = stream.ToArray(); }
   } else {
    data[i] = EncodeBmpIconEntry(bmp, sizes[i]);
   }
  }
  using (var writer = new BinaryWriter(File.Create(Path.Combine(root, "Moment.ico")))) {
   writer.Write((ushort)0);
   writer.Write((ushort)1);
   writer.Write((ushort)sizes.Length);
   int offset = 6 + 16 * sizes.Length;
   for (int i = 0; i < sizes.Length; i++) {
    writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
    writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
    writer.Write((byte)0);
    writer.Write((byte)0);
    writer.Write((ushort)1);
    writer.Write((ushort)32);
    writer.Write(data[i].Length);
    writer.Write(offset);
    offset += data[i].Length;
   }
   foreach (var bytes in data) writer.Write(bytes);
  }
  var preview = new PngBitmapEncoder();
  preview.Frames.Add(BitmapFrame.Create(Render(512, true)));
  using (var file = File.Create(Path.Combine(root, "Moment-logo.png"))) preview.Save(file);
 }
}
}
