using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Layout;
using Avalonia.Threading;
using static Pointerly.Ui;

namespace Pointerly;
sealed partial class MainWindow
{
    readonly DispatcherTimer timer=new();
    readonly Dictionary<int,Bitmap> frames=[];
    CursorArt? art;
    Image preview=null!;
    TextBlock info=null!,caption=null!;
    Button play=null!;
    UniformGrid tiles=null!;
    int step;
    bool dark;
    int zoom=144;
    void Stop()
    {
        timer.Stop();
        art?.Dispose();art=null;
        if(preview!=null)preview.Source=null;
        foreach(var bmp in frames.Values)bmp.Dispose();
        frames.Clear();
    }
    void Advance()
    {
        if(art==null)return;
        try
        {
            if(!frames.TryGetValue(step,out var bmp))
            {
                if(frames.Count>=90)
                {
                    var oldest=frames.Keys.First(k=>frames[k]!=preview.Source);
                    frames[oldest].Dispose();frames.Remove(oldest);
                }
                frames[step]=bmp=art.Frame(step);
            }
            preview.Source=bmp;
            if(art.Delays.Length>1)
            {
                timer.Interval=TimeSpan.FromMilliseconds(art.Delays[step]);
                step=(step+1)%art.Delays.Length;
                timer.Start();
            }
        }
        catch(Exception e){Stop();info.Text=e.Message;}
    }
    void SelectRole(int i)
    {
        Stop();
        role=i;
        step=0;
        string file=selected.Paths[i];
        caption.Text=Roles.Titles[i];
        for(int j=0;j<tiles.Children.Count;j++)
        {
            var tile=(Button)tiles.Children[j];
            tile.Background=B(j==i?Soft:White);
            tile.BorderBrush=B(j==i?Teal:BorderColor);
        }
        play.IsVisible=false;
        if(file==""){info.Text="Windows 默认指针";return;}
        try
        {
            if(!Windows.Local(file))throw new IOException("仅预览本地指针");
            art=new CursorArt(file,zoom);
            play.IsVisible=art.Delays.Length>1;
            play.Content=Ui.Icon("Pause",16);
            ToolTip.SetTip(play,"暂停动画");
            info.Text=art.Delays.Length>1?$"ANI   ·   {art.Delays.Length} 帧":"CUR   ·   静态";
            Advance();
        }
        catch(Exception e){info.Text="无法预览";ToolTip.SetTip(info,e.Message);}
    }
    void Choose(Theme theme)
    {
        Stop();
        selected=theme;
        Highlight();
        bool current=theme.Same(active);
        var title=T(theme.Name,21,Ink,true);
        ToolTip.SetTip(title,theme.Name);
        var registration=list.FirstOrDefault(t=>t.Source==Origin.Installed && t.Same(theme));
        var meta=T($"{theme.Label}    ·    {theme.Kind}    ·    {theme.Count} 个指针文件",13,Muted);
        var apply=Command("Check",current?"使用中":"应用方案",async()=>{
            string missing=theme.Count<17?$" 其余 {17-theme.Count} 个角色将使用 Windows 默认指针。":"";
            if(await Confirm("应用指针方案",$"切换至 {theme.Name}？{missing}","应用"))
                Guard(()=>{Windows.Apply(registration??theme,library.Backup);Reload();});
        },true);
        apply.IsEnabled=!current;
        var delete=Btn(Ui.Icon("Trash2",18,"#AE4242"),async()=>{
            if(await Confirm("删除导入副本",$"确定删除 {theme.Name}？原始文件会保留。引用此副本的回退记录也会清除。","删除"))
                Guard(()=>{library.Delete(theme,Windows.Read().AsTheme());Reload();});
        },"删除导入副本");
        delete.IsVisible=theme.Source==Origin.Library;
        delete.IsEnabled=!current && registration==null;
        if(registration!=null)ToolTip.SetTip(delete,"卸载后可删除本地副本");
        bool remove=registration!=null;
        var manage=Command(remove?"Minus":"Plus",remove?"卸载":"安装",async()=>{
            if(remove)
            {
                var target=theme.Source==Origin.Installed?theme:registration!;
                if(await Confirm("卸载用户方案",$"从 Windows 方案列表移除 {target.Name}？原文件将保留，完整方案可从本地库重新安装。","卸载"))
                    Guard(()=>{
                        var kept=Windows.Uninstall(target,library);
                        Reload(kept?.Id);
                        status.Text=kept==null?"已移除登记，原方案缺少文件，无法备份":"已卸载，皮肤已保留在本地库";
                    });
            }
            else if(await Confirm("安装指针方案",$"将 {theme.Name} 添加到当前用户的 Windows 指针方案列表？","安装"))
                Guard(()=>{
                    var name=Windows.Install(theme);
                    Reload(theme.Id);
                    status.Text="已安装    "+name;
                });
        });
        manage.IsVisible=theme.Source is Origin.Library or Origin.Installed;
        manage.IsEnabled=!remove || !current;
        if(remove && current)ToolTip.SetTip(manage,"请先切换到其他方案");
        var undo=Btn(Ui.Icon("Undo2"),async()=>{
            if(await Confirm("撤销上次切换","恢复上次切换前的系统指针方案？","恢复"))
                Guard(()=>{Windows.Apply(null,library.Backup);Reload();});
        },"恢复上一套指针");
        undo.IsEnabled=File.Exists(library.Backup);
        var header=Layout("*,Auto","*",(0,0,Col(4,title,meta)),(1,0,Row(undo,delete,manage,apply)));
        var dots=new DotField{Dark=dark};
        preview=new Image{Width=zoom,Height=zoom,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        var surface=Box(new Grid{Children={dots,preview}},dark?"#23313C":"#EFF4F5",0,8);
        surface.ClipToBounds=true;
        var swatches=Row();
        foreach(bool value in new[]{false,true})
        {
            var square=new Border{Width=18,Height=18,CornerRadius=new(4),BorderThickness=new(1),BorderBrush=B("#ADBCBF"),Background=B(value?"#23313C":White)};
            var swatch=Btn(square,()=>{
                dark=dots.Dark=value;
                dots.InvalidateVisual();
                surface.Background=B(value?"#23313C":"#EFF4F5");
            },value?"深色背景":"浅色背景");
            swatch.Padding=new(3);
            swatches.Children.Add(swatch);
        }
        swatches.Spacing=1;
        play=Btn(Ui.Icon("Pause"),()=>{
            if(timer.IsEnabled)timer.Stop();else timer.Start();
            play!.Content=Ui.Icon(timer.IsEnabled?"Pause":"Play",16);
            ToolTip.SetTip(play,timer.IsEnabled?"暂停动画":"播放动画");
        });
        var size=T(zoom+" px",13,Muted);
        void Zoom(int delta){zoom=Math.Clamp(zoom+delta,48,192);preview.Width=preview.Height=zoom;size.Text=zoom+" px";SelectRole(role);}
        var tools=Row(swatches,Btn(Ui.Icon("Minus",15),()=>Zoom(-24),"缩小"),size,Btn(Ui.Icon("Plus",15),()=>Zoom(24),"放大"),play);
        tools.Spacing=3;
        caption=T("",14,Ink,true);info=T("",13,Muted);
        var bar=Layout("*,Auto","*",(0,0,Row(caption,info)),(1,0,tools));
        tiles=new UniformGrid{Columns=6,Rows=3};
        for(int i=0;i<17;i++)
        {
            int index=i;
            var file=theme.Paths[i];
            var cell=Col(5,Thumbnail(file,38),T(Roles.Titles[i],13,file==""?Muted:Ink));
            cell.HorizontalAlignment=HorizontalAlignment.Center;
            var b=Btn(cell,()=>SelectRole(index),file==""?"Windows 默认指针":file);
            b.HorizontalAlignment=HorizontalAlignment.Stretch;
            b.VerticalAlignment=VerticalAlignment.Stretch;
            b.Margin=new(4);b.Padding=new(1,5);
            tiles.Children.Add(b);
        }
        tiles.Margin=new Thickness(-4,0);
        detail.Child=Layout("*","54,16,*,48,36,260",(0,0,header),(0,2,surface),(0,3,bar),(0,4,T("指针角色",16,Ink,true)),(0,5,tiles));
        SelectRole(0);
    }
}
