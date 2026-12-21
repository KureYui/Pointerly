using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using System.Text;

namespace Pointerly;
class Program : Application
{
    [STAThread]
    static void Main(string[] args)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if(args.FirstOrDefault()=="--test"){Checks.Run(args.Skip(1).ToArray());return;}
        try { AppBuilder.Configure<Program>().UseWin32().UseSkia().StartWithClassicDesktopLifetime(args); }
        catch(Exception e) { File.WriteAllText(Path.Combine(Path.GetTempPath(),"Pointerly-error.txt"),e.ToString()); throw; }
    }
    public override void Initialize()=>Styles.Add(new FluentTheme());
    public override void OnFrameworkInitializationCompleted()
    {
        if(ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var test=desktop.Args is ["--capture",var root] ? root : null;
            desktop.MainWindow=new MainWindow(test);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
