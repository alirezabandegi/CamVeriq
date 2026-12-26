using System.Windows;
using System.Windows.Controls;
using CamVeriq.Desktop;
using Xunit;

namespace CamVeriq.Desktop.Tests;

public sealed class WindowSmokeTests
{
    [Fact]
    public async Task CompiledWindowNavigatesAndRunsLocalCommands()
    {
        var complete = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                VerifyWindow();
                complete.SetResult();
            }
            catch (Exception exception)
            {
                complete.SetException(exception);
            }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await complete.Task.WaitAsync(TimeSpan.FromSeconds(15));
    }

    private static void VerifyWindow()
    {
        var application = new App();
        application.InitializeComponent();
        try
        {
            using var model = new ShellViewModel(new LocalSettingsStore(), name =>
            {
                application.Resources.MergedDictionaries[0] = new ResourceDictionary
                {
                    Source = new Uri($"/CamVeriq;component/Themes/{name}.xaml", UriKind.Relative)
                };
            });
            var window = new MainWindow { DataContext = model };
            var root = Assert.IsType<Grid>(window.Content);
            var rail = Assert.IsType<Border>(root.Children[0]);
            var nav = Assert.IsType<ListBox>(Assert.IsType<DockPanel>(rail.Child).Children[2]);
            var scroll = Assert.IsType<ScrollViewer>(root.Children[1]);
            var pages = Assert.IsType<StackPanel>(scroll.Content);

            root.Measure(new Size(1080, 740));
            root.Arrange(new Rect(0, 0, 1080, 740));
            root.UpdateLayout();
            Assert.Equal(8, nav.Items.Count);
            for (int i = 0; i < nav.Items.Count; i++)
            {
                nav.SelectedIndex = i;
                root.UpdateLayout();
                Assert.Equal(model.Navigation[i].Title, Assert.IsType<TextBlock>(pages.Children[0]).Text);
                Assert.Equal(Visibility.Visible, pages.Children[i + 1].Visibility);
                Assert.Single(pages.Children.OfType<StackPanel>(), page => page.Visibility == Visibility.Visible);
            }

            foreach (string theme in new[] { "Light", "Dark", "HighContrast" })
            {
                application.Resources.MergedDictionaries[0] = new ResourceDictionary
                {
                    Source = new Uri($"/CamVeriq;component/Themes/{theme}.xaml", UriKind.Relative)
                };
                root.UpdateLayout();
                Assert.NotNull(application.Resources["Ink"]);
            }

            model.CreateReport.Execute(null);
            Assert.Contains("CamVeriq diagnostics 1", model.Report, StringComparison.Ordinal);
            Assert.True(model.ExportReport.CanExecute(null));
            model.EstimateStorage.Execute(null);
            Assert.Contains("GiB per day", model.StorageResult, StringComparison.Ordinal);
            window.Close();
        }
        finally
        {
            application.Shutdown();
        }
    }
}
