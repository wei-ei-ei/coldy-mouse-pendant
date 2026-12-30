using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class SettingsForm
{
    ReleaseInfo available;
    CancellationTokenSource download;
    string staging;
    bool installing;

    void UpdateStatus(string text, string action)
    {
        hints.SetToolTip(updateButton, "Coldy v" + Program.AppVersion + "  " + text);
        updateButton.Text = action;
        updateButton.Enabled = true;
        RefreshUpdateButton();
    }

    void OnConsole(Action action)
    {
        try { BeginInvoke((MethodInvoker)delegate { if (!exitRequested && !IsDisposed) action(); }); }
        catch (InvalidOperationException) { }
    }

    void ClickUpdate()
    {
        if (exitRequested || installing) return;
        if (download != null)
        {
            updateButton.Enabled = false;
            updateButton.Text = "取消中…";
            PositionUpdateButton();
            download.Cancel();
            return;
        }
        if (staging != null)
        {
            if (MessageBox.Show(this, "安装 " + available.Tag + " 并重新启动 Coldy？\r\n会保留你的挂件设置。",
                "Coldy 更新", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) != DialogResult.OK) return;
            try
            {
                SaveSettings();
                UpdateClient.StartInstaller(staging, available.Package);
                installing = true;
                RequestExit();
            }
            catch (Exception ex)
            {
                if (!installing)
                {
                    UpdateClient.Clean(staging);
                    staging = null;
                    UpdateStatus("未能安装", "重新下载");
                    MessageBox.Show(this, ex.Message, "无法启动安装程序");
                }
            }
            return;
        }
        if (available != null)
        {
            if (available.Package == null)
            {
                try { Process.Start(UpdateClient.Releases); }
                catch { MessageBox.Show(this, UpdateClient.Releases, "发布页"); }
                available = null;
                UpdateStatus("", "重新检查");
                return;
            }
            var a = available.Package;
            string prompt = "v" + Program.AppVersion + "  →  " + available.Tag + "     " +
                (a.size / 1048576.0).ToString("0.0") + " MB\r\n\r\n" + available.Notes +
                "\r\n\r\n现在下载吗？校验完成后可选择何时重启安装。";
            if (MessageBox.Show(this, prompt, "发现新版本", MessageBoxButtons.YesNo,
                MessageBoxIcon.Information) == DialogResult.Yes) BeginDownload(a);
            return;
        }
        UpdateStatus("正在检查…", "检查中…");
        updateButton.Enabled = false;
        ThreadPool.QueueUserWorkItem(delegate
        {
            try
            {
                var result = UpdateClient.Check();
                OnConsole(delegate {
                    available = result;
                    if (result == null) UpdateStatus("已是最新 · " + DateTime.Now.ToString("HH:mm"), "已是最新");
                    else if (result.Package == null) UpdateStatus(result.Tag + " 缺少可校验包", "发布页");
                    else UpdateStatus("发现 " + result.Tag, "查看更新");
                });
            }
            catch (Exception ex)
            {
                OnConsole(delegate {
                    UpdateStatus(ex is WebException ? "无法连接 GitHub" : "版本信息异常", "重试");
                    hints.SetToolTip(updateButton, ex.Message);
                });
            }
        });
    }

    void BeginDownload(ReleaseAsset asset)
    {
        string root = Path.Combine(Application.StartupPath, ".coldy-" + Guid.NewGuid().ToString("N"));
        download = new CancellationTokenSource();
        var token = download.Token;
        UpdateStatus("下载中 0%", "取消下载");
        ThreadPool.QueueUserWorkItem(delegate
        {
            string error = null;
            try
            {
                UpdateClient.Prepare(root, asset, token, delegate(int n) {
                    OnConsole(delegate {
                        if (!token.IsCancellationRequested)
                            UpdateStatus("点击取消下载", n < 100 ? "取消 " + n + "%" : "校验中…");
                    });
                });
            }
            catch (Exception ex) { error = ex.Message; }
            OnConsole(delegate {
                download.Dispose();
                download = null;
                if (error != null || token.IsCancellationRequested)
                {
                    UpdateClient.Clean(root);
                    UpdateStatus(token.IsCancellationRequested ? "已取消" : "下载或校验失败", "重新下载");
                    if (!token.IsCancellationRequested) MessageBox.Show(this, error, "更新未完成");
                }
                else
                {
                    staging = root;
                    UpdateStatus("校验通过 · " + available.Tag, "重启安装");
                }
            });
            if (token.IsCancellationRequested) UpdateClient.Clean(root);
        });
    }

    void StopUpdate()
    {
        if (download != null) download.Cancel();
        if (staging != null && !installing) UpdateClient.Clean(staging);
    }
}

