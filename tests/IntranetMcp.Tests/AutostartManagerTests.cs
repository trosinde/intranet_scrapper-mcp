using IntranetMcp.Core;
using IntranetMcp.Core.Autostart;

namespace IntranetMcp.Tests;

public class AutostartManagerTests
{
    private static readonly string Exe = Path.Combine(Path.GetTempPath(), "Zip Folder", "IntranetMcpManager.exe");
    private static readonly string OtherExe = Path.Combine(Path.GetTempPath(), "Moved", "IntranetMcpManager.exe");

    private readonly FakeStore _store = new();

    [Fact]
    public void Off_when_there_is_no_entry()
    {
        Assert.Equal(AutostartState.Off, new AutostartManager(_store).GetState(Exe));
    }

    [Fact]
    public void Enable_writes_the_quoted_path_of_the_actual_exe_and_the_autostart_switch()
    {
        var autostart = new AutostartManager(_store);

        autostart.Enable(Exe);

        Assert.Equal($"\"{Exe}\" --autostart", _store.Values[ProductInfo.AutostartValueName]);
        Assert.Equal(AutostartState.On, autostart.GetState(Exe));
    }

    [Fact]
    public void Disable_removes_the_entry()
    {
        var autostart = new AutostartManager(_store);
        autostart.Enable(Exe);

        autostart.Disable();

        Assert.Empty(_store.Values);
        Assert.Equal(AutostartState.Off, autostart.GetState(Exe));
    }

    [Fact]
    public void Entry_for_another_folder_is_reported_and_replaced_on_enable()
    {
        var autostart = new AutostartManager(_store);
        autostart.Enable(OtherExe);

        Assert.Equal(AutostartState.OtherLocation, autostart.GetState(Exe));

        autostart.Enable(Exe);
        Assert.Equal(AutostartState.On, autostart.GetState(Exe));
    }

    [Fact]
    public void Comparison_ignores_case_like_windows_paths()
    {
        var autostart = new AutostartManager(_store);
        autostart.Enable(Exe.ToUpperInvariant());

        Assert.Equal(AutostartState.On, autostart.GetState(Exe));
    }

    [Theory]
    [InlineData("IntranetMcpManager.exe")]
    [InlineData("")]
    public void Only_full_exe_paths_are_accepted(string path)
    {
        Assert.Throws<ArgumentException>(() => new AutostartManager(_store).Enable(path));
    }

    [Fact]
    public void Non_exe_files_are_rejected()
    {
        var script = Path.Combine(Path.GetTempPath(), "start.cmd");
        Assert.Throws<ArgumentException>(() => AutostartManager.CommandFor(script));
    }

    [Fact]
    public void Uninstall_removes_the_entry_of_the_installed_exe()
    {
        var autostart = new AutostartManager(_store);
        autostart.Enable(Exe);

        Assert.True(autostart.DisableIfPointsTo(Exe));

        Assert.Empty(_store.Values);
    }

    [Fact]
    public void Uninstall_keeps_an_entry_of_another_folder()
    {
        var autostart = new AutostartManager(_store);
        autostart.Enable(OtherExe);

        Assert.False(autostart.DisableIfPointsTo(Exe));

        Assert.Equal(AutostartState.On, autostart.GetState(OtherExe));
    }

    [Fact]
    public void Custom_value_name_is_used()
    {
        new AutostartManager(_store, "Test").Enable(Exe);

        Assert.True(_store.Values.ContainsKey("Test"));
    }

    private sealed class FakeStore : IAutostartStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? Read(string name) => Values.GetValueOrDefault(name);

        public void Write(string name, string value) => Values[name] = value;

        public void Delete(string name) => Values.Remove(name);
    }
}
