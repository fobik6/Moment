using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Markup;
namespace Moment {
public partial class MainWindow {
 Border navigation,libraryPanel,topBar,bottomBar;Grid ambient;Button allNav,favoriteNav;Dictionary<string,Button> filters=new Dictionary<string,Button>();TextBlock visibleCount;
 public static SolidColorBrush LabelAccent=B(UiTheme.DefaultAccent);MediaMotif emptyImportMotif;
 static ControlTemplate roundedButton,quietButton;
 // Accent-tinted brush for selection pills & chips (recreated per call so it
 // always reflects the current user accent, including theme switches).
 public static SolidColorBrush AccentTint(byte alpha){return new SolidColorBrush(Color.FromArgb(alpha,Accent.Color.R,Accent.Color.G,Accent.Color.B));}
 // Soft elevation used on hover for gallery and library cards.
 internal static System.Windows.Media.Effects.Effect CardShadow(){if(GpuAdapter.Eco)return null;return UiTheme.IsLight?(System.Windows.Media.Effects.Effect)new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromArgb(46,0,0,0),BlurRadius=16,ShadowDepth=3,Direction=270}:(System.Windows.Media.Effects.Effect)new System.Windows.Media.Effects.DropShadowEffect{Color=Color.FromArgb(120,0,0,0),BlurRadius=20,ShadowDepth=5,Direction=270};}
 // Single commercial button template: the "wash" overlay gives hover/pressed
 // feedback without overwriting the button's own background, so accent pills,
 // ghost rows, scrims and swatches all keep their color while still reacting.
 public static ControlTemplate ButtonTemplate(){string template=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='surface' CornerRadius='12' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' SnapsToDevicePixels='True'><Grid><Border x:Name='wash' CornerRadius='11' Background='#18FFFFFF' Visibility='Collapsed' IsHitTestVisible='False'/><ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Grid></Border><ControlTemplate.Triggers>{FEEDBACK}<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#B0D9C5'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.38'/></Trigger></ControlTemplate.Triggers></ControlTemplate>";if(Interaction.Enabled){if(roundedButton==null)roundedButton=(ControlTemplate)UiTheme.ParseMarkup(template.Replace("{FEEDBACK}","<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='wash' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='wash' Property='Background' Value='#28FFFFFF'/></Trigger>"));return roundedButton;}if(quietButton==null)quietButton=(ControlTemplate)UiTheme.ParseMarkup(template.Replace("{FEEDBACK}",""));return quietButton;}
 public static Button ModernButton(string text,Action action,bool primary){var b=new Button{Content=Locale.Get(text),Tag=text,Template=ButtonTemplate(),Padding=new Thickness(13,7,13,7),Margin=new Thickness(0,2,8,2),Background=primary?Accent:Brushes.Transparent,BorderBrush=primary?Brushes.Transparent:UiTheme.Line,BorderThickness=new Thickness(1),Foreground=primary?AccentText():UiTheme.Text,Cursor=System.Windows.Input.Cursors.Hand,FontSize=12,HorizontalContentAlignment=HorizontalAlignment.Center,FocusVisualStyle=null};b.ToolTip=Locale.Get(text);b.Click+=(s,e)=>action();return b;}
 Border Glass(UIElement child,Thickness padding){return new Border{Child=child,CornerRadius=new CornerRadius(0),Padding=padding,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,BorderThickness=new Thickness(0)};}
 void BuildModernLayout(){Interaction.Install();ModernInputs(this);DesktopChrome.Install(this);root=new Grid{Background=Brushes.Transparent,Margin=new Thickness(0)};root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(RailWidth)});root.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(0)});root.ColumnDefinitions.Add(new ColumnDefinition());windowSurface=new Grid{ClipToBounds=true};Content=windowSurface;
  var frame=new DockPanel{Background=Brushes.Transparent};
  windowSurface.Children.Add(frame);
  StateChanged+=delegate {
   windowSurface.Margin=WindowState==WindowState.Maximized ? SystemParameters.WindowResizeBorderThickness : new Thickness(0);
   RefreshCaptionVisuals();
  };
  ambient=new Grid{IsHitTestVisible=false,Visibility=Visibility.Collapsed};windowSurface.Children.Insert(0,ambient);BuildRailNavigation();
  var main=new DockPanel{Margin=new Thickness(0)};mainView=main;Grid.SetColumn(main,2);root.Children.Add(main);

  // Commercial 64px top command bar. A two-column grid reserves the right
  // edge for the action cluster and hands the title group the remaining
  // star width, so the two groups keep a clear gap and never overlap at
  // any legal window width (including MinWidth with the folder drawer open).
  var headerRow=new Grid{VerticalAlignment=VerticalAlignment.Center};
  headerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
  headerRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var headerActions=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(24,0,0,0)};
  Grid.SetColumn(headerActions,1);

  // Unified macOS-style segmented filter control: dynamic glassmorphism track + floating active pill
  segTrackBorder=new Border{CornerRadius=new CornerRadius(11),Padding=new Thickness(3),Margin=new Thickness(0,0,12,0),Background=UiTheme.Sunken,BorderBrush=UiTheme.Hairline,BorderThickness=new Thickness(1)};
  var tabs=new StackPanel{Orientation=Orientation.Horizontal};
  foreach(string label in new[]{"全部","照片","文档","视频","音频"}){string f=label;var button=Button(f,()=>{HideMusicChannel();ClearSelection();filter=f;Refresh();},false);button.Padding=new Thickness(15,0,15,0);button.Height=26;button.Margin=new Thickness(0);button.FontSize=12;StyleGlassSegmentButton(button);filters[f]=button;tabs.Children.Add(button);}
  segTrackBorder.Child=tabs;


  libraryToggle=Button("",ToggleLibraryView,false);libraryToggle.Tag=null;libraryToggle.Height=30;libraryToggle.Padding=new Thickness(13,0,13,0);libraryToggle.Margin=new Thickness(0,0,8,0);StyleGlassActionButton(libraryToggle);UpdateLibraryToggle();headerActions.Children.Add(libraryToggle);
  sortButton=Button(SortOrderLabel(),CycleSortOrder,false);sortButton.Tag=null;sortButton.FontSize=12;sortButton.Height=30;sortButton.Padding=new Thickness(13,0,13,0);sortButton.Margin=new Thickness(0,0,12,0);
  themeToggleButton=BuildThemeToggleButton(CycleVisualMode);headerActions.Children.Add(themeToggleButton);
  var importBtn=Button("＋ 导入回忆",Choose,true);importBtn.Height=30;importBtn.Padding=new Thickness(14,0,14,0);importBtn.Margin=new Thickness(0);importBtn.FontWeight=FontWeights.SemiBold;StyleTactilePrimaryButton(importBtn);headerActions.Children.Add(importBtn);
  headerActions.Children.Add(BuildWindowCaptionButtons());
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(segTrackBorder,true);
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(libraryToggle,true);
  System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(themeToggleButton,true);
  headerRow.Children.Add(headerActions);

  // Title group: brand mark + zone switch + title + ellipsizing stats line
  var titleGroup=new Grid{VerticalAlignment=VerticalAlignment.Center};
  titleGroup.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  titleGroup.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
  var brandStrip=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,14,0)};
  brandStrip.Children.Add(BuildBrandBadge());

  brandStrip.Children.Add(new Border{Width=1,Height=20,Margin=new Thickness(14,0,0,0),Background=UiTheme.Hairline,VerticalAlignment=VerticalAlignment.Center});
  titleGroup.Children.Add(brandStrip);

  title=Text("所有回忆",20,UiTheme.Text);title.FontWeight=FontWeights.SemiBold;title.Margin=new Thickness(0);title.VerticalAlignment=VerticalAlignment.Center;title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;Grid.SetColumn(title,1);titleGroup.Children.Add(title);
  titleGroup.ColumnDefinitions.Add(new ColumnDefinition());
  Grid.SetColumn(termLabel,2);titleGroup.Children.Add(termLabel);
  headerRow.Children.Add(titleGroup);
  headerRow.SizeChanged+=(s,e)=>FitHeader(headerRow,headerActions);

  topBar=new Border{Height=58,Margin=new Thickness(0),Padding=new Thickness((RailWidth-BrandSize)/2,0,24,0),Child=headerRow};LiquidGlass.ApplyChrome(topBar,20,UiTheme.IsLight,true);
  DockPanel.SetDock(topBar,Dock.Top);frame.Children.Add(topBar);frame.Children.Add(root);

  // Commercial 30px bottom status bar
  var statusRow=new DockPanel{VerticalAlignment=VerticalAlignment.Center};
  visibleCount=Text("",11,Muted);visibleCount.VerticalAlignment=VerticalAlignment.Center;visibleCount.Margin=new Thickness(0);DockPanel.SetDock(visibleCount,Dock.Right);statusRow.Children.Add(visibleCount);
  SetupTrash(statusRow);
  status=Text("就绪 · 内容保存在本机",11,Muted);status.Margin=new Thickness(0);status.VerticalAlignment=VerticalAlignment.Center;statusRow.Children.Add(status);
  bottomBar=new Border{Height=30,Margin=new Thickness(0),Padding=new Thickness(24,0,24,0),Child=statusRow};LiquidGlass.ApplyChrome(bottomBar,14,UiTheme.IsLight,false);
  DockPanel.SetDock(bottomBar,Dock.Bottom);main.Children.Add(bottomBar);

  // Full-bleed gallery workspace
  var gallery=new DockPanel();
  var tools=new DockPanel{LastChildFill=false,Margin=new Thickness(0,0,0,12)};DockPanel.SetDock(tools,Dock.Top);DockPanel.SetDock(sortButton,Dock.Right);sortButton.Margin=new Thickness(0,14,24,0);tools.Children.Add(sortButton);BuildBrowseTools(tools);
  var analyze=Button("",MediaAnalysis,false);
  analyze.Tag=null;
  analyze.Width=34;analyze.Height=30;analyze.Padding=new Thickness(0);
  analyze.Margin=new Thickness(0,14,8,0);
  analyze.VerticalAlignment=sortButton.VerticalAlignment;
  var chart=new System.Windows.Shapes.Path{
   Data=Geometry.Parse("M 18,10 A 8,8 0 1 1 2,10 A 8,8 0 1 1 18,10 M 16,16 L 22,22 M 6.5,12.5 V 10 M 10,12.5 V 6 M 13.5,12.5 V 8"),
   StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
   Width=24,Height=24
  };
  chart.SetBinding(System.Windows.Shapes.Shape.StrokeProperty,new System.Windows.Data.Binding("Foreground"){Source=analyze});
  analyze.Content=new Viewbox{Width=18,Height=18,Child=chart};
  analyze.ToolTip=CategoryText("\u641c\u7d22\u4e0e\u5a92\u4f53\u5206\u6790","Search and media analysis");
  System.Windows.Automation.AutomationProperties.SetName(analyze,(string)analyze.ToolTip);
  DockPanel.SetDock(analyze,Dock.Right);tools.Children.Add(analyze);
  var recent=TrashShortcut();
  recent.Height=analyze.Height;recent.Margin=analyze.Margin;recent.VerticalAlignment=analyze.VerticalAlignment;
  recent.BorderThickness=analyze.BorderThickness;recent.BorderBrush=analyze.BorderBrush;
  DockPanel.SetDock(recent,Dock.Right);tools.Children.Add(recent);
  gallery.Children.Add(tools);
  var pullHandle=BuildDrawerPullHandle();
  pullHandle.Margin=new Thickness(0,0,4,0);
  DockPanel.SetDock(pullHandle,Dock.Left);
  gallery.Children.Add(pullHandle);
  DockPanel.SetDock(attributePanel,Dock.Left);gallery.Children.Add(attributePanel);
  DockPanel.SetDock(attributeHandle,Dock.Left);
  attributeHandle.Click+=(s,e)=>{attributesHidden=!attributesHidden;UpdateAttributeHandle();gallery.UpdateLayout();ResizeCards();};
  gallery.Children.Add(attributeHandle);
  boxHeader=new DockPanel{Margin=new Thickness(24,14,24,0)};DockPanel.SetDock(boxHeader,Dock.Top);gallery.Children.Add(boxHeader);
 
  var scroll=new ScrollViewer{Content=cards,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
  scroll.ScrollChanged+=(s,e)=>{if(Math.Abs(e.ViewportWidthChange)>.5||Math.Abs(e.ViewportHeightChange)>.5)ResizeCards();};
  libraryPanel=Glass(scroll,new Thickness(24,18,24,20));
  var batchPanel=BuildBatchActionBar();batchPanel.Margin=new Thickness(24,0,24,14);DockPanel.SetDock(batchPanel,Dock.Bottom);gallery.Children.Add(batchPanel);
  gallery.Children.Add(libraryPanel);
  main.Children.Add(BuildPhotoWorkspace(gallery));


  libraryPanel.SizeChanged+=(s,e)=>ResizeCards();
  DragOver+=(s,e)=>{if(ExternalMediaDrop.CanAccept(e.Data)){if(Interaction.Enabled){libraryPanel.BorderBrush=LabelAccent;libraryPanel.BorderThickness=new Thickness(2);}e.Effects=DragDropEffects.Copy;e.Handled=true;}else e.Effects=DragDropEffects.None;};
  DragLeave+=(s,e)=>{libraryPanel.BorderBrush=Brushes.Transparent;libraryPanel.BorderThickness=new Thickness(0);};
  PreviewDrop+=(s,e)=>{libraryPanel.BorderBrush=Brushes.Transparent;libraryPanel.BorderThickness=new Thickness(0);};
  PreviewKeyDown+=(s,e)=>HandleMainShortcuts(e);
  SizeChanged+=(s,e)=>ResizeCards();
  SetFolderDrawer(false);Refresh();ApplyAppearance();BuildSplash();
 }
 void FitHeader(Grid row,StackPanel actions){
  bool narrow=row.ActualWidth<620;
  foreach(Button tab in filters.Values)tab.Padding=new Thickness(narrow?6:15,0,narrow?6:15,0);
  actions.Margin=new Thickness(narrow?6:24,0,0,0);
 }
 void ResizeCards(){if(libraryView||TagOverview){ResizeLibraryCards();return;}var scroll=libraryPanel==null?null:libraryPanel.Child as ScrollViewer;double available=scroll!=null&&scroll.ViewportWidth>0?scroll.ViewportWidth:Math.Max(440,(root.ActualWidth>0?root.ActualWidth:Width)-root.ColumnDefinitions[0].Width.Value-48);int columns=Math.Max(1,(int)(available/234));foreach(FrameworkElement c in cards.Children)if(c is StackPanel)c.Width=Math.Max(1,available-2);else if(c is Border){if(((Border)c).Tag as string=="empty"){c.Width=Math.Max(250,available-2);((Border)c).MinHeight=Math.Max(320,scroll!=null&&scroll.ViewportHeight>0?scroll.ViewportHeight-2:400);}else c.Width=Math.Max(160,available/columns-16);}}
 void UpdateSelection(){if(allNav==null)return;UpdateRailSelection();UpdateMediaFilters();ResizeCards();}
 // Segmented control state: floating pill on the sunken track (macOS style).
 void Select(Button button,bool active){SelectGlassSegment(button,active);}
 UIElement EmptyState(){return BuildContextualEmptyState(ResolveEmptyStateSpec());}
}
}
