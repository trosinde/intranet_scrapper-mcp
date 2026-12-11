using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Threading;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Manager.Approvals;

/// <summary>View only; the countdown ticks once a second. Closing the window without an answer denies.</summary>
internal sealed partial class ApprovalWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _answered;

    public ApprovalWindow(ApprovalViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        InitializeComponent();
        DataContext = viewModel;
        ViewModel = viewModel;
        viewModel.Closed += (_, _) =>
        {
            _answered = true;
            Close();
        };
        _timer.Tick += (_, _) => viewModel.Tick();
        _timer.Start();
    }

    public ApprovalViewModel ViewModel { get; }

    /// <summary>Closes without answering (the prompt was settled elsewhere).</summary>
    public void CloseSettled()
    {
        _answered = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        _timer.Stop();
        if (!_answered)
        {
            _answered = true;
            ViewModel.DenyOnClose();
        }

        base.OnClosing(e);
    }
}

/// <summary>Scope → "Site: wiki.example.local".</summary>
internal sealed class ScopeTextConverter : IValueConverter
{
    public static ScopeTextConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is RuleScope scope ? ApprovalViewModel.ScopeText(scope) : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
