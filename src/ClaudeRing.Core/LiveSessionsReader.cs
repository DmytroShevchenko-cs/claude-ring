namespace ClaudeRing.Core;

using System.Text.Json;

// A running Claude Code process, from ~/.claude/sessions/<pid>.json.
public sealed record LiveSession(string SessionId, string? Cwd, string? Entrypoint, long StartedAt);

// Claude Code writes one file per running process and removes it when the process ends,
// so this list changes as soon as a chat is opened or closed.
public sealed class LiveSessionsReader(string sessionsDir, Func<int, bool> isPidAlive)
{
    // Null when the folder does not exist (an older Claude Code): then nothing is known about live chats.
    public IReadOnlyList<LiveSession>? Read()
    {
        if (!Directory.Exists(sessionsDir)) return null;
        var result = new List<LiveSession>();
        try
        {
            foreach (var file in Directory.EnumerateFiles(sessionsDir, "*.json"))
                if (ReadFile(file) is { } session) result.Add(session);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return result;
    }

    private LiveSession? ReadFile(string file)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("pid", out var pid) || pid.ValueKind != JsonValueKind.Number || !pid.TryGetInt32(out var pidValue)
                || Str(root, "sessionId") is not { } id
                || !isPidAlive(pidValue)) return null;
            var startedAt = root.TryGetProperty("startedAt", out var s) && s.ValueKind == JsonValueKind.Number && s.TryGetInt64(out var v) ? v : 0;
            return new LiveSession(id, Str(root, "cwd"), Str(root, "entrypoint"), startedAt);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
}
