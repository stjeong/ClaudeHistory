namespace ClaudeHistory;

/// <summary>
/// "최신 버전 업데이트" 진행 창. 최신 릴리스를 확인하고, 사용자가 동의하면 내려받아 설치를 시작한다.
/// 설치를 시작했으면 <see cref="UpdateStarted"/> 가 true 이고, 호출한 쪽은 프로그램을 끝내야 한다.
/// </summary>
public sealed class UpdateForm : Form
{
    private const string Caption = "최신 버전 업데이트";

    private readonly Label _lblStatus = new() { AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ProgressBar _progress = new() { Style = ProgressBarStyle.Marquee, Maximum = 1000 };
    private readonly Button _btnCancel = new() { Text = "취소", DialogResult = DialogResult.Cancel };
    private readonly CancellationTokenSource _cts = new();

    public bool UpdateStarted { get; private set; }

    public UpdateForm()
    {
        Text = Caption;
        // 크기는 ApplyLayout 에서 현재 DPI 로 직접 정한다.
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        CancelButton = _btnCancel;
        Controls.AddRange(new Control[] { _lblStatus, _progress, _btnCancel });
        _btnCancel.Click += (_, _) => _cts.Cancel();
        SetStatus("최신 버전을 확인하는 중…");
        ApplyLayout();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e)
    {
        base.OnDpiChanged(e);
        ApplyLayout();
    }

    /// <summary>현재 DPI 와 글꼴에 맞춰 컨트롤 크기와 위치를 정한다.</summary>
    private void ApplyLayout()
    {
        int pad = LogicalToDeviceUnits(12);
        int width = LogicalToDeviceUnits(400);
        int lineHeight = TextRenderer.MeasureText("가", Font).Height;

        _lblStatus.SetBounds(pad, pad, width, lineHeight * 2);
        _progress.SetBounds(pad, _lblStatus.Bottom + LogicalToDeviceUnits(6), width, LogicalToDeviceUnits(18));

        var textSize = TextRenderer.MeasureText(_btnCancel.Text, Font);
        int btnWidth = Math.Max(textSize.Width + LogicalToDeviceUnits(24), LogicalToDeviceUnits(80));
        int btnHeight = textSize.Height + LogicalToDeviceUnits(10);
        _btnCancel.SetBounds(pad + width - btnWidth, _progress.Bottom + pad, btnWidth, btnHeight);

        ClientSize = new Size(width + pad * 2, _btnCancel.Bottom + pad);
    }

    private void SetStatus(string text, double? progress = null)
    {
        if (IsDisposed) return;
        _lblStatus.Text = text;
        if (progress is >= 0)
        {
            _progress.Style = ProgressBarStyle.Continuous;
            _progress.Value = (int)Math.Clamp(progress.Value * _progress.Maximum, 0, _progress.Maximum);
        }
        else
        {
            _progress.Style = ProgressBarStyle.Marquee;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _cts.Cancel();
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _cts.Dispose();
        base.Dispose(disposing);
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            await RunAsync(_cts.Token);
        }
        catch (OperationCanceledException) when (_cts.IsCancellationRequested)
        {
            // 사용자가 취소함
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                MessageBox.Show(this, $"업데이트하지 못했습니다.\n{ex.Message}", Caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        if (!IsDisposed)
        {
            DialogResult = UpdateStarted ? DialogResult.OK : DialogResult.Cancel;
            Close();
        }
    }

    private async Task RunAsync(CancellationToken ct)
    {
        var current = Updater.CurrentVersion;
        var release = await Updater.GetLatestReleaseAsync(ct);

        if (release.Version <= current)
        {
            MessageBox.Show(this, $"이미 최신 버전입니다.\n\n현재 버전: {Format(current)}\n최신 릴리스: {release.Tag}",
                Caption, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        bool packaged = Updater.IsPackaged;
        var asset = release.FindAsset(Updater.InstallerSuffix);
        if (asset == null)
        {
            OfferReleasePage(release, $"{release.Tag} 릴리스에 {(packaged ? "msix" : "zip")} 파일이 없습니다.");
            return;
        }
        if (!packaged && !Updater.CanWriteAppDirectory())
        {
            OfferReleasePage(release, $"프로그램 폴더에 파일을 쓸 수 없어 자동으로 업데이트할 수 없습니다.\n{AppContext.BaseDirectory}");
            return;
        }

        var notes = release.Notes.Trim();
        if (notes.Length > 800) notes = notes[..800] + "…";
        var answer = MessageBox.Show(this,
            $"새 버전이 있습니다.\n\n현재 버전: {Format(current)}\n최신 버전: {release.Tag}\n\n" +
            (notes.Length > 0 ? notes + "\n\n" : "") +
            "내려받아 설치할까요? 설치하는 동안 프로그램이 종료됩니다.",
            Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (answer != DialogResult.Yes) return;

        var workDir = Updater.GetWorkDirectory(release);
        var path = Path.Combine(workDir, asset.Name);
        double totalMb = asset.Size / 1048576.0;
        var progress = new Progress<double>(p =>
            SetStatus(p >= 0 ? $"{asset.Name} 내려받는 중… {p * totalMb:0.0} / {totalMb:0.0} MB" : $"{asset.Name} 내려받는 중…", p));
        SetStatus($"{asset.Name} 내려받는 중…", 0);
        await Updater.DownloadAsync(asset, path, progress, ct);

        if (packaged)
        {
            if (!await EnsureCertificateTrustedAsync(release, workDir, ct)) return;
            SetStatus("앱 설치 관리자를 여는 중…");
            Updater.StartMsixInstall(path);
        }
        else
        {
            SetStatus("업데이트를 준비하는 중…");
            await Task.Run(() => Updater.StartZipUpdate(path, workDir), ct);
        }
        _btnCancel.Enabled = false;
        UpdateStarted = true;
    }

    /// <summary>
    /// msix 서명 인증서(릴리스의 .cer)를 신뢰하지 않으면 설치할 수 없으므로, 사용자에게 물어 설치한다.
    /// 릴리스에 .cer 이 없으면 정식 인증서로 서명된 것으로 보고 그대로 진행한다.
    /// </summary>
    private async Task<bool> EnsureCertificateTrustedAsync(ReleaseInfo release, string workDir, CancellationToken ct)
    {
        var cerAsset = release.FindAsset(".cer");
        if (cerAsset == null) return true;

        var cerPath = Path.Combine(workDir, cerAsset.Name);
        SetStatus($"{cerAsset.Name} 내려받는 중…");
        await Updater.DownloadAsync(cerAsset, cerPath, null, ct);
        if (Updater.IsCertificateTrusted(cerPath)) return true;

        var answer = MessageBox.Show(this,
            $"{release.Tag} 의 msix 는 자체 서명 인증서로 서명돼 있어, 설치하려면 그 인증서({cerAsset.Name})를 " +
            "이 컴퓨터의 \"신뢰할 수 있는 사용자\" 저장소에 등록해야 합니다.\n\n" +
            "관리자 권한으로 인증서를 등록할까요?",
            Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes) return false;

        SetStatus("인증서를 등록하는 중…");
        return await Task.Run(() => Updater.InstallCertificate(cerPath), ct);
    }

    private void OfferReleasePage(ReleaseInfo release, string message)
    {
        var answer = MessageBox.Show(this, $"{message}\n\n릴리스 페이지를 열어 직접 내려받을까요?",
            Caption, MessageBoxButtons.YesNo, MessageBoxIcon.Information);
        if (answer == DialogResult.Yes)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(release.PageUrl) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>1.0.1.0 → "1.0.1" (네 번째 자리가 0 이면 생략)</summary>
    private static string Format(Version v) => v.Revision > 0 ? v.ToString() : v.ToString(3);
}
