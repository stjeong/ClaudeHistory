using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ClaudeHistory;

/// <summary>도움말 > 정보: 프로그램 이름, 버전, 설명, 저장소 링크, 실행 파일 경로를 보여주는 대화상자.</summary>
public sealed class AboutForm : Form
{
    private const string ProductName_ = "Claude History";
    private const string Description =
        "Claude Code의 질문 기록(history.jsonl)과 대화 기록 파일을 보고, 검색하고, 정리하는 프로그램입니다.";

    private readonly PictureBox _icon = new() { SizeMode = PictureBoxSizeMode.Zoom };
    private readonly Label _lblName = new() { AutoSize = true, Text = ProductName_ };
    private readonly Label _lblVersion = new() { AutoSize = true };
    private readonly Label _lblRuntime = new() { AutoSize = true };
    private readonly Label _lblDescription = new() { AutoSize = false };
    private readonly LinkLabel _lnkRepo = new() { AutoSize = true };
    /// <summary>실행 파일 경로. 길어도 창이 넓어지지 않도록 읽기 전용 TextBox 에 링크 모양으로 넣는다.</summary>
    private readonly TextBox _txtExe = new() { ReadOnly = true, Cursor = Cursors.Hand };
    private readonly ToolTip _toolTip = new();
    private readonly string _exePath = Environment.ProcessPath ?? Application.ExecutablePath;
    private readonly Button _btnOk = new() { Text = "확인", DialogResult = DialogResult.OK };

    public AboutForm()
    {
        Text = $"{ProductName_} 정보";
        // 크기와 위치는 ApplyLayout 에서 현재 DPI 와 글꼴로 직접 정한다.
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AcceptButton = CancelButton = _btnOk;

        _lblVersion.Text = $"버전 {Updater.FormatVersion(Updater.CurrentVersion)}" +
                           (Updater.IsPackaged ? " (msix 설치)" : "");
        _lblRuntime.Text = RuntimeInformation.FrameworkDescription;
        _lblDescription.Text = Description;

        var url = $"https://github.com/{Updater.Repository}";
        _lnkRepo.Text = url;
        _lnkRepo.LinkClicked += (_, _) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                MessageBox.Show(this, $"브라우저를 열지 못했습니다.\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };

        _txtExe.Text = _exePath;
        _toolTip.SetToolTip(_txtExe, _exePath);
        _txtExe.MouseClick += (_, e) =>
        {
            // 끌어서 일부를 선택했을 때(복사하려는 경우)는 열지 않는다.
            if (e.Button == MouseButtons.Left && _txtExe.SelectionLength == 0) OpenExeFolder();
        };

        Controls.AddRange(new Control[] { _icon, _lblName, _lblVersion, _lblRuntime, _lblDescription, _lnkRepo, _txtExe, _btnOk });
        Theme.Apply(this);
        _txtExe.ForeColor = _lnkRepo.LinkColor;
        ApplyLayout();
    }

    /// <summary>실행 파일이 있는 디렉터리를 texp 또는 탐색기로 연다.</summary>
    private void OpenExeFolder()
    {
        try
        {
            if (FolderOpener.ForFile(_exePath) is { } start)
                Process.Start(start)?.Dispose();
            else
                MessageBox.Show(this, $"디렉터리를 찾을 수 없습니다.\n{Path.GetDirectoryName(_exePath)}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(this, $"디렉터리를 열지 못했습니다.\n{ex.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyLayout();
    }

    /// <summary>현재 DPI 와 글꼴에 맞춰 아이콘, 글꼴, 컨트롤 크기와 위치를 정한다.</summary>
    private void ApplyLayout()
    {
        int pad = LogicalToDeviceUnits(16);
        int gap = LogicalToDeviceUnits(6);
        int iconSize = LogicalToDeviceUnits(48);
        int textWidth = LogicalToDeviceUnits(340);

        SetIcon(iconSize);
        _icon.SetBounds(pad, pad, iconSize, iconSize);

        // 제목 글꼴은 폼 글꼴(DPI 가 바뀌면 WinForms 가 다시 맞춘다)에서 매번 만든다.
        var oldTitleFont = _lblName.Font;
        _lblName.Font = new Font(Font.FontFamily, Font.SizeInPoints * 1.4f, FontStyle.Bold, GraphicsUnit.Point);
        if (!ReferenceEquals(oldTitleFont, Font)) oldTitleFont.Dispose();

        var oldLinkFont = _txtExe.Font;
        _txtExe.Font = new Font(Font, FontStyle.Underline);
        if (!ReferenceEquals(oldLinkFont, Font)) oldLinkFont.Dispose();

        int x = pad + iconSize + LogicalToDeviceUnits(14);
        int y = pad;
        _lblName.Location = new Point(x, y);
        y = _lblName.Bottom + gap;
        _lblVersion.Location = new Point(x, y);
        y = _lblVersion.Bottom + LogicalToDeviceUnits(2);
        _lblRuntime.Location = new Point(x, y);
        y = _lblRuntime.Bottom + LogicalToDeviceUnits(12);

        var descSize = TextRenderer.MeasureText(_lblDescription.Text, Font, new Size(textWidth, int.MaxValue), TextFormatFlags.WordBreak);
        _lblDescription.SetBounds(x, y, textWidth, descSize.Height);
        y = _lblDescription.Bottom + LogicalToDeviceUnits(10);
        _lnkRepo.Location = new Point(x, y);
        y = _lnkRepo.Bottom + gap;
        _txtExe.SetBounds(x, y, textWidth, _txtExe.PreferredHeight);
        y = _txtExe.Bottom + pad;

        var btnText = TextRenderer.MeasureText(_btnOk.Text, Font);
        int btnWidth = Math.Max(btnText.Width + LogicalToDeviceUnits(24), LogicalToDeviceUnits(80));
        int btnHeight = btnText.Height + LogicalToDeviceUnits(10);
        int right = x + textWidth;
        _btnOk.SetBounds(right - btnWidth, y, btnWidth, btnHeight);

        ClientSize = new Size(right + pad, _btnOk.Bottom + pad);
    }

    /// <summary>실행 파일에 넣은 app.ico 에서 지금 크기에 가장 알맞은 이미지를 고른다.</summary>
    private void SetIcon(int size)
    {
        using var s = typeof(AboutForm).Assembly.GetManifestResourceStream("ClaudeHistory.app.ico");
        if (s == null) return;
        using var icon = new Icon(s, new Size(size, size));
        var old = _icon.Image;
        _icon.Image = icon.ToBitmap();
        old?.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _icon.Image?.Dispose();
            _toolTip.Dispose();
            _lblName.Font.Dispose();
            _txtExe.Font.Dispose();
        }
        base.Dispose(disposing);
    }
}
