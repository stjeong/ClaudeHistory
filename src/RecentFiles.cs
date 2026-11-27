using System.Text;

namespace ClaudeHistory;

/// <summary>
/// 그동안 열었던 파일 목록. 최근에 연 파일이 맨 앞에 오며,
/// %APPDATA%\ClaudeHistory\recent-files.txt 에 한 줄에 경로 하나씩 저장되고,
/// 프로그램을 시작할 때 다시 읽어 보여준다 (그사이 없어진 파일은 그때 목록에서 지운다).
/// </summary>
public sealed class RecentFiles
{
    public const int MaxCount = 50;

    private readonly string _storePath;
    private readonly List<string> _items = new();

    public IReadOnlyList<string> Items => _items;

    public static string DefaultStorePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeHistory", "recent-files.txt");

    private RecentFiles(string storePath) => _storePath = storePath;

    public static RecentFiles Load(string? storePath = null)
    {
        var rf = new RecentFiles(storePath ?? DefaultStorePath);
        try
        {
            if (File.Exists(rf._storePath))
            {
                foreach (var line in File.ReadAllLines(rf._storePath, Encoding.UTF8))
                {
                    var p = line.Trim();
                    if (p.Length > 0 && rf.IndexOf(p) < 0 && rf._items.Count < MaxCount) rf._items.Add(p);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 목록을 못 읽어도 프로그램 사용에는 지장이 없으므로 빈 목록으로 시작
        }
        return rf;
    }

    /// <summary>파일을 목록 맨 앞으로 올린다 (없으면 추가).</summary>
    public void Add(string path)
    {
        int i = IndexOf(path);
        if (i == 0) return;
        if (i > 0) _items.RemoveAt(i);
        _items.Insert(0, path);
        if (_items.Count > MaxCount) _items.RemoveRange(MaxCount, _items.Count - MaxCount);
        Save();
    }

    /// <summary>더 이상 존재하지 않는 파일을 목록에서 지우고 저장한다.</summary>
    /// <returns>지운 항목 수</returns>
    public int RemoveMissing()
    {
        int removed = _items.RemoveAll(p => !File.Exists(p));
        if (removed > 0) Save();
        return removed;
    }

    public void Remove(string path)
    {
        int i = IndexOf(path);
        if (i < 0) return;
        _items.RemoveAt(i);
        Save();
    }

    private int IndexOf(string path) =>
        _items.FindIndex(x => string.Equals(x, path, StringComparison.OrdinalIgnoreCase));

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_storePath)!);
            File.WriteAllLines(_storePath, _items, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 저장 실패는 무시 (다음 실행 때 목록이 갱신되지 않을 뿐)
        }
    }
}
