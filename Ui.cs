using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using System.Text.Json;
using System.Globalization;
using Avalonia.Controls.Shapes;

namespace Pointerly;
static class Ui
{
    public const string Ink="#182B30",Muted="#617178",Teal="#00786E",BorderColor="#DFE6E7",Soft="#E1F4EF",White="#FFFFFF";
    public static IBrush B(string color)=>Brush.Parse(color);
    public static TextBlock T(string value,double size=14,string color=Ink,bool bold=false)=>new(){
        Text=value,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeight.SemiBold:FontWeight.Normal,
        VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    public static StackPanel Row(params Control[] children)=>Stack(Orientation.Horizontal,8,children);
    public static StackPanel Col(double gap,params Control[] children)=>Stack(Orientation.Vertical,gap,children);
    static StackPanel Stack(Orientation direction,double gap,Control[] children)
    {
        var panel=new StackPanel{Orientation=direction,Spacing=gap,VerticalAlignment=VerticalAlignment.Center};
        foreach(var c in children)panel.Children.Add(c);
        return panel;
    }
    public static Grid Layout(string cols,string rows,params (int x,int y,Control item)[] controls)
    {
        var grid=new Grid{ColumnDefinitions=new(cols),RowDefinitions=new(rows)};
        foreach(var (x,y,item) in controls){Grid.SetColumn(item,x);Grid.SetRow(item,y);grid.Children.Add(item);}
        return grid;
    }
    public static Border Box(Control child,string bg=White,double pad=0,double radius=0)=>new(){
        Child=child,Background=B(bg),Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius)};
    public static Button Btn(Control content,Action click,string tip="",bool primary=false,bool border=false)
    {
        var button=new Button{Content=content,Cursor=new Cursor(StandardCursorType.Hand),Padding=new Thickness(10,7),
            Background=B(primary?Teal:border?White:"Transparent"),BorderBrush=B(border?BorderColor:"Transparent"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(6),VerticalAlignment=VerticalAlignment.Center,
            VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Center};
        foreach(string state in new[]{":pointerover",":pressed"})
        {
            var style=new Style(s=>s.OfType<Button>().Class(state).Template().OfType<ContentPresenter>());
            style.Setters.Add(new Setter(ContentPresenter.BackgroundProperty,B(primary?"#005D56":"#E6EEEF")));
            style.Setters.Add(new Setter(ContentPresenter.BorderBrushProperty,B("Transparent")));
            button.Styles.Add(style);
        }
        if(tip!="")ToolTip.SetTip(button,tip);
        button.Click+=(_,_)=>click();
        return button;
    }
    public static Button Command(string icon,string text,Action click,bool main=false)=>Btn(Row(Icon(icon,17,main?White:Ink),T(text,14,main?White:Ink,true)),click,"",main,!main);
    static readonly JsonElement Icons=JsonSerializer.Deserialize<JsonElement>(typeof(Ui).Assembly.GetManifestResourceStream("Pointerly.icons.json")!);
    public static Control Icon(string key,double size=18,string color=Ink)
    {
        var canvas=new Canvas{Width=24,Height=24};
        foreach(var part in Icons.GetProperty(key).EnumerateArray())
        {
            var a=part[1];
            double V(string k)=>double.Parse(a.GetProperty(k).GetString()!,CultureInfo.InvariantCulture);
            Geometry g=part[0].GetString() switch {
                "rect"=>new RectangleGeometry(new Rect(V("x"),V("y"),V("width"),V("height")),V("rx"),V("rx")),
                "circle"=>new EllipseGeometry(new Rect(V("cx")-V("r"),V("cy")-V("r"),2*V("r"),2*V("r"))),
                "line"=>new LineGeometry(new(V("x1"),V("y1")),new(V("x2"),V("y2"))),
                _=>Geometry.Parse(a.GetProperty("d").GetString()!)};
            canvas.Children.Add(new Avalonia.Controls.Shapes.Path{Data=g,Stroke=B(color),StrokeThickness=2,StrokeLineCap=PenLineCap.Round,StrokeJoin=PenLineJoin.Round});
        }
        return new Viewbox{Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center};
    }
}
class DotField:Control
{
    public bool Dark;
    public override void Render(DrawingContext context)
    {
        var color=Ui.B(Dark?"#44545D":"#D1DCDD");
        for(int x=10;x<Bounds.Width;x+=18)for(int y=10;y<Bounds.Height;y+=18)
            context.DrawEllipse(color,null,new Point(x,y),1,1);
    }
}
