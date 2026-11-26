namespace ClaudeRing.Core.Tests;

using ClaudeRing.Core;

public class LiveSessionsReaderTests
{
    private static string File(int pid, string sessionId, string entrypoint = "claude-vscode", long startedAt = 1) =>
        $$"""{"pid":{{pid}},"sessionId":"{{sessionId}}","cwd":"/Users/me","startedAt":{{startedAt}},"kind":"interactive","entrypoint":"{{entrypoint}}","status":"idle"}""";

    [Fact]
    public void Missing_folder_gives_null()
    {
        using var dir = new TempDir();
        Assert.Null(new LiveSessionsReader(Path.Combine(dir.Path, "nope"), _ => true).Read());
    }

    [Fact]
    public void Reads_sessions_of_live_processes_only()
    {
        using var dir = new TempDir();
        dir.Write("111.json", File(111, "aaaa", startedAt: 5));
        dir.Write("222.json", File(222, "bbbb", "cli", 7));
        dir.Write("333.json", File(333, "dead"));

        var sessions = new LiveSessionsReader(dir.Path, pid => pid != 333).Read()!;

        Assert.Equal(["aaaa", "bbbb"], sessions.Select(s => s.SessionId).Order());
        var cli = sessions.Single(s => s.SessionId == "bbbb");
        Assert.Equal("cli", cli.Entrypoint);
        Assert.Equal(7, cli.StartedAt);
        Assert.Equal("/Users/me", cli.Cwd);
    }

    [Fact]
    public void Skips_broken_and_foreign_files()
    {
        using var dir = new TempDir();
        dir.Write("111.json", File(111, "aaaa"));
        dir.Write("222.json", "{ not json");
        dir.Write("333.json", """{"pid":333}""");
        dir.Write("444.abc.key", "secret");

        var sessions = new LiveSessionsReader(dir.Path, _ => true).Read()!;

        Assert.Equal(["aaaa"], sessions.Select(s => s.SessionId));
    }
}

public class ChatSourceMergeTests
{
    private static LiveSession Live(string id, string entrypoint = "claude-vscode", long startedAt = 1) =>
        new(id, "/Users/me", entrypoint, startedAt);

    [Fact]
    public void Without_sessions_folder_all_tabs_stay()
    {
        var tabs = new[] { new ChatTab("a", "A", "/w"), new ChatTab("b", "B", "/w") };
        Assert.Equal(tabs, ChatSource.LiveTabs(tabs, null));
    }

    [Fact]
    public void Tab_without_live_process_is_dropped()
    {
        var tabs = new[] { new ChatTab("a", "A", "/w"), new ChatTab("closed", "C", "/w") };
        var result = ChatSource.LiveTabs(tabs, [Live("a")]);
        Assert.Equal(["a"], result.Select(t => t.SessionId));
    }

    [Fact]
    public void Live_editor_session_without_tab_is_added_after_tabs_by_start_time()
    {
        var tabs = new[] { new ChatTab("a", "A", "/w") };
        var result = ChatSource.LiveTabs(tabs, [Live("new2", startedAt: 9), Live("a"), Live("new1", startedAt: 3)]);
        Assert.Equal(["a", "new1", "new2"], result.Select(t => t.SessionId));
        Assert.Equal(new ChatTab("new1", "", null), result[1]);
    }

    [Fact]
    public void Terminal_sessions_are_not_added()
    {
        var result = ChatSource.LiveTabs([], [Live("t", "cli")]);
        Assert.Empty(result);
    }
}