class ReleaseAsset
{
    public string browser_download_url { get; set; }
    public string digest { get; set; }
    public long size { get; set; }
}
class ReleaseInfo
{
    public string Tag;
    public string Notes;
    public ReleaseAsset Package;
}
static class UpdateClient
{
    const string Repo = "wei-ei-ei/coldy-mouse-pendant";
    public const string Releases = "https://github.com/" + Repo + "/releases";
    const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
    const long MaxSize = 256L * 1024 * 1024;

    public class Release
    {
        public string tag_name { get; set; }
        public string body { get; set; }
        public bool? draft { get; set; }
        public bool? prerelease { get; set; }
        public ReleaseAsset[] assets { get; set; }
    }

    public static ReleaseInfo Parse(string json)
    {
        var r = new JavaScriptSerializer().Deserialize<Release>(json);
        if (r == null || r.draft != false || r.prerelease != false || r.tag_name == null ||
            !Regex.IsMatch(r.tag_name, @"\A[vV]?[0-9]+\.[0-9]+\.[0-9]+\z"))
            throw new InvalidDataException("没有有效的正式版本号");
        string version = r.tag_name.TrimStart('v','V');
        if (new Version(version) <= new Version(Program.AppVersion)) return null;
        var info = new ReleaseInfo { Tag = r.tag_name };
        var notes = new List<string>();
        foreach (var line in (r.body ?? "").Split('\n'))
        {
            string text = line.Trim(' ', '\r', '#', '*', '-', '\t');
            if (text.Length > 0) notes.Add("• " + (text.Length > 65 ? text.Substring(0, 64) + "…" : text));
            if (notes.Count == 3) break;
        }
        info.Notes = notes.Count == 0 ? "此版本未提供更新说明。" : String.Join("\r\n", notes);
        string expected = Releases + "/download/" + r.tag_name + "/Coldy-" + version + "-win.zip";
        foreach (var asset in r.assets ?? new ReleaseAsset[0])
            if (asset != null && asset.browser_download_url == expected && asset.size > 0 && asset.size <= MaxSize &&
                Regex.IsMatch(asset.digest ?? "", @"\Asha256:[a-fA-F0-9]{64}\z")) info.Package = asset;
        return info;
    }

