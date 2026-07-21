using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace ZenMode.Controls;

/// <summary>Compact stat tile: icon, label, value and optional 0-100 progress bar.</summary>
public sealed partial class MetricCard : UserControl
{
    public MetricCard() => InitializeComponent();

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(MetricCard),
            new PropertyMetadata(string.Empty, (d, e) => ((MetricCard)d).TitleElement.Text = (string)e.NewValue));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(MetricCard),
            new PropertyMetadata(string.Empty, (d, e) => ((MetricCard)d).ValueElement.Text = (string)e.NewValue));

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(MetricCard),
            new PropertyMetadata("", (d, e) => ((MetricCard)d).IconElement.Glyph = (string)e.NewValue));

    public string Glyph
    {
        get => (string)GetValue(GlyphProperty);
        set => SetValue(GlyphProperty, value);
    }

    public static readonly DependencyProperty ProgressProperty =
        DependencyProperty.Register(nameof(Progress), typeof(double), typeof(MetricCard),
            new PropertyMetadata(-1.0, OnProgressChanged));

    /// <summary>0-100 shows the bar; negative hides it.</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    private static readonly SolidColorBrush NormalBrush = new(Windows.UI.Color.FromArgb(255, 96, 205, 255));
    private static readonly SolidColorBrush CautionBrush = new(Windows.UI.Color.FromArgb(255, 255, 185, 70));
    private static readonly SolidColorBrush CriticalBrush = new(Windows.UI.Color.FromArgb(255, 255, 99, 99));

    private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (MetricCard)d;
        double value = (double)e.NewValue;
        card.BarElement.Visibility = value < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (value < 0) return;

        card.BarElement.Value = value;
        // Colour the bar by load level so a glance at the dashboard tells you
        // what needs attention, instead of every metric looking identical.
        card.BarElement.Foreground = value switch
        {
            >= 85 => CriticalBrush,
            >= 60 => CautionBrush,
            _ => NormalBrush
        };
    }
}
