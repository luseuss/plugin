using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Data;
using MR2Hub.Models;
using MR2Hub.Services;

namespace MR2Hub;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<PluginCard> _packages = [];
    private readonly AeDiscoveryService _aeDiscovery = new();
    private readonly PackageInspector _packageInspector = new();
    private readonly PackageCatalog _catalog = new();
    private readonly InstallationManager _installationManager = new();
    private readonly OperationLogger _operationLogger = new();
    private readonly RemotePluginCatalogService _remoteCatalogService = new();
    private readonly HubUpdateService _hubUpdateService = new();
    private HubUpdateManifest? _availableHubUpdate;
    private List<RemotePluginEntry> _remotePlugins = [];

    public MainWindow()
    {
        InitializeComponent();
        SidebarVersionText.Text = $"MR2 HUB  ·  {_hubUpdateService.CurrentVersion} PREVIEW";
        var gallery = CollectionViewSource.GetDefaultView(_packages);
        gallery.Filter = MatchesGallery;
        PackagesList.ItemsSource = gallery;
        PluginSearch.TextChanged += (_, _) => RefreshGalleryView();
        PluginCategory.SelectionChanged += (_, _) => RefreshGalleryView();
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var installations = _aeDiscovery.FindInstallations();
            var targets = installations.Where(a => !string.IsNullOrEmpty(a.PluginInstallPath)).ToList();
            AeTarget.ItemsSource = targets;
            AeTarget.SelectedItem = targets.FirstOrDefault(a => a.HostVersion?.Major == 26) ?? targets.FirstOrDefault();
            AeTarget.IsEnabled = targets.Count > 0;
            AeInstallationsList.ItemsSource = installations;
            AeCountText.Text = installations.Count.ToString();
            AeEmptyText.Visibility = installations.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            await RefreshAllAsync(false);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"초기화 중 오류: {ex.Message}";
        }
    }

    private bool _updating;
    private bool _refreshing;
    private bool _packageActionInProgress;

    private void ShowUpdate(string title, string details, double? progress = null, bool error = false, bool visible = true)
    {
        HubStage.Text = title;
        HubUpdateDetailsText.Text = details;
        HubUpdateBanner.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        HubStage.Foreground = (System.Windows.Media.Brush)FindResource(error ? "TextBrush" : "MutedBrush");
        HubProgress.Visibility = progress.HasValue ? Visibility.Visible : Visibility.Collapsed;
        HubProgress.IsIndeterminate = progress < 0;
        HubProgress.Value = Math.Clamp(progress ?? 0, 0, 100);
    }

    private async Task RefreshAllAsync(bool manual)
    {
        if (_updating || _refreshing || _packageActionInProgress) return;
        _refreshing = true;
        RefreshCatalogButton.IsEnabled = PackagesList.IsEnabled = false;
        RefreshCatalogButton.Content = "확인 중…";
        InstallHubUpdateButton.Visibility = Visibility.Collapsed;
        var current = _hubUpdateService.CurrentVersion;
        var expected = Environment.GetEnvironmentVariable("MR2_EXPECTED_VERSION");
        Environment.SetEnvironmentVariable("MR2_EXPECTED_VERSION", null);
        if (!manual && expected != null)
        {
            var ok = expected == current;
            MessageBox.Show(this, ok ? $"MR2 Hub {current} 업데이트가 완료됐습니다." :
                $"파일을 교체하지 못했습니다. 현재 {current} 버전입니다. 다른 허브 창을 모두 닫고 폴더 쓰기 권한을 확인한 뒤 다시 시도하세요.",
                "MR2 Hub", MessageBoxButton.OK, ok ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        ShowUpdate("허브 업데이트 확인 중", $"현재 버전 {current}  ·  GitHub 프리뷰 확인 중", -1);
        try
        {
            _availableHubUpdate = await _hubUpdateService.CheckForUpdateAsync();
            if (_availableHubUpdate is null)
                ShowUpdate($"최신 버전 사용 중  ·  {current}", $"마지막 확인 {DateTime.Now:HH:mm:ss}  ·  허브를 업데이트할 필요가 없습니다.", visible: false);
            else
            {
                ShowUpdate($"새 버전이 있습니다  ·  {current} → {_availableHubUpdate.Version}", "설치하면 기존 버전을 백업하고 허브를 자동으로 다시 시작합니다.");
                InstallHubUpdateButton.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex)
        {
            _availableHubUpdate = null;
            ShowUpdate($"업데이트 확인 실패  ·  현재 {current}", $"업데이트 확인을 다시 눌러 주세요. {ex.Message}", error: true);
        }
        try { await RefreshCatalogAsync(manual); }
        finally
        {
            _refreshing = false;
            RefreshCatalogButton.Content = "업데이트 확인";
            RefreshCatalogButton.IsEnabled = PackagesList.IsEnabled = !_updating;
        }
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (_updating)
        {
            e.Cancel = true;
            MessageBox.Show(this, "업데이트 중입니다. 설치가 끝나면 허브가 자동으로 다시 시작됩니다.", "MR2 Hub");
        }
        base.OnClosing(e);
    }

    private async void InstallHubUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_availableHubUpdate is null || _updating || _refreshing || _packageActionInProgress) return;
        if (HubUpdateService.OtherInstanceRunning())
        {
            ShowUpdate("업데이트 대기 중", "다른 MR2 Hub 창을 모두 닫은 뒤 이 창에서 다시 설치를 눌러 주세요.", error: true);
            return;
        }
        var manifest = _availableHubUpdate;
        if (MessageBox.Show(this,
                $"MR2 Hub {manifest.Version} 업데이트를 설치합니다.\n\n{manifest.Changelog}\n\n현재 실행 파일은 같은 폴더에 MR2Hub.exe.previous.exe로 백업됩니다. 계속할까요?",
                "MR2 Hub 업데이트", MessageBoxButton.YesNo, MessageBoxImage.Information) != MessageBoxResult.Yes) return;

        string? downloadedPath = null;
        string? updaterPath = null;
        try
        {
            _updating = true;
            RefreshCatalogButton.IsEnabled = EnvironmentLink.IsEnabled = PackagesList.IsEnabled = false;
            InstallHubUpdateButton.Visibility = Visibility.Collapsed;
            ShowUpdate("1 / 3   다운로드 준비 중", $"MR2 Hub {manifest.Version}  ·  서버에 연결하고 있습니다.", -1);
            var targetPath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(targetPath) || !Path.GetFileName(targetPath).Equals("MR2Hub.exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("현재 실행 파일 위치를 확인할 수 없습니다. MR2Hub.exe를 직접 실행해 주세요.");

            var targetDirectory = Path.GetDirectoryName(targetPath)!;
            var probePath = Path.Combine(targetDirectory, $".mr2hub-write-{Guid.NewGuid():N}.tmp");
            await File.WriteAllTextAsync(probePath, string.Empty);
            File.Delete(probePath);

            downloadedPath = Path.Combine(targetDirectory, $".MR2Hub-{manifest.Version}-{Guid.NewGuid():N}.update");
            await _hubUpdateService.DownloadAndVerifyAsync(manifest, downloadedPath, (received, total) =>
            {
                var amount = $"{received / 1_000_000d:F1} MB";
                var percent = total is > 0 ? 100d * received / total.Value : -1;
                if (percent >= 0) amount += $" / {total / 1_000_000d:F1} MB  ·  {Math.Floor(percent)}%";
                ShowUpdate($"1 / 3   MR2 Hub {manifest.Version} 다운로드 중", amount, percent);
            }, () => ShowUpdate("2 / 3   다운로드 완료", "설치 파일의 SHA-256을 검증하고 있습니다.", -1));

            if (HubUpdateService.OtherInstanceRunning())
                throw new InvalidOperationException("다른 허브 창을 닫은 후 다시 설치해 주세요.");
            updaterPath = HubUpdateService.CreateUpdaterScript(targetPath);
            ShowUpdate("3 / 3   검증 완료 · 재시작 준비 중", $"기존 버전을 백업하고 {manifest.Version} 버전으로 다시 시작합니다. 창이 잠시 닫힙니다.", 100);
            await Task.Delay(1500);
            HubUpdateService.StartUpdater(updaterPath, downloadedPath, targetPath, Environment.ProcessId, manifest.Version);
            _updating = false;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            _updating = false;
            RefreshCatalogButton.IsEnabled = EnvironmentLink.IsEnabled = PackagesList.IsEnabled = true;
            InstallHubUpdateButton.Visibility = Visibility.Visible;
            InstallHubUpdateButton.Content = "다시 설치";
            ShowUpdate("업데이트 실패 · 기존 버전 유지", ex.Message, error: true);
            MessageBox.Show(this, ex.Message, "MR2 Hub 업데이트 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
            if (downloadedPath is not null) try { File.Delete(downloadedPath); } catch { }
            if (updaterPath is not null) try { File.Delete(updaterPath); } catch { }
        }
    }

    private async void RefreshCatalog_Click(object sender, RoutedEventArgs e)
    {
        await RefreshAllAsync(true);
    }

    private async Task RefreshCatalogAsync(bool showMessage)
    {
        RefreshCatalogButton.IsEnabled = false;
        SidebarServerText.Text = "연결 확인 중";
        StatusText.Text = "GitHub 서버에서 플러그인 카탈로그를 확인하고 있습니다.";
        try
        {
            var catalog = await _remoteCatalogService.GetCatalogAsync();
            _remotePlugins = catalog.Plugins.Where(p => !IsSample(p.Id)).ToList();
            SidebarServerText.Text = "온라인 · 동기화됨";
            CatalogVersionText.Text = $"카탈로그 {catalog.CatalogVersion} · {catalog.GeneratedUtc.ToLocalTime():yyyy-MM-dd HH:mm}";
            StatusText.Text = showMessage ? "서버에서 최신 플러그인 목록을 가져왔습니다." : "GitHub 서버 카탈로그와 동기화했습니다.";
        }
        catch (Exception ex)
        {
            _remotePlugins = [];
            SidebarServerText.Text = "오프라인 · 로컬 모드";
            CatalogVersionText.Text = "저장된 패키지를 표시합니다";
            StatusText.Text = $"서버 연결 실패 · 저장된 패키지를 표시합니다. ({ex.Message})";
        }
        finally
        {
            await RefreshPluginCardsAsync();
        }
    }

    private static bool IsSample(string id) => id.Equals("mr2.hub-sample", StringComparison.OrdinalIgnoreCase);

    private async Task RefreshPluginCardsAsync()
    {
        var cachedPackages = (await _catalog.LoadAsync()).Where(p => !IsSample(p.Id)).ToList();
        var installedPackages = await _installationManager.LoadRecordsAsync();
        _packages.Clear();

        var remoteIds = new HashSet<string>(_remotePlugins.Select(p => p.Id), StringComparer.OrdinalIgnoreCase);
        foreach (var remote in _remotePlugins)
        {
            var cached = cachedPackages.FirstOrDefault(p => p.Id.Equals(remote.Id, StringComparison.OrdinalIgnoreCase) && p.Version == remote.Version);
            var installed = installedPackages.FirstOrDefault(p => p.Id.Equals(remote.Id, StringComparison.OrdinalIgnoreCase));
            _packages.Add(new PluginCard
            {
                Id = remote.Id,
                Name = remote.Name,
                Version = remote.Version,
                Description = remote.Description,
                Category = remote.Category,
                HostRange = remote.HostRange,
                InstallTarget = remote.InstallTarget,
                Changelog = remote.Changelog,
                IsRemote = true,
                PackageUrl = remote.PackageUrl,
                Sha256 = remote.Sha256,
                CachedPackage = cached,
                InstalledRecord = installed
            });
        }

        foreach (var cached in cachedPackages.Where(p => !remoteIds.Contains(p.Id)))
        {
            var installed = installedPackages.FirstOrDefault(p => p.Id.Equals(cached.Id, StringComparison.OrdinalIgnoreCase));
            _packages.Add(CreateLocalCard(cached.Id, cached.Name, cached.Version, cached.HostRange, cached, installed));
        }

        foreach (var installed in installedPackages.Where(p => !remoteIds.Contains(p.Id) && cachedPackages.All(c => !c.Id.Equals(p.Id, StringComparison.OrdinalIgnoreCase))))
            _packages.Add(CreateLocalCard(installed.Id, installed.Id, installed.Version, "AE", null, installed));

        const string allCategories = "전체 카테고리";
        var previousCategory = PluginCategory.SelectedItem as string;
        var categories = _packages.Select(card => card.Category)
            .Where(category => !string.IsNullOrWhiteSpace(category) && category != allCategories)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(category => category, StringComparer.CurrentCultureIgnoreCase)
            .Prepend(allCategories)
            .ToList();
        PluginCategory.ItemsSource = categories;
        PluginCategory.SelectedItem = categories.Contains(previousCategory ?? string.Empty) ? previousCategory : allCategories;
        RefreshGalleryView();
    }

    private bool MatchesGallery(object item)
    {
        if (item is not PluginCard card) return false;
        if (PluginCategory.SelectedIndex > 0 && PluginCategory.SelectedItem is string category &&
            !card.Category.Equals(category, StringComparison.CurrentCultureIgnoreCase)) return false;

        var terms = PluginSearch.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return terms.All(term => card.Name.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            card.Description.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            card.Category.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
            card.Id.Contains(term, StringComparison.OrdinalIgnoreCase));
    }

    private void RefreshGalleryView()
    {
        var gallery = CollectionViewSource.GetDefaultView(_packages);
        gallery.Refresh();
        EmptyPackagesText.Text = _packages.Count == 0
            ? "표시할 플러그인이 없습니다. 업데이트 확인을 눌러 주세요."
            : "조건에 맞는 플러그인이 없습니다.";
        EmptyPackagesText.Visibility = gallery.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
    }

    private static PluginCard CreateLocalCard(string id, string name, string version, string hostRange, PluginPackage? cached, InstalledPackageRecord? installed)
        => new()
        {
            Id = id,
            Name = name,
            Version = version,
            Description = "로컬 보관함 또는 설치 기록에 있는 MR2 패키지입니다.",
            Category = "내 라이브러리",
            HostRange = hostRange,
            InstallTarget = cached?.InstallTarget ?? installed?.InstallTarget ?? "cep-extension",
            Changelog = string.Empty,
            IsRemote = false,
            CachedPackage = cached,
            InstalledRecord = installed
        };

    private static PluginCard CreateDownloadCard(PluginCard card) => new()
    {
        Id = card.Id, Name = card.Name, Version = card.Version, Description = card.Description,
        Category = card.Category, HostRange = card.HostRange, InstallTarget = card.InstallTarget,
        Changelog = card.Changelog, IsRemote = true, PackageUrl = card.PackageUrl,
        Sha256 = card.Sha256, InstalledRecord = card.InstalledRecord
    };

    private async void PluginPrimary_Click(object sender, RoutedEventArgs e)
    {
        if (_packageActionInProgress || _updating || _refreshing ||
            sender is not FrameworkElement { Tag: PluginCard card } || !card.CanRunPrimaryAction) return;

        if (card.IsInstalled && !card.CanInstall && !card.CanDownload)
        {
            OpenInstalledPlugin(card);
            return;
        }

        _packageActionInProgress = true;
        RefreshCatalogButton.IsEnabled = PackagesList.IsEnabled = false;
        try
        {
            var package = card.IsDownloaded ? card.CachedPackage! : await DownloadPackageAsync(card);
            await InstallPackageAsync(card, package);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"패키지 준비 실패 · {ex.Message}";
            MessageBox.Show(this, ex.Message, "MR2 패키지", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _packageActionInProgress = false;
            RefreshCatalogButton.IsEnabled = PackagesList.IsEnabled = true;
        }
    }

    private void OpenInstalledPlugin(PluginCard card)
    {
        try
        {
            var record = card.InstalledRecord!;
            if (!Directory.Exists(record.TargetPath))
                throw new DirectoryNotFoundException("설치 기록에 있는 플러그인 폴더를 찾지 못했습니다.");

            var installations = _aeDiscovery.FindInstallations();
            var native = card.InstallTarget.Equals("ae-native-effect", StringComparison.OrdinalIgnoreCase);
            var target = native
                ? installations.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item.PluginInstallPath) &&
                    Path.GetFullPath(Path.Combine(item.PluginInstallPath, "MR2", card.Id)).Equals(
                        Path.TrimEndingDirectorySeparator(Path.GetFullPath(record.TargetPath)), StringComparison.OrdinalIgnoreCase))
                : AeTarget.SelectedItem as AeInstallation ?? installations.FirstOrDefault();
            if (target is null || !File.Exists(target.ExecutablePath))
                throw new FileNotFoundException("플러그인을 설치한 After Effects 버전을 찾지 못했습니다.");

            using var process = Process.Start(new ProcessStartInfo(target.ExecutablePath) { UseShellExecute = true });
            var menu = native ? "효과 및 사전 설정" : "창 → 확장 기능";
            StatusText.Text = $"After Effects의 {menu}에서 {card.Name}을(를) 여세요.";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"열기 실패 · {ex.Message}";
        }
    }

    private async Task<PluginPackage> DownloadPackageAsync(PluginCard card)
    {
        string? tempPath = null;
        try
        {
            StatusText.Text = $"{card.Name} {card.DisplayVersion} 패키지를 서버에서 받는 중...";
            var bytes = await _remoteCatalogService.DownloadPackageAsync(card.PackageUrl);
            var actualHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actualHash), Convert.FromHexString(card.Sha256)))
                throw new InvalidDataException("다운로드한 패키지의 SHA-256이 서버 카탈로그와 일치하지 않습니다.");

            tempPath = Path.Combine(Path.GetTempPath(), $"MR2-{Guid.NewGuid():N}.zip");
            await File.WriteAllBytesAsync(tempPath, bytes);
            var inspected = await Task.Run(() => _packageInspector.Inspect(tempPath));
            if (!inspected.Id.Equals(card.Id, StringComparison.OrdinalIgnoreCase) || inspected.Version != card.Version ||
                !inspected.InstallTarget.Equals(card.InstallTarget, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("패키지 ID, 버전 또는 설치 대상이 서버 카탈로그와 일치하지 않습니다.");

            var stored = await _catalog.ImportAsync(tempPath, inspected);
            await RefreshPluginCardsAsync();
            await TryWriteLogAsync("download", stored, "SUCCESS", "Verified package downloaded from the remote catalog.");
            return stored;
        }
        catch (Exception ex)
        {
            try { await _operationLogger.WriteAsync("download", ToPackage(card), "FAILED", ex.Message); } catch { }
            throw;
        }
        finally
        {
            if (tempPath is not null) try { File.Delete(tempPath); } catch { }
        }
    }

    private async Task InstallPackageAsync(PluginCard card, PluginPackage package)
    {
        try
        {
            if (card.IsRemote)
            {
                await using var archive = File.OpenRead(package.ArchivePath);
                var hash = await SHA256.HashDataAsync(archive);
                if (!CryptographicOperations.FixedTimeEquals(hash, Convert.FromHexString(card.Sha256)))
                {
                    var index = _packages.IndexOf(card);
                    if (index >= 0) _packages[index] = CreateDownloadCard(card);
                    throw new InvalidDataException("저장된 파일이 카탈로그와 다릅니다. 카드의 설치 또는 업데이트를 다시 눌러 주세요.");
                }
            }
            var inspected = await Task.Run(() => _packageInspector.Inspect(package.ArchivePath));
            var compatibilityIssue = _aeDiscovery.GetCompatibilityIssue(inspected);
            if (compatibilityIssue is not null) throw new InvalidOperationException(compatibilityIssue);
            var selectedExe = (AeTarget.SelectedItem as AeInstallation)?.ExecutablePath;
            var target = _installationManager.GetTargetPath(inspected, selectedExe);
            var legacy = InstallationManager.CheckNativeTarget(inspected, target, card.InstalledRecord);
            var permissionNote = package.InstallTarget.Equals("ae-native-effect", StringComparison.OrdinalIgnoreCase)
                ? "\n\nAfter Effects 플러그인 폴더에 쓰기 권한이 필요합니다. 권한 오류가 나면 MR2 Hub를 관리자 권한으로 다시 실행하세요."
                : string.Empty;
            var prompt = $"{package.Name} {package.Version}을(를) 설치합니다.\n\n대상 폴더: {target}\n\n기존 설치 폴더는 백업한 뒤 MR2 전용 폴더만 교체합니다. CEP 보안 설정은 변경하지 않습니다.{permissionNote}\n\n계속할까요?";
            if (legacy != null)
                prompt = $"동일한 Shimmer 효과를 발견했습니다. 기존 파일을 백업하고 허브 전용 폴더로 옮길까요?\n\n기존 파일: {legacy}\n설치 폴더: {target}{permissionNote}";
            if (MessageBox.Show(this, prompt, "MR2 플러그인 설치", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                StatusText.Text = $"{package.Name} 설치를 취소했습니다.";
                return;
            }
            StatusText.Text = "AE 실행 여부를 확인하고 플러그인을 설치하는 중...";
            var record = await _installationManager.InstallAsync(package, selectedExe, legacy);
            await RefreshPluginCardsAsync();
            StatusText.Text = $"설치 완료 · {package.Name} {record.Version} · 백업: {record.BackupPath}";
            await TryWriteLogAsync("install", package, "SUCCESS", "Package installed.", record.TargetPath, record.BackupPath);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"설치 실패 · {ex.Message}";
            try { await _operationLogger.WriteAsync("install", package, "FAILED", ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "MR2 플러그인 설치", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void RemovePackage_Click(object sender, RoutedEventArgs e)
    {
        if (_packageActionInProgress || _updating || _refreshing ||
            sender is not FrameworkElement { Tag: PluginCard card } || card.InstalledRecord is null) return;
        _packageActionInProgress = true;
        PackagesList.IsEnabled = false;
        try
        {
            var record = card.InstalledRecord;
            var prompt = $"{card.Name}을(를) 제거합니다.\n\n제거한 MR2 전용 폴더는 백업으로 보관합니다.\n대상: {record.TargetPath}\n\n계속할까요?";
            if (MessageBox.Show(this, prompt, "MR2 플러그인 제거", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            StatusText.Text = "AE 실행 여부를 확인하고 플러그인을 제거하는 중...";
            var backup = await _installationManager.UninstallAsync(card.Id);
            await RefreshPluginCardsAsync();
            StatusText.Text = $"제거 완료 · 설치 백업 보관: {backup}";
            if (card.CachedPackage is not null)
                await TryWriteLogAsync("uninstall", card.CachedPackage, "SUCCESS", "Package removed; installation backup retained.", record.TargetPath, backup);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"제거 실패 · {ex.Message}";
            MessageBox.Show(this, ex.Message, "MR2 플러그인 제거", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        finally
        {
            _packageActionInProgress = false;
            PackagesList.IsEnabled = true;
        }
    }

    private static PluginPackage ToPackage(PluginCard card) => new()
    {
        Id = card.Id,
        Name = card.Name,
        Version = card.Version,
        HostRange = card.HostRange,
        InstallTarget = card.InstallTarget,
        Status = card.StatusLabel,
        ArchivePath = card.CachedPackage?.ArchivePath ?? string.Empty,
        ImportedAtUtc = DateTime.UtcNow
    };

    private async Task<bool> TryWriteLogAsync(string operation, PluginPackage package, string result, string message, string? target = null, string? backup = null)
    {
        try
        {
            await _operationLogger.WriteAsync(operation, package, result, message, target, backup);
            return true;
        }
        catch { return false; }
    }
}
