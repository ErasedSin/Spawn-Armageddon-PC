using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SpawnNative
{
    // spawn.ini as the game reads it: [section] headers and key = value
    // lines. Changing a value keeps the file's comments and order; a key
    // that is missing goes at the end of its section.
    class IniFile
    {
        readonly string path;
        readonly List<string> lines = new List<string>();

        public IniFile(string path)
        {
            this.path = path;
        }

        public string Path { get { return path; } }

        public void Load(string defaultText)
        {
            lines.Clear();
            string text = File.Exists(path) ? File.ReadAllText(path, Encoding.UTF8) : defaultText;
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            foreach (string l in text.Replace("\r\n", "\n").Split('\n')) lines.Add(l);
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0) lines.RemoveAt(lines.Count - 1);
        }

        public void Save()
        {
            string dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, string.Join("\r\n", lines.ToArray()) + "\r\n", new UTF8Encoding(false));
        }

        static string StripComment(string line)
        {
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if ((c == ';' || c == '#') && (i == 0 || line[i - 1] == ' ' || line[i - 1] == '\t'))
                    return line.Substring(0, i);
            }
            return line;
        }

        static bool IsSection(string trimmed, out string name)
        {
            name = null;
            if (trimmed.Length >= 2 && trimmed[0] == '[' && trimmed[trimmed.Length - 1] == ']')
            {
                name = trimmed.Substring(1, trimmed.Length - 2).Trim().ToLowerInvariant();
                return true;
            }
            return false;
        }

        // Index of the key's line, or -1; sectionEnd is the line after the
        // section's last key (or -1 when the section does not exist).
        int Find(string section, string key, out int sectionEnd)
        {
            section = section.ToLowerInvariant();
            key = key.ToLowerInvariant();
            sectionEnd = -1;
            string current = "";
            for (int i = 0; i < lines.Count; i++)
            {
                string t = StripComment(lines[i]).Trim();
                if (t.Length == 0) continue;
                string name;
                if (IsSection(t, out name))
                {
                    current = name;
                    if (current == section && sectionEnd < 0) sectionEnd = i + 1;
                    continue;
                }
                if (current != section) continue;
                sectionEnd = i + 1;
                int eq = t.IndexOf('=');
                if (eq > 0 && t.Substring(0, eq).Trim().ToLowerInvariant() == key) return i;
            }
            return -1;
        }

        public string Get(string section, string key, string def)
        {
            int end;
            int i = Find(section, key, out end);
            if (i < 0) return def;
            string t = StripComment(lines[i]);
            int eq = t.IndexOf('=');
            return t.Substring(eq + 1).Trim();
        }

        public double GetNumber(string section, string key, double def)
        {
            double v;
            if (double.TryParse(Get(section, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            return def;
        }

        public bool GetBool(string section, string key, bool def)
        {
            string s = Get(section, key, "").ToLowerInvariant();
            if (s.Length == 0) return def;
            return s == "1" || s == "true" || s == "yes" || s == "sim" || s == "on";
        }

        public void Set(string section, string key, string value)
        {
            int end;
            int i = Find(section, key, out end);
            string line = key + " = " + value;
            if (i >= 0)
            {
                lines[i] = line;
                return;
            }
            if (end < 0)
            {
                if (lines.Count > 0 && lines[lines.Count - 1].Trim().Length > 0) lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(line);
                return;
            }
            lines.Insert(end, line);
        }

        public void SetNumber(string section, string key, double value)
        {
            Set(section, key, value.ToString("0.##", CultureInfo.InvariantCulture));
        }

        public void SetBool(string section, string key, bool value)
        {
            Set(section, key, value ? "1" : "0");
        }
    }
}
