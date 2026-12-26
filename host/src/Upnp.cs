// UPnP IGD: 공유기에 포트를 자동으로 열기 (설정 › 원격 접속 › UPnP, 기본 꺼짐)
// SSDP 로 공유기를 찾고 WANIPConnection / WANPPPConnection 의 AddPortMapping · DeletePortMapping · GetExternalIPAddress 를 SOAP 로 부른다.
// 공유기가 UPnP 를 꺼 두었으면 실패한다 (그때는 상태에 이유를 보여 줌).
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RemoteNow;

public static class Upnp
{
    const string Desc = "FarHand";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(6) };
    static (string control, string service, IPAddress local)? _gw;

    /// <summary>지금 상태 (설정 화면에 보여 줌)</summary>
    public static string State = "";
    public static string External = "";

    /// <summary>공유기 찾기 (SSDP M-SEARCH, 3초)</summary>
    static async Task<(string control, string service, IPAddress local)?> Find()
    {
        if (_gw != null) return _gw;
        string[] targets = { "urn:schemas-upnp-org:service:WANIPConnection:2", "urn:schemas-upnp-org:service:WANIPConnection:1", "urn:schemas-upnp-org:service:WANPPPConnection:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:1" };
        using var u = new UdpClient(new IPEndPoint(IPAddress.Any, 0));
        // 멀티캐스트 답은 Windows 방화벽이 막는 일이 많아(보낸 곳과 답한 곳이 다름) 기본 게이트웨이에도 직접 묻는다
        var gws = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up)
            .SelectMany(n => n.GetIPProperties().GatewayAddresses).Select(g => g.Address)
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any)).Distinct().ToList();
        foreach (var st in targets)
        {
            var msg = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {st}\r\n\r\n");
            foreach (var gw in gws) try { await u.SendAsync(msg, msg.Length, new IPEndPoint(gw, 1900)); } catch { }
            await u.SendAsync(msg, msg.Length, new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900));
        }
        var until = DateTime.Now.AddSeconds(3);
        var seen = new HashSet<string>();
        while (DateTime.Now < until)
        {
            var t = u.ReceiveAsync();
            if (await Task.WhenAny(t, Task.Delay(until - DateTime.Now)) != t) break;
            var res = Encoding.ASCII.GetString(t.Result.Buffer);
            var m = Regex.Match(res, @"^LOCATION:\s*(\S+)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            if (!m.Success || !seen.Add(m.Groups[1].Value)) continue;
            try
            {
                var loc = new Uri(m.Groups[1].Value);
                var xml = XDocument.Parse(await Http.GetStringAsync(loc));
                XNamespace ns = xml.Root!.Name.Namespace;
                var svc = xml.Descendants(ns + "service").FirstOrDefault(s => ((string)s.Element(ns + "serviceType") ?? "").Contains("WANIPConnection") || ((string)s.Element(ns + "serviceType") ?? "").Contains("WANPPPConnection"));
                if (svc == null) continue;
                var ctl = new Uri(loc, (string)svc.Element(ns + "controlURL")).ToString();
                // 공유기 쪽으로 나가는 이 PC 의 주소 (매핑할 내부 주소)
                using var s2 = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s2.Connect(loc.Host, loc.Port);
                var local = ((IPEndPoint)s2.LocalEndPoint!).Address;
                return _gw = (ctl, (string)svc.Element(ns + "serviceType"), local);
            }
            catch { }
        }
        return null;
    }

    static async Task<string> Soap((string control, string service, IPAddress local) g, string action, string args)
    {
        var body = $"<?xml version=\"1.0\"?><s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body><u:{action} xmlns:u=\"{g.service}\">{args}</u:{action}></s:Body></s:Envelope>";
        using var req = new HttpRequestMessage(HttpMethod.Post, g.control) { Content = new StringContent(body, Encoding.UTF8, "text/xml") };
        req.Headers.TryAddWithoutValidation("SOAPAction", $"\"{g.service}#{action}\"");
        using var res = await Http.SendAsync(req);
        var text = await res.Content.ReadAsStringAsync();
        if (!res.IsSuccessStatusCode)
        {
            var err = Regex.Match(text, "<errorDescription>([^<]*)</errorDescription>").Groups[1].Value;
            throw new Exception($"{action}: HTTP {(int)res.StatusCode} {err}".Trim());
        }
        return text;
    }

    /// <summary>TCP port 를 공유기 바깥 extPort 로 연다 (1시간 임대, 20분마다 다시). 성공하면 바깥 주소</summary>
    public static async Task<bool> Map(int port, int extPort)
    {
        if (Program.Loopback) { await Task.Delay(1500); State = I18n.T("공유기를 찾지 못했습니다 (공유기에서 UPnP 가 꺼져 있을 수 있음)"); return false; }   // 시험: 진짜 공유기에 묻지 않음
        try
        {
            var g = await Find();
            if (g == null) { State = I18n.T("공유기를 찾지 못했습니다 (공유기에서 UPnP 가 꺼져 있을 수 있음)"); return false; }
            string args(int lease) => $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{extPort}</NewExternalPort><NewProtocol>TCP</NewProtocol><NewInternalPort>{port}</NewInternalPort><NewInternalClient>{g.Value.local}</NewInternalClient><NewEnabled>1</NewEnabled><NewPortMappingDescription>{Desc}</NewPortMappingDescription><NewLeaseDuration>{lease}</NewLeaseDuration>";
            try { await Soap(g.Value, "AddPortMapping", args(3600)); }
            catch { await Soap(g.Value, "AddPortMapping", args(0)); }   // 임대 시간을 받지 않는 공유기
            try { External = Regex.Match(await Soap(g.Value, "GetExternalIPAddress", ""), "<NewExternalIPAddress>([^<]*)<").Groups[1].Value; } catch { External = ""; }
            bool cgnat = IPAddress.TryParse(External, out var ip) && Auth.IsLocal(ip);
            State = cgnat ? string.Format(I18n.T("공유기 포트는 열었지만 바깥 주소 {0} 가 사설 IP 입니다 (통신사 CGNAT · 공유기 두 대). 인터넷에서는 닿지 않습니다."), External)
                          : string.Format(I18n.T("열림: {0}:{1} → 이 PC {2}:{3}"), External.Length > 0 ? External : "?", extPort, g.Value.local, port);
            Log.Write("UPnP: " + State);
            return true;
        }
        catch (Exception ex) { _gw = null; State = I18n.T("포트를 열지 못했습니다: ") + ex.Message; Log.Write("UPnP 실패: " + ex.Message); return false; }
    }

    /// <summary>읽기만: 공유기 찾기 · 바깥 주소 (포트는 열지 않음). --upnp-check</summary>
    public static async Task<string> Check()
    {
        var g = await Find();
        if (g == null) return "no gateway";
        string ext = "";
        try { ext = Regex.Match(await Soap(g.Value, "GetExternalIPAddress", ""), "<NewExternalIPAddress>([^<]*)<").Groups[1].Value; } catch (Exception ex) { ext = "? " + ex.Message; }
        bool priv = IPAddress.TryParse(ext, out var ip) && Auth.IsLocal(ip);
        return $"gateway {g.Value.control} · service {g.Value.service} · local {g.Value.local} · external {ext}{(priv ? " (private: CGNAT/double NAT)" : "")}";
    }

    /// <summary>연 포트를 닫는다 (끌 때 · 앱이 끝날 때 · 제거할 때)</summary>
    public static async Task Unmap(int extPort)
    {
        if (Program.Loopback) { await Task.Delay(3000); State = ""; return; }
        try
        {
            var g = await Find();
            if (g != null) await Soap(g.Value, "DeletePortMapping", $"<NewRemoteHost></NewRemoteHost><NewExternalPort>{extPort}</NewExternalPort><NewProtocol>TCP</NewProtocol>");
            Log.Write("UPnP: 닫음 " + extPort);
        }
        catch (Exception ex) { Log.Write("UPnP 닫기 실패: " + ex.Message); }
        State = ""; External = "";
    }
}
