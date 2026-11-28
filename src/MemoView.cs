using System.Text;

namespace ClaudeHistory;

/// <summary>
/// "메모" 탭 내용: 임시 메모를 적어 두는 편집기.
/// 메모는 사용자가 고른 텍스트 파일에 저장하고, 고른 파일 경로는
/// %APPDATA%\ClaudeHistory\memo-path.txt 에 기억해 다음 실행 때 다시 연다.
/// </summary>
public sealed class MemoView : UserControl
{
    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeHistory");
    private static readonly string PathStore = Path.Combine(SettingsDir, "memo-path.txt");
    public static string DefaultMemoPath => Path.Combine(SettingsDir, "memo.txt");

    private static readonly UTF8Encoding Utf8NoBom = new(false);

    private readonly TextBox _txtPath = new();
    private readonly Button _btnChange = new();
    private readonly Button _btnSave = new();
    private readonly TextBox _editor = new();

    private bool _loading;
    /// <summary>마지막으로 읽거나 저장했을 때 파일의 수정 시각 (밖에서 바뀌었는지 비교용)</summary>
    private DateTime? _fileTime;

    public string FilePath { get; private set; }

    /// <summary>저장하지 않은 변경이 있는지</summary>
    public bool IsDirty { get; private set; }

    /// <summary>상태 표시줄에 보여줄 문구</summary>
    public string StatusText { get; private set; } = "";

    /// <summary>상태 문구나 저장 여부(IsDirty)가 바뀌었을 때</summary>
    public event EventHandler? StatusChanged;

    public MemoView()
    {
        FilePath = LoadStoredPath();

        var lblPath = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Text = "파일:" };
        _txtPath.ReadOnly = true;
        _txtPath.Dock = DockStyle.Fill;
        _txtPath.Margin = new Padding(3, 4, 3, 3);

        _btnChange.AutoSize = true;
        _btnChange.Text = "변경...";
        _btnChange.Click += (_, _) => ChangeFile();

        _btnSave.AutoSize = true;
        _btnSave.Text = "저장 (Ctrl+S)";
        _btnSave.Click += (_, _) => Save();

