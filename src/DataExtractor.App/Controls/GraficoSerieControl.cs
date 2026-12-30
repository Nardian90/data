using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DataExtractor.Core.Analytics;

namespace DataExtractor.App.Controls;

/// <summary>
/// MISIÓN 012 §18 — gráfico nativo WPF (columnas/líneas) para series mensuales,
/// SIN bibliotecas externas: 12 puntos, DrawingContext, ejes con ticks
/// «bonitos», tooltip emergente, selección de mes por ratón y TECLADO, y
/// representación accesible de los datos esenciales (peer propio).
/// Los puntos con estado SinRegistros/NoDisponible NO se dibujan como cero:
/// se marca su ausencia (misión §26 — no se fabrican meses con valores).
/// </summary>
public sealed class GraficoSerieControl : Control
{
    public enum TipoSerie { Columnas, Lineas }

    public static readonly DependencyProperty PuntosProperty =
        DependencyProperty.Register(nameof(Puntos), typeof(IReadOnlyList<PuntoSerie>), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty TipoProperty =
        DependencyProperty.Register(nameof(Tipo), typeof(TipoSerie), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(TipoSerie.Columnas, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty DecimalesProperty =
        DependencyProperty.Register(nameof(Decimales), typeof(int), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(2, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty EtiquetasVisiblesProperty =
        DependencyProperty.Register(nameof(EtiquetasVisibles), typeof(bool), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty UmbralMinProperty =
        DependencyProperty.Register(nameof(UmbralMin), typeof(decimal?), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty UmbralMaxProperty =
        DependencyProperty.Register(nameof(UmbralMax), typeof(decimal?), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty UmbralDentroProperty =
        DependencyProperty.Register(nameof(UmbralDentro), typeof(bool), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MesSeleccionadoProperty =
        DependencyProperty.Register(nameof(MesSeleccionado), typeof(int?), typeof(GraficoSerieControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((GraficoSerieControl)d).MesCambio()));

    public IReadOnlyList<PuntoSerie>? Puntos { get => (IReadOnlyList<PuntoSerie>?)GetValue(PuntosProperty); set => SetValue(PuntosProperty, value); }
    public TipoSerie Tipo { get => (TipoSerie)GetValue(TipoProperty); set => SetValue(TipoProperty, value); }
    public int Decimales { get => (int)GetValue(DecimalesProperty); set => SetValue(DecimalesProperty, value); }
    public bool EtiquetasVisibles { get => (bool)GetValue(EtiquetasVisiblesProperty); set => SetValue(EtiquetasVisiblesProperty, value); }
    public int? MesSeleccionado { get => (int?)GetValue(MesSeleccionadoProperty); set => SetValue(MesSeleccionadoProperty, value); }
    /// <summary>Umbrales visuales (MISIÓN 013 P2): líneas discontinuas de referencia; presentación neutra.</summary>
    public decimal? UmbralMin { get => (decimal?)GetValue(UmbralMinProperty); set => SetValue(UmbralMinProperty, value); }
    public decimal? UmbralMax { get => (decimal?)GetValue(UmbralMaxProperty); set => SetValue(UmbralMaxProperty, value); }
    public bool UmbralDentro { get => (bool)GetValue(UmbralDentroProperty); set => SetValue(UmbralDentroProperty, value); }

    /// <summary>Se dispara al confirmar la selección de un mes (doble clic o Enter/flechas+Enter).</summary>
    public event Action<int>? MesConfirmado;

    private const double MargenIzq = 62, MargenDer = 14, MargenSup = 18, MargenInf = 42, AnchoEtiqueta = 34;
    private readonly ToolTip _tooltip = new();
    private int _hover = -1;

    public GraficoSerieControl()
    {
        Focusable = true;
        Cursor = Cursors.Hand;
        Background = Brushes.Transparent;
        IsTabStop = true;
        ToolTip = _tooltip;
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var pts = Puntos;
        var fondoSec = TryFindResource("TextFillColorSecondaryBrush") as Brush ?? Brushes.Gray;
        var divisor = TryFindResource("ControlElevationBorderBrush") as Brush ?? Brushes.Gray;
        var acento = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? Brushes.DodgerBlue;
        // MISIÓN 015 (H-27): las líneas de referencia/hover se dibujan con el color de acento de fondo (visible
        // sobre el fondo del gráfico en ambos temas), no con el color de texto sobre acento.
        var acentoTexto = TryFindResource("AccentFillColorDefaultBrush") as Brush ?? acento;
        var alerta = new SolidColorBrush(Color.FromRgb(196, 43, 28)); // semántico: incidencia

        if (pts is null || pts.Count == 0)
        {
            dc.DrawText(HacerTexto("Sin datos que mostrar", 13, fondoSec), new Point(ActualWidth / 2 - 60, ActualHeight / 2));
            return;
        }

        double w = ActualWidth, h = ActualHeight;
        double areaW = w - MargenIzq - MargenDer, areaH = h - MargenSup - MargenInf;
        double paso = areaW / pts.Count;
        double anchoBarra = Math.Min(paso * 0.62, 46);

        // ── escala Y con ticks «bonitos» (1/2/5 × 10^k) ──
        var conValor = pts.Where(p => p.Valor.HasValue).Select(p => p.Valor!.Value).ToList();
        decimal vmax = conValor.Count > 0 ? conValor.Max() : 0m, vmin = conValor.Count > 0 ? conValor.Min() : 0m;
        if (vmin == vmax) { vmax = Math.Abs(vmax) < 1 ? 1 : vmax * 1.25m; vmin = 0; }
        if (vmax < 0) (vmin, vmax) = (vmax * 1.15m, 0m);
        double span = (double)vmax - (double)vmin;
        double pasoTick = NiceStep(span / 4);
        decimal y0 = Math.Max(vmin, 0m);

        double Y(decimal v) => MargenSup + areaH * (1 - ((double)v - (double)vmin) / span);
        double CX(int i) => MargenIzq + paso * (i + 0.5);

        // cuadrícula horizontal + etiquetas del eje Y
        for (double t = Math.Ceiling((double)vmin / pasoTick) * pasoTick; t <= (double)vmax + 1e-9; t += pasoTick)
        {
            var y = Y((decimal)t);
            dc.DrawLine(new Pen(divisor, 1) { DashStyle = DashStyles.Dash }, new Point(MargenIzq, y), new Point(w - MargenDer, y));
            var etq = ((decimal)t).ToString("N" + Math.Min(Decimales, 2), CultureInfo.CurrentCulture);
            dc.DrawText(HacerTexto(etq, 10, fondoSec), new Point(MargenIzq - 8 - etq.Length * 5.4, y - 7));
        }

        // eje X: nombres de mes abreviados (3 letras) + marca de selección
        var fuente = TypefaceDefault;
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            var etq = p.Etiqueta.Length > 3 ? p.Etiqueta[..3] : p.Etiqueta;
            dc.DrawText(HacerTexto(etq, 10, fondoSec), new Point(CX(i) - AnchoEtiqueta / 2 + 4, h - MargenInf + 14));
            if (p.Estado is EstadoDato.SinRegistros or EstadoDato.NoDisponible)
            {
                // ausencia explícita: marca «—» bajo el eje, nunca una barra en cero
                dc.DrawText(HacerTexto("·", 11, fondoSec), new Point(CX(i) - 2, h - MargenInf - 14));
            }
        }

        // línea base del cero
        if (vmin < 0 && vmax > 0)
            dc.DrawLine(new Pen(divisor, 1.4), new Point(MargenIzq, Y(0)), new Point(w - MargenDer, Y(0)));

        // umbrales visuales (MISIÓN 013 P2): líneas discontinuas con su valor como etiqueta.
        var colorUmbral = new SolidColorBrush(Color.FromRgb(196, 43, 28));
        colorUmbral.Freeze();
        void Umbral(decimal v)
        {
            var vD = (double)v;
            if (vD < (double)vmin - pasoTick || vD > (double)vmax + pasoTick) return; // fuera de escala: no se dibuja
            var y = Y(v);
            var pluma = new Pen(colorUmbral, 1.2) { DashStyle = DashStyles.Dot };
            dc.DrawLine(pluma, new Point(MargenIzq, y), new Point(w - MargenDer, y));
            var etq = v.ToString("N" + Math.Min(Decimales, 2), CultureInfo.CurrentCulture);
            dc.DrawText(HacerTexto(etq, 9.5, colorUmbral), new Point(w - MargenDer - etq.Length * 5.2, y - 13));
        }
        if (UmbralMin.HasValue) Umbral(UmbralMin.Value);
        if (UmbralMax.HasValue) Umbral(UmbralMax.Value);

        // ── datos ──
        var pluma = new Pen(acento, 2.2);
        var puntosLinea = new List<Point>();
        for (int i = 0; i < pts.Count; i++)
        {
            var p = pts[i];
            if (p.Valor is null) { puntosLinea.Clear(); continue; }
            var x = CX(i);
            var y = Y(p.Valor.Value);
            if (Tipo == TipoSerie.Columnas)
            {
                var yBase = Y(y0);
                var top = Math.Min(y, yBase); var alto = Math.Max(1, Math.Abs(yBase - y));
                dc.DrawRectangle(acento, null, new Rect(x - anchoBarra / 2, top, anchoBarra, alto));
            }
            else
            {
                puntosLinea.Add(new Point(x, y));
                dc.DrawEllipse(acento, null, new Point(x, y), 3.2, 3.2);
            }
            if (EtiquetasVisibles)
            {
                var etq = p.Valor.Value.ToString("N" + Decimales, CultureInfo.CurrentCulture);
                if (paso > 52)
                    dc.DrawText(HacerTexto(Compacto(etq), 9.5, fondoSec), new Point(x - etq.Length * 2.4, Math.Min(y, h - MargenInf - 4) - 14));
            }
        }
        if (Tipo == TipoSerie.Lineas && puntosLinea.Count > 1)
        {
            var figura = new PathFigure(puntosLinea[0], new[] { new PolyLineSegment(puntosLinea.Skip(1), true) }, false);
            dc.DrawGeometry(null, pluma, new PathGeometry(new[] { figura }));
        }

        // selección (mes confirmado) y hover
        if (MesSeleccionado is int sel && sel >= 1 && sel <= pts.Count)
        {
            var x = CX(sel - 1);
            dc.DrawRectangle(null, new Pen(acentoTexto, 1.6) { DashStyle = DashStyles.Dash },
                new Rect(x - paso / 2 + 1, MargenSup - 4, paso - 2, areaH + 8));
        }
        if (_hover >= 0 && _hover < pts.Count)
        {
            var bHover = acentoTexto.Clone(); bHover.Opacity = 0.55; bHover.Freeze();
            dc.DrawRectangle(null, new Pen(bHover, 1),
                new Rect(CX(_hover) - paso / 2 + 1, MargenSup - 2, paso - 2, areaH + 4));
        }
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double exp = Math.Floor(Math.Log10(raw));
        double frac = raw / Math.Pow(10, exp);
        double paso = frac switch { <= 1 => 1, <= 2 => 2, <= 5 => 5, _ => 10 };
        return paso * Math.Pow(10, exp);
    }

    private static string Compacto(string s) => s.Length > 11 ? s[..10] + "…" : s;

    private Typeface TypefaceDefault => new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private FormattedText HacerTexto(string txt, double tam, Brush color) => new(txt, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, TypefaceDefault, tam, color, 1.0);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var pts = Puntos;
        if (pts is null || pts.Count == 0) return;
        double paso = (ActualWidth - MargenIzq - MargenDer) / pts.Count;
        var x = e.GetPosition(this).X;
        if (x < MargenIzq || x > ActualWidth - MargenDer) { if (_hover != -1) { _hover = -1; _tooltip.IsOpen = false; InvalidateVisual(); } return; }
        int i = (int)((x - MargenIzq) / paso);
        if (i != _hover)
        {
            _hover = i;
            InvalidateVisual();
            var p = pts[i];
            _tooltip.PlacementTarget = this;
            _tooltip.Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse;
            string valor = p.Valor is null
                ? p.Estado == EstadoDato.SinRegistros ? "sin registros" : "sin información disponible"
                : p.Valor.Value.ToString("N" + Decimales, CultureInfo.CurrentCulture) + $" ({p.Registros} reg.)";
            _tooltip.Content = $"{p.Etiqueta}: {valor}";
            _tooltip.IsOpen = true;
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1; _tooltip.IsOpen = false; InvalidateVisual();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (_hover >= 0 && Puntos?[_hover] is { } p && p.Valor is not null)
            MesSeleccionado = p.Mes;
    }

    protected override void OnMouseDoubleClick(System.Windows.Input.MouseButtonEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (_hover >= 0 && Puntos?[_hover] is { } p && p.Valor is not null)
        { MesSeleccionado = p.Mes; MesConfirmado?.Invoke(p.Mes); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var pts = Puntos;
        if (pts is null || pts.Count == 0) return;
        int actual = MesSeleccionado ?? 0;
        switch (e.Key)
        {
            case Key.Left:
                MesSeleccionado = Math.Max(1, actual - 1); e.Handled = true; break;
            case Key.Right:
                MesSeleccionado = Math.Min(12, actual + 1); e.Handled = true; break;
            case Key.Home:
                MesSeleccionado = 1; e.Handled = true; break;
            case Key.End:
                MesSeleccionado = 12; e.Handled = true; break;
            case Key.Enter or Key.Space:
                if (MesSeleccionado is int m) { MesConfirmado?.Invoke(m); e.Handled = true; }
                break;
        }
    }

    private void MesCambio() => InvalidateVisual();

    protected override AutomationPeer OnCreateAutomationPeer() => new GraficoSeriePeer(this);

    /// <summary>Peer con los datos esenciales y la selección accesible (misión §20).</summary>
    private sealed class GraficoSeriePeer : FrameworkElementAutomationPeer, IValueProvider
    {
        private readonly GraficoSerieControl _g;
        public GraficoSeriePeer(GraficoSerieControl g) : base(g) => _g = g;
        protected override string GetClassNameCore() => "GraficoSerie";
        protected override string GetNameCore()
        {
            var pts = _g.Puntos;
            if (pts is null || pts.Count == 0) return "Gráfico sin datos";
            var conValor = pts.Where(p => p.Valor is not null).ToList();
            var suma = conValor.Sum(p => p.Valor!.Value);
            var ausentes = pts.Count - conValor.Count;
            return $"Gráfico de {(_g.Tipo == TipoSerie.Columnas ? "columnas" : "líneas")} con {conValor.Count} meses con datos y {ausentes} sin datos; " +
                   $"total {suma.ToString("N" + _g.Decimales, CultureInfo.CurrentCulture)}; " +
                   $"mes seleccionado: {(_g.MesSeleccionado is int m ? ProveedorAnaliticoSql.NombreMes(m) : "ninguno")}. " +
                   "Use flechas para mover el mes y Enter para abrir su detalle.";
        }
        public bool IsReadOnly => false;
        public string Value => _g.MesSeleccionado?.ToString() ?? "";
        public void SetValue(string valor)
        {
            if (int.TryParse(valor, out var m) && m is >= 1 and <= 12) _g.MesSeleccionado = m;
        }
    }
}
