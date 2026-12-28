using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace DataExtractor.App.Controls;

/// <summary>
/// MISIÓN 013 P1 §4.3 — cuadro de búsqueda incremental contra SQL Server:
///  · debounce (300 ms) con DispatcherTimer;
///  · cancelación de la solicitud anterior cuando el usuario sigue escribiendo;
///  · resultados LIMITados (TOP N parametrizado) con indicación de truncado
///    («+n más») para no fingir una lista completa;
///  · estados de carga, sin resultados y error;
///  · teclado: ↓/↑ navega, Enter selecciona, Esc cierra el popup.
/// No bloquea la interfaz: la consulta es asíncrona y cancelable.
/// </summary>
public sealed class BusquedaIncrementalBox : ContentControl
{
    private readonly TextBox _txt = new();
    private readonly Popup _popup = new();
    private readonly ListBox _lista = new();
    private readonly TextBlock _estado = new();
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private CancellationTokenSource? _cts;
    private bool _silencio;
    private IReadOnlyList<string> _valores = Array.Empty<string>();

    /// <summary>Proveedor de resultados asincrónico (la propia consulta SQL, parametrizada y cancelable).
    /// Devuelve (página de valores limitada, total real de coincidencias) para distinguir truncado.</summary>
    public Func<string, int, CancellationToken, Task<(IReadOnlyList<string> Valores, int Total)>>? Buscar { get; set; }

    /// <summary>Número máximo de resultados por página de búsqueda (evita cargar miles).</summary>
    public int Limite { get; set; } = 50;

    /// <summary>Modo embebido (p. ej. dentro del popup de un filtro multi-selección):
    /// no abre su propio popup de resultados — el contenedor decide cómo mostrarlos
    /// (evita que un popup anidado cierre al contenedor).</summary>
    public bool PopupResultados { get; set; } = true;

    public event Action<string>? SeleccionAceptada;

    public string Texto => _txt.Text;

    public BusquedaIncrementalBox()
    {
        var raiz = new Grid();
        _txt.SetValue(AutomationProperties.NameProperty, "Búsqueda incremental");
        _txt.VerticalContentAlignment = VerticalAlignment.Center;
        _txt.TextChanged += (_, _) => { if (_silencio) return; _debounce.Stop(); _debounce.Start(); };
        _txt.KeyDown += Txt_KeyDown;
        raiz.Children.Add(_txt);

        _lista.MaxHeight = 220;
        _lista.MinWidth = 180;
        _lista.SelectionChanged += (_, _) =>
        {
            if (_lista.SelectedItem is string s)
            {
                _txt.Text = s;
                _popup.IsOpen = false;
                SeleccionAceptada?.Invoke(s);
            }
        };
        var sp = new StackPanel { Background = SystemColors.WindowBrush };
        sp.Children.Add(_lista);
        _estado.FontSize = 10.5;
        _estado.Opacity = 0.7;
        _estado.Margin = new Thickness(6, 3, 6, 3);
        sp.Children.Add(_estado);
        _popup.Child = sp;
        _popup.PlacementTarget = _txt;
        _popup.Placement = PlacementMode.Bottom;
        _popup.StaysOpen = false;

        _debounce.Tick += async (_, _) => { _debounce.Stop(); await BuscarAsync(); };
        Content = raiz;
        Focusable = false;
    }

    private void Txt_KeyDown(object sender, KeyEventArgs e)
    {
        if (!_popup.IsOpen) return;
        switch (e.Key)
        {
            case Key.Down:
                _lista.SelectedIndex = Math.Min(_lista.Items.Count - 1, _lista.SelectedIndex + 1);
                e.Handled = true;
                break;
            case Key.Up:
                _lista.SelectedIndex = Math.Max(0, _lista.SelectedIndex - 1);
                e.Handled = true;
                break;
            case Key.Escape:
                _popup.IsOpen = false;
                e.Handled = true;
                break;
            case Key.Enter:
                if (_lista.SelectedItem is string s)
                {
                    _txt.Text = s;
                    _popup.IsOpen = false;
                    SeleccionAceptada?.Invoke(s);
                }
                e.Handled = true;
                break;
        }
    }

    /// <summary>Fuerza una búsqueda inmediata con el texto actual (sin esperar el debounce).</summary>
    public Task BuscarAhoraAsync() => BuscarAsync();

    private async Task BuscarAsync()
    {
        var buscar = Buscar;
        if (buscar is null) return;
        var q = _txt.Text.Trim();

        // cancela la solicitud anterior: el usuario siguió escribiendo (misión §4.3)
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();
        var ct = _cts.Token;

        _estado.Text = "Buscando…";
        if (PopupResultados) _popup.IsOpen = true;
        try
        {
            var (valores, total) = await buscar(q, Limite, ct);
            if (ct.IsCancellationRequested) return;
            _valores = valores;
            _lista.Items.Clear();
            foreach (var v in valores) _lista.Items.Add(v);
            if (_lista.Items.Count > 0) _lista.SelectedIndex = 0;
            _estado.Text = valores.Count == 0
                ? "Sin resultados"
                : valores.Count < total ? $"{valores.Count} de {total} coincidencias (escriba más para afinar)" : $"{total} coincidencias";
        }
        catch (OperationCanceledException) { /* sustituida por una búsqueda más reciente */ }
        catch (Exception ex)
        {
            _estado.Text = "Error: " + ex.Message;
        }
    }

    /// <summary>Limpia el texto sin disparar búsqueda.</summary>
    public void Limpiar()
    {
        _debounce.Stop();
        _cts?.Cancel();
        _silencio = true; _txt.Text = ""; _silencio = false;
        _popup.IsOpen = false;
    }

    /// <summary>Fija el texto programáticamente sin disparar la búsqueda (restaurar contexto).</summary>
    public void TextoSetValueSinBuscar(string texto)
    {
        _silencio = true; _txt.Text = texto; _silencio = false;
    }

    /// <summary>Pone el foco en el cuadro de texto (al abrir el desplegable del filtro).</summary>
    public void FocusCaja() => _txt.Focus();
}
