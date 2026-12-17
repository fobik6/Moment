using System.Windows;
using System.Windows.Markup;
namespace Moment {
public partial class MainWindow {
 static void SetMenuBrush(ResourceDictionary styles,string name,string light,string dark){
  string key="Moment.Menu."+name;
  var brush=new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(UiTheme.IsLight?light:dark));
  brush.Freeze();
  styles[key]=brush;
  if(Application.Current!=null)Application.Current.Resources[key]=brush;
 }
 internal static object ParseInputMarkup(ResourceDictionary resources,string source){
  string markup=System.Text.RegularExpressions.Regex.Replace(source,@"#[0-9A-Fa-f]{8}\b|#[0-9A-Fa-f]{6}\b",match=>{
   string key="Moment.Input."+match.Value.Substring(1);
   resources[key]=match.Value;
   return "{DynamicResource "+key+"}";
  });
  return XamlReader.Parse(markup);
 }
 public static void ModernInputs(Window window){
  var styles=window.Resources["Moment.InputStyles"] as ResourceDictionary;
  if(styles!=null){UpdateInputPalette(window,styles);return;}
  var palette=new ResourceDictionary();
  styles=(ResourceDictionary)ParseInputMarkup(palette,@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='ScrollViewer'><Setter Property='FocusVisualStyle' Value='{x:Null}'/></Style>
<Style TargetType='TextBox'><Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='CaretBrush' Value='#F1F5F3'/><Setter Property='Background' Value='#142022'/><Setter Property='BorderBrush' Value='#374D45'/><Setter Property='BorderThickness' Value='1'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'><Border x:Name='frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ScrollViewer x:Name='PART_ContentHost'/></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#B0D9C5'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='PasswordBox'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='CaretBrush' Value='#F1F5F3'/><Setter Property='Background' Value='#142022'/><Setter Property='BorderBrush' Value='#374D45'/><Setter Property='BorderThickness' Value='1'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='PasswordBox'><Border x:Name='frame' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8' Padding='{TemplateBinding Padding}'><ScrollViewer x:Name='PART_ContentHost'/></Border><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='frame' Property='BorderBrush' Value='#007AFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBoxItem'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='Padding' Value='12,9'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border x:Name='item' Background='Transparent' CornerRadius='6' Padding='{TemplateBinding Padding}'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='item' Property='Background' Value='#2E4238'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='item' Property='Background' Value='#30473C'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBox'><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='Background' Value='#142022'/><Setter Property='BorderBrush' Value='#374D45'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid><Border x:Name='box' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1' CornerRadius='8'><Grid Margin='12,8'><ContentPresenter Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' VerticalAlignment='Center' Margin='0,0,22,0'/><Path Data='M 1,4 L 4.5,1 L 8,4 M 1,8.5 L 4.5,11.5 L 8,8.5' Stroke='#8E8E93' StrokeThickness='1.5' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' HorizontalAlignment='Right' VerticalAlignment='Center' Width='9' Height='13' Stretch='None'/></Grid></Border><ToggleButton Focusable='False' IsChecked='{Binding IsDropDownOpen, RelativeSource={RelativeSource TemplatedParent}, Mode=TwoWay}'><ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Background='Transparent'/></ControlTemplate></ToggleButton.Template></ToggleButton><Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False' PopupAnimation='Fade'><Border MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' Background='#1A292A' BorderBrush='#3E574C' BorderThickness='1' CornerRadius='10' Padding='5' Margin='0,4,0,0'><ScrollViewer MaxHeight='260'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid><ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#007AFF'/></Trigger><Trigger Property='IsDropDownOpen' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#007AFF'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ToolTip'><Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='FontSize' Value='12'/><Setter Property='FontWeight' Value='Medium'/><Setter Property='HasDropShadow' Value='False'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ToolTip'><Border Background='#F52C2C2E' BorderBrush='#3B5447' BorderThickness='1' CornerRadius='10' Padding='12,6' SnapsToDevicePixels='True'><ContentPresenter/></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ContextMenu'><Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='SnapsToDevicePixels' Value='True'/><Setter Property='HasDropShadow' Value='False'/><Setter Property='Foreground' Value='{DynamicResource Moment.Menu.Text}'/><Setter Property='FontSize' Value='13'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'><Border Margin='0' MinWidth='178' CornerRadius='12' Padding='6' Background='{DynamicResource Moment.Menu.Glass}' BorderBrush='{DynamicResource Moment.Menu.Border}' BorderThickness='1' SnapsToDevicePixels='True'><StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Cycle'/></Border></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='MenuItem'><Setter Property='Foreground' Value='{DynamicResource Moment.Menu.Text}'/><Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/><Setter Property='Padding' Value='12,8'/><Setter Property='FontSize' Value='13'/><Setter Property='Cursor' Value='Hand'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'><Border x:Name='bg' CornerRadius='9' Background='Transparent' Padding='{TemplateBinding Padding}' SnapsToDevicePixels='True'><Grid><ContentPresenter ContentSource='Header' RecognizesAccessKey='True' VerticalAlignment='Center'/><Popup x:Name='PART_Popup' Placement='Right' AllowsTransparency='True' IsOpen='{Binding IsSubmenuOpen, RelativeSource={RelativeSource TemplatedParent}}'><Border CornerRadius='12' Padding='6' MinWidth='160' Background='{DynamicResource Moment.Menu.Glass}' BorderBrush='{DynamicResource Moment.Menu.Border}' BorderThickness='1'><ScrollViewer MaxHeight='360' VerticalScrollBarVisibility='Auto'><StackPanel IsItemsHost='True'/></ScrollViewer></Border></Popup></Grid></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='bg' Property='Background' Value='{DynamicResource Moment.Menu.Hover}'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.38'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='Separator'><Setter Property='OverridesDefaultStyle' Value='True'/><Setter Property='Margin' Value='10,5'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Separator'><Border Height='1' Background='{DynamicResource Moment.Menu.Divider}' SnapsToDevicePixels='True'/></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='Slider'><Setter Property='IsMoveToPointEnabled' Value='True'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'><Grid Height='26' Background='Transparent'><Track x:Name='PART_Track' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' IsDirectionReversed='{TemplateBinding IsDirectionReversed}' Orientation='{TemplateBinding Orientation}' Value='{Binding Value,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'><Track.DecreaseRepeatButton><RepeatButton Command='{x:Static Slider.DecreaseLarge}' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='3' CornerRadius='2' Background='#8AB69B' VerticalAlignment='Center'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton><Track.Thumb><Thumb Width='16' Height='16'><Thumb.Template><ControlTemplate TargetType='Thumb'><Ellipse Fill='#FFFFFF' Stroke='#3A3A3C' StrokeThickness='1'/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb><Track.IncreaseRepeatButton><RepeatButton Command='{x:Static Slider.IncreaseLarge}' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Height='3' CornerRadius='2' Background='#354B43' VerticalAlignment='Center'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton></Track></Grid></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>");styles[typeof(System.Windows.Controls.CheckBox)]=SwitchStyle.Create(palette);AddScrollbars(styles,palette);
  styles["Moment.InputPalette"]=palette;
  UpdateInputPalette(window,styles);
  InstallInputStyles(window,styles);
 }
 static void UpdateInputPalette(Window window,ResourceDictionary styles){
  var palette=(ResourceDictionary)styles["Moment.InputPalette"];
  foreach(string key in palette.Keys){
   var color=(System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(UiTheme.ResolveHex((string)palette[key]));
   var existing=styles[key] as System.Windows.Media.SolidColorBrush;
   if(existing!=null&&existing.Color==color)continue;
   var brush=new System.Windows.Media.SolidColorBrush(color);
   brush.Freeze();styles[key]=brush;
   if(Application.Current!=null && window is MainWindow)Application.Current.Resources[key]=brush;
  }
  UpdateMenuPalette(styles);
 }
 static void UpdateMenuPalette(ResourceDictionary styles){
  SetMenuBrush(styles,"Text","#1C1C1E","#F5F5F7");
  SetMenuBrush(styles,"Glass","#FCFDFF","#24262E");
  SetMenuBrush(styles,"Border","#220F172A","#2EFFFFFF");
  SetMenuBrush(styles,"Hover","#16007AFF","#24FFFFFF");
  SetMenuBrush(styles,"Divider","#18000000","#28FFFFFF");
  SetMenuBrush(styles,"Danger","#FF3B30","#FF453A");
 }
 static void InstallInputStyles(Window window,ResourceDictionary styles){
  styles[System.Windows.Controls.MenuItem.SeparatorStyleKey]=styles[typeof(System.Windows.Controls.Separator)];
  window.Resources.MergedDictionaries.Add(styles);window.Resources["Moment.InputStyles"]=styles;
 // Tooltips and ContextMenus open in separate popups and need application-level style lookup.
 if(Application.Current!=null && window is MainWindow){
  Application.Current.Resources[typeof(System.Windows.Controls.ToolTip)]=styles[typeof(System.Windows.Controls.ToolTip)];
  Application.Current.Resources[typeof(System.Windows.Controls.ContextMenu)]=styles[typeof(System.Windows.Controls.ContextMenu)];
  Application.Current.Resources[typeof(System.Windows.Controls.MenuItem)]=styles[typeof(System.Windows.Controls.MenuItem)];
  Application.Current.Resources[System.Windows.Controls.MenuItem.SeparatorStyleKey]=styles[typeof(System.Windows.Controls.Separator)];
  Application.Current.Resources[typeof(System.Windows.Controls.Separator)]=styles[typeof(System.Windows.Controls.Separator)];
 }}
}
}


