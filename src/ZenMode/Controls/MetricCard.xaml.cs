using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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

    private static void OnProgressChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (MetricCard)d;
        double value = (double)e.NewValue;
        card.BarElement.Visibility = value < 0 ? Visibility.Collapsed : Visibility.Visible;
        if (value >= 0) card.BarElement.Value = value;
    }
}
