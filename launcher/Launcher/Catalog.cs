using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace SotfMods
{
    /// <summary>The list of mods that publish.ps1 puts online. Field names match catalog.json.</summary>
    public class Catalog
    {
        public string baseUrl;
        public Package launcher;
        public Loader loader;
        public List<Mod> mods;

        public Mod Find(string id) => mods?.FirstOrDefault(m => string.Equals(m.id, id, StringComparison.OrdinalIgnoreCase));

        public static Catalog Parse(string json)
        {
            var c = new JavaScriptSerializer().Deserialize<Catalog>(json);
            if (c?.mods == null || c.launcher == null || c.loader == null || string.IsNullOrEmpty(c.baseUrl)) throw new InvalidDataException("Danh sách mod bị hỏng.");
            Paths.Check(c.launcher.file);
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in c.mods)
            {
                // The id becomes a file name inside the game folder
                if (!Regex.IsMatch(m.id ?? "", "^[A-Za-z0-9_]+$")) throw new InvalidDataException("Danh sách mod có tên không hợp lệ.");
                if (!ids.Add(m.id)) throw new InvalidDataException("Danh sách mod bị trùng mã: " + m.id);
                m.tools ??= new List<Tool>();
                m.data ??= new List<string>();
                m.keep ??= new List<string>();
                m.requires ??= new List<string>();
                foreach (var path in m.tools.Select(t => t.file).Concat(m.data).Concat(m.keep).Concat(new[] { m.file })) Paths.Check(path);
            }
            // Validate dependency ids and reject self-references or cycles
            foreach (var m in c.mods)
            {
                foreach (var req in m.requires)
                {
                    if (!Regex.IsMatch(req ?? "", "^[A-Za-z0-9_]+$") || !ids.Contains(req))
                        throw new InvalidDataException($"Mod {m.id} cần mod không tồn tại: {req}");
                    if (string.Equals(req, m.id, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Mod {m.id} không thể tự phụ thuộc chính nó.");
                }
            }
            CheckCycles(c);
            return c;
        }

        static void CheckCycles(Catalog c)
        {
            var state = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); // 1 = visiting, 2 = done
            void Visit(Mod m)
            {
                if (state.TryGetValue(m.id, out var st))
                {
                    if (st == 1) throw new InvalidDataException("Danh sách mod bị vòng lặp phụ thuộc ở: " + m.id);
                    return;
                }
                state[m.id] = 1;
                foreach (var req in m.requires) Visit(c.Find(req));
                state[m.id] = 2;
            }
            foreach (var m in c.mods) Visit(m);
        }
    }

    public class Package
    {
        public string version, file, sha256;
        public Version Version => new Version(version);
    }

    public class Loader { public string version, url, sha256; }

    public class Mod : Package
    {
        public string id, name, description, notes, removeNote;
        /// <summary>Ids of other mods (such as SotfCore) that must be installed before this mod.</summary>
        public List<string> requires = new List<string>();
        public List<Tool> tools = new List<Tool>();
        /// <summary>Settings and saved data, deleted only when the user asks for it.</summary>
        public List<string> data = new List<string>();
        /// <summary>Files in the mod's own folder that stay together with the settings.</summary>
        public List<string> keep = new List<string>();
    }

    /// <summary>A program a mod needs, downloaded from its own maker and checked against the checksum published there.</summary>
    public class Tool
    {
        public string file, url, sumUrl, sumName, entry, updateArgs;
    }

    public static class Paths
    {
        /// <summary>Refuses anything that could point outside the game folder.</summary>
        public static string Check(string relative)
        {
            var parts = (relative ?? "").Split('/', '\\');
            if (parts.Any(p => p.Trim(' ', '.') == "" || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) throw new InvalidDataException("Đường dẫn không hợp lệ: " + relative);
            return string.Join("\\", parts);
        }
    }
}
