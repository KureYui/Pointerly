using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Pointerly;

sealed class Library(string root)
{
    public static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Pointerly");
    string Store => Path.Combine(root,"Themes");
    public string Backup => Path.Combine(root,"previous.json");
    public Theme Keep(Theme item)
    {
        string id=item.Signature();
        var existing=Read().FirstOrDefault(t=>t.Id==id);
        if(existing!=null)return existing;
        Directory.CreateDirectory(Store);
        string temp=Directory.CreateDirectory(Path.Combine(root,"keep-"+Guid.NewGuid().ToString("N"))).FullName;
        try
        {
            for(int i=0;i<17;i++)
            {
                string path=item.Paths[i];
                if(path!="")File.Copy(path,Path.Combine(temp,Roles.Keys[i]+Path.GetExtension(path)));
            }
            File.WriteAllText(Path.Combine(temp,"name.txt"),item.Name);
            Directory.Move(temp,Path.Combine(Store,id));
            return Read().Single(t=>t.Id==id);
        }
        finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
    }
    static bool ValidId(string id) => Regex.IsMatch(id,@"\A[A-F0-9]{64}\z");
    public IEnumerable<Theme> Read()
    {
        if(!Directory.Exists(Store)) yield break;
        foreach(string dir in Directory.GetDirectories(Store))
        {
            string id=Path.GetFileName(dir);
            if(!ValidId(id)) continue;
            Theme item;
            try
            {
                string name=File.ReadAllText(Path.Combine(dir,"name.txt"));
                var paths=Roles.Keys.Select(k=> new[]{".ani",".cur"}.Select(e=>Path.Combine(dir,k+e)).FirstOrDefault(File.Exists)??"").ToArray();
                item=new(name,paths,Origin.Library,id);
            }
            catch(IOException){continue;}
            yield return item;
        }
    }

    public void Delete(Theme item,Theme current,IEnumerable<Theme>? installed=null)
    {
        if(item.Source!=Origin.Library || !ValidId(item.Id)) throw new InvalidOperationException("只可删除本地导入方案");
        string dir=Path.Combine(Store,item.Id);
        if((installed??Windows.Schemes()).Any(t=>t.Paths.Any(p=>p.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationException("请先卸载引用这些文件的方案");
        if(current.Paths.Any(p=>p.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("请先切换到其他方案");
        if(File.Exists(Backup) && JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(Backup))!.Paths
            .Any(p=>p.StartsWith(dir+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)))
            File.Delete(Backup);
        Directory.Delete(dir,true);
    }

    public sealed class Result
    {
        public List<Theme> Added=new();
        public int Skipped,Repeated,Errors,Cur,Ani,Other,Archives;
        public List<string> Problems=new();
        public override string ToString()=>$"新增 {Added.Count} 套  ·  重复 {Repeated} 套  ·  静态 CUR {Cur} 个  ·  动态 ANI {Ani} 个  ·  跳过 {Skipped} 项  ·  异常 {Errors} 项";
        public string Details=>$"扫描 ZIP {Archives} 个，非指针资源 {Other} 项，路径或容量限制 {Skipped-Other} 项\n"+string.Join('\n',Problems.Take(8));
        public void Error(string path,Exception error){Errors++;if(Problems.Count<8)Problems.Add($"{Path.GetFileName(path)}   {error.Message}");}
    }

    public Result Import(IEnumerable<string> sources,IProgress<string>? progress=null,CancellationToken token=default)
    {
        var report=new Result();
        Directory.CreateDirectory(Store);
        string stage=Directory.CreateDirectory(Path.Combine(root,"scan-"+Guid.NewGuid().ToString("N"))).FullName;
        long budget=4L<<30;
        int items=0;
        var groups=new Dictionary<string,Dictionary<string,string>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach(var source in sources) Walk(source,0);
            var used=new HashSet<string>();
            foreach(var (folder,files) in groups.SelectMany(g=>SplitVariants(g.Key,g.Value)))
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var roles=Roles.Empty();
                    string title=Path.GetFileName(folder);
                    if(title.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))title=Path.GetFileNameWithoutExtension(title);
                    foreach(var path in files.Where(f=>f.Key.EndsWith(".inf",StringComparison.OrdinalIgnoreCase)))
                        ReadInf(path.Value,files,roles,ref title);
                    foreach(var (filename,file) in files.OrderBy(f=>Path.GetExtension(f.Key).Equals(Path.GetExtension(roles[0]),StringComparison.OrdinalIgnoreCase)?0:1))
                    {
                        if(file.EndsWith(".inf")) continue;
                        int i=Roles.Match(filename);
                        if(i>=0 && roles[i]=="" && !roles.Contains(file)) roles[i]=file;
                    }
                    if(roles[0]=="")continue;
                    used.UnionWith(roles);
                    Save(title,roles);
                }
                catch(Exception ex) when(Recoverable(ex)){report.Error(folder,ex);}
            }
            foreach(var group in groups.Values)
            foreach(var (filename,file) in group)
            {
                token.ThrowIfCancellationRequested();
                if(file.EndsWith(".inf") || used.Contains(file))continue;
                var single=Roles.Empty();
                single[0]=file;
                try{Save(Path.GetFileNameWithoutExtension(filename),single);}
                catch(Exception ex) when(Recoverable(ex)){report.Error(filename,ex);}
            }
            return report;
        }
        finally { try{Directory.Delete(stage,true);}catch(IOException){} }

        void Save(string title,string[] roles)
        {
                    progress?.Report(title);
                    var candidate=new Theme(title,roles,Origin.Library);
                    string id=candidate.Signature();
                    string target=Path.Combine(Store,id);
                    if(Directory.Exists(target)){report.Repeated++;return;}
                    string temp=Directory.CreateDirectory(Path.Combine(stage,id)).FullName;
                    var saved=Roles.Empty();
                    for(int i=0;i<17;i++)
                    {
                        if(roles[i]=="") continue;
                        var name=Roles.Keys[i]+Path.GetExtension(roles[i]);
                        File.Copy(roles[i],Path.Combine(temp,name));
                        saved[i]=Path.Combine(target,name);
                    }
                    File.WriteAllText(Path.Combine(temp,"name.txt"),title);
                    Directory.Move(temp,target);
                    report.Added.Add(new(title,saved,Origin.Library,id));
        }

        void Walk(string path,int depth)
        {
            token.ThrowIfCancellationRequested();
            if(depth>48 || ++items>100000 || budget<=0){report.Skipped++;return;}
            try
            {
                if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 || Path.GetFullPath(path).Equals(Path.GetFullPath(root),StringComparison.OrdinalIgnoreCase)) return;
                if(Directory.Exists(path))
                {
                    foreach(var p in Directory.EnumerateFileSystemEntries(path))
                    {
                        if(items>100000 || budget<=0) break;
                        Walk(p,depth+1);
                    }
                }
                else Accept(path,new FileInfo(path).Length,()=>File.OpenRead(path),0);
            }
            catch(Exception e) when(Recoverable(e)){report.Error(path,e);}
        }

