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

            nav.SelectedIndex = 1;
            var camera = new CameraRow(System.Net.IPAddress.Parse("192.168.10.70"), "Tapo C220",
                "Test camera", false, true, "Test");
            model.Cameras.Add(camera);
            model.SelectedCamera = camera;
            var panel = Assert.IsType<Expander>(window.FindName("ReadPanel"));
            var name = Assert.IsType<TextBox>(window.FindName("CameraUser"));
            var secret = Assert.IsType<PasswordBox>(window.FindName("CameraSecret"));
            var confirm = Assert.IsType<CheckBox>(window.FindName("TrustedCamera"));
            var read = Assert.IsType<Button>(window.FindName("ReadButton"));
            panel.IsExpanded = true;
            root.UpdateLayout();
            Assert.Equal(Visibility.Visible, panel.Visibility);
            Assert.False(read.IsEnabled);
            Assert.Contains(camera.Address.ToString(), model.LocalAccountWarning);
            confirm.IsChecked = true;
            name.Text = "testcamera";
            secret.Password = Guid.NewGuid().ToString();
            root.UpdateLayout();
            Assert.True(read.IsEnabled);
            panel.IsExpanded = false;
            Assert.Empty(name.Text);
            Assert.Empty(secret.Password);
            Assert.False(confirm.IsChecked);
            panel.IsExpanded = true;
            confirm.IsChecked = true;
            secret.Password = Guid.NewGuid().ToString();
            nav.SelectedIndex = 6;
            root.UpdateLayout();
            Assert.Empty(secret.Password);
            Assert.False(confirm.IsChecked);
            Assert.False(panel.IsExpanded);
            nav.SelectedIndex = 1;
            panel.IsExpanded = true;
            secret.Password = Guid.NewGuid().ToString();
            model.SelectedCamera = null;
            root.UpdateLayout();
            Assert.Empty(secret.Password);
            Assert.False(panel.IsExpanded);
            Assert.False(model.CanReadInformation);
            nav.SelectedIndex = 5;
            root.UpdateLayout();
            Assert.False(model.OpenSelectedRevision.CanExecute(null));
            Assert.IsType<ComboBox>(window.FindName("RevisionChoice")).SelectedIndex = 1;
            Assert.IsType<TextBox>(window.FindName("VersionInput")).Text = "1.4.4 Build 260515";
            root.UpdateLayout();
            Assert.Contains("Matches the documented", model.FirmwareComparison);
            Assert.True(model.OpenSelectedRevision.CanExecute(null));
            model.SelectedCamera = camera;
            Assert.Empty(model.FirmwareInput);
            Assert.False(model.HasRevision);
            model.CreateReport.Execute(null);
            Assert.DoesNotContain(camera.Address.ToString(), model.Report);
            Assert.DoesNotContain("testcamera", model.Report);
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
