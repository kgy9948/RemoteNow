using System.Text.Json;
using RemoteNow;

/// <summary>설정 저장 · 실행 방식 바꾸기: 서비스 · 작업 스케줄러는 가짜 (이 PC 에 아무것도 등록하지 않음)</summary>
static class Boot
{
    sealed class Fake : ServiceSetup.Ops
    {
        public bool Svc, Task, SvcRun, TaskRun, CopyOk = true, MakeOk = true, StartOk = true; public List<string> Log = new();
        public override bool HasService => Svc; public override bool HasTask => Task;
        public override void StopService() { SvcRun = false; Log.Add("stop"); } public override void StopTask() { TaskRun = false; Log.Add("stop"); }
        public override bool CopyExe() { Log.Add("copy"); return CopyOk; }
        public override bool MakeTask() { if (MakeOk) Task = true; return MakeOk; } public override bool MakeService() { if (MakeOk) Svc = true; return MakeOk; }
        public override bool StartTask() => TaskRun = Task && (StartOk || Log.Contains("again")); public override bool StartService() => SvcRun = Svc && (StartOk || Log.Contains("again"));
        public override void DeleteTask() { Task = TaskRun = false; } public override void DeleteService() { Svc = SvcRun = false; }
    }

    public static void Run(string tmp, Action<bool, string> Ok)
    {
        string D(string n) { var d = Path.Combine(tmp, n); Directory.CreateDirectory(d); return d; }
        string F(string d) => Path.Combine(d, "config.json");

        // ── 창과 서버가 같은 파일을 따로 읽어 저장해도 서로의 값을 지우지 않음 ──
        Config.Dir = D("ui"); var core = Config.Load(); core.Port = 5000; core.Save(); core = Config.Load();
        var ui = Config.Load(); ui.Language = "en"; ui.SetupVersion = 2; ui.RunMode = "boottask"; ui.InstallPath = @"X:\app\FarHand.exe"; ui.HostTokens["AA"] = "t"; ui.Relaunch = false; ui.Save();
        core.HostName = "PC-2"; core.Save(); var c = Config.Load();
        Ok(c is { Language: "en", SetupVersion: 2, RunMode: "boottask", Relaunch: false, HostName: "PC-2", Port: 5000 } && c.InstallPath.Length > 0 && c.HostTokens.Count == 1, "changing one setting keeps the others");
        Ok(core.Language == "en" && core.RunMode == "boottask", "the other side sees the new values");
        var a = Config.Load(); var b = Config.Load(); lock (a.Devices) a.Devices.Add(new() { Id = "1", Name = "one", TokenHash = "h1" }); a.Save(); lock (b.Devices) b.Devices.Add(new() { Id = "2", Name = "two", TokenHash = "h2" }); b.Save();
        Ok(Config.Load().Devices.Count == 2 && b.Devices.Count == 2, "devices added on both sides"); a = Config.Load(); a.Devices.RemoveAll(d => d.Id == "1"); a.Save(); b.HostName = "PC-3"; b.Save();
        Ok(Config.Load().Devices.Single().Id == "2" && b.Devices.Single().Id == "2", "a removed device does not come back");
        File.WriteAllText(F(Config.Dir), File.ReadAllText(F(Config.Dir)).Replace("\"port\"", "\"fromTheFuture\": 7, \"port\"")); c = Config.Load(); c.Fps = 30; c.Save(); Ok(File.ReadAllText(F(Config.Dir)).Contains("fromTheFuture"), "unknown values stay");

        // ── 깨진 파일 ──
        var text = File.ReadAllText(F(Config.Dir)); File.WriteAllText(F(Config.Dir), text[..(text.Length / 2)]); c = Config.Load();
        Ok(c.Devices.Count == 1 && c.Port == 5000 && File.Exists(F(Config.Dir) + ".broken"), "a cut-off file is restored from the copy"); c.Save(); Ok(Config.Load().Devices.Count == 1, "and is whole again");
        File.WriteAllText(F(Config.Dir), new string('\0', 400)); Ok(Config.Load().Devices.Count == 1, "a file of zeros (power cut) too");
        File.WriteAllText(F(Config.Dir), "{\"port\":1234,\"devices\":null,\"labs\":null}"); c = Config.Load(); Ok(c.Port == 1234 && c.Devices.Count == 0 && !c.Lab("x"), "old file with empty lists");
        { int bad = 0; var stop = false; var m = Config.Load(); for (int i = 0; i < 200; i++) m.Devices.Add(new() { Id = "d" + i, TokenHash = "h" }); m.Save(); var t = Task.Run(() => { var n = 0; while (!stop) { lock (m.Devices) m.Devices.Add(new() { Id = "n" + n++ }); Thread.Sleep(1); } }); var t2 = Task.Run(() => { while (!stop) if (Config.Load().Fresh) bad++; }); for (int i = 0; i < 60; i++) try { m.Fps = i; m.Save(); } catch { bad++; } stop = true; Task.WaitAll(t, t2); Ok(bad == 0, "saving while devices change and others read"); }

        // ── 서비스 업데이트: 서비스 쪽 값이 진짜 ──
        string mine = D("user"), dir = D("svc"); var old = DateTime.Now.AddDays(-9);
        var user = new Config { RunMode = "boottask", Language = "en", P2p = false, P2pCode = "old", NoPin = true, HostName = "OLD", MaxWidth = 1280, HostTokens = { ["AA"] = "t" }, Devices = { new() { Id = "gone", TokenHash = "g", Paired = old }, new() { Id = "phone", TokenHash = "p", Paired = old } } }; user.SaveTo(mine);
        var svc = new Config { RunMode = "boottask", P2p = true, P2pCode = "new", NoPin = false, HostName = "NEW", MaxWidth = 3840, Port = 48301, FfmpegPath = "x", Devices = { new() { Id = "phone", TokenHash = "p", Paired = old }, new() { Id = "tab", TokenHash = "t", Paired = old } } }; svc.SaveTo(dir);
        var r = ServiceSetup.Handover(Config.LoadFrom(mine), mine, dir, true, true, "guarded"); var s2 = Config.LoadFrom(dir); var u2 = Config.LoadFrom(mine);
        foreach (var (x, n) in new[] { (s2, "service side"), (u2, "app side") }) Ok(x is { P2p: true, P2pCode: "new", NoPin: false, HostName: "NEW", MaxWidth: 3840, Port: 48301 } && string.Join(",", x.Devices.Select(d => d.Id)) == "phone,tab", "update keeps P2P code, no-PIN off, removed device gone: " + n);
        Ok(s2.FfmpegPath == "guarded" && u2.FfmpegPath != "guarded" && u2.Language == "en" && u2.HostTokens.Count == 1 && s2.HostTokens.Count == 0 && s2.InstallPath == Environment.ProcessPath, "own settings stay on their side");
        u2.Devices.Add(new() { Id = "late", TokenHash = "l", Paired = DateTime.Now.AddMinutes(1) }); u2.SaveTo(mine); ServiceSetup.Handover(Config.LoadFrom(mine), mine, dir, true, false, ""); Ok(Config.LoadFrom(dir).Devices.Any(d => d.Id == "late"), "a device paired with the app while the service was off is kept");
        File.WriteAllText(F(dir), "{broken"); File.Delete(F(dir) + ".bak"); ServiceSetup.Handover(Config.LoadFrom(mine), mine, dir, true, true, ""); Ok(Config.LoadFrom(dir).Devices.Count == 3, "a broken service file does not empty the list");
        s2 = Config.LoadFrom(dir); s2.NoPin = false; s2.P2pCode = "newer"; s2.Devices.RemoveAll(d => d.Id == "tab"); s2.SaveTo(dir); u2 = Config.LoadFrom(mine); u2.RunMode = "boottask"; u2.Language = "ko"; u2.SaveTo(mine); ServiceSetup.TakeBack(dir, mine); u2 = Config.LoadFrom(mine);
        Ok(u2 is { RunMode: "admin", P2pCode: "newer", Language: "ko" } && u2.Devices.All(d => d.Id != "tab") && u2.HostTokens.Count == 1, "turning it off brings the settings back");
        u2.Devices.Clear(); u2.NoPin = false; u2.RunMode = "normal"; u2.SaveTo(mine); ServiceSetup.Handover(Config.LoadFrom(mine), mine, dir, false, true, ""); Ok(Config.LoadFrom(dir).Devices.Count == 0, "a left-over service file from long ago is not used");

        // ── 등록 순서 ──
        foreach (var task in new[] { true, false }) foreach (var before in new[] { "none", "service", "task" }) foreach (var fail in new[] { "", "copy", "make", "start", "settings" })
        {
            var f = new Fake { Svc = before == "service", SvcRun = before == "service", Task = before == "task", TaskRun = before == "task", CopyOk = fail != "copy", MakeOk = fail != "make", StartOk = fail != "start" };
            var o = f; bool ok = ServiceSetup.Swap(new Retry(f), task, () => { if (fail == "settings") throw new IOException("x"); });
            if (fail == "") Ok(ok && (task ? f.TaskRun && !f.Svc : f.SvcRun && !f.Task), $"register {(task ? "task" : "service")} after {before}");
            else Ok(!ok && (before == "none" || f.SvcRun || f.TaskRun) && !(f.SvcRun && f.TaskRun), $"failing at {fail} ({(task ? "task" : "service")} after {before}) leaves the old one running");
        }

        // ── 앱이 지워졌는지 · 어떤 방식인지 ──
        var app = D("app"); File.WriteAllText(Path.Combine(app, "FarHand.exe"), ""); char free = Enumerable.Range('D', 23).Select(x => (char)x).First(x => !Directory.Exists(x + @":\"));
        Ok(!BootParts.AppRemoved(Path.Combine(app, "RemoteNow.exe")) && !BootParts.AppRemoved("") && !BootParts.AppRemoved($@"{free}:\apps\FarHand.exe"), "renamed app or a drive that is not there yet is not a removed app"); File.Delete(Path.Combine(app, "FarHand.exe")); Ok(BootParts.AppRemoved(Path.Combine(app, "RemoteNow.exe")), "a removed app is noticed");
        Ok(BootParts.Kind(new Config { RunMode = "boottask" }, false, false, false) == "boottask" && BootParts.Kind(new Config(), false, false, true) == "boottask" && BootParts.Kind(new Config(), true, false, true) == "service" && BootParts.Kind(new Config { RunMode = "admin" }, false, false, false) == null, "the boot task is known without administrator rights");

        // ── 앱 안의 업데이트: 설치된 자리 그대로 · 받은 파일 확인 · 멈춘 줄 ──
        var inst = D("my apps"); var me = Path.Combine(inst, "FarHand.exe"); File.WriteAllText(Path.Combine(inst, "uninstall.dat"), "name=FarHand\r\nscope=all\r\ntag=\r\n");
        Ok(NamuLabs.UpdateCore.InstallArgs(me, true) == $"/S /allusers \"/D={inst}\" /run", "all users, own folder: updated in place"); File.WriteAllText(Path.Combine(inst, "uninstall.dat"), "scope=me\n"); Ok(NamuLabs.UpdateCore.InstallArgs(me, false) == $"/S /me \"/D={inst}\"", "only me, not opened again");
        Ok(!BootParts.AppRemoved(me), "an update that broke off is not a removed app"); File.Delete(Path.Combine(inst, "uninstall.dat")); Ok(BootParts.AppRemoved(me) && NamuLabs.UpdateCore.InstallArgs(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "FarHand", "FarHand.exe"), true).Contains("/allusers"), "without the note: by the folder");
        {
            var data = new byte[300_000]; new Random(1).NextBytes(data); string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).ToLowerInvariant(), what = "good"; using var web = new System.Net.HttpListener(); web.Prefixes.Add("http://127.0.0.1:48937/"); web.Start();
            var serve = Task.Run(async () => { try { while (true) { var x = await web.GetContextAsync(); _ = Task.Run(async () => { try { var b = (byte[])data.Clone(); if (what == "changed") b[1000] ^= 1; x.Response.ContentLength64 = b.Length; await x.Response.OutputStream.WriteAsync(b.AsMemory(0, what == "stall" ? 1000 : b.Length)); await x.Response.OutputStream.FlushAsync(); if (what == "stall") await Task.Delay(9000); x.Response.Close(); } catch { } }); } } catch { } });
            var info = new NamuLabs.UpdateInfo { App = "FarHand", Version = "1.0.0", English = true }; string name = "test-" + Guid.NewGuid().ToString("N") + "-Setup.exe"; var rel = new NamuLabs.UpdateRelease { Ver = new(9, 9, 9), FileName = name, FileUrl = "http://127.0.0.1:48937/x", Size = data.Length, Sha = sha };
            string Get() { try { return NamuLabs.UpdateCore.Download(info, rel, null, default).GetAwaiter().GetResult(); } catch (Exception ex) { return "! " + ex.Message; } }
            var file = Get(); Ok(File.Exists(file), "download with the right check value"); var changed = File.ReadAllBytes(file); changed[7] ^= 1; File.WriteAllBytes(file, changed); Ok(Get() == file && NamuLabs.UpdateCore.Wrong(info, rel, file) == null, "a changed file kept from before is fetched again");
            File.Delete(file); what = "changed"; Ok(Get().Contains("not the one") && !File.Exists(file) && !File.Exists(file + ".part"), "a changed file is not kept and not run"); what = "stall"; NamuLabs.UpdateCore.StallSeconds = 2; var t0 = DateTime.Now; Ok(Get().Contains("Nothing arrived") && (DateTime.Now - t0).TotalSeconds < 5, "a stalled download ends"); web.Stop(); try { File.Delete(file + ".part"); } catch { }
            string End(int code) { try { return NamuLabs.UpdateCore.Finish(info, System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe", "/c exit " + code) { CreateNoWindow = true })).GetAwaiter().GetResult(); } catch (OperationCanceledException) { return "refused"; } }
            Ok(End(0) == null && End(1223) == "refused" && End(112).Contains("space") && End(3).Contains("3"), "a refused or stopped installer: the app stays and says why");
            Ok(NamuLabs.UpdateCore.Digest("sha256:" + sha.ToUpperInvariant()) == sha && NamuLabs.UpdateCore.Digest("md5:1") == null, "check value of a release");
        }

        // ── 서비스가 쓰는 파일 ──
        string bin = D(@"sd\bin"), src = D("ff"); File.WriteAllText(Path.Combine(src, "ffmpeg.exe"), "one"); File.WriteAllText(Path.Combine(src, "a.dll"), "lib"); var g = ServiceSetup.GuardFfmpeg(Path.Combine(src, "ffmpeg.exe"), bin);
        Ok(g.StartsWith(bin) && File.Exists(Path.Combine(Path.GetDirectoryName(g), "a.dll")) && ServiceSetup.GuardFfmpeg(Path.Combine(src, "ffmpeg.exe"), bin) == g && Streamer.Guarded(g, Path.GetDirectoryName(bin)) == g, "FFmpeg is copied once to the protected folder");
        Ok(Streamer.Guarded(Path.Combine(src, "ffmpeg.exe"), Path.GetDirectoryName(bin)) == null && Streamer.Guarded(bin + @"\..\..\ff\ffmpeg.exe", Path.GetDirectoryName(bin)) == null && Streamer.Guarded("", bin) == null, "the service refuses FFmpeg from a user folder");
        File.WriteAllText(Path.Combine(src, "ffmpeg.exe"), "two"); Ok(ServiceSetup.GuardFfmpeg(Path.Combine(src, "ffmpeg.exe"), bin) != g && ServiceSetup.GuardFfmpeg(null, bin).Length > 0 && ServiceSetup.GuardFfmpeg(null, D("empty")) == "", "a new FFmpeg gets its own folder");
        string x1 = Path.Combine(bin, "new.exe"), x2 = Path.Combine(bin, "RemoteNow.exe"); File.WriteAllText(x1, "new"); File.WriteAllText(x2, "old");
        using (new FileStream(x2, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete)) Ok(ServiceSetup.ReplaceFile(x1, x2, 2) && File.ReadAllText(x2) == "new", "a program file in use is moved aside");
        File.WriteAllText(x2, "old"); using (new FileStream(x2, FileMode.Open, FileAccess.Read, FileShare.Read)) Ok(!ServiceSetup.ReplaceFile(x1, x2, 2), "a file that cannot be replaced is reported"); Ok(File.ReadAllText(x2) == "old", "and stays");

        // ── 서비스가 꺼지면 창이 대신 받을 때 ──
        var st = JsonSerializer.Deserialize<Status>(JsonSerializer.Serialize(new Status { Name = "N", Port = 7, NoPin = false, P2p = true, P2pCode = "z", Devices = { new() { Id = "phone", Name = "P", Hash = "p" } } })); var w = new Config { NoPin = true, Devices = { new() { Id = "gone", TokenHash = "g" } } }; PipeCore.Apply(w, st);
        Ok(w is { NoPin: false, P2pCode: "z", Port: 7 } && w.Devices.Single() is { Id: "phone", TokenHash: "p" }, "the app knows the same devices as the service");
    }
    /// <summary>되돌릴 때의 '켜기' 는 되는 것으로 (실패한 것은 새로 만든 쪽)</summary>
    sealed class Retry : ServiceSetup.Ops
    {
        readonly Fake f; bool failed; public Retry(Fake x) { f = x; }
        public override bool HasService => f.Svc; public override bool HasTask => f.Task;
        public override void StopService() => f.StopService(); public override void StopTask() => f.StopTask(); public override bool CopyExe() => f.CopyExe();
        public override bool MakeTask() => f.MakeTask(); public override bool MakeService() => f.MakeService(); public override void DeleteTask() => f.DeleteTask(); public override void DeleteService() => f.DeleteService();
        bool Go(Func<bool> s) { var r = s(); if (!r && !failed) { failed = true; f.Log.Add("again"); } return r; }
        public override bool StartTask() => Go(f.StartTask); public override bool StartService() => Go(f.StartService);
    }
}
