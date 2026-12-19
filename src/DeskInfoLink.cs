using System.Diagnostics;

namespace ClaudeHistory;

/// <summary>
/// "시작" 메뉴에 DeskInfo 가 등록돼 있으면, 실행 중에 이 프로세스를 DeskInfo 에 알린다.
/// 시작할 때 "DeskInfo.exe --add-program ClaudeHistory [pid]", 끝날 때 "DeskInfo.exe --del-program [pid]".
/// </summary>
internal static class DeskInfoLink
{
    private const string ProgramName = "ClaudeHistory";
    private const string ShortcutName = "DeskInfo.lnk";
    private const string ExeName = "DeskInfo.exe";

    private static Task<string?>? _find;

    /// <summary>프로그램 시작 시 호출. "시작" 메뉴를 뒤지는 동안 창이 늦게 뜨지 않도록 백그라운드에서 처리한다.</summary>
    public static void Register()
    {
        _find = Task.Run(() =>
        {
            var exe = FindDeskInfo();
            if (exe != null) Run(exe, $"--add-program {ProgramName} {Environment.ProcessId}");
            return exe;
        });
    }

    /// <summary>프로그램 종료 시 호출. 시작할 때 등록한 경우에만 해제한다.</summary>
    public static void Unregister()
    {
        try
        {
            // 시작 직후 바로 끝나는 경우에도 등록을 마친 뒤 해제하도록 잠시 기다린다.
            if (_find is { } find && find.Wait(TimeSpan.FromSeconds(3)) && find.Result is { } exe)
                Run(exe, $"--del-program {Environment.ProcessId}");
        }
        catch (AggregateException)
        {
            // 찾는 중 오류가 났으면 등록도 하지 않았다.
        }
    }

    /// <summary>"시작" 메뉴의 DeskInfo 바로 가기가 가리키는 실행 파일. 대상을 읽을 수 없으면 PATH 에서 찾는다.</summary>
    private static string? FindDeskInfo()
    {
        var shortcut = FindShortcut();
        if (shortcut == null) return null;
        var target = ShortcutTarget(shortcut);
        if (target != null && File.Exists(target)) return target;
        return FindOnPath(ExeName);
    }

    /// <summary>사용자 또는 모든 사용자의 "시작" 메뉴 프로그램 폴더(하위 폴더 포함)에서 DeskInfo 바로 가기를 찾는다.</summary>
    private static string? FindShortcut()
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MatchCasing = MatchCasing.CaseInsensitive };
        foreach (var folder in new[] { Environment.SpecialFolder.Programs, Environment.SpecialFolder.CommonPrograms })
        {
            var dir = Environment.GetFolderPath(folder);
            if (dir.Length == 0 || !Directory.Exists(dir)) continue;
            try
            {
                if (Directory.EnumerateFiles(dir, ShortcutName, options).FirstOrDefault() is { } found) return found;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 읽을 수 없는 폴더는 건너뛴다.
            }
        }
        return null;
    }

    /// <summary>바로 가기(.lnk)의 대상 경로. 읽지 못하면 null.</summary>
    private static string? ShortcutTarget(string lnk)
    {
        try
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) return null;
            dynamic shell = Activator.CreateInstance(type)!;
            try
            {
                string target = shell.CreateShortcut(lnk).TargetPath;
                return string.IsNullOrWhiteSpace(target) ? null : Environment.ExpandEnvironmentVariables(target);
            }
            finally
            {
                System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
            }
        }
        catch (Exception)
        {
            // COM 을 쓸 수 없는 환경이면 PATH 로 대신 찾는다.
            return null;
        }
    }

    private static string? FindOnPath(string fileName)
    {
        foreach (var d in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var candidate = Path.Combine(d.Trim('"'), fileName);
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException)
            {
                // PATH 에 잘못된 항목이 있으면 건너뛴다.
            }
        }
        return null;
    }

    /// <summary>DeskInfo 를 실행만 하고 기다리지 않는다 (DeskInfo 가 떠 있지 않으면 그 프로세스가 계속 실행될 수 있다).</summary>
    private static void Run(string exe, string arguments)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, arguments)
            {
                UseShellExecute = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
            });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            // DeskInfo 를 실행하지 못해도 이 프로그램은 그대로 동작한다.
        }
    }
}
