using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Clients;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Pages;

/// <summary>One client card.</summary>
internal sealed record ClientCard(ClientState State, string ExePath, string Snippet, string Prompt, string PromptTarget)
{
    public string Name => State.Name;

    public bool Moved => State.PointsElsewhere(ExePath);

    public Pill Pill => State.Problem is not null ? new Pill("Config file not readable", Tone.Error)
        : Moved ? new Pill("Program folder moved – register again", Tone.Attention)
        : State.IsConfigured ? new Pill("Registered", Tone.Ok)
        : new Pill("Not registered", Tone.Neutral);

    public string RegisterText => Moved ? "Register again" : State.IsConfigured ? "Register again" : "Register";

    public string Detail => State.Problem ?? State.ConfigPath ?? string.Empty;
}

/// <summary>MCP clients page (client-setup spec): detect, register, remove, copy snippet and prompt.</summary>
internal sealed partial class ClientsViewModel(ClientSetupService setup, StatusService status) : ObservableObject, IPage
{
    public ObservableCollection<ClientCard> Cards { get; } = [];

    public string ExePath => setup.ExePath;

    public static IReadOnlyList<string> TryIt => ClientSetupService.TryIt;

    public StatusService Status => status;

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    public void OnShown() => Load();

    [RelayCommand]
    private void Register(ClientCard? card)
    {
        if (card is null)
        {
            return;
        }

        try
        {
            var result = setup.Register(card.State.Kind);
            Message = $"{card.Name}: registered in {result.Path}" + (result.BackupPath is null ? "." : $"; backup {Path.GetFileName(result.BackupPath)}.") +
                $" Restart {card.Name} to load the server.";
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException)
        {
            Message = $"{card.Name}: {ex.Message} The file was not changed.";
        }

        Load();
    }

    [RelayCommand]
    private void Remove(ClientCard? card)
    {
        if (card is null || !PageSupport.Confirm($"Remove Intranet MCP from {card.Name}?"))
        {
            return;
        }

        try
        {
            var result = setup.RemoveEntry(card.State.Kind);
            Message = result is null ? $"{card.Name}: nothing to remove." : $"{card.Name}: removed; backup {Path.GetFileName(result.BackupPath)}.";
        }
        catch (Exception ex) when (ex is ClientConfigException or IOException or UnauthorizedAccessException)
        {
            Message = $"{card.Name}: {ex.Message} The file was not changed.";
        }

        Load();
    }

    [RelayCommand]
    private void CopySnippet(ClientCard? card)
    {
        if (card is not null)
        {
            PageSupport.Copy(card.Snippet);
            Message = "Copied.";
        }
    }

    [RelayCommand]
    private void CopyPrompt(ClientCard? card)
    {
        if (card is not null)
        {
            PageSupport.Copy(card.Prompt);
            Message = $"Prompt copied. {card.PromptTarget}.";
        }
    }

    private void Load()
    {
        Cards.Clear();
        foreach (var state in setup.DetectAll())
        {
            Cards.Add(new ClientCard(state, setup.ExePath, setup.Snippet(state.Kind), setup.Prompt(state.Kind), ClientSetupService.PromptTarget(state.Kind)));
        }
    }
}
