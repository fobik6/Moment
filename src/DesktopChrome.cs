using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Shell;
namespace Moment {
public static class DesktopChrome {
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 internal static void FitWorkArea(Window window){
  var area=SystemParameters.WorkArea;
  if(area.Width<=0 || area.Height<=0)return;
  double width=Math.Max(1,area.Width-16),height=Math.Max(1,area.Height-16);
  window.MinWidth=Math.Min(window.MinWidth,width);
  window.MinHeight=Math.Min(window.MinHeight,height);
  window.Width=Math.Min(window.Width,width);
  window.Height=Math.Min(window.Height,height);
 }
 public static void Install(MainWindow window){InstallFrameless(window,64);}
 public static void InstallFrameless(Window window,double height,double radius=0){
  window.WindowStyle=WindowStyle.None;
  window.ResizeMode=ResizeMode.CanResize;
  WindowChrome.SetWindowChrome(window,new WindowChrome{
   CaptionHeight=height, ResizeBorderThickness=new Thickness(6),
   GlassFrameThickness=new Thickness(0), CornerRadius=new CornerRadius(radius),
   UseAeroCaptionButtons=false
  });
  Install((Window)window);
 }
 public static void Install(Window window){window.SourceInitialized+=(s,e)=>Apply(window);}
 public static void Apply(Window window){try{IntPtr handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;int dark=UiTheme.IsLight?0:1;DwmSetWindowAttribute(handle,20,ref dark,4);int caption=UiTheme.IsLight?0xF5F7F4:0x191710,text=UiTheme.IsLight?0x2D3720:0xF3F5F1;DwmSetWindowAttribute(handle,35,ref caption,4);DwmSetWindowAttribute(handle,36,ref text,4);}catch(DllNotFoundException){}catch(EntryPointNotFoundException){}}
}
}
