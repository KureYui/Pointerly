using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using static Pointerly.Ui;

namespace Pointerly;

sealed class MouseTest : Border
{
    readonly TextBlock click=T("等待点击",14,Ink,true),interval=T("未测量",14,Ink,true);
    readonly TextBlock wheel=T("0 行",14,Ink,true),size=T("",14,Ink,true);
    readonly Trail trail=new();
    readonly ClickTracker tracker=new();
    int threshold,lines,offset;
    public MouseTest()
    {
        BorderThickness=new(1,0,0,0);
        BorderBrush=B(BorderColor);
        Background=B("#F6F9F9");
        Padding=new(22,12,22,14);
        var clear=Btn(Icon("RefreshCw",16),Reset,"清空测试记录");
        var header=Layout("*,Auto","*",(0,0,T("鼠标测试",16,Teal,true)),(1,0,clear));
        var pad=Box(new Grid{Children={new DotField(),trail}},"#EAF1F2",0,8);
        pad.ClipToBounds=true;
        pad.Margin=new(0,8,0,12);
        pad.PointerMoved+=(_,e)=>trail.Add(e.GetPosition(pad));
        pad.PointerExited+=(_,_)=>trail.Break();
        pad.PointerPressed+=(_,e)=>{
            var point=e.GetCurrentPoint(pad);
            if(point.Properties.PointerUpdateKind!=PointerUpdateKind.LeftButtonPressed)
            {
                click.Text=point.Properties.IsMiddleButtonPressed?"中键":"副键";
                interval.Text="未测量";
                tracker.Reset();
                return;
            }
            var result=tracker.Press((long)e.Timestamp,point.Position,threshold);
            click.Text=result.Double?"双击":"单击";
            click.Foreground=B(result.Double?Teal:Ink);
            interval.Text=result.Ms==null?"未测量":$"{result.Ms} ms";
            e.Handled=true;
        };
        pad.PointerWheelChanged+=(_,e)=>{
            double delta=e.Delta.Y;
            if(delta==0)return;
            offset+=(int)Math.Round(delta*(lines<0?1:lines));
            wheel.Text=(delta>0?"向上  ":"向下  ")+$"{offset:+0;-0;0} "+(lines<0?"屏":"行");
            e.Handled=true;
        };
        Control Stat(string name,TextBlock data)
        {
            var row=Layout("*,Auto","*",(0,0,T(name,14,Muted)),(1,0,data));
            row.Height=38;
            return row;
        }
        var stats=Col(0,Stat("点击",click),Stat("两次点击间隔",interval),Stat("滚轮累计",wheel),Stat("指针基准尺寸",size));
        Child=Layout("*","36,*,Auto",(0,0,header),(0,1,pad),(0,2,stats));
    }
    void Reset()
    {
        tracker.Reset();
        trail.Clear();
        click.Text="等待点击";
        click.Foreground=B(Ink);
        interval.Text="未测量";
        offset=0;
        wheel.Text=lines<0?"0 屏":"0 行";
    }
    public void Configure(Windows.Settings s)
    {
        if((lines<0)!=(s.Lines<0)){offset=0;wheel.Text=s.Lines<0?"0 屏":"0 行";}
        threshold=s.DoubleClick;
        lines=s.Lines;
        size.Text=$"{Windows.BasePixels(s.Size)} px";
    }

    sealed class Trail:Control
    {
        readonly Queue<Point?> points=new();
        public void Add(Point p)
        {
            points.Enqueue(p);
            while(points.Count>120)points.Dequeue();
            InvalidateVisual();
        }
        public void Break(){if(points.Count>0)points.Enqueue(null);}
        public void Clear(){points.Clear();InvalidateVisual();}
        public override void Render(DrawingContext context)
        {
            if(points.Count==0)
            {
                var center=new Point(Bounds.Width/2,Bounds.Height/2);
                var pen=new Pen(B("#77ADA7"),1.5);
                context.DrawEllipse(null,pen,center,22,22);
                context.DrawEllipse(null,pen,center,12,12);
                context.DrawEllipse(B(Teal),null,center,4,4);
                return;
            }
            var stroke=new Pen(B(Teal),2.5);
            Point? previous=null;
            foreach(var p in points)
            {
                if(p!=null && previous!=null)context.DrawLine(stroke,previous.Value,p.Value);
                previous=p;
            }
            if(previous is Point last)context.DrawEllipse(B(Teal),null,last,4,4);
        }
    }
}

sealed class ClickTracker
{
    long? time;
    Point point;
    public void Reset()=>time=null;
    public (bool Double,long? Ms) Press(long now,Point position,int threshold)
    {
        long? gap=now-time;
        bool twice=gap is >=0 && gap<=threshold && Math.Abs(point.X-position.X)<=4 && Math.Abs(point.Y-position.Y)<=4;
        time=twice?null:now;
        point=position;
        return (twice,gap);
    }
}
