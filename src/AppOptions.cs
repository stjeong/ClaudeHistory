namespace ClaudeHistory;

/// <summary>
/// 앱 옵션. %APPDATA%\ClaudeHistory\options.txt 에 "이름=값" 형식으로 한 줄에 하나씩 저장한다.
/// </summary>
internal static class AppOptions
{
    private static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeHistory", "options.txt");

    private const string BackupKey = "backup-on-change";

    private const string ThemeKey = "theme";
    private const string OldDarkThemeKey = "dark-theme";   // 1.0.28 까지의 "다크 테마" 체크 옵션
    private const string DeskInfoDarkKey = "deskinfo-dark";

    private static bool? _backupOnChange;
    private static ThemeMode? _theme;
    private static bool? _deskInfoDark;

    /// <summary>
    /// "보기 > 테마" 선택. 기본값 Default (DeskInfo 의 설정을 따른다).
    /// 예전 "다크 테마" 옵션을 켜 두었으면 Dark 로 시작한다.
    /// </summary>
    public static ThemeMode Theme
    {
        get => _theme ??= Read(ThemeKey)?.ToLowerInvariant() switch
        {
            "light" => ThemeMode.Light,
            "dark" => ThemeMode.Dark,
            "default" => ThemeMode.Default,
            _ => Read(OldDarkThemeKey) is "1" or "true" ? ThemeMode.Dark : ThemeMode.Default,
        };
        set
        {
            _theme = value;
            Write(ThemeKey, value.ToString().ToLowerInvariant());
        }
    }

    /// <summary>
    /// DeskInfo 가 마지막으로 알려 준 테마가 다크인지. "기본" 테마일 때 DeskInfo 의 답을 받기 전까지
    /// 이 값으로 시작해, 시작하자마자 테마가 바뀌며 깜박이는 일을 줄인다.
    /// </summary>
    public static bool DeskInfoDark
    {
        get => _deskInfoDark ??= Read(DeskInfoDarkKey) is "1" or "true";
        set
        {
            if (_deskInfoDark == value) return;
            _deskInfoDark = value;
            Write(DeskInfoDarkKey, value ? "1" : "0");
        }
    }

    /// <summary>지금 설정으로 다크 테마를 쓸지.</summary>
    public static bool UseDarkTheme => Theme switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => DeskInfoDark,
    };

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

/// <summary>"보기 > 테마" 선택지.</summary>
internal enum ThemeMode
{
    /// <summary>DeskInfo 의 "다크 테마" 설정을 따른다.</summary>
    Default,
    Light,
    Dark,
}
