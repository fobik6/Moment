using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Data;
namespace Moment {
public partial class MainWindow {
 // null means all memories; empty means uncategorized; otherwise a stable category ID.
 string selectedCategoryId;
 StackPanel categoryRows;
 Button categoryToggle;
 Border folderTree,folderEditor;
 TextBox folderNameInput;
 TextBlock folderEditorTitle,folderEditorError,folderSectionTitle,folderFooter,folderSubtitle;
 Button folderSave,folderCancel;
 string editingFolderId;bool foldersExpanded=true;
 readonly Dictionary<string,Button> folderRowButtons=new Dictionary<string,Button>();
 static string CategoryText(string zh,string en){return Locale.Language=="en-US"?en:zh;}
 bool InZone(Memory m){return true;}
 bool MatchesType(Memory m){
  switch(filter){
   case "照片":return m.IsPhoto;
   case "文档":return true;
   case "视频":return m.Video;
   case "音频":return m.Audio;
   default:return filter=="全部";
  }
 }
 List<Memory> CategoryScope(bool allTypes=false){return lib.Items.Where(m=>InZone(m)&&(activeProject==null||activeProject==(m.ProjectId??""))&&(allTypes||MatchesType(m))&&(!favorites||m.Favorite)&&(!recentOnly||m.Added>=DateTime.Now.AddDays(-30))&&(selectedCategoryId==null||(selectedCategoryId==""?!lib.HasCategory(m.CategoryId):m.TagIds.Contains(selectedCategoryId)))).ToList();}
 string CurrentCategoryTitle(){if(recentOnly)return CategoryText("最近导入","Recent imports");if(selectedCategoryId==null){if(!favorites&&filter=="视频")return Locale.Get("视频");if(!favorites&&filter=="文档")return Locale.Get("文档");return Locale.Get(favorites?"我的收藏":"所有回忆");}var category=lib.Categories.FirstOrDefault(c=>c.Id==selectedCategoryId);return category==null?CategoryText("未分类","Uncategorized"):category.Name;}
 TextBlock FolderText(string value,double size,Brush color){var text=Text(value,size,color);text.Tag=null;text.Margin=new Thickness(0);return text;}
 UIElement BuildCategoryNavigation(){
  var layout=new Grid{Background=Brushes.Transparent};
  foreach(var height in new[]{GridLength.Auto,GridLength.Auto,GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto})layout.RowDefinitions.Add(new RowDefinition{Height=height});
  var headingText=new StackPanel{Margin=new Thickness(10,4,0,12)};
  var label=FolderText(CategoryText("标签","Tags"),14,UiTheme.Text);label.FontWeight=FontWeights.SemiBold;headingText.Children.Add(label);
  folderSubtitle=FolderText("",10,Muted);folderSubtitle.Margin=new Thickness(0,6,0,0);headingText.Children.Add(folderSubtitle);
  layout.Children.Add(headingText);
  folderEditor=BuildFolderEditor();Grid.SetRow(folderEditor,1);layout.Children.Add(folderEditor);
  var pinned=new StackPanel{Margin=new Thickness(0,0,0,16)};
  folderHomeButton=FolderRow(null,"",lib.Items.Count,false,RailAction.Photos);pinned.Children.Add(folderHomeButton);
  var unclassified=FolderRow("","",0,false,RailAction.Folders);unclassified.Name="UnclassifiedFolder";pinned.Children.Add(unclassified);Grid.SetRow(pinned,2);layout.Children.Add(pinned);
  var section=new Grid{Margin=new Thickness(2,0,0,8)};section.ColumnDefinitions.Add(new ColumnDefinition());section.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(28)});
  folderSectionTitle=FolderText("",10,Muted);folderSectionTitle.VerticalAlignment=VerticalAlignment.Center;section.Children.Add(folderSectionTitle);
  categoryToggle=new DisclosureButton(()=>{foldersExpanded=!foldersExpanded;UpdateFolderExpansion();});Grid.SetColumn(categoryToggle,1);section.Children.Add(categoryToggle);Grid.SetRow(section,3);layout.Children.Add(section);
  categoryRows=new StackPanel();var scroll=new ScrollViewer{Content=categoryRows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,3,0)};
  folderTree=new Border{Child=scroll,BorderThickness=new Thickness(0)};Grid.SetRow(folderTree,4);layout.Children.Add(folderTree);
  folderFooter=FolderText("",9,Muted);folderFooter.TextWrapping=TextWrapping.Wrap;folderFooter.Margin=new Thickness(3,14,0,1);Grid.SetRow(folderFooter,5);layout.Children.Add(folderFooter);
  // Up/down moves focus without changing the current folder. Enter opens the focused row.
  layout.MouseRightButtonUp+=(s,e)=>{if(folderEditor.IsMouseOver)return;ShowFolderActions(null,layout,true);e.Handled=true;};
  layout.KeyDown+=(s,e)=>{if(e.OriginalSource is TextBox)return;if(e.Key==Key.Apps||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){ShowFolderActions(null,folderHomeButton);e.Handled=true;return;}if(e.Key!=Key.Down&&e.Key!=Key.Up)return;var focused=Keyboard.FocusedElement as Button;var buttons=new List<Button>{folderHomeButton,unclassified};if(foldersExpanded)buttons.AddRange(categoryRows.Children.OfType<Grid>().Select(g=>g.Children.OfType<Button>().FirstOrDefault()).Where(b=>b!=null));int index=buttons.IndexOf(focused);if(index<0)return;int next=Math.Max(0,Math.Min(buttons.Count-1,index+(e.Key==Key.Down?1:-1)));buttons[next].Focus();buttons[next].BringIntoView();e.Handled=true;};
  return layout;
 }
 Border BuildFolderEditor(){
  var content=new StackPanel();
  folderEditorTitle=FolderText("",11,UiTheme.Text);folderEditorTitle.FontWeight=FontWeights.SemiBold;content.Children.Add(folderEditorTitle);
  folderNameInput=new TextBox{MaxLength=32,FontSize=12,Padding=new Thickness(10,9,10,9),Margin=new Thickness(0,10,0,0)};
  AutomationProperties.SetName(folderNameInput,CategoryText("标签名称","Folder name"));content.Children.Add(folderNameInput);content.Children.Add(ColorChoices(out folderColor));
  folderEditorError=FolderText("",10,UiTheme.Brush("#F0AAAA"));folderEditorError.Margin=new Thickness(0,7,0,0);folderEditorError.Visibility=Visibility.Collapsed;content.Children.Add(folderEditorError);
  folderNameInput.TextChanged+=(s,e)=>{folderEditorError.Text="";folderEditorError.Visibility=Visibility.Collapsed;};
  var actions=new Grid{Margin=new Thickness(0,10,0,0)};actions.ColumnDefinitions.Add(new ColumnDefinition());actions.ColumnDefinitions.Add(new ColumnDefinition());
  folderSave=Button("",SaveFolderEditor,true);folderSave.Tag=null;folderSave.Padding=new Thickness(4,7,4,7);folderSave.Margin=new Thickness(0,0,4,0);actions.Children.Add(folderSave);
  folderCancel=Button("",()=>CancelFolderEdit(true),false);folderCancel.Tag=null;folderCancel.Padding=new Thickness(4,7,4,7);folderCancel.Margin=new Thickness(4,0,0,0);Grid.SetColumn(folderCancel,1);actions.Children.Add(folderCancel);content.Children.Add(actions);
  var border=new Border{Child=content,CornerRadius=new CornerRadius(12),Padding=new Thickness(13),Margin=new Thickness(0,0,0,14),Background=UiTheme.Brush("#142124"),BorderThickness=new Thickness(1),BorderBrush=UiTheme.Hairline,Visibility=Visibility.Collapsed};
  border.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){CancelFolderEdit(true);e.Handled=true;}else if(e.Key==Key.Enter&&e.OriginalSource==folderNameInput){SaveFolderEditor();e.Handled=true;}};
  return border;
 }
 Button FolderRow(string id,string name,int count,bool editable,RailAction glyph){
  var button=Button("",()=>SelectFolder(id),false);button.Tag=null;button.Height=40;button.Margin=new Thickness(0,1,0,1);button.Padding=new Thickness(9,0,9,0);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;button.BorderBrush=Brushes.Transparent;button.Background=Brushes.Transparent;
  var content=new Grid();content.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(30)});content.ColumnDefinitions.Add(new ColumnDefinition());content.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var icon=new RailGlyph{Kind=glyph,Width=16,Height=16,HorizontalAlignment=HorizontalAlignment.Left};icon.SetBinding(RailGlyph.InkProperty,new Binding("Foreground"){Source=button});if(editable)content.Children.Add(TagDot(lib.Categories.First(c=>c.Id==id).Color));else content.Children.Add(icon);
  var label=FolderText(name,12,UiTheme.Text);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;label.VerticalAlignment=VerticalAlignment.Center;label.SetBinding(TextBlock.ForegroundProperty,new Binding("Foreground"){Source=button});Grid.SetColumn(label,1);content.Children.Add(label);
  var total=new Border{CornerRadius=new CornerRadius(8),Background=UiTheme.Wash,MinWidth=24,Padding=new Thickness(5,2,5,2),Margin=new Thickness(6,0,0,0),VerticalAlignment=VerticalAlignment.Center,Child=FolderText(count.ToString(),10,UiTheme.Faint)};Grid.SetColumn(total,2);content.Children.Add(total);button.Content=content;
  folderRowButtons[id??"__all"]=button;StyleFolderRow(button,id,name,count);
  if(editable){
   button.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.F2){RenameCategory(id);e.Handled=true;}else if(e.Key==Key.Apps||(e.Key==Key.F10&&Keyboard.Modifiers==ModifierKeys.Shift)){ShowFolderActions(id,button);e.Handled=true;}};
   button.PreviewMouseRightButtonUp+=(s,e)=>{ShowFolderActions(id,button,true);e.Handled=true;};
  }
  return button;
 }
 void StyleFolderRow(Button button,string id,string name,int count){
  bool active=selectedCategoryId==id&&!favorites&&!recentOnly;
  button.Background=active?AccentTint(40):Brushes.Transparent;
  button.BorderBrush=active?AccentTint(90):Brushes.Transparent;
  button.Foreground=active?LabelAccent:UiTheme.Text;
  var grid=(Grid)button.Content;var label=(TextBlock)grid.Children[1];label.Text=name;label.FontWeight=active?FontWeights.SemiBold:FontWeights.Normal;
  ((TextBlock)((Border)grid.Children[2]).Child).Text=count.ToString();
  button.ToolTip=name+" · "+count+CategoryText(" 个回忆"," memories");AutomationProperties.SetName(button,name);AutomationProperties.SetHelpText(button,count+CategoryText(" 个回忆"," memories"));AutomationProperties.SetItemStatus(button,active?CategoryText("已选中","Selected"):"");
 }
 void SelectFolder(string id){if(id==null)LeaveTagPage();HideMusicChannel();libraryView=false;selectedCategoryId=id;favorites=false;recentOnly=false;Refresh();Button row;if(folderRowButtons.TryGetValue(id??"__all",out row)){row.Focus();folderTree.UpdateLayout();row.BringIntoView();}}
 void UpdateFolderExpansion(){folderTree.Visibility=foldersExpanded?Visibility.Visible:Visibility.Collapsed;((DisclosureButton)categoryToggle).SetExpanded(foldersExpanded);categoryToggle.ToolTip=foldersExpanded?CategoryText("收起我的标签","Collapse my folders"):CategoryText("展开我的标签","Expand my folders");AutomationProperties.SetName(categoryToggle,categoryToggle.ToolTip as string);}
 void RefreshCategoryNavigation(){
  if(categoryRows==null)return;if(selectedCategoryId!=null&&selectedCategoryId!=""&&!lib.HasCategory(selectedCategoryId))selectedCategoryId=null;
  folderSubtitle.Text=CategoryText("让每份收藏，各有归处","A home for every memory");
  folderSectionTitle.Text=CategoryText("我的标签","MY TAGS")+"   "+lib.Categories.Count;
  folderFooter.Text=CategoryText("右键新建 / 管理标签 · F2 重命名","Right-click to manage tags · F2 rename");
  var pool=lib.Items.Where(m=>InZone(m)&&MatchesType(m)).ToList();
  StyleFolderRow(folderHomeButton,null,CategoryText("所有回忆","All memories"),pool.Count);
  var unclassified=folderRowButtons[""];StyleFolderRow(unclassified,"",CategoryText("未分类","Uncategorized"),pool.Count(m=>!lib.HasCategory(m.CategoryId)));
  var scroll=(ScrollViewer)folderTree.Child;double offset=scroll.VerticalOffset;
  folderRowButtons.Clear();folderRowButtons["__all"]=folderHomeButton;folderRowButtons[""]=unclassified;categoryRows.Children.Clear();
  foreach(var category in lib.Categories)AddCategoryRow(category.Id,category.Name,pool.Count(m=>m.TagIds.Contains(category.Id)),true);
  if(lib.Categories.Count==0){
   var empty=new StackPanel{Margin=new Thickness(10,24,10,0)};
   empty.Children.Add(new RailGlyph{Kind=RailAction.Folders,Ink=Muted,Width=32,Height=32,HorizontalAlignment=HorizontalAlignment.Left,Opacity=.6,Margin=new Thickness(0,0,0,13)});
   var title=FolderText(CategoryText("给回忆分个家","Make room for your memories"),12,UiTheme.Text);title.FontWeight=FontWeights.SemiBold;empty.Children.Add(title);
   var hint=FolderText(CategoryText("在这里点击鼠标右键，\\n新建旅行、家人或作品标签。","Right-click here to create a folder.\\nTrips, family or creative work.").Replace("\\n","\n"),11,Muted);hint.Margin=new Thickness(0,7,0,0);hint.LineHeight=19;empty.Children.Add(hint);categoryRows.Children.Add(empty);
  }
  UpdateFolderExpansion();scroll.ScrollToVerticalOffset(offset);
  folderSave.Content=editingFolderId==null?CategoryText("创建","Create"):CategoryText("保存","Save");folderSave.ToolTip=CategoryText("保存名称 · Enter","Save name · Enter");folderCancel.Content=CategoryText("取消","Cancel");folderCancel.ToolTip=CategoryText("取消编辑 · Esc","Cancel editing · Esc");
  folderEditorTitle.Text=editingFolderId==null?CategoryText("新标签名称","New tag name"):CategoryText("重命名标签","Rename tag");
 }
 void AddCategoryRow(string id,string name,int count,bool editable){
  var row=new Grid{Tag=id,Margin=new Thickness(0,1,0,1)};
  var button=FolderRow(id,name,count,editable,RailAction.Folders);button.Margin=new Thickness(0);row.Children.Add(button);
  row.MouseRightButtonUp+=(s,e)=>{ShowFolderActions(id,row,true);e.Handled=true;};categoryRows.Children.Add(row);
 }
 UIElement BuildFolderActions(string id,Action dismiss){
  var menu=new StackPanel();
  var category=lib.Categories.FirstOrDefault(c=>c.Id==id);
  var heading=FolderText(category==null?CategoryText("标签管理","Manage folders"):category.Name,10,Muted);heading.TextWrapping=TextWrapping.NoWrap;heading.TextTrimming=TextTrimming.CharacterEllipsis;heading.Margin=new Thickness(9,6,9,9);menu.Children.Add(heading);
  var create=Button(CategoryText("新建标签","New tag"),()=>{dismiss();NewCategory();},false);create.Tag=null;create.HorizontalContentAlignment=HorizontalAlignment.Left;create.Margin=new Thickness(0,0,0,4);create.Padding=new Thickness(10,9,10,9);create.Background=Brushes.Transparent;create.BorderBrush=Brushes.Transparent;menu.Children.Add(create);
  if(category!=null){
  menu.Children.Add(new Border{Height=1,Margin=new Thickness(7,2,7,5),Background=UiTheme.Hairline});
  var rename=Button(CategoryText("重命名 / 修改颜色","Rename / color"),()=>{dismiss();RenameCategory(id);},false);rename.HorizontalContentAlignment=HorizontalAlignment.Left;rename.Margin=new Thickness(0,0,0,4);rename.Padding=new Thickness(10,9,10,9);rename.Background=Brushes.Transparent;rename.BorderBrush=Brushes.Transparent;menu.Children.Add(rename);
  menu.Children.Add(new Border{Height=1,Margin=new Thickness(7,2,7,5),Background=UiTheme.Hairline});
  var remove=Button(CategoryText("删除标签","Delete tag"),()=>{dismiss();DeleteCategory(id);},false);remove.Margin=new Thickness(0);remove.Padding=new Thickness(10,9,10,9);remove.HorizontalContentAlignment=HorizontalAlignment.Left;remove.Foreground=UiTheme.Brush("#F0AAAA");remove.Background=Brushes.Transparent;remove.BorderBrush=Brushes.Transparent;menu.Children.Add(remove);
  }
  var shell=new Border{Width=192,CornerRadius=new CornerRadius(12),Padding=new Thickness(6),BorderThickness=new Thickness(1),BorderBrush=UiTheme.Brush("#3E574C"),Background=UiTheme.Raised,Child=menu};shell.Effect=CardShadow();return shell;
 }
 Popup folderActionsPopup;
 void ShowFolderActions(string id,FrameworkElement anchor,bool atPointer=false){
  if(folderActionsPopup!=null)folderActionsPopup.IsOpen=false;
  var popup=new Popup{PlacementTarget=anchor,Placement=atPointer?PlacementMode.MousePoint:PlacementMode.Bottom,AllowsTransparency=true,StaysOpen=false,PopupAnimation=Interaction.Enabled?PopupAnimation.Fade:PopupAnimation.None};folderActionsPopup=popup;
  popup.Child=BuildFolderActions(id,()=>popup.IsOpen=false);popup.Opened+=(s,e)=>((StackPanel)((Border)popup.Child).Child).Children.OfType<Button>().First().Focus();
  popup.Child.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){popup.IsOpen=false;e.Handled=true;if(anchor.Focusable)anchor.Focus();else folderHomeButton.Focus();}else if(e.Key==Key.Up||e.Key==Key.Down){var buttons=((StackPanel)((Border)popup.Child).Child).Children.OfType<Button>().ToList();int current=buttons.IndexOf(Keyboard.FocusedElement as Button);buttons[(current+(e.Key==Key.Down?1:-1)+buttons.Count)%buttons.Count].Focus();e.Handled=true;}};popup.IsOpen=true;
 }
 void BeginFolderEdit(string id){
  var category=id==null?null:lib.Categories.FirstOrDefault(c=>c.Id==id);if(id!=null&&category==null)return;
  SetFolderDrawer(true);folderColor.Text=category==null?lib.NextColor:category.Color;editingFolderId=id;folderNameInput.Text=category==null?"":category.Name;
  folderEditorError.Text="";folderEditorError.Visibility=Visibility.Collapsed;folderEditor.Visibility=Visibility.Visible;
  folderEditorTitle.Text=id==null?CategoryText("新标签名称","New tag name"):CategoryText("重命名标签","Rename tag");
  folderSave.Content=id==null?CategoryText("创建","Create"):CategoryText("保存","Save");folderCancel.Content=CategoryText("取消","Cancel");
  folderNameInput.Focus();folderNameInput.SelectAll();
 }
 void CancelFolderEdit(bool focus){
  string previous=editingFolderId;folderEditor.Visibility=Visibility.Collapsed;editingFolderId=null;folderEditorError.Text="";folderNameInput.Text="";
  if(focus){Button row;if(previous!=null&&folderRowButtons.TryGetValue(previous,out row))row.Focus();else folderHomeButton.Focus();}
 }
 void SaveFolderEditor(){
  if(folderEditor.Visibility!=Visibility.Visible)return;
  string id=editingFolderId;bool create=id==null;
  try{if(create)id=lib.CreateCategory(folderNameInput.Text,folderColor.Text).Id;else lib.RenameCategory(id,folderNameInput.Text,folderColor.Text);}
  catch(Exception ex){folderEditorError.Text=ex is ArgumentException?ex.Message:CategoryText("未能保存，请检查文件夹权限后重试。","Could not save. Check folder permissions and retry.");folderEditorError.Visibility=Visibility.Visible;folderNameInput.Focus();return;}
  CancelFolderEdit(false);foldersExpanded=true;if(create){libraryView=false;selectedCategoryId=id;favorites=false;recentOnly=false;}Refresh();
  Button row;if(folderRowButtons.TryGetValue(id,out row)){row.Focus();row.BringIntoView();}
  status.Text=create?CategoryText("标签已创建，可直接导入照片或视频。","Folder created. Import photos or videos here."):CategoryText("标签名称已保存","Folder name saved");
 }
 void NewCategory(){BeginFolderEdit(null);}
 void RenameCategory(string id){BeginFolderEdit(id);}
 void CommitFolderDeletion(string id){lib.DeleteCategory(id);if(selectedCategoryId==id){selectedCategoryId="";favorites=false;}if(editingFolderId==id)CancelFolderEdit(false);}
 CategoryDialog BuildFolderDeleteDialog(string id){var category=lib.Categories.First(c=>c.Id==id);int count=lib.Items.Count(m=>m.TagIds.Contains(id));return new CategoryDialog(CategoryText("删除标签？","Delete tag?"),"“"+category.Name+CategoryText("”中的 ","” contains ")+count+CategoryText(" 个回忆将移除此标签，其他标签不变。\n照片和视频文件会保留。"," memories will lose this tag. Other tags stay intact.\nPhotos and videos will be kept."),id,null,value=>CommitFolderDeletion(id),true);}
 void DeleteCategory(string id){if(!lib.HasCategory(id))return;var dialog=BuildFolderDeleteDialog(id);dialog.Owner=this;if(dialog.ShowDialog()==true){Refresh();status.Text=CategoryText("标签已删除，照片和视频已保留","Folder deleted. Photos and videos kept.");}}
}
}
