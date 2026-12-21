namespace Pointerly;
static class Checks
{
    public static void Run(string[] sources)
    {
        var root=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"check-"+Guid.NewGuid().ToString("N"))).FullName;
        using var log=new StreamWriter(Path.Combine(root,"report.txt")){AutoFlush=true};
        try
        {
            log.WriteLine(Windows.Read().Name);
            log.WriteLine(Windows.Schemes().Count());
            log.WriteLine(Windows.Get());
            CheckSession().GetAwaiter().GetResult();
            log.WriteLine("Throttling, autosave, rollback, error recovery and double click checks passed");
            log.WriteLine($"Live cursor size {Windows.LivePixels()} px");
            if(!Windows.NeedsResize(1,1,144) || Windows.NeedsResize(1,1,32) || !Windows.NeedsResize(1,8,32))
                throw new Exception("size mismatch detection");
            int live=144,profile=32;
            Windows.ApplySize(32,()=>live,px=>live=px,()=>profile=32,()=>profile=144);
            if(live!=32 || profile!=32)throw new Exception("same-level repair");
            try
            {
                Windows.ApplySize(144,()=>live,px=>{},()=>profile=144,()=>profile=32);
                throw new Exception("false positive");
            }
            catch(InvalidOperationException){}
            if(live!=32 || profile!=32)throw new Exception("profile rollback");
            try
            {
                Windows.ApplySize(256,()=>live,px=>live=px,()=>throw new IOException("refresh"),()=>profile=32);
                throw new Exception("refresh failure ignored");
            }
            catch(IOException){}
            if(live!=32 || profile!=32)throw new Exception("session rollback");
            try
            {
                Windows.ApplySize(144,()=>live,px=>throw new UnauthorizedAccessException(),()=>profile=144,()=>profile=144);
                throw new Exception("access denied ignored");
            }
            catch(UnauthorizedAccessException){}
            if(live!=32 || profile!=32)throw new Exception("denied changed saved values");
            log.WriteLine("Size reconciliation, read-back, rollback and denied write passed");
            var lib=new Library(root);
            var result=lib.Import(sources);
            log.WriteLine(result);
            foreach(var theme in lib.Read())
            {
                using var a=new CursorArt(theme.Paths[0],128);
                log.WriteLine($"{theme.Name} {theme.Count} roles {a.Delays.Length} steps {a.Delays[0]} ms");
            }
            var old=Windows.Read();
            var modified=old with{Name="test"};
            Snapshot sim=old;
            Windows.Switch(old,modified,lib.Backup,s=>sim=s);
            if(sim!=modified)throw new Exception("switch");
            try{Windows.Switch(modified,old,lib.Backup,s=>{sim=s;if(s==old)throw new IOException();});}
            catch(IOException){}
            if(sim!=modified)throw new Exception("rollback");
            log.WriteLine("Switch and rollback passed");
            var fixture=Path.Combine(root,"fixtures");
            Directory.CreateDirectory(fixture);
            var source=Windows.Schemes().First(x=>x.Name=="Windows Aero").Paths[0];
            var zip=Path.Combine(fixture,"外层.zip");
            using(var archive=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Create))
            {
                using(var invalid=archive.CreateEntry("坏文件/Normal.ani").Open())invalid.Write([1,2,3]);
                using(var unrelated=archive.CreateEntry("表情包/image.png").Open())unrelated.Write([1,2,3]);
                using(var outside=archive.CreateEntry("../Normal.cur").Open())outside.Write(File.ReadAllBytes(source));
                using var entry=archive.CreateEntry("内层.zip").Open();
                using var nested=new System.IO.Compression.ZipArchive(entry,System.IO.Compression.ZipArchiveMode.Create);
                using var inner=nested.CreateEntry("测试/正常选择.cur").Open();
                inner.Write(File.ReadAllBytes(source));
            }
            File.WriteAllText(Path.Combine(fixture,"broken.zip"),"invalid");
            var scratch=new Library(Path.Combine(root,"sandbox"));
            var first=scratch.Import([fixture]);
            log.WriteLine(first);
            if(first.Added.Count!=1 || first.Errors!=2 || first.Skipped<2 || first.Added.Single().Count!=1)
                throw new Exception("invalid input handling");
            var single=first.Added.Single();
            if(scratch.Import([zip]).Repeated!=1)throw new Exception("duplicate");
            try{scratch.Delete(single,single);throw new Exception("active deletion");}
            catch(InvalidOperationException){}
            try{scratch.Delete(Windows.Schemes().First(),old.AsTheme());throw new Exception("external deletion");}
            catch(InvalidOperationException){}
            scratch.Delete(single,old.AsTheme());
            if(scratch.Read().Any() || !File.Exists(zip))throw new Exception("delete");
            log.WriteLine("Nested ZIP, damaged files, traversal skip, duplicate and deletion checks passed");
            var mixed=Directory.CreateDirectory(Path.Combine(root,"mixed")).FullName;
            var aero=Windows.Schemes().First(t=>t.Name=="Windows Aero");
            File.Copy(source,Path.Combine(mixed,"Normal.cur"));
            File.Copy(aero.Paths[3],Path.Combine(mixed,"Normal.ani"));
            File.Copy(aero.Paths[1],Path.Combine(mixed,"猫咪.CUR"));
            File.Copy(aero.Paths[2],Path.Combine(mixed,"custom.ani"));
            File.Copy(aero.Paths[6],Path.Combine(mixed,"Help.cur"));
            var variants=scratch.Import([mixed]);
            log.WriteLine(variants);
            if(variants.Cur!=3 || variants.Ani!=2 || variants.Added.Count!=4 || variants.Added.Sum(t=>t.Count)!=5)
                throw new Exception("mixed formats or unnamed cursors");
            var local=variants.Added.First(t=>t.Count==2);
            if(Windows.Registration(local).Split(',').Length!=17)throw new Exception("registration");
            if(Windows.AvailableName("Test",["test","TEST (2)"])!="Test (3)")throw new Exception("collision");
            var installed=local with {Source=Origin.Installed};
            Windows.CheckRemoval(installed,old.AsTheme());
            try{Windows.CheckRemoval(aero,old.AsTheme());throw new Exception("system removal");}catch(InvalidOperationException){}
            try{Windows.CheckRemoval(installed,local);throw new Exception("active removal");}catch(InvalidOperationException){}
            try{scratch.Delete(local,old.AsTheme(),[installed]);throw new Exception("registered deletion");}catch(InvalidOperationException){}
            if(!scratch.Keep(aero).Same(scratch.Keep(aero)))throw new Exception("backup");
            if(Windows.BasePixels(1)!=32 || Windows.BasePixels(8)!=144 || Windows.BasePixels(15)!=256)throw new Exception("size");
            int direct=0;
            Windows.ReloadCursors(flags=>6,()=>direct++);
            Windows.ReloadCursors(flags=>flags==0?6:0,()=>direct++);
            Windows.ReloadCursors(flags=>0,()=>direct++);
            if(direct!=1)throw new Exception("reload fallback");
            try{Windows.ReloadCursors(flags=>5,()=>direct++);throw new Exception("denied");}
            catch(System.ComponentModel.Win32Exception e) when(e.NativeErrorCode==5){}
            log.WriteLine("Mixed static/animated files, single files, install, uninstall guards, size and error handling passed");
            if(sources.Length>0 && lib.Read().Count()!=result.Added.Count)throw new Exception("reload");
        }
        catch(Exception e){log.WriteLine(e);Environment.ExitCode=1;}
    }
    static async Task CheckSession()
    {
        var baseline=Windows.Defaults;
        var live=baseline;
        bool deny=false;
        var session=new SettingsSession(baseline,()=>live,(_,next,save)=>{
            if(deny && save && next.Speed==19)throw new IOException("save denied");
            live=next;
        });
        session.Request(baseline with{Size=2},false,1000);
        await session.Step(1000);
        session.Request(baseline with{Size=3},false,1020);
        if(session.Ready(1100)||!session.Ready(1125))throw new Exception("size rate");
        await session.Step(1125);
        if(session.Ready(1400)||!session.Ready(1420))throw new Exception("idle timeout");
        await session.Step(1420);
        if(session.Saved.Size!=3)throw new Exception("save");
        deny=true;
        session.Request(live with{Speed=19},false,1500);
        await session.Step(1500);
        if(live.Speed!=19 || session.Saved.Speed!=10)throw new Exception("preview");
        await session.Step(1900);
        if(session.Error==null || live.Speed!=10 || session.Pending)throw new Exception("save rollback");
        session.Request(baseline,true,2000);
        await session.Step(2000);
        if(session.Error!=null || live!=baseline)throw new Exception("recovery");
        var tracker=new ClickTracker();
        if(tracker.Press(1,default,200).Double || !tracker.Press(201,default,200).Double ||
            tracker.Press(220,default,200).Double || tracker.Press(421,default,200).Double ||
            tracker.Press(440,new Avalonia.Point(20,20),200).Double)throw new Exception("click interval");
    }
}
