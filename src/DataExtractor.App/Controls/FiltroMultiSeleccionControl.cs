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
using System.Windows.Media;

namespace DataExtractor.App.Controls;

/// <summary>
/// MISIÓN 013 P1 — filtro de multi-selección con búsqueda incremental:
/// botón con contador («Centro de costo: 3») que despliega un panel con
/// cuadro de búsqueda (debounce + cancelación), casillas, «Todos» y «Ninguno».
/// Los valores provienen de un proveedor asíncrono (catálogo SQL real);
/// nunca se cargan miles de opciones: la búsqueda es parametrizada y limitada.
/// Accesible por teclado: el despliegue es un botón estándar y las casillas
/// se recorren con Tab/espacio.
/// </summary>
public sealed class FiltroMultiSeleccionControl : ContentControl
{
    private readonly Button _boton = new() { Padding = new Thickness(8, 3, 8, 3) };
    private readonly Popup _popup = new() { StaysOpen = false, AllowsTransparency = true };
    private readonly BusquedaIncrementalBox _busqueda = new() { Width = 230, Margin = new Thickness(0, 0, 0, 4) };
    private readonly StackPanel _panelCasillas = new();
    private readonly HashSet<string> _seleccion = new();
    private readonly Dictionary<string, CheckBox> _casillas = new();
    private CancellationTokenSource? _ctsCarga;
    private IReadOnlyList<(string Codigo, string Descripcion)> _todos = Array.Empty<(string, string)>();

    /// <summary>Etiqueta del filtro (se muestra en el botón).</summary>
    public string Etiqueta { get; set; } = "Filtro";

    /// <summary>Proveedor del catálogo completo asíncrono (baja cardinalidad real: 59 centros).</summary>
    public Func<CancellationToken, Task<IReadOnlyList<(string Codigo, string Descripcion)>>>? CargarCatalogo { get; set; }

    /// <summary>Proveedor de búsqueda asíncrona (texto → página limitada + total).</summary>
    public Func<string, int, CancellationToken, Task<(IReadOnlyList<(string Codigo, string Descripcion)> Valores, int Total)>>? Buscar { get; set; }

    /// <summary>Selección actual (copiada).</summary>
    public IReadOnlyList<string> Seleccion => _seleccion.ToList();

    /// <summary>Se dispara al cambiar la selección (aún sin aplicar: el dashboard aplica con «Aplicar filtros»).</summary>
    public event Action? SeleccionCambio;

