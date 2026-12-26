using System.Windows;

namespace CamVeriq.Desktop;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContextChanged += (_, change) =>
        {
            if (change.OldValue is ShellViewModel old)
                old.PropertyChanged -= OnModelChanged;
            ResetAccount();
            if (change.NewValue is ShellViewModel current)
                current.PropertyChanged += OnModelChanged;
        };
        Closed += (_, _) => DataContext = null;
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellViewModel.SelectedCamera) or nameof(ShellViewModel.CurrentPage))
        {
            ResetAccount();
            ReadPanel.IsExpanded = false;
        }
    }

    private void ClearAccount(object sender, RoutedEventArgs e) => ResetAccount();

    private void ResetAccount()
    {
        CameraSecret.Clear();
        CameraUser.Clear();
        TrustedCamera.IsChecked = false;
    }

    private async void ReadDetails(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ShellViewModel model || TrustedCamera.IsChecked != true)
            return;
        using var password = CameraSecret.SecurePassword;
        var user = CameraUser.Text;
        ResetAccount();
        await model.ReadInformationAsync(user, password, confirmed: true);
    }
}
