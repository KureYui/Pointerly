using Microsoft.Win32;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Pointerly;

static partial class Windows
{
    const string Accessibility=@"Software\Microsoft\Accessibility";
    const string SchemesKey=MouseKey+@"\Schemes";
    static readonly int[] CursorIds=[32512,32651,32650,32514,32515,32513,32631,32648,32645,32644,32642,32643,32646,32516,32649,32671,32672];

    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern nint LoadImageW(nint module,string path,uint type,int cx,int cy,uint flags);
    [DllImport("user32.dll",SetLastError=true)]static extern bool SetSystemCursor(nint cursor,int id);
    [DllImport("user32.dll")]static extern bool DestroyCursor(nint cursor);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern nint SendMessageTimeoutW(nint h,uint msg,nint w,string l,uint flags,uint ms,out nint result);
    static Win32Exception Error(string step,int code)=>new(code,$"{step}（{code}）{new Win32Exception(code).Message}");
    static void Notify(string section)=>SendMessageTimeoutW(0xffff,0x1a,0,section,2,250,out _);

    static void Validate(string[] paths)
    {
        if(paths.Length!=17)throw new InvalidDataException("方案角色数量错误");
        foreach(string p in paths.Where(p=>p!=""))
        {
            if(!Local(p)||!File.Exists(p))throw new IOException("找不到本地指针文件 "+p);
            using var art=new CursorArt(p,32);
        }
    }

