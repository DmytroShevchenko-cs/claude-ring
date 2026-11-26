namespace ClaudeRing.Core;

public interface IChatSource
{
    IReadOnlyList<ChatContext> Load();
}

public sealed class ChatSource(OpenChatsReader tabs, LiveSessionsReader live, SessionInfoReader sessions, RepoFinder repos, TaskKey taskKey) : IChatSource
{
    private const string VsCodeEntrypoint = "claude-vscode";

    // Claude Code keeps one file per running process here.
    public static string LiveSessionsFolder => Path.Combine(Settings.Home, ".claude", "sessions");

    public IReadOnlyList<ChatContext> Load() =>
        LiveTabs(tabs.Read(), live.Read()).Select(tab =>
        {
            var info = sessions.Read(tab.SessionId);
            var key = taskKey.Find(info.CustomTitle, tab.Title, info.GitBranch, info.AiTitle);
            return new ChatContext(tab, info, key, key == null ? [] : repos.Find(key));
        }).ToList();

    // VS Code saves its tab list with a delay, so live processes decide which chats are open:
    // a tab without a process is closed; an editor process without a tab is a new chat.
    public static IReadOnlyList<ChatTab> LiveTabs(IReadOnlyList<ChatTab> tabs, IReadOnlyList<LiveSession>? live)
    {
        if (live == null) return tabs;
        var liveIds = live.Select(s => s.SessionId).ToHashSet();
        var tabIds = tabs.Select(t => t.SessionId).ToHashSet();
        var added = live
            .Where(s => s.Entrypoint == VsCodeEntrypoint && !tabIds.Contains(s.SessionId))
            .OrderBy(s => s.StartedAt)
            .Select(s => new ChatTab(s.SessionId, "", null));
        return OpenChatsReader.Dedupe(tabs.Where(t => liveIds.Contains(t.SessionId)).Concat(added));
    }

    public static ChatSource CreateDefault(Settings settings, IProcessRunner runner)
    {
        var home = Settings.Home;
        return new ChatSource(
            new OpenChatsReader(Path.Combine(home, "Library", "Application Support", "Code", "User"),
                Path.Combine(home, ".claude", "ide"), runner, OpenChatsReader.IsPidAlive),
            new LiveSessionsReader(LiveSessionsFolder, OpenChatsReader.IsPidAlive),
            new SessionInfoReader(Path.Combine(home, ".claude", "projects")),
            new RepoFinder(settings.RepoRoots),
            new TaskKey(settings.TaskKeyPattern));
    }
}
