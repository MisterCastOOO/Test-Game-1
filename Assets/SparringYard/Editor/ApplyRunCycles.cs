#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;

[InitializeOnLoad]
static class ApplyRunCycles
{
    static ApplyRunCycles()
    {
        string root = Path.Combine(Directory.GetCurrentDirectory(), "Assets/SparringYard/Editor/RunCycles");
        if (!Directory.Exists(root)) return;
        bool changed = false;
        foreach (string pack in Directory.GetFiles(root, "*.txt"))
        {
            string[] lines = File.ReadAllLines(pack);
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                string path = lines[i].Trim();
                string b64 = lines[i + 1].Trim();
                if (path.Length == 0 || b64.Length == 0) continue;
                changed |= Write(path, b64);
            }
        }
        if (changed) AssetDatabase.Refresh();
    }

    static bool Write(string path, string b64)
    {
        byte[] next = Convert.FromBase64String(b64);
        string full = Path.Combine(Directory.GetCurrentDirectory(), path);
        if (File.Exists(full))
        {
            byte[] cur = File.ReadAllBytes(full);
            if (cur.Length == next.Length)
            {
                for (int i = 0; i < cur.Length; i++)
                {
                    if (cur[i] != next[i])
                    {
                        File.WriteAllBytes(full, next);
                        return true;
                    }
                }
                return false;
            }
        }
        string dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(full, next);
        return true;
    }
}
#endif
