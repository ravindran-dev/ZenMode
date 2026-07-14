using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace ZenMode.Controls;

/// <summary>
/// Dependency-free live line chart. Bind <see cref="Values"/> to an
/// ObservableCollection&lt;double&gt; and it redraws (line plus soft area fill)
/// as samples arrive — used for the CPU / RAM dashboard charts.
/// </summary>
public sealed class Sparkline : UserControl
{
    private readonly Polyline _line = new() { StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
    private readonly Polygon _fill = new() { Opacity = 0.15 };

    public Sparkline()
    {
        var root = new Grid();
        root.Children.Add(_fill);
        root.Children.Add(_line);
        Content = root;

        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) =>
        {
            ApplyBrush();
            Redraw();
        };
        ActualThemeChanged += (_, _) => ApplyBrush();
    }

    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(nameof(Values), typeof(ObservableCollection<double>), typeof(Sparkline),
            new PropertyMetadata(null, OnValuesChanged));

    public ObservableCollection<double>? Values
    {
        get => (ObservableCollection<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(double), typeof(Sparkline),
            new PropertyMetadata(100.0, (d, _) => ((Sparkline)d).Redraw()));

    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    private static void OnValuesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (Sparkline)d;
        if (e.OldValue is ObservableCollection<double> old)
            old.CollectionChanged -= chart.OnCollectionChanged;
        if (e.NewValue is ObservableCollection<double> now)
            now.CollectionChanged += chart.OnCollectionChanged;
        chart.Redraw();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(Redraw);

    private void ApplyBrush()
    {
        var accent = Application.Current.Resources["AccentTextFillColorPrimaryBrush"] as Brush
                     ?? new SolidColorBrush(Microsoft.UI.Colors.CornflowerBlue);
        _line.Stroke = accent;
        _fill.Fill = accent;
    }

    private void Redraw()
    {
        double width = ActualWidth, height = ActualHeight;
        if (width <= 0 || height <= 0 || Values is null || Values.Count < 2)
        {
            _line.Points.Clear();
            _fill.Points.Clear();
            return;
        }

        var values = Values.ToArray();
        double max = Math.Max(Maximum, 1);
        double stepX = width / (values.Length - 1);

        _line.Points.Clear();
        _fill.Points.Clear();
        _fill.Points.Add(new Point(0, height));
        for (int i = 0; i < values.Length; i++)
        {
            double y = height - Math.Clamp(values[i] / max, 0, 1) * height;
            var point = new Point(i * stepX, y);
            _line.Points.Add(point);
            _fill.Points.Add(point);
        }
        _fill.Points.Add(new Point(width, height));
    }
}
