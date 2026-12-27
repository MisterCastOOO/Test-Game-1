#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
static class ApplyRunCycles
{
    static ApplyRunCycles()
    {
        string root = Path.Combine(Directory.GetCurrentDirectory(), "Assets/SparringYard/Editor/RunCycles");
        if (!Directory.Exists(root)) return;
        var paths = new List<string>();
        foreach (string pack in Directory.GetFiles(root, "*.txt"))
        {
            string[] lines = File.ReadAllLines(pack);
            for (int i = 0; i + 1 < lines.Length; i += 2)
            {
                string path = lines[i].Trim();
                string b64 = lines[i + 1].Trim();
                if (path.Length == 0 || b64.Length == 0) continue;
                Write(path, b64);
                paths.Add(path);
            }
        }
        AssetDatabase.Refresh();
        foreach (string path in paths) LockImport(path);
    }

    static void Write(string path, string b64)
    {
        byte[] next = Convert.FromBase64String(b64);
        string full = Path.Combine(Directory.GetCurrentDirectory(), path);
        if (File.Exists(full))
        {
            byte[] cur = File.ReadAllBytes(full);
            if (cur.Length == next.Length)
            {
                bool same = true;
                for (int i = 0; i < cur.Length; i++) if (cur[i] != next[i]) { same = false; break; }
                if (same) return;
            }
        }
        string dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(full, next);
    }

    static void LockImport(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
        }
        bool ok = importer.textureType == TextureImporterType.Sprite
            && Mathf.Approximately(importer.spritePixelsPerUnit, 64f)
            && importer.filterMode == FilterMode.Point
            && !importer.mipmapEnabled
            && importer.npotScale == TextureImporterNPOTScale.None;
        if (ok) return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsPerUnit = 64f;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
    }
}
#endif
