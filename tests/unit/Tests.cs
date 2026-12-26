using System.Windows.Forms;
using RemoteNow;

RemoteNow.Program.Loopback = true;   // 가짜 이름만: 켜져 있는 진짜 FarHand 의 창 · 서비스에 신호를 보내지 않게
int bad = 0;
void Ok(bool ok, string what) { if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "FAIL ") + what); }
var dir = Path.Combine(Path.GetTempPath(), "farhand-unit-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir); Config.Dir = dir;

// 지켜보기 판단 (0.5초에 한 장)
byte[] Flat(byte v) => Enumerable.Repeat(v, WatchJudge.Cells).ToArray();
byte[] Bar(int cells) { var b = Flat(200); for (int i = 0; i < cells; i++) b[i % WatchJudge.Cells] = 40; return b; }
(string r, double t) Play(WatchJudge j, IEnumerable<byte[]> f) { double t = 0; foreach (var x in f) { var r = j.Feed(x, t); if (r != null) return (r, t); t += .5; } return (null, t); }
Ok(Play(new(false, 0, "normal"), Enumerable.Repeat(Flat(90), 200)).r == null, "still area never reports a change");
Ok(Play(new(false, 0, "normal"), new[] { Bar(0), Bar(0), Bar(400), Bar(0), Bar(0), Bar(0) }).r == null, "one flash is not a change");
Ok(Play(new(false, 0, "normal"), new[] { Bar(0), Bar(0), Bar(400), Bar(400) }) is ("changed", 1.5), "a lasting change reports");
Ok(Play(new(false, 0, "normal"), Enumerable.Repeat(Bar(0), 3).Concat(Enumerable.Repeat(Bar(6), 9))).r == null && Play(new(false, 0, "small"), Enumerable.Repeat(Bar(0), 3).Concat(Enumerable.Repeat(Bar(6), 9))).r == "changed", "sensitivity");
var slow = Enumerable.Range(0, 60).Select(i => Bar(i * 8)).Concat(Enumerable.Repeat(Bar(480), 60));
Ok(Play(new(true, 5, "normal"), slow) is ("stopped", >= 33 and <= 36), "a slow progress bar counts as moving until it stops");
Ok(Play(new(true, 5, "normal"), Enumerable.Repeat(Flat(9), 60)) is ("stopped", 5), "already still");
{ var j = new WatchJudge(true, 5, "normal"); j.Feed(Flat(9), 0); j.Feed(Flat(9), 4); j.Resume(100); Ok(j.Feed(Flat(9), 101) == null && j.Feed(Flat(9), 105) == "stopped", "a locked PC does not count as still time"); }

// 가려 달라고 표시된 클립보드 (진짜 클립보드는 쓰지 않음)
DataObject With(string f, byte[] v = null) { var d = new DataObject(); d.SetText("x"); if (f != null) d.SetData(f, false, new MemoryStream(v ?? new byte[4])); return d; }
Ok(!Clip.IsHidden(With(null)) && !Clip.IsHidden(null), "plain text is not hidden");
Ok(Clip.IsHidden(With("ExcludeClipboardContentFromMonitorProcessing")) && Clip.IsHidden(With("Clipboard Viewer Ignore")) && Clip.IsHidden(With("CanIncludeInClipboardHistory")), "marked text is hidden");
Ok(!Clip.IsHidden(With("CanIncludeInClipboardHistory", new byte[] { 1, 0, 0, 0 })), "history allowed is not hidden");

// 기기 자료: 옮길 때 더 새 것
var ids = new List<string> { "a", "b" }; var s = new DeviceStore(() => ids);
Ok(s.Set("a", "views", "[1]", 10) == null && s.Set("zz", "views", "[1]", 10) == "device", "only paired devices");
var to = Path.Combine(dir, "to"); Directory.CreateDirectory(to); File.WriteAllText(Path.Combine(to, "device-notes.json"), "{\"a\":{\"views\":{\"v\":\"[2]\",\"at\":20},\"drawer\":{\"v\":\"[]\",\"at\":1}},\"c\":{\"views\":{\"v\":\"[3]\",\"at\":1}}}");
s.Set("a", "gestures", "[7]", 5); DeviceStore.Merge(dir, to); Config.Dir = to; ids.Add("c"); var m = new DeviceStore(() => ids);
Ok(m.Get("a")["views"].V == "[2]" && m.Get("a")["gestures"].V == "[7]" && m.Get("a").ContainsKey("drawer") && m.Get("c")["views"].V == "[3]", "merge keeps the newer");
m.Forget("a"); Ok(m.Get("a").Count == 0 && !File.ReadAllText(Path.Combine(to, "device-notes.json")).Contains("[7]"), "forgetting a device erases its notes");
File.WriteAllText(Path.Combine(to, "device-notes.json"), "{broken"); Ok(new DeviceStore(() => ids).Get("a").Count == 0, "a broken file starts empty");

// 느린 줄: 밀리면 비우고 다음 키프레임부터 (중간이 빠진 채로 보내지 않음)
{
    int drops = 0; var q = new FrameQueue(8, () => drops++); byte[] Fr(byte n) => new[] { n }; string All() { var l = new List<byte>(); using var t = new CancellationTokenSource(50); try { while (true) l.Add(q.Read(t.Token).GetAwaiter().GetResult().FirstOrDefault()); } catch (OperationCanceledException) { } return string.Join(",", l); }
    q.Fill(new() { Fr(1), Fr(2) }); q.Push(Fr(3), false); Ok(All() == "1,2,3" && drops == 0, "a fast line loses nothing");
    for (byte i = 10; i < 30; i++) q.Push(Fr(i), i == 10); Ok(q.Count == 0 && drops == 20 && All() == "", "too far behind: emptied"); q.Push(Fr(31), false); q.Push(Fr(32), true); q.Push(Fr(33), false); Ok(All() == "32,33", "goes on at the next key frame");
    for (byte i = 40; i < 46; i++) q.Push(Fr(i), i == 40); q.Push(Fr(50), true); Ok(All() == "50", "a new key frame replaces what waits"); q.Push(Fr(51), false); q.Reset(); q.Push(Fr(52), false); q.Push(Fr(53), true); Ok(All() == "0,53", "another desktop starts with a key frame");
}
Ok(Input.Vk("-") == 189 && Input.Vk("=") == 187 && Input.Vk("'") == 222 && Input.Vk("a") == 65 && Input.Vk("ㅁ") == 0, "keys with signs");
{ using var ev = ShowSignal.Create(); Ok(ShowSignal.Send() && ev.WaitOne(0), "a second start is heard"); }

Boot.Run(Path.Combine(dir, "boot"), Ok);

Config.Dir = dir; Directory.Delete(dir, true); Console.WriteLine(bad == 0 ? "all passed" : bad + " failed"); return bad;
