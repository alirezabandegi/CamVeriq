using System.Windows;

namespace CamVeriq.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var model = new ShellViewModel(new LocalSettingsStore(), ApplyTheme);
        var window = new MainWindow { DataContext = model };
        window.Closed += (_, _) => model.Dispose();
        MainWindow = window;
        window.Show();
    }
    private void ApplyTheme(string name)
    {
        var source = new Uri($"Themes/{name}.xaml", UriKind.Relative);
        var dictionaries = Resources.MergedDictionaries;
        if (dictionaries[0].Source != source)
            dictionaries[0] = new ResourceDictionary { Source = source };
    }
}
