using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace ClaudeHistory;

/// <summary>GitHub Releases 의 릴리스 1건</summary>
public sealed record ReleaseInfo(string Tag, Version Version, string PageUrl, string Notes, IReadOnlyList<ReleaseAsset> Assets)
{
    public ReleaseAsset? FindAsset(string suffix) =>
        Assets.FirstOrDefault(a => a.Name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
}

public sealed record ReleaseAsset(string Name, string DownloadUrl, long Size);

/// <summary>
/// GitHub Releases 에서 최신 버전을 찾아 내려받고 설치한다.
/// <list type="bullet">
/// <item>msix 로 설치된 경우: msix 를 받아 앱 설치 관리자로 연다 (서명 인증서를 신뢰하지 않으면 먼저 설치).</item>
/// <item>zip 으로 설치된 경우: zip 을 받아 풀고, 이 프로그램이 끝난 뒤 실행 폴더에 덮어쓰고 다시 실행하는 스크립트를 띄운다.</item>
/// </list>
/// </summary>
public static class Updater
{
    public const string Repository = "stjeong/ClaudeHistory";
    public static string ReleasesPage => $"https://github.com/{Repository}/releases";

    private const string AssetSuffixZip = "-win-x64.zip";
    private const string AssetSuffixMsix = "-win-x64.msix";
    private const string AssetSuffixCer = ".cer";

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        // GitHub API 는 User-Agent 가 없으면 거부한다.
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("ClaudeHistory-Updater", CurrentVersion.ToString()));
        return http;
    }

    /// <summary>실행 중인 프로그램의 버전 (네 자리)</summary>
    public static Version CurrentVersion => Normalize(Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0));

    /// <summary>화면에 보여줄 버전: 1.0.1.0 → "1.0.1" (네 번째 자리가 0 이면 생략)</summary>
    public static string FormatVersion(Version v) => v.Revision > 0 ? v.ToString() : v.ToString(3);

    /// <summary>msix 패키지로 설치돼 실행 중인지</summary>
    public static bool IsPackaged
    {
        get
        {
            int length = 0;
            // 패키지가 아니면 APPMODEL_ERROR_NO_PACKAGE(15700), 패키지면 버퍼 부족(122)
            return GetCurrentPackageFullName(ref length, null) != APPMODEL_ERROR_NO_PACKAGE;
        }
    }

    /// <summary>설치 방식에 맞는 업데이트 파일 이름 끝부분</summary>
    public static string InstallerSuffix => IsPackaged ? AssetSuffixMsix : AssetSuffixZip;

    /// <summary>최신 릴리스 정보를 가져온다.</summary>
    public static async Task<ReleaseInfo> GetLatestReleaseAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repository}/releases/latest");
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var res = await Http.SendAsync(req, ct);
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new InvalidOperationException("아직 공개된 릴리스가 없습니다.");
        res.EnsureSuccessStatusCode();

        await using var stream = await res.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        var root = doc.RootElement;

        var tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            throw new InvalidOperationException($"릴리스 태그에서 버전을 읽을 수 없습니다: {tag}");

        var assets = new List<ReleaseAsset>();
        foreach (var a in root.GetProperty("assets").EnumerateArray())
        {
            assets.Add(new ReleaseAsset(
                a.GetProperty("name").GetString() ?? "",
                a.GetProperty("browser_download_url").GetString() ?? "",
                a.TryGetProperty("size", out var size) ? size.GetInt64() : 0));
        }

        return new ReleaseInfo(
            tag, Normalize(version),
            root.TryGetProperty("html_url", out var url) ? url.GetString() ?? ReleasesPage : ReleasesPage,
            root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "",
            assets);
    }

    /// <summary>파일을 내려받는다. progress 에는 0~1 (크기를 모르면 -1) 을 알린다.</summary>
    public static async Task DownloadAsync(ReleaseAsset asset, string path, IProgress<double>? progress, CancellationToken ct)
    {
        using var res = await Http.GetAsync(asset.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        res.EnsureSuccessStatusCode();
        long total = res.Content.Headers.ContentLength ?? asset.Size;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".part";
        await using (var src = await res.Content.ReadAsStreamAsync(ct))
        await using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[81920];
            long done = 0;
            int read;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                progress?.Report(total > 0 ? (double)done / total : -1);
            }
        }
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>업데이트 파일을 내려받을 폴더 (%TEMP%\ClaudeHistory\update\&lt;버전&gt;)</summary>
    public static string GetWorkDirectory(ReleaseInfo release)
    {
        var dir = Path.Combine(Path.GetTempPath(), "ClaudeHistory", "update", release.Version.ToString());
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        Directory.CreateDirectory(dir);
        return dir;
    }

    // ───────────── zip 설치본 ─────────────

    /// <summary>실행 폴더에 파일을 쓸 수 있는지 (Program Files 등에 두었으면 false)</summary>
    public static bool CanWriteAppDirectory()
    {
        try
        {
            var probe = Path.Combine(AppContext.BaseDirectory, $".update-check-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 내려받은 zip 을 풀고, 이 프로세스가 끝나면 실행 폴더에 덮어쓴 뒤 다시 실행하는 스크립트를 띄운다.
    /// 호출한 쪽은 바로 프로그램을 끝내야 한다.
    /// </summary>
    public static void StartZipUpdate(string zipPath, string workDir)
    {
        var extractDir = Path.Combine(workDir, "files");
        ZipFile.ExtractToDirectory(zipPath, extractDir, overwriteFiles: true);
        var exeName = Path.GetFileName(Environment.ProcessPath ?? Application.ExecutablePath);
        if (!File.Exists(Path.Combine(extractDir, exeName)))
            throw new InvalidOperationException($"내려받은 zip 에 {exeName} 이 없습니다.");

        var script = Path.Combine(workDir, "apply-update.ps1");
        // Windows PowerShell 5.1 이 한글을 바르게 읽도록 BOM 을 붙인다.
        File.WriteAllText(script, ApplyScript, new UTF8Encoding(true));

        var target = AppContext.BaseDirectory.TrimEnd('\\');
        var psi = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workDir,
        };
        foreach (var arg in new[]
                 {
                     "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", script,
                     "-ProcessId", Environment.ProcessId.ToString(),
                     "-Source", extractDir, "-Target", target, "-Exe", Path.Combine(target, exeName),
                 })
            psi.ArgumentList.Add(arg);
        Process.Start(psi)?.Dispose();
    }

    // 이 프로그램이 끝나길 기다렸다가 파일을 덮어쓰고 다시 실행한다.
    // 파일이 아직 잠겨 있을 수 있으므로 몇 번 다시 시도하고, 끝내 실패하면 알린다.
    private const string ApplyScript = """
        param([int] $ProcessId, [string] $Source, [string] $Target, [string] $Exe)
        $ErrorActionPreference = 'Stop'
        try { Wait-Process -Id $ProcessId -Timeout 60 } catch { }

        $lastError = $null
        for ($i = 0; $i -lt 20; $i++) {
            try {
                Copy-Item -Path (Join-Path $Source '*') -Destination $Target -Recurse -Force
                $lastError = $null
                break
            } catch {
                $lastError = $_
                Start-Sleep -Milliseconds 500
            }
        }

        if ($lastError) {
            Add-Type -AssemblyName System.Windows.Forms
            [System.Windows.Forms.MessageBox]::Show(
                "업데이트 파일을 복사하지 못했습니다.`n$($lastError.Exception.Message)`n`n내려받은 파일: $Source",
                'Claude History 업데이트', 'OK', 'Error') | Out-Null
        }
        Start-Process -FilePath $Exe
        """;

    // ───────────── msix 설치본 ─────────────

    /// <summary>인증서가 로컬 컴퓨터의 "신뢰할 수 있는 사용자" 저장소에 있는지</summary>
    public static bool IsCertificateTrusted(string cerPath)
    {
        using var cert = X509CertificateLoader.LoadCertificateFromFile(cerPath);
        using var store = new X509Store(StoreName.TrustedPeople, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        return store.Certificates.Find(X509FindType.FindByThumbprint, cert.Thumbprint, validOnly: false).Count > 0;
    }

    /// <summary>
    /// 인증서를 로컬 컴퓨터의 "신뢰할 수 있는 사용자" 저장소에 설치한다 (관리자 권한 요청).
    /// </summary>
    /// <returns>설치했으면 true, 사용자가 권한 요청을 거절했으면 false</returns>
    public static bool InstallCertificate(string cerPath)
    {
        var psi = new ProcessStartInfo("certutil.exe")
        {
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
            Arguments = $"-addstore TrustedPeople \"{cerPath}\"",
        };
        try
        {
            using var p = Process.Start(psi);
            p?.WaitForExit();
            if (p is { ExitCode: not 0 })
                throw new InvalidOperationException($"인증서를 설치하지 못했습니다 (certutil 종료 코드 {p.ExitCode}).");
            return true;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_CANCELLED)
        {
            return false;
        }
    }

    /// <summary>msix 를 앱 설치 관리자로 연다. 호출한 쪽은 바로 프로그램을 끝내야 한다.</summary>
    public static void StartMsixInstall(string msixPath) =>
        Process.Start(new ProcessStartInfo(msixPath) { UseShellExecute = true })?.Dispose();

    // ───────────── helpers ─────────────

    /// <summary>1.2.3 처럼 빠진 자리를 0 으로 채워 네 자리 버전으로 만든다 (비교용).</summary>
    private static Version Normalize(Version v) =>
        new(v.Major, v.Minor, Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

    private const int APPMODEL_ERROR_NO_PACKAGE = 15700;
    private const int ERROR_CANCELLED = 1223;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetCurrentPackageFullName(ref int packageFullNameLength, StringBuilder? packageFullName);
}
