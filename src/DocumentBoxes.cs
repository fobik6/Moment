using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Moment {
 public partial class MainWindow {
  readonly Border attributePanel=new Border{Width=214,Margin=new Thickness(24,18,0,20),Padding=new Thickness(10,14,10,14),CornerRadius=new CornerRadius(18),Visibility=Visibility.Collapsed};
  int attributeIndex;
  static readonly string[][] extensions={
   ".doc .docx .wps .rtf .odt .pages".Split(' '),
   ".pdf .epub .mobi .azw3 .djvu .fb2 .chm .ofd .caj".Split(' '),
   ".xls .xlsx .et .csv .tsv .ods .num .numbers".Split(' '),
   ".ppt .pptx .dps .odp .pps .key".Split(' '),
   ".txt .md .markdown .log .ini .cfg .conf .tex .org .json .xml .yaml .yml .toml .html .htm .css .js .ts .cs .py .java .c .cpp .h .sql .sh .ps1 .bat".Split(' ')
  };
  static int AttributeOf(Memory m){
   if(!m.Document)return 0;
   string ext=System.IO.Path.GetExtension(m.File).ToLowerInvariant();
   for(int i=0;i<extensions.Length;i++)if(extensions[i].Contains(ext))return i+1;
   return 6;
  }
  void SelectAttribute(int index){attributeIndex=index;ScrollBoxTop();Refresh();}
  bool attributesHidden;
  readonly SidebarHandle attributeHandle=new SidebarHandle{Visibility=Visibility.Collapsed};
  void UpdateAttributeHandle(){
   attributePanel.Visibility=attributesHidden?Visibility.Collapsed:Visibility.Visible;
   attributeHandle.Visibility=Visibility.Visible;
   attributeHandle.Sync(!attributesHidden);
   attributeHandle.ToolTip=attributesHidden?CategoryText("展开文档属性","Show document types"):CategoryText("收起文档属性","Hide document types");
   System.Windows.Automation.AutomationProperties.SetName(attributeHandle,attributeHandle.ToolTip.ToString());
  }
  void RefreshAttributes(){
   if(filter!="文档"||musicVisible||libraryView){attributeHandle.Visibility=attributePanel.Visibility=Visibility.Collapsed;attributeIndex=0;return;}

   preferences.Material.Apply(attributePanel,true);
   var rows=new StackPanel();
   UpdateAttributeHandle();
   attributePanel.Child=new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   rows.Children.Add(new TextBlock{Text=CategoryText("文档属性","Document types"),Foreground=UiTheme.Muted,Margin=new Thickness(12,4,0,12),FontSize=13});
   string[] names=new[]{"全部属性","办公文档","PDF 与电子书","表格与数据","演示汇报","笔记与代码","其他文档"};
   string[] en={"All types","Office documents","PDF & e-books","Spreadsheets","Presentations","Notes & code","Other documents"};
   Color[] colors={Colors.MediumSlateBlue,Colors.DodgerBlue,Colors.IndianRed,Colors.MediumSeaGreen,Colors.DarkOrange,Colors.MediumPurple,Colors.SlateGray};
   int[] totals=new int[7];
   IEnumerable<Memory> scope=CategoryScope();
   if(!string.IsNullOrWhiteSpace(libraryQuery))scope=SearchTagsAndNames(scope,libraryQuery.Trim());
   foreach(var m in scope){totals[0]++;int type=AttributeOf(m);if(type!=0)totals[type]++;}
   for(int i=0;i<names.Length;i++){
    int index=i;
    string name=CategoryText(names[i],en[i]);
    var b=Button(name,()=>SelectAttribute(index),false);
    b.Margin=new Thickness(0,2,0,2);b.BorderThickness=new Thickness(0);b.Padding=new Thickness(0);b.Height=42;
    if(i==attributeIndex){b.Background=DocumentTint(colors[i],UiTheme.IsLight ? .15 : .25);b.FontWeight=FontWeights.SemiBold;}
    var row=new DockPanel{Width=164};
    var count=new TextBlock{Text=totals[i].ToString(),Foreground=UiTheme.Muted};
    DockPanel.SetDock(count,Dock.Right);row.Children.Add(count);
    row.Children.Add(new Border{Width=8,Height=8,CornerRadius=new CornerRadius(4),Background=new SolidColorBrush(colors[i]),Margin=new Thickness(0,0,10,0)});
    row.Children.Add(new TextBlock{Text=name,TextTrimming=TextTrimming.CharacterEllipsis});
    b.Content=row;rows.Children.Add(b);
   }
  }
  DockPanel boxHeader;
  void ResetBox(){activeProject=null;}
  void OpenBox(string id){activeProject=id;ScrollBoxTop();Refresh();}
  void ResetStaleBox(){
   if(filter!="文档"||musicVisible||libraryView||(!string.IsNullOrEmpty(activeProject)&&!lib.HasCategory(activeProject)))ResetBox();
   boxHeader.Visibility=Visibility.Collapsed;
   boxHeader.Children.Clear();
  }
  void ScrollBoxTop(){
   var scroll=libraryPanel.Child as ScrollViewer;
   if(scroll!=null)scroll.ScrollToTop();
  }
  string BoxTitle(){
   return string.IsNullOrEmpty(activeProject)?CategoryText("未归类","Uncategorized"):lib.Categories.First(c=>c.Id==activeProject).Name;
  }
  bool RenderBoxes(List<Memory> list){
   if(filter!="文档"||musicVisible)return false;
   if(activeProject!=null){
    boxHeader.Visibility=Visibility.Visible;
    boxHeader.Children.Add(Button(CategoryText("← 返回收纳盒","← All boxes"),()=>OpenBox(null),false));
    boxHeader.Children.Add(new TextBlock{Text=BoxTitle()+"  ·  "+list.Count,Foreground=UiTheme.Text,FontSize=16,
     FontWeight=FontWeights.SemiBold,Margin=new Thickness(16,0,0,0),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
    return false;
   }
   var projects=list.ToLookup(m=>m.ProjectId??"");
   foreach(var category in lib.Categories){
    string id=category.Id;
    AddBox(id,category.Name,projects[id],()=>OpenBox(id));
   }
   AddBox("",CategoryText("未归类","Uncategorized"),projects[""],()=>OpenBox(""));
   AddBox("new",CategoryText("＋ 新建收纳盒","＋ New box"),null,()=>EditProject(null));
   return true;
  }
  void AddBox(string id,string name,IEnumerable<Memory> items,Action open){
   var preview=items==null?null:items.Take(4).ToArray();
   bool light=UiTheme.IsLight;
   var face=new Border{Width=144,Height=144,CornerRadius=new CornerRadius(24),Padding=new Thickness(10),
    BorderThickness=new Thickness(1),BorderBrush=DocumentTint(light?Colors.SlateGray:Colors.White,.23),
    Background=new LinearGradientBrush(light?Color.FromArgb(235,255,255,255):Color.FromArgb(49,255,255,255),
     light?Color.FromArgb(145,209,220,238):Color.FromArgb(24,202,216,255),55)};
   if(preview==null)face.Child=new TextBlock{Text="＋",FontSize=46,Foreground=UiTheme.Muted,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
   else {
    var grid=new UniformGrid{Rows=2,Columns=2};
    for(int i=0;i<4;i++){
     if(i>=preview.Length){
      grid.Children.Add(new Border{Margin=new Thickness(6,4,6,4),CornerRadius=new CornerRadius(10),Background=DocumentTint(light?Colors.SlateGray:Colors.White,.10)});
      continue;
     }
     var item=preview[i];
     string label=item.Document?System.IO.Path.GetExtension(item.File).TrimStart('.').ToUpperInvariant():item.Video?"▶":item.Audio?"♫":"▧";
     var color=(Color)ColorConverter.ConvertFromString(PreviewColor(item));
     var page=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
     if(item.Document){
     page.Children.Add(new Border{Width=22,Height=3,CornerRadius=new CornerRadius(2),Background=DocumentTint(Colors.White,.78)});
     page.Children.Add(new Border{Width=15,Height=3,Margin=new Thickness(0,3,7,5),CornerRadius=new CornerRadius(2),Background=DocumentTint(Colors.White,.5)});
     }
     page.Children.Add(new TextBlock{Text=label,FontSize=!item.Document?25:label.Length>5?8:10,FontWeight=FontWeights.Bold,Foreground=Brushes.White,TextAlignment=TextAlignment.Center});
     var top=Color.Add(color,Color.FromArgb(0,(byte)(12+i*5),(byte)(12+i*6),18));
     grid.Children.Add(new Border{Margin=new Thickness(6,4,6,4),CornerRadius=new CornerRadius(10),Child=page,Background=new LinearGradientBrush(top,color,90)});
    }
    face.Child=grid;
   }
   var stack=new StackPanel{Width=160};
   stack.Children.Add(face);
   stack.Children.Add(new TextBlock{Text=name,TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold,Foreground=UiTheme.Text,FontSize=14,Margin=new Thickness(0,10,0,3)});
   if(preview!=null)stack.Children.Add(new TextBlock{Text=items.Count()+CategoryText(" 个文件"," files"),TextAlignment=TextAlignment.Center,Foreground=UiTheme.Muted,FontSize=12});
   var button=new Button{Content=stack,Tag=id,ToolTip=name,Cursor=System.Windows.Input.Cursors.Hand,Margin=new Thickness(10,8,10,18),
    Template=new ControlTemplate(typeof(Button)){VisualTree=new FrameworkElementFactory(typeof(ContentPresenter))}};
   System.Windows.Automation.AutomationProperties.SetName(button,name);
   button.MouseEnter+=delegate{face.BorderBrush=LabelAccent;};
   button.MouseLeave+=delegate{face.BorderBrush=DocumentTint(light?Colors.SlateGray:Colors.White,.23);};
   button.Click+=delegate{open();};
   if(items!=null&&id!=""){
    button.ContextMenu=new ContextMenu();
    button.ContextMenu.Items.Add(ProjectAction(CategoryText("重命名","Rename"),()=>EditProject(id)));
    button.ContextMenu.Items.Add(ProjectAction(CategoryText("删除收纳盒","Delete box"),()=>{
     var dialog=new CategoryDialog(CategoryText("删除收纳盒？","Delete box?"),name+CategoryText(" 和同名标签将被移除，原文件保留。"," and its tag will be removed. Files are kept."),id,null,CommitFolderDeletion,true){Owner=this};
     if(dialog.ShowDialog()==true)Refresh();
    }));
   }
   cards.Children.Add(button);
  }
 }
}