        var top = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 4,
            RowCount = 1,
            Padding = new Padding(6),
        };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.Controls.Add(lblPath, 0, 0);
        top.Controls.Add(_txtPath, 1, 0);
        top.Controls.Add(_btnChange, 2, 0);
        top.Controls.Add(_btnSave, 3, 0);

        _editor.Dock = DockStyle.Fill;
        _editor.Multiline = true;
        _editor.AcceptsReturn = true;
        _editor.AcceptsTab = true;
        _editor.ScrollBars = ScrollBars.Vertical;
        _editor.WordWrap = true;
        _editor.MaxLength = 0;   // 길이 제한 없음 (기본 32767자)
        _editor.TextChanged += (_, _) => { if (!_loading) SetDirty(true); };
        _editor.KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.A)
            {
                _editor.SelectAll();   // 여러 줄 TextBox 는 Ctrl+A 를 기본으로 처리하지 않는다.
                e.SuppressKeyPress = true;
            }
        };

        Controls.Add(_editor);
        Controls.Add(top);
        Dock = DockStyle.Fill;

        LoadFile(ask: false);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S))
        {
            Save();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>메모 파일을 다시 읽는다. 저장하지 않은 변경이 있으면 (ask 가 true 일 때) 버릴지 먼저 묻는다.</summary>
    public void LoadFile(bool ask = true)
    {
        if (ask && IsDirty &&
            MessageBox.Show(this, "저장하지 않은 메모가 있습니다. 변경 내용을 버리고 파일에서 다시 읽을까요?",
                "메모", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        _txtPath.Text = FilePath;
        string text = "";
        string status;
        try
        {
            if (File.Exists(FilePath))
            {
                text = ReadAll(FilePath);
                _fileTime = File.GetLastWriteTimeUtc(FilePath);
                status = $"메모: {FilePath}";
            }
            else
            {
                _fileTime = null;
                status = $"메모: 새 파일 (저장하면 만들어집니다) {FilePath}";
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _fileTime = null;
            status = $"메모 파일을 읽지 못했습니다: {ex.Message}";
        }

        _loading = true;
        try { _editor.Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"); }
        finally { _loading = false; }
        _editor.Select(0, 0);
        SetDirty(false, status);
    }

    /// <summary>
    /// 창으로 돌아왔을 때 메모 파일이 밖에서 바뀌었으면 다시 읽는다.
    /// 저장하지 않은 변경이 있으면 덮어쓰지 않도록 그대로 둔다.
    /// </summary>
    public void ReloadIfChangedExternally()
    {
        if (IsDirty) return;
        DateTime? now = File.Exists(FilePath) ? File.GetLastWriteTimeUtc(FilePath) : null;
        if (now != _fileTime) LoadFile(ask: false);
    }

    /// <summary>메모를 파일에 저장한다.</summary>
    /// <returns>저장했으면 true</returns>
    public bool Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            // 임시 파일에 쓴 뒤 바꿔치기해서, 쓰는 도중 문제가 생겨도 원래 파일이 깨지지 않게 한다.
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, _editor.Text, Utf8NoBom);
            File.Move(tmp, FilePath, overwrite: true);
            _fileTime = File.GetLastWriteTimeUtc(FilePath);
            SetDirty(false, $"메모를 저장했습니다 ({DateTime.Now:HH:mm:ss}): {FilePath}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"메모를 저장하지 못했습니다.\n{ex.Message}", "메모", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }

    /// <summary>
    /// 저장하지 않은 변경이 있으면 저장할지 묻는다 (프로그램을 끝낼 때, 파일을 바꿀 때).
    /// </summary>
    /// <returns>계속 진행해도 되면 true, 사용자가 취소했거나 저장에 실패했으면 false</returns>
    public bool ConfirmSaveChanges()
    {
        if (!IsDirty) return true;
        var answer = MessageBox.Show(this, $"메모를 저장할까요?\n{FilePath}", "메모",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        return answer switch
        {
            DialogResult.Yes => Save(),
            DialogResult.No => true,
            _ => false,
        };
    }

    /// <summary>
    /// 메모를 저장할 파일을 바꾼다. 고른 파일이 있으면 그 내용을 읽어 오고,
    /// 없는 파일이면 지금 편집기의 내용을 그 파일에 저장한다.
    /// </summary>
    private void ChangeFile()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "메모를 저장할 파일",
            Filter = "텍스트 파일 (*.txt)|*.txt|모든 파일 (*.*)|*.*",
            OverwritePrompt = false,   // 있는 파일을 고르면 덮어쓰지 않고 그 내용을 연다
            FileName = Path.GetFileName(FilePath),
            InitialDirectory = Path.GetDirectoryName(FilePath) is { } d && Directory.Exists(d) ? d : "",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var newPath = Path.GetFullPath(dlg.FileName);
        if (string.Equals(newPath, FilePath, StringComparison.OrdinalIgnoreCase)) return;
        if (!ConfirmSaveChanges()) return;

        FilePath = newPath;
        StorePath(newPath);
        if (File.Exists(newPath))
        {
            LoadFile(ask: false);
        }
        else
        {
            _txtPath.Text = newPath;
            Save();
        }
    }

    private void SetDirty(bool dirty, string? status = null)
    {
        bool changed = dirty != IsDirty || status != null;
        IsDirty = dirty;
        if (status != null) StatusText = status;
        else if (dirty) StatusText = $"메모: 저장하지 않은 변경이 있습니다 — {FilePath}";
        if (changed) StatusChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>파일 전체를 읽는다. BOM 이 있으면 그 인코딩, 없으면 UTF-8 로 읽는다.</summary>
    private static string ReadAll(string path)
    {
        // 다른 프로그램이 열어 두었어도 읽을 수 있도록 공유 모드로 연다.
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sr = new StreamReader(fs, Utf8NoBom, detectEncodingFromByteOrderMarks: true);
        return sr.ReadToEnd();
    }

    private static string LoadStoredPath()
    {
        try
        {
            if (File.Exists(PathStore))
            {
                var p = File.ReadAllText(PathStore, Encoding.UTF8).Trim();
                if (p.Length > 0) return p;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 못 읽으면 기본 위치를 쓴다.
        }
        return DefaultMemoPath;
    }

    private static void StorePath(string path)
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            File.WriteAllText(PathStore, path, Utf8NoBom);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 저장 실패는 무시 (다음 실행 때 기본 위치로 열릴 뿐)
        }
    }
}
