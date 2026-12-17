using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ClaudeHistory;

/// <summary>다크 테마에서 .NET 의 다크 모드(Application.SetColorMode)가 밝게 남겨 두는 부분을 보완한다.</summary>
internal static class Theme
{
    public static bool IsDark => Application.IsDarkModeEnabled;

    /// <summary>하위 컨트롤까지 현재 테마에 맞춘다. 컨트롤을 만들었을 때와 테마를 바꿨을 때 부른다.</summary>
    public static void Apply(Control root)
    {
        switch (root)
        {
            // 다크 모드의 눈금선은 흰색이라 글자보다 도드라지므로 끈다.
            case GridListView list:
                list.GridLines = !IsDark;
                break;
            // 배경색을 직접 바꿔야 WinForms 가 갖고 있던 이전 테마의 배경 브러시를 버린다.
            case TextBoxBase text:
                var back = text.ReadOnly ? SystemColors.Control : SystemColors.Window;
                text.BackColor = IsDark ? ToRgb(back) : back;
                break;
            case LinkLabel link:
                link.LinkColor = IsDark ? Color.LightSkyBlue : Color.Empty;   // Empty: 기본 링크 색
                break;
            case TabPage page:
                page.BackColor = IsDark ? ToRgb(SystemColors.Control) : Color.Empty;
                page.UseVisualStyleBackColor = !IsDark;
                break;
            case StatusStrip strip when strip.Renderer is not StatusRenderer:
                strip.Renderer = new StatusRenderer();
                break;
        }
        foreach (Control c in root.Controls) Apply(c);
    }

    /// <summary>
    /// 시스템 색과 같은 색의 RGB 값.
    /// 다크 모드에서 시스템 색을 그대로 BackColor 로 쓰면 빈 영역이 Windows 의 (밝은) 시스템 브러시로 칠해진다.
    /// </summary>
    private static Color ToRgb(Color systemColor) => Color.FromArgb(systemColor.ToArgb());

    /// <summary>실행 중에 색 모드를 바꾸고, 이미 만들어진 창을 제목 표시줄까지 새 테마로 바꾼다.</summary>
    public static void Switch(Form form, bool dark)
    {
        Application.SetColorMode(dark ? SystemColorMode.Dark : SystemColorMode.Classic);
        Apply(form);
        RecreateHandles(form);
        int immersive = dark ? 1 : 0;
        _ = DwmSetWindowAttribute(form.Handle, DWMWA_USE_IMMERSIVE_DARK_MODE, ref immersive, sizeof(int));
        RedrawWindow(form.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_FRAME);
    }

    /// <summary>
    /// 폼과 모든 하위 컨트롤의 창 핸들을 다시 만든다. 폼의 핸들을 다시 만들 때 일부 하위 컨트롤은
    /// 기존 핸들을 유지한 채 옮겨지기만 해서 이전 테마로 남으므로, 그런 컨트롤은 따로 다시 만든다.
    /// </summary>
    private static void RecreateHandles(Form form)
    {
        var before = new Dictionary<Control, IntPtr>();
        var topItems = new List<(ListView List, ListViewItem Top)>();   // 목록의 스크롤 위치
        Collect(form);
        CallRecreateHandle(form);
        Refresh(form);
        foreach (var (list, top) in topItems)
            if (list.IsHandleCreated && top.ListView == list) list.TopItem = top;

        void Collect(Control c)
        {
            if (c.IsHandleCreated)
            {
                before[c] = c.Handle;
                if (c is ListView { TopItem: { Index: > 0 } top } list) topItems.Add((list, top));
            }
            foreach (Control child in c.Controls) Collect(child);
        }
        void Refresh(Control c)
        {
            if (c.IsHandleCreated && before.TryGetValue(c, out var old) && old == c.Handle) CallRecreateHandle(c);
            foreach (Control child in c.Controls) Refresh(child);
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "RecreateHandle")]
    private static extern void CallRecreateHandle(Control control);

    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_FRAME = 0x400;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, uint flags);

    /// <summary>상태 표시줄 배경은 비주얼 스타일이 그려 다크 모드에서도 밝으므로 직접 칠한다.</summary>
    private sealed class StatusRenderer : ToolStripSystemRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (!IsDark) { base.OnRenderToolStripBackground(e); return; }
            using var b = new SolidBrush(SystemColors.Control);
            e.Graphics.FillRectangle(b, e.AffectedBounds);
        }
    }
}

/// <summary>라이트 테마에서만 눈금선을 보여 주는 ListView.</summary>
internal sealed class GridListView : ListView;

/// <summary>
/// 다크 테마일 때 탭 머리글 줄과 테두리를 직접 그리는 TabControl (기본 컨트롤은 이 부분을 밝게 그린다).
/// 각 탭의 내용은 두 테마 모두 DrawItem 이벤트로 그린다.
/// </summary>
internal sealed class ThemedTabControl : TabControl
{
    private const int WM_PAINT = 0x000F, WM_ERASEBKGND = 0x0014, WM_PRINTCLIENT = 0x0318;

    protected override void WndProc(ref Message m)
    {
        if (Theme.IsDark)
        {
            switch (m.Msg)
            {
                case WM_ERASEBKGND:
                    m.Result = 1;
                    return;
                case WM_PRINTCLIENT:
                    using (var g = Graphics.FromHdc(m.WParam)) PaintDark(g);
                    return;
                case WM_PAINT:
                    var hdc = BeginPaint(Handle, out var ps);
                    try
                    {
                        if (hdc != IntPtr.Zero && ClientSize is { Width: > 0, Height: > 0 })
                        {
                            using var buffer = BufferedGraphicsManager.Current.Allocate(hdc, ClientRectangle);
                            PaintDark(buffer.Graphics);
                            buffer.Render(hdc);
                        }
                    }
                    finally
                    {
                        EndPaint(Handle, ref ps);
                    }
                    return;
            }
        }
        base.WndProc(ref m);
    }

    private void PaintDark(Graphics g)
    {
        using var back = new SolidBrush(SystemColors.Control);
        g.FillRectangle(back, ClientRectangle);
        using var line = new Pen(SystemColors.ControlDark);
        int top = TabCount > 0 ? GetTabRect(Math.Max(SelectedIndex, 0)).Bottom : 0;
        g.DrawRectangle(line, 0, top, Width - 1, Height - top - 1);
        for (int i = 0; i < TabCount; i++)
        {
            var r = GetTabRect(i);
            if (!r.IntersectsWith(ClientRectangle)) continue;
            OnDrawItem(new DrawItemEventArgs(g, Font, r, i, i == SelectedIndex ? DrawItemState.Selected : DrawItemState.None));
            g.DrawRectangle(line, r.X, r.Y, r.Width - 1, r.Height);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public int left, top, right, bottom;
        public int fRestore, fIncUpdate;
        public long r0, r1, r2, r3;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT ps);

    [DllImport("user32.dll")]
    private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT ps);
}
