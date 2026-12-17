using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Moment {
public static class Interaction {
 public static bool Enabled=true;static bool installed;
 public static void Install(){if(installed)return;installed=true;EventManager.RegisterClassHandler(typeof(Control),Mouse.MouseEnterEvent,new MouseEventHandler(Hover));EventManager.RegisterClassHandler(typeof(Control),Mouse.MouseLeaveEvent,new MouseEventHandler(Leave));EventManager.RegisterClassHandler(typeof(Control),UIElement.PreviewMouseLeftButtonDownEvent,new MouseButtonEventHandler(Press));}
 static bool Input(Control c){return c is TextBox||c is ComboBox||c is Slider||c is CheckBox||c is ScrollBar;}
 static void Hover(object s,MouseEventArgs e){var c=s as Control;if(!Enabled||c==null||!Input(c))return;c.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.8,1,TimeSpan.FromMilliseconds(160)));if(c is TextBox||c is ComboBox)c.SetCurrentValue(Control.BorderBrushProperty,UiTheme.Brush("#B0D9C5"));}
 static void Leave(object s,MouseEventArgs e){var c=s as Control;if(c==null||!Input(c))return;c.BeginAnimation(UIElement.OpacityProperty,null);if(c is TextBox||c is ComboBox)c.SetCurrentValue(Control.BorderBrushProperty,UiTheme.Brush("#374D45"));}
 static void Press(object s,MouseButtonEventArgs e){var c=s as Control;if(!Enabled||c==null||!Input(c))return;c.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.7,1,TimeSpan.FromMilliseconds(180)));}
 public static void Reset(DependencyObject node){var motif=node as MediaMotif;if(motif!=null&&!Enabled)motif.ResetMotion();var control=node as Control;if(control!=null){control.BeginAnimation(UIElement.OpacityProperty,null);if(control is Button && !(control is MainWindow.SidebarHandle) && !(control is MusicChannel.MusicImportButton))((Button)control).Template=control is DisclosureButton?DisclosureButton.TemplateForFeedback():MainWindow.IsRailButton((Button)control)?MainWindow.RailButtonTemplate():MainWindow.ButtonTemplate();}var element=node as FrameworkElement;if(element!=null&&element.RenderTransform is ScaleTransform){var scale=(ScaleTransform)element.RenderTransform;scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);scale.ScaleX=scale.ScaleY=1;}for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Reset(VisualTreeHelper.GetChild(node,i));}
}
}
