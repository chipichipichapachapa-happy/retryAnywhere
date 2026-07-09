using System.Reflection;
using System.Text.Json;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotLocalization
{
    private const string TableFileName = "restore_snapshot.json";
    private static readonly Dictionary<string, Dictionary<string, string>> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> MissingKeys = [];

    public static string Get(string key)
    {
        Dictionary<string, string> table = LoadCurrentTable();
        if (table.TryGetValue(key, out string? text))
        {
            return text;
        }

        if (MissingKeys.Add(key))
        {
            MainFile.Logger.Warn($"Missing retryAnywhere localization key: {key}");
        }

        return key;
    }

    private static Dictionary<string, string> LoadCurrentTable()
    {
        string language = GetCurrentLanguage();
        if (Cache.TryGetValue(language, out Dictionary<string, string>? table))
        {
            return table;
        }

        table = LoadTable(language);
        if (table.Count == 0 && !string.Equals(language, "eng", StringComparison.OrdinalIgnoreCase))
        {
            table = LoadTable("eng");
        }

        Cache[language] = table;
        return table;
    }

    private static Dictionary<string, string> LoadTable(string language)
    {
        foreach (string path in CandidatePaths(language))
        {
            if (!File.Exists(path))
            {
                continue;
            }

            try
            {
                Dictionary<string, string>? table = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
                return table ?? [];
            }
            catch (Exception ex)
            {
                MainFile.Logger.Warn($"Failed to read retryAnywhere localization file '{path}': {ex}");
            }
        }

        MainFile.Logger.Warn($"retryAnywhere localization file not found for language '{language}'.");
        return [];
    }

    private static IEnumerable<string> CandidatePaths(string language)
    {
        string assemblyDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
        yield return Path.Combine(assemblyDir, "localization", language, TableFileName);
        yield return Path.Combine(assemblyDir, MainFile.ModId, "localization", language, TableFileName);
        yield return ProjectSettings.GlobalizePath($"res://{MainFile.ModId}/localization/{language}/{TableFileName}");
    }

    private static string GetCurrentLanguage()
    {
        try
        {
            return string.IsNullOrWhiteSpace(LocManager.Instance?.Language) ? "eng" : LocManager.Instance.Language;
        }
        catch
        {
            return "eng";
        }
    }
}
