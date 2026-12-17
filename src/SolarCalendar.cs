using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace Moment {
 internal static partial class SolarDates {
  internal static readonly string[] Names="小寒 大寒 立春 雨水 惊蛰 春分 清明 谷雨 立夏 小满 芒种 夏至 小暑 大暑 立秋 处暑 白露 秋分 寒露 霜降 立冬 小雪 大雪 冬至".Split(' ');
  internal static DateTime Today {get{return DateTime.UtcNow.AddHours(8).Date;}}
  internal static int Day(int year,int term){return days[(Math.Max(1900,Math.Min(2100,year))-1900)*24+term];}
  internal static int Term(DateTime date){
   int i=(date.Month-1)*2;
   return date.Day<Day(date.Year,i)?(i+23)%24:date.Day<Day(date.Year,i+1)?i:i+1;
  }
  internal static int Season(int term){return ((term+22)%24)/6;}
  internal static string Caption(int term){return "春夏秋冬"[Season(term)]+" · "+Names[term];}
  internal static string Next(DateTime date){
   int next=(Term(date)+1)%24;
   int year=date.Year+(next==0&&date.Month==12?1:0);
   return Names[next]+"  "+(next/2+1)+"月"+Day(year,next)+"日";
  }
 }
 public partial class MainWindow {
  readonly TextBlock termLabel=new TextBlock{FontSize=12,Margin=new Thickness(14,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
  int currentTerm=-1;
  void UpdateTerm(){
   var today=SolarDates.Today;currentTerm=SolarDates.Term(today);
   termLabel.Text=SolarDates.Caption(currentTerm);termLabel.Foreground=UiTheme.Muted;
   termLabel.ToolTip="下个节气 · "+SolarDates.Next(today);
   termLabel.Visibility=preferences.Material.Season?Visibility.Visible:Visibility.Collapsed;
  }
 }
}