using System.Windows;
using IntranetMcp.Core.Clients;
using IntranetMcp.Manager.Hosting;
using IntranetMcp.Manager.Shell;
using Microsoft.Win32;

namespace IntranetMcp.Manager.Pages;

/// <summary>MCP clients page; everything that needs no WPF is in <see cref="ClientsPage"/> (Core, with tests).</summary>
internal sealed class ClientsViewModel(ClientSetupService setup, ManagerEnvironment environment) : IPage
{
    public ClientsPage Page { get; } = new(setup, new ClientDialogs(), environment.IsInstalled);

    public void OnShown() => Page.Refresh();
}

/// <summary>Clipboard, message boxes and folder dialog for the MCP clients page.</summary>
internal sealed class ClientDialogs : IClientDialogs
{
    public void CopyText(string text) => PageSupport.Copy(text);

    public void ShowInfo(string title, string message) => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) => MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public string? PickFolder(string title)
    {
        var dialog = new OpenFolderDialog { Title = title };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }
}
