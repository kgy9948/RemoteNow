using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace RemoteNow;

/// <summary>
/// 원격 전원 · 세션 메뉴: 잠그기 · 로그아웃 · 다시 시작 · 끄기 · 절전.
/// 잠그기는 입력 스레드(지금 입력 데스크톱에 붙어 있음)에서 LockWorkStation, 안 되면(서비스 모드의 SYSTEM) 세션 연결 끊기 = 잠금 화면.
/// </summary>
public static class Power
{
    [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
    [DllImport("wtsapi32.dll", SetLastError = true)] static extern bool WTSDisconnectSession(IntPtr server, int session, bool wait);
    [DllImport("wtsapi32.dll", SetLastError = true)] static extern bool WTSLogoffSession(IntPtr server, int session, bool wait);
    [DllImport("powrprof.dll", SetLastError = true)] static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr proc, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValueW(string sys, string name, out long luid);
    [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr tok, bool disableAll, ref TOKEN_PRIVILEGES state, int len, IntPtr prev, IntPtr retLen);
    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct TOKEN_PRIVILEGES { public int Count; public long Luid; public int Attr; }

    static int Session => Process.GetCurrentProcess().SessionId;

    /// <summary>입력 스레드에서 부른다 (Input.Handle "power")</summary>
    public static void Do(string action)
    {
        Log.Write("원격 전원 명령: " + action);
        switch (action)
        {
            case "lock": Lock(); break;
            case "signout": if (!WTSLogoffSession(IntPtr.Zero, Session, false)) Log.Write("로그아웃 실패: " + Marshal.GetLastWin32Error()); break;
            case "restart": Later(() => Run("shutdown.exe", "/r /t 0")); break;
            case "shutdown": Later(() => Run("shutdown.exe", "/s /t 0")); break;
            case "sleep": Later(() => { EnableShutdownPrivilege(); if (!SetSuspendState(false, false, false)) Log.Write("절전 실패: " + Marshal.GetLastWin32Error()); }); break;
        }
    }

    public static void Lock()
    {
        if (LockWorkStation()) return;
        int err = Marshal.GetLastWin32Error();
        // SYSTEM 에이전트는 사용자로 로그인한 프로세스가 아니라서 LockWorkStation 이 안 될 수 있다 → 콘솔 세션 연결을 끊으면 잠금 화면으로 감
        if (!WTSDisconnectSession(IntPtr.Zero, Session, false)) Log.Write($"잠그기 실패: {err} / {Marshal.GetLastWin32Error()}");
    }

    // 끄기 · 다시 시작 · 절전은 1초 뒤에 (그 사이 기기에 응답 · 로그가 나가게)
    static void Later(Action a) => Task.Run(async () => { await Task.Delay(1000); try { a(); } catch (Exception ex) { Log.Write("전원 명령 실패: " + ex.Message); } });

    static void Run(string exe, string args)
    {
        using var p = Process.Start(new ProcessStartInfo(exe, args) { CreateNoWindow = true, UseShellExecute = false });
    }

    static void EnableShutdownPrivilege()
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, 0x0020 | 0x0008, out var tok)) return;
        try
        {
            if (!LookupPrivilegeValueW(null, "SeShutdownPrivilege", out long luid)) return;
            var tp = new TOKEN_PRIVILEGES { Count = 1, Luid = luid, Attr = 2 };
            AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
        }
        finally { Native.CloseHandle(tok); }
    }
}

/// <summary>깨우기 (Wake-on-LAN 매직 패킷): FF×6 + MAC×16 을 UDP 9 · 7 로 브로드캐스트 (+ PC 주소로도)</summary>
public static class Wol
{
    public static int Send(string macs, string hostIp)
    {
        int sent = 0;
        foreach (var m in (macs ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var hex = new string(m.Where(Uri.IsHexDigit).ToArray());
            if (hex.Length != 12) continue;
            var mac = Enumerable.Range(0, 6).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
            var pkt = new byte[102];
            for (int i = 0; i < 6; i++) pkt[i] = 0xFF;
            for (int i = 0; i < 16; i++) Buffer.BlockCopy(mac, 0, pkt, 6 + i * 6, 6);
            var targets = new List<IPAddress> { IPAddress.Broadcast };
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork && ua.IPv4Mask != null && !IPAddress.IsLoopback(ua.Address))
                    {
                        var a = ua.Address.GetAddressBytes(); var k = ua.IPv4Mask.GetAddressBytes();
                        targets.Add(new IPAddress(a.Select((x, i) => (byte)(x | ~k[i])).ToArray()));
                    }
            if (IPAddress.TryParse(hostIp, out var hip)) targets.Add(hip);
            using var u = new UdpClient(0) { EnableBroadcast = true };
            foreach (var t in targets.Distinct())
                foreach (var port in new[] { 9, 7 })
                    try { u.Send(pkt, pkt.Length, new IPEndPoint(t, port)); sent++; } catch { }
        }
        return sent;
    }
}
