using IntranetMcp.Core.Clients;

namespace IntranetMcp.Tests;

/// <summary>Client setup on a temporary user profile with an empty PATH, plus recorded dialogs for the page.</summary>
internal sealed class ClientFixture : IDisposable
{
    private readonly TempDir _dir = new();

    public ClientFixture()
    {
        Directory.CreateDirectory(Bin);
        Setup = SetupFor(Path.Join(Root, "Local", "IntranetMcp", "current", "IntranetMcp.exe"));
    }

    public string Root => _dir.Path;

    /// <summary>The only folder on the search path.</summary>
    public string Bin => Path.Join(Root, "bin");

    public ClientSetupService Setup { get; }

    public FakeClientDialogs Dialogs { get; } = new();

    public ClientSetupService SetupFor(string exe) =>
        new(new ClientEnvironment(Path.Join(Root, "Roaming"), Root, exe, Path.Join(Root, "Local"), Bin), new ManualTime());

    public ClientsPage Page(bool installed = true) => new(Setup, Dialogs, installed);

    public void AddCli(string name) => File.WriteAllText(Path.Join(Bin, name), "");

    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    public void Dispose() => _dir.Dispose();
}

internal sealed class FakeClientDialogs : IClientDialogs
{
    public string? Clipboard { get; private set; }

    public string? Folder { get; set; }

    public List<(string Kind, string Title, string Message)> Shown { get; } = [];

    public void CopyText(string text) => Clipboard = text;

    public void ShowInfo(string title, string message) => Shown.Add(("info", title, message));

    public void ShowError(string title, string message) => Shown.Add(("error", title, message));

    public string? PickFolder(string title) => Folder;
}
