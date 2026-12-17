namespace ClaudeHistory;

/// <summary>
/// 앱 옵션. %APPDATA%\ClaudeHistory\options.txt 에 "이름=값" 형식으로 한 줄에 하나씩 저장한다.
/// </summary>
internal static class AppOptions
{
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeHistory", "options.txt");

    private const string BackupKey = "backup-on-change";

    private const string DarkThemeKey = "dark-theme";

    private static bool? _backupOnChange;
    private static bool? _darkTheme;

    /// <summary>다크 테마로 표시할지. 기본값 false.</summary>
    public static bool DarkTheme
    {
        get => _darkTheme ??= Read(DarkThemeKey) is "1" or "true";
        set
        {
            _darkTheme = value;
            Write(DarkThemeKey, value ? "1" : "0");
        }
    }

    /// <summary>
    /// 파일에서 항목을 삭제하는 등 파일을 바꾸기 전에 원본을 "[파일].bak" 으로 복사해 둘지. 기본값 false.
    /// </summary>
    public static bool BackupOnChange
    {
        get => _backupOnChange ??= Read(BackupKey) is "1" or "true";
        set
        {
            _backupOnChange = value;
            Write(BackupKey, value ? "1" : "0");
        }
    }

    /// <summary>BackupOnChange 가 켜져 있으면 path 를 path.bak 으로 복사한다.</summary>
    public static void BackupIfEnabled(string path)
    {
        if (BackupOnChange) File.Copy(path, path + ".bak", overwrite: true);
    }

    private static Dictionary<string, string> ReadAll()
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(StorePath)) return values;
            foreach (var line in File.ReadAllLines(StorePath))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) values[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 못 읽으면 기본값을 쓴다.
        }
        return values;
    }

    private static string? Read(string key) => ReadAll().GetValueOrDefault(key);

    private static void Write(string key, string value)
    {
        var values = ReadAll();
        values[key] = value;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
            File.WriteAllLines(StorePath, values.Select(kv => $"{kv.Key}={kv.Value}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 저장하지 못해도 이번 실행 동안은 바뀐 값을 쓴다.
        }
    }
}
