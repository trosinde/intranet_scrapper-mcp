using IntranetMcp.Core.Configuration;

namespace IntranetMcp.Browser;

/// <summary>Fixed values of the Edge adapter (browser-session spec).</summary>
public static class EdgeBrowser
{
    /// <summary>Playwright channel of the installed Microsoft Edge; no browser is downloaded.</summary>
    public const string Channel = "msedge";

    /// <summary>Status detail and tool error when the channel is not installed.</summary>
    public const string NotFound = "Microsoft Edge not found";

    /// <summary>Most hops (requested URL plus redirects and page navigations) one call may take.</summary>
    public const int MaxHops = 21;

    /// <summary>Viewport of the headless browser in CSS pixels.</summary>
    public const int ViewportWidth = 1280;

    public const int ViewportHeight = 800;
}

/// <summary>What <see cref="PlaywrightBrowser"/> needs from the manager.</summary>
/// <param name="ProfileDirectory">Persistent profile, <c>AppPaths.BrowserProfileDirectory</c>.</param>
/// <param name="Settings">Read on every call, so changes on the Browser page apply to the next call.</param>
/// <param name="Channel">Playwright channel; <see cref="EdgeBrowser.Channel"/> except in local browser tests.</param>
public sealed record PlaywrightBrowserOptions(string ProfileDirectory, Func<BrowserSettings> Settings, string Channel = EdgeBrowser.Channel)
{
    public TimeProvider Time { get; init; } = TimeProvider.System;
}
