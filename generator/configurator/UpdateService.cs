using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GnrcStudio
{
    public class UpdateInfo
    {
        public int Version;
        public string Date = "";
        public string File = "";
        public string Url = "";
        public string Sha256 = "";
        public string Notes = "";
    }

    // Проверка и загрузка обновлений из публичной ветки updates репозитория GitHub.
    public static class UpdateService
    {
        public const string LatestApiUrl = "https://api.github.com/repos/olg2048/global-model/contents/latest.json?ref=updates";
        public const string LatestUrl = "https://raw.githubusercontent.com/olg2048/global-model/updates/latest.json";
        public const string RepositoryUrl = "https://github.com/olg2048/global-model";
        public const string VersionFileName = "version.txt";

        public static string PackageRoot()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6; i++)
            {
                if (File.Exists(Path.Combine(dir, Path.Combine("generator", Path.Combine("data", "ports.json")))))
                    return dir;
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        public static int CurrentVersion()
        {
            string path = Path.Combine(PackageRoot(), VersionFileName);
            if (!File.Exists(path)) return 0;
            try
            {
                string s = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase)) s = s.Substring(1);
                int value;
                return int.TryParse(s, out value) ? value : 0;
            }
            catch
            {
                return 0;
            }
        }

        static void EnsureTls()
        {
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
        }

        public static UpdateInfo FetchLatest()
        {
            EnsureTls();
            try
            {
                return FetchUrl(LatestApiUrl + "&t=" + DateTime.UtcNow.Ticks, "application/vnd.github.raw");
            }
            catch
            {
                // GitHub API может быть недоступен или ограничен по частоте — пробуем raw.
                return FetchUrl(LatestUrl + "?t=" + DateTime.UtcNow.Ticks, "");
            }
        }

        static UpdateInfo FetchUrl(string url, string accept)
        {
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 15000;
            request.ReadWriteTimeout = 15000;
            request.UserAgent = "GlobalModelConfigurator";
            if (!string.IsNullOrEmpty(accept)) request.Accept = accept;
            request.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using (WebResponse response = request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                return ParseLatest(reader.ReadToEnd());
            }
        }

        public static UpdateInfo ParseLatest(string json)
        {
            if (string.IsNullOrEmpty(json)) throw new InvalidOperationException("Пустой ответ сервера обновлений.");
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            object obj = serializer.DeserializeObject(json);
            System.Collections.Generic.Dictionary<string, object> root =
                obj as System.Collections.Generic.Dictionary<string, object>;
            if (root == null) throw new InvalidOperationException("Неверный формат сведений об обновлении.");
            UpdateInfo info = new UpdateInfo();
            object value;
            if (!root.TryGetValue("version", out value)) throw new InvalidOperationException("В сведениях об обновлении нет версии.");
            info.Version = Convert.ToInt32(value);
            if (info.Version <= 0) throw new InvalidOperationException("Неверный номер версии обновления.");
            info.Date = GetString(root, "date");
            info.File = SafeFileName(GetString(root, "file"));
            info.Url = GetString(root, "url");
            info.Sha256 = GetString(root, "sha256");
            info.Notes = GetString(root, "notes");
            if (info.File.Length == 0 || info.Url.Length == 0)
                throw new InvalidOperationException("В сведениях об обновлении нет файла или ссылки.");
            return info;
        }

        static string GetString(System.Collections.Generic.Dictionary<string, object> root, string key)
        {
            object value;
            return root.TryGetValue(key, out value) && value != null ? Convert.ToString(value) : "";
        }

        public static string SafeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            return Path.GetFileName(name.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
        }

        public static void Download(string url, string path, Action<long, long> progress)
        {
            EnsureTls();
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.UserAgent = "GlobalModelConfigurator";
            using (WebResponse response = request.GetResponse())
            using (Stream input = response.GetResponseStream())
            using (FileStream output = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long total = response.ContentLength;
                long received = 0;
                byte[] buffer = new byte[65536];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    output.Write(buffer, 0, read);
                    received += read;
                    if (progress != null) progress(received, total);
                }
            }
        }

        public static string ComputeSha256(string path)
        {
            using (SHA256 sha = SHA256.Create())
            using (FileStream stream = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder b = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) b.Append(hash[i].ToString("X2"));
                return b.ToString();
            }
        }

        public static string ChooseTargetDir(string parentDir, string name)
        {
            if (string.IsNullOrEmpty(parentDir)) parentDir = Path.GetTempPath();
            string baseName = SafeFileName(name);
            if (baseName.Length == 0) baseName = "GlobalModelConfigurator-update";
            string target = Path.Combine(parentDir, baseName);
            int n = 2;
            while (Directory.Exists(target) || File.Exists(target))
            {
                target = Path.Combine(parentDir, baseName + " (" + n + ")");
                n++;
            }
            return target;
        }

        public static void Install(string zipPath, string targetDir, string currentRoot)
        {
            Directory.CreateDirectory(targetDir);
            ZipFile.ExtractToDirectory(zipPath, targetDir);
            if (!File.Exists(Path.Combine(targetDir, "GlobalModelConfigurator.exe")))
                throw new InvalidOperationException("В архиве обновления нет GlobalModelConfigurator.exe.");
            CopyUserDir(Path.Combine(currentRoot, "progects"), Path.Combine(targetDir, "progects"));
            CopyUserDir(Path.Combine(currentRoot, "out"), Path.Combine(targetDir, "out"));
        }

        static void CopyUserDir(string source, string target)
        {
            if (!Directory.Exists(source)) return;
            Directory.CreateDirectory(target);
            foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(source.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string dest = Path.Combine(target, rel);
                string dir = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.Copy(file, dest, true);
            }
        }
    }
}
