using System.Windows;
using System.IO;
using FpsCounter.Capture;

namespace FpsCounter;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (e.Args.Contains("--probe"))
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FpsCounter", "probe.txt");
            Probe.Run(path);
            Shutdown();
            return;
        }

        new MainWindow().Show();
    }
}
