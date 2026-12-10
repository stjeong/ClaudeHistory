using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ClaudeHistory;

/// <summary>대화 기록 텍스트 파일(.claude.conv.*.txt)의 한 항목 (질문 1건 + 답변)</summary>
public sealed class ConversationEntry
{
    public DateTime? Time { get; init; }
    /// <summary>구분자에 붙은 메모 (예: "중단됨"), 없으면 빈 문자열</summary>
    public string Note { get; init; } = "";
    public string Question { get; init; } = "";
    public string Answer { get; init; } = "";
    /// <summary>[토큰 사용량] 구역 전체 (conv-logger 0.2.0 이상), 없으면 빈 문자열</summary>
    public string Tokens { get; init; } = "";
    /// <summary>"이번 질문:" 줄의 내용 (예: "합계 1,671 (입력 11 · … · 출력 120) · 모델 …"), 없으면 빈 문자열</summary>
    public string QuestionTokensText { get; init; } = "";
    /// <summary>"세션 누적:" 줄의 내용 (예: "합계 3,723 (…) · 질문 2개"), 없으면 빈 문자열</summary>
    public string SessionTokensText { get; init; } = "";
    /// <summary>이번 질문의 출력 토큰 수, 기록이 없으면 null</summary>
    public long? QuestionOutputTokens { get; init; }
    /// <summary>파일에 기록된 원본 텍스트 (구분자 줄부터 다음 구분자 직전까지). 삭제 시 이 값으로 매칭한다.</summary>
    public string RawBlock { get; init; } = "";
}

public static class ConversationFile
{
    // 예: ==================== 2026-11-25 10:47:15 ====================
    //     ==================== 2026-11-25 11:01:48 (중단됨) ====================
    private static readonly Regex Separator =
        new(@"^={3,}[ \t]*(\d{4}-\d{2}-\d{2}[ \t]+\d{1,2}:\d{2}(?::\d{2})?)[ \t]*(?:\(([^)]*)\))?[ \t]*={3,}[ \t]*$", RegexOptions.Compiled);

    private const string QuestionMarker = "[질문]";
    private const string AnswerMarker = "[답변]";
    private const string TokensMarker = "[토큰 사용량]";

    // [토큰 사용량] 구역 예:
    //   이번 질문: 합계 1,671 (입력 11 · 캐시 쓰기 240 · 캐시 읽기 1,300 · 출력 120) · 모델 ...
    //   세션 누적: 합계 3,723 (입력 13 · 캐시 쓰기 240 · 캐시 읽기 3,300 · 출력 170) · 질문 2개
    private const string QuestionTokensPrefix = "이번 질문:";
    private const string SessionTokensPrefix = "세션 누적:";
    private static readonly Regex OutputTokensPattern =
        new(@"출력\s*([\d,]+)", RegexOptions.Compiled);

    public static List<ConversationEntry> Load(string path)
    {
        var (text, _) = ReadText(path);
        var result = new List<ConversationEntry>();
        foreach (var block in SplitBlocks(text).Blocks)   // 첫 구분자 이전의 내용은 무시
        {
            var lines = block.Raw.Replace("\r\n", "\n").Split('\n');
            var body = lines.Skip(1).ToList();
            result.Add(Build(ParseTime(block.Header.Groups[1].Value), block.Header.Groups[2].Value.Trim(), body, block.Raw));
        }
        return result;
    }

    /// <summary>
    /// 선택된 항목들을 파일에서 삭제한다. conv-logger 가 그 사이 항목을 추가했을 수 있으므로
    /// 파일을 다시 읽은 뒤 원본 텍스트가 정확히 일치하는 항목만 제거하고, 나머지 내용은 그대로 둔다.
    /// "변경 시 .bak 백업" 옵션이 켜져 있으면 삭제 전 .bak 백업을 만든다. 원래 인코딩(BOM 포함)과 줄바꿈을 유지한다.
    /// </summary>
    /// <returns>실제로 삭제된 항목 수</returns>
    public static int Delete(string path, IEnumerable<ConversationEntry> entries)
    {
        // 같은 내용의 항목이 여러 개일 수 있으므로 선택 개수만큼만 지운다.
        var toRemove = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var e in entries)
            toRemove[e.RawBlock] = toRemove.GetValueOrDefault(e.RawBlock) + 1;

        var (text, encoding) = ReadText(path);
        var (preamble, blocks) = SplitBlocks(text);

        var sb = new StringBuilder(text.Length);
        sb.Append(preamble);
        int removed = 0;
        foreach (var block in blocks)
        {
            if (toRemove.TryGetValue(block.Raw, out var n) && n > 0)
            {
                toRemove[block.Raw] = n - 1;
                removed++;
            }
            else
            {
                sb.Append(block.Raw);
            }
        }
        if (removed == 0) return 0;

