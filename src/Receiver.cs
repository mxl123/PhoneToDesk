using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

internal static class Package
{
    static Stream Resource(string name)
    {
        return typeof(Package).Assembly.GetManifestResourceStream(name);
    }

    static bool Matches(string path)
    {
        using (var input = new StreamReader(Resource("files.sha256")))
        using (var sha = SHA256.Create())
        {
            string line;
            while ((line = input.ReadLine()) != null)
            {
                string file = Path.Combine(path, line.Substring(65));
                if (!File.Exists(file)) return false;
                using (var data = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "") != line.Substring(0, 64))
                        return false;
                }
            }
            return true;
        }
    }

    // Reuse the verified receiver at its current firewall-approved path. Never replace another build.
    internal static string Prepare(string root)
    {
        Directory.CreateDirectory(root);
        string dir = Path.Combine(root, "airplay");
        if (Directory.Exists(dir))
        {
            if (Matches(dir)) return dir;
            using (var sha = SHA256.Create())
            using (var input = Resource("files.sha256"))
                dir += "-" + BitConverter.ToString(sha.ComputeHash(input), 0, 6).Replace("-", "");
            if (Directory.Exists(dir))
            {
                if (Matches(dir)) return dir;
                throw new IOException("本地接收组件校验失败，请检查 " + dir);
            }
        }
        string staging = Path.Combine(root, "unpack-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var zip = new ZipArchive(Resource("runtime.zip"), ZipArchiveMode.Read))
                zip.ExtractToDirectory(staging);
            if (!Matches(staging)) throw new InvalidDataException("接收组件校验失败，请重新获取程序。");
            Directory.Move(staging, dir);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
        return dir;
    }
}

internal sealed class Receiver
{
    // Keep a working installation at its existing firewall-approved path.
    static string FindRoot()
    {
        string share = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "share");
        string previous = Path.Combine(share, "Tapveo");
        return File.Exists(Path.Combine(previous, "args.txt")) ? previous : Path.Combine(share, "PhoneToDesk");
    }

    internal readonly string Root = FindRoot();
    readonly string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                            "leapbtw", "uxplay-windows", "arguments.txt");
    internal string Name { get; private set; }
    internal string Pin { get; private set; }
    internal Process Engine { get; private set; }
    string folder;

    // UxPlay Windows splits on literal spaces. Tabs keep the GStreamer pipeline in one argument.
    const string Pipeline = "videoconvert ! tee name=imcp_t ! queue leaky=downstream max-size-buffers=2 " +
        "! jpegenc quality=90 ! tcpserversink host=127.0.0.1 port=7123 sync=false async=false " +
        "sync-method=latest buffers-soft-max=3 recover-policy=latest imcp_t. ! queue leaky=downstream " +
        "max-size-buffers=2 ! videoconvert";

    internal static string MakeProfile()
    {
        var seed = new byte[6];
        using (var random = RandomNumberGenerator.Create()) random.GetBytes(seed);
        string mac = "02:69:70:6d:" + BitConverter.ToString(seed, 0, 2).Replace("-", ":").ToLowerInvariant();
        uint code = 1000 + BitConverter.ToUInt32(seed, 2) % 9000;
        return "-n PhoneToDesk -nh -m " + mac + " -p 47100 -pin " + code +
            " -a -vsync no -vd avdec_h264 -vc " + Pipeline.Replace(' ', '\t') + " -nofreeze -fps 30";
    }

    // iOS caches names by device ID. Change the local ID once when adopting the new name.
    internal static string MigrateProfile(string args)
    {
        if (!args.Contains(Pipeline.Replace(' ', '\t'))) return args;
        return Regex.Replace(args, @"^-n Tapveo-[A-Fa-f0-9]{4} -nh -m 02:69:70:6d:",
                             "-n PhoneToDesk -nh -m 02:50:54:44:");
    }

    internal void ReadProfile(string args)
    {
        Match m = Regex.Match(args, @"^-n (PhoneToDesk) -nh -m [\da-fA-F:]{17} -p 47100 -pin ([0-9]{4}) ");
        if (!m.Success || !args.Contains(Pipeline.Replace(' ', '\t')))
            throw new InvalidDataException("发现其他 UxPlay 配置，已保留原文件。请检查 " + profile);
        Name = m.Groups[1].Value;
        Pin = m.Groups[2].Value;
    }

    public static bool Listening()
    {
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
            .Any(e => e.Port == 7123 && e.Address.Equals(IPAddress.Loopback));
    }

    public bool Running { get { return Engine != null && !Engine.HasExited; } }

    public bool Mirroring()
    {
        return Running && IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections()
            .Any(c => c.LocalEndPoint.Port == 47100 && c.State == TcpState.Established);
    }

    Process Existing()
    {
        foreach (var p in Process.GetProcessesByName("uxplay-windows"))
        {
            try
            {
                if (p.SessionId == Process.GetCurrentProcess().SessionId &&
                    string.Equals(p.MainModule.FileName, Path.Combine(folder, "uxplay-windows.exe"),
                                  StringComparison.OrdinalIgnoreCase)) return p;
            }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
            p.Dispose();
        }
        return null;
    }

    internal void Start()
    {
        folder = Package.Prepare(Root);
        string saved = Path.Combine(Root, "args.txt");
        string args = File.Exists(profile) ? File.ReadAllText(profile).Trim() :
                      File.Exists(saved) ? File.ReadAllText(saved).Trim() : MakeProfile();
        string migrated = MigrateProfile(args);
        ReadProfile(migrated);
        Engine = Existing();
        if (Engine != null && migrated != args)
            throw new IOException("请先在系统托盘退出旧接收器，再启动 PhoneToDesk。");
        if (Engine == null)
        {
            if (IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()
                .Any(e => e.Port == 7123 || (e.Port >= 47100 && e.Port <= 47102)))
                throw new IOException("投屏端口已被其他程序占用。请先退出其他投屏接收器。");
            using (var bonjour = new ServiceController("Bonjour Service"))
            {
                try
                {
                    if (bonjour.Status != ServiceControllerStatus.Running)
                        throw new IOException("请先启动 Windows 的 Bonjour Service 服务。");
                }
                catch (InvalidOperationException) { throw new IOException("请先安装并启动 Apple Bonjour 服务。"); }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(profile));
            if (!File.Exists(profile) || migrated != args)
                File.WriteAllText(profile, migrated, new UTF8Encoding(false));
            if (!File.Exists(saved) || MigrateProfile(File.ReadAllText(saved).Trim()) == migrated)
                File.WriteAllText(saved, migrated, new UTF8Encoding(false));
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\leapbtw\uxplay-windows"))
            {
                key.SetValue("ble_enabled", "false");
                key.SetValue("renderer_mode", "d3d11");
            }
            var start = new ProcessStartInfo(Path.Combine(folder, "uxplay-windows.exe"));
            start.UseShellExecute = false;
            start.WorkingDirectory = folder;
            start.CreateNoWindow = true;
            start.EnvironmentVariables["GST_REGISTRY"] = Path.Combine(Root, "gst.bin");
            Engine = Process.Start(start);
        }
        for (int i = 0; i < 60 && Running; ++i)
        {
            if (Listening()) return;
            Thread.Sleep(200);
        }
        throw new IOException("接收器未就绪。请检查 Bonjour 服务、Windows 防火墙和系统托盘中的 UxPlay。");
    }
}
