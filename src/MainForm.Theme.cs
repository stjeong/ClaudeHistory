using System.Runtime.InteropServices;

namespace ClaudeHistory;

/// <summary>
/// "보기 > 테마" 메뉴와 DeskInfo 의 테마 메시지 처리.
/// <list type="bullet">
/// <item>처음 창을 만들 때 DeskInfo 가 등록한 "sysnet.DeskInfo.GetCurrentTheme" 메시지를 wParam 에 이 창의 핸들을 넣어
/// 모든 최상위 창에 보낸다. DeskInfo 는 이 핸들로 "sysnet.DeskInfo.SetCurrentTheme" (wParam 1: 다크, 0: 밝은 테마) 을 보내 답한다.</item>
/// <item>DeskInfo 는 설정이 바뀔 때마다 "sysnet.DeskInfo.SetCurrentTheme" 을 모든 최상위 창에 보낸다.</item>
/// <item>"SetCurrentTheme" 의 lParam 은 DeskInfo 창의 핸들이다. DeskInfoLink 에 넘겨 WM_COPYDATA 를 보낼 곳으로 쓴다.</item>
/// <item>받은 값은 "기본" 테마일 때만 적용하고, "Light" / "Dark" 를 고른 동안에는 기억만 해 둔다.</item>
/// </list>
/// </summary>
public partial class MainForm
{
    private static readonly uint WM_USER_GET_CURRENT_THEME = RegisterWindowMessage("sysnet.DeskInfo.GetCurrentTheme");
    private static readonly uint WM_USER_SET_CURRENT_THEME = RegisterWindowMessage("sysnet.DeskInfo.SetCurrentTheme");
    private static readonly IntPtr HWND_BROADCAST = new(0xFFFF);

    private bool _themeQuerySent;
    private bool _themePending;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // 테마를 바꿀 때 창 핸들을 다시 만드므로, 처음 만들 때만 묻는다.
        if (_themeQuerySent || WM_USER_GET_CURRENT_THEME == 0) return;
        _themeQuerySent = true;
        PostMessage(HWND_BROADCAST, WM_USER_GET_CURRENT_THEME, Handle, IntPtr.Zero);
    }

    /// <summary>DeskInfo 의 테마 메시지면 처리하고 true.</summary>
    private bool HandleThemeMessage(ref Message m)
    {
        if (WM_USER_SET_CURRENT_THEME == 0 || (uint)m.Msg != WM_USER_SET_CURRENT_THEME) return false;
        AppOptions.DeskInfoDark = m.WParam != IntPtr.Zero;
        // 받은 메시지를 처리하는 중에 DeskInfo 로 SendMessage 하지 않도록 나중에 등록한다.
        var deskInfo = m.LParam;
        BeginInvoke(() => DeskInfoLink.OnDeskInfoWindow(deskInfo, Handle));
        if (AppOptions.Theme == ThemeMode.Default) RequestApplyTheme();
        m.Result = 1;
        return true;
    }

    private void mnuView_DropDownOpening(object? sender, EventArgs e) => UpdateThemeMenu();

    private void UpdateThemeMenu()
    {
        var mode = AppOptions.Theme;
        mnuThemeLight.Checked = mode == ThemeMode.Light;
        mnuThemeDark.Checked = mode == ThemeMode.Dark;
        mnuThemeDefault.Checked = mode == ThemeMode.Default;
    }

    /// <summary>테마를 고르고 바로 적용한다. 고른 테마는 다음 실행 때도 유지된다.</summary>
    private void mnuThemeItem_Click(object? sender, EventArgs e)
    {
        AppOptions.Theme = sender == mnuThemeLight ? ThemeMode.Light
                         : sender == mnuThemeDark ? ThemeMode.Dark
                         : ThemeMode.Default;
        UpdateThemeMenu();
        RequestApplyTheme();
    }

    /// <summary>
    /// 설정에 맞는 테마가 지금과 다르면 바꾼다. 테마를 바꾸면 창 핸들을 다시 만드는데, 그러면 이 창이 띄운
    /// 대화 상자도 함께 닫히므로 대화 상자나 메시지 상자가 떠 있는 동안에는 닫힌 뒤(창이 다시 활성화될 때)로 미룬다.
    /// </summary>
    private void RequestApplyTheme()
    {
        if (!IsHandleCreated || IsDisposed) return;
        if (Application.OpenForms.Count > 1 || !IsWindowEnabled(Handle))
        {
            _themePending = true;
            return;
        }
        _themePending = false;
        BeginInvoke(ApplyTheme);   // 메뉴가 닫히고 메시지 처리가 끝난 뒤에 창을 다시 만든다
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        if (_themePending) RequestApplyTheme();
    }

    /// <summary>설정에 맞춰 창의 테마를 바꾼다.</summary>
    private void ApplyTheme()
    {
        bool dark = AppOptions.UseDarkTheme;
        if (dark == Theme.IsDark || IsDisposed) return;
        // 목록이 항목을 다시 넣는 동안 항목마다 오는 체크/선택 이벤트는 무시한다 (항목이 많으면 매우 느려진다).
        _populating = _populatingRecent = true;
        try
        {
            Theme.Switch(this, dark);
        }
        finally
        {
            _populating = _populatingRecent = false;
        }
        UpdateRecentButtons();
        UpdateSessionSortArrows();   // 머리글의 정렬 화살표는 핸들을 다시 만들면 사라진다
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowEnabled(IntPtr hwnd);
}
