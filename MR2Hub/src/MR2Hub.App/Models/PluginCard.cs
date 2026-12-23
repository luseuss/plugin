namespace MR2Hub.Models;

public sealed class PluginCard
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string Description { get; init; }
    public required string Category { get; init; }
    public required string HostRange { get; init; }
    public required string InstallTarget { get; init; }
    public required string Changelog { get; init; }
    public required bool IsRemote { get; init; }
    public string PackageUrl { get; init; } = string.Empty;
    public string Sha256 { get; init; } = string.Empty;
    public PluginPackage? CachedPackage { get; init; }
    public InstalledPackageRecord? InstalledRecord { get; init; }

    public string InstallActionLabel => IsUpdateAvailable ? "업데이트 설치" : "설치";
    public string KindLabel => InstallTarget switch
    {
        "ae-native-effect" => "레이어 효과 · AEX",
        "cep-extension" => "확장 패널 · CEP",
        _ => Category
    };
    public string DisplayVersion => $"v{Version}";
    public string InstalledVersionLabel => InstalledRecord is null ? "허브 설치 기록 없음" : $"설치됨 v{InstalledRecord.Version}";
    public bool IsInstalled => InstalledRecord is not null;
    public bool IsCurrentVersionInstalled => InstalledRecord is not null && CompareVersion(InstalledRecord.Version, Version) == 0;
    public bool IsUpdateAvailable => IsInstalled && IsRemote && CompareVersion(InstalledRecord!.Version, Version) < 0;
    public bool IsDownloaded => CachedPackage?.Version == Version && CachedPackage is not null && File.Exists(CachedPackage.ArchivePath);
    public bool CanDownload => IsRemote && !IsDownloaded && (InstalledRecord is null || IsUpdateAvailable);
    public bool CanInstall => IsDownloaded && (InstalledRecord is null || CompareVersion(InstalledRecord.Version, Version) < 0);
    public bool CanRemove => IsInstalled;
    public bool CanRunPrimaryAction => CanInstall || CanDownload || IsInstalled;
    public string PrimaryActionLabel => IsInstalled
        ? (CanInstall || CanDownload ? "업데이트" : "열기")
        : "설치";
    public string PrimaryActionHint => PrimaryActionLabel == "열기" ? "After Effects 실행" : "패키지 확인 후 설치";
    public string StatusLabel => IsCurrentVersionInstalled ? "최신 버전 설치됨" : IsUpdateAvailable ? "업데이트 있음" : IsInstalled ? "설치됨" : IsDownloaded ? "설치 준비됨" : IsRemote ? "설치 가능" : "로컬 패키지";
    public string DownloadActionLabel => IsUpdateAvailable ? "업데이트 받기" : IsDownloaded ? "최신" : "다운로드";

    private static int CompareVersion(string current, string candidate)
    {
        var currentValid = System.Version.TryParse(current, out var currentVersion);
        var candidateValid = System.Version.TryParse(candidate, out var candidateVersion);
        if (currentValid && candidateValid) return currentVersion!.CompareTo(candidateVersion);
        return string.Compare(current, candidate, StringComparison.OrdinalIgnoreCase);
    }
}
