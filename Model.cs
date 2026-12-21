using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;

namespace Pointerly;

enum Origin { Windows, Installed, Library, Current }
sealed record Theme(string Name, string[] Paths, Origin Source, string Id = "")
{
    public string Label => Source switch { Origin.Windows => "系统内置", Origin.Installed => "用户安装", Origin.Library => "本地导入", _ => "当前配置" };
    public int Count => Paths.Count(s => s.Length > 0);
    public bool Animated => Paths.Any(p => p.EndsWith(".ani",StringComparison.OrdinalIgnoreCase));
    public string Kind => !Animated ? "静态" : Paths.Any(p=>p.EndsWith(".cur",StringComparison.OrdinalIgnoreCase))?"混合":"动态";
    public bool Same(Theme other) => Paths.SequenceEqual(other.Paths,StringComparer.OrdinalIgnoreCase);
    public string Signature()
    {
        var hashes = Paths.Select(p => {
            if (p == "") return "";
            using var file = File.OpenRead(p);
            if(file.Length > 33554432) throw new InvalidDataException("指针文件过大");
            return Convert.ToHexString(SHA256.HashData(file));
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(string.Join('|',hashes))));
    }
}

static class Roles
{
    public static readonly string[] Keys = "Arrow Help AppStarting Wait Crosshair IBeam NWPen No SizeNS SizeWE SizeNWSE SizeNESW SizeAll UpArrow Hand Pin Person".Split();
    public static readonly string[] Titles = "正常选择 帮助选择 后台运行 忙 精确选择 文本选择 手写 不可用 垂直调整 水平调整 对角调整一 对角调整二 移动 候选 链接选择 位置选择 人员选择".Split();
    static readonly string[] Extra = [
        "normal pointer default normalselect leftptr main cursor arrowdefault 主指针 普通 正常 箭头 常规选择 正常选择 普通选择",
        "helpsel helpselect 帮助", "working work background workinginbackground 后台工作 后台运行中 后台",
        "busy hourglass loading 等待 忙碌", "precision precise cross precisionselect 十字 精准选择",
        "text beam textselect 文本", "handwriting pen handwritingselect 笔",
        "unavailable unavail forbidden disabled notallowed 禁止",
        "vertical vertically vert ns sizenorthsouth verticalresize 上下调整 垂直调整大小 纵向调整",
        "horizontal horz ew horizontalresize 左右调整 水平调整大小 横向调整",
        "diagonal1 nwse dgn1 diagonalresize1 沿对角线调整大小1 对角线调整1 沿对角线调整大小一",
        "diagonal2 nesw dgn2 diagonalresize2 沿对角线调整大小2 对角线调整2 沿对角线调整大小二",
        "move all 移动选择","alternate alt up alternateselect 备用选择 候选选择",
        "link links linkselect 超链接 链接","location locationselect 定位选择","people personselect 人物选择"
    ];
    static readonly Dictionary<string,int> Names = Enumerable.Range(0,17)
        .SelectMany(i=> (Keys[i]+" "+Titles[i]+" "+Extra[i]).Split().Select(n=>(n,i)))
        .DistinctBy(x=>x.n,StringComparer.OrdinalIgnoreCase)
        .ToDictionary(x=>x.n,x=>x.i,StringComparer.OrdinalIgnoreCase);
    public static int Match(string name)
    {
        string stem = Path.GetFileNameWithoutExtension(name);
        string clean = Regex.Replace(stem,@"^[\d\.\s、_()-]+|[\s_\-\.（）()]+","");
        if(Names.TryGetValue(clean,out int role)) return role;
        var suffix = Names.Where(kv=>kv.Key.Length>=3 && clean.EndsWith(kv.Key,StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(kv=>kv.Key.Length).FirstOrDefault();
        return suffix.Key == null ? -1 : suffix.Value;
    }
    public static string[] Empty() => Enumerable.Repeat("",17).ToArray();
}
