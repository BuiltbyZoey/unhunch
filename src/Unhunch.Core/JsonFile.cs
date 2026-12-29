using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Unhunch.Core;

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true, ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true, IgnoreReadOnlyProperties = true)]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(StatsData))]
[JsonSerializable(typeof(IdeasData))]
public sealed partial class JsonShapes : JsonSerializerContext;

/// <summary>
/// Reads and writes one small file safely. It writes to a temporary file first and keeps the previous
/// version as ".bak", so a crash or power cut can't leave the user with nothing.
/// </summary>
public sealed class JsonFile<T>(string path, JsonTypeInfo<T> shape, string friendlyName = "Your data") where T : class, new()
{
    public string Path { get; } = path;

    /// <summary>Loads the file. "Problem" is a plain sentence if something had to be recovered.</summary>
    public (T Value, string? Problem) Load()
    {
        if (!File.Exists(Path) && !File.Exists(Path + ".bak")) return (new T(), null);
        if (TryRead(Path) is { } value) return (value, null);

        // Keep the damaged copy, in case someone wants to rescue it by hand.
        try { if (File.Exists(Path)) File.Copy(Path, Path + ".damaged", true); } catch (Exception e) when (IsFileTrouble(e)) { }

        var name = System.IO.Path.GetFileName(Path);
        if (TryRead(Path + ".bak") is { } backup)
            return (backup, $"{friendlyName} couldn't be read, so the last good copy was used instead. The latest change may be missing.");
        return (new T(), $"{friendlyName} couldn't be read, so Unhunch went back to a fresh start for that part. The old file is still in the data folder, named {name}.damaged.");
    }

    /// <summary>Saves the file. Returns null if all went well, otherwise a plain sentence about what went wrong.</summary>
    public string? Save(T value)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            var temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(value, shape));
            if (File.Exists(Path)) File.Replace(temp, Path, Path + ".bak", true);
            else File.Move(temp, Path);
            return null;
        }
        catch (Exception e) when (IsFileTrouble(e))
        {
            const int diskFull = unchecked((int)0x80070070);
            var why = e.HResult == diskFull ? "the disk is full. Free some space"
                : e is UnauthorizedAccessException ? "Windows didn't allow writing there. Check that the folder isn't read-only"
                : "another program may be using the file. Wait a moment";
            return $"Your changes couldn't be saved to {Path}: {why}, then try again.";
        }
    }

    private T? TryRead(string file)
    {
        try { return File.Exists(file) ? JsonSerializer.Deserialize(File.ReadAllText(file), shape) : null; }
        catch (Exception e) when (e is JsonException || IsFileTrouble(e)) { return null; }
    }

    private static bool IsFileTrouble(Exception e) => e is IOException or UnauthorizedAccessException or NotSupportedException;
}
