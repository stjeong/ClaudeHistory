using System.Runtime.InteropServices;
using System.Text;

namespace ClaudeHistory;

/// <summary>
/// 실행 중인 동안 이 프로세스를 DeskInfo 의 "Programs" 목록에 올린다.
/// DeskInfo 창의 핸들은 DeskInfo 가 보내는 "sysnet.DeskInfo.SetCurrentTheme" 메시지의 lParam 으로 알게 되고
/// (MainForm.Theme.cs), 그 창에 WM_COPYDATA 로 명령을 보낸다.
/// <list type="bullet">
/// <item>CMD_ADD_PROGRAM (dwData 1): <c>{ "name": "ClaudeHistory", "pid": [pid] }</c>. DeskInfo 창을 처음 알게 됐을 때와
/// 창이 바뀌었을 때(DeskInfo 를 다시 시작한 경우) 보낸다. 같은 PID 를 다시 보내도 DeskInfo 는 하나로 처리한다.</item>
/// <item>CMD_DEL_PROGRAM (dwData 2): <c>{ "pid": [pid] }</c>. 프로그램이 끝날 때 보낸다.</item>
/// </list>
/// </summary>
internal static class DeskInfoLink
{
    private const string ProgramName = "ClaudeHistory";
    private const int CMD_ADD_PROGRAM = 1;
    private const int CMD_DEL_PROGRAM = 2;
    private const int WM_COPYDATA = 0x004A;
    private const uint SMTO_ABORTIFHUNG = 0x0002;
    private const uint TimeoutMs = 2000;

    /// <summary>마지막으로 받은 "SetCurrentTheme" 의 lParam: DeskInfo 창의 핸들.</summary>
    public static IntPtr Window { get; private set; }

    /// <summary>CMD_ADD_PROGRAM 이 성공한 DeskInfo 창. 끝날 때 이 창에만 CMD_DEL_PROGRAM 을 보낸다.</summary>
    private static IntPtr _registeredWindow;

    /// <summary>
    /// "SetCurrentTheme" 을 받았을 때 호출. lParam 을 보관하고, 처음 보는 DeskInfo 창이면 이 프로세스를 등록한다.
    /// </summary>
    public static void OnDeskInfoWindow(IntPtr window, IntPtr sender)
    {
        if (window == IntPtr.Zero) return;
        Window = window;
        if (window == _registeredWindow || !IsWindow(window)) return;
        var json = $"{{ \"name\": \"{ProgramName}\", \"pid\": {Environment.ProcessId} }}";
        if (Send(window, sender, CMD_ADD_PROGRAM, json)) _registeredWindow = window;
    }

    /// <summary>프로그램 종료 시 호출. 등록했던 DeskInfo 창이 아직 있으면 목록에서 지운다.</summary>
    public static void Unregister()
    {
        var window = _registeredWindow;
        _registeredWindow = IntPtr.Zero;
        if (window == IntPtr.Zero || !IsWindow(window)) return;
        Send(window, IntPtr.Zero, CMD_DEL_PROGRAM, $"{{ \"pid\": {Environment.ProcessId} }}");
    }

    /// <summary>WM_COPYDATA 로 명령을 보낸다. DeskInfo 가 응답하지 않아도 오래 기다리지 않는다. 처리됐으면 true.</summary>
    private static bool Send(IntPtr window, IntPtr sender, int command, string json)
    {
        var bytes = Encoding.UTF8.GetBytes(json);
        var buffer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, buffer, bytes.Length);
            var data = new COPYDATASTRUCT { dwData = command, cbData = bytes.Length, lpData = buffer };
            var sent = SendMessageTimeout(window, WM_COPYDATA, sender, ref data, SMTO_ABORTIFHUNG, TimeoutMs, out var result);
            return sent != IntPtr.Zero && result == 1;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct COPYDATASTRUCT
    {
        public IntPtr dwData;
        public int cbData;
        public IntPtr lpData;
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)]
    private static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, ref COPYDATASTRUCT lParam,
        uint flags, uint timeout, out IntPtr result);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hwnd);
}
