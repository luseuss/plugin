using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Windows;
using Microsoft.Win32;
using MR2Hub.Models;
using MR2Hub.Services;

namespace MR2Hub;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<PluginPackage> _packages = [];
    private readonly AeDiscoveryService _aeDiscovery = new();
    private readonly PackageInspector _packageInspector = new();
    private readonly PackageCatalog _catalog = new();
    private readonly InstallationManager _installationManager = new();
    private readonly OperationLogger _operationLogger = new();
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(45) };
    private const string ShimmerPackageUrl = "https://raw.githubusercontent.com/luseuss/plugin/cd74b7b5cd4a0932ce6990a4813b9f629d574e72/MR2Hub/packages/dev/MR2-Shimmer-0.1.0.zip";
    private const string ShimmerPackageSha256 = "cbb29fb851ec25878787361646dd84d932593e7282095e03e3fe9828e01c055d";

    public MainWindow()
    {
        InitializeComponent();
        PackagesGrid.ItemsSource = _packages;
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var installations = _aeDiscovery.FindInstallations();
            AeInstallationsList.ItemsSource = installations;
            AeCountText.Text = installations.Count.ToString();
            AeEmptyText.Visibility = installations.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            var saved = await _catalog.LoadAsync();
            var installed = await _installationManager.LoadRecordsAsync();
            foreach (var package in saved)
                _packages.Add(CopyWithStatus(package, installed.Any(p => p.Id == package.Id && p.Version == package.Version) ? "설치됨" : (installed.Any(p => p.Id == package.Id) ? "업데이트 가능" : package.Status)));
            PackageCountText.Text = _packages.Count.ToString();
        }
        catch (Exception ex)
        {
            StatusText.Text = $"초기화 중 오류: {ex.Message}";
        }
    }


    private async void DownloadMr2Shimmer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StatusText.Text = "MR2 Shimmer 다운로드 중...";
            var bytes = await Http.GetByteArrayAsync(ShimmerPackageUrl);
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(hash), Convert.FromHexString(ShimmerPackageSha256)))
                throw new InvalidDataException("다운로드한 MR2 Shimmer의 SHA-256이 일치하지 않습니다.");

            var temp = Path.Combine(Path.GetTempPath(), $"MR2-Shimmer-{Guid.NewGuid():N}.zip");
            await File.WriteAllBytesAsync(temp, bytes);
            try
            {
                var package = await Task.Run(() => _packageInspector.Inspect(temp));
                if (package.Id != "mr2.shimmer" || package.Version != "0.1.0")
                    throw new InvalidDataException("MR2 Shimmer 패키지 ID 또는 버전이 예상과 다릅니다.");

                var stored = await _catalog.ImportAsync(temp, package);
                var existing = _packages.FirstOrDefault(p => p.Id == stored.Id && p.Version == stored.Version);
                if (existing is not null) _packages.Remove(existing);
                var installed = await _installationManager.LoadRecordsAsync();
                _packages.Add(CopyWithStatus(stored, installed.Any(p => p.Id == stored.Id && p.Version == stored.Version) ? "설치됨" : (installed.Any(p => p.Id == stored.Id) ? "업데이트 가능" : "다운로드됨")));
                PackageCountText.Text = _packages.Count.ToString();
                StatusText.Text = "다운로드 및 검사 완료 · MR2 Shimmer 0.1.0 · 플러그인이 보관함에 추가되었습니다.";
                await TryWriteLogAsync("download-plugin", stored, "SUCCESS", "MR2 Shimmer package downloaded and validated.");
            }
            finally { try { File.Delete(temp); } catch { } }
        }
        catch (Exception ex)
        {
            StatusText.Text = $"MR2 Shimmer 다운로드 실패 · {ex.Message}";
            MessageBox.Show(this, ex.Message, "MR2 Shimmer", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void ImportPackage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "MR2 플러그인 ZIP 선택",
            Filter = "플러그인 ZIP (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            StatusText.Text = "ZIP manifest, 경로 및 SHA-256 검사 중...";
            var package = await Task.Run(() => _packageInspector.Inspect(dialog.FileName));
            var stored = await _catalog.ImportAsync(dialog.FileName, package);
            var existing = _packages.FirstOrDefault(p => p.Id == stored.Id && p.Version == stored.Version);
            if (existing is not null)
                _packages.Remove(existing);
            var installed = await _installationManager.LoadRecordsAsync();
            stored = CopyWithStatus(stored, installed.Any(p => p.Id == stored.Id) ? "설치됨" : stored.Status);
            _packages.Add(stored);
            PackageCountText.Text = _packages.Count.ToString();
            StatusText.Text = $"검사 통과 · {stored.Name} {stored.Version} · 로컬 패키지 보관함에 추가됨. 설치 대상: {stored.InstallTarget}";
            if (!await TryWriteLogAsync("import", stored, "SUCCESS", "Package validated and added to the local catalog."))
                StatusText.Text += " · 로그 파일 저장 실패";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"패키지 검사 실패 · {ex.Message}";
            try { await _operationLogger.WriteAsync("import", new PluginPackage { Id = "mr2.unknown", Name = "Unknown package", Version = "0.0.0", HostRange = string.Empty, InstallTarget = string.Empty, Status = "failed", ArchivePath = dialog.FileName }, "FAILED", ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "MR2 패키지 검사 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void InstallPackage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PluginPackage package })
        {
            PackagesGrid.SelectedItem = package;
            InstallSelected_Click(sender, e);
        }
    }

    private void RemovePackage_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: PluginPackage package })
        {
            PackagesGrid.SelectedItem = package;
            RemoveSelected_Click(sender, e);
        }
    }

    private async void InstallSelected_Click(object sender, RoutedEventArgs e)
    {
        if (PackagesGrid.SelectedItem is not PluginPackage package)
        {
            MessageBox.Show(this, "먼저 설치할 MR2 패키지를 선택하세요.", "MR2 Plugin Hub", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var inspected = await Task.Run(() => _packageInspector.Inspect(package.ArchivePath));
            var compatibilityIssue = _aeDiscovery.GetCompatibilityIssue(inspected);
            if (compatibilityIssue is not null) throw new InvalidOperationException(compatibilityIssue);

            var target = _installationManager.GetTargetPath(package);
            var prompt = $"{package.Name} {package.Version}을(를) 설치합니다.\n\n대상 폴더: {target}\n\n기존 폴더가 있으면 MR2 Hub 백업에 복사한 뒤 해당 MR2 전용 폴더만 교체합니다. After Effects와 CEP 보안 설정은 변경하지 않습니다.\n\n계속할까요?";
            if (MessageBox.Show(this, prompt, "설치 확인", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            StatusText.Text = "AE 실행 여부를 확인하고 패키지를 설치하는 중...";
            var record = await _installationManager.InstallAsync(package);
            ReplacePackage(package, "설치됨");
            StatusText.Text = $"설치 완료 · {package.Name} {record.Version} · 백업: {record.BackupPath}";
            if (!await TryWriteLogAsync("install", package, "SUCCESS", "Package installed.", record.TargetPath, record.BackupPath))
                StatusText.Text += " · 로그 파일 저장 실패";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"설치 중단 · {ex.Message}";
            try { await _operationLogger.WriteAsync("install", package, "FAILED", ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "설치 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private async void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        if (PackagesGrid.SelectedItem is not PluginPackage package)
        {
            MessageBox.Show(this, "먼저 제거할 MR2 패키지를 선택하세요.", "MR2 Plugin Hub", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var record = (await _installationManager.LoadRecordsAsync()).FirstOrDefault(p => p.Id == package.Id);
            if (record is null) throw new InvalidOperationException("MR2 Hub 설치 기록이 없습니다.");
            var prompt = $"{package.Name}을(를) 제거합니다.\n\n제거한 폴더는 복구할 수 있도록 MR2 Hub 백업에 보관합니다.\n대상: {record.TargetPath}\n\n계속할까요?";
            if (MessageBox.Show(this, prompt, "제거 확인", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            StatusText.Text = "AE 실행 여부를 확인하고 패키지를 제거하는 중...";
            var backup = await _installationManager.UninstallAsync(package.Id);
            ReplacePackage(package, "검사 통과");
            StatusText.Text = $"제거 완료 · 백업 보관: {backup}";
            if (!await TryWriteLogAsync("uninstall", package, "SUCCESS", "Package removed and retained in the backup folder.", record.TargetPath, backup))
                StatusText.Text += " · 로그 파일 저장 실패";
        }
        catch (Exception ex)
        {
            StatusText.Text = $"제거 중단 · {ex.Message}";
            try { await _operationLogger.WriteAsync("uninstall", package, "FAILED", ex.Message); } catch { }
            MessageBox.Show(this, ex.Message, "제거 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static PluginPackage CopyWithStatus(PluginPackage package, string status) => new()
    {
        Id = package.Id,
        Name = package.Name,
        Version = package.Version,
        HostRange = package.HostRange,
        HostMinimumVersion = package.HostMinimumVersion,
        HostMaximumVersion = package.HostMaximumVersion,
        InstallTarget = package.InstallTarget,
        Status = status,
        ArchivePath = package.ArchivePath,
        ImportedAtUtc = package.ImportedAtUtc
    };

    private void ReplacePackage(PluginPackage package, string status)
    {
        var index = _packages.IndexOf(package);
        if (index >= 0) _packages[index] = CopyWithStatus(package, status);
    }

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
