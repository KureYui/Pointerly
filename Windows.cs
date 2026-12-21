using Microsoft.Win32;
using System.Text.Json;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Pointerly;

sealed record Snapshot(string Name,string[] Paths,int Source)
{
    public Theme AsTheme()=>new(Name==""?"当前指针":Name,Paths,Origin.Current);
}

static partial class Windows
{
    const string MouseKey=@"Control Panel\Cursors";
    [DllImport("user32.dll",SetLastError=true)] static extern bool SystemParametersInfoW(uint action,uint param,nint ptr,uint flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern int GetDoubleClickTime();
    static void Spi(uint action,uint param,nint ptr,uint flags=3)
    {
        if(!SystemParametersInfoW(action,param,ptr,flags))throw Error($"Windows 设置 0x{action:X4}",Marshal.GetLastWin32Error());
    }
    public static Snapshot Read()
    {
        using var key=Registry.CurrentUser.OpenSubKey(MouseKey)!;
        return new(key.GetValue("") as string??"",Roles.Keys.Select(k=>key.GetValue(k) as string??"").ToArray(),key.GetValue("Scheme Source") as int? ??0);
    }
    public static IEnumerable<Theme> Schemes()
    {
        foreach(bool builtIn in new[]{false,true})
        {
            using var key=builtIn ? Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Control Panel\Cursors\Schemes")
                : Registry.CurrentUser.OpenSubKey(MouseKey+@"\Schemes");
            if(key==null)continue;
            foreach(string name in key.GetValueNames().OrderBy(n=>n))
            {
                if(key.GetValue(name) is not string data)continue;
                var parts=Environment.ExpandEnvironmentVariables(data).Split(',');
                var paths=Roles.Empty();
                for(int i=0;i<Math.Min(17,parts.Length);i++)
                {
                    string p=parts[i].Trim().Trim('"');
                    if(!p.StartsWith('@'))paths[i]=p;
                }
                if(paths[0]!="")yield return new(name,paths,builtIn?Origin.Windows:Origin.Installed);
            }
        }
    }
    public static bool Local(string p)=>Path.IsPathFullyQualified(p) && p.Length>3 && p[1]==':' &&
        (p.EndsWith(".ani",StringComparison.OrdinalIgnoreCase)||p.EndsWith(".cur",StringComparison.OrdinalIgnoreCase));

    public static void Apply(Theme? item,string backup)
    {
        Snapshot change=item==null ? JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(backup))!
            : new(item.Name,item.Paths,item.Source switch {Origin.Windows=>2,Origin.Installed=>1,_=>0});
        Validate(change.Paths);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
        Switch(Read(),change,backup,Write);
    }
    internal static void Switch(Snapshot old,Snapshot change,string backup,Action<Snapshot> write)
    {
        string tmp=backup+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllText(tmp,JsonSerializer.Serialize(old));
        try
        {
            write(change);
            File.Move(tmp,backup,true);
        }
        catch(Exception initial)
        {
            try{write(old);}
            catch(Exception recovery)
            {
                throw new IOException($"切换失败 {initial.Message}。回退失败 {recovery.Message}。备份保存在 {tmp}",initial);
            }
            File.Delete(tmp);
            throw;
        }
    }
    static void Write(Snapshot snapshot)
    {
        using(var key=Registry.CurrentUser.OpenSubKey(MouseKey,true)??throw new UnauthorizedAccessException())
        {
            for(int i=0;i<17;i++)key.SetValue(Roles.Keys[i],snapshot.Paths[i],RegistryValueKind.ExpandString);
            key.SetValue("",snapshot.Name,RegistryValueKind.String);
            key.SetValue("Scheme Source",snapshot.Source,RegistryValueKind.DWord);
            key.Flush();
        }
        Refresh(snapshot,LivePixels()??BasePixels(GetSize()));
    }

    public sealed record Settings(int Speed,int DoubleClick,int Lines,bool Swap,int Threshold1,int Threshold2,int Acceleration,int Trails,bool Locate,bool Hide,int Size);
    public static unsafe Settings Get()
    {
        int ReadInt(uint code){int result=0;Spi(code,0,(nint)(&result),0);return result;}
        int* accel=stackalloc int[3];
        Spi(3,0,(nint)accel,0);
        return new(ReadInt(0x70),GetDoubleClickTime(),ReadInt(104),GetSystemMetrics(23)!=0,accel[0],accel[1],accel[2],ReadInt(94),ReadInt(0x101c)!=0,ReadInt(0x1020)!=0,GetSize());
    }
    public static readonly Settings Defaults=new(10,500,3,false,6,10,1,0,false,true,1);
    public static Settings Current()
    {
        var s=Get();
        return LivePixels() is int px?s with {Size=Math.Clamp(px/16-1,1,15)}:s;
    }
    public static unsafe void Update(Settings from,Settings s,bool persist)
    {
        uint flags=persist?3u:0u;
        if(from.Speed!=s.Speed)Spi(0x71,0,s.Speed,flags);
        if(from.DoubleClick!=s.DoubleClick)Spi(32,(uint)s.DoubleClick,0,flags);
        if(from.Lines!=s.Lines)Spi(105,unchecked((uint)s.Lines),0,flags);
        if(from.Swap!=s.Swap)Spi(33,s.Swap?1u:0,0,flags);
        if(from.Acceleration!=s.Acceleration || from.Threshold1!=s.Threshold1 || from.Threshold2!=s.Threshold2)
        {
            int* a=stackalloc int[3]{s.Threshold1,s.Threshold2,s.Acceleration};
            Spi(4,0,(nint)a,flags);
        }
        if(from.Trails!=s.Trails)Spi(93,(uint)s.Trails,0,flags);
        if(from.Locate!=s.Locate)Spi(0x101d,0,s.Locate?1:0,flags);
        if(from.Hide!=s.Hide)Spi(0x1021,0,s.Hide?1:0,flags);
        if(from.Size!=s.Size)
        {
            if(persist)Resize(s.Size);
            else ApplySize(BasePixels(s.Size),LivePixels,px=>Spi(SetCursorBaseSize,0,px,0),()=>{},()=>{});
        }
    }
}
