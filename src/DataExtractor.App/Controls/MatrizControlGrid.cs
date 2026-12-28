using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.Core.Analytics;

namespace DataExtractor.App.Controls;

/// <summary>
/// MISIÓN 012 §15 (KPI 3) — matriz de control de cuentas 700–731: filas = cuentas,
/// columnas = períodos, celdas con estados visuales diferenciados
/// (cero real / incidencia ≠ 0 / sin registros / sin información disponible).
/// Los importes NO se redondean antes de determinar si son cero: el estado lo
/// decide el agregado decimal exacto que llega de SQL Server.
/// Las celdas son botones planos enfocables: navegación completa por teclado.
/// </summary>
public sealed class MatrizControlGrid : ContentControl
{
    private readonly ScrollViewer _scroller = new();

    public static readonly DependencyProperty ResultadoProperty =
        DependencyProperty.Register(nameof(Resultado), typeof(ResultadoMatriz), typeof(MatrizControlGrid),
            new FrameworkPropertyMetadata(null, (d, _) => ((MatrizControlGrid)d).Reconstruir()));

    public ResultadoMatriz? Resultado { get => (ResultadoMatriz?)GetValue(ResultadoProperty); set => SetValue(ResultadoProperty, value); }
    public int Decimales { get; set; } = 2;

    /// <summary>Celda activada (clic o Enter): (cuenta, mes).</summary>
    public event Action<string, int>? CeldaActivada;

    public MatrizControlGrid()
    {
        Focusable = false;
        Content = _scroller;
    }

    private void Reconstruir()
    {
        var r = Resultado;
        if (r is null || r.Error is not null || r.Cuentas.Count == 0)
        {
            SetValue(AutomationProperties.NameProperty, r?.Error is null ? "Matriz sin datos para el ejercicio" : "Matriz con error de datos");
            _scroller.Content = new TextBlock
            {
                Text = r?.Error is not null ? "Error: " + r.Error : "Sin datos de control para el ejercicio seleccionado.",
                Margin = new Thickness(8),
                Opacity = 0.8,
                TextWrapping = TextWrapping.Wrap,
            };
            return;
        }

        SetValue(AutomationProperties.NameProperty,
            $"Matriz de control {r.Cuentas.Count} cuentas × 12 períodos, {r.Incidencias} incidencias. Use Tab para recorrer las celdas.");

        var secBrush = TryFindResource("TextFillColorSecondaryBrush") as Brush ?? Brushes.Gray;
        var fondoCelda = TryFindResource("ControlFillColorDefaultBrush") as Brush ?? Brushes.WhiteSmoke;
        var divisor = TryFindResource("ControlElevationBorderBrush") as Brush ?? Brushes.LightGray;
        var textoPrincipal = TryFindResource("TextFillColorPrimaryBrush") as Brush ?? Brushes.Black;

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60, GridUnitType.Pixel), MinWidth = 60 });
        for (int c = 0; c < 12; c++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 56 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32, GridUnitType.Pixel) });
        foreach (var _ in r.Cuentas) grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 28 });

        var cabecera = new TextBlock { Text = "Cuenta", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = secBrush, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        Grid.SetRow(cabecera, 0); Grid.SetColumn(cabecera, 0);
        grid.Children.Add(cabecera);
        for (int m = 1; m <= 12; m++)
        {
            var t = new TextBlock { Text = ProveedorAnaliticoSql.NombreMes(m)[..3], FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = secBrush, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRow(t, 0); Grid.SetColumn(t, m);
            grid.Children.Add(t);
        }

        for (int i = 0; i < r.Cuentas.Count; i++)
        {
            var fila = i + 1;
            var cta = r.Cuentas[i];
            var etq = new TextBlock { Text = cta, FontSize = 11.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(2, 0, 2, 0) };
            etq.SetValue(AutomationProperties.NameProperty, $"Cuenta {cta}");
            Grid.SetRow(etq, fila); Grid.SetColumn(etq, 0);
            grid.Children.Add(etq);

            for (int m = 1; m <= 12; m++)
            {
                r.Celdas.TryGetValue(cta + "|" + m, out var cel);
                var (fondo, colorTexto, negrita) = Apariencia(cel, fondoCelda, textoPrincipal);
                var valor = cel is null || cel.Valor is null ? Ause(cel) : Compactar(cel.Valor.Value.ToString("N" + Decimales, CultureInfo.CurrentCulture));
                var btn = new Button
                {
                    Content = new TextBlock { Text = valor, FontSize = 10.5, Foreground = colorTexto, FontWeight = negrita, ToolTip = null },
                    Background = fondo,
                    BorderBrush = divisor,
                    BorderThickness = new Thickness(0.5),
                    Focusable = true,
                    Tag = (cta, m),
                    Padding = new Thickness(1),
                    Margin = new Thickness(0.5),
                };
                btn.SetValue(AutomationProperties.NameProperty, $"Cuenta {cta}, {ProveedorAnaliticoSql.NombreMes(m)}: {Describir(cel, Decimales)}");
                btn.ToolTip = $"Cuenta {cta} · {ProveedorAnaliticoSql.NombreMes(m)}: {Describir(cel, Decimales)}";
                btn.Click += (_, _) => CeldaActivada?.Invoke(cta, m);
                Grid.SetRow(btn, fila); Grid.SetColumn(btn, m);
                grid.Children.Add(btn);
            }
        }

        _scroller.Content = grid;
        InvalidateVisual();
    }

    private static string Ause(CeldaControl? cel) => cel is { Estado: EstadoDato.NoDisponible } ? "·" : "—";

    private static string Compactar(string v) => v.Length > 9 ? v[..8] + "…" : v;

    internal static string Describir(CeldaControl? cel, int dec) => cel switch
    {
        null => "sin registros en el período",
        { Estado: EstadoDato.Cero } => $"cero real ({cel.Registros} registros)",
        { Estado: EstadoDato.Valor } => $"{cel.Valor!.Value.ToString("N" + dec, CultureInfo.CurrentCulture)} ({cel.Registros} registros) — incidencia distinta de cero",
        { Estado: EstadoDato.SinRegistros } => "sin registros en el período",
        { Estado: EstadoDato.NoDisponible } => "sin información disponible (período posterior al último dato)",
        _ => "no calculable",
    };

    private (Brush fondo, Brush texto, FontWeight peso) Apariencia(CeldaControl? cel, Brush fondoCelda, Brush textoPrincipal)
    {
        var sec = TryFindResource("TextFillColorSecondaryBrush") as Brush ?? Brushes.Gray;
        return cel switch
        {
            { Estado: EstadoDato.Cero } => (new SolidColorBrush(Color.FromArgb(26, 46, 134, 80)), textoPrincipal, FontWeights.Normal),
            { Estado: EstadoDato.Valor } => (new SolidColorBrush(Color.FromArgb(60, 196, 43, 28)), textoPrincipal, FontWeights.SemiBold),
            { Estado: EstadoDato.NoDisponible } => (new SolidColorBrush(Color.FromArgb(16, 128, 128, 128)), sec, FontWeights.Normal),
            _ => (fondoCelda, sec, FontWeights.Normal),
        };
    }
}