        void Accept(string key,long length,Func<Stream> open,int depth)
        {
            token.ThrowIfCancellationRequested();
            var ext=Path.GetExtension(key).ToLowerInvariant();
            if(ext is not (".zip" or ".ani" or ".cur" or ".inf")){report.Skipped++;report.Other++;return;}
            try
            {
                if(ext==".zip")
                {
                    report.Archives++;
                    if(depth>=4 || length>2147483648L){report.Skipped++;return;}
                    progress?.Report(Path.GetFileName(key));
                    using var input=open();
                    using var temp=depth==0 ? null : new FileStream(Path.Combine(stage,Guid.NewGuid().ToString()),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose);
                    if(temp!=null){Copy(input,temp,length);temp.Position=0;}
                    using var zip=new ZipArchive(temp??input,ZipArchiveMode.Read,false,Encoding.GetEncoding(936));
                    foreach(var entry in zip.Entries)
                    {
                        if(++items>100000 || budget<=0){report.Skipped++;break;}
                        string n=entry.FullName.Replace('/','\\');
                        if(n.EndsWith('\\'))continue;
                        if(n.Contains(':') || n.StartsWith('\\') || n.Split('\\').Any(x=>x==".." || x=="__MACOSX") || entry.Name.StartsWith("._")){report.Skipped++;continue;}
                        Accept(key+"\\"+n,entry.Length,entry.Open,depth+1);
                    }
                    return;
                }
                if(length<=0 || length>(ext==".inf"?524288:33554432)){report.Skipped++;return;}
                string file=Path.Combine(stage,Guid.NewGuid()+ext);
                using(var src=open())
                using(var dest=File.Create(file)) Copy(src,dest,length);
                if(ext!=".inf")
                {
                    using var test=new CursorArt(file,32);
                    if(ext==".cur")report.Cur++;else report.Ani++;
                }
                string dir=Path.GetDirectoryName(key)!;
                if(!groups.TryGetValue(dir,out var group))groups[dir]=group=new(StringComparer.OrdinalIgnoreCase);
                group.TryAdd(Path.GetFileName(key),file);
            }
            catch(Exception e) when(Recoverable(e)){report.Error(key,e);}
        }
        void Copy(Stream input,Stream output,long remaining)
        {
            if(budget<remaining)throw new InvalidDataException();
            byte[] buffer=new byte[65536];
            int n;
            while((n=input.Read(buffer))>0)
            {
                token.ThrowIfCancellationRequested();
                if((remaining-=n)<0) throw new InvalidDataException();
                budget-=n;
                output.Write(buffer,0,n);
            }
            if(remaining!=0)throw new EndOfStreamException();
        }
    }

    static IEnumerable<(string,Dictionary<string,string>)> SplitVariants(string folder,Dictionary<string,string> files)
    {
        var manifests=files.Where(kv=>kv.Value.EndsWith(".inf")).ToArray();
        if(manifests.Length>1)
        {
            foreach(var manifest in manifests)
                yield return (folder,files.Where(kv=>!kv.Value.EndsWith(".inf") || kv.Key==manifest.Key)
                    .ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.OrdinalIgnoreCase));
            yield break;
        }
        var arrows=files.Keys.Where(f=>!f.EndsWith(".inf",StringComparison.OrdinalIgnoreCase) && Roles.Match(f)==0).ToArray();
        if(manifests.Length==0 && arrows.Select(Path.GetExtension).Distinct(StringComparer.OrdinalIgnoreCase).Count()>1)
        {
            foreach(var subset in files.GroupBy(kv=>Path.GetExtension(kv.Key),StringComparer.OrdinalIgnoreCase))
                foreach(var group in SplitVariants(folder,subset.ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.OrdinalIgnoreCase)))
                    yield return group;
            yield break;
        }
        if(arrows.Length<2 || manifests.Length!=0){yield return (folder,files);yield break;}
        var unassigned=new HashSet<string>(files.Keys);
        foreach(string arrow in arrows.OrderByDescending(f=>f.Length))
        {
            string prefix=Regex.Replace(Path.GetFileNameWithoutExtension(arrow),@"(normal[ _-]?select|normal|pointer|arrow|default|正常选择|常规选择|正常|箭头)$","",RegexOptions.IgnoreCase);
            var matches=files.Where(kv=>unassigned.Contains(kv.Key) && kv.Key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)
                && (kv.Key==arrow || Roles.Match(kv.Key)!=0)).ToDictionary(kv=>kv.Key,kv=>kv.Value,StringComparer.OrdinalIgnoreCase);
            unassigned.ExceptWith(matches.Keys);
            string variant=prefix.Trim(' ','_','-','.');
            yield return (variant==""?folder:Path.Combine(folder,variant),matches);
        }
    }

    static bool Recoverable(Exception e)=>e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or ArgumentException or OverflowException;

    // INF content is metadata only. No shell commands, registry directives or external paths are executed.
    static void ReadInf(string path,Dictionary<string,string> files,string[] roles,ref string name)
    {
        string content;
        try{content=File.ReadAllText(path,new UTF8Encoding(false,true));}
        catch(DecoderFallbackException){content=File.ReadAllText(path,Encoding.GetEncoding(936));}
        var lines=content.Replace("\\\r\n","").Replace("\\\n","").Split('\n').Select(l=>l.Trim()).ToList();
        Dictionary<string,string> vars=new(StringComparer.OrdinalIgnoreCase);
        bool strings=false;
        foreach(string line in lines)
        {
            if(line.StartsWith('['))strings=line.Equals("[Strings]",StringComparison.OrdinalIgnoreCase);
            if(!strings || line.StartsWith(';'))continue;
            var kv=line.Split('=',2);
            if(kv.Length==2)vars[kv[0].Trim()]=kv[1].Split(';')[0].Trim().Trim('"');
        }
        foreach(string line in lines.Where(l=>l.StartsWith("HKCU",StringComparison.OrdinalIgnoreCase)))
        {
            string[] fields=line.Split(',').Select(f=>Regex.Replace(f.Trim().Trim('"'),"%([^%]+)%",m=>vars.GetValueOrDefault(m.Groups[1].Value,m.Value))).ToArray();
            if(fields.Length<5)continue;
            if(fields[1].Equals(@"Control Panel\Cursors\Schemes",StringComparison.OrdinalIgnoreCase))
            {
                if(fields[2].Length is >0 and <150)name=fields[2];
                for(int i=0;i<Math.Min(17,fields.Length-4);i++) Assign(i,fields[i+4]);
            }
            else if(fields[1].Equals(@"Control Panel\Cursors",StringComparison.OrdinalIgnoreCase))
                Assign(Array.FindIndex(Roles.Keys,k=>k.Equals(fields[2],StringComparison.OrdinalIgnoreCase)),fields[4]);
        }
        void Assign(int i,string value)
        {
            if(i>=0 && files.TryGetValue(Path.GetFileName(value.Trim().Trim('"')),out string? file) && !file.EndsWith(".inf"))roles[i]=file;
        }
    }
}
