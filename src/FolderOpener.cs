using System.Diagnostics;

namespace ClaudeHistory;

/// <summary>
/// 디렉터리를 여는 실행 정보를 만든다.
/// "시작" 메뉴에 TinyExplorer 가 등록돼 있고 PATH 에서 texp 를 찾으면 "texp [경로]" 로,
/// 아니면 Windows 탐색기로 연다.
/// </summary>
internal static class FolderOpener
{
    private const string ShortcutName = "TinyExplorer.lnk";
    private const string TexpCommand = "texp";

    /// <summary>
    /// 파일이 있는 디렉터리를 여는 실행 정보. 탐색기로 열 때는 그 파일을 선택한 상태로 연다
    /// (texp 는 디렉터리만 받으므로 파일이 있는 디렉터리를 연다).
    /// 파일이 없으면 디렉터리를 열고, 디렉터리도 없으면 null.
    /// </summary>
    public static ProcessStartInfo? ForFile(string path)
    {
        if (File.Exists(path))
        {
            var dir = Path.GetDirectoryName(path);
            if (dir != null && FindTexp() is { } texp) return TexpStartInfo(texp, dir);
            return new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") { UseShellExecute = true };
        }
        return Path.GetDirectoryName(path) is { } parent && Directory.Exists(parent) ? ForDirectory(parent) : null;
    }

    /// <summary>디렉터리를 여는 실행 정보.</summary>
    public static ProcessStartInfo ForDirectory(string dir)
    {
        if (FindTexp() is { } texp) return TexpStartInfo(texp, dir);
        // 루트 "C:\" 처럼 끝에 \ 가 있으면 닫는 따옴표가 이스케이프되지 않게 \ 를 하나 더 붙인다.
        var arg = dir.EndsWith('\\') ? dir + "\\" : dir;
        return new ProcessStartInfo("explorer.exe", $"\"{arg}\"") { UseShellExecute = true };
    }

    /// <summary>TinyExplorer 가 "시작" 메뉴에 등록돼 있으면 PATH 에서 찾은 texp 의 전체 경로, 아니면 null.</summary>
    private static string? FindTexp() => IsTinyExplorerRegistered() ? FindOnPath(TexpCommand) : null;

    /// <summary>사용자 또는 모든 사용자의 "시작" 메뉴 프로그램 폴더(하위 폴더 포함)에 TinyExplorer 바로 가기가 있는지.</summary>
    private static bool IsTinyExplorerRegistered()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var dir = Environment.GetFolderPath(folder);
            if (dir.Length == 0 || !Directory.Exists(dir)) continue;
            try
            {
                if (Directory.EnumerateFiles(dir, ShortcutName, options).Any()) return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 읽을 수 없는 폴더는 건너뛴다.
            }
        }
        return false;
    }

    /// <summary>명령 창에서 이름만 입력했을 때처럼 PATH 와 PATHEXT 로 실행 파일을 찾는다.</summary>
    private static string? FindOnPath(string name)
    {
        var exts = (Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var d in dirs)
        {
            foreach (var ext in exts)
            {
                try
                {
                    var candidate = Path.Combine(d.Trim('"'), name + ext);
                    if (File.Exists(candidate)) return candidate;
                }
                catch (ArgumentException)
                {
                    // PATH 에 잘못된 항목이 있으면 건너뛴다.
                }
            }
        }
        return null;
    }

    /// <summary>
    /// "texp [경로]" 실행 정보. 배치 파일이면 cmd.exe 로 콘솔 창 없이 실행한다.
    /// 배치 파일의 %~1 은 \" 를 이스케이프로 보지 않으므로 "C:\" 같은 경로도 그대로 따옴표로 감싼다.
    /// </summary>
    private static ProcessStartInfo TexpStartInfo(string texp, string dir)
    {
        var ext = Path.GetExtension(texp);
        if (ext.Equals(".bat", StringComparison.OrdinalIgnoreCase) || ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase))
        {
            return new ProcessStartInfo("cmd.exe", $"/d /c \"\"{texp}\" \"{dir}\"\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
        }
        var arg = dir.EndsWith('\\') ? dir + "\\" : dir;
        return new ProcessStartInfo(texp, $"\"{arg}\"") { UseShellExecute = false };
    }
}
