using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace Moment {
 internal static class GpuAdapter {
  internal static readonly string[] Modes={"auto","eco","balanced","ultra"};
  static int Tier;
  static string Name;
  static System.Threading.Tasks.Task detection;
  static volatile int level;
  static readonly int[] foreground={15,24,24,30,30},background={3,4,5,6,8},blur={2,4,6,9,12};
  internal static bool Eco {get{return level<=1 || onBattery || lowPower;}}
  internal static double Density {get{return lowPower?.10:onBattery?.15:.18+.055*level;}}
  static int SelectLevel(string name,int tier,bool battery,int cores){
   if(tier<2 || cores<=2)return 0;
   string group=Classify(name,tier);
   int quality=group=="eco"?1:group=="balanced"?2:3;
   if(quality==3 && Regex.IsMatch(name,@"(?i)\b(RTX\s*(30[89]0|40[89]0|50[789]0)|RX\s*(7900|9070))\b"))quality=4;
   return Math.Min(quality,cores<=4?1:battery?2:4);
  }
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
  internal static bool AppForeground(){
   uint pid;
   return GetWindowThreadProcessId(GetForegroundWindow(),out pid)!=0 && pid==GetCurrentProcessId();
  }

  static string screen;
  static volatile bool onBattery, lowPower;
  [StructLayout(LayoutKind.Sequential)]
  struct PowerInfo {
   public byte ac,flags,percent,saver;
   public uint remaining,full;
  }
  [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out PowerInfo status);
  static bool Conserve(bool battery,int percent,bool saver){
   return saver || (battery && percent<=20);
  }
  internal static int ThumbnailWidth {get{return lowPower?320:Eco?384:480;}}
  internal static long CacheBudget {get{return (lowPower?32L:Eco?64L:128L)*1024*1024;}}
  static int lastScan;
  internal static void Start(){
   if(detection==null)Refresh(IntPtr.Zero);
  }
  internal static void Refresh(IntPtr hwnd){
   if(detection!=null&&!detection.IsCompleted)return;
   var monitor=hwnd==IntPtr.Zero?Forms.Screen.PrimaryScreen:Forms.Screen.FromHandle(hwnd);
   string device=monitor==null?"":monitor.DeviceName;
   PowerInfo power;
   bool known=GetSystemPowerStatus(out power);
   bool battery=known && power.ac==0;
   lowPower=known && Conserve(battery,power.percent,power.saver==1);
   int tier=RenderCapability.Tier>>16;
   int now=Environment.TickCount;
   if(device==screen && unchecked((uint)(now-lastScan))<30000){
    if(onBattery!=battery || Tier!=tier){
     Tier=tier;
     onBattery=battery;
     level=SelectLevel(Name,tier,battery,Environment.ProcessorCount);
    }
    return;
   }
   screen=device;
   lastScan=now;
   Tier=tier;
   onBattery=battery;
   detection=System.Threading.Tasks.Task.Run(()=>{
    Name=Detect(device);
    level=SelectLevel(Name,tier,battery,Environment.ProcessorCount);
   });
  }
  internal static int Workers {get{return Eco?1:level<=2?2:3;}}
  internal static int Fps(bool active,int target=0){if(active && target>=10 && target<=60)return target;if(lowPower)return active?15:2;if(onBattery)return active?Math.Min(20,foreground[level]):3;return (active?foreground:background)[level];}
  internal static double Limit(double radius){return Math.Min(lowPower?2:onBattery?4:blur[level],radius);}
  static Match Model(string name){
   return Regex.Match(name??"", @"\b(GTX|RTX|GT|RX)\s*([0-9]{3,4})(?![0-9])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  }
  internal static string Classify(string gpuName,int renderTier){
   if(renderTier<2)return "eco";
   var m=Model(gpuName);
   if(!m.Success)return Regex.IsMatch(gpuName??"", @"(?i)Radeon.*\b(780|880|890)M\b")?"balanced":"eco";
   int n=int.Parse(m.Groups[2].Value);
   if(m.Groups[1].Value.ToUpperInvariant()=="RX"){
    if(n>=9000 || n>=7800 && n<8000 || n>=6800 && n<7000)return "ultra";
    if(n>=5600 && n<6000 || n>=6600 && n<6800 || n>=7600 && n<7800)return "balanced";
   }else{
    if(n>=5050 && n<5100 || n>=4060 && n<4100 || n>=3070 && n<3100)return "ultra";
    if(n>=1070 && n<=1080 || n==1660 || n>=2050 && n<2100 || n>=3050 && n<3070 || n==4050)return "balanced";
   }
   return "eco";
  }
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct DisplayDevice {
   public int size;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string device;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string adapter;
   public int flags;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string id;
   [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string key;
  }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]
  static extern bool EnumDisplayDevices(string device,uint index,ref DisplayDevice info,uint flags);
  // Budget for the display driving the window. Windows controls GPU offloading.
  static bool Matches(string screen,string device,int flags){
   return (flags&1)!=0 && string.Equals(screen,device,StringComparison.OrdinalIgnoreCase);
  }
  static string Detect(string screen){
   var info=new DisplayDevice{size=Marshal.SizeOf(typeof(DisplayDevice))};
   for(uint i=0;EnumDisplayDevices(null,i,ref info,0);i++){
    if(Matches(screen,info.device,info.flags))return info.adapter??"Unknown GPU";
   }
   return "Unknown GPU";
  }
  internal static void Verify(string root){
   Start();
   detection.Wait();
   Directory.CreateDirectory(root);
   string[] groups={
    "GT 1030,GTX 1050,GTX 1050 Ti,GTX 1060,GTX 1650,RX 460,RX 470,RX 480,RX 550,RX 560,RX 570,RX 580,RX 590,RX 5300M,RX 5500 XT,RX 6400,RX 6500 XT,Radeon Vega,Radeon 660M,Radeon 680M,Intel UHD,",
    "GTX 1070,GTX 1080,GTX 1080 Ti,GTX 1660,GTX 1660 Super,GTX 1660 Ti,RTX 2060,RTX 2070,RTX 2080,RTX 3050,RTX 3060,RTX 3060 Ti,RTX 4050 Laptop,RX 5600 XT,RX 5700,RX 5700 XT,RX 6600M,RX 6650 XT,RX 6700 XT,RX 6750 XT,RX 7600,RX 7600 XT,RX 7700 XT,Radeon 780M,Radeon 880M,Radeon 890M",
    "RTX 3070,RTX 3080,RTX 3090,RTX 4060,RTX 4060 Ti,RTX 4070 Super,RTX 4080,RTX 4090,RTX 5050,RTX 5060,RTX 5060 Ti,RTX 5070 Laptop GPU,RTX 5080,RTX 5090,RX 6800,RX 6800 XT,RX 6900 XT,RX 6950 XT,RX 7800 XT,RX 7900 GRE,RX 7900 XT,RX 7900 XTX,RX 9060,RX 9070,RX 9070 XT"};
   int count=0;
   for(int i=0;i<groups.Length;i++)foreach(string gpu in groups[i].Split(',')){
    if(Classify(gpu,2)!=Modes[i+1]||Classify(gpu,1)!="eco")throw new Exception(gpu);
    count++;
   }
   if(Matches("internal","external",1)||Matches("internal","internal",0)||!Matches("internal","internal",1))throw new Exception("Adapter selection");
   var samples=new[]{"Intel UHD","GTX 1050","RTX 3060","RTX 4060","RTX 5070 Laptop GPU"};
   for(int i=0;i<samples.Length;i++){
    if(SelectLevel(samples[i],i==0?1:2,false,8)!=i || SelectLevel(samples[i],2,true,8)>2 || SelectLevel(samples[i],0,false,8)!=0)throw new Exception("Rendering level "+i);
   }
   if(!Conserve(true,20,false)||Conserve(true,255,false)||Conserve(false,10,false)||!Conserve(false,90,true))throw new Exception("Power policy");
   if(Fps(true,47)!=47||Fps(false,60)!=Fps(false)||Fps(true,61)!=Fps(true))throw new Exception("Custom FPS");
   if(Fps(true)>30||Fps(false)>8||Workers>3||Limit(60)>12)throw new Exception("Startup rendering budget");
   File.WriteAllText(Path.Combine(root,"gpu.txt"),"PASS "+count+" models/fallbacks, tier fallback, dual GPU, startup budget. "+Name+" Tier "+Tier+" "+("level "+(level+1)+"/5"));
  }
 }
}
