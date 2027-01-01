using System.Windows;

namespace GzPicle;

public partial class App : Application
{
    public static Settings Settings { get; private set; } = new();

    private void OnStartup(object sender, StartupEventArgs e)
    {
        DarkMenu.Enable(); // ウィンドウを作る前に設定する
        Settings = Settings.Load();
        DispatcherUnhandledException += (_, a) =>
        {
            a.Handled = true;
            MessageDialog.Show(Windows.OfType<Window>().FirstOrDefault(w => w.IsActive), a.Exception.Message);
        };
        new MainWindow(e.Args.FirstOrDefault()).Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Settings.Save();
        DarkMenu.Disable();
        base.OnExit(e);
    }
}
