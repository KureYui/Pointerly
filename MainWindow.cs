using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using static Pointerly.Ui;

namespace Pointerly;

sealed partial class MainWindow : Window
{
    readonly Library library;
    readonly Border page=new(){Background=B(White)};
    readonly StackPanel tabs=Row();
    readonly TextBlock status=T("",13,Muted);
    readonly StackPanel entries=new(){Spacing=2};
    readonly ScrollViewer scroll=new();
    readonly Border detail=new(){Background=B(White),Padding=new(25,20)};
    readonly Dictionary<string,Bitmap> thumbs=new(StringComparer.OrdinalIgnoreCase);
    readonly TextBox search=new(){Watermark="搜索方案",FontSize=14,CornerRadius=new(6),InnerLeftContent=Ui.Icon("Search",16,Muted)};
    Grid? libraryView;
    readonly StackPanel filters=Row();
    readonly Button cancel;
    List<Theme> list=[];
    Theme active=null!,selected=null!;
    CancellationTokenSource? scanning;
    int filter,role;
    bool settings;
    public MainWindow(string? test)
    {
        library=new(test??Library.Home);
        Title="Pointerly  ·  指针管理器 1.2";
        Icon=new WindowIcon(Avalonia.Platform.AssetLoader.Open(new Uri("avares://Pointerly/app.ico")));
        FontFamily=new FontFamily("Microsoft YaHei UI, Segoe UI");
        RequestedThemeVariant=Avalonia.Styling.ThemeVariant.Light;
        Width=1100; Height=765; MinWidth=920; MinHeight=650;
        WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=B(White);
        var logo=Row(Box(Ui.Icon("MousePointer2",23,White),Teal,6,8),T("Pointerly",21,Ink,true));
        var import=Command("Plus","导入皮肤",()=>{},true);
        var menu=new MenuFlyout();
        var folder=new MenuItem{Header="从文件夹导入",Icon=Ui.Icon("FolderInput")};
        folder.Click+=async(_,_)=>await Pick(true);
        var archive=new MenuItem{Header="从 ZIP、CUR、ANI 导入",Icon=Ui.Icon("FileArchive")};
        archive.Click+=async(_,_)=>await Pick(false);
        menu.Items.Add(folder);menu.Items.Add(archive);
        import.Flyout=menu;
        var refresh=Btn(Ui.Icon("RefreshCw"),()=>AfterSettings(()=>{Reload();if(settings)ShowSettings();}),"刷新系统配置");
        var top=Box(Layout("300,*,Auto","*",(0,0,logo),(1,0,tabs),(2,0,Row(refresh,import))));
        top.Padding=new Thickness(22,0);
        top.BorderThickness=new(0,0,0,1);top.BorderBrush=B(BorderColor);
        cancel=Btn(Ui.Icon("X",15),()=>scanning?.Cancel(),"停止导入");
        cancel.IsVisible=false;
        var bottom=Box(Layout("*,Auto","*",(0,0,status),(1,0,cancel)),"#F5F8F9");
        bottom.Padding=new Thickness(20,0);
        bottom.BorderThickness=new(0,1,0,0);bottom.BorderBrush=B(BorderColor);
        Content=Layout("*","69,*,36",(0,0,top),(0,1,page),(0,2,bottom));
        search.TextChanged+=(_,_)=>FilterList();
        scroll.Content=entries;
        scroll.HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled;
        DragDrop.SetAllowDrop(this,true);
        AddHandler(DragDrop.DragOverEvent,(_,e)=>e.DragEffects=e.DataTransfer.Contains(DataFormat.File)?DragDropEffects.Copy:DragDropEffects.None);
        AddHandler(DragDrop.DropEvent,async(_,e)=>await Import((e.DataTransfer.TryGetFiles()??[]).Select(x=>x.TryGetLocalPath()).OfType<string>().ToArray()));
        Closing+=(_,e)=>{
            if(scanning!=null){scanning.Cancel();e.Cancel=true;return;}
            if(finishSettings!=null){e.Cancel=true;AfterSettings(Close);}
        };
        Closed+=(_,_)=>{Stop();ClearThumbs();};
        timer.Tick+=(_,_)=>Advance();
        Reload();
        ShowLibrary();
        if(test!=null)
        {
            ShowInTaskbar=false;
            Opacity=0;
            Opened+=async(_,_)=>{
                await Task.Delay(700);
                Capture(test,"library");
                Choose(list.First(x=>x.Source==Origin.Library));
                await Task.Delay(450);
                Capture(test,"import");
                var saved=Windows.Current();
                var simulated=saved;
                var isolated=new SettingsSession(saved,()=>simulated,(_,next,_)=>simulated=next);
                ShowSettings(isolated);
                await Task.Delay(300);
                Capture(test,"settings");
                var sliders=page.GetVisualDescendants().OfType<Slider>().ToArray();
                var toggles=page.GetVisualDescendants().OfType<ToggleSwitch>().ToArray();
                var buttons=page.GetVisualDescendants().OfType<Button>().Where(b=>b.Name is "UndoSettings" or "ResetSettings").ToDictionary(b=>b.Name!);
                void Click(string name)=>buttons[name].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
                if(isolated.Pending || isolated.Saved!=saved)throw new Exception("opening changed settings");
                for(int i=1;i<=15;i++)sliders[0].Value=i;
                sliders[1].Value=16;
                await Task.Delay(270);
                if(isolated.Applied.Size!=15 || isolated.Applied.Speed!=16 || isolated.Saved!=saved)throw new Exception("live preview");
                await Task.Delay(360);
                if(isolated.Pending || isolated.Saved.Speed!=16)throw new Exception("idle save");
                toggles[1].IsChecked=!saved.Swap;
                await Task.Delay(200);
                if(isolated.Saved.Swap==saved.Swap)throw new Exception("switch");
                Click("ResetSettings");
                await Task.Delay(200);
                if(isolated.Saved!=Windows.Defaults)throw new Exception("defaults");
                Click("UndoSettings");
                await Task.Delay(200);
                if(isolated.Saved!=saved)throw new Exception("undo");
                sliders[1].Value=13;
                if(!await finishSettings!() || isolated.Saved.Speed!=13)throw new Exception("finish");
                finishSettings=null;
                File.WriteAllText(Path.Combine(test,"interaction.txt"),"Preview, idle save, toggle, reset, undo and final flush passed.");
                ShowLibrary();
                Choose(list.First(x=>x.Source==Origin.Windows && x.Name=="Windows Aero"));
                SelectRole(2);
                await Task.Delay(300);
                Capture(test,"builtin");
                foreach(var t in list.Where(x=>x.Source==Origin.Library))
                {
                    using var a=new CursorArt(t.Paths[0],144);
                    var hashes=new HashSet<uint>();
                    for(int frame=0;frame<a.Delays.Length;frame++)
                    {
                        using var bmp=a.Frame(frame);
                        using var memory=new MemoryStream();
                        bmp.Save(memory);
                        hashes.Add(BitConverter.ToUInt32(System.Security.Cryptography.SHA256.HashData(memory.ToArray())));
                    }
                    File.AppendAllText(Path.Combine(test,"animation.txt"),$"{t.Name} {hashes.Count} distinct frames\n");
                }
                Close();
            };
        }
    }
    void Capture(string dir,string name)
    {
        using var bmp=new RenderTargetBitmap(new PixelSize((int)Bounds.Width,(int)Bounds.Height));
        bmp.Render((Control)Content!);
        bmp.Save(Path.Combine(dir,name+".png"));
    }

