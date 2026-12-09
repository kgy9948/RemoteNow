using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace RemoteNow;

/// <summary>
/// 데스크톱(Default · Winlogon) 다루기와 '데스크톱을 지정해서' 프로세스 띄우기.
/// 서비스 모드의 에이전트는 SYSTEM 으로 사용자 세션에 떠 있어서, UAC · 잠금 화면(Winlogon 데스크톱)으로 바뀌면
/// 입력 스레드를 그 데스크톱에 붙이고 FFmpeg 도 그 데스크톱으로 다시 띄운다.
/// </summary>
public static class Native
{
    const uint DESKTOP_READOBJECTS = 0x0001, GENERIC_ALL = 0x10000000;
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
    [DllImport("user32.dll", SetLastError = true)] static extern bool CloseDesktop(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h, int index, StringBuilder buf, int len, out int needed);

    /// <summary>지금 입력을 받는 데스크톱 이름 (Default · Winlogon · Screen-saver). 열 수 없으면 "Winlogon" (보안 데스크톱으로 봄)</summary>
    public static string InputDesktop()
    {
        var h = OpenInputDesktop(0, false, DESKTOP_READOBJECTS);
        if (h == IntPtr.Zero) return "Winlogon";
        try { var sb = new StringBuilder(256); return GetUserObjectInformation(h, 2, sb, sb.Capacity * 2, out _) ? sb.ToString() : "Default"; }
        finally { CloseDesktop(h); }
    }

    public static bool IsSecure(string desk) => !string.Equals(desk, "Default", StringComparison.OrdinalIgnoreCase);

    /// <summary>이 스레드를 지금 입력 데스크톱에 붙인다 (창 · 훅이 없는 스레드에서만 됨). 성공하면 그 데스크톱 이름</summary>
    public static string AttachThreadToInputDesktop(ref IntPtr current)
    {
        var h = OpenInputDesktop(0, false, GENERIC_ALL);
        if (h == IntPtr.Zero) return null;
        if (!SetThreadDesktop(h)) { CloseDesktop(h); return null; }
        if (current != IntPtr.Zero) CloseDesktop(current);
        current = h;
        var sb = new StringBuilder(256);
        return GetUserObjectInformation(h, 2, sb, sb.Capacity * 2, out _) ? sb.ToString() : "Default";
    }

    // ── 프로세스 ──
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [StructLayout(LayoutKind.Sequential)] struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public bool bInheritHandle; }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcessAsUserW(IntPtr token, string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool CreatePipe(out IntPtr read, out IntPtr write, ref SECURITY_ATTRIBUTES sa, int size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetHandleInformation(IntPtr h, uint mask, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern IntPtr CreateFileW(string name, uint access, uint share, ref SECURITY_ATTRIBUTES sa, uint disp, uint flags, IntPtr tmpl);
    const uint CREATE_NO_WINDOW = 0x08000000, CREATE_UNICODE_ENVIRONMENT = 0x400, STARTF_USESTDHANDLES = 0x100, STARTF_USESHOWWINDOW = 0x1;

    /// <summary>stdout 을 읽을 수 있게, 지정한 데스크톱(winsta0\Default · winsta0\Winlogon)에서 프로세스를 띄운다</summary>
    public sealed class Child : IDisposable
    {
        public int Pid; public Stream StdOut; public Stream StdErr; IntPtr _proc;
        public bool HasExited => _proc == IntPtr.Zero || WaitForSingleObject(_proc, 0) == 0;
        public void Kill() { try { if (_proc != IntPtr.Zero) TerminateProcess(_proc, 1); } catch { } }
        public void Dispose() { Kill(); try { StdOut?.Dispose(); StdErr?.Dispose(); } catch { } if (_proc != IntPtr.Zero) { CloseHandle(_proc); _proc = IntPtr.Zero; } }
        internal Child(IntPtr proc) { _proc = proc; }
        public IntPtr Handle => _proc;
    }
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);

    static (IntPtr read, IntPtr write) Pipe()
    {
        var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = true };
        if (!CreatePipe(out var r, out var w, ref sa, 1 << 20)) throw new Win32Exception();
        SetHandleInformation(r, 1, 0);   // 읽는 쪽은 자식에게 물려주지 않음
        return (r, w);
    }

    public static Child Start(string exe, string args, string desktop, IntPtr token = default)
    {
        var (outR, outW) = Pipe();
        var (errR, errW) = Pipe();
        var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = true };
        IntPtr nul = CreateFileW("NUL", 0x80000000u, 3, ref sa, 3, 0, IntPtr.Zero);
        var si = new STARTUPINFO
        {
            cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = desktop, dwFlags = (int)(STARTF_USESTDHANDLES | STARTF_USESHOWWINDOW),
            hStdInput = nul, hStdOutput = outW, hStdError = errW
        };
        var cmd = new StringBuilder($"\"{exe}\" {args}");
        bool ok = token == IntPtr.Zero
            ? CreateProcessW(exe, cmd, IntPtr.Zero, IntPtr.Zero, true, CREATE_NO_WINDOW, IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out var pi)
            : CreateProcessAsUserW(token, exe, cmd, IntPtr.Zero, IntPtr.Zero, true, CREATE_NO_WINDOW, IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out pi);
        int err = Marshal.GetLastWin32Error();
        CloseHandle(outW); CloseHandle(errW); if (nul != new IntPtr(-1)) CloseHandle(nul);
        if (!ok) { CloseHandle(outR); CloseHandle(errR); throw new Win32Exception(err); }
        CloseHandle(pi.hThread);
        return new Child(pi.hProcess)
        {
            Pid = pi.dwProcessId,
            StdOut = new FileStream(new SafeFileHandle(outR, true), FileAccess.Read, 1 << 16),
            StdErr = new FileStream(new SafeFileHandle(errR, true), FileAccess.Read, 4096)
        };
    }

    // ── 서비스 → 사용자 세션에 SYSTEM 에이전트 띄우기 ──
    [DllImport("kernel32.dll")] public static extern uint WTSGetActiveConsoleSessionId();
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr proc, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool DuplicateTokenEx(IntPtr tok, uint access, IntPtr sa, int level, int type, out IntPtr dup);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool SetTokenInformation(IntPtr tok, int cls, ref uint info, int len);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

    /// <summary>이 (SYSTEM) 프로세스의 토큰을 복제해 세션만 바꾼 것 — 그 세션의 Winlogon 데스크톱까지 다룰 수 있다</summary>
    public static IntPtr SystemTokenForSession(uint session)
    {
        if (!OpenProcessToken(GetCurrentProcess(), 0x000F01FF, out var tok)) throw new Win32Exception();
        try
        {
            if (!DuplicateTokenEx(tok, 0x02000000, IntPtr.Zero, 2, 1, out var dup)) throw new Win32Exception();
            if (!SetTokenInformation(dup, 12, ref session, 4)) { CloseHandle(dup); throw new Win32Exception(); }
            return dup;
        }
        finally { CloseHandle(tok); }
    }

    public static bool IsSystem => System.Security.Principal.WindowsIdentity.GetCurrent().IsSystem;
    public static bool IsAdmin
    {
        get { try { return new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); } catch { return false; } }
    }
}
