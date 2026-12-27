using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Security;
using System.Windows;
using System.Windows.Input;
using CamVeriq.Core.Cloud;
using CamVeriq.Core.Devices;
using CamVeriq.Core.Diagnostics;
using CamVeriq.Core.Discovery;
using Microsoft.Win32;

namespace CamVeriq.Desktop;

public sealed record NavigationItem(string Title, string Icon);
public sealed record CameraRow(IPAddress Address, string Title, string Detail, bool OnvifResponse, bool IsC220, string HardwareClaim);
public sealed record CapabilityRow(string Name, string Status, string Evidence);

public sealed class ShellViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly LocalSettingsStore _store;
    private readonly Action<string> _applyTheme;
    private readonly OnvifDiscovery _discovery = new();
    private LocalSettings _settings;
    private CancellationTokenSource? _operation;
    private NavigationItem _currentPage;
    private CameraRow? _selectedCamera;
    private PortStatus? _portStatus;
    private int _eligibleInterfaces;
    private string _manualAddress = "";
    private bool _manualC220;
    private string _status = "Discovery checks only your connected private network.";
    private string _settingsStatus = "";
    private string _report = "";
    private string _storageResult = "";
    private bool _closed;
    private bool _readingInformation;
    private string _inspectionMessage = "";
    private DeviceInformation? _information;
    private int _revisionIndex;
    private string _firmwareInput = "";
    private string _liveMessage = "";

    public ShellViewModel(LocalSettingsStore store, Action<string> applyTheme)
    {
        _store = store;
        _applyTheme = applyTheme;
        _settings = store.Load();
        _currentPage = Navigation[0];
        Discover = new AsyncCommand(DiscoverAsync, () => !Busy);
        Inspect = new AsyncCommand(InspectAsync, () => !Busy && SelectedCamera is not null);
        LiveStandard = new AsyncCommand(() => LiveAsync(false), () => CanReadInformation);
        LiveHigh = new AsyncCommand(() => LiveAsync(true), () => CanReadInformation);
        CheckAxis = new AsyncCommand(() => RunOperationAsync("Reading Axis capabilities.", async token =>
        {
            string input = AxisAddress;
            AxisResult = "Checking the device over HTTPS…";
            try
            {
                var result = await AxisStorage.CheckAsync(input, token);
                if (input == AxisAddress)
                    AxisResult = result;
                SetStatus("Axis check complete.");
            }
            finally
            {
                if (AxisResult.StartsWith("Checking", StringComparison.Ordinal))
                    AxisResult = "Check interrupted.";
            }
        }), () => !Busy && AxisAddress.Length > 0);
        ImportAxis = new Command(ImportAxisFile, () => !Busy);
        AddManual = new AsyncCommand(AddManualAsync, () => !Busy && !string.IsNullOrWhiteSpace(ManualAddress));
        Cancel = new Command(() => _operation?.Cancel(), () => Busy);
        RemoveCamera = new Command(RemoveSelected, () => !Busy && SelectedCamera is not null);
        OpenDevices = new Command(() => CurrentPage = Navigation[1]);
        StartSetup = new Command(() =>
        {
            _settings = _settings with { WelcomeDismissed = true };
            SaveSettings();
            Notify(nameof(ShowWelcome));
            CurrentPage = Navigation[1];
        });
        CreateReport = new Command(RefreshReport);
        EstimateStorage = new Command(CalculateStorage);
        ExportReport = new Command(Export, () => Report.Length > 0);
        OpenSupportRequest = new Command(() => OpenLink("https://github.com/alirezabandegi/CamVeriq/issues/new?template=camera-support.yml"));
        OpenRepository = new Command(() => OpenLink("https://github.com/alirezabandegi/CamVeriq"));
        OpenTapoGuide = new Command(() => OpenLink(Compatibility.LocalProtocols));
        OpenRevisionOne = new Command(() => OpenLink(Compatibility.RevisionOne));
        OpenRevisionTwo = new Command(() => OpenLink(Compatibility.RevisionTwo));
        OpenSelectedRevision = new Command(() =>
            OpenLink(RevisionIndex == 1 ? Compatibility.RevisionOne : Compatibility.RevisionTwo), () => HasRevision);
        UseReading = new Command(() =>
        {
            if (HasC220Reading)
                FirmwareInput = Information!.Firmware;
        }, () => HasC220Reading);
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        ApplyAppearance();
    }

    public IReadOnlyList<NavigationItem> Navigation { get; } =
    [
        new("Overview", "\uE80F"), new("Devices", "\uE722"), new("Cloud Storage", "\uE753"),
        new("Backup & Recovery", "\uE7B8"), new("Updates", "\uE777"), new("Compatibility", "\uE8FD"),
        new("Diagnostics", "\uE9D9"), new("Settings", "\uE713")
    ];
    public ObservableCollection<CameraRow> Cameras { get; } = [];
    public IReadOnlyList<string> AppearanceOptions { get; } = ["System", "Light", "Dark"];
    public ICommand Discover { get; }
    public ICommand Inspect { get; }
    public ICommand LiveStandard { get; }
    public ICommand LiveHigh { get; }
    public string LiveMessage => _liveMessage;
    public ICommand CheckAxis { get; }
    public ICommand ImportAxis { get; }
    private string _axisAddress = "";
    private string _axisResult = "";
    public string AxisAddress
    {
        get => _axisAddress;
        set { _axisAddress = value; AxisResult = ""; Notify(); CommandManager.InvalidateRequerySuggested(); }
    }
    public string AxisResult
    {
        get => _axisResult;
        private set { _axisResult = value; Notify(); }
    }
    private void ImportAxisFile()
    {
        var dialog = new OpenFileDialog { Filter = "API discovery JSON (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
            return;
        AxisAddress = "";
        try
        {
            using var file = File.OpenRead(dialog.FileName);
            if (file.Length > 262144)
                throw new InvalidDataException();
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            AxisResult = "Imported file · " + AxisStorage.Parse(bytes).Summary;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            AxisResult = "Choose a readable Axis discovery JSON file up to 256 KiB.";
        }
    }
    public ICommand AddManual { get; }
    public ICommand Cancel { get; }
    public ICommand RemoveCamera { get; }
    public ICommand OpenDevices { get; }
    public ICommand StartSetup { get; }
    public ICommand CreateReport { get; }
    public ICommand EstimateStorage { get; }
    public ICommand ExportReport { get; }
    public ICommand OpenSupportRequest { get; }
    public ICommand OpenRepository { get; }
    public ICommand OpenTapoGuide { get; }
    public ICommand OpenRevisionOne { get; }
    public ICommand OpenRevisionTwo { get; }
    public ICommand UseReading { get; }
    public ICommand OpenSelectedRevision { get; }
    public string[] RevisionChoices { get; } = ["Other or unknown", "EU V1", "EU V2"];
    public bool HasRevision => RevisionIndex is 1 or 2;
    public bool HasC220Reading => Compatibility.IsC220(Information?.Model);
    public int RevisionIndex
    {
        get => _revisionIndex;
        set
        {
            _revisionIndex = value is 1 or 2 ? value : 0;
            Notify();
            Notify(nameof(HasRevision));
            Notify(nameof(FirmwareComparison));
            CommandManager.InvalidateRequerySuggested();
        }
    }
    public string FirmwareInput
    {
        get => _firmwareInput;
        set
        {
            _firmwareInput = value;
            Notify();
            Notify(nameof(FirmwareComparison));
        }
    }
    public string FirmwareComparison => FirmwareReference.Compare(
        HasRevision ? RevisionChoices[RevisionIndex] : "", FirmwareInput);

    public bool Busy => _operation is not null;
    public bool ShowWelcome => !_settings.WelcomeDismissed;
    public string CameraCount => Cameras.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public string Status => _status;
    public string SettingsStatus => _settingsStatus;
    public string Report => _report;
    public string Bitrate { get; set; } = "4";
    public string RecordingMinutes { get; set; } = "60";
    public string StorageLimit { get; set; } = "100";
    public string StorageResult => _storageResult;
    public string Reachability => _portStatus is null ? "Run a connection check to test the documented ports."
        : $"RTSP port 554 · {(_portStatus.RtspReachable ? "reachable" : "no response")}   |   ONVIF port 2020 · {(_portStatus.OnvifReachable ? "reachable" : "no response")}";
    public string[] SetupSteps { get; } =
    [
        "Discover a camera on your local network",
        "Inspect compatibility and check the connection",
        "Review backup and recovery availability",
        "Connect cloud storage when onboard installation is verified",
        "Configure recording, install and verify on supported hardware"
    ];
    public NavigationItem CurrentPage
    {
        get => _currentPage;
        set
        {
            if (value is null || value == _currentPage)
                return;
            _currentPage = value;
            if (_readingInformation)
                _operation?.Cancel();
            Notify();
            Notify(nameof(PageTitle));
        }
    }
    public string PageTitle => CurrentPage.Title;

    public CameraRow? SelectedCamera
    {
        get => _selectedCamera;
        set
        {
            if (_selectedCamera == value)
                return;
            _selectedCamera = value;
            _liveMessage = "";
            Notify(nameof(LiveMessage));
            if (_readingInformation)
                _operation?.Cancel();
            FirmwareInput = "";
            RevisionIndex = 0;
            ResetInspection();
            SetPortStatus(null);
            Notify();
            Notify(nameof(HasSelection));
            Notify(nameof(Capabilities));
            CommandManager.InvalidateRequerySuggested();
        }
    }
    public bool HasSelection => SelectedCamera is not null;
    public bool CanReadInformation => SelectedCamera?.IsC220 == true && !Busy;
    public string InspectionMessage => _inspectionMessage;
    public DeviceInformation? Information => _information;
    public bool HasInformation => _information is not null;
    public string LocalAccountWarning => SelectedCamera is { } camera
        ? $"I confirmed {camera.Address} in Tapo and trust this local network."
        : "";

    private void ResetInspection()
    {
        _information = null;
        _inspectionMessage = "";
        Notify(nameof(HasC220Reading));
        Notify(nameof(Information));
        Notify(nameof(HasInformation));
        Notify(nameof(InspectionMessage));
        Notify(nameof(CanReadInformation));
        Notify(nameof(LocalAccountWarning));
    }

    public Task ReadInformationAsync(string user, SecureString password, bool confirmed)
    {
        if (!confirmed || !CanReadInformation || SelectedCamera is not { } camera || CurrentPage != Navigation[1])
            return Task.CompletedTask;
        ResetInspection();
        return RunOperationAsync("Reading camera details.", async token =>
        {
            _readingInformation = true;
            InspectionResult result;
            try { result = await TapoInspector.ReadAsync(camera.Address, user, password, token); }
            finally { _readingInformation = false; }
            token.ThrowIfCancellationRequested();
            if (SelectedCamera != camera || CurrentPage != Navigation[1] || _closed)
                return;
            _information = result.Information;
            Notify(nameof(HasC220Reading));
            _inspectionMessage = result.Status switch
            {
                InspectionStatus.Received when !Compatibility.IsC220(_information?.Model) =>
                    "The reported model differs from Tapo C220. Check the address and camera label.",
                InspectionStatus.Received => "Reported by the camera. Confirm the revision and region on its label.",
                InspectionStatus.InvalidInput => "Check the local address and password. Use a camera username without spaces or @.",
                InspectionStatus.AccessDenied => "Access denied. Check the Camera Account in Tapo. This build requires HTTP Digest support.",
                InspectionStatus.Timeout => "The request timed out. Check that the camera is online.",
                InspectionStatus.Unsupported => "This device did not accept the ONVIF information request.",
                InspectionStatus.InvalidResponse => "The camera sent an unreadable or unexpected response.",
                _ => "Could not reach the camera. Check the address and network."
            };
            Notify(nameof(Information));
            Notify(nameof(HasInformation));
            Notify(nameof(InspectionMessage));
            SetStatus(_inspectionMessage);
        });
    }
    public IEnumerable<CapabilityRow> Capabilities => SelectedCamera is { } camera
        ? Compatibility.Inspect(camera.IsC220, camera.OnvifResponse)
            .Select(item => new CapabilityRow(item.Name, Compatibility.StatusLabel(item.Status), item.Evidence))
        : [];
    public string ManualAddress
    {
        get => _manualAddress;
        set
        {
            _manualAddress = value;
            Notify();
            CommandManager.InvalidateRequerySuggested();
        }
    }
    public bool ManualC220
    {
        get => _manualC220;
        set { _manualC220 = value; Notify(); }
    }
    public string Appearance
    {
        get => AppearanceOptions.Contains(_settings.Appearance) ? _settings.Appearance : "System";
        set
        {
            if (!AppearanceOptions.Contains(value) || value == Appearance)
                return;
            _settings = _settings with { Appearance = value };
            SaveSettings();
            ApplyAppearance();
            Notify();
        }
    }
    public bool ReduceMotion
    {
        get => _settings.ReduceMotion;
        set
        {
            if (value == _settings.ReduceMotion)
                return;
            _settings = _settings with { ReduceMotion = value };
            SaveSettings();
            Notify();
        }
    }

    private Task DiscoverAsync() => RunOperationAsync("Looking for ONVIF cameras on your local network…", async token =>
    {
        var subnets = GetSubnets();
        if (subnets.Count == 0)
        {
            SetStatus("Join a private Wi-Fi or Ethernet network, then try again.");
            return;
        }

        var found = await _discovery.DiscoverAsync(subnets, token);
        foreach (var device in found)
        {
            bool isC220 = Compatibility.IsC220(device.Model) || Compatibility.IsC220(device.HardwareClaim);
            var prior = Cameras.FirstOrDefault(camera => camera.Address.Equals(device.Address));
            var camera = new CameraRow(device.Address, isC220 ? "Tapo C220" : prior?.Title ?? "ONVIF camera",
                "ONVIF response · identity unverified", true, isC220 || prior?.IsC220 == true,
                device.HardwareClaim ?? "Unavailable");
            UpsertCamera(camera);
        }
        SelectedCamera ??= Cameras.FirstOrDefault();
        SetStatus(found.Count == 0 ? "No ONVIF replies. You can enter the camera's IPv4 address below."
            : $"Received {found.Count} local ONVIF {(found.Count == 1 ? "reply" : "replies")}.");
    });

    private Task AddManualAsync() => RunOperationAsync("Checking documented Tapo ports…", async token =>
    {
        var subnets = GetSubnets();
        if (!CameraProbe.TryGetAddress(ManualAddress, subnets, out var address) || address is null)
        {
            SetStatus("Enter the camera's IPv4 address on your connected private network.");
            return;
        }

        var prior = Cameras.FirstOrDefault(camera => camera.Address.Equals(address));
        bool isC220 = ManualC220 || prior?.IsC220 == true;
        var camera = prior is null
            ? new CameraRow(address, isC220 ? "Tapo C220" : "Manual camera", "Manually added · identity unverified", false, isC220, "Unavailable")
            : prior with { Title = isC220 ? "Tapo C220" : prior.Title, IsC220 = isC220 };
        var ports = await CameraProbe.CheckAsync(address, subnets, token);
        UpsertCamera(camera);
        SelectedCamera = camera;
        SetPortStatus(ports);
        ManualAddress = "";
        ManualC220 = false;
        SetStatus("Connection check complete. Open ports indicate reachability only.");
    });

    private Task LiveAsync(bool highQuality)
    {
        if (SelectedCamera is not { IsC220: true } camera || CurrentPage != Navigation[1])
            return Task.CompletedTask;
        return RunOperationAsync("Checking the selected live stream.", async token =>
        {
            _liveMessage = "Waiting for a response from the camera…";
            Notify(nameof(LiveMessage));
            var response = await TapoLive.CheckAsync(camera.Address, highQuality, token);
            token.ThrowIfCancellationRequested();
            if (_closed || SelectedCamera != camera || CurrentPage != Navigation[1])
                return;
            _liveMessage = response switch
            {
                StreamResponse.Available or StreamResponse.LoginRequired => LivePlayer.Open(camera.Address, highQuality),
                StreamResponse.Refused => "Access denied. Check Camera Account and privacy mode in Tapo.",
                StreamResponse.Unavailable => "No response on port 554. Check the IP, local network and Camera Account.",
                _ => "The response did not identify a usable Tapo RTSP stream."
            };
            Notify(nameof(LiveMessage));
            SetStatus(_liveMessage);
        });
    }

    private Task InspectAsync()
    {
        if (SelectedCamera is not { } camera)
            return Task.CompletedTask;
        return RunOperationAsync("Checking documented Tapo ports…", async token =>
        {
            var subnets = GetSubnets();
            if (!subnets.Any(subnet => subnet.Contains(camera.Address)))
            {
                SetStatus("Reconnect to the camera's private network and try again.");
                return;
            }
            var ports = await CameraProbe.CheckAsync(camera.Address, subnets, token);
            if (SelectedCamera == camera)
                SetPortStatus(ports);
            SetStatus("Connection check complete. Open ports indicate reachability only.");
        });
    }

    private async Task RunOperationAsync(string message, Func<CancellationToken, Task> action)
    {
        if (Busy)
            return;
        using var operation = new CancellationTokenSource();
        _operation = operation;
        Notify(nameof(Busy));
        Notify(nameof(CanReadInformation));
        CommandManager.InvalidateRequerySuggested();
        SetStatus(message);
        try { await action(operation.Token); }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            SetStatus("Network check canceled.");
        }
        catch (Exception exception) when (exception is NetworkInformationException or SocketException)
        {
            SetStatus("The network check could not finish. Verify your Wi-Fi or Ethernet connection and retry.");
        }
        finally
        {
            _operation = null;
            Notify(nameof(Busy));
            Notify(nameof(CanReadInformation));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    private IReadOnlyList<LocalSubnet> GetSubnets()
    {
        var subnets = LocalSubnet.Active();
        _eligibleInterfaces = subnets.Count;
        return subnets;
    }

    private void UpsertCamera(CameraRow camera)
    {
        var existing = Cameras.FirstOrDefault(item => item.Address.Equals(camera.Address));
        if (existing is null)
            Cameras.Add(camera);
        else if (existing != camera)
        {
            bool wasSelected = existing == SelectedCamera;
            Cameras[Cameras.IndexOf(existing)] = camera;
            if (wasSelected)
                SelectedCamera = camera;
        }
        Notify(nameof(CameraCount));
    }

    private void RemoveSelected()
    {
        if (SelectedCamera is not { } camera)
            return;
        Cameras.Remove(camera);
        SelectedCamera = Cameras.FirstOrDefault();
        Notify(nameof(CameraCount));
        SetStatus("Camera removed from this session.");
    }

    private void SetPortStatus(PortStatus? status)
    {
        _portStatus = status;
        Notify(nameof(Reachability));
        if (_report.Length > 0)
            RefreshReport();
    }

    private void SetStatus(string status)
    {
        _status = status;
        Notify(nameof(Status));
    }

    private void CalculateStorage()
    {
        var culture = CultureInfo.CurrentCulture;
        if (!decimal.TryParse(Bitrate, NumberStyles.AllowDecimalPoint, culture, out var bitrate) || bitrate is < 0 or > 1000 ||
            !decimal.TryParse(RecordingMinutes, NumberStyles.AllowDecimalPoint, culture, out var minutes) || minutes is < 0 or > 1440 ||
            !decimal.TryParse(StorageLimit, NumberStyles.AllowDecimalPoint, culture, out var limit) || limit is < 0 or > 1_000_000)
        {
            _storageResult = "Enter 0–1,000 Mbps, 0–1,440 daily minutes and a storage limit up to 1,000,000 GiB.";
        }
        else
        {
            var estimate = StorageCalculator.Calculate(bitrate, minutes, limit);
            _storageResult = $"{estimate.DailyGiB:N2} GiB per day · {estimate.ThirtyDayGiB:N2} GiB per 30 days";
            if (estimate.EstimatedDaysAtLimit is { } days)
                _storageResult += $" · {days:N1} days at your storage limit";
        }
        Notify(nameof(StorageResult));
    }

    private void RefreshReport()
    {
        _report = SafeReport.Create(Cameras.Count(camera => camera.OnvifResponse),
            _eligibleInterfaces, _portStatus?.RtspReachable, _portStatus?.OnvifReachable);
        Notify(nameof(Report));
        CommandManager.InvalidateRequerySuggested();
    }

    private void Export()
    {
        var dialog = new SaveFileDialog { FileName = "CamVeriq-Diagnostics.json", Filter = "JSON document (*.json)|*.json" };
        if (dialog.ShowDialog() != true)
            return;
        try
        {
            File.WriteAllText(dialog.FileName, Report);
            SetStatus("Diagnostics saved.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetStatus("Diagnostics could not be saved to that location.");
        }
    }

    private void OpenLink(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Win32Exception) { SetStatus("Windows could not open the link in your browser."); }
    }

    private void SaveSettings()
    {
        _settingsStatus = _store.Save(_settings) ? "Preferences saved on this computer." : "Preferences could not be saved.";
        Notify(nameof(SettingsStatus));
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs args)
    {
        Application.Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_closed)
                ApplyAppearance();
        }));
    }

    private void ApplyAppearance()
    {
        bool dark = Appearance == "Dark" ||
            (Appearance == "System" && Registry.GetValue(
                @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                "AppsUseLightTheme", 1) is 0);
        _applyTheme(SystemParameters.HighContrast ? "HighContrast" : dark ? "Dark" : "Light");
    }

    public void Dispose()
    {
        _closed = true;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _operation?.Cancel();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
