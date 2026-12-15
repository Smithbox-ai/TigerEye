using System.Text.Json;
using System.Text.Json.Nodes;

namespace TigerEye;

internal enum PreferenceIssue { None, Import, Unreadable, NewerFormat, Changed, Write }

/// <summary>One portable settings file per application directory. The old profile is an import source only.</summary>
internal sealed class PreferenceStore(string directory, string? legacyFile)
{
    // Increment only when the JSON contract changes. A missing version field denotes format 0.
    internal const int CurrentSchema = 3;
    private const string VersionKey = "SchemaVersion";
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };
    private string? _original;
    private JsonObject _document = new();

    internal string FilePath { get; } = Path.Combine(directory, "preferences.json");
    internal PreferenceIssue Issue { get; private set; }

    internal static PreferenceStore ForApplication()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new PreferenceStore(AppContext.BaseDirectory,
            profile.Length == 0 ? null : Path.Combine(profile, "TigerEye", "preferences.json"));
    }

    // Access failures must not look like a missing file and trigger an import over local settings.
    private static string? ReadIfPresent(string path)
    {
        try { return File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    /// <summary>Materialize defaults or upgrade an older file once. Leave current and unsupported files untouched.</summary>
    internal BreakPreferences Load()
    {
        Issue = PreferenceIssue.None;
        _document = new();
        bool importing = false;
        try
        {
            _original = ReadIfPresent(FilePath);
            importing = _original is null && legacyFile is not null;
            string? json = importing ? ReadIfPresent(legacyFile!) : _original;
            int version = 0;
            if (json is not null)
            {
                if (JsonNode.Parse(json) is not JsonObject data) throw new JsonException();
                if (data.TryGetPropertyValue(VersionKey, out var value) &&
                    (value is not JsonValue number || !number.TryGetValue(out version) || version < 0))
                    throw new JsonException();
                if (version > CurrentSchema)
                {
                    Issue = importing ? PreferenceIssue.Import : PreferenceIssue.NewerFormat;
                    return new();
                }
                _document = data;
            }

            // v0 and v1 lack the exercise selections. Both default to null, preserving automatic rotation.
            // Through v2 PostponeMinutes applied only to the warning. Keep it and default the two new durations.
            var preferences = _document.Deserialize<BreakPreferences>()!.Normalize();
            if (_original is null || version < CurrentSchema) TrySave(preferences);
            return preferences;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            _document = new();
            Issue = importing ? PreferenceIssue.Import : PreferenceIssue.Unreadable;
            return new();
        }
    }

    /// <summary>Commit a complete document in the same directory before applying a UI change.</summary>
    internal bool TrySave(BreakPreferences preferences)
    {
        if (Issue is PreferenceIssue.Unreadable or PreferenceIssue.NewerFormat or PreferenceIssue.Changed)
            return false;

        string temporary = $"{FilePath}.{Guid.NewGuid():N}.tmp";
        bool created = false;
        try
        {
            // Preserve extra keys, but always write the current, normalized values for known fields.
            var data = JsonSerializer.SerializeToNode(preferences.Normalize())!.AsObject();
            data.Insert(0, VersionKey, CurrentSchema);
            foreach (var (key, value) in _document)
                if (!data.ContainsKey(key)) data.Add(key, value?.DeepClone());
            string json = data.ToJsonString(Indented);
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                created = true;
                using var writer = new StreamWriter(output);
                writer.Write(json);
            }

            if (ReadIfPresent(FilePath) != _original)
            {
                Issue = PreferenceIssue.Changed;
                return false;
            }
            File.Move(temporary, FilePath, overwrite: _original is not null);
            created = false;
            _original = json;
            _document = data;
            Issue = PreferenceIssue.None;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Issue = PreferenceIssue.Write;
            return false;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(temporary); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
        }
    }
}
