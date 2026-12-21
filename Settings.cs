using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using static Pointerly.Ui;
using State = Pointerly.Windows.Settings;

namespace Pointerly;
sealed partial class MainWindow
{
    Func<Task<bool>>? finishSettings;
    bool leaving;
    async void AfterSettings(Action next)
    {
        if(leaving)return;
        leaving=true;
        try
        {
            if(finishSettings!=null)
            {
                page.IsEnabled=false;
                await Task.Yield();
                if(!await finishSettings())return;
                finishSettings=null;
            }
            Guard(next);
        }
        catch(Exception e){status.Text=e.Message;}
        finally{page.IsEnabled=true;leaving=false;}
    }

    void ShowSettings()=>ShowSettings(null);
    void ShowSettings(SettingsSession? isolated)
    {
        var session=isolated??new SettingsSession(Windows.Current(),Windows.Current,Windows.Update);
        var initial=session.Original;
        Nav(true);
        Stop();
        var controls=Col(0);
        controls.VerticalAlignment=VerticalAlignment.Top;
        controls.Margin=new(28,5,28,18);
        var hint=T("自动保存",13,Teal,true);
        Action<State,bool>? request=null;
        Action<State>? reset=null;
        var undo=Btn(Ui.Icon("Undo2"),()=>reset?.Invoke(initial),"撤销本页修改",false,true);
        var defaults=Command("RefreshCw","恢复默认",()=>reset?.Invoke(Windows.Defaults));
        undo.Name="UndoSettings";
        defaults.Name="ResetSettings";
        ToolTip.SetTip(undo,"恢复进入本页时的设置");
        ToolTip.SetTip(defaults,"使用推荐初始值，可撤销");
        bool syncing=true;
        var bindings=new List<Action<State>>();
        var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(25)};
        Task? running=null;
        var lastLines=Math.Max(0,initial.Lines<0?3:initial.Lines);
        var lastLength=Math.Max(2,initial.Trails>1?initial.Trails:5);

