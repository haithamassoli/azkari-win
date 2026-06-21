using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Win32;

namespace Azkari;

public class Dhikr
{
    public string Text { get; set; } = "";        // Arabic
    public string? Translation { get; set; }       // optional
    public string Category { get; set; } = "general"; // general | morning | evening
    public int? Count { get; set; }                // tasbih target (e.g. 33) or null
    public bool Builtin { get; set; }              // informational
}

public class Settings
{
    public int IntervalMinutes { get; set; } = 30;
    public int PopupSeconds { get; set; } = 14;    // auto-dismiss when idle
    public bool Enabled { get; set; } = true;
    public bool SoundEnabled { get; set; } = true;
    public bool ShowTranslationInPopup { get; set; } = true;
    public bool ShowCountInPopup { get; set; } = true;
    public int MorningStart { get; set; } = 5;
    public int MorningEnd { get; set; } = 11;
    public int EveningStart { get; set; } = 16;
    public int EveningEnd { get; set; } = 20;
}

// Single home for models, JSON storage, the category picker, startup registry, and the self-test.
// ponytail: a JSON file is the whole "database" — no ORM, no schema, hand-editable.
public static class Store
{
    static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Azkari");
    static readonly string AzkarPath = Path.Combine(Dir, "azkar.json");
    static readonly string SettingsPath = Path.Combine(Dir, "settings.json");
    static readonly Random Rng = new();
    static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // keep Arabic readable in the file
        PropertyNameCaseInsensitive = true,
    };

    // ---- Azkar ----
    public static List<Dhikr> LoadAzkar()
    {
        Directory.CreateDirectory(Dir);
        if (!File.Exists(AzkarPath))
            File.WriteAllText(AzkarPath, ReadSeed(), Utf8);   // first run: seed
        try
        {
            var list = JsonSerializer.Deserialize<List<Dhikr>>(File.ReadAllText(AzkarPath), JsonOpts);
            if (list is { Count: > 0 }) return list;
        }
        catch { /* corrupt file -> fall back to seed */ }
        return JsonSerializer.Deserialize<List<Dhikr>>(ReadSeed(), JsonOpts) ?? new List<Dhikr>();
    }

    public static void SaveAzkar(IEnumerable<Dhikr> azkar)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(AzkarPath, JsonSerializer.Serialize(azkar, JsonOpts), Utf8);
    }

    // ---- Settings ----
    public static Settings LoadSettings()
    {
        Directory.CreateDirectory(Dir);
        if (!File.Exists(SettingsPath)) { var s = new Settings(); SaveSettings(s); return s; }
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath), JsonOpts) ?? new Settings(); }
        catch { return new Settings(); }
    }

    public static void SaveSettings(Settings s)
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(s, JsonOpts), Utf8);
    }

    // ---- Picker ----
    public static string CurrentBucket(DateTime now, Settings s)
    {
        int h = now.Hour;
        if (InWindow(h, s.MorningStart, s.MorningEnd)) return "morning";
        if (InWindow(h, s.EveningStart, s.EveningEnd)) return "evening";
        return "general";
    }

    // handles windows that wrap past midnight (start > end)
    static bool InWindow(int h, int start, int end)
        => start <= end ? (h >= start && h < end) : (h >= start || h < end);

    public static Dhikr? PickNext(DateTime now, IList<Dhikr> all, Settings s, Dhikr? previous)
    {
        if (all == null || all.Count == 0) return null;
        var bucket = CurrentBucket(now, s);
        var pool = all.Where(d => string.Equals(d.Category, bucket, StringComparison.OrdinalIgnoreCase)).ToList();
        if (pool.Count == 0) pool = all.ToList();                 // empty bucket -> show anything
        if (pool.Count > 1 && previous != null)
        {
            var trimmed = pool.Where(d => !ReferenceEquals(d, previous) && d.Text != previous.Text).ToList();
            if (trimmed.Count > 0) pool = trimmed;                // avoid immediate repeat
        }
        return pool[Rng.Next(pool.Count)];
    }

    // ---- Run at Windows startup (HKCU Run key) ----
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string AppName = "Azkari";

    public static bool IsStartupEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(AppName) != null;
    }

    public static void SetStartup(bool enable)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (key == null) return;
        if (enable)
        {
            var exe = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrEmpty(exe)) key.SetValue(AppName, $"\"{exe}\"");
        }
        else
        {
            key.DeleteValue(AppName, throwOnMissingValue: false);
        }
    }

    // ---- Seed (embedded resource) ----
    static string ReadSeed()
    {
        var asm = Assembly.GetExecutingAssembly();
        var name = asm.GetManifestResourceNames()
            .First(n => n.EndsWith("azkar.seed.json", StringComparison.OrdinalIgnoreCase));
        using var stream = asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    // ---- Self-test: `Azkari.exe --selftest` ----
    public static (bool ok, string report) SelfTest()
    {
        var sb = new StringBuilder();
        bool ok = true;
        void Check(string name, bool cond) { ok &= cond; sb.AppendLine($"[{(cond ? "PASS" : "FAIL")}] {name}"); }

        List<Dhikr>? seed = null;
        try { seed = JsonSerializer.Deserialize<List<Dhikr>>(ReadSeed(), JsonOpts); } catch { }
        Check("seed parses & non-empty", seed is { Count: > 0 });
        Check("seed has morning + evening + general", seed != null
            && seed.Any(d => d.Category == "morning")
            && seed.Any(d => d.Category == "evening")
            && seed.Any(d => d.Category == "general"));

        var sample = new List<Dhikr> { new() { Text = "سُبْحَانَ اللَّهِ", Category = "general", Count = 33 } };
        var json = JsonSerializer.Serialize(sample, JsonOpts);
        var back = JsonSerializer.Deserialize<List<Dhikr>>(json, JsonOpts)!;
        Check("round-trip preserves Arabic text", back[0].Text == "سُبْحَانَ اللَّهِ");
        Check("round-trip preserves count", back[0].Count == 33);
        Check("Arabic stored unescaped (hand-editable)", json.Contains("سُبْحَانَ"));

        var settingsJson = JsonSerializer.Serialize(new Settings(), JsonOpts);
        var settingsBack = JsonSerializer.Deserialize<Settings>(settingsJson, JsonOpts)!;
        Check("settings default to showing translation", settingsBack.ShowTranslationInPopup);
        Check("settings default to showing count", settingsBack.ShowCountInPopup);

        var s = new Settings();
        Check("07:00 -> morning", CurrentBucket(new DateTime(2026, 1, 1, 7, 0, 0), s) == "morning");
        Check("18:00 -> evening", CurrentBucket(new DateTime(2026, 1, 1, 18, 0, 0), s) == "evening");
        Check("13:00 -> general", CurrentBucket(new DateTime(2026, 1, 1, 13, 0, 0), s) == "general");

        var all = new List<Dhikr>
        {
            new() { Text = "m1", Category = "morning" },
            new() { Text = "m2", Category = "morning" },
            new() { Text = "g1", Category = "general" },
        };
        Check("picker honours morning bucket",
            PickNext(new DateTime(2026, 1, 1, 7, 0, 0), all, s, null) is { Category: "morning" });
        Check("empty-bucket fallback returns something",
            PickNext(new DateTime(2026, 1, 1, 3, 0, 0), all, s, null) != null);

        var prev = all[0];
        bool repeated = false;
        for (int i = 0; i < 100; i++)
            if (ReferenceEquals(PickNext(new DateTime(2026, 1, 1, 7, 0, 0), all, s, prev), prev)) repeated = true;
        Check("picker avoids immediate repeat when alternatives exist", !repeated);

        sb.AppendLine(ok ? "ALL OK" : "FAILURES PRESENT");
        return (ok, sb.ToString());
    }
}