    public FiltroMultiSeleccionControl()
    {
        _boton.Click += (_, _) => AbrirPopup();
        Content = _boton;
        _boton.SetValue(AutomationProperties.NameProperty, "Filtro " + Etiqueta);

        var panel = new StackPanel { Background = (Brush)System.Windows.Application.Current.TryFindResource("ApplicationBackgroundBrush")!, Width = 250, Margin = new Thickness(0) };
        var borde = new Border
        {
            BorderBrush = (Brush)System.Windows.Application.Current.TryFindResource("ControlStrokeColorDefaultBrush")!,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(6),
            Child = panel,
        };
        _popup.Child = borde;
        _popup.PlacementTarget = _boton;
        _popup.Placement = PlacementMode.Bottom;

        panel.Children.Add(new TextBlock { Text = "Búsqueda", FontSize = 10.5, Opacity = 0.7, Margin = new Thickness(0, 0, 0, 2) });
        _busqueda.SetValue(AutomationProperties.NameProperty, "Búsqueda en el catálogo del filtro " + Etiqueta);
        panel.Children.Add(_busqueda);

        var botones = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
        var bTodos = new Button { Content = "Todos", Padding = new Thickness(6, 1, 6, 1), FontSize = 10.5, Margin = new Thickness(0, 0, 6, 0) };
        bTodos.Click += (_, _) => { foreach (var c in _casillas.Values) c.IsChecked = true; };
        var bNinguno = new Button { Content = "Ninguno", Padding = new Thickness(6, 1, 6, 1), FontSize = 10.5 };
        bNinguno.Click += (_, _) => { foreach (var c in _casillas.Values) c.IsChecked = false; };
        botones.Children.Add(bTodos);
        botones.Children.Add(bNinguno);
        panel.Children.Add(botones);

        var scroll = new ScrollViewer { MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.Content = _panelCasillas;
        panel.Children.Add(scroll);

        _busqueda.Buscar = BuscarInternoAsync;
        _busqueda.SeleccionAceptada += display =>
        {
            var codigo = CodigoDe(display);
            if (_casillas.TryGetValue(codigo, out var cb))
                cb.IsChecked = cb.IsChecked != true; // alterna sin duplicar selección
            else if (_todos.Any(v => v.Codigo == codigo))
            {
                // el valor existe pero no está en la página visible: se marca directamente
                if (_seleccion.Contains(codigo)) _seleccion.Remove(codigo); else _seleccion.Add(codigo);
                ActualizarBoton();
                SeleccionCambio?.Invoke();
            }
            _busqueda.Limpiar();
        };
    }

    private async Task<(IReadOnlyList<string> Valores, int Total)> BuscarInternoAsync(string q, int limite, CancellationToken ct)
    {
        if (Buscar is null) return (Array.Empty<string>(), 0);
        var (valores, total) = await Buscar(q, limite, ct);
        if (ct.IsCancellationRequested) return (Array.Empty<string>(), 0);
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(() => RedibujarCasillas(valores, total));
        return (valores.Select(ADisplay).ToList(), total);
    }

    private static string ADisplay((string Codigo, string Descripcion) v) =>
        string.IsNullOrEmpty(v.Descripcion) ? v.Codigo : $"{v.Codigo} — {v.Descripcion}";

    private static string CodigoDe(string display) => display.Contains(" — ") ? display[..display.IndexOf(" — ", StringComparison.Ordinal)] : display;

    /// <summary>Fija la selección inicial (al restaurar contexto o tras aplicar).</summary>
    public void FijarSeleccion(IEnumerable<string> valores)
    {
        _seleccion.Clear();
        foreach (var v in valores) _seleccion.Add(v);
        ActualizarBoton();
    }

    /// <summary>Marca la selección actual sobre las casillas visibles (tras cargar el catálogo o buscar).</summary>
    private void RedibujarCasillas(IReadOnlyList<(string Codigo, string Descripcion)> valores, int? totalCoincidencias)
    {
        _panelCasillas.Children.Clear();
        _casillas.Clear();
        foreach (var (codigo, desc) in valores)
        {
            var cb = new CheckBox
            {
                Content = new TextBlock { Text = string.IsNullOrEmpty(desc) ? codigo : $"{codigo} — {desc}", TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 },
                IsChecked = _seleccion.Contains(codigo),
                FontSize = 11,
                Margin = new Thickness(0, 1, 0, 1),
                Tag = codigo,
            };
            cb.SetValue(AutomationProperties.NameProperty, $"{Etiqueta} {codigo}: {(string.IsNullOrEmpty(desc) ? "" : desc)}");
            cb.Checked += (_, _) => { _seleccion.Add(codigo); ActualizarBoton(); SeleccionCambio?.Invoke(); };
            cb.Unchecked += (_, _) => { _seleccion.Remove(codigo); ActualizarBoton(); SeleccionCambio?.Invoke(); };
            _panelCasillas.Children.Add(cb);
            _casillas[codigo] = cb;
        }
        if (valores.Count == 0)
            _panelCasillas.Children.Add(new TextBlock { Text = "Sin resultados", FontSize = 10.5, Opacity = 0.7, Margin = new Thickness(2, 4, 0, 4), FontStyle = FontStyles.Italic });
        else if (totalCoincidencias.HasValue && valores.Count < totalCoincidencias.Value)
            _panelCasillas.Children.Add(new TextBlock { Text = $"Mostrando {valores.Count} de {totalCoincidencias} — escriba más para afinar", FontSize = 10, Opacity = 0.65, Margin = new Thickness(2, 4, 0, 2), FontStyle = FontStyles.Italic, TextWrapping = TextWrapping.Wrap });
    }

    private async void AbrirPopup()
    {
        _popup.IsOpen = true;
        if (_todos.Count == 0 && CargarCatalogo != null)
        {
            _ctsCarga?.Cancel(); _ctsCarga?.Dispose();
            _ctsCarga = new CancellationTokenSource();
            var ct = _ctsCarga.Token;
            try
            {
                _todos = await CargarCatalogo(ct);
                if (ct.IsCancellationRequested) return;
                RedibujarCasillas(_todos, null);
                _busqueda.TextoSetValueSinBuscar("");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _panelCasillas.Children.Clear();
                _panelCasillas.Children.Add(new TextBlock { Text = "Error al cargar el catálogo: " + ex.Message, FontSize = 10.5, Foreground = (Brush)System.Windows.Application.Current.TryFindResource("SystemFillColorCriticalBrush")!, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 4, 0, 4) });
            }
        }
        _busqueda.FocusCaja();
    }

    private void ActualizarBoton() =>
        _boton.Content = _seleccion.Count == 0
            ? $"{Etiqueta}: todos"
            : $"{Etiqueta}: {_seleccion.Count} seleccionado{(_seleccion.Count == 1 ? "" : "s")}";
}
