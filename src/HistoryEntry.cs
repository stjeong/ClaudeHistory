using System.Text;
using System.Text.Json;

namespace ClaudeHistory;

/// <summary>history.jsonl 의 한 줄(질문 1건)</summary>
public sealed class HistoryEntry
{
    /// <summary>파일에 기록된 원본 줄 (삭제 시 이 값으로 매칭)</summary>
    public required string RawLine { get; init; }
    public string Display { get; init; } = "";
    public DateTime? Time { get; init; }
    public string Project { get; init; } = "";
    public string SessionId { get; init; } = "";
    public int PastedCount { get; init; }

    // 슬래시 명령어(/context, /init, /plugin:skill …) 또는 ! 셸 명령어(!dir …)
    private static readonly System.Text.RegularExpressions.Regex CommandPattern =
        new(@"^(/[A-Za-z][\w:.-]*|![^\s]+)(\s|$)", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>질문이 아닌 명령어 입력인지 여부</summary>
    public bool IsCommand => CommandPattern.IsMatch(Display.TrimStart());

    /// <summary>명령어 이름 (예: "/context", "!dir")</summary>
    public string CommandName => Display.TrimStart().Split((char[]?)null, 2, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";

    public static HistoryEntry? Parse(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        try
        {
            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;
            DateTime? time = null;
            if (root.TryGetProperty("timestamp", out var ts) && ts.TryGetInt64(out var ms))
                time = DateTimeOffset.FromUnixTimeMilliseconds(ms).LocalDateTime;
            int pasted = 0;
            if (root.TryGetProperty("pastedContents", out var pc) && pc.ValueKind == JsonValueKind.Object)
                pasted = pc.EnumerateObject().Count();
            return new HistoryEntry
            {
                RawLine = line,
                Display = GetString(root, "display"),
                Time = time,
                Project = GetString(root, "project"),
                SessionId = GetString(root, "sessionId"),
                PastedCount = pasted,
            };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string GetString(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

public static class HistoryFile
{
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "history.jsonl");

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public static List<HistoryEntry> Load(string path)
    {
        var list = new List<HistoryEntry>();
        foreach (var line in ReadLines(path))
        {
            var e = HistoryEntry.Parse(line);
            if (e != null) list.Add(e);
        }
        return list;
    }

    /// <summary>
    /// 선택된 항목들을 파일에서 삭제한다. 다른 Claude Code 세션이 그 사이 줄을 추가했을 수 있으므로
    /// 파일을 다시 읽은 뒤 원본 줄이 일치하는 것만 제거한다.
    /// "변경 시 .bak 백업" 옵션이 켜져 있으면 삭제 전 .bak 백업을 만든다.
    /// </summary>
    /// <returns>실제로 삭제된 줄 수</returns>
    public static int Delete(string path, IEnumerable<HistoryEntry> entries)
    {
        // 같은 내용의 줄이 여러 개일 수 있으므로 선택 개수만큼만 지운다.
        var toRemove = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in entries)
            toRemove[e.RawLine] = toRemove.GetValueOrDefault(e.RawLine) + 1;

        var lines = ReadLines(path);
        var kept = new List<string>(lines.Count);
        int removed = 0;
        foreach (var line in lines)
        {
            if (toRemove.TryGetValue(line, out var n) && n > 0)
            {
                toRemove[line] = n - 1;
                removed++;
            }
            else
            {
                kept.Add(line);
            }
        }
        if (removed == 0) return 0;

        AppOptions.BackupIfEnabled(path);

        var sb = new StringBuilder();
        foreach (var l in kept) sb.Append(l).Append('\n');
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), Utf8NoBom);
        File.Move(tmp, path, overwrite: true);
        return removed;
    }

    private static List<string> ReadLines(string path)
    {
        // Claude Code 가 쓰는 중이어도 읽을 수 있도록 공유 모드로 연다.
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sr = new StreamReader(fs, Utf8NoBom);
        var text = sr.ReadToEnd();
        var parts = text.Split('\n');
        var list = new List<string>(parts.Length);
        foreach (var p in parts)
        {
            var l = p.TrimEnd('\r');
            if (l.Length > 0) list.Add(l);
        }
        return list;
    }
}
