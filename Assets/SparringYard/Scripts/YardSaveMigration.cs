using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

// Copies saves and settings once from the previous product folder. The old folder is never changed.
public static class YardSaveMigration
{
    const string OldProductName = "Parynochia";
    const string MarkerName = "wanderhold-migration.done";
    const string VolumeKey = "yard-volume";
    static bool checkedThisSession;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void OnStartup()
    {
        checkedThisSession = false;
        Ensure();
    }

    public static void Ensure()
    {
        if (checkedThisSession) return;
        checkedThisSession = true;
        try
        {
            string current = Application.persistentDataPath;
            if (string.IsNullOrEmpty(current)) return;
            current = current.TrimEnd('/', '\\');
            string parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent)) return;
            string old = Path.Combine(parent, OldProductName);
            if (string.Equals(Path.GetFullPath(current), Path.GetFullPath(old), StringComparison.OrdinalIgnoreCase)) return;

            string marker = Path.Combine(current, MarkerName);
            if (File.Exists(marker)) return;

            List<string> oldFiles = SavedFiles(old);
            bool newHasFiles = SavedFiles(current).Count > 0;
            bool volumeFound;
            float volume = ReadOldVolume(old, Path.GetFileName(parent), out volumeFound);

            // Nothing to carry over. Do not create a folder just for this check.
            if (oldFiles.Count == 0 && !volumeFound && !newHasFiles) return;

            Directory.CreateDirectory(current);
            if (!newHasFiles)
            {
                var copied = new List<string>();
                try
                {
                    foreach (string file in oldFiles)
                    {
                        string relative = file.Substring(old.Length).TrimStart('/', '\\');
                        string target = Path.Combine(current, relative);
                        string folder = Path.GetDirectoryName(target);
                        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                        File.Copy(file, target, false);
                        copied.Add(target);
                    }
                }
                catch
                {
                    // Remove only the partial copies so the next launch can retry.
                    foreach (string file in copied)
                    {
                        try { File.Delete(file); } catch (Exception) { }
                    }
                    throw;
                }
            }

            if (volumeFound && !PlayerPrefs.HasKey(VolumeKey))
            {
                PlayerPrefs.SetFloat(VolumeKey, volume);
                PlayerPrefs.Save();
            }
            File.WriteAllText(marker, "Saves and settings were checked for copying from " + OldProductName + ".\n");
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not copy previous saves and settings: " + ex.Message);
        }
    }

    static List<string> SavedFiles(string folder)
    {
        var result = new List<string>();
        if (!Directory.Exists(folder)) return result;
        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.TopDirectoryOnly))
        {
            string name = Path.GetFileName(file);
            if (name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("sparring-yard-save", StringComparison.OrdinalIgnoreCase))
                result.Add(file);
        }
        return result;
    }

    static float ReadOldVolume(string old, string company, out bool found)
    {
        found = false;
        try
        {
            // Linux standalone player keeps PlayerPrefs in an XML file beside the saves.
            string prefs = Path.Combine(old, "prefs");
            if (File.Exists(prefs))
            {
                var doc = new XmlDocument();
                doc.Load(prefs);
                foreach (XmlNode node in doc.DocumentElement.ChildNodes)
                {
                    if (node.Attributes == null || node.Attributes["name"] == null) continue;
                    if (node.Attributes["name"].Value != VolumeKey) continue;
                    float value;
                    if (float.TryParse(node.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out value) &&
                        !float.IsNaN(value) && !float.IsInfinity(value))
                    {
                        found = true;
                        return value;
                    }
                }
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
#if UNITY_EDITOR
            string key = "Software\\Unity\\UnityEditor\\" + company + "\\" + OldProductName;
#else
            string key = "Software\\" + company + "\\" + OldProductName;
#endif
            return ReadWindowsVolume(key, out found);
#else
            return 1f;
#endif
        }
        catch (Exception ex)
        {
            Debug.LogWarning("Could not copy the previous volume setting: " + ex.Message);
            found = false;
            return 1f;
        }
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegOpenKeyExW")]
    static extern int RegOpenKeyEx(IntPtr hKey, string subKey, int options, int access, out IntPtr result);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegEnumValueW")]
    static extern int RegEnumValue(IntPtr hKey, uint index, StringBuilder name, ref uint nameLength,
        IntPtr reserved, out uint type, byte[] data, ref uint dataLength);

    [DllImport("advapi32.dll")]
    static extern int RegCloseKey(IntPtr hKey);

    static float ReadWindowsVolume(string key, out bool found)
    {
        found = false;
        IntPtr hKey;
        IntPtr currentUser = new IntPtr(unchecked((int)0x80000001));
        const int KeyQueryValue = 0x0001;
        if (RegOpenKeyEx(currentUser, key, 0, KeyQueryValue, out hKey) != 0) return 1f;
        try
        {
            for (uint i = 0; ; i++)
            {
                var name = new StringBuilder(16384);
                uint nameLength = (uint)name.Capacity;
                byte[] data = new byte[65536];
                uint dataLength = (uint)data.Length;
                uint type;
                int status = RegEnumValue(hKey, i, name, ref nameLength, IntPtr.Zero, out type, data, ref dataLength);
                if (status == 259) break; // ERROR_NO_MORE_ITEMS
                if (status == 234) continue; // ERROR_MORE_DATA
                if (status != 0) break;
                string n = name.ToString();
                if (n != VolumeKey && !n.StartsWith(VolumeKey + "_h", StringComparison.Ordinal)) continue;

                float value;
                if (type == 4 && dataLength == 4) // REG_DWORD: Unity stores the float's bits.
                {
                    value = BitConverter.ToSingle(data, 0);
                }
                else if (type == 3 && dataLength == 4) // REG_BINARY
                {
                    value = BitConverter.ToSingle(data, 0);
                }
                else continue;

                if (!float.IsNaN(value) && !float.IsInfinity(value))
                {
                    found = true;
                    return value;
                }
            }
        }
        finally
        {
            RegCloseKey(hKey);
        }
        return 1f;
    }
#endif
}
