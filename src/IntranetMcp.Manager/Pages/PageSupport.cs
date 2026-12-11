using System.Diagnostics;
using System.Windows;
using IntranetMcp.Core;
using IntranetMcp.Core.Hosting;

namespace IntranetMcp.Manager.Pages;

/// <summary>A coloured label: text plus tone (pill template).</summary>
internal sealed record Pill(string Text, Tone Tone);

internal static class PageSupport
{
    public static void Copy(string text) => Clipboard.SetText(text);

    public static bool Confirm(string question) =>
        MessageBox.Show(question, ProductInfo.DisplayName, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public static void Open(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    public static string Ago(DateTimeOffset time, DateTimeOffset now)
    {
        var age = now - time;
        return age.TotalMinutes < 1 ? "just now"
            : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min ago"
            : age.TotalDays < 1 ? $"{(int)age.TotalHours} h ago"
            : $"{(int)age.TotalDays} d ago";
    }
}
