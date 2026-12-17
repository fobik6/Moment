using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;
namespace Moment {
internal static class VisualModes {
 internal const string System="system", Light="light", Dark="dark";
 internal static string Normalize(string mode){return mode=="system"||mode=="light"?mode:"dark";}
 internal static bool Resolve(string mode,bool systemLight){return Normalize(mode)=="light"||(Normalize(mode)=="system"&&systemLight);}
 internal static bool SystemLight(){try{using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")){return key==null||Convert.ToInt32(key.GetValue("AppsUseLightTheme",1))!=0;}}catch{return true;}}
 internal static bool Resolve(string mode){return mode==System?SystemLight():mode==Light;}
}
public partial class MainWindow {
 bool watchingSystemTheme;
 Task pendingModeSave;
 void QueueModeSave(){
  var snapshot=preferences.Snapshot();
  string path=lib.Root;
  Action write=()=>{
   try{snapshot.Save(path);}catch(Exception ex){AppLog.Write("save-visual-mode",ex);}
  };
  // Serialize writes to settings.xml.tmp without blocking subsequent clicks.
  pendingModeSave=pendingModeSave==null
   ?Task.Factory.StartNew(write,System.Threading.CancellationToken.None,TaskCreationOptions.None,TaskScheduler.Default)
   :pendingModeSave.ContinueWith(previous=>write(),TaskScheduler.Default);
 }
 void FlushModeSave(){
  if(pendingModeSave==null)return;
  pendingModeSave.Wait();
  pendingModeSave=null;
 }
 void CycleVisualMode(){
  string current=VisualModes.Normalize(preferences.VisualMode);
  preferences.VisualMode=current==VisualModes.System?VisualModes.Light:
   current==VisualModes.Light?VisualModes.Dark:VisualModes.System;
  QueueModeSave();
  ApplyAppearance(true);
  UpdateThemeToggleVisual(preferences.VisualMode,true);
 }
 void ConfigureVisualTheme(){
  bool changed=UiTheme.SetLight(VisualModes.Resolve(preferences.VisualMode));
  if(changed){roundedButton=quietButton=null;circleTemplates.Clear();DisclosureButton.ResetTemplates();}
 }
 void WatchSystemTheme(){if(watchingSystemTheme)return;watchingSystemTheme=true;SystemEvents.UserPreferenceChanged+=SystemThemeChanged;Closed+=(s,e)=>{SystemEvents.UserPreferenceChanged-=SystemThemeChanged;watchingSystemTheme=false;FlushModeSave();};}
 void SystemThemeChanged(object sender,UserPreferenceChangedEventArgs e){
  if(!watchingSystemTheme||VisualModes.Normalize(preferences.VisualMode)!="system"||Dispatcher.HasShutdownStarted)return;
  Dispatcher.BeginInvoke(new Action(()=>{if(watchingSystemTheme&&VisualModes.Normalize(preferences.VisualMode)=="system"&&UiTheme.IsLight!=VisualModes.Resolve(preferences.VisualMode)){ApplyAppearance(true);if(Application.Current!=null)foreach(Window window in Application.Current.Windows)if(window!=this){ModernInputs(window);Interaction.Reset(window);DesktopChrome.Apply(window);}}}));
 }
}
}
