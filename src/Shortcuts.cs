using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace Moment {
 internal static class MainKeys {
  internal const string Defaults="Ctrl+O|Ctrl+A|Ctrl+F|Ctrl+Z|F5|Delete|Space";
  internal static string[] Read(string saved){
   var keys=(saved??"").Split('|');
   return keys.Length==7?keys:Defaults.Split('|');
  }
  internal static string Name(Key k,ModifierKeys mods){
   if((mods & ~(ModifierKeys.Control|ModifierKeys.Shift))!=0)return null;
   bool ctrl=(mods&ModifierKeys.Control)!=0;
   if(!(ctrl && k>=Key.A && k<=Key.Z) && !(k>=Key.F1 && k<=Key.F12 && k!=Key.F2) && k!=Key.Delete && k!=Key.Space)return null;
   return (ctrl?"Ctrl+":"")+((mods&ModifierKeys.Shift)!=0?"Shift+":"")+k;
  }
 }
 public partial class SettingsWindow {
  string[] bindings;
  readonly Button[] keyButtons=new Button[7];
  int recording=-1;
  TextBlock keyHint;
  void EndCapture(){
   recording=-1;
   for(int i=0;i<bindings.Length;i++)keyButtons[i].Content=bindings[i];
   keyHint.Text=T("点击按键后输入新组合，Esc 取消。F2 保留用于重命名。","Click a key to reassign it. Esc cancels. F2 is reserved for rename.");
  }
  void ResetKeys(){bindings=MainKeys.Read(null);EndCapture();}
  StackPanel ShortcutPage(Preferences initial){
   bindings=MainKeys.Read(initial.Shortcuts);
   var page=Page(T("快捷键","Shortcuts"),T("主窗口内生效，保存后应用","Main window shortcuts take effect after saving"));
   var card=GroupedCard();
   var labels=new[]{T("导入文件","Import files"),T("全选","Select all"),T("搜索","Search"),T("撤销移除","Undo removal"),T("刷新","Refresh"),T("移除选中项","Remove selection"),T("快速预览","Quick preview")};
   keyHint=new TextBlock{TextWrapping=TextWrapping.Wrap,Foreground=UiTheme.Text,Margin=new Thickness(0,0,0,12)};
   page.Children.Add(keyHint);
   for(int i=0;i<labels.Length;i++){
    int index=i;
    var b=MainWindow.Button(bindings[i],()=>{
     EndCapture();recording=index;keyButtons[index].Focus();
     keyButtons[index].Content=T("请按键…","Press keys…");
     keyHint.Text=T("支持 Ctrl + 字母、功能键、Delete 或 Space，可加 Shift。","Use Ctrl + letter, function keys, Delete or Space, optionally with Shift.");
    },false);
    keyButtons[i]=b;b.MinWidth=152;
    b.LostKeyboardFocus+=(s,e)=>{if(recording==index)EndCapture();};
    b.PreviewKeyDown+=(s,e)=>{
     if(recording!=index)return;
     if(e.Key==Key.Tab)return;
     e.Handled=true;
     if(e.Key==Key.Escape){EndCapture();return;}
     if(e.Key==Key.LeftCtrl||e.Key==Key.RightCtrl||e.Key==Key.LeftShift||e.Key==Key.RightShift)return;
     var name=MainKeys.Name(e.Key,Keyboard.Modifiers);
     if(name==null){keyHint.Text=T("此按键不可用，请尝试 Ctrl + 字母。","Unavailable key. Try Ctrl + letter.");return;}
     int other=Array.IndexOf(bindings,name);
     if(other>=0&&other!=index){keyHint.Text=name+T(" 已用于"," is assigned to ")+labels[other];return;}
     bindings[index]=name;EndCapture();
    };
    card.Children.Add(SettingRow(labels[i],new Border(),b,i>0));
   }
   page.Children.Add(WrapGroupedCard(card,new Thickness(16,0,16,0)));
   var reset=MainWindow.Button(T("恢复默认快捷键","Reset shortcuts"),ResetKeys,false);
   reset.HorizontalAlignment=HorizontalAlignment.Left;page.Children.Add(reset);
   EndCapture();return page;
  }
 }
}
