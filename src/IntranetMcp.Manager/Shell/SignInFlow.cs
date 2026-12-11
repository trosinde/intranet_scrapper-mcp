using System.Windows;
using System.Windows.Controls;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Manager.Platform;
using Microsoft.Extensions.Logging;

namespace IntranetMcp.Manager.Shell;

/// <summary>
/// "Sign in…" (browser-session spec): opens the profile visibly at the last site that needed sign-in (or the given
/// URL) and shows a small window with "Done"; Done or closing the browser window ends the sign-in.
/// </summary>
internal sealed partial class SignInFlow(PlaywrightBrowser browser, SettingsStore settings, UiDispatcher ui, ILogger<SignInFlow> logger)
{
    private Window? _done;

    public async Task StartAsync(Uri? startUrl = null)
    {
        startUrl ??= Uri.TryCreate(settings.Current.Browser.LastSignInUrl, UriKind.Absolute, out var last) ? last : null;
        try
        {
            await browser.SignInAsync(startUrl, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IntranetMcpException ex)
        {
            LogSignInFailed(logger, ex.Message);
            ui.Post(() => MessageBox.Show(ex.Message, ProductInfo.DisplayName, MessageBoxButton.OK, MessageBoxImage.Warning));
            return;
        }

        browser.StatusChanged += OnStatusChanged;
        ui.Post(ShowDoneWindow);
    }

    public Task FinishAsync() => browser.FinishSignInAsync();

    private void OnStatusChanged(object? sender, Core.Browsing.BrowserStatus status)
    {
        if (status.State != Core.Browsing.BrowserState.SigningIn)
        {
            browser.StatusChanged -= OnStatusChanged;
            ui.Post(() =>
            {
                var window = _done;
                _done = null;
                window?.Close();
            });
        }
    }

    private void ShowDoneWindow()
    {
        if (_done is not null)
        {
            _done.Activate();
            return;
        }

        var done = new Button { Content = "Done", Margin = new Thickness(0, 12, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 100 };
        done.SetResourceReference(FrameworkElement.StyleProperty, "AccentButtonStyle");
        AutomationPropertiesHelper.SetId(done, "SignInDone");
        done.Click += async (_, _) => await FinishAsync().ConfigureAwait(true);
        _done = new Window
        {
            Title = "Sign in – Intranet MCP",
            Width = 380,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            Topmost = true,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new StackPanel
            {
                Margin = new Thickness(20),
                Children =
                {
                    new TextBlock
                    {
                        TextWrapping = TextWrapping.Wrap,
                        Text = "Sign in to your sites in the browser window that just opened (multi-factor sign-in included). " +
                               "Click Done when you are finished; Intranet MCP then works invisibly again with your sign-in.",
                    },
                    done,
                },
            },
        };
        _done.Closed += async (_, _) =>
        {
            if (_done is not null)
            {
                _done = null;
                await FinishAsync().ConfigureAwait(true);
            }
        };
        _done.Show();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Sign-in window could not be opened: {Reason}")]
    private static partial void LogSignInFailed(ILogger logger, string reason);
}

internal static class AutomationPropertiesHelper
{
    public static void SetId(DependencyObject element, string id) => System.Windows.Automation.AutomationProperties.SetAutomationId(element, id);
}
