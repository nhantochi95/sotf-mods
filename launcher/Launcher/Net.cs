using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace SotfMods
{
    public static class Net
    {
        public delegate void Progress(string text, int percent);

        /// <summary>Set from the window; a download stops at its next block. Files already in the game are not touched by a download.</summary>
        public static volatile bool Cancelled;
        static void CheckCancelled() { if (Cancelled) throw new OperationCanceledException(); }

        static Net() => ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

        static HttpWebRequest Request(string url)
        {
            var uri = new Uri(url);
            if (uri.Scheme != "https" && !uri.IsLoopback) throw new InvalidDataException("Chỉ tải qua https: " + url);
            var r = (HttpWebRequest)WebRequest.Create(uri);
            r.UserAgent = "SotfMods"; r.Timeout = 20000; r.ReadWriteTimeout = 30000;
            r.CachePolicy = new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            return r;
        }

        public static string GetText(string url)
        {
            using (var response = Request(url).GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8)) return reader.ReadToEnd();
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create()) using (var s = File.OpenRead(file)) return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "");
        }

        /// <summary>Downloads to <paramref name="file"/>, continuing a part left by an earlier try, and keeps it only if the checksum is right.</summary>
        public static void Download(string url, string sha256, string file, string label, Progress progress)
        {
            CheckCancelled();
            if (File.Exists(file) && Same(Sha256(file), sha256)) return;
            var part = file + ".part";
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            if (Path.IsPathRooted(url)) // package next to the launcher
            {
                File.Copy(url, file, true);
                if (!Same(Sha256(file), sha256)) { File.Delete(file); throw new InvalidDataException(label + ": file trong gói bị hỏng. Hãy giải nén lại gói."); }
                return;
            }
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    Fetch(url, part, label, progress);
                    if (!Same(Sha256(part), sha256)) { File.Delete(part); throw new InvalidDataException(label + ": file tải về không đúng mã kiểm tra."); }
                    File.Delete(file);
                    File.Move(part, file);
                    return;
                }
                catch (Exception ex) when (attempt < 3 && (ex is WebException || ex is IOException || ex is InvalidDataException))
                {
                    // A part that is already complete or no longer fits is refused by the server
                    if ((ex as WebException)?.Response is HttpWebResponse r && r.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) File.Delete(part);
                    Thread.Sleep(1000 * attempt);
                }
            }
        }

        static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        static void Fetch(string url, string part, string label, Progress progress)
        {
            long have = File.Exists(part) ? new FileInfo(part).Length : 0;
            var request = Request(url);
            if (have > 0) request.AddRange(have);
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != HttpStatusCode.PartialContent) have = 0;
                long total = response.ContentLength < 0 ? -1 : have + response.ContentLength;
                using (var input = response.GetResponseStream())
                using (var output = new FileStream(part, have > 0 ? FileMode.Append : FileMode.Create))
                {
                    var buffer = new byte[1 << 16];
                    int last = -1;
                    for (int n; (n = input.Read(buffer, 0, buffer.Length)) > 0;)
                    {
                        CheckCancelled();
                        output.Write(buffer, 0, n);
                        have += n;
                        int percent = total > 0 ? (int)(have * 100 / total) : 0;
                        if (percent != last) progress?.Invoke($"Đang tải {label}: {have / 1048576.0:0.0}{(total > 0 ? $" / {total / 1048576.0:0.0}" : "")} MB", last = percent);
                    }
                }
                if (total >= 0 && have != total) throw new IOException(label + ": tải chưa đủ.");
            }
        }
    }
}
