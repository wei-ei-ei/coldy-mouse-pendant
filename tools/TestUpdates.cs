using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Security.Cryptography;

class TestUpdates
{
    static void Check(bool ok, string reason)
    {
        if (!ok) throw new Exception(reason);
    }

    static void Main(string[] args)
    {
        string v = "99.0.0";
        string digest = "sha256:" + new string('1', 64);
        string json = "{\"tag_name\":\"v" + v + "\",\"draft\":false,\"prerelease\":false,\"assets\":[{\"size\":100,\"digest\":\"" +
            digest + "\",\"browser_download_url\":\"" + UpdateClient.Releases + "/download/v" + v + "/Coldy-" + v + "-win.zip\"}]}";
        Check(UpdateClient.Parse(json).Package != null, "valid release");
        Check(UpdateClient.Parse(json.Replace(v, Program.AppVersion)) == null, "current");
        Check(UpdateClient.Parse(json.Replace(digest, "")).Package == null, "missing digest");
        Check(UpdateClient.Parse(json.Replace("github.com", "example.org")).Package == null, "wrong repo");
        try { UpdateClient.Parse("{}"); throw new Exception("invalid release accepted"); }
        catch (InvalidDataException) { }

        string root = Path.Combine(Path.GetTempPath(), "ColdyTest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string zip = Path.Combine(root, "test.zip");
            string next = Path.Combine(root, "new");
            string dest = Path.Combine(root, "app");
            Directory.CreateDirectory(dest);
            File.WriteAllText(Path.Combine(dest, "coldy.ini"), "form=3");
            File.WriteAllText(Path.Combine(dest, "Coldy.exe"), "old");
            using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
            {
                z.CreateEntryFromFile(typeof(TestUpdates).Assembly.Location, "folder/Coldy.exe");
                foreach (string name in new string[] { "Coldy.exe.config", "coldy.ini", "assets/coldy.png",
                    "assets/coldy-logo.png", "assets/coldy-form2.gif", "assets/coldy-form3-normal.png",
                    "assets/coldy-form4-sheet.png", "assets/coldy-form5-sheet.png", "assets/cursors/pixel/Normal.ani" })
                    using (var stream = z.CreateEntry("folder/" + name).Open()) stream.WriteByte(1);
            }
            var asset = new ReleaseAsset { digest = digest, size = new FileInfo(zip).Length };
            try { UpdateClient.Verify(zip, asset); throw new Exception("bad digest accepted"); }
            catch (InvalidDataException) { }
            using (var sha = SHA256.Create())
                asset.digest = "sha256:" + BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(zip))).Replace("-", "");
            UpdateClient.Verify(zip, asset);
            try { UpdateClient.Extract(zip, next, new CancellationToken(true)); throw new Exception("cancel ignored"); }
            catch (OperationCanceledException) { }
            UpdateClient.Extract(zip, next, CancellationToken.None);
            Check(!File.Exists(Path.Combine(next, "coldy.ini")), "ini in payload");
            try
            {
                UpdateClient.Install(root, dest, delegate { throw new TimeoutException(); });
                throw new Exception("timeout ignored");
            }
            catch (TimeoutException) { }
            Check(File.ReadAllText(Path.Combine(dest, "Coldy.exe")) == "old", "rollback");
            Check(!File.Exists(Path.Combine(dest, "assets/coldy.png")), "added files");
            Check(File.ReadAllText(Path.Combine(dest, "coldy.ini")) == "form=3", "settings");
            Console.WriteLine("PASS releases, SHA-256, cancel, extraction, rollback, ini");
            if (args.Length > 0)
            {
                string real = Path.Combine(root, "real");
                UpdateClient.Extract(args[0], Path.Combine(real, "new"), CancellationToken.None);
                try
                {
                    UpdateClient.Install(real, dest, delegate {
                        File.WriteAllText(Path.Combine(dest, "coldy.ini"), "form=5");
                        throw new TimeoutException();
                    });
                }
                catch (TimeoutException) { }
                Check(File.ReadAllText(Path.Combine(dest, "coldy.ini")) == "form=3", "restore settings");
                Check(File.ReadAllText(Path.Combine(dest, "Coldy.exe")) == "old", "restore binary");
                string success = Path.Combine(root, "success");
                UpdateClient.Extract(args[0], Path.Combine(success, "new"), CancellationToken.None);
                UpdateClient.Install(success, dest, delegate {
                    Check(File.Exists(Path.Combine(dest, "assets/coldy-form5-sheet.png")), "doctor missing");
                    Check(File.ReadAllText(Path.Combine(dest, "coldy.ini")) == "form=3", "keep settings");
                });
                Console.WriteLine("PASS real archive install and rollback with mock startup");
            }
        }
        finally { Directory.Delete(root, true); }
    }
}
