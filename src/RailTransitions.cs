using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Moment {
public partial class MainWindow {
 RailWaveEffect railWave;Button previousRailButton;
 DockPanel mainView;
 readonly Dictionary<Button,bool> railSelectionStates=new Dictionary<Button,bool>();
 void InstallRailWave(){railWave=new RailWaveEffect();System.Windows.Controls.Panel.SetZIndex(railWave,3);railHost.Children.Add(railWave);previousRailButton=allNav;Closed+=(s,e)=>CancelRailTransitions();}
 FrameworkElement RailGlyphOf(Button button){
  return button==null?null:button.Content as RailGlyph;
 }
 void ResetRailIconFlip(Button button){
  var glyph=RailGlyphOf(button);
  var scale=glyph==null?null:glyph.RenderTransform as ScaleTransform;
  if(scale==null)return;
  scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
  scale.ScaleX=1;
 }
 void AnimateRailNavigation(Button button){
  if(!Interaction.Enabled){previousRailButton=button;CancelRailTransitions();return;}
  previousRailButton=button;
  // Crisp horizontal flip animation on the navigation icon instead of the old wave ripple.
  var glyph=RailGlyphOf(button);
  if(glyph!=null){
   glyph.RenderTransformOrigin=new Point(0.5,0.5);
   var scale=glyph.RenderTransform as ScaleTransform;
   if(scale==null){scale=new ScaleTransform(1,1);glyph.RenderTransform=scale;}
   var flip=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
   flip.KeyFrames.Add(new EasingDoubleKeyFrame(1.0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
   flip.KeyFrames.Add(new EasingDoubleKeyFrame(0.0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(125))){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}});
   flip.KeyFrames.Add(new EasingDoubleKeyFrame(1.08,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(245))){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
   flip.KeyFrames.Add(new EasingDoubleKeyFrame(1.0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(310))));
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,flip);
  }
  if(mainView==null)return;
  mainView.BeginAnimation(OpacityProperty,new DoubleAnimation(.88,1,TimeSpan.FromMilliseconds(220)){FillBehavior=FillBehavior.Stop});
  var shift=mainView.RenderTransform as TranslateTransform;if(shift==null){shift=new TranslateTransform();mainView.RenderTransform=shift;}
  shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(4,0,TimeSpan.FromMilliseconds(240)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
 }
 void CancelRailTransitions(){
  if(railWave!=null)railWave.Stop();
  if(railButtons!=null)foreach(var pair in railButtons)ResetRailIconFlip(pair.Value);
  if(previousRailButton!=null)ResetRailIconFlip(previousRailButton);
  if(mainView!=null){mainView.BeginAnimation(OpacityProperty,null);mainView.Opacity=1;var shift=mainView.RenderTransform as TranslateTransform;if(shift!=null){shift.BeginAnimation(TranslateTransform.YProperty,null);shift.Y=0;}}
 }
 void SetRailBrush(Button button,DependencyProperty property,Color target,bool animate){
  var old=button.GetValue(property) as SolidColorBrush;
  if(Interaction.Enabled&&old!=null&&(Color)old.GetAnimationBaseValue(SolidColorBrush.ColorProperty)==target)return;
  Color from=old==null?target:old.Color;
  var brush=new SolidColorBrush(target);button.SetValue(property,brush);
  if(animate&&from!=target)brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(from,target,TimeSpan.FromMilliseconds(220)){FillBehavior=FillBehavior.Stop});
 }
 void SetRailSelection(Button button,bool active){
  bool previous;bool changed=railSelectionStates.TryGetValue(button,out previous)&&previous!=active;
  railSelectionStates[button]=active;var color=LabelAccent.Color;bool animate=Interaction.Enabled&&changed;
  // Accent pill with visible presence: tinted fill + stronger hairline ring.
  SetRailBrush(button,Control.BackgroundProperty,Color.FromArgb((byte)(active?44:0),color.R,color.G,color.B),animate);
  SetRailBrush(button,Control.BorderBrushProperty,Color.FromArgb((byte)(active?96:0),color.R,color.G,color.B),animate);
  SetRailBrush(button,Control.ForegroundProperty,active?color:Muted.Color,animate);
 }
}
}
