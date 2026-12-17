namespace ClaudeHistory;

/// <summary>
/// 대화 기록 텍스트 파일 하나를 보여주는 탭 내용.
/// "전체 기록" 탭과 같은 구성: 검색 + 목록(최근 항목이 위) + 상세 내용.
/// </summary>
public sealed class ConversationView : UserControl
{
    private readonly FlowLayoutPanel _topPanel = new();
    private readonly TextBox _txtSearch = new();
    private readonly Button _btnRefresh = new();
    private readonly Button _btnExportQuestions = new();
    private readonly SplitContainer _split = new();
    private readonly ListView _listView = new GridListView();
    private readonly ColumnHeader _colTime = new() { Text = "시간", Width = 150 };
    private readonly ColumnHeader _colTokens = new() { Text = "출력 토큰", Width = 90, TextAlign = HorizontalAlignment.Right };

    // 목록 위의 토큰 사용량 정보 (선택한 질문, 선택이 없으면 가장 최근 질문 기준)
    private readonly TableLayoutPanel _tokenPanel = new();
    private readonly Label _lblTokenTitle = new();
    private readonly Label _lblQuestionTokens = new();
    private readonly Label _lblSessionTokens = new();
    private readonly ColumnHeader _colQuestion = new() { Text = "질문", Width = 400 };
    private readonly ColumnHeader _colAnswer = new() { Text = "답변", Width = 400 };
    private readonly TextBox _txtDetail = new();

    private List<ConversationEntry> _entries = new();

    public string FilePath { get; }

    /// <summary>상태 표시줄에 보여줄 문구</summary>
    public string StatusText { get; private set; } = "";

    public event EventHandler? StatusChanged;

