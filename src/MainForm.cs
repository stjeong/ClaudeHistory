using System.Runtime.InteropServices;

namespace ClaudeHistory;

public partial class MainForm : Form
{
    private readonly string _path = HistoryFile.DefaultPath;
    private List<HistoryEntry> _entries = new();
    private readonly HashSet<HistoryEntry> _checked = new();
    private bool _populating;

    public MainForm()
    {
        InitializeComponent();
        // 제목 표시줄에 버전 표시 (예: "Claude 질문 기록 (history.jsonl) - v1.0.2")
        Text += $" - v{Updater.FormatVersion(Updater.CurrentVersion)}";
        // 창 아이콘: 실행 파일에 넣은 app.ico (여러 크기 포함)
        using (var s = typeof(MainForm).Assembly.GetManifestResourceStream("ClaudeHistory.app.ico"))
            if (s != null) Icon = new Icon(s);
        // 탭 머리글에 × 버튼 자리를 확보 (TabControl.Padding 은 DPI 에 따라 자동 조정되지 않음)
        // 탭 폭 = 글자 폭 + 2 × Padding.X 이고, × 버튼 영역이 왼쪽 여백 포함 30 을 쓰므로 여유를 두어 18
        tabControl.Padding = new Point(LogicalToDeviceUnits(18), LogicalToDeviceUnits(4));
        CreateMemoTab();
        EnableFileDrop(this);
        LoadSearchColumns();
        Theme.Apply(this);
    }

    // ───────────── 전체 기록: 검색 대상 칼럼 ─────────────

    /// <summary>검색 대상 칼럼 선택을 기억하는 파일. 체크된 칼럼 이름(time, project, display)을 한 줄에 하나씩 적는다.</summary>
    private static readonly string SearchColumnsStore = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClaudeHistory", "search-columns.txt");

    private bool _loadingSearchColumns;

    private (CheckBox Box, string Key)[] SearchColumnBoxes =>
        new[] { (chkSearchTime, "time"), (chkSearchProject, "project"), (chkSearchDisplay, "display") };

    /// <summary>저장해 둔 선택을 체크박스에 반영한다. 저장한 적이 없으면 프로젝트와 질문을 검색한다.</summary>
    private void LoadSearchColumns()
    {
        HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase) { "project", "display" };
        try
        {
            if (File.Exists(SearchColumnsStore))
                keys = new(File.ReadAllLines(SearchColumnsStore).Select(l => l.Trim()).Where(l => l.Length > 0),
                           StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 못 읽으면 기본값을 쓴다.
        }

        _loadingSearchColumns = true;
        try
        {
            foreach (var (box, key) in SearchColumnBoxes) box.Checked = keys.Contains(key);
        }
        finally
        {
            _loadingSearchColumns = false;
        }
    }

