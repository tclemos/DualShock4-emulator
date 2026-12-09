using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace DS4EmulatorConfig
{
    /// <summary>
    /// Minimal INI editor that keeps comments, blank lines, ordering, BOM and line endings intact.
    /// </summary>
    public class IniDocument
    {
        public string FilePath { get; }
        private readonly List<string> _lines = new List<string>();
        private bool _bom;
        private string _newLine = "\r\n";

        public IniDocument(string path)
        {
            FilePath = path;
            if (File.Exists(path)) Load();
        }

        private void Load()
        {
            byte[] bytes = File.ReadAllBytes(FilePath);
            _bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
            string text = new UTF8Encoding(false).GetString(bytes, _bom ? 3 : 0, bytes.Length - (_bom ? 3 : 0));
            _newLine = text.Contains("\r\n") || !text.Contains("\n") ? "\r\n" : "\n";
            _lines.Clear();
            _lines.AddRange(text.Replace("\r\n", "\n").Split('\n'));
            if (_lines.Count > 0 && _lines[_lines.Count - 1] == "") _lines.RemoveAt(_lines.Count - 1);
        }

        private static bool IsComment(string t) => t.StartsWith(";") || t.StartsWith("#");

        private static bool TryParseSection(string line, out string name)
        {
            string t = line.Trim();
            if (t.StartsWith("[") && t.EndsWith("]")) { name = t.Substring(1, t.Length - 2).Trim(); return true; }
            name = null;
            return false;
        }

        private int FindKey(string section, string key, out int sectionEnd)
        {
            string current = null;
            bool inSection = false;
            sectionEnd = -1;
            for (int i = 0; i < _lines.Count; i++)
            {
                if (TryParseSection(_lines[i], out string s))
                {
                    if (inSection) { return -1; }
                    current = s;
                    inSection = string.Equals(current, section, StringComparison.OrdinalIgnoreCase);
                    if (inSection) sectionEnd = i + 1;
                    continue;
                }
                if (!inSection) continue;
                string t = _lines[i].Trim();
                if (t.Length > 0) sectionEnd = i + 1;
                if (t.Length == 0 || IsComment(t)) continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                if (string.Equals(t.Substring(0, eq).Trim(), key, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        public string Get(string section, string key, string def = "")
        {
            int i = FindKey(section, key, out _);
            if (i < 0) return def;
            string t = _lines[i].Trim();
            string v = t.Substring(t.IndexOf('=') + 1).Trim();
            if (v.Length >= 2 && (v[0] == '"' || v[0] == '\'') && v[v.Length - 1] == v[0]) v = v.Substring(1, v.Length - 2);
            return v;
        }

        public bool Has(string section, string key) => FindKey(section, key, out _) >= 0;

        public void Remove(string section, string key)
        {
            int i = FindKey(section, key, out _);
            if (i >= 0) _lines.RemoveAt(i);
        }

        public void Set(string section, string key, string value)
        {
            int i = FindKey(section, key, out int sectionEnd);
            if (i >= 0)
            {
                string line = _lines[i];
                int eq = line.IndexOf('=');
                _lines[i] = line.Substring(0, eq + 1) + value;
                return;
            }
            if (sectionEnd < 0)
            {
                if (_lines.Count > 0 && _lines[_lines.Count - 1].Trim().Length > 0) _lines.Add("");
                _lines.Add("[" + section + "]");
                _lines.Add(key + "=" + value);
                return;
            }
            _lines.Insert(sectionEnd, key + "=" + value);
        }

        public string GetText() => string.Join(_newLine, _lines) + _newLine;

        public void Save()
        {
            byte[] body = new UTF8Encoding(false).GetBytes(GetText());
            string tmp = FilePath + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
            {
                if (_bom) fs.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                fs.Write(body, 0, body.Length);
            }
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
                    else File.Move(tmp, FilePath);
                    return;
                }
                catch (IOException) when (attempt < 10) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) when (attempt < 10) { Thread.Sleep(50); }
            }
        }
    }
}
