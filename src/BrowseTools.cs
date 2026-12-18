using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
namespace Moment {
 public partial class MainWindow {
  Button browseButton;
  int dateDays=30;
  DateTime fromDate=DateTime.Today.AddDays(-6),toDate=DateTime.Today;
  bool TagOverview { get {return folderRailSelected && selectedCategoryId==null && !musicVisible && !libraryView;} }
  bool MatchesImportDate(DateTime added){
   var day=added.Date;
   if(dateDays==0)return day>=fromDate && day<=toDate;
   var today=DateTime.Today;
   return day>=today.AddDays(1-dateDays) && day<=today;
  }
  string DateLabel(int days){
   switch(days){
    case -1:return CategoryText("全部时间","All dates");
    case 1:return CategoryText("今天","Today");
    case 7:return CategoryText("近 7 天","Last 7 days");
    case 30:return CategoryText("近 30 天","Last 30 days");
    default:return CategoryText("自定义日期","Custom dates");
   }
  }
  void BuildBrowseTools(DockPanel tools){
   browseButton=Button("",()=>{
    if(TagOverview)BeginFolderEdit(null);
    else if(IsTagPageActive())ShowRailTags();
    else OpenDates();
   },false);
   browseButton.Tag=null;browseButton.Height=30;browseButton.Margin=new Thickness(0,14,8,0);
   DockPanel.SetDock(browseButton,Dock.Right);tools.Children.Add(browseButton);
  }
  void UpdateBrowseTools(){
   if(browseButton==null)return;
   bool tags=IsTagPageActive();
   bool home=!libraryView&&!musicVisible&&!favorites&&filter=="全部"&&selectedCategoryId==null;
   browseButton.Visibility=(TagOverview?preferences.TagDrawerEnabled:tags||home)?Visibility.Visible:Visibility.Collapsed;
   if(TagOverview)sortButton.Visibility=Visibility.Collapsed;
   browseButton.Content=TagOverview?CategoryText("＋ 新建标签","+ New tag"):tags?CategoryText("← 全部标签","All tags"):DateLabel(recentOnly?dateDays:-1)+" ▾";
   browseButton.ToolTip=recentOnly&&dateDays==0?fromDate.ToString("yyyy-MM-dd")+" – "+toDate.ToString("yyyy-MM-dd"):browseButton.Content;
  }
  void OpenDates(){
   var popup=new Popup{PlacementTarget=browseButton,Placement=PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false};
   var stack=new StackPanel{Width=214};
   popup.Child=new Border{Background=UiTheme.Surface,BorderBrush=UiTheme.Hairline,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14),Padding=new Thickness(10),Child=stack};
   Action<int> apply=days=>{popup.IsOpen=false;recentOnly=days> -1;dateDays=days;Refresh();};
   foreach(int n in new[]{-1,1,7,30}){
    int days=n;
    stack.Children.Add(Button(DateLabel(days),()=>apply(days),(recentOnly?dateDays:-1)==days));
   }
   var custom=new StackPanel{Visibility=recentOnly&&dateDays==0?Visibility.Visible:Visibility.Collapsed};
   stack.Children.Add(Button(DateLabel(0)+" ▾",()=>custom.Visibility=Visibility.Visible,false));
   stack.Children.Add(custom);
   var start=new DatePicker{SelectedDate=fromDate};
   var end=new DatePicker{SelectedDate=toDate};
   custom.Children.Add(Text(CategoryText("起始日期","From"),12,UiTheme.Text));custom.Children.Add(start);
   custom.Children.Add(Text(CategoryText("结束日期","Through"),12,UiTheme.Text));custom.Children.Add(end);
   var confirm=Button(CategoryText("应用","Apply"),()=>{fromDate=start.SelectedDate.Value.Date;toDate=end.SelectedDate.Value.Date;apply(0);},true);
   EventHandler<SelectionChangedEventArgs> validate=(s,e)=>confirm.IsEnabled=start.SelectedDate<=end.SelectedDate;
   start.SelectedDateChanged+=validate;end.SelectedDateChanged+=validate;custom.Children.Add(confirm);
   popup.IsOpen=true;
  }
  void RenderTagOverview(List<Memory> items){
   var ordered=items.OrderByDescending(m=>m.Added).ToList();
   var groups=ordered.SelectMany(m=>m.TagIds.Select(id=>new{id,m})).ToLookup(x=>x.id,x=>x.m);
   int index=0;
   foreach(var tag in lib.Categories){
    var section=new LibrarySection{Id=tag.Id,Name=tag.Name,Items=groups[tag.Id].ToList()};
    cards.Children.Add(BuildLibraryCard(section,index++,true));
   }
   var other=new LibrarySection{Id="",Name=CategoryText("未分类","Uncategorized"),Items=ordered.Where(m=>!lib.HasCategory(m.CategoryId)).ToList()};
   cards.Children.Add(BuildLibraryCard(other,index,true));
   visibleCount.Text=index+CategoryText(" 个标签"," tags");
  }
 }
}