    private void SaveSearchColumns()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SearchColumnsStore)!);
            var keys = SearchColumnBoxes.Where(x => x.Box.Checked).Select(x => x.Key);
            File.WriteAllText(SearchColumnsStore, string.Join(Environment.NewLine, keys), new System.Text.UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 저장 실패는 무시 (다음 실행 때 기본값으로 시작할 뿐)
        }
    }

    private void chkSearchColumn_CheckedChanged(object? sender, EventArgs e)
    {
        if (_loadingSearchColumns) return;
        SaveSearchColumns();
        if (_searchText.Length > 0) Populate();
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (IsDisposed) return;

        string title = Text;
        var currentVersion = Updater.CurrentVersion;
        using var cancellation = new CancellationTokenSource();
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        void CancelCheck(object? sender, EventArgs args) => cancellation.Cancel();
        Disposed += CancelCheck;
        try
        {
            do
            {
                try
                {
                    var release = await Updater.GetLatestReleaseAsync(cancellation.Token);
                    if (cancellation.IsCancellationRequested) return;

                    Text = release.Version > currentVersion
                        ? $"{title} — 최신 버전 v{Updater.FormatVersion(release.Version)} 사용 가능"
                        : title;
                }
                catch (Exception ex) when (!cancellation.IsCancellationRequested)
                {
                    // 일시적으로 조회에 실패해도 표시를 유지하고 다음 주기에 다시 확인한다.
                    System.Diagnostics.Debug.WriteLine(ex);
                }
            }
            while (await timer.WaitForNextTickAsync(cancellation.Token));
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            Disposed -= CancelCheck;
        }
    }

    // ───────────── 최소 창 크기 ─────────────

    /// <summary>창을 줄일 수 있는 최소 크기 (96 DPI 기준). 실제 크기는 창이 있는 모니터의 DPI 에 맞춰 키운다.</summary>
    private static readonly Size MinimumLogicalSize = new(600, 400);

    private const int WM_GETMINMAXINFO = 0x0024;

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public Point ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize;
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    /// <summary>
    /// 최소 크기는 MinimumSize 대신 WM_GETMINMAXINFO 에서 정한다. MinimumSize 는 DPI 가 바뀔 때
    /// WinForms 가 스스로 다시 배율을 적용해 여러 번 바뀌면 값이 어긋날 수 있지만, 여기서는 매번
    /// 창의 현재 DPI 로 계산하므로 모니터를 오가도 항상 600x400 (논리 크기) 이 된다.
    /// </summary>
    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == WM_GETMINMAXINFO)
        {
            uint dpi = GetDpiForWindow(m.HWnd);
            if (dpi == 0) dpi = (uint)DeviceDpi;
            var info = Marshal.PtrToStructure<MINMAXINFO>(m.LParam);
            info.ptMinTrackSize = new Point(
                (int)Math.Round(MinimumLogicalSize.Width * dpi / 96.0),
                (int)Math.Round(MinimumLogicalSize.Height * dpi / 96.0));
            Marshal.StructureToPtr(info, m.LParam, fDeleteOld: false);
        }
    }

    // ───────────── 메모 탭 ─────────────

    private readonly MemoView _memo = new();
    private TabPage _memoTab = null!;

    /// <summary>"전체 기록" 다음에 항상 있는 "메모" 탭을 만든다 (닫을 수 없음).</summary>
    private void CreateMemoTab()
    {
        _memoTab = new TabPage(MemoTabTitle()) { Tag = _memo, UseVisualStyleBackColor = true, Padding = new Padding(3) };
        _memoTab.Controls.Add(_memo);
        _memo.StatusChanged += (_, _) =>
        {
            var title = MemoTabTitle();
            if (_memoTab.Text != title) _memoTab.Text = title;
            if (tabControl.SelectedTab == _memoTab) lblStatus.Text = _memo.StatusText;
        };
        tabControl.TabPages.Insert(1, _memoTab);
    }

    /// <summary>저장하지 않은 변경이 있으면 "메모 *"</summary>
    private string MemoTabTitle() => _memo.IsDirty ? "메모 *" : "메모";

    /// <summary>프로그램을 끝낼 때 저장하지 않은 메모가 있으면 저장할지 묻는다.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!e.Cancel && !_memo.ConfirmSaveChanges())
        {
            e.Cancel = true;
            tabControl.SelectedTab = _memoTab;
        }
        base.OnFormClosing(e);
    }

    // ───────────── 탐색기에서 파일 끌어다 놓기 ─────────────

    /// <summary>
    /// 컨트롤과 그 하위 컨트롤 모두에서 파일 드롭을 받도록 한다.
    /// 드래그 이벤트는 부모로 전달되지 않으므로, 커서 아래의 어떤 컨트롤에 놓아도 되도록
    /// 각 컨트롤에 연결하고, 나중에 추가되는 컨트롤(새 파일 탭 등)에도 자동으로 연결한다.
    /// </summary>
    private void EnableFileDrop(Control control)
    {
        control.AllowDrop = true;
        control.DragEnter += FileDrop_DragEnter;
        control.DragDrop += FileDrop_DragDrop;
        control.ControlAdded += (_, e) => { if (e.Control != null) EnableFileDrop(e.Control); };
        foreach (Control child in control.Controls) EnableFileDrop(child);
    }

    private static string[] GetDroppedFiles(DragEventArgs e) =>
        e.Data?.GetData(DataFormats.FileDrop) is string[] paths
            ? paths.Where(File.Exists).ToArray()   // 폴더는 제외
            : Array.Empty<string>();

    private void FileDrop_DragEnter(object? sender, DragEventArgs e)
    {
        e.Effect = GetDroppedFiles(e).Length > 0 ? DragDropEffects.Copy : DragDropEffects.None;
    }

    private void FileDrop_DragDrop(object? sender, DragEventArgs e)
    {
        var files = GetDroppedFiles(e);
        if (files.Length == 0) return;

        // 드롭 처리 중에는 탐색기가 응답을 기다리므로, 파일 열기(오류 대화상자 포함)는
        // 드롭이 끝난 뒤에 수행한다.
        BeginInvoke(() =>
        {
            foreach (var f in files) OpenConversationFile(f);
            Activate();
        });
    }

    private void MainForm_Load(object? sender, EventArgs e)
    {
        // 왼쪽 목록 폭 (DPI 반영, 허용 범위 안으로 보정).
        // "열었던 파일" 머리글의 제목, 파일 삭제 체크박스, 삭제·디렉터리 버튼이 모두 보이는 폭 이상으로 한다.
        int headerWidth = pnlRecentHeader.Padding.Horizontal + lblRecent.Padding.Horizontal
            + TextRenderer.MeasureText(lblRecent.Text, lblRecent.Font).Width + LogicalToDeviceUnits(12)
            + chkRecentDeleteFile.Width + btnRecentDelete.Width + btnRecentFolder.Width;
        int max = mainSplit.Width - mainSplit.Panel2MinSize - mainSplit.SplitterWidth;
        if (max > mainSplit.Panel1MinSize)
            mainSplit.SplitterDistance = Math.Clamp(Math.Max(LogicalToDeviceUnits(260), headerWidth), mainSplit.Panel1MinSize, max);

        // 왼쪽 위(열었던 파일)와 아래(세션 목록)를 절반씩. 창 크기가 바뀌면 비율대로 함께 늘어난다.
        int leftMax = leftSplit.Height - leftSplit.Panel2MinSize - leftSplit.SplitterWidth;
        if (leftMax > leftSplit.Panel1MinSize)
            leftSplit.SplitterDistance = Math.Clamp((leftSplit.Height - leftSplit.SplitterWidth) / 2, leftSplit.Panel1MinSize, leftMax);

        // 저장된 "열었던 파일" 목록을 보여주되, 그사이 없어진 파일은 목록에서 지운다.
        _recent.RemoveMissing();
        PopulateRecent();
        LoadHistory();
    }

    // ───────────── 왼쪽: 그동안 열었던 파일 목록 ─────────────

    private readonly RecentFiles _recent = RecentFiles.Load();

    /// <summary>목록에 보여줄 순서: 파일의 수정한 날짜가 최근인 것부터, 없는 파일은 맨 아래.</summary>
    private List<(string Path, DateTime? Modified)> GetRecentInDisplayOrder() =>
        _recent.Items
            .Select(p => (Path: p, Modified: File.Exists(p) ? File.GetLastWriteTime(p) : (DateTime?)null))
            .OrderByDescending(x => x.Modified.HasValue)
            .ThenByDescending(x => x.Modified)
            .ToList();

    /// <summary>지금 목록에 보이는 순서와 파일 존재 여부 (다시 그릴 필요가 있는지 비교용)</summary>
    private string _recentShownKey = "";

    /// <summary>목록을 다시 채우는 중 (이때의 선택 변경으로 탭이 바뀌지 않도록)</summary>
    private bool _populatingRecent;

    private static string RecentKey(IEnumerable<(string Path, DateTime? Modified)> rows) =>
        string.Join("\n", rows.Select(r => (r.Modified.HasValue ? "+" : "-") + r.Path));

    /// <param name="selectPath">선택할 파일. 생략하면 지금 선택된 파일을 그대로 선택해 둔다.</param>
    private void PopulateRecent(string? selectPath = null)
    {
        selectPath ??= lstRecent.SelectedItems.Count > 0 ? lstRecent.SelectedItems[0].Tag as string : null;
        var rows = GetRecentInDisplayOrder();

        _populatingRecent = true;
        lstRecent.BeginUpdate();
        try
        {
            lstRecent.Items.Clear();
            foreach (var (path, modified) in rows)
            {
                bool exists = modified.HasValue;
                var item = new ListViewItem(RecentDisplayName(path))
                {
                    Tag = path,
                    ToolTipText = exists
                        ? $"{path}\n수정한 날짜: {modified:yyyy-MM-dd HH:mm:ss}"
                        : path + "\n(파일이 없습니다)",
                    ForeColor = exists ? SystemColors.WindowText : SystemColors.GrayText,
                };
                item.SubItems.Add(Path.GetDirectoryName(path) ?? "");
                lstRecent.Items.Add(item);
                if (selectPath != null && string.Equals(path, selectPath, StringComparison.OrdinalIgnoreCase))
                {
                    item.Selected = true;
                    item.Focused = true;
                }
            }
        }
        finally
        {
            lstRecent.EndUpdate();
            _populatingRecent = false;
        }
        _recentShownKey = RecentKey(rows);
        FitRecentColumns();
        UpdateRecentButtons();
    }

    /// <summary>
    /// 창으로 돌아올 때, 그사이 파일이 수정돼(conv-logger 기록 등) 순서가 바뀌었거나
    /// 파일이 없어졌으면 목록을 다시 그린다. 바뀐 게 없으면 그대로 둔다.
    /// </summary>
    private void MainForm_Activated(object? sender, EventArgs e)
    {
        if (RecentKey(GetRecentInDisplayOrder()) != _recentShownKey) PopulateRecent();
        _memo.ReloadIfChangedExternally();
    }

    /// <summary>
    /// "파일" 칼럼에 보여줄 이름: "[폴더명] 파일명".
    /// 예) c:\temp\mkey\.claude.conv.2026-11-25.txt → "[mkey] .claude.conv.2026-11-25.txt"
    /// (드라이브 루트에 있는 파일은 "[C:\] 파일명")
    /// </summary>
    internal static string RecentDisplayName(string path)
    {
        var dir = Path.GetDirectoryName(path) ?? "";
        var folder = Path.GetFileName(dir.TrimEnd('\\', '/'));
        if (folder.Length == 0) folder = dir;
        return $"[{folder}] {Path.GetFileName(path)}";
    }

    /// <summary>
    /// 파일 탭의 제목: "[폴더명] 월-일", 이름에 컴퓨터 이름이 있으면 "[폴더명] 컴퓨터 월-일".
    /// 예) c:\temp\mkey\.claude.conv.2026-11-25.txt → "[mkey] 11-25",
    ///     같은 날짜의 다음 번호 파일(.claude.conv.2026-11-25-2.txt) → "[mkey] 11-25 (2)",
    ///     .claude.conv.KEVIN10.2026-11-25.txt → "[mkey] KEVIN10 11-25",
    ///     병합한 파일 .claude.conv.KEVIN10.2026-11-25~2026-12-03.txt → "[mkey] KEVIN10 11-25~12-03".
    /// 이름에 날짜가 없는 파일은 "[폴더명] 파일명".
    /// </summary>
    internal static string FileTabTitle(string path)
    {
        var display = RecentDisplayName(path);   // "[폴더명] 파일명"
        var m = ConvFileName.Match(Path.GetFileName(path));
        if (!m.Success) return display;
        var folderPart = display[..(display.IndexOf("] ", StringComparison.Ordinal) + 1)];
        var date = m.Groups["date"].Value;       // yyyy-MM-dd
        var machine = m.Groups["machine"].Success ? $" {m.Groups["machine"].Value}" : "";
        var end = m.Groups["end"].Success ? $"~{m.Groups["end"].Value[5..]}" : "";
        var part = m.Groups["part"].Success ? $" ({m.Groups["part"].Value})" : "";
        return $"{folderPart}{machine} {date[5..]}{end}{part}";
    }

    /// <summary>"파일" 칼럼은 내용에 맞추고, "폴더" 칼럼이 남은 폭을 차지하게 한다.</summary>
    private void FitRecentColumns()
    {
        if (lstRecent.Items.Count > 0)
            lstRecent.AutoResizeColumn(colRecentName.Index, ColumnHeaderAutoResizeStyle.ColumnContent);
        else
            colRecentName.Width = LogicalToDeviceUnits(160);
        colRecentFolder.Width = Math.Max(lstRecent.ClientSize.Width - colRecentName.Width, LogicalToDeviceUnits(80));
    }

    private void lstRecent_Resize(object? sender, EventArgs e) => FitRecentColumns();

    /// <summary>
    /// Del 키: "삭제" 버튼과 같다 ("파일 삭제" 체크 여부에 따라 목록에서만, 또는 파일까지 지운다).
    /// Ctrl+A: 모든 항목을 선택한다.
    /// </summary>
    private void lstRecent_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            e.Handled = true;
            DeleteSelectedRecent(chkRecentDeleteFile.Checked);
        }
        else if (e.Control && e.KeyCode == Keys.A)
        {
            e.Handled = e.SuppressKeyPress = true;
            SelectAllRecent();
        }
    }

    /// <summary>"열었던 파일" 목록의 모든 항목을 선택한다. 선택하는 동안 탭이 이리저리 바뀌지 않게 한다.</summary>
    private void SelectAllRecent()
    {
        _populatingRecent = true;
        lstRecent.BeginUpdate();
        try
        {
            foreach (ListViewItem item in lstRecent.Items) item.Selected = true;
        }
        finally
        {
            lstRecent.EndUpdate();
            _populatingRecent = false;
        }
        UpdateRecentButtons();
    }

    /// <summary>"삭제" 버튼: 선택한 항목을 목록에서 지운다. "파일 삭제"가 체크돼 있으면 파일도 (확인 후) 휴지통으로 보낸다.</summary>
    private void btnRecentDelete_Click(object? sender, EventArgs e) =>
        DeleteSelectedRecent(chkRecentDeleteFile.Checked);

    /// <summary>
    /// 선택한 항목(여러 개일 수 있다)을 "열었던 파일" 목록에서 지운다.
    /// deleteFile 이면 파일도 확인을 받은 뒤 휴지통으로 보내고, 열려 있는 탭도 닫는다.
    /// 목록에서만 지울 때는 파일과 탭을 그대로 둔다.
    /// </summary>
    private void DeleteSelectedRecent(bool deleteFile)
    {
        var paths = lstRecent.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as string).OfType<string>().ToList();
        if (paths.Count == 0) return;
        int index = lstRecent.SelectedIndices[0];
        int filesDeleted = 0;

        // 파일이 이미 없으면 묻지 않고 목록에서만 지운다.
        var existing = deleteFile ? paths.Where(File.Exists).ToList() : [];
        if (existing.Count > 0)
        {
            var list = existing.Count == 1 ? existing[0] : $"{existing.Count}개 파일\n" + string.Join("\n", existing.Take(10)) +
                (existing.Count > 10 ? $"\n... 외 {existing.Count - 10}개" : "");
            var answer = MessageBox.Show(this,
                $"{(existing.Count == 1 ? "이 파일을" : "이 파일들을")} 삭제할까요?\n{list}\n\n(파일은 휴지통으로 이동하며, 열려 있는 탭도 닫힙니다.)",
                "파일 삭제", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
            if (answer != DialogResult.Yes) return;
        }

        var removed = new List<string>();
        foreach (var path in paths)
        {
            if (existing.Contains(path))
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                    filesDeleted++;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, $"파일을 삭제하지 못했습니다.\n{path}\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    continue;   // 지우지 못한 파일은 목록에 남긴다
                }
            }
            if (deleteFile)
            {
                var tab = FindFileTab(path);
                if (tab != null) CloseTab(tabControl.TabPages.IndexOf(tab));
            }
            _recent.Remove(path);
            removed.Add(path);
        }
        if (removed.Count == 0) return;

        PopulateRecent();
        lstRecent.SelectedItems.Clear();
        if (lstRecent.Items.Count > 0)
        {
            // 삭제한 위치의 다음 항목을 선택해 연속 삭제가 편하도록
            int idx = Math.Min(index, lstRecent.Items.Count - 1);
            lstRecent.Items[idx].Selected = true;
            lstRecent.Items[idx].Focused = true;
            lstRecent.EnsureVisible(idx);
        }
        var what = removed.Count == 1 ? removed[0] : $"{removed.Count}개";
        lblStatus.Text = filesDeleted > 0
            ? $"삭제했습니다 (휴지통): {what}"
            : $"목록에서 지웠습니다: {what}";
    }

    /// <summary>"삭제", "디렉터리" 버튼은 목록에서 항목이 선택됐을 때만 누를 수 있다.</summary>
    private void UpdateRecentButtons() =>
        btnRecentDelete.Enabled = btnRecentFolder.Enabled = lstRecent.SelectedItems.Count > 0;

    /// <summary>
    /// 선택된 파일의 디렉터리를 연다. TinyExplorer 가 "시작" 메뉴에 등록돼 있으면 "texp [디렉터리]",
    /// 아니면 탐색기로 연다 (파일이 있으면 그 파일을 선택한 상태로).
    /// </summary>
    private void btnRecentFolder_Click(object? sender, EventArgs e)
    {
        if (lstRecent.SelectedItems.Count == 0 || lstRecent.SelectedItems[0].Tag is not string path) return;

        var start = FolderOpener.ForFile(path);
        if (start == null)
        {
            MessageBox.Show(this, $"디렉터리를 찾을 수 없습니다.\n{Path.GetDirectoryName(path)}",
                "디렉터리", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(start)?.Dispose();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"디렉터리를 열지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// 우클릭 메뉴. 오른쪽 클릭한 항목이 선택돼 있지 않으면 그 항목만 선택한다.
    /// "병합"은 같은 디렉터리에 있는 파일을 2개 이상 선택했을 때만 보이고, 보일 메뉴가 없으면 메뉴를 띄우지 않는다.
    /// </summary>
    private void mnuRecent_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        var hit = lstRecent.HitTest(lstRecent.PointToClient(Cursor.Position)).Item;
        if (hit != null && !hit.Selected)
        {
            lstRecent.SelectedItems.Clear();
            hit.Selected = true;
            hit.Focused = true;
        }
        mnuRecentMerge.Visible = MergeCandidates() != null;
        e.Cancel = !mnuRecent.Items.Cast<ToolStripItem>().Any(i => i.Available);
    }

    /// <summary>선택한 항목이 2개 이상이고 모두 같은 디렉터리의 파일이면 그 경로들(목록 순서), 아니면 null.</summary>
    private List<string>? MergeCandidates()
    {
        var paths = lstRecent.SelectedItems.Cast<ListViewItem>().Select(i => i.Tag as string).OfType<string>().ToList();
        if (paths.Count < 2) return null;
        var dir = Path.GetDirectoryName(paths[0]);
        return paths.All(p => string.Equals(Path.GetDirectoryName(p), dir, StringComparison.OrdinalIgnoreCase)) ? paths : null;
    }

    /// <summary>
    /// 선택한 파일들의 질문/답변 기록을 시간 순으로 합쳐 같은 디렉터리에
    /// ".claude.conv.[컴퓨터 이름].[시작 날짜]~[끝 날짜].txt" 로 저장하고 탭으로 연다.
    /// 저장한 뒤 원본 파일은 휴지통으로 보내고 "열었던 파일" 목록과 탭에서도 뺀다.
    /// 컴퓨터 이름은 원본 파일 이름들의 컴퓨터 이름이 모두 같으면 그것을, 아니면 이 PC 의 이름을 쓴다.
    /// </summary>
    private void mnuRecentMerge_Click(object? sender, EventArgs e)
    {
        if (MergeCandidates() is { } paths) MergeConvFiles(paths);
    }

    /// <summary>
    /// 같은 디렉터리에 있는 대화 기록 파일들을 시간 순으로 합쳐 저장하고 탭으로 연 뒤, 원본은 휴지통으로 보낸다.
    /// ("열었던 파일"의 "병합"과 "세션 목록"의 "로그 병합"이 함께 쓴다.)
    /// </summary>
    private void MergeConvFiles(List<string> paths)
    {
        var missing = paths.Where(p => !File.Exists(p)).ToList();
        if (missing.Count > 0)
        {
            MessageBox.Show(this, "파일을 찾을 수 없습니다.\n" + string.Join("\n", missing), "병합",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string text; int count; DateTime? first, last;
        try
        {
            (text, count, first, last) = ConversationFile.Merge(paths);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"파일을 읽지 못했습니다.\n{ex.Message}", "병합", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (count == 0 || first is null || last is null)
        {
            MessageBox.Show(this, "선택한 파일에 병합할 질문/답변 기록이 없습니다.", "병합", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var machines = paths.Select(p => ConvFileName.Match(Path.GetFileName(p)))
            .Select(m => m.Success && m.Groups["machine"].Success ? m.Groups["machine"].Value : "")
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var machine = machines.Count == 1 && machines[0].Length > 0 ? machines[0] : CurrentMachineName();
        var dir = Path.GetDirectoryName(paths[0])!;
        var target = Path.Combine(dir, $".claude.conv.{machine}.{first:yyyy-MM-dd}~{last:yyyy-MM-dd}.txt");

        if (File.Exists(target))
        {
            var answer = MessageBox.Show(this, $"같은 이름의 파일이 이미 있습니다. 덮어쓸까요?\n{target}", "병합",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;
        }
        try
        {
            var tmp = target + ".tmp";
            File.WriteAllText(tmp, text, new System.Text.UTF8Encoding(false));
            File.Move(tmp, target, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"병합한 파일을 저장하지 못했습니다.\n{ex.Message}", "병합", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // 원본 파일은 휴지통으로 보내고, 목록과 탭에서도 뺀다 (병합한 파일과 이름이 같아 덮어쓴 원본은 남긴다).
        int deleted = 0;
        var failed = new List<string>();
        foreach (var path in paths)
        {
            if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(target), StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(path,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                deleted++;
            }
            catch (Exception ex)
            {
                failed.Add($"{path}\n  {ex.Message}");
                continue;
            }
            var tab = FindFileTab(path);
            if (tab != null) CloseTab(tabControl.TabPages.IndexOf(tab));
            _recent.Remove(path);
        }

        OpenConversationFile(target);   // 목록도 새로 채운다
        lblStatus.Text = $"{paths.Count}개 파일의 기록 {count}개를 병합하고 원본 {deleted}개를 휴지통으로 보냈습니다: {target}";
        if (failed.Count > 0)
            MessageBox.Show(this, "병합은 끝났지만 다음 원본 파일을 삭제하지 못했습니다.\n\n" + string.Join("\n", failed), "병합",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    /// <summary>파일 이름에 넣을 이 PC 의 이름 (conv-logger 와 같은 규칙: 쓸 수 없는 문자와 '.' 은 '_').</summary>
    private static string CurrentMachineName()
    {
        var raw = (Environment.GetEnvironmentVariable("COMPUTERNAME") ?? Environment.MachineName).Trim();
        var safe = System.Text.RegularExpressions.Regex.Replace(raw, @"[\\/:*?""<>|.\s]", "_");
        return safe.Length > 0 ? safe : "unknown";
    }

    /// <summary>항목을 선택했을 때 그 파일의 탭이 이미 열려 있으면 그 탭을 활성화한다 (다시 읽지는 않음).</summary>
    private void lstRecent_SelectedIndexChanged(object? sender, EventArgs e)
    {
        UpdateRecentButtons();
        if (_populatingRecent) return;
        if (lstRecent.SelectedItems.Count == 0 || lstRecent.SelectedItems[0].Tag is not string path) return;
        var tab = FindFileTab(path);
        if (tab != null && tabControl.SelectedTab != tab) tabControl.SelectedTab = tab;
    }

    /// <summary>항목을 더블 클릭하거나 Enter 키를 누르면 오른쪽 탭 뷰에서 연다.</summary>
    private void lstRecent_ItemActivate(object? sender, EventArgs e)
    {
        if (lstRecent.SelectedItems.Count == 0 || lstRecent.SelectedItems[0].Tag is not string path) return;

        if (!File.Exists(path))
        {
            var answer = MessageBox.Show(this,
                $"파일을 찾을 수 없습니다.\n{path}\n\n목록에서 제거할까요?",
                "열었던 파일", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (answer == DialogResult.Yes)
            {
                _recent.Remove(path);
                PopulateRecent();
            }
            return;
        }
        OpenConversationFile(path);
    }

    /// <param name="resetSessionSort">true 면 세션 목록의 정렬을 풀고 기본 순서(최근 세션이 위)로 보여준다 (F5).</param>
    private void LoadHistory(bool resetSessionSort = false)
    {
        if (resetSessionSort) ResetSessionSort();
        if (!File.Exists(_path))
        {
            _entries = new();
            _checked.Clear();
            Populate();
            PopulateSessions();
            SetAllStatus($"파일이 없습니다: {_path}");
            return;
        }
        try
        {
            _entries = HistoryFile.Load(_path)
                .OrderByDescending(x => x.Time ?? DateTime.MinValue)   // 최근 질문이 위로
                .ToList();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"파일을 읽지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        _checked.Clear();
        Populate();
        PopulateSessions();
    }

    // ───────────── 왼쪽 아래: 세션 목록 ─────────────

    /// <summary>세션 목록을 정렬한 칼럼 (0: project, 1: sessionId). -1 이면 정렬하지 않은 기본 순서 (최근 세션이 위).</summary>
    private int _sessionSortColumn = -1;
    private bool _sessionSortAscending = true;

    /// <summary>
    /// 칼럼 머리글을 누르면 그 칼럼으로 오름차순 정렬하고, 같은 칼럼을 다시 누르면 내림차순으로 바꾼다.
    /// F5 (새로고침) 를 누르면 정렬하지 않은 기본 순서로 돌아간다.
    /// </summary>
    private void lstSessions_ColumnClick(object? sender, ColumnClickEventArgs e)
    {
        if (_sessionSortColumn == e.Column) _sessionSortAscending = !_sessionSortAscending;
        else (_sessionSortColumn, _sessionSortAscending) = (e.Column, true);

        lstSessions.ListViewItemSorter = new SessionComparer(_sessionSortColumn, _sessionSortAscending);   // 설정하면 바로 정렬된다
        UpdateSessionSortArrows();
        if (lstSessions.SelectedItems.Count > 0) lstSessions.SelectedItems[0].EnsureVisible();
    }

    /// <summary>세션 목록 정렬을 풀어, 다음에 채울 때 기본 순서로 보이게 한다.</summary>
    private void ResetSessionSort() => _sessionSortColumn = -1;

    /// <summary>문자열 비교 (대소문자 무시). 값이 같으면 다른 칼럼으로 비교해 순서가 항상 같게 한다.</summary>
    private sealed class SessionComparer(int column, bool ascending) : System.Collections.IComparer
    {
        public int Compare(object? x, object? y)
        {
            var a = (ListViewItem)x!;
            var b = (ListViewItem)y!;
            int r = string.Compare(a.SubItems[column].Text, b.SubItems[column].Text, StringComparison.CurrentCultureIgnoreCase);
            if (r == 0) r = string.Compare(a.SubItems[1 - column].Text, b.SubItems[1 - column].Text, StringComparison.CurrentCultureIgnoreCase);
            return ascending ? r : -r;
        }
    }

    // 칼럼 머리글의 정렬 화살표 (▲/▼) 표시
    private const int LVM_GETHEADER = 0x101F;
    private const int HDM_GETITEMW = 0x120B;
    private const int HDM_SETITEMW = 0x120C;
    private const int HDI_FORMAT = 0x0004;
    private const int HDF_SORTDOWN = 0x0200;
    private const int HDF_SORTUP = 0x0400;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct HDITEM
    {
        public int mask, cxy;
        public IntPtr pszText, hbm;
        public int cchTextMax, fmt;
        public IntPtr lParam;
        public int iImage, iOrder;
        public uint type;
        public IntPtr pvFilter;
        public uint state;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref HDITEM lParam);

    private void UpdateSessionSortArrows()
    {
        if (!lstSessions.IsHandleCreated) return;
        var header = SendMessage(lstSessions.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
        if (header == IntPtr.Zero) return;
        for (int i = 0; i < lstSessions.Columns.Count; i++)
        {
            var item = new HDITEM { mask = HDI_FORMAT };
            SendMessage(header, HDM_GETITEMW, i, ref item);
            item.fmt &= ~(HDF_SORTUP | HDF_SORTDOWN);
            if (i == _sessionSortColumn) item.fmt |= _sessionSortAscending ? HDF_SORTUP : HDF_SORTDOWN;
            SendMessage(header, HDM_SETITEMW, i, ref item);
        }
    }

    /// <summary>
    /// history.jsonl 의 sessionId 를 중복 없이 보여준다. 세션마다 가장 최근 질문의 timestamp 를 기준으로
    /// 최근 세션이 위로 오게 정렬하고, project 는 그 최근 질문의 것을 쓴다.
    /// "전체 기록" 탭의 검색과는 무관하고, 세션 목록의 검색 상자(project, sessionId)로만 거른다.
    /// </summary>
    private void PopulateSessions()
    {
        var all = _entries
            .Where(x => x.SessionId.Length > 0)
            .GroupBy(x => x.SessionId)
            .Select(g =>
            {
                var latest = g.MaxBy(x => x.Time ?? DateTime.MinValue)!;
                return (Id: g.Key, latest.Project, Last: latest.Time, First: g.Min(x => x.Time), Count: g.Count());
            })
            .OrderByDescending(s => s.Last ?? DateTime.MinValue)
            .ToList();
        var query = txtSessionSearch.Text.Trim();
        var sessions = query.Length == 0
            ? all
            : all.Where(s => s.Project.Contains(query, StringComparison.OrdinalIgnoreCase)
                          || s.Id.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();

        var selectedId = SelectedSession()?.Id;
        lstSessions.BeginUpdate();
        try
        {
            // 정렬기를 떼고 채워야 기본 순서(최근 세션이 위)로 들어간다. 정렬 중이면 다 채운 뒤 다시 정렬한다.
            lstSessions.ListViewItemSorter = null;
            lstSessions.Items.Clear();
            foreach (var s in sessions)
            {
                var item = new ListViewItem(s.Project)
                {
                    Tag = new SessionInfo(s.Id, s.Project),
                    ToolTipText = $"{s.Project}\nsessionId: {s.Id}\n" +
                                  $"질문 {s.Count}개 · {s.First:yyyy-MM-dd HH:mm:ss} ~ {s.Last:yyyy-MM-dd HH:mm:ss}",
                    Selected = s.Id == selectedId,
                };
                item.SubItems.Add(s.Id);
                lstSessions.Items.Add(item);
            }
            if (_sessionSortColumn >= 0)
                lstSessions.ListViewItemSorter = new SessionComparer(_sessionSortColumn, _sessionSortAscending);
        }
        finally
        {
            lstSessions.EndUpdate();
        }
        UpdateSessionSortArrows();
        if (lstSessions.SelectedItems.Count > 0) lstSessions.SelectedItems[0].EnsureVisible();
        lblSessions.Text = query.Length == 0 ? $"세션 목록 ({all.Count})" : $"세션 목록 ({sessions.Count}/{all.Count})";
        _sessionsColumnsUserSized = false;   // 목록을 새로 채울 때는 다시 내용에 맞춘다
        FitSessionColumns();
        btnOpenSession.Enabled = lstSessions.SelectedItems.Count > 0;
    }

    private void txtSessionSearch_TextChanged(object? sender, EventArgs e) => PopulateSessions();

    /// <summary>검색 상자에서 Esc 는 검색어를 지우고, ↓ 는 목록으로 옮겨 간다.</summary>
    private void txtSessionSearch_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape && txtSessionSearch.TextLength > 0)
        {
            txtSessionSearch.Clear();
            e.Handled = e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Down && lstSessions.Items.Count > 0)
        {
            lstSessions.Focus();
            if (lstSessions.SelectedItems.Count == 0) lstSessions.Items[0].Selected = true;
            (lstSessions.FocusedItem ?? lstSessions.SelectedItems[0]).Focused = true;
            e.Handled = e.SuppressKeyPress = true;
        }
    }

    private sealed record SessionInfo(string Id, string Project);

    private SessionInfo? SelectedSession() =>
        lstSessions.SelectedItems.Count > 0 ? lstSessions.SelectedItems[0].Tag as SessionInfo : null;

    /// <summary>
    /// 세션 항목을 더블 클릭(또는 Enter)하면 그 project 디렉터리의 대화 기록 파일 중
    /// 가장 최신 날짜의 .claude.conv.*.txt 를 탭 뷰로 연다.
    /// </summary>
    private void lstSessions_ItemActivate(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;
        if (!Directory.Exists(s.Project))
        {
            MessageBox.Show(this, $"project 디렉터리가 없습니다.\n{s.Project}", "대화 기록 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var file = FindLatestConvFile(s.Project);
        if (file == null)
        {
            MessageBox.Show(this, $"project 디렉터리에 .claude.conv.*.txt 파일이 없습니다.\n{s.Project}",
                "대화 기록 열기", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        OpenConversationFile(file);
    }

    // conv-logger 가 만드는 이름: .claude.conv.[컴퓨터 이름].2026-11-25.txt, 크기가 커지면 ...2026-11-25-2.txt, -3 ...
    // 컴퓨터 이름이 없는 예전 형식(.claude.conv.2026-11-25.txt)도 받는다.
    // "병합"으로 만든 파일은 날짜 대신 기간이 들어간다: .claude.conv.[컴퓨터 이름].2026-11-25~2026-12-03.txt
    private static readonly System.Text.RegularExpressions.Regex ConvFileName =
        new(@"^\.claude\.conv\.(?:(?<machine>[^.]+)\.)?(?<date>\d{4}-\d{2}-\d{2})(?:~(?<end>\d{4}-\d{2}-\d{2}))?(?:-(?<part>\d+))?\.txt$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// 디렉터리의 .claude.conv.*.txt 중 가장 최신 파일. 파일 이름의 날짜(같은 날짜면 뒤 번호)가 기준이고,
    /// 이름에서 날짜를 읽을 수 없는 파일은 수정한 날짜를 쓴다. 없으면 null.
    /// </summary>
    internal static string? FindLatestConvFile(string dir) => ListConvFiles(dir).FirstOrDefault();

    /// <summary>
    /// 디렉터리의 .claude.conv.*.txt 파일을 최신 것부터(날짜, 같은 날짜면 나눈 번호, 수정 시각 순) 돌려준다.
    /// 디렉터리가 없거나 읽을 수 없으면 빈 목록.
    /// </summary>
    internal static List<string> ListConvFiles(string dir)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return [];
        try
        {
            return Directory.EnumerateFiles(dir, ".claude.conv.*.txt")
                .Select(path =>
                {
                    var m = ConvFileName.Match(Path.GetFileName(path));
                    var modified = File.GetLastWriteTime(path);
                    var date = m.Success && DateTime.TryParseExact(m.Groups["date"].Value, "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
                        ? d : modified.Date;
                    int part = m.Success && m.Groups["part"].Success ? int.Parse(m.Groups["part"].Value) : 1;
                    return (path, date, part, modified);
                })
                .OrderByDescending(x => x.date)
                .ThenByDescending(x => x.part)
                .ThenByDescending(x => x.modified)
                .Select(x => x.path)
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>
    /// 우클릭 메뉴는 항목 위에서만 연다. 마우스로 연 경우 그 위치의 항목을 선택하고,
    /// 키보드(메뉴 키, Shift+F10)로 연 경우에는 선택된 항목이 있을 때만 연다.
    /// </summary>
    private void mnuSessions_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        var hit = lstSessions.HitTest(lstSessions.PointToClient(Cursor.Position)).Item;
        if (hit != null)
        {
            if (!hit.Selected)
            {
                lstSessions.SelectedItems.Clear();
                hit.Selected = true;
            }
            hit.Focused = true;
        }
        e.Cancel = SelectedSession() == null;
        if (!e.Cancel)
        {
            var s = SelectedSession()!;
            FillSessionLogsMenu(s);
            // 병합은 로그 파일이 2개 이상일 때만 의미가 있다.
            mnuSessionMergeLogs.Enabled = ListConvFiles(s.Project).Count >= 2;
        }
    }

    /// <summary>"로그 보기" 하위 메뉴를 세션의 project 디렉터리에 있는 .claude.conv.*.txt 파일(최신 것부터)로 채운다.</summary>
    private void FillSessionLogsMenu(SessionInfo s)
    {
        // Dispose 하면 항목이 컬렉션에서 빠지므로 배열로 복사한 뒤 지운다.
        var old = mnuSessionLogs.DropDownItems.Cast<ToolStripItem>().ToArray();
        mnuSessionLogs.DropDownItems.Clear();
        foreach (var item in old) item.Dispose();
        mnuSessionLogs.DropDown.ShowItemToolTips = true;   // 항목에 마우스를 올리면 전체 경로를 보여 준다
        var files = ListConvFiles(s.Project);
        if (files.Count == 0)
        {
            mnuSessionLogs.DropDownItems.Add(new ToolStripMenuItem("(로그 파일 없음)") { Enabled = false });
            return;
        }
        foreach (var file in files)
        {
            var item = new ToolStripMenuItem(Path.GetFileName(file).Replace("&", "&&")) { Tag = file, ToolTipText = file };
            item.Click += mnuSessionLogFile_Click;
            mnuSessionLogs.DropDownItems.Add(item);
        }
    }

    /// <summary>
    /// "로그 병합": 세션의 project 디렉터리에 있는 모든 .claude.conv.*.txt 를 "열었던 파일"의 "병합"과 같이 합친다.
    /// 원본이 모두 휴지통으로 가므로 먼저 확인을 받는다.
    /// </summary>
    private void mnuSessionMergeLogs_Click(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;
        var files = ListConvFiles(s.Project);
        if (files.Count < 2)
        {
            MessageBox.Show(this, $"병합할 로그 파일이 2개 이상 있어야 합니다.\n{s.Project}", "로그 병합",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var names = string.Join("\n", files.Take(15).Select(Path.GetFileName)) +
            (files.Count > 15 ? $"\n... 외 {files.Count - 15}개" : "");
        var answer = MessageBox.Show(this,
            $"{s.Project}\n디렉터리의 로그 파일 {files.Count}개를 하나로 병합할까요?\n\n{names}\n\n(병합한 뒤 원본 파일은 휴지통으로 이동합니다.)",
            "로그 병합", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button1);
        if (answer != DialogResult.Yes) return;
        MergeConvFiles(files);
    }

    private void mnuSessionLogFile_Click(object? sender, EventArgs e)
    {
        if (sender is ToolStripItem { Tag: string file }) OpenConversationFile(file);
    }

    /// <summary>
    /// 우클릭 메뉴 "디렉터리 열기": 선택한 세션의 project 디렉터리를 연다.
    /// TinyExplorer 가 "시작" 메뉴에 등록돼 있으면 "texp [디렉터리]", 아니면 탐색기로 연다.
    /// </summary>
    private void mnuSessionOpenFolder_Click(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;
        if (!Directory.Exists(s.Project))
        {
            MessageBox.Show(this, $"project 디렉터리가 없습니다.\n{s.Project}", "디렉터리 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(FolderOpener.ForDirectory(s.Project))?.Dispose();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"디렉터리를 열지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>우클릭 메뉴 "터미널로 열기": project 디렉터리를 시작 디렉터리로 새 명령 창을 연다.</summary>
    private void mnuSessionOpenTerminal_Click(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;
        if (!Directory.Exists(s.Project))
        {
            MessageBox.Show(this, $"project 디렉터리가 없습니다.\n{s.Project}", "터미널로 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(
                new System.Diagnostics.ProcessStartInfo("cmd.exe") { WorkingDirectory = s.Project, UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"명령 창을 열지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>우클릭 메뉴 "세션 명령어 복사": "claude --resume &lt;sessionId&gt;" 를 클립보드에 복사한다.</summary>
    private void mnuSessionCopyCommand_Click(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;
        var command = $"claude --resume {s.Id}";
        try
        {
            // 다른 프로그램이 클립보드를 잡고 있으면 잠깐 기다리며 몇 번 다시 시도한다.
            Clipboard.SetDataObject(command, copy: true, retryTimes: 5, retryDelay: 100);
            lblStatus.Text = $"클립보드에 복사했습니다: {command}";
        }
        catch (System.Runtime.InteropServices.ExternalException ex)
        {
            MessageBox.Show(this, $"클립보드에 복사하지 못했습니다.\n{ex.Message}", "세션 명령어 복사", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>"세션 열기" 버튼은 세션이 선택됐을 때만 누를 수 있다.</summary>
    private void lstSessions_SelectedIndexChanged(object? sender, EventArgs e) =>
        btnOpenSession.Enabled = lstSessions.SelectedItems.Count > 0;

    /// <summary>
    /// 선택한 세션의 project 디렉터리를 현재 디렉터리로 한 명령 창을 열고
    /// "claude --resume &lt;sessionId&gt;" 로 그 세션을 이어서 시작한다.
    /// </summary>
    private void btnOpenSession_Click(object? sender, EventArgs e)
    {
        if (SelectedSession() is not { } s) return;

        // sessionId 는 명령줄에 그대로 들어가므로 UUID 형식만 허용한다.
        if (!Guid.TryParse(s.Id, out _))
        {
            MessageBox.Show(this, $"sessionId 형식이 올바르지 않습니다.\n{s.Id}", "세션 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!Directory.Exists(s.Project))
        {
            MessageBox.Show(this, $"project 디렉터리가 없습니다.\n{s.Project}", "세션 열기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!SessionTranscriptExists(s.Id))
        {
            var answer = MessageBox.Show(this,
                $"이 세션의 대화 기록 파일을 찾을 수 없습니다.\n(~\\.claude\\projects 아래 {s.Id}.jsonl)\n\n" +
                "오래된 세션은 정리되어 이어서 시작하지 못할 수 있습니다. 그래도 실행할까요?",
                "세션 열기", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
        }

        try
        {
            System.Diagnostics.Process.Start(BuildResumeStartInfo(s.Project, s.Id));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"명령 창을 열지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>project 디렉터리에서 새 명령 창을 열어 claude --resume 을 실행한다 (끝나도 창은 남는다).</summary>
    internal static System.Diagnostics.ProcessStartInfo BuildResumeStartInfo(string project, string sessionId) =>
        new("cmd.exe", $"/k claude --resume {sessionId}")
        {
            WorkingDirectory = project,
            UseShellExecute = true,   // 새 콘솔 창으로 띄운다
        };

    /// <summary>~\.claude\projects\&lt;프로젝트 폴더&gt;\&lt;sessionId&gt;.jsonl 이 있는지</summary>
    private static bool SessionTranscriptExists(string sessionId)
    {
        var projects = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");
        if (!Directory.Exists(projects)) return false;
        try
        {
            return Directory.EnumerateDirectories(projects)
                .Any(d => File.Exists(Path.Combine(d, sessionId + ".jsonl")));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// 칼럼 폭을 내용에 맞추되, 긴 project 경로 때문에 sessionId 가 화면 밖으로 밀리지 않도록
    /// project 칼럼은 목록 폭의 절반까지로 제한한다 (전체 값은 툴팁에 표시).
    /// </summary>
    private void FitSessionColumns()
    {
        if (_fittingSessions) return;   // 폭 조정 중에 다시 불리지 않도록
        _fittingSessions = true;
        try
        {
            FitSessionColumnsCore();
            _sessionsFittedWidth = lstSessions.ClientSize.Width;
        }
        finally
        {
            _fittingSessions = false;
        }
    }

    private bool _fittingSessions;
    private int _sessionsFittedWidth = -1;
    /// <summary>사용자가 마우스로 칼럼 폭을 바꿨으면, 목록을 새로 채우기 전까지 자동 맞춤을 하지 않는다.</summary>
    private bool _sessionsColumnsUserSized;

    private void lstSessions_ColumnWidthChanged(object? sender, ColumnWidthChangedEventArgs e)
    {
        if (!_fittingSessions) _sessionsColumnsUserSized = true;
    }

    private void FitSessionColumnsCore()
    {
        var style = lstSessions.Items.Count > 0 ? ColumnHeaderAutoResizeStyle.ColumnContent : ColumnHeaderAutoResizeStyle.HeaderSize;
        lstSessions.AutoResizeColumn(colSessionProject.Index, style);
        lstSessions.AutoResizeColumn(colSessionId.Index, style);
        int half = lstSessions.ClientSize.Width / 2;
        if (half > 0 && colSessionProject.Width > half) colSessionProject.Width = half;
    }

    /// <summary>목록 폭이 실제로 바뀌었고 사용자가 칼럼 폭을 직접 조정하지 않았을 때만 다시 맞춘다.</summary>
    private void lstSessions_Resize(object? sender, EventArgs e)
    {
        if (_sessionsColumnsUserSized || lstSessions.ClientSize.Width == _sessionsFittedWidth) return;
        FitSessionColumns();
    }

    /// <summary>목록에 적용 중인 검색어. 검색 상자에서 Enter 를 눌러야 바뀐다.</summary>
    private string _searchText = "";

    private void Populate()
    {
        var filter = _searchText;
        bool searchTime = chkSearchTime.Checked, searchProject = chkSearchProject.Checked, searchDisplay = chkSearchDisplay.Checked;
        _populating = true;
        listView.BeginUpdate();
        try
        {
            listView.Items.Clear();
            var items = new List<ListViewItem>();
            foreach (var en in _entries)
            {
                var time = en.Time?.ToString("yyyy-MM-dd HH:mm:ss") ?? "";
                // 체크된 칼럼 중 하나라도 검색어를 포함하면 보여 준다 (아무 칼럼도 체크하지 않으면 아무것도 맞지 않는다).
                if (filter.Length > 0 &&
                    !(searchTime && time.Contains(filter, StringComparison.OrdinalIgnoreCase)) &&
                    !(searchProject && en.Project.Contains(filter, StringComparison.OrdinalIgnoreCase)) &&
                    !(searchDisplay && en.Display.Contains(filter, StringComparison.OrdinalIgnoreCase)))
                    continue;

                var display = en.Display.Replace("\r", " ").Replace("\n", " ");
                if (display.Length > 500) display = display[..500] + "…";
                if (en.PastedCount > 0) display += $"  [붙여넣기 {en.PastedCount}개]";

                var item = new ListViewItem(time)
                {
                    Tag = en,
                    Checked = _checked.Contains(en),
                };
                item.SubItems.Add(en.Project);
                item.SubItems.Add(display);
                items.Add(item);
            }
            listView.Items.AddRange(items.ToArray());
        }
        finally
        {
            listView.EndUpdate();
            _populating = false;
        }
        txtDetail.Clear();
        FitTimeColumn();
        FitDisplayColumn();
        UpdateStatus();
    }

    /// <summary>"시간" 칼럼을 시간 텍스트(체크박스 포함)가 모두 보이도록 넓힌다.</summary>
    private void FitTimeColumn()
    {
        int textWidth = TextRenderer.MeasureText("0000-00-00 00:00:00", listView.Font).Width;
        int checkBoxWidth = SystemInformation.MenuCheckSize.Width + LogicalToDeviceUnits(8);
        int width = textWidth + checkBoxWidth + LogicalToDeviceUnits(12);
        if (listView.Items.Count > 0)
        {
            // 실제 내용 기준 자동 맞춤 결과가 더 크면 그 값을 사용
            listView.AutoResizeColumn(colTime.Index, ColumnHeaderAutoResizeStyle.ColumnContent);
            width = Math.Max(width, colTime.Width);
        }
        colTime.Width = width;
    }

    /// <summary>"질문" 칼럼이 목록의 남은 폭을 모두 차지하도록 맞춘다.</summary>
    private void FitDisplayColumn()
    {
        int others = colTime.Width + colProject.Width;
        int width = listView.ClientSize.Width - others;
        colDisplay.Width = Math.Max(width, LogicalToDeviceUnits(100));
    }

    private void listView_Resize(object? sender, EventArgs e) => FitDisplayColumn();

    private string _allStatus = "";

    private void UpdateStatus()
    {
        var visibleChecked = listView.CheckedItems.Count;
        SetAllStatus($"전체 {_entries.Count}개 · 표시 {listView.Items.Count}개 · 선택 {visibleChecked}개   |   {_path}");
        btnDelete.Text = visibleChecked > 0 ? $"삭제 ({visibleChecked})" : "삭제";
        btnDelete.Enabled = visibleChecked > 0;
    }

    /// <summary>"전체 기록" 탭의 상태 문구. 그 탭이 보일 때만 상태 표시줄에 반영한다.</summary>
    private void SetAllStatus(string text)
    {
        _allStatus = text;
        if (tabControl.SelectedTab == tabAll) lblStatus.Text = text;
    }

    // ───────────── 파일 메뉴 / 탭 ─────────────

    private void mnuOpen_Click(object? sender, EventArgs e)
    {
        if (openFileDialog.ShowDialog(this) != DialogResult.OK) return;
        OpenConversationFile(openFileDialog.FileName);
    }

    private void mnuExit_Click(object? sender, EventArgs e) => Close();

    /// <summary>도움말 > 정보: 프로그램 정보 대화상자</summary>
    private void mnuAbout_Click(object? sender, EventArgs e) =>
        // 업데이트 메뉴와 같이, 메뉴 클릭 처리를 먼저 끝낸 뒤 모달 창을 띄운다.
        BeginInvoke(() =>
        {
            using var dlg = new AboutForm();
            dlg.ShowDialog(this);
        });

    /// <summary>GitHub Releases 에서 최신 버전을 확인하고, 있으면 내려받아 설치한다 (설치를 시작하면 프로그램을 끝낸다).</summary>
    private void mnuUpdate_Click(object? sender, EventArgs e) =>
        // 메뉴 클릭 처리를 먼저 끝낸 뒤 창을 띄운다. 클릭 처리 안에서 모달 창을 띄우면
        // 접근성 도구(UI Automation)로 메뉴를 실행했을 때 그 호출이 창이 닫힐 때까지 묶여 시간 초과된다.
        BeginInvoke(() =>
        {
            using var dlg = new UpdateForm();
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.UpdateStarted) Close();
        });

    // ───────────── Run at startup (HKCU\...\Run) ─────────────

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "ClaudeHistory";

    /// <summary>레지스트리에 기록할 값: 따옴표로 감싼 현재 실행 파일 경로</summary>
    private static string RunCommand => $"\"{Application.ExecutablePath}\"";

    /// <summary>Run 키에 이 프로그램(현재 실행 파일 경로)이 등록돼 있는지</summary>
    internal static bool IsRunAtStartupEnabled()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath);
        return key?.GetValue(RunValueName) is string v &&
               string.Equals(v.Trim().Trim('"'), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
    }

    internal static void SetRunAtStartup(bool enable)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enable) key.SetValue(RunValueName, RunCommand, Microsoft.Win32.RegistryValueKind.String);
        else key.DeleteValue(RunValueName, throwOnMissingValue: false);
    }

    /// <summary>메뉴를 열 때마다 레지스트리의 실제 상태로 체크 표시를 맞춘다.</summary>
    private void mnuFile_DropDownOpening(object? sender, EventArgs e)
    {
        mnuRunAtStartup.Checked = IsRunAtStartupEnabled();
        mnuBackupOnChange.Checked = AppOptions.BackupOnChange;
    }

    private void mnuView_DropDownOpening(object? sender, EventArgs e) =>
        mnuDarkTheme.Checked = AppOptions.DarkTheme;

    /// <summary>"다크 테마" 옵션을 바꾸고 바로 적용한다. 설정은 다음 실행 때도 유지된다.</summary>
    private void mnuDarkTheme_Click(object? sender, EventArgs e)
    {
        AppOptions.DarkTheme = !AppOptions.DarkTheme;
        mnuDarkTheme.Checked = AppOptions.DarkTheme;
        BeginInvoke(ApplyTheme);   // 메뉴가 닫힌 뒤에 창을 다시 만든다
    }

    /// <summary>설정에 맞춰 창의 테마를 바꾼다.</summary>
    private void ApplyTheme()
    {
        // 목록이 항목을 다시 넣는 동안 항목마다 오는 체크/선택 이벤트는 무시한다 (항목이 많으면 매우 느려진다).
        _populating = _populatingRecent = true;
        try
        {
            Theme.Switch(this, AppOptions.DarkTheme);
        }
        finally
        {
            _populating = _populatingRecent = false;
        }
        UpdateRecentButtons();
        UpdateSessionSortArrows();   // 머리글의 정렬 화살표는 핸들을 다시 만들면 사라진다
    }

    /// <summary>"변경 시 .bak 백업" 옵션: 파일에서 항목을 삭제하기 전에 원본을 "[파일].bak" 으로 남길지 (기본값 꺼짐).</summary>
    private void mnuBackupOnChange_Click(object? sender, EventArgs e)
    {
        AppOptions.BackupOnChange = !AppOptions.BackupOnChange;
        mnuBackupOnChange.Checked = AppOptions.BackupOnChange;
        lblStatus.Text = AppOptions.BackupOnChange
            ? "파일을 바꾸기 전에 원본을 .bak 으로 백업합니다."
            : "파일을 바꿀 때 .bak 백업을 만들지 않습니다.";
    }

    private void mnuRunAtStartup_Click(object? sender, EventArgs e)
    {
        try
        {
            SetRunAtStartup(!IsRunAtStartupEnabled());
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            MessageBox.Show(this, $"시작 프로그램 설정을 바꾸지 못했습니다.\n{ex.Message}", "Run at startup",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        mnuRunAtStartup.Checked = IsRunAtStartupEnabled();
        lblStatus.Text = mnuRunAtStartup.Checked
            ? "Windows 시작 시 자동 실행하도록 등록했습니다."
            : "Windows 시작 시 자동 실행 등록을 해제했습니다.";
    }

    /// <summary>해당 파일이 열려 있는 탭, 없으면 null</summary>
    private TabPage? FindFileTab(string fullPath)
    {
        foreach (TabPage page in tabControl.TabPages)
        {
            if (page.Tag is ConversationView view &&
                string.Equals(view.FilePath, fullPath, StringComparison.OrdinalIgnoreCase))
                return page;
        }
        return null;
    }

    /// <summary>대화 기록 파일을 새 탭으로 연다. 이미 열려 있으면 그 탭을 다시 읽어 보여준다.</summary>
    private void OpenConversationFile(string path)
    {
        var full = Path.GetFullPath(path);
        if (File.Exists(full))
        {
            _recent.Add(full);              // 열었던 파일 목록 맨 위로
            PopulateRecent(selectPath: full);
        }

        var opened = FindFileTab(full);
        if (opened != null)
        {
            tabControl.SelectedTab = opened;
            ((ConversationView)opened.Tag!).LoadFile();
            return;
        }

        var view = new ConversationView(full);
        var tab = new TabPage(FileTabTitle(full))
        {
            Tag = view,
            ToolTipText = full,
            UseVisualStyleBackColor = true,
            Padding = new Padding(3),
        };
        view.StatusChanged += (_, _) =>
        {
            if (tabControl.SelectedTab == tab) lblStatus.Text = view.StatusText;
        };
        tab.Controls.Add(view);
        Theme.Apply(tab);
        tabControl.ShowToolTips = true;
        tabControl.TabPages.Add(tab);
        tabControl.SelectedTab = tab;
    }

    private void tabControl_SelectedIndexChanged(object? sender, EventArgs e)
    {
        lblStatus.Text = tabControl.SelectedTab?.Tag switch
        {
            ConversationView view => view.StatusText,
            MemoView memo => memo.StatusText,
            _ => _allStatus,
        };
    }

    // ───────────── 탭 닫기 (× 버튼, 마우스 가운데 버튼) ─────────────

    private int _hoverCloseIndex = -1;

    /// <summary>"전체 기록"과 "메모" 탭을 제외한 파일 탭만 닫을 수 있다.</summary>
    private bool IsClosable(int index) =>
        index >= 0 && index < tabControl.TabCount && tabControl.TabPages[index] is var page && page != tabAll && page != _memoTab;

    /// <summary>탭 머리글 오른쪽의 × 버튼 영역</summary>
    private Rectangle GetCloseRect(int index)
    {
        var r = tabControl.GetTabRect(index);
        int size = LogicalToDeviceUnits(14);
        int right = LogicalToDeviceUnits(6);
        return new Rectangle(r.Right - right - size, r.Top + (r.Height - size) / 2, size, size);
    }

    private int HitTestClose(Point p)
    {
        for (int i = 0; i < tabControl.TabCount; i++)
            if (IsClosable(i) && GetCloseRect(i).Contains(p)) return i;
        return -1;
    }

    private void tabControl_DrawItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= tabControl.TabCount) return;
        var page = tabControl.TabPages[e.Index];
        var r = tabControl.GetTabRect(e.Index);
        var g = e.Graphics;

        if (e.Index == tabControl.SelectedIndex)
        {
            using var selected = new SolidBrush(SystemColors.Window);
            g.FillRectangle(selected, Rectangle.Inflate(r, -1, -1));
        }

        if (!IsClosable(e.Index))
        {
            TextRenderer.DrawText(g, page.Text, tabControl.Font, r, SystemColors.ControlText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return;
        }

        var close = GetCloseRect(e.Index);
        int left = LogicalToDeviceUnits(6), gap = LogicalToDeviceUnits(4);
        var textRect = new Rectangle(r.X + left, r.Y, close.Left - gap - (r.X + left), r.Height);
        TextRenderer.DrawText(g, page.Text, tabControl.Font, textRect, SystemColors.ControlText,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        bool hover = e.Index == _hoverCloseIndex;
        var oldMode = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        if (hover)
        {
            using var bg = new SolidBrush(Color.FromArgb(232, 17, 35));
            g.FillRectangle(bg, close);
        }
        int inset = LogicalToDeviceUnits(4);
        using (var pen = new Pen(hover ? Color.White : SystemColors.ControlDarkDark, Math.Max(1.5f, LogicalToDeviceUnits(15) / 10f)))
        {
            g.DrawLine(pen, close.Left + inset, close.Top + inset, close.Right - inset - 1, close.Bottom - inset - 1);
            g.DrawLine(pen, close.Right - inset - 1, close.Top + inset, close.Left + inset, close.Bottom - inset - 1);
        }
        g.SmoothingMode = oldMode;
    }

    private void tabControl_MouseMove(object? sender, MouseEventArgs e) => SetHoverClose(HitTestClose(e.Location));

    private void tabControl_MouseLeave(object? sender, EventArgs e) => SetHoverClose(-1);

    private void SetHoverClose(int index)
    {
        if (index == _hoverCloseIndex) return;
        if (IsClosable(_hoverCloseIndex)) tabControl.Invalidate(tabControl.GetTabRect(_hoverCloseIndex));
        _hoverCloseIndex = index;
        if (IsClosable(index)) tabControl.Invalidate(tabControl.GetTabRect(index));
    }

    /// <summary>
    /// × 버튼을 왼쪽 클릭하거나, 탭을 가운데 버튼으로 클릭하면 닫는다.
    /// 탭 머리글을 오른쪽 클릭하면 탭 메뉴(Close all tabs)를 띄운다.
    /// </summary>
    private void tabControl_MouseUp(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            for (int i = 0; i < tabControl.TabCount; i++)
            {
                if (tabControl.GetTabRect(i).Contains(e.Location))
                {
                    mnuCloseAllTabs.Enabled = Enumerable.Range(0, tabControl.TabCount).Any(IsClosable);
                    mnuTabs.Show(tabControl, e.Location);
                    return;
                }
            }
        }
        else if (e.Button == MouseButtons.Left)
        {
            int i = HitTestClose(e.Location);
            if (i >= 0) CloseTab(i);
        }
        else if (e.Button == MouseButtons.Middle)
        {
            for (int i = 0; i < tabControl.TabCount; i++)
            {
                if (IsClosable(i) && tabControl.GetTabRect(i).Contains(e.Location))
                {
                    CloseTab(i);
                    return;
                }
            }
        }
    }

    /// <summary>탭 메뉴 > Close all tabs: "전체 기록"과 "메모"를 뺀 모든 탭을 닫는다.</summary>
    private void mnuCloseAllTabs_Click(object? sender, EventArgs e)
    {
        // 닫을 탭을 보고 있었다면 먼저 "전체 기록"으로 옮겨, 닫는 동안 다른 탭으로 차례로 옮겨 가지 않게 한다.
        if (IsClosable(tabControl.SelectedIndex)) tabControl.SelectedTab = tabAll;
        for (int i = tabControl.TabCount - 1; i >= 0; i--)
            if (IsClosable(i)) CloseTab(i);
    }

    private void CloseTab(int index)
    {
        if (!IsClosable(index)) return;
        var page = tabControl.TabPages[index];
        if (tabControl.SelectedIndex == index)
        {
            // 닫는 탭이 선택 중이면 오른쪽 탭, 없으면 왼쪽 탭을 선택
            tabControl.SelectedIndex = index + 1 < tabControl.TabCount ? index + 1 : index - 1;
        }
        _hoverCloseIndex = -1;
        tabControl.TabPages.Remove(page);
        page.Dispose();
    }

    private void listView_ItemChecked(object? sender, ItemCheckedEventArgs e)
    {
        if (_populating) return;
        if (e.Item.Tag is HistoryEntry en)
        {
            if (e.Item.Checked) _checked.Add(en); else _checked.Remove(en);
        }
        UpdateStatus();
    }

    private void listView_SelectedIndexChanged(object? sender, EventArgs e)
    {
        if (listView.SelectedItems.Count == 0 || listView.SelectedItems[0].Tag is not HistoryEntry en)
        {
            txtDetail.Clear();
            return;
        }
        txtDetail.Text =
            $"시간: {en.Time:yyyy-MM-dd HH:mm:ss}\r\n" +
            $"프로젝트: {en.Project}\r\n" +
            $"세션: {en.SessionId}\r\n" +
            (en.PastedCount > 0 ? $"붙여넣은 내용: {en.PastedCount}개\r\n" : "") +
            "----------------------------------------\r\n" +
            en.Display.Replace("\r\n", "\n").Replace("\n", "\r\n");
    }

    private void listView_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Delete)
        {
            DeleteSelected();
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.A)
        {
            SetAllChecked(true);
            e.Handled = true;
        }
    }

    private void MainForm_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5)
        {
            // 세션 목록에 포커스가 있으면 세션 목록을, 아니면 현재 보고 있는 탭을 다시 읽는다.
            // history.jsonl 을 다시 읽을 때는 세션 목록의 정렬도 풀어 기본 순서(최근 세션이 위)로 보여준다.
            if (lstSessions.ContainsFocus) LoadHistory(resetSessionSort: true);
            else if (tabControl.SelectedTab?.Tag is ConversationView view) view.LoadFile();
            else if (tabControl.SelectedTab?.Tag is MemoView memo) memo.LoadFile();
            else LoadHistory(resetSessionSort: true);
            e.Handled = true;
        }
    }

    /// <summary>Enter 를 누르면 검색한다. 한글 조합이 끝난 뒤의 글자를 읽도록 KeyDown 대신 KeyPress 에서 처리한다.</summary>
    private void txtSearch_KeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar != '\r') return;
        e.Handled = true;   // 경고음 방지
        _searchText = txtSearch.Text.Trim();
        Populate();
    }

    private void btnRefresh_Click(object? sender, EventArgs e) => LoadHistory();

    /// <summary>history.jsonl 파일을 메모장으로 연다.</summary>
    private void btnOpenHistoryFile_Click(object? sender, EventArgs e)
    {
        if (!File.Exists(_path))
        {
            MessageBox.Show(this, $"파일이 없습니다.\n{_path}", "파일 보기", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try
        {
            System.Diagnostics.Process.Start(BuildNotepadStartInfo(_path));
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"메모장을 열지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    internal static System.Diagnostics.ProcessStartInfo BuildNotepadStartInfo(string path) =>
        new("notepad.exe", $"\"{path}\"") { UseShellExecute = true };

    private void btnCheckAll_Click(object? sender, EventArgs e) => SetAllChecked(true);

    private void btnUncheckAll_Click(object? sender, EventArgs e) => SetAllChecked(false);

    private void btnDelete_Click(object? sender, EventArgs e) => DeleteChecked();

    private void SetAllChecked(bool value)
    {
        _populating = true;
        listView.BeginUpdate();
        try
        {
            foreach (ListViewItem item in listView.Items)
            {
                item.Checked = value;
                if (item.Tag is HistoryEntry en)
                {
                    if (value) _checked.Add(en); else _checked.Remove(en);
                }
            }
        }
        finally
        {
            listView.EndUpdate();
            _populating = false;
        }
        UpdateStatus();
    }

    /// <summary>현재 화면에 보이는 항목 중 체크된 것들을 삭제</summary>
    private void DeleteChecked()
    {
        var targets = listView.CheckedItems.Cast<ListViewItem>()
            .Select(i => i.Tag).OfType<HistoryEntry>().ToList();
        if (targets.Count == 0)
        {
            MessageBox.Show(this, "삭제할 항목을 체크해 주세요.", "삭제", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        DeleteEntries(targets);
    }

    /// <summary>Del 키: 목록에서 현재 선택(하이라이트)된 항목을 삭제</summary>
    private void DeleteSelected()
    {
        var targets = listView.SelectedItems.Cast<ListViewItem>()
            .Select(i => i.Tag).OfType<HistoryEntry>().ToList();
        if (targets.Count == 0) return;

        int firstIndex = listView.SelectedIndices.Count > 0 ? listView.SelectedIndices[0] : -1;
        if (DeleteEntries(targets) && firstIndex >= 0 && listView.Items.Count > 0)
        {
            // 삭제한 위치의 다음 항목을 선택해 연속 삭제가 편하도록
            int idx = Math.Min(firstIndex, listView.Items.Count - 1);
            listView.Items[idx].Selected = true;
            listView.Items[idx].Focused = true;
            listView.EnsureVisible(idx);
        }
    }

    /// <summary>질문이 아닌 명령어(/context, !dir 등) 기록을 모두 삭제</summary>
    private void btnDeleteCommands_Click(object? sender, EventArgs e)
    {
        var targets = _entries.Where(x => x.IsCommand).ToList();
        if (targets.Count == 0)
        {
            MessageBox.Show(this, "삭제할 명령어 기록이 없습니다.", "명령어 삭제", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var summary = string.Join("\n", targets
            .GroupBy(x => x.CommandName)
            .OrderByDescending(g => g.Count())
            .Take(15)
            .Select(g => $"  {g.Key}  ({g.Count()})"));
        var groups = targets.Select(x => x.CommandName).Distinct().Count();
        if (groups > 15) summary += $"\n  … 외 {groups - 15}종";

        DeleteEntries(targets, $"명령어 기록 {targets.Count}개를 모두 삭제할까요?\n\n{summary}");
    }

    private bool DeleteEntries(List<HistoryEntry> targets, string? question = null)
    {
        question ??= $"선택한 {targets.Count}개 항목을 history.jsonl 에서 삭제할까요?";
        var answer = MessageBox.Show(this,
            question + (AppOptions.BackupOnChange ? "\n\n(삭제 전 원본은 history.jsonl.bak 으로 백업됩니다.)" : ""),
            "삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
        if (answer != DialogResult.Yes) return false;

        try
        {
            var removed = HistoryFile.Delete(_path, targets);
            LoadHistory();
            SetAllStatus($"{removed}개 항목을 삭제했습니다.   |   " + _allStatus);
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"삭제하지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }
}