    static HttpWebRequest Request(string url)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.UserAgent = "Coldy/" + Program.AppVersion;
        req.Timeout = req.ReadWriteTimeout = 20000;
        return req;
    }

    public static ReleaseInfo Check()
    {
        try
        {
            using (var response = Request(Latest).GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                return Parse(reader.ReadToEnd());
        }
        catch (WebException ex)
        {
            // Fallback when api.github.com returns HTTP 403 (unauthenticated 60 req/hr IP limit):
            // github.com/.../releases/latest redirects to .../releases/tag/vX.Y.Z without API rate limits.
            var resp = ex.Response as HttpWebResponse;
            if (resp == null || resp.StatusCode != HttpStatusCode.Forbidden) throw;
            return CheckViaWebRedirect();
        }
    }

    static ReleaseInfo CheckViaWebRedirect()
    {
        var req = Request(Releases + "/latest");
        req.AllowAutoRedirect = false;
        using (var resp = (HttpWebResponse)req.GetResponse())
        {
            string loc = resp.Headers["Location"] ?? "";
            var m = Regex.Match(loc, @"/releases/tag/([vV]?[0-9]+\.[0-9]+\.[0-9]+)\z");
            if (!m.Success) return null;
            string tag = m.Groups[1].Value;
            string version = tag.TrimStart('v', 'V');
            if (new Version(version) <= new Version(Program.AppVersion)) return null;
            return new ReleaseInfo { Tag = tag, Notes = "发现新版本，点击确定前往 GitHub 发布页下载。" };
        }
    }

    public static void Prepare(string root, ReleaseAsset asset, CancellationToken token, Action<int> progress)
    {
        Directory.CreateDirectory(root);
        string zip = Path.Combine(root, "package.zip");
        var request = Request(asset.browser_download_url);
        using (token.Register(request.Abort))
        using (var response = request.GetResponse())
        using (var stream = response.GetResponseStream())
        using (var file = new FileStream(zip, FileMode.CreateNew, FileAccess.Write))
        {
            byte[] buffer = new byte[65536];
            int n, last = 0;
            while ((n = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                token.ThrowIfCancellationRequested();
                if (file.Length + n > asset.size) throw new InvalidDataException("下载大小不符");
                file.Write(buffer, 0, n);
                int pct = (int)(file.Length * 100 / asset.size);
                if (pct != last) { progress(pct); last = pct; }
            }
        }
        Verify(zip, asset);
        token.ThrowIfCancellationRequested();
        // Keep only the verified archive while waiting for the user's install decision.
    }

    public static void Verify(string path, ReleaseAsset asset)
    {
        using (var file = File.OpenRead(path))
        using (var sha = SHA256.Create())
        {
            string hash = "sha256:" + BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
            if (file.Length != asset.size || !String.Equals(hash, asset.digest, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("文件大小或 SHA-256 校验失败，已停止更新。");
        }
    }

    static readonly string[] Required = { "Coldy.exe", "Coldy.exe.config", "assets/coldy.png", "assets/coldy-logo.png",
        "assets/coldy-form2.gif", "assets/coldy-form3-normal.png", "assets/coldy-form4-sheet.png",
        "assets/coldy-form5-sheet.png", "assets/cursors/pixel/Normal.ani" };

    public static void Extract(string zip, string folder, CancellationToken token)
    {
        Directory.CreateDirectory(folder);
        using (var archive = ZipFile.OpenRead(zip))
        {
            string prefix = null;
            foreach (var entry in archive.Entries)
            {
                string name = entry.FullName.Replace('\\','/');
                if (!Regex.IsMatch(name, @"\A(?:[a-zA-Z0-9_.-]+/)?Coldy\.exe\z")) continue;
                if (prefix != null) throw new InvalidDataException("程序入口重复");
                prefix = name.Substring(0, name.Length - "Coldy.exe".Length);
            }
            if (prefix == null) throw new InvalidDataException("安装包缺少 Coldy.exe");
            long total = 0;
            foreach (var entry in archive.Entries)
            {
                token.ThrowIfCancellationRequested();
                string name = entry.FullName.Replace('\\','/');
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                name = name.Substring(prefix.Length);
                if (name != "Coldy.exe" && name != "Coldy.exe.config" && !name.StartsWith("assets/", StringComparison.Ordinal)) continue;
                if (name.EndsWith("/")) continue;
                foreach (var piece in name.Split('/'))
                    if (piece.Length == 0 || piece.EndsWith(".") || piece.EndsWith(" ") ||
                        piece.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                        throw new InvalidDataException("无效的资源路径");
                if (entry.Length > MaxSize - total) throw new InvalidDataException("安装包过大");
                total += entry.Length;
                string target = Path.Combine(folder, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                entry.ExtractToFile(target);
            }
        }
        foreach (string name in Required)
            if (!File.Exists(Path.Combine(folder, name)) || new FileInfo(Path.Combine(folder, name)).Length == 0)
                throw new InvalidDataException("安装包缺少 " + name);
        System.Reflection.AssemblyName.GetAssemblyName(Path.Combine(folder, "Coldy.exe"));
    }

    public static void Clean(string root)
    {
        try
        {
            if (Regex.IsMatch(Path.GetFileName(root), @"\A\.coldy-[a-f0-9]{32}\z") &&
                String.Equals(Path.GetDirectoryName(root), Application.StartupPath, StringComparison.OrdinalIgnoreCase))
                Directory.Delete(root, true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void StartInstaller(string root, ReleaseAsset asset)
    {
        if (!String.Equals(Path.GetFileName(Application.ExecutablePath), "Coldy.exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("请使用原文件名 Coldy.exe 进行更新。");
        string helper = Path.Combine(root, "Installer.exe");
        File.Copy(Application.ExecutablePath, helper, true);
        using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\Coldy.Install" + Path.GetFileName(root)))
        {
            string args = "--install " + Process.GetCurrentProcess().Id + " " + asset.size + " " + asset.digest;
            using (var task = Process.Start(new ProcessStartInfo(helper, args) { UseShellExecute = false }))
            {
                for (int i = 0; i < 150; ++i)
                {
                    if (ready.WaitOne(100)) return;
                    if (task.HasExited) break;
                }
                string error = Path.Combine(root, "error.txt");
                throw new IOException(File.Exists(error) ? File.ReadAllText(error) : "安装程序未就绪，当前版本将继续运行。");
            }
        }
    }

    // Only the running application can hand its local helper a live parent PID.
    public static bool RunInstaller(string[] args)
    {
        if (args.Length != 4 || args[0] != "--install") return false;
        string root = Application.StartupPath;
        string dest = Path.GetDirectoryName(root);
        string exe = Path.Combine(dest, "Coldy.exe");
        if (!Regex.IsMatch(Path.GetFileName(root), @"\A\.coldy-[a-f0-9]{32}\z")) return true;
        bool exited = false;
        try
        {
            using (var parent = Process.GetProcessById(Int32.Parse(args[1])))
            {
                if (!String.Equals(parent.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return true;
                string zip = Path.Combine(root, "package.zip");
                using (var locked = File.OpenRead(zip))
                {
                    Verify(zip, new ReleaseAsset { size = Int64.Parse(args[2]), digest = args[3] });
                    Extract(zip, Path.Combine(root, "new"), CancellationToken.None);
                }
                using (var ready = EventWaitHandle.OpenExisting(@"Local\Coldy.Install" + Path.GetFileName(root))) ready.Set();
                if (!parent.WaitForExit(30000)) throw new TimeoutException("等待 Coldy 退出超时");
                exited = true;
            }
            Install(root, dest, delegate { StartAndWait(exe, root); });
        }
        catch (Exception ex)
        {
            if (!exited)
            {
                File.WriteAllText(Path.Combine(root, "error.txt"), ex.Message);
                return true;
            }
            MessageBox.Show(ex.Message + "\r\n备份目录：" + root, "更新未完成");
            if (File.Exists(exe)) Process.Start(exe);
        }
        return true;
    }

    public static void Install(string root, string dest, Action launch)
    {
        string src = Path.Combine(root, "new"), backup = Path.Combine(root, "backup");
        var changed = new List<string>();
        string ini = Path.Combine(dest, "coldy.ini");
        byte[] settings = File.Exists(ini) ? File.ReadAllBytes(ini) : null;
        try
        {
            foreach (string name in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                string rel = name.Substring(src.Length + 1);
                if (rel != "Coldy.exe" && rel != "Coldy.exe.config" && !rel.StartsWith(@"assets\", StringComparison.Ordinal))
                    throw new InvalidDataException("安装包包含非程序文件");
                string target = Path.Combine(dest, rel), copy = Path.Combine(backup, rel);
                if (File.Exists(target))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(copy));
                    File.Copy(target, copy);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                // Staging is on the same volume. A failed move leaves the original intact.
                if (File.Exists(target)) File.Replace(name, target, null);
                else File.Move(name, target);
                changed.Add(rel);
            }
            launch();
        }
        catch
        {
            changed.Reverse();
            foreach (string rel in changed)
            {
                string target = Path.Combine(dest, rel), copy = Path.Combine(backup, rel);
                if (File.Exists(copy)) File.Copy(copy, target, true);
                else File.Delete(target);
            }
            if (settings != null) File.WriteAllBytes(ini, settings);
            throw;
        }
    }

    static void StartAndWait(string exe, string root)
    {
        string id = Path.GetFileName(root);
        using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, @"Local\Coldy.Ready" + id))
        using (var child = Process.Start(new ProcessStartInfo(exe, "--updated " + id) { UseShellExecute = false }))
        {
            for (int i = 0; i < 120 && !child.HasExited; ++i)
                if (ready.WaitOne(250)) return;
            if (!child.HasExited) { child.Kill(); child.WaitForExit(); }
            throw new InvalidOperationException("新版未能启动，已恢复之前的版本。");
        }
    }

    public static void SignalReady()
    {
        string[] args = Environment.GetCommandLineArgs();
        if (args.Length != 3 || args[1] != "--updated" || !Regex.IsMatch(args[2], @"\A\.coldy-[a-f0-9]{32}\z")) return;
        try { using (var signal = EventWaitHandle.OpenExisting(@"Local\Coldy.Ready" + args[2])) signal.Set(); }
        catch (WaitHandleCannotBeOpenedException) { return; }
        ThreadPool.QueueUserWorkItem(delegate {
            string root = Path.Combine(Application.StartupPath, args[2]);
            for (int i = 0; i < 10 && Directory.Exists(root); ++i) { Thread.Sleep(1000); Clean(root); }
        });
    }
}
