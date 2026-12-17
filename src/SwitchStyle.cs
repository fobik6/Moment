using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Moment {
internal static class SwitchStyle {
 static bool installed;
 internal static Style Create(ResourceDictionary palette){if(!installed){EventManager.RegisterClassHandler(typeof(CheckBox),System.Windows.Controls.Primitives.ButtonBase.ClickEvent,new RoutedEventHandler(Animate));installed=true;}return (Style)MainWindow.ParseInputMarkup(palette,@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='CheckBox'>
<Setter Property='Foreground' Value='#F1F5F3'/><Setter Property='Cursor' Value='Hand'/><Setter Property='MinHeight' Value='36'/><Setter Property='HorizontalContentAlignment' Value='Stretch'/><Setter Property='FocusVisualStyle' Value='{x:Null}'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'><Border x:Name='hitArea' Background='Transparent' CornerRadius='8' Padding='2'><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='60'/></Grid.ColumnDefinitions><ContentPresenter ContentSource='Content' VerticalAlignment='Center' Margin='0,0,10,0' RecognizesAccessKey='True'/><Border x:Name='focusRing' Grid.Column='1' Width='54' Height='34' CornerRadius='17' BorderThickness='1' BorderBrush='Transparent'><Border x:Name='track' Width='46' Height='26' CornerRadius='13' Background='#344640' BorderBrush='Transparent' BorderThickness='1'><Grid><Ellipse x:Name='knob' Width='20' Height='20' Fill='#FFFFFF' HorizontalAlignment='Left' Margin='2,0,0,0'><Ellipse.RenderTransform><TranslateTransform x:Name='knobMove'/></Ellipse.RenderTransform></Ellipse></Grid></Border></Border></Grid></Border><ControlTemplate.Triggers>
<Trigger Property='IsChecked' Value='True'><Setter TargetName='track' Property='Background' Value='#34C759'/><Setter TargetName='knob' Property='Margin' Value='22,0,0,0'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='track' Property='Opacity' Value='0.92'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='track' Property='Opacity' Value='0.8'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='focusRing' Property='BorderBrush' Value='#70709B87'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='hitArea' Property='Opacity' Value='0.38'/><Setter Property='Cursor' Value='Arrow'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>");}
 static void Animate(object sender,RoutedEventArgs args){var box=sender as CheckBox;if(box==null||!box.IsLoaded)return;var knob=box.Template.FindName("knob",box) as System.Windows.Shapes.Ellipse;var move=knob==null?null:knob.RenderTransform as TranslateTransform;if(move==null)return;move.BeginAnimation(TranslateTransform.XProperty,null);if(Interaction.Enabled)move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(box.IsChecked==true?-20:20,0,System.TimeSpan.FromMilliseconds(140)){FillBehavior=FillBehavior.Stop});}
}
}
