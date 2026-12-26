using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Text.Json;
using System.IO;
using PulseLight.Core;
using ShowModel = PulseLight.Core.Show;
using System.Globalization;
namespace PulseLight;
static class Ui {
 public static SolidColorBrush B(string s)=>new((Color)ColorConverter.ConvertFromString(s));
 public static TextBlock T(string s,double size=14,string color="#E9EAF4",bool bold=false)=>new(){Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center};
 public static Border Card(UIElement child,string bg="#172436")=>new(){Background=B(bg),BorderBrush=B("#344259"),BorderThickness=new(1),CornerRadius=new(10),Padding=new(12),Child=child};
 public static Button Btn(string s,Action click,string color="#29384C"){var b=new Button{Content=s,Foreground=B("#F4F4FC"),Background=B(color),BorderThickness=new(0),HorizontalContentAlignment=HorizontalAlignment.Center,Padding=new(12,9,12,9),Margin=new(3),Cursor=Cursors.Hand};var border=new FrameworkElementFactory(typeof(Border));border.Name="Chrome";border.SetValue(Border.BorderBrushProperty,B("#00000000"));border.SetValue(Border.BorderThicknessProperty,new Thickness(1));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(7));border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty,new System.Windows.Data.Binding("HorizontalContentAlignment"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);presenter.SetBinding(FrameworkElement.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});border.AppendChild(presenter);var template=new ControlTemplate(typeof(Button)){VisualTree=border};
 var hover=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new Setter(Border.BorderBrushProperty,B("#A99AFB"),"Chrome"));template.Triggers.Add(hover);
 var pressed=new Trigger{Property=System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty,Value=true};pressed.Setters.Add(new Setter(UIElement.OpacityProperty,.75,"Chrome"));template.Triggers.Add(pressed);
 var focus=new Trigger{Property=UIElement.IsKeyboardFocusedProperty,Value=true};focus.Setters.Add(new Setter(Border.BorderBrushProperty,B("#7CDBB8"),"Chrome"));template.Triggers.Add(focus);
 var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new Setter(UIElement.OpacityProperty,.45,"Chrome"));template.Triggers.Add(disabled);b.Template=template;b.Click+=(_,_)=>click();return b;}
 public static TextBox Box(string s="")=>new(){Text=s,Background=B("#0C1120"),Foreground=B("#F5F5FF"),BorderBrush=B("#394058"),Padding=new(7),Margin=new(0,4,0,8)};
 public static void At(Grid g,UIElement e,int row,int col=0){Grid.SetRow(e,row);Grid.SetColumn(e,col);g.Children.Add(e);}
 public static StackPanel Stack(params UIElement[] es){var s=new StackPanel();foreach(var e in es)s.Children.Add(e);return s;}
}
