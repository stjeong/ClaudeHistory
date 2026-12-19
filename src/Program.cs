using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ClaudeHistory;

internal static class Program
{
    // 같은 Windows 로그인 세션 안에서 하나만 실행되도록 하는 이름 있는 뮤텍스
    private const string MutexName = @"Local\ClaudeHistory.SingleInstance.7F3C2B1E";

    /// <returns>종료 코드. "/exit" 로 실행했을 때 실행 중인 인스턴스를 끝내지 못했으면 1.</returns>
    [STAThread]
    static int Main(string[] args)
    {
        // ClaudeHistory.exe /exit : 실행 중인 인스턴스가 있으면 종료시키고, 이 프로세스도 창 없이 바로 끝낸다.
        if (args.Any(a => a.Equals("/exit", StringComparison.OrdinalIgnoreCase) ||
                          a.Equals("-exit", StringComparison.OrdinalIgnoreCase)))
        {
            return CloseRunningInstances() ? 0 : 1;
        }

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            // 이미 실행 중: 그 창을 앞으로 가져오고 끝낸다.
            BringExistingInstanceToFront();
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.SetColorMode(AppOptions.UseDarkTheme ? SystemColorMode.Dark : SystemColorMode.Classic);
        DeskInfoLink.Register();
        try
        {
            Application.Run(new MainForm());
        }
        finally
        {
            DeskInfoLink.Unregister();
        }
        GC.KeepAlive(mutex);
        return 0;
    }

    /// <summary>
    /// 같은 로그인 세션에서 실행 중인 다른 인스턴스를 종료한다. 창의 닫기 버튼을 누른 것처럼
    /// WM_CLOSE 로 정상 종료를 요청하고, 5초 안에 끝나지 않으면 강제로 끝낸다.
    /// </summary>
    /// <returns>실행 중인 인스턴스가 없거나 모두 종료됐으면 true</returns>
    private static bool CloseRunningInstances()
    {
        using var current = Process.GetCurrentProcess();
        bool allClosed = true;
        foreach (var p in Process.GetProcessesByName(current.ProcessName))
        {
            using (p)
            {
                if (p.Id == current.Id || p.SessionId != current.SessionId) continue;
                try
                {
                    if (!p.CloseMainWindow() || !p.WaitForExit(5000))
                    {
                        // 창이 없거나(시작 직후) 대화상자 등으로 닫히지 않으면 강제 종료
                        p.Kill();
                        p.WaitForExit(5000);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // 그 사이 이미 끝났으면 InvalidOperationException
                }
                p.Refresh();
                if (!p.HasExited) allClosed = false;
            }
        }
        return allClosed;
    }

    /// <summary>먼저 실행된 같은 프로그램의 주 창을 찾아 (최소화돼 있으면 복원하고) 전면으로 띄운다.</summary>
    private static void BringExistingInstanceToFront()
    {
        using var current = Process.GetCurrentProcess();
        // 막 시작된 직후라 아직 창이 없을 수 있으므로 잠시 다시 시도한다.
        for (int attempt = 0; attempt < 20; attempt++)
        {
            foreach (var p in Process.GetProcessesByName(current.ProcessName))
            {
                using (p)
                {
                    if (p.Id == current.Id || p.SessionId != current.SessionId) continue;
                    var hwnd = p.MainWindowHandle;
                    if (hwnd == IntPtr.Zero) continue;

                    if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
                    SetForegroundWindow(hwnd);
                    return;
                }
            }
            Thread.Sleep(100);
        }
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);
}
