using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Manager.Shell;

/// <summary>True → Collapsed, false → Visible.</summary>
internal sealed class InverseVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>
/// Visible when the value is a number above zero, a non-empty string or any other object; parameter "invert" turns
/// that around (empty-state hints).
/// </summary>
internal sealed class AnyVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var any = value switch
        {
            null => false,
            int n => n > 0,
            string s => s.Length > 0,
            _ => true,
        };
        return any ^ parameter is "invert" ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Status colours shared with the tray menu: green #107C10, yellow #E3B100, red #C42B1C, grey.</summary>
internal static class ToneBrushes
{
    public static readonly SolidColorBrush Ok = Frozen(0x10, 0x7C, 0x10, 0xFF);
    public static readonly SolidColorBrush Attention = Frozen(0xE3, 0xB1, 0x00, 0xFF);
    public static readonly SolidColorBrush Error = Frozen(0xC4, 0x2B, 0x1C, 0xFF);
    public static readonly SolidColorBrush Neutral = Frozen(0x8A, 0x8A, 0x8A, 0xFF);

    public static SolidColorBrush For(Tone tone, byte alpha = 0xFF)
    {
        var c = (tone switch
        {
            Tone.Ok => Ok,
            Tone.Attention => Attention,
            Tone.Error => Error,
            _ => Neutral,
        }).Color;
        return alpha == 0xFF ? new SolidColorBrush(c) : Frozen(c.R, c.G, c.B, alpha);
    }

    /// <summary>Allowed green, Ask yellow, Blocked red (ui-proposal README).</summary>
    public static Tone Of(AccessMode mode) => mode switch
    {
        AccessMode.Allowed => Tone.Ok,
        AccessMode.Ask => Tone.Attention,
        _ => Tone.Error,
    };

    private static SolidColorBrush Frozen(byte r, byte g, byte b, byte a)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

/// <summary>Tone or access mode → solid brush.</summary>
internal sealed class ToneBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        Tone tone => ToneBrushes.For(tone),
        AccessMode mode => ToneBrushes.For(ToneBrushes.Of(mode)),
        _ => ToneBrushes.Neutral,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Light tint of the tone as label background; readable in light and dark mode.</summary>
internal sealed class ToneBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        Tone tone => ToneBrushes.For(tone, alpha: 0x33),
        AccessMode mode => ToneBrushes.For(ToneBrushes.Of(mode), alpha: 0x33),
        _ => ToneBrushes.For(Tone.Neutral, alpha: 0x33),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>"1 call", "5 calls".</summary>
internal sealed class CallsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is 1 or 1L ? "1 call" : $"{value} calls";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
