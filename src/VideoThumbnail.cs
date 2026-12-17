using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Moment {
static class VideoThumbnail {
 [StructLayout(LayoutKind.Sequential)]
 struct SIZE { public int cx; public int cy; }

 [ComImport]
 [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 [Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
 interface IShellItemImageFactory {
  [PreserveSig]
  int GetImage([In, MarshalAs(UnmanagedType.Struct)] SIZE size, [In] int flags, [Out] out IntPtr phbm);
 }

 [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
 static extern int SHCreateItemFromParsingName(
  [In, MarshalAs(UnmanagedType.LPWStr)] string pszPath,
  [In] IntPtr pbc,
  [In, MarshalAs(UnmanagedType.LPStruct)] Guid riid,
  [Out, MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory ppv);

 [DllImport("gdi32.dll")]
 [return: MarshalAs(UnmanagedType.Bool)]
 static extern bool DeleteObject(IntPtr hObject);

 static readonly Guid FactoryGuid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");

 public static BitmapSource Extract(string path, int width, int height) {
  IShellItemImageFactory factory = null;
  IntPtr hBitmap = IntPtr.Zero;
  try {
   if (SHCreateItemFromParsingName(path, IntPtr.Zero, FactoryGuid, out factory) != 0 || factory == null)
    return null;
   int hr = factory.GetImage(new SIZE { cx = width, cy = height }, 0x00000004, out hBitmap);
   if (hr != 0 || hBitmap == IntPtr.Zero) return null;
   var source = Imaging.CreateBitmapSourceFromHBitmap(hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
   source.Freeze();
   return source;
  } catch (Exception ex) {
   AppLog.Write("video-thumbnail",ex);
   return null;
  } finally {
   if (hBitmap != IntPtr.Zero) DeleteObject(hBitmap);
   if (factory != null) Marshal.ReleaseComObject(factory);
  }
 }
}
}