        AppOptions.BackupIfEnabled(path);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), encoding);
        File.Move(tmp, path, overwrite: true);
        return removed;
    }

    /// <summary>
    /// 여러 대화 기록 파일의 항목(질문/답변)을 시간 순으로 합친 텍스트를 만든다.
    /// 시간이 같으면 paths 순서, 같은 파일 안에서는 원래 순서를 지킨다.
    /// 원본 텍스트가 같은 항목(이미 병합한 파일을 다시 병합한 경우 등)은 한 번만 넣고, 첫 구분자 이전의 내용은 버린다.
    /// 시간을 읽을 수 없는 항목은 같은 파일에서 바로 앞 항목의 시간을 따른다.
    /// </summary>
    /// <returns>합친 텍스트, 항목 수, 첫 항목과 마지막 항목의 시간 (항목이 없으면 null)</returns>
    public static (string Text, int Count, DateTime? First, DateTime? Last) Merge(IReadOnlyList<string> paths)
    {
        var items = new List<(DateTime Time, int File, int Index, string Raw)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int f = 0; f < paths.Count; f++)
        {
            var (text, _) = ReadText(paths[f]);
            DateTime previous = DateTime.MinValue;
            var blocks = SplitBlocks(text).Blocks;
            for (int i = 0; i < blocks.Count; i++)
            {
                // 각 항목은 빈 줄 하나로 끝나게 맞춘다 (파일의 마지막 항목은 끝 줄바꿈이 없을 수 있다).
                var raw = blocks[i].Raw.TrimEnd('\r', '\n') + (blocks[i].Raw.Contains("\r\n") ? "\r\n\r\n" : "\n\n");
                if (!seen.Add(raw.Replace("\r\n", "\n"))) continue;
                var time = ParseTime(blocks[i].Header.Groups[1].Value) ?? previous;
                previous = time;
                items.Add((time, f, i, raw));
            }
        }

        var ordered = items.OrderBy(x => x.Time).ThenBy(x => x.File).ThenBy(x => x.Index).ToList();
        var sb = new StringBuilder();
        foreach (var x in ordered) sb.Append(x.Raw);
        var known = ordered.Where(x => x.Time != DateTime.MinValue).ToList();
        return (sb.ToString(), ordered.Count,
            known.Count > 0 ? known[0].Time : null,
            known.Count > 0 ? known[^1].Time : null);
    }

    private sealed record Block(string Raw, Match Header);

    /// <summary>구분자 줄을 기준으로 원본 텍스트를 나눈다. 각 블록은 구분자 줄부터 다음 구분자 직전까지.</summary>
    private static (string Preamble, List<Block> Blocks) SplitBlocks(string text)
    {
        var starts = new List<(int Pos, Match Header)>();
        int pos = 0;
        while (true)
        {
            int nl = text.IndexOf('\n', pos);
            int lineEnd = nl < 0 ? text.Length : nl;
            var m = Separator.Match(text.Substring(pos, lineEnd - pos).TrimEnd('\r'));
            if (m.Success) starts.Add((pos, m));
            if (nl < 0) break;
            pos = nl + 1;
        }

        var blocks = new List<Block>(starts.Count);
        for (int i = 0; i < starts.Count; i++)
        {
            int end = i + 1 < starts.Count ? starts[i + 1].Pos : text.Length;
            blocks.Add(new Block(text[starts[i].Pos..end], starts[i].Header));
        }
        var preamble = starts.Count > 0 ? text[..starts[0].Pos] : text;
        return (preamble, blocks);
    }

    /// <summary>파일 전체를 읽는다. 다시 쓸 때 같은 형식이 되도록 BOM 으로 판단한 인코딩도 돌려준다.</summary>
    private static (string Text, Encoding Encoding) ReadText(string path)
    {
        byte[] bytes;
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var ms = new MemoryStream())
        {
            fs.CopyTo(ms);
            bytes = ms.ToArray();
        }

        Encoding enc;
        int skip;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) { enc = new UTF8Encoding(true); skip = 3; }
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) { enc = new UnicodeEncoding(false, true); skip = 2; }
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) { enc = new UnicodeEncoding(true, true); skip = 2; }
        else { enc = new UTF8Encoding(false); skip = 0; }

        return (enc.GetString(bytes, skip, bytes.Length - skip), enc);
    }

    private static DateTime? ParseTime(string s)
    {
        s = Regex.Replace(s.Trim(), @"\s+", " ");
        string[] formats = { "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd H:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd H:mm" };
        return DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
    }

    private static ConversationEntry Build(DateTime? time, string note, List<string> body, string raw)
    {
        int q = body.FindIndex(l => l.Trim() == QuestionMarker);
        int a = body.FindIndex(l => l.Trim() == AnswerMarker);
        // 토큰 사용량 구역은 항목 맨 끝에 붙으므로 마지막 표식을 찾는다 (답변 본문에 같은 줄이 있어도 무시되도록)
        int t = body.FindLastIndex(l => l.Trim() == TokensMarker);
        if (t <= Math.Max(q, a)) t = -1;
        int end = t >= 0 ? t : body.Count;

        string question, answer;
        if (q < 0 && a < 0)
        {
            question = Join(body, 0, end);
            answer = "";
        }
        else if (a < 0)
        {
            question = Join(body, q + 1, end);
            answer = "";
        }
        else
        {
            int qStart = q < 0 ? 0 : q + 1;
            question = qStart <= a ? Join(body, qStart, a) : "";
            answer = Join(body, a + 1, end);
        }

        var tokens = t >= 0 ? Join(body, t + 1, body.Count) : "";
        var tokenLines = tokens.Split('\n').Select(l => l.Trim()).ToList();
        string LineAfter(string prefix) =>
            tokenLines.FirstOrDefault(l => l.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..].Trim() ?? "";
        var questionText = LineAfter(QuestionTokensPrefix);
        var sessionText = LineAfter(SessionTokensPrefix);

        long? output = null;
        var m = OutputTokensPattern.Match(questionText);
        if (m.Success && long.TryParse(m.Groups[1].Value.Replace(",", ""), out var n)) output = n;

        return new ConversationEntry
        {
            Time = time, Note = note, Question = question, Answer = answer,
            Tokens = tokens, QuestionTokensText = questionText, SessionTokensText = sessionText,
            QuestionOutputTokens = output, RawBlock = raw,
        };
    }

    private static string Join(List<string> lines, int start, int end) =>
        string.Join("\n", lines.Skip(start).Take(end - start)).Trim('\n', '\r', ' ');
}