    internal static void ReloadCursors(Func<uint,int> reload,Action direct)
    {
        int error=reload(0);
        if(error is 6 or 0x578 or 0x57)
        {
            error=reload(2);
            if(error is 6 or 0x578 or 0x57){direct();return;}
        }
        if(error!=0)throw Error("刷新指针",error);
    }
    static void Refresh(Snapshot snapshot,int pixels)
    {
        ReloadCursors(flags=>{
            if(SystemParametersInfoW(0x57,0,0,flags))return 0;
            int code=Marshal.GetLastWin32Error();
            return code==0?6:code;
        },()=>ReplaceHandles(snapshot,pixels));
        Notify(MouseKey);
    }
    static void ReplaceHandles(Snapshot snapshot,int pixels)
    {
        // SetSystemCursor takes ownership of each non-shared cursor on success.
        var handles=new nint[17];
        try
        {
            for(int i=0;i<17;i++)
            {
                string path=snapshot.Paths[i];
                if(path=="")
                {
                    string fallback=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Cursors",
                        new[]{"aero_arrow.cur","aero_helpsel.cur","aero_working.ani","aero_busy.ani","cross_r.cur","beam_r.cur","aero_pen.cur","aero_unavail.cur","aero_ns.cur","aero_ew.cur","aero_nwse.cur","aero_nesw.cur","aero_move.cur","aero_up.cur","aero_link.cur","aero_pin.cur","aero_person.cur"}[i]);
                    path=fallback;
                }
                handles[i]=LoadImageW(0,path,2,pixels,pixels,0x10);
                if(handles[i]==0)throw Error("加载"+Roles.Titles[i],Marshal.GetLastWin32Error());
            }
            for(int i=0;i<17;i++)
            {
                if(!SetSystemCursor(handles[i],CursorIds[i]))throw Error("替换"+Roles.Titles[i],Marshal.GetLastWin32Error());
                handles[i]=0;
            }
        }
        finally {foreach(var h in handles)if(h!=0)DestroyCursor(h);}
    }
    public static int BasePixels(int level)=>16*(Math.Clamp(level,1,15)+1);
    static int GetSize()
    {
        using var key=Registry.CurrentUser.OpenSubKey(MouseKey);
        using var access=Registry.CurrentUser.OpenSubKey(Accessibility);
        return Math.Clamp(key?.GetValue("CursorBaseSize") is int px?px/16-1:access?.GetValue("CursorSize") as int? ??1,1,15);
    }
    // CursorBaseSize in the profile can differ from the desktop's live base size.
    const uint GetCursorBaseSize=0x2028, SetCursorBaseSize=0x2029;
    internal static unsafe int? LivePixels()
    {
        int px=0;
        return SystemParametersInfoW(GetCursorBaseSize,0,(nint)(&px),0) && px>0 ? px : null;
    }
    internal static bool NeedsResize(int oldLevel,int level,int? live)=>
        oldLevel!=level || (live.HasValue && live.Value!=BasePixels(level));

    internal static void ApplySize(int target,Func<int?> read,Action<int> apply,Action persist,Action restore)
    {
        int before=read()??throw new InvalidOperationException("Windows 无法读取当前指针大小，请使用系统鼠标指针设置");
        bool changed=false;
        try
        {
            apply(target);
            changed=true;
            persist();
            int? actual=read();
            if(actual!=target)
                throw new InvalidOperationException($"指针大小未生效，目标 {target} px，Windows 返回 {actual?.ToString()??"未知"} px");
        }
        catch(Exception initial)
        {
            if(!changed)throw;
            Exception? failed=null;
            try{if(read()!=before)apply(before);}
            catch(Exception e){failed=e;}
            try{restore();}
            catch(Exception e){failed??=e;}
            if(failed!=null)throw new IOException($"{initial.Message}。恢复失败 {failed.Message}",initial);
            throw;
        }
    }
    static void Resize(int level)
    {
        using var key=Registry.CurrentUser.OpenSubKey(MouseKey,true)??throw new UnauthorizedAccessException();
        using var access=Registry.CurrentUser.CreateSubKey(Accessibility);
        var prior=key.GetValue("CursorBaseSize");
        var previous=access.GetValue("CursorSize");
        var snapshot=Read();
        int original=LivePixels()??throw new InvalidOperationException("无法读取当前指针大小");
        void Store(object? px,object? size)
        {
            if(px==null)key.DeleteValue("CursorBaseSize",false);
            else key.SetValue("CursorBaseSize",px,RegistryValueKind.DWord);
            if(size==null)access.DeleteValue("CursorSize",false);
            else access.SetValue("CursorSize",size,RegistryValueKind.DWord);
            key.Flush();
            access.Flush();
            Notify(Accessibility);
        }
        int target=BasePixels(level);
        ApplySize(target,LivePixels,px=>Spi(SetCursorBaseSize,0,px,3),
            ()=>{Store(target,level);Refresh(snapshot,target);},
            ()=>{Store(prior,previous);Refresh(snapshot,original);});
    }
    internal static string AvailableName(string title,IEnumerable<string> names)
    {
        var reserved=names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string name=title;
        for(int i=2;reserved.Contains(name);i++)name=$"{title} ({i})";
        return name;
    }
    internal static string Registration(Theme theme)
    {
        if(theme.Source!=Origin.Library)throw new InvalidOperationException("只能安装本地导入方案");
        if(theme.Paths.Any(p=>p.Contains(',')))throw new IOException("Windows 方案路径中不能含逗号");
        Validate(theme.Paths);
        return string.Join(',',theme.Paths);
    }
    public static string Install(Theme theme)
    {
        string data=Registration(theme);
        var schemes=Schemes().ToList();
        if(schemes.Any(s=>s.Same(theme)))throw new InvalidOperationException("此方案已安装");
        using var key=Registry.CurrentUser.CreateSubKey(SchemesKey);
        string name=AvailableName(theme.Name,schemes.Select(s=>s.Name).Concat(key.GetValueNames()));
        key.SetValue(name,data,RegistryValueKind.String);
        key.Flush();
        Notify(MouseKey);
        return name;
    }
    internal static void CheckRemoval(Theme theme,Theme active)
    {
        if(theme.Source!=Origin.Installed || string.IsNullOrWhiteSpace(theme.Name))
            throw new InvalidOperationException("只能卸载用户安装的方案");
        if(theme.Same(active))throw new InvalidOperationException("请先切换到其他方案");
    }
    public static Theme? Uninstall(Theme theme,Library library)
    {
        CheckRemoval(theme,Read().AsTheme());
        Theme? saved=null;
        if(theme.Paths.All(p=>p=="" || Local(p) && File.Exists(p)))saved=library.Keep(theme);
        using var key=Registry.CurrentUser.OpenSubKey(SchemesKey,true)??throw new UnauthorizedAccessException();
        if(!Schemes().Any(t=>t.Source==Origin.Installed && t.Name==theme.Name && t.Same(theme)))
            throw new InvalidOperationException("方案已变化，请刷新列表");
        CheckRemoval(theme,Read().AsTheme());
        key.DeleteValue(theme.Name);
        key.Flush();
        Notify(MouseKey);
        return saved;
    }
}