    public ConversationView(string filePath)
    {
        FilePath = filePath;

        var lblSearch = new Label { AutoSize = true, Margin = new Padding(3, 9, 3, 3), Text = "검색:" };
        _txtSearch.Margin = new Padding(3, 6, 12, 3);
        _txtSearch.Size = new Size(260, 23);
        _txtSearch.TextChanged += (_, _) => Populate();

        _btnRefresh.AutoSize = true;
        _btnRefresh.Text = "새로고침 (F5)";
        _btnRefresh.Click += (_, _) => LoadFile();

        _topPanel.AutoSize = true;
        _topPanel.Dock = DockStyle.Top;
        _topPanel.Padding = new Padding(6);
        _btnExportQuestions.AutoSize = true;
        _btnExportQuestions.Text = "질문 내보내기";
        _btnExportQuestions.Click += (_, _) => ExportQuestions();

        _topPanel.Controls.AddRange(new Control[] { lblSearch, _txtSearch, _btnRefresh, _btnExportQuestions });

        _listView.Columns.AddRange(new[] { _colTime, _colTokens, _colQuestion, _colAnswer });
        _listView.Dock = DockStyle.Fill;
        _listView.FullRowSelect = true;
        _listView.GridLines = true;
        _listView.HideSelection = false;
        _listView.View = View.Details;
        _listView.SelectedIndexChanged += (_, _) => ShowDetail();
        _listView.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Delete)
            {
                DeleteSelected();
                e.Handled = true;
            }
        };
        _listView.Resize += (_, _) => FitLastColumns();

        _txtDetail.Dock = DockStyle.Fill;
        _txtDetail.Multiline = true;
        _txtDetail.ReadOnly = true;
        _txtDetail.ScrollBars = ScrollBars.Both;
        _txtDetail.WordWrap = true;

        _split.Dock = DockStyle.Fill;
        _split.Orientation = Orientation.Horizontal;
        _split.Panel1.Controls.Add(_listView);
        _split.Panel2.Controls.Add(_txtDetail);

        BuildTokenPanel();

        Controls.Add(_split);
        Controls.Add(_tokenPanel);   // 검색 줄 아래, 목록 위
        Controls.Add(_topPanel);
        Dock = DockStyle.Fill;

        Load += (_, _) =>
        {
            LoadFile();
            // Load 시점에는 탭 페이지가 아직 실제 크기로 배치되기 전이라 높이가 매우 작다.
            // 배치가 끝난 뒤(메시지 루프로 돌아간 다음)에 분할 위치를 잡는다.
            BeginInvoke(ApplyInitialSplit);
        };
    }

    private void BuildTokenPanel()
    {
        _tokenPanel.Dock = DockStyle.Top;
        _tokenPanel.AutoSize = true;
        _tokenPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _tokenPanel.BackColor = SystemColors.Window;
        _tokenPanel.Padding = new Padding(6, 4, 6, 6);
        _tokenPanel.Margin = new Padding(0);
        _tokenPanel.ColumnCount = 2;
        _tokenPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _tokenPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _lblTokenTitle.AutoSize = true;
        _lblTokenTitle.Margin = new Padding(3, 2, 3, 4);
        _lblTokenTitle.Font = new Font(Font, FontStyle.Bold);

        Label Caption(string text) => new() { AutoSize = true, Text = text, Margin = new Padding(3, 2, 12, 2), ForeColor = SystemColors.GrayText };
        foreach (var l in new[] { _lblQuestionTokens, _lblSessionTokens })
        {
            l.AutoSize = true;
            l.Margin = new Padding(3, 2, 3, 2);
        }

        _tokenPanel.Controls.Add(_lblTokenTitle, 0, 0);
        _tokenPanel.SetColumnSpan(_lblTokenTitle, 2);
        _tokenPanel.Controls.Add(Caption("이번 질문"), 0, 1);
        _tokenPanel.Controls.Add(_lblQuestionTokens, 1, 1);
        _tokenPanel.Controls.Add(Caption("세션 누적"), 0, 2);
        _tokenPanel.Controls.Add(_lblSessionTokens, 1, 2);
    }

    /// <summary>
    /// 토큰 사용량 정보를 갱신한다. 선택한 질문이 있으면 그 질문 기준,
    /// 없으면 토큰 기록이 있는 가장 최근 질문 기준으로 보여준다.
    /// (한 파일에 여러 세션이 섞일 수 있으므로 "세션 누적"은 그 질문이 기록될 때의 값을 그대로 쓴다.)
    /// </summary>
    private void UpdateTokenPanel(ConversationEntry? selected)
    {
        var en = selected ?? _entries.FirstOrDefault(x => x.Tokens.Length > 0);
        if (en == null)
        {
            _lblTokenTitle.Text = "토큰 사용량";
            _lblQuestionTokens.Text = "이 파일에는 토큰 사용량 기록이 없습니다.";
            _lblSessionTokens.Text = "-";
            return;
        }

        var when = en.Time?.ToString("yyyy-MM-dd HH:mm:ss") ?? "";
        _lblTokenTitle.Text = selected != null
            ? $"토큰 사용량 — 선택한 질문 ({when})"
            : $"토큰 사용량 — 가장 최근 질문 ({when})";

        if (en.Tokens.Length == 0)
        {
            _lblQuestionTokens.Text = "기록 없음 (토큰 사용량을 기록하기 전의 항목)";
            _lblSessionTokens.Text = "-";
            return;
        }
        _lblQuestionTokens.Text = en.QuestionTokensText.Length > 0 ? en.QuestionTokensText : "-";
        _lblSessionTokens.Text = en.SessionTokensText.Length > 0 ? en.SessionTokensText : "-";
    }

    /// <summary>목록:상세 = 6:4 로 분할하되, 허용 범위를 벗어나지 않도록 보정한다.</summary>
    private void ApplyInitialSplit()
    {
        int min = _split.Panel1MinSize;
        int max = _split.Height - _split.Panel2MinSize - _split.SplitterWidth;
        if (max <= min) return;   // 너무 작으면 기본 위치 유지
        _split.SplitterDistance = Math.Clamp((int)(_split.Height * 0.6), min, max);
    }

    public void LoadFile()
    {
        try
        {
            _entries = ConversationFile.Load(FilePath)
                .OrderByDescending(x => x.Time ?? DateTime.MinValue)   // 최근 항목이 위로
                .ToList();
        }
        catch (Exception ex)
        {
            _entries = new();
            MessageBox.Show(FindForm(), $"파일을 읽지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        Populate();
    }

    private void Populate()
    {
        var filter = _txtSearch.Text.Trim();
        _listView.BeginUpdate();
        try
        {
            _listView.Items.Clear();
            var items = new List<ListViewItem>();
            foreach (var en in _entries)
            {
                if (filter.Length > 0 &&
                    !en.Question.Contains(filter, StringComparison.OrdinalIgnoreCase) &&
                    !en.Answer.Contains(filter, StringComparison.OrdinalIgnoreCase))
                    continue;

                var item = new ListViewItem(en.Time?.ToString("yyyy-MM-dd HH:mm:ss") ?? "") { Tag = en };
                item.SubItems.Add(en.QuestionOutputTokens?.ToString("N0") ?? "");
                item.SubItems.Add((en.Note.Length > 0 ? $"[{en.Note}] " : "") + OneLine(en.Question));
                item.SubItems.Add(OneLine(en.Answer));
                items.Add(item);
            }
            _listView.Items.AddRange(items.ToArray());
        }
        finally
        {
            _listView.EndUpdate();
        }
        _txtDetail.Clear();
        UpdateTokenPanel(null);
        FitTimeColumn();
        FitLastColumns();
        SetStatus($"전체 {_entries.Count}개 · 표시 {_listView.Items.Count}개   |   {FilePath}");
    }

    // conv-logger 가 질문 없이 이어서 진행된 턴에 적는 자리표시 (내보낼 질문이 아님)
    private const string NoQuestionPlaceholder = "(입력 없이 이어서 진행된 턴)";

    /// <summary>
    /// 목록에 보이는 항목(검색 필터 반영)의 질문만 시간 순으로 텍스트 파일에 내보내고 메모장으로 연다.
    /// 파일은 %TEMP%\ClaudeHistory\ 에 만든다 (메모장에서 "다른 이름으로 저장"으로 원하는 곳에 저장).
    /// </summary>
    private void ExportQuestions()
    {
        try
        {
            var (outPath, count) = WriteQuestionsFile();
            if (count == 0)
            {
                MessageBox.Show(FindForm(), "내보낼 질문이 없습니다.", "질문 내보내기", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            System.Diagnostics.Process.Start(MainForm.BuildNotepadStartInfo(outPath!));
            SetStatus($"질문 {count}개를 내보냈습니다: {outPath}");
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), $"질문을 내보내지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>질문 목록 파일을 만든다. 내보낼 질문이 없으면 (null, 0).</summary>
    internal (string? Path, int Count) WriteQuestionsFile()
    {
        var entries = _listView.Items.Cast<ListViewItem>()
            .Select(i => i.Tag).OfType<ConversationEntry>()
            .Where(e => e.Question.Length > 0 && e.Question != NoQuestionPlaceholder)
            .OrderBy(e => e.Time ?? DateTime.MinValue)   // 시간 순 (오래된 질문이 위)
            .ToList();
        if (entries.Count == 0) return (null, 0);

        var filter = _txtSearch.Text.Trim();
        var sb = new System.Text.StringBuilder();
        sb.Append($"# 질문 목록 — {MainForm.FileTabTitle(FilePath)}\r\n");
        sb.Append($"# 원본: {FilePath}\r\n");
        sb.Append($"# 내보낸 시각: {DateTime.Now:yyyy-MM-dd HH:mm:ss} · 질문 {entries.Count}개");
        if (filter.Length > 0) sb.Append($" · 검색어 \"{filter}\"");
        sb.Append("\r\n");
        foreach (var e in entries)
        {
            sb.Append("\r\n");
            sb.Append($"[{e.Time:yyyy-MM-dd HH:mm:ss}]{(e.Note.Length > 0 ? $" ({e.Note})" : "")}\r\n");
            sb.Append(ToCrLf(e.Question)).Append("\r\n");
        }

        var dir = Path.Combine(Path.GetTempPath(), "ClaudeHistory");
        Directory.CreateDirectory(dir);
        var folder = Path.GetFileName(Path.GetDirectoryName(FilePath) ?? "") is { Length: > 0 } f ? f : "root";
        foreach (var c in Path.GetInvalidFileNameChars()) folder = folder.Replace(c, '_');
        var stem = Path.GetFileNameWithoutExtension(FilePath).TrimStart('.');   // claude.conv.2026-11-25
        var outPath = Path.Combine(dir, $"질문-{folder}-{stem}.txt");
        File.WriteAllText(outPath, sb.ToString(), new System.Text.UTF8Encoding(false));
        return (outPath, entries.Count);
    }

    /// <summary>Del 키: 목록에서 선택된 항목을 텍스트 파일에서 삭제</summary>
    private void DeleteSelected()
    {
        var targets = _listView.SelectedItems.Cast<ListViewItem>()
            .Select(i => i.Tag).OfType<ConversationEntry>().ToList();
        if (targets.Count == 0) return;
        int firstIndex = _listView.SelectedIndices[0];

        var name = Path.GetFileName(FilePath);
        var answer = MessageBox.Show(FindForm(),
            $"선택한 {targets.Count}개 항목을 {name} 에서 삭제할까요?" +
            (AppOptions.BackupOnChange ? $"\n\n(삭제 전 원본은 {name}.bak 으로 백업됩니다.)" : ""),
            "삭제 확인", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button1);
        if (answer != DialogResult.Yes) return;

        int removed;
        try
        {
            removed = ConversationFile.Delete(FilePath, targets);
        }
        catch (Exception ex)
        {
            MessageBox.Show(FindForm(), $"삭제하지 못했습니다.\n{ex.Message}", "오류", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        LoadFile();
        if (_listView.Items.Count > 0)
        {
            // 삭제한 위치의 다음 항목을 선택해 연속 삭제가 편하도록
            int idx = Math.Min(firstIndex, _listView.Items.Count - 1);
            _listView.Items[idx].Selected = true;
            _listView.Items[idx].Focused = true;
            _listView.EnsureVisible(idx);
        }
        SetStatus($"{removed}개 항목을 삭제했습니다.   |   " + StatusText);

        if (removed < targets.Count)
        {
            MessageBox.Show(FindForm(),
                $"{targets.Count - removed}개 항목은 파일에서 찾지 못해 삭제하지 않았습니다.\n(목록을 연 뒤 파일 내용이 바뀌었을 수 있습니다.)",
                "삭제", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private static string OneLine(string s)
    {
        s = s.Replace("\r", " ").Replace("\n", " ");
        return s.Length > 500 ? s[..500] + "…" : s;
    }

    private void ShowDetail()
    {
        if (_listView.SelectedItems.Count == 0 || _listView.SelectedItems[0].Tag is not ConversationEntry en)
        {
            _txtDetail.Clear();
            UpdateTokenPanel(null);
            return;
        }
        UpdateTokenPanel(en);
        _txtDetail.Text =
            $"시간: {en.Time:yyyy-MM-dd HH:mm:ss}" + (en.Note.Length > 0 ? $"  ({en.Note})" : "") + "\r\n" +
            "==================== 질문 ====================\r\n" +
            ToCrLf(en.Question) + "\r\n\r\n" +
            "==================== 답변 ====================\r\n" +
            ToCrLf(en.Answer) +
            (en.Tokens.Length > 0
                ? "\r\n\r\n==================== 토큰 사용량 ====================\r\n" + ToCrLf(en.Tokens)
                : "");
    }

    private static string ToCrLf(string s) => s.Replace("\r\n", "\n").Replace("\n", "\r\n");

    private void FitTimeColumn()
    {
        int width = TextRenderer.MeasureText("0000-00-00 00:00:00", _listView.Font).Width + LogicalToDeviceUnits(16);
        if (_listView.Items.Count > 0)
        {
            _listView.AutoResizeColumn(_colTime.Index, ColumnHeaderAutoResizeStyle.ColumnContent);
            width = Math.Max(width, _colTime.Width);
        }
        _colTime.Width = width;
    }

    /// <summary>"토큰" 칼럼은 숫자 폭에 맞추고, "질문"과 "답변" 칼럼이 남은 폭을 4:6으로 나눠 갖도록 맞춘다.</summary>
    private void FitLastColumns()
    {
        _colTokens.Width = Math.Max(
            TextRenderer.MeasureText("99,999,999", _listView.Font).Width,
            TextRenderer.MeasureText(_colTokens.Text, _listView.Font).Width) + LogicalToDeviceUnits(12);
        int rest = Math.Max(_listView.ClientSize.Width - _colTime.Width - _colTokens.Width, LogicalToDeviceUnits(200));
        _colQuestion.Width = rest * 4 / 10;
        _colAnswer.Width = rest - _colQuestion.Width;
    }

    private void SetStatus(string text)
    {
        StatusText = text;
        StatusChanged?.Invoke(this, EventArgs.Empty);
    }
}
