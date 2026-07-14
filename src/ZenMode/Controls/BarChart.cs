using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace ZenMode.Controls;

/// <summary>
/// Simple vertical bar chart with labels underneath — renders the "focus
/// minutes per day" series on the Analytics page. Pure XAML shapes, animated
/// height on redraw, theme-aware.
/// </summary>
public sealed class BarChart : UserControl
{
    private readonly Grid _root = new();

    public BarChart()
    {
        Content = _root;
        SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) => Redraw();
        ActualThemeChanged += (_, _) => Redraw();
    }

    public static readonly DependencyProperty ValuesProperty =
        DependencyProperty.Register(nameof(Values), typeof(ObservableCollection<double>), typeof(BarChart),
            new PropertyMetadata(null, OnSeriesChanged));

    public ObservableCollection<double>? Values
    {
        get => (ObservableCollection<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public static readonly DependencyProperty LabelsProperty =
        DependencyProperty.Register(nameof(Labels), typeof(ObservableCollection<string>), typeof(BarChart),
            new PropertyMetadata(null, OnSeriesChanged));

    public ObservableCollection<string>? Labels
    {
        get => (ObservableCollection<string>?)GetValue(LabelsProperty);
        set => SetValue(LabelsProperty, value);
    }

    private static void OnSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (BarChart)d;
        if (e.OldValue is INotifyCollectionChanged old)
            old.CollectionChanged -= chart.OnCollectionChanged;
        if (e.NewValue is INotifyCollectionChanged now)
            now.CollectionChanged += chart.OnCollectionChanged;
        chart.Redraw();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) =>
        DispatcherQueue.TryEnqueue(Redraw);

    private void Redraw()
    {
        _root.Children.Clear();
        _root.ColumnDefinitions.Clear();

        if (Values is null || Values.Count == 0 || ActualHeight <= 0) return;

        var accent = Application.Current.Resources["AccentFillColorDefaultBrush"] as Brush
                     ?? new SolidColorBrush(Microsoft.UI.Colors.CornflowerBlue);
        double max = Math.Max(Values.Max(), 1);
        double chartHeight = Math.Max(ActualHeight - 34, 10); // reserve room for labels + value

        for (int i = 0; i < Values.Count; i++)
        {
            _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var cell = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Spacing = 4
            };

            double h = Math.Max(Values[i] / max * chartHeight, Values[i] > 0 ? 3 : 1);
            var bar = new Rectangle
            {
                Height = h,
                RadiusX = 3,
                RadiusY = 3,
                Fill = accent,
                Margin = new Thickness(4, 0, 4, 0),
                VerticalAlignment = VerticalAlignment.Bottom,
                Opacity = Values[i] > 0 ? 1.0 : 0.25
            };
            ToolTipService.SetToolTip(bar, $"{Values[i]:0} min");

            var label = new TextBlock
            {
                Text = Labels is not null && i < Labels.Count ? Labels[i] : string.Empty,
                FontSize = 10,
                TextAlignment = TextAlignment.Center,
                Opacity = 0.7,
                TextTrimming = TextTrimming.CharacterEllipsis
            };

            cell.Children.Add(bar);
            cell.Children.Add(label);
            Grid.SetColumn(cell, i);
            _root.Children.Add(cell);
        }
    }
}