        void Section(string text)
        {
            var title=T(text,16,Teal,true);
            title.Margin=new(0,13,0,4);
            controls.Children.Add(title);
        }
        void Item(string name,Control value)
        {
            var line=Box(Layout("*,Auto","*",(0,0,T(name,14)),(1,0,value)));
            line.BorderBrush=B(BorderColor);
            line.BorderThickness=new(0,0,0,1);
            line.MinHeight=43;
            controls.Children.Add(line);
        }
        Slider Range(string name,int min,int max,int step,string unit,Func<State,int> get,Func<State,int,State> set)
        {
            var label=T("",14,Teal,true);
            label.Width=68;
            label.TextAlignment=Avalonia.Media.TextAlignment.Right;
            var slider=new Slider{Minimum=min,Maximum=Math.Max(max,get(initial)),TickFrequency=step,
                SmallChange=step,LargeChange=step,IsSnapToTickEnabled=true,Width=220};
            bindings.Add(s=>{
                slider.Value=get(s);
                label.Text=get(s)+unit;
            });
            slider.ValueChanged+=(_,_)=>{
                if(syncing)return;
                int v=(int)Math.Round(slider.Value);
                label.Text=v+unit;
                request?.Invoke(set(session.Target,v),false);
            };
            Item(name,Row(slider,label));
            return slider;
        }
        void Switch(string name,Func<State,bool> get,Func<State,bool,State> set)
        {
            var toggle=new ToggleSwitch{OffContent="",OnContent="",MinWidth=0,Padding=new(0)};
            bindings.Add(s=>toggle.IsChecked=get(s));
            toggle.IsCheckedChanged+=(_,_)=>{
                if(!syncing)request?.Invoke(set(session.Target,toggle.IsChecked==true),true);
            };
            Item(name,toggle);
        }
        Section("移动与点击");
        Range("系统指针大小",1,15,1," 档",s=>s.Size,(s,v)=>s with{Size=v});
        Range("指针速度",1,20,1,"",s=>s.Speed,(s,v)=>s with{Speed=v});
        Range("双击间隔",Math.Min(100,initial.DoubleClick),1000,25," ms",s=>s.DoubleClick,(s,v)=>s with{DoubleClick=v});
        Switch("提高指针精确度",s=>s.Acceleration!=0,(s,on)=>s with{
            Threshold1=on?6:0,Threshold2=on?10:0,Acceleration=on?1:0});
        Switch("使用右键作为主按钮",s=>s.Swap,(s,on)=>s with{Swap=on});
        Section("滚轮");
        Switch("每次滚动一屏",s=>s.Lines==-1,(s,on)=>s with{Lines=on?-1:lastLines});
        var lines=Range("每次滚动行数",0,100,1," 行",s=>s.Lines<0?lastLines:s.Lines,
            (s,v)=>s with{Lines=lastLines=v});
        Section("指针可见性");
        Switch("按 Ctrl 键显示指针位置",s=>s.Locate,(s,on)=>s with{Locate=on});
        Switch("打字时隐藏指针",s=>s.Hide,(s,on)=>s with{Hide=on});
        Switch("显示指针轨迹",s=>s.Trails>1,(s,on)=>s with{Trails=on?lastLength:0});
        var length=Range("轨迹长度",2,7,1,"",s=>s.Trails>1?s.Trails:lastLength,(s,v)=>s with{Trails=lastLength=v});
        var test=new MouseTest();
        void UpdateView(bool sync=false)
        {
            var s=session.Target;
            if(sync)
            {
                syncing=true;
                if(s.Lines>=0)lastLines=s.Lines;
                if(s.Trails>1)lastLength=s.Trails;
                foreach(var bind in bindings)bind(s);
                syncing=false;
            }
            lines.IsEnabled=s.Lines>=0;
            length.IsEnabled=s.Trails>1;
            undo.IsEnabled=s!=initial;
            defaults.IsEnabled=s!=Windows.Defaults;
            test.Configure(session.Applied);
        }
        void Request(State next,bool immediate)
        {
            session.Request(next,immediate,Environment.TickCount64);
            UpdateView();
            hint.Text="调整中";
            hint.Foreground=B(Teal);
            tick.Start();
            Pump();
        }
        void Reset(State next)
        {
            Request(next,true);
            UpdateView(true);
        }
        void Report()
        {
            if(session.Error!=null)
            {
                hint.Text="调整失败";
                hint.Foreground=B("#A53B2B");
                status.Text=session.Error;
                ToolTip.SetTip(status,session.Error);
                UpdateView(true);
            }
            else
            {
                hint.Text=session.Pending?"调整中":"已自动保存";
                if(!session.Pending){Status();ToolTip.SetTip(status,null);}
                UpdateView();
            }
            if(!session.Pending)tick.Stop();
        }
        async void Pump()
        {
            if(running!=null || leaving)return;
            long now=Environment.TickCount64;
            if(!session.Pending){Report();return;}
            if(!session.Ready(now))return;
            running=session.Step(now);
            try{await running;Report();}
            finally{running=null;}
        }
        tick.Tick+=(_,_)=>Pump();
        finishSettings=async()=>{
            tick.Stop();
            bool pending=running!=null||session.Pending;
            if(running!=null)await running;
            if(session.Pending)await session.Step(Environment.TickCount64,true);
            if(pending && session.Error!=null){Report();return false;}
            return true;
        };
        UpdateView(true);
        request=Request;
        reset=Reset;
        hint.Width=90;
        hint.TextAlignment=Avalonia.Media.TextAlignment.Right;
        var actions=Row(hint,undo,defaults);
        var bar=Box(Layout("*,Auto","*",(0,0,T("鼠标设置",21,Ink,true)),(1,0,actions)));
        bar.Padding=new(28,0);
        bar.BorderBrush=B(BorderColor);
        bar.BorderThickness=new(0,0,0,1);
        var content=Layout("*,340","*",(0,0,new ScrollViewer{Content=controls,Background=B(White)}),(1,0,test));
        page.Child=Layout("*","64,*",(0,0,bar),(0,1,content));
        Status();
    }
}
