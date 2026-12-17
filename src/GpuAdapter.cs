using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Microsoft.Win32;

namespace Moment {
 internal static class GpuAdapter {
  internal static readonly string[] Modes={"auto","eco","balanced","ultra"};
  internal static readonly int Tier=RenderCapability.Tier>>16;
  internal static readonly string Name=Detect();
  internal static readonly string Automatic=Classify(Name,Tier);
  internal static volatile string Mode=Automatic;
  internal static bool Eco {get{return Mode=="eco";}}
  internal static int Workers {get{return Eco?2:Mode=="balanced"?4:6;}}
  internal static int Fps(bool active){
   return active?(Eco?30:Mode=="balanced"?48:60):(Eco?8:Mode=="balanced"?12:20);
  }
  internal static double Limit(double radius){return Eco?Math.Min(6,radius):radius;}
  internal static string Normalize(string value){return Array.IndexOf(Modes,value)<0?"auto":value;}
  internal static string Resolve(string value){return Normalize(value)=="auto"?Automatic:value;}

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
  static int Rank(string name){
   return (Model(name).Success?10:Regex.IsMatch(name,@"(?i)NVIDIA|Radeon Pro|Quadro")?6:0)+Array.IndexOf(Modes,Classify(name,2));
  }
  static string Detect(){
   string best="Unknown GPU";
   try{
    using(var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}")){
     if(root!=null)foreach(string id in root.GetSubKeyNames()){
      if(!Regex.IsMatch(id,@"^\d{4}$"))continue;
      try{
       using(var key=root.OpenSubKey(id)){
        string name=key==null?null:key.GetValue("DriverDesc") as string;
        if(!string.IsNullOrWhiteSpace(name)&&(best=="Unknown GPU"||Rank(name)>Rank(best)))best=name;
       }
      }catch(UnauthorizedAccessException){}catch(IOException){}catch(System.Security.SecurityException){}
     }
    }
   }catch(UnauthorizedAccessException){}catch(IOException){}catch(System.Security.SecurityException){}
   return best;
  }
  internal static void Verify(string root){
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
   if(Rank("AMD Radeon(TM) 610M")>=Rank("NVIDIA GeForce RTX 5070 Laptop GPU"))throw new Exception("Adapter selection");
   foreach(string mode in Modes){
    new Preferences{PerformanceMode=mode}.Save(root);
    if(Preferences.Load(root).PerformanceMode!=mode)throw new Exception(mode);
   }
   File.WriteAllText(Path.Combine(root,"gpu.txt"),"PASS "+count+" models/fallbacks, tier fallback, dual GPU, XML modes. "+Name+" Tier "+Tier+" "+Automatic);
  }
 }
}