    void Nav(bool general)
    {
        settings=general;
        tabs.Children.Clear();
        foreach(bool option in new[]{false,true})
        {
            string color=option==general?Teal:Muted;
            var btn=Btn(Row(Ui.Icon(option?"Mouse":"Palette",18,color),T(option?"鼠标设置":"指针皮肤",15,color,true)),()=>{
                if(option!=settings)AfterSettings(option?ShowSettings:ShowLibrary);
            });
            if(option==general)btn.Background=B(Soft);
            tabs.Children.Add(btn);
        }
    }
    void ShowLibrary()
    {
        Nav(false);
        if(libraryView!=null){page.Child=libraryView;Choose(selected);Status();return;}
        var head=Col(13,T("皮肤库",19,Ink,true),search,filters);
        head.Margin=new(10,19,10,13);
        var left=Box(Layout("*","Auto,*",(0,0,head),(0,1,scroll)),"#F6F8F9");
        left.Padding=new(10,0,10,8);
        left.BorderThickness=new(0,0,1,0);
        left.BorderBrush=B(BorderColor);
        page.Child=libraryView=Layout("313,*","*",(0,0,left),(1,0,detail));
        FilterList();
        Choose(selected);
        if(scanning==null)Status();
    }
    void Status()=>status.Text=$"当前方案   {active.Name}       ·       共 {list.Count} 套";
    void ClearThumbs(){foreach(var image in thumbs.Values)image.Dispose();thumbs.Clear();}
    void Reload(string? preferred=null)
    {
        ClearThumbs();
        active=Windows.Read().AsTheme();
        list=library.Read().OrderBy(x=>x.Name).Concat(Windows.Schemes()).ToList();
        if(!list.Any(x=>x.Same(active)))list.Insert(0,active);
        selected=list.FirstOrDefault(x=>preferred!=null && x.Id==preferred)??list.First(x=>x.Same(active));
        filter=0;search.Text="";
        if(libraryView!=null){FilterList();if(!settings)Choose(selected);}
        Status();
    }
    void FilterList()
    {
        filters.Spacing=1;
        filters.Children.Clear();
        string[] labels=["全部","导入","已安装","系统"];
        for(int i=0;i<4;i++)
        {
            int idx=i;
            var b=Btn(T(labels[i],13,i==filter?Teal:Muted,true),()=>{filter=idx;FilterList();});
            b.Padding=new(12,5);
            if(filter==i)b.Background=B("#D9ECE9");
            filters.Children.Add(b);
        }
        entries.Children.Clear();
        foreach(var group in list.Where(t=>(filter==0||filter==1 && t.Source==Origin.Library||filter==2 && t.Source==Origin.Installed||filter==3 && t.Source==Origin.Windows)
            && t.Name.Contains(search.Text?.Trim()??"",StringComparison.OrdinalIgnoreCase)).GroupBy(t=>t.Label))
        {
            var label=T($"{group.Key}    {group.Count()}",12,Muted,true);
            label.Margin=new(11,13,0,6);
            entries.Children.Add(label);
            foreach(var t in group)
            {
                var name=T(t.Name,14,Ink,true);
                var desc=T(t.Same(active)?"使用中":t.Kind,12,t.Same(active)?Teal:Muted);
                var body=Layout("48,*,22","*",(0,0,Thumbnail(t.Paths[0],38)),(1,0,Col(2,name,desc)),(2,0,t.Same(active)?Ui.Icon("CircleCheck",17,Teal):new Border()));
                var button=Btn(body,()=>Choose(t),t.Name);
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                button.Tag=t;
                button.Padding=new(6,6);
                entries.Children.Add(button);
            }
        }
        if(entries.Children.Count==0)entries.Children.Add(Box(T("没有匹配的方案",14,Muted),"Transparent",16));
        Highlight();
        scroll.Offset=default;
    }
    void Highlight()
    {
        foreach(var b in entries.Children.OfType<Button>()) b.Background=B(ReferenceEquals(b.Tag,selected)?"#DCEFEB":"Transparent");
    }
    Control Thumbnail(string path,int size)
    {
        if(Windows.Local(path) && File.Exists(path))
        {
            try
            {
                if(!thumbs.TryGetValue(path,out var img))
                {
                    using var art=new CursorArt(path,64);
                    thumbs[path]=img=art.Frame(0);
                }
                return new Image{Source=img,Width=size,Height=size};
            }
            catch(Exception){}
        }
        return Ui.Icon("Minus",16,Muted);
    }
    async Task Pick(bool folder)
    {
        try
        {
            IEnumerable<IStorageItem> items=folder?
                await StorageProvider.OpenFolderPickerAsync(new(){AllowMultiple=true,Title="选择皮肤目录"}):
                await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=true,Title="选择指针或皮肤压缩包",FileTypeFilter=[new("指针和 ZIP 压缩包"){Patterns=["*.zip","*.cur","*.ani"]}]});
            await Import(items.Select(i=>i.TryGetLocalPath()).OfType<string>().ToArray());
        }
        catch(Exception e){status.Text=e.Message;}
    }
    async Task Import(string[] paths)
    {
        if(paths.Length==0 || scanning!=null)return;
        using var cts=scanning=new();
        cancel.IsVisible=true;
        var progress=new Progress<string>(s=>{if(scanning==cts)status.Text="正在扫描    "+s;});
        try
        {
            var result=await Task.Run(()=>library.Import(paths,progress,cts.Token));
            Reload(result.Added.FirstOrDefault()?.Id);
            if(settings)AfterSettings(ShowLibrary);
            status.Text=result.ToString();
            ToolTip.SetTip(status,result.Details);
        }
        catch(OperationCanceledException){Reload();status.Text="已停止扫描，已完成的导入已保留";}
        catch(Exception e){status.Text=e.Message;}
        finally{scanning=null;cancel.IsVisible=false;}
    }
    void Guard(Action action)
    {
        try{action();}
        catch(Exception e){status.Text="操作失败    "+e.Message;ToolTip.SetTip(status,e.Message);}
    }
    async Task<bool> Confirm(string title,string message,string ok)
    {
        var dialog=new Window{Title=title,Width=422,Height=214,CanResize=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,FontFamily=FontFamily};
        var body=T(message);body.TextWrapping=TextWrapping.Wrap;body.TextTrimming=TextTrimming.None;
        var actions=Row(Btn(T("取消"),()=>dialog.Close(false)),Btn(T(ok,14,White,true),()=>dialog.Close(true),"",true));
        actions.HorizontalAlignment=HorizontalAlignment.Right;
        dialog.Content=Box(Layout("*","Auto,*,Auto",(0,0,T(title,18,Ink,true)),(0,1,body),(0,2,actions)),White,20);
        return await dialog.ShowDialog<bool>(this);
    }
}
