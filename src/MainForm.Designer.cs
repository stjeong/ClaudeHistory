namespace ClaudeHistory;

partial class MainForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    #region Windows Form Designer generated code

    private void InitializeComponent()
    {
        menuStrip = new MenuStrip();
        mnuFile = new ToolStripMenuItem();
        mnuOpen = new ToolStripMenuItem();
        mnuSep1 = new ToolStripSeparator();
        mnuRunAtStartup = new ToolStripMenuItem();
        mnuBackupOnChange = new ToolStripMenuItem();
        mnuUpdate = new ToolStripMenuItem();
        mnuSep2 = new ToolStripSeparator();
        mnuExit = new ToolStripMenuItem();
        mnuView = new ToolStripMenuItem();
        mnuTheme = new ToolStripMenuItem();
        mnuThemeLight = new ToolStripMenuItem();
        mnuThemeDark = new ToolStripMenuItem();
        mnuThemeDefault = new ToolStripMenuItem();
        mnuHelp = new ToolStripMenuItem();
        mnuHelpSep1 = new ToolStripSeparator();
        mnuAbout = new ToolStripMenuItem();
        openFileDialog = new OpenFileDialog();
        mainSplit = new SplitContainer();
        leftSplit = new SplitContainer();
        pnlSessionHeader = new Panel();
        btnOpenSession = new Button();
        lblSessions = new Label();
        pnlSessionSearch = new Panel();
        txtSessionSearch = new TextBox();
        lstSessions = new ListView();
        mnuSessions = new ContextMenuStrip();
        mnuSessionOpenFolder = new ToolStripMenuItem();
        mnuSessionOpenTerminal = new ToolStripMenuItem();
        mnuSessionOpenClaude = new ToolStripMenuItem();
        mnuSessionCopyCommand = new ToolStripMenuItem();
        mnuSessionLogs = new ToolStripMenuItem();
        mnuSessionMergeLogs = new ToolStripMenuItem();
        mnuTabs = new ContextMenuStrip();
        mnuRecent = new ContextMenuStrip();
        mnuRecentMerge = new ToolStripMenuItem();
        mnuCloseAllTabs = new ToolStripMenuItem();
        colSessionProject = new ColumnHeader();
        colSessionId = new ColumnHeader();
        pnlRecentHeader = new Panel();
        btnRecentFolder = new Button();
        chkRecentDeleteFile = new CheckBox();
        btnRecentDelete = new Button();
        lblRecent = new Label();
        lstRecent = new ListView();
        colRecentName = new ColumnHeader();
        colRecentFolder = new ColumnHeader();
        tabControl = new ThemedTabControl();
        tabAll = new TabPage();
        topPanel = new FlowLayoutPanel();
        lblSearch = new Label();
        txtSearch = new TextBox();
        btnRefresh = new Button();
        btnOpenHistoryFile = new Button();
        btnCheckAll = new Button();
        btnUncheckAll = new Button();
        btnDelete = new Button();
        lblSearchTarget = new Label();
        chkSearchTime = new CheckBox();
        chkSearchProject = new CheckBox();
        chkSearchDisplay = new CheckBox();
        btnDeleteCommands = new Button();
        splitContainer = new SplitContainer();
        listView = new GridListView();
        colTime = new ColumnHeader();
        colProject = new ColumnHeader();
        colDisplay = new ColumnHeader();
        txtDetail = new TextBox();
        statusStrip = new StatusStrip();
        lblStatus = new ToolStripStatusLabel();
        menuStrip.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)mainSplit).BeginInit();
        mainSplit.Panel1.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)leftSplit).BeginInit();
        leftSplit.Panel1.SuspendLayout();
        leftSplit.Panel2.SuspendLayout();
        leftSplit.SuspendLayout();
        pnlSessionHeader.SuspendLayout();
        pnlSessionSearch.SuspendLayout();
        pnlRecentHeader.SuspendLayout();
        mainSplit.Panel2.SuspendLayout();
        mainSplit.SuspendLayout();
        tabControl.SuspendLayout();
        tabAll.SuspendLayout();
        topPanel.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)splitContainer).BeginInit();
        splitContainer.Panel1.SuspendLayout();
        splitContainer.Panel2.SuspendLayout();
        splitContainer.SuspendLayout();
        statusStrip.SuspendLayout();
        SuspendLayout();
        //
        // menuStrip
        //
        menuStrip.Items.AddRange(new ToolStripItem[] { mnuFile, mnuView, mnuHelp });
        menuStrip.Name = "menuStrip";
        //
        // mnuFile
        //
        mnuFile.DropDownItems.AddRange(new ToolStripItem[] { mnuOpen, mnuSep1, mnuRunAtStartup, mnuBackupOnChange, mnuSep2, mnuExit });
        mnuFile.Name = "mnuFile";
        mnuFile.DropDownOpening += mnuFile_DropDownOpening;
        //
        // mnuRunAtStartup  (체크 가능: Windows 로그인 시 자동 실행)
        //
        mnuRunAtStartup.Name = "mnuRunAtStartup";
        mnuRunAtStartup.Text = "Run at startup";
        mnuRunAtStartup.Click += mnuRunAtStartup_Click;
        //
        // mnuBackupOnChange  (체크 가능: 파일을 바꾸기 전에 .bak 백업, 기본값 꺼짐)
        //
        mnuBackupOnChange.Name = "mnuBackupOnChange";
        mnuBackupOnChange.Text = "변경 시 .bak 백업(&B)";
        mnuBackupOnChange.Click += mnuBackupOnChange_Click;
        //
        // mnuUpdate  (GitHub Releases 에서 최신 버전을 받아 설치)
        //
        mnuUpdate.Name = "mnuUpdate";
        mnuUpdate.Text = "최신 버전 업데이트(&U)...";
        mnuUpdate.Click += mnuUpdate_Click;
        //
        // mnuSep2
        //
        mnuSep2.Name = "mnuSep2";
        mnuFile.Text = "파일(&F)";
        //
        // mnuView
        //
        mnuView.DropDownItems.AddRange(new ToolStripItem[] { mnuTheme });
        mnuView.Name = "mnuView";
        mnuView.Text = "보기(&V)";
        mnuView.DropDownOpening += mnuView_DropDownOpening;
        //
        // mnuTheme  (Light / Dark / 기본 중 하나만 체크, 기본값 "기본")
        //
        mnuTheme.DropDownItems.AddRange(new ToolStripItem[] { mnuThemeLight, mnuThemeDark, mnuThemeDefault });
        mnuTheme.Name = "mnuTheme";
        mnuTheme.Text = "테마(&T)";
        mnuThemeLight.Name = "mnuThemeLight";
        mnuThemeLight.Text = "&Light";
        mnuThemeLight.Click += mnuThemeItem_Click;
        mnuThemeDark.Name = "mnuThemeDark";
        mnuThemeDark.Text = "&Dark";
        mnuThemeDark.Click += mnuThemeItem_Click;
        mnuThemeDefault.Name = "mnuThemeDefault";
        mnuThemeDefault.Text = "기본(&B)";
        mnuThemeDefault.ToolTipText = "DeskInfo 의 \"다크 테마\" 설정을 따릅니다.";
        mnuThemeDefault.Click += mnuThemeItem_Click;
        //
        // mnuHelp
        //
        mnuHelp.DropDownItems.AddRange(new ToolStripItem[] { mnuUpdate, mnuHelpSep1, mnuAbout });
        mnuHelp.Name = "mnuHelp";
        mnuHelp.Text = "도움말(&H)";
        //
        // mnuHelpSep1
        //
        mnuHelpSep1.Name = "mnuHelpSep1";
        //
        // mnuAbout
        //
        mnuAbout.Name = "mnuAbout";
        mnuAbout.Text = "정보(&A)...";
        mnuAbout.Click += mnuAbout_Click;
        //
        // mnuOpen
        //
        mnuOpen.Name = "mnuOpen";
        mnuOpen.ShortcutKeys = Keys.Control | Keys.O;
        mnuOpen.Text = "열기(&O)...";
        mnuOpen.Click += mnuOpen_Click;
        //
        // mnuSep1
        //
        mnuSep1.Name = "mnuSep1";
        //
        // mnuExit
        //
        mnuExit.Name = "mnuExit";
        mnuExit.Text = "종료(&X)";
        mnuExit.Click += mnuExit_Click;
        //
        // openFileDialog
        //
        openFileDialog.Filter = "텍스트 파일 (*.txt)|*.txt|모든 파일 (*.*)|*.*";
        openFileDialog.Title = "대화 기록 파일 열기";
        //
        // mainSplit  (왼쪽: 열었던 파일 목록 / 오른쪽: 탭 뷰)
        //
        mainSplit.Dock = DockStyle.Fill;
        mainSplit.FixedPanel = FixedPanel.Panel1;
        mainSplit.Name = "mainSplit";
        mainSplit.Panel1.Controls.Add(leftSplit);
        mainSplit.Panel1MinSize = 120;
        mainSplit.Panel2.Controls.Add(tabControl);
        mainSplit.Size = new Size(1000, 592);
        mainSplit.SplitterDistance = 260;
        //
        // leftSplit  (위: 열었던 파일 / 아래: 세션 목록, 절반씩)
        //
        leftSplit.Dock = DockStyle.Fill;
        leftSplit.Name = "leftSplit";
        leftSplit.Orientation = Orientation.Horizontal;
        leftSplit.Panel1.Controls.Add(lstRecent);
        leftSplit.Panel1.Controls.Add(pnlRecentHeader);
        leftSplit.Panel1MinSize = 80;
        leftSplit.Panel2.Controls.Add(lstSessions);
        leftSplit.Panel2.Controls.Add(pnlSessionSearch);
        leftSplit.Panel2.Controls.Add(pnlSessionHeader);
        leftSplit.Panel2MinSize = 80;
        leftSplit.Size = new Size(260, 592);
        leftSplit.SplitterDistance = 294;
        //
        // pnlSessionHeader  ("세션 목록" 제목 + 세션 열기 버튼)
        //
        pnlSessionHeader.Controls.Add(lblSessions);
        pnlSessionHeader.Controls.Add(btnOpenSession);
        pnlSessionHeader.Dock = DockStyle.Top;
        pnlSessionHeader.Name = "pnlSessionHeader";
        pnlSessionHeader.Padding = new Padding(0, 2, 2, 2);
        pnlSessionHeader.Size = new Size(260, 30);
        //
        // lblSessions
        //
        lblSessions.Dock = DockStyle.Fill;
        lblSessions.Name = "lblSessions";
        lblSessions.Padding = new Padding(4, 0, 0, 0);
        lblSessions.Text = "세션 목록";
        lblSessions.TextAlign = ContentAlignment.MiddleLeft;
        //
        // btnOpenSession
        //
        btnOpenSession.AutoSize = true;
        btnOpenSession.Dock = DockStyle.Right;
        btnOpenSession.Enabled = false;
        btnOpenSession.Name = "btnOpenSession";
        btnOpenSession.Text = "세션 열기";
        btnOpenSession.Click += btnOpenSession_Click;
        //
        // pnlSessionSearch  (세션 목록 검색 상자)
        //
        pnlSessionSearch.AutoSize = true;
        pnlSessionSearch.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        pnlSessionSearch.Controls.Add(txtSessionSearch);
        pnlSessionSearch.Dock = DockStyle.Top;
        pnlSessionSearch.Name = "pnlSessionSearch";
        pnlSessionSearch.Padding = new Padding(2, 0, 2, 4);
        //
        // txtSessionSearch
        //
        txtSessionSearch.Dock = DockStyle.Top;
        txtSessionSearch.Name = "txtSessionSearch";
        txtSessionSearch.PlaceholderText = "검색 (project, sessionId)";
        txtSessionSearch.TextChanged += txtSessionSearch_TextChanged;
        txtSessionSearch.KeyDown += txtSessionSearch_KeyDown;
        //
        // lstSessions
        //
        lstSessions.Columns.AddRange(new ColumnHeader[] { colSessionProject, colSessionId });
        lstSessions.ContextMenuStrip = mnuSessions;
        lstSessions.Dock = DockStyle.Fill;
        lstSessions.FullRowSelect = true;
        lstSessions.HeaderStyle = ColumnHeaderStyle.Clickable;
        lstSessions.HideSelection = false;
        lstSessions.MultiSelect = false;
        lstSessions.Name = "lstSessions";
        lstSessions.ShowItemToolTips = true;
        lstSessions.UseCompatibleStateImageBehavior = false;
        lstSessions.View = View.Details;
        lstSessions.Resize += lstSessions_Resize;
        lstSessions.ColumnWidthChanged += lstSessions_ColumnWidthChanged;
        lstSessions.SelectedIndexChanged += lstSessions_SelectedIndexChanged;
        lstSessions.ItemActivate += lstSessions_ItemActivate;
        lstSessions.ColumnClick += lstSessions_ColumnClick;
        //
        // mnuSessions  (세션 목록 우클릭 메뉴)
        //
        mnuSessions.Items.AddRange(new ToolStripItem[] { mnuSessionOpenFolder, mnuSessionOpenTerminal, mnuSessionOpenClaude, mnuSessionCopyCommand, mnuSessionLogs, mnuSessionMergeLogs });
        mnuSessions.Name = "mnuSessions";
        mnuSessions.Opening += mnuSessions_Opening;
        //
        // mnuSessionOpenFolder
        //
        mnuSessionOpenFolder.Name = "mnuSessionOpenFolder";
        mnuSessionOpenFolder.Text = "디렉터리 열기";
        mnuSessionOpenFolder.Click += mnuSessionOpenFolder_Click;
        //
        // mnuSessionOpenTerminal
        //
        mnuSessionOpenTerminal.Name = "mnuSessionOpenTerminal";
        mnuSessionOpenTerminal.Text = "터미널로 열기";
        mnuSessionOpenTerminal.Click += mnuSessionOpenTerminal_Click;
        //
        // mnuSessionOpenClaude  ("세션 열기" 버튼과 같은 동작)
        //
        mnuSessionOpenClaude.Name = "mnuSessionOpenClaude";
        mnuSessionOpenClaude.Text = "claude로 열기";
        mnuSessionOpenClaude.Click += btnOpenSession_Click;
        //
        // mnuSessionCopyCommand
        //
        mnuSessionCopyCommand.Name = "mnuSessionCopyCommand";
        mnuSessionCopyCommand.Text = "세션 명령어 복사";
        mnuSessionCopyCommand.Click += mnuSessionCopyCommand_Click;
        //
        // mnuSessionLogs  (하위 메뉴는 메뉴를 열 때 project 디렉터리의 로그 파일로 채운다)
        //
        mnuSessionLogs.Name = "mnuSessionLogs";
        mnuSessionLogs.Text = "로그 보기";
        //
        // mnuSessionMergeLogs  (project 디렉터리의 모든 로그 파일을 병합, 2개 이상일 때만 사용 가능)
        //
        mnuSessionMergeLogs.Name = "mnuSessionMergeLogs";
        mnuSessionMergeLogs.Text = "로그 병합";
        mnuSessionMergeLogs.Click += mnuSessionMergeLogs_Click;
        //
        // mnuRecent  (열었던 파일 우클릭 메뉴)
        //
        mnuRecent.Items.AddRange(new ToolStripItem[] { mnuRecentMerge });
        mnuRecent.Name = "mnuRecent";
        mnuRecent.Opening += mnuRecent_Opening;
        //
        // mnuRecentMerge  (같은 디렉터리의 파일을 2개 이상 선택했을 때만 보인다)
        //
        mnuRecentMerge.Name = "mnuRecentMerge";
        mnuRecentMerge.Text = "병합";
        mnuRecentMerge.Click += mnuRecentMerge_Click;
        //
        // mnuTabs  (탭 머리글 우클릭 메뉴)
        //
        mnuTabs.Items.AddRange(new ToolStripItem[] { mnuCloseAllTabs });
        mnuTabs.Name = "mnuTabs";
        //
        // mnuCloseAllTabs
        //
        mnuCloseAllTabs.Name = "mnuCloseAllTabs";
        mnuCloseAllTabs.Text = "Close all tabs";
        mnuCloseAllTabs.Click += mnuCloseAllTabs_Click;
        //
        // colSessionProject
        //
        colSessionProject.Text = "project";
        colSessionProject.Width = 160;
        //
        // colSessionId
        //
        colSessionId.Text = "sessionId";
        colSessionId.Width = 260;
        //
        // pnlRecentHeader  ("열었던 파일" 제목 + 파일 삭제 체크박스 + 삭제 버튼 + 디렉터리 버튼)
        // 도킹은 Controls 의 뒤쪽부터 처리되므로, 오른쪽 끝(디렉터리)에 놓일 것을 맨 뒤에 추가한다.
        //
        pnlRecentHeader.Controls.Add(lblRecent);
        pnlRecentHeader.Controls.Add(chkRecentDeleteFile);
        pnlRecentHeader.Controls.Add(btnRecentDelete);
        pnlRecentHeader.Controls.Add(btnRecentFolder);
        pnlRecentHeader.Dock = DockStyle.Top;
        pnlRecentHeader.Name = "pnlRecentHeader";
        pnlRecentHeader.Padding = new Padding(0, 2, 2, 2);
        pnlRecentHeader.Size = new Size(260, 30);
        //
        // lblRecent
        //
        lblRecent.Dock = DockStyle.Fill;
        lblRecent.Name = "lblRecent";
        lblRecent.Padding = new Padding(4, 0, 0, 0);
        lblRecent.Text = "열었던 파일";
        lblRecent.TextAlign = ContentAlignment.MiddleLeft;
        //
        // btnRecentFolder
        //
        btnRecentFolder.AutoSize = true;
        btnRecentFolder.Dock = DockStyle.Right;
        btnRecentFolder.Enabled = false;
        btnRecentFolder.Name = "btnRecentFolder";
        btnRecentFolder.Text = "디렉터리";
        btnRecentFolder.Click += btnRecentFolder_Click;
        //
        // chkRecentDeleteFile
        //
        chkRecentDeleteFile.AutoSize = true;
        chkRecentDeleteFile.Dock = DockStyle.Right;
        chkRecentDeleteFile.Name = "chkRecentDeleteFile";
        chkRecentDeleteFile.Padding = new Padding(0, 0, 4, 0);
        chkRecentDeleteFile.Text = "파일 삭제";
        //
        // btnRecentDelete
        //
        btnRecentDelete.AutoSize = true;
        btnRecentDelete.Dock = DockStyle.Right;
        btnRecentDelete.Enabled = false;
        btnRecentDelete.Name = "btnRecentDelete";
        btnRecentDelete.Text = "삭제";
        btnRecentDelete.Click += btnRecentDelete_Click;
        //
        // lstRecent
        //
        lstRecent.Columns.AddRange(new ColumnHeader[] { colRecentName, colRecentFolder });
        lstRecent.Dock = DockStyle.Fill;
        lstRecent.FullRowSelect = true;
        lstRecent.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        lstRecent.HideSelection = false;
        lstRecent.ContextMenuStrip = mnuRecent;
        lstRecent.MultiSelect = true;
        lstRecent.Name = "lstRecent";
        lstRecent.ShowItemToolTips = true;
        lstRecent.UseCompatibleStateImageBehavior = false;
        lstRecent.View = View.Details;
        lstRecent.ItemActivate += lstRecent_ItemActivate;
        lstRecent.KeyDown += lstRecent_KeyDown;
        lstRecent.SelectedIndexChanged += lstRecent_SelectedIndexChanged;
        lstRecent.Resize += lstRecent_Resize;
        //
        // colRecentName
        //
        colRecentName.Text = "파일";
        colRecentName.Width = 160;
        //
        // colRecentFolder
        //
        colRecentFolder.Text = "폴더";
        colRecentFolder.Width = 200;
        //
        // tabControl
        //
        tabControl.Controls.Add(tabAll);
        tabControl.Dock = DockStyle.Fill;
        tabControl.Name = "tabControl";
        tabControl.SelectedIndex = 0;
        tabControl.DrawMode = TabDrawMode.OwnerDrawFixed;
        tabControl.Padding = new Point(18, 4);
        tabControl.SelectedIndexChanged += tabControl_SelectedIndexChanged;
        tabControl.DrawItem += tabControl_DrawItem;
        tabControl.MouseMove += tabControl_MouseMove;
        tabControl.MouseLeave += tabControl_MouseLeave;
        tabControl.MouseUp += tabControl_MouseUp;
        //
        // tabAll
        //
        tabAll.Controls.Add(splitContainer);
        tabAll.Controls.Add(topPanel);
        tabAll.Name = "tabAll";
        tabAll.Padding = new Padding(3);
        tabAll.Text = "전체 기록";
        tabAll.UseVisualStyleBackColor = true;
        //
        // topPanel
        //
        topPanel.AutoSize = true;
        topPanel.Controls.Add(lblSearch);
        topPanel.Controls.Add(txtSearch);
        topPanel.Controls.Add(btnRefresh);
        topPanel.Controls.Add(btnOpenHistoryFile);
        topPanel.Controls.Add(btnCheckAll);
        topPanel.Controls.Add(btnUncheckAll);
        topPanel.Controls.Add(btnDelete);
        topPanel.Controls.Add(btnDeleteCommands);
        topPanel.Controls.Add(lblSearchTarget);
        topPanel.Controls.Add(chkSearchTime);
        topPanel.Controls.Add(chkSearchProject);
        topPanel.Controls.Add(chkSearchDisplay);
        // 검색 대상 체크박스는 검색 상자 아래 줄에 놓는다.
        topPanel.SetFlowBreak(btnDeleteCommands, true);
        topPanel.Dock = DockStyle.Top;
        topPanel.Padding = new Padding(6);
        topPanel.Name = "topPanel";
        //
        // lblSearch
        //
        lblSearch.AutoSize = true;
        lblSearch.Margin = new Padding(3, 9, 3, 3);
        lblSearch.Name = "lblSearch";
        lblSearch.Text = "검색:";
        //
        // txtSearch
        //
        txtSearch.Margin = new Padding(3, 6, 12, 3);
        txtSearch.Name = "txtSearch";
        txtSearch.Size = new Size(260, 23);
        txtSearch.KeyPress += txtSearch_KeyPress;
        //
        // btnRefresh
        //
        btnRefresh.AutoSize = true;
        btnRefresh.Name = "btnRefresh";
        btnRefresh.Text = "새로고침 (F5)";
        btnRefresh.Click += btnRefresh_Click;
        //
        // btnOpenHistoryFile
        //
        btnOpenHistoryFile.AutoSize = true;
        btnOpenHistoryFile.Margin = new Padding(3, 3, 12, 3);
        btnOpenHistoryFile.Name = "btnOpenHistoryFile";
        btnOpenHistoryFile.Text = "파일 보기";
        btnOpenHistoryFile.Click += btnOpenHistoryFile_Click;
        //
        // btnCheckAll
        //
        btnCheckAll.AutoSize = true;
        btnCheckAll.Name = "btnCheckAll";
        btnCheckAll.Text = "전체 선택";
        btnCheckAll.Click += btnCheckAll_Click;
        //
        // btnUncheckAll
        //
        btnUncheckAll.AutoSize = true;
        btnUncheckAll.Name = "btnUncheckAll";
        btnUncheckAll.Text = "선택 해제";
        btnUncheckAll.Click += btnUncheckAll_Click;
        //
        // btnDelete
        //
        btnDelete.AutoSize = true;
        btnDelete.Margin = new Padding(12, 3, 3, 3);
        btnDelete.Name = "btnDelete";
        btnDelete.Text = "삭제";
        btnDelete.Click += btnDelete_Click;
        //
        // btnDeleteCommands
        //
        btnDeleteCommands.AutoSize = true;
        btnDeleteCommands.Name = "btnDeleteCommands";
        btnDeleteCommands.Text = "명령어 기록 모두 삭제";
        btnDeleteCommands.Click += btnDeleteCommands_Click;
        //
        // lblSearchTarget
        //
        lblSearchTarget.AutoSize = true;
        lblSearchTarget.Margin = new Padding(3, 6, 3, 3);
        lblSearchTarget.Name = "lblSearchTarget";
        lblSearchTarget.Text = "검색 대상:";
        //
        // chkSearchTime
        //
        chkSearchTime.AutoSize = true;
        chkSearchTime.Margin = new Padding(3, 4, 6, 3);
        chkSearchTime.Name = "chkSearchTime";
        chkSearchTime.Text = "시간";
        chkSearchTime.CheckedChanged += chkSearchColumn_CheckedChanged;
        //
        // chkSearchProject
        //
        chkSearchProject.AutoSize = true;
        chkSearchProject.Margin = new Padding(3, 4, 6, 3);
        chkSearchProject.Name = "chkSearchProject";
        chkSearchProject.Text = "프로젝트";
        chkSearchProject.CheckedChanged += chkSearchColumn_CheckedChanged;
        //
        // chkSearchDisplay
        //
        chkSearchDisplay.AutoSize = true;
        chkSearchDisplay.Margin = new Padding(3, 4, 6, 3);
        chkSearchDisplay.Name = "chkSearchDisplay";
        chkSearchDisplay.Text = "질문";
        chkSearchDisplay.CheckedChanged += chkSearchColumn_CheckedChanged;
        //
        // splitContainer
        //
        splitContainer.Dock = DockStyle.Fill;
        splitContainer.Orientation = Orientation.Horizontal;
        splitContainer.Name = "splitContainer";
        splitContainer.Panel1.Controls.Add(listView);
        splitContainer.Panel2.Controls.Add(txtDetail);
        splitContainer.Size = new Size(1000, 560);
        splitContainer.SplitterDistance = 400;
        //
        // listView
        //
        listView.CheckBoxes = true;
        listView.Columns.AddRange(new ColumnHeader[] { colTime, colProject, colDisplay });
        listView.Dock = DockStyle.Fill;
        listView.FullRowSelect = true;
        listView.GridLines = true;
        listView.HideSelection = false;
        listView.Name = "listView";
        listView.UseCompatibleStateImageBehavior = false;
        listView.View = View.Details;
        listView.ItemChecked += listView_ItemChecked;
        listView.SelectedIndexChanged += listView_SelectedIndexChanged;
        listView.KeyDown += listView_KeyDown;
        listView.Resize += listView_Resize;
        //
        // colTime
        //
        colTime.Text = "시간";
        colTime.Width = 150;
        //
        // colProject
        //
        colProject.Text = "프로젝트";
        colProject.Width = 220;
        //
        // colDisplay
        //
        colDisplay.Text = "질문";
        colDisplay.Width = 600;
        //
        // txtDetail
        //
        txtDetail.Dock = DockStyle.Fill;
        txtDetail.Multiline = true;
        txtDetail.Name = "txtDetail";
        txtDetail.ReadOnly = true;
        txtDetail.ScrollBars = ScrollBars.Both;
        txtDetail.WordWrap = true;
        //
        // statusStrip
        //
        statusStrip.Items.AddRange(new ToolStripItem[] { lblStatus });
        statusStrip.Name = "statusStrip";
        //
        // lblStatus
        //
        lblStatus.Name = "lblStatus";
        lblStatus.Spring = true;
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        //
        // MainForm
        //
        AutoScaleDimensions = new SizeF(7F, 15F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1000, 640);
        Controls.Add(mainSplit);
        Controls.Add(statusStrip);
        Controls.Add(menuStrip);
        MainMenuStrip = menuStrip;
        KeyPreview = true;
        Name = "MainForm";
        StartPosition = FormStartPosition.CenterScreen;
        Text = "Claude 질문 기록 (history.jsonl)";
        Load += MainForm_Load;
        Activated += MainForm_Activated;
        KeyDown += MainForm_KeyDown;
        menuStrip.ResumeLayout(false);
        menuStrip.PerformLayout();
        pnlRecentHeader.ResumeLayout(false);
        pnlRecentHeader.PerformLayout();
        pnlSessionHeader.ResumeLayout(false);
        pnlSessionHeader.PerformLayout();
        pnlSessionSearch.ResumeLayout(false);
        pnlSessionSearch.PerformLayout();
        leftSplit.Panel1.ResumeLayout(false);
        leftSplit.Panel2.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)leftSplit).EndInit();
        leftSplit.ResumeLayout(false);
        mainSplit.Panel1.ResumeLayout(false);
        mainSplit.Panel2.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)mainSplit).EndInit();
        mainSplit.ResumeLayout(false);
        tabControl.ResumeLayout(false);
        tabAll.ResumeLayout(false);
        tabAll.PerformLayout();
        topPanel.ResumeLayout(false);
        topPanel.PerformLayout();
        splitContainer.Panel1.ResumeLayout(false);
        splitContainer.Panel2.ResumeLayout(false);
        splitContainer.Panel2.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)splitContainer).EndInit();
        splitContainer.ResumeLayout(false);
        statusStrip.ResumeLayout(false);
        statusStrip.PerformLayout();
        ResumeLayout(false);
        PerformLayout();
    }

    #endregion

    private MenuStrip menuStrip;
    private ToolStripMenuItem mnuFile;
    private ToolStripMenuItem mnuOpen;
    private ToolStripSeparator mnuSep1;
    private ToolStripMenuItem mnuRunAtStartup;
    private ToolStripMenuItem mnuBackupOnChange;
    private ToolStripMenuItem mnuUpdate;
    private ToolStripSeparator mnuSep2;
    private ToolStripMenuItem mnuExit;
    private ToolStripMenuItem mnuView;
    private ToolStripMenuItem mnuTheme;
    private ToolStripMenuItem mnuThemeLight;
    private ToolStripMenuItem mnuThemeDark;
    private ToolStripMenuItem mnuThemeDefault;
    private ToolStripMenuItem mnuHelp;
    private ToolStripSeparator mnuHelpSep1;
    private ToolStripMenuItem mnuAbout;
    private OpenFileDialog openFileDialog;
    private SplitContainer mainSplit;
    private SplitContainer leftSplit;
    private Panel pnlSessionHeader;
    private Button btnOpenSession;
    private Label lblSessions;
    private Panel pnlSessionSearch;
    private TextBox txtSessionSearch;
    private ListView lstSessions;
    private ContextMenuStrip mnuSessions;
    private ToolStripMenuItem mnuSessionOpenFolder;
    private ToolStripMenuItem mnuSessionOpenTerminal;
    private ToolStripMenuItem mnuSessionOpenClaude;
    private ToolStripMenuItem mnuSessionCopyCommand;
    private ToolStripMenuItem mnuSessionLogs;
    private ToolStripMenuItem mnuSessionMergeLogs;
    private ContextMenuStrip mnuTabs;
    private ContextMenuStrip mnuRecent;
    private ToolStripMenuItem mnuRecentMerge;
    private ToolStripMenuItem mnuCloseAllTabs;
    private ColumnHeader colSessionProject;
    private ColumnHeader colSessionId;
    private Panel pnlRecentHeader;
    private Button btnRecentFolder;
    private CheckBox chkRecentDeleteFile;
    private Button btnRecentDelete;
    private Label lblRecent;
    private ListView lstRecent;
    private ColumnHeader colRecentName;
    private ColumnHeader colRecentFolder;
    private TabControl tabControl;
    private TabPage tabAll;
    private FlowLayoutPanel topPanel;
    private Label lblSearch;
    private TextBox txtSearch;
    private Button btnRefresh;
    private Button btnOpenHistoryFile;
    private Button btnCheckAll;
    private Button btnUncheckAll;
    private Button btnDelete;
    private Label lblSearchTarget;
    private CheckBox chkSearchTime;
    private CheckBox chkSearchProject;
    private CheckBox chkSearchDisplay;
    private Button btnDeleteCommands;
    private SplitContainer splitContainer;
    private ListView listView;
    private ColumnHeader colTime;
    private ColumnHeader colProject;
    private ColumnHeader colDisplay;
    private TextBox txtDetail;
    private StatusStrip statusStrip;
    private ToolStripStatusLabel lblStatus;
}
