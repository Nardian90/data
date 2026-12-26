using System.Windows;
using System.Windows.Controls;

namespace DataExtractor.App.Views;

public partial class ConsultasView : UserControl
{
    /// <summary>
    /// WPF-NATIVE-FLUENT-002 (spec §7): catálogo de las consultas REALES de la
    /// base WPF. Cada entrada describe qué hace, su origen y sus parámetros.
    /// Solo «Vales de salida» tiene motor de consulta embebido en el catálogo
    /// (hospeda la MISMA ValesView que usaba la navegación, sin duplicar);
    /// las demás viven en su módulo y se abren desde aquí.
    /// </summary>
    public sealed class ConsultaInfo
    {
        public required string Id { get; init; }
        public required string Titulo { get; init; }
        public required string Categoria { get; init; }
        public required string Origen { get; init; }
        public required string OrigenLargo { get; init; }
        public required string Descripcion { get; init; }
        public required string Parametros { get; init; }
        /// <summary>Módulo de destino para las consultas sin motor embebido.</summary>
        public string? ModuloDestino { get; init; }
    }

    private readonly ValesView _vales;

    private static readonly ConsultaInfo[] CatalogoReal =
    {
        new()
        {
            Id = "vales",
            Titulo = "Vales de salida por recursos",
            Categoria = "Extracción · MODO A · ejecutable aquí",
            Origen = "SQL embebido (tablas Versat inv_*/gen_*)",
            OrigenLargo = "SELECT parametrizados sobre las tablas estándar de Versat: inv_documento, inv_movimiento, inv_concepto, inv_regdocum, inv_documentoestado, inv_documentoalm, gen_almacen, gen_producto, gen_medida, gen_usuario, inv_documentogasto, cos_centro, inv_movimientomlc. Regla de signo original cantidad × tipo × −1. Ningún objeto se instala en la base.",
            Descripcion = "Histórico completo de salidas de almacén con la regla de signo original. Filtros por fechas (último día incluido), recurso, almacén, estado, área, responsable y conceptos de salida. Indicadores de líneas, vales, recursos y totales (cantidad, CUP, MLC), paginación y exportación completa a Excel/CSV en flujo.",
            Parametros = "Fechas (desde/hasta incluido) · Recurso (código o texto) · Almacén · Estado · Área destino · Responsable · Conceptos de salida (selección múltiple; vacío = todos) · Orden por columna · Filas por página (100/200/500/1000) · Cancelación en caliente.",
            ModuloDestino = null,   // motor embebido en el catálogo
        },
        new()
        {
            Id = "comparacion",
            Titulo = "Comparación con vistas originales",
            Categoria = "Verificación · MODO B",
            Origen = "Vista empresa AInvGastoCCostoAlmacen",
            OrigenLargo = "Consulta la vista original de la empresa AInvGastoCCostoAlmacen y la compara clave a clave (fecha + nº vale + recurso + cantidad) con la extracción externa equivalente. La vista AInvGastoCCosto (agregadora) no se consulta porque contiene el nombre de base PacoCabrera incrustado y falla en bases renombradas; sus dos vistas subyacentes sí funcionan. La vista original incluye también entradas/devoluciones con signo negativo y aplica DISTINCT: las diferencias esperadas se documentan en el módulo.",
            Descripcion = "Ejecución controlada desde el módulo Diagnóstico, junto al verificador de esquema y al rango histórico. Informa líneas, coincidencias, diferencias e importes de ambas fuentes, con vista previa de las primeras 200 filas de la vista original como referencia.",
            Parametros = "Fechas (desde/hasta incluido). Requiere conexión SQL real (no disponible en modo Demo).",
            ModuloDestino = "diagnostico",
        },
        new()
        {
            Id = "diagnostico",
            Titulo = "Diagnóstico de base",
            Categoria = "Diagnóstico",
            Origen = "sql/consultas_diagnostico.sql",
            OrigenLargo = "Verificación del esquema: las 19 tablas del modelo Versat y su volumen aproximado. Rango histórico de documentos (MIN/MAX de fecha). Ejecutable solo en modo Real tras conectar.",
            Descripcion = "Comprueba que la base conectada contiene las tablas que las consultas necesitan y cuántas filas aproximadas hay, antes de ejecutar extracciones. Se abre en el módulo Diagnóstico.",
            Parametros = "Sin parámetros (requiere conexión SQL activa).",
            ModuloDestino = "diagnostico",
        },
        new()
        {
            Id = "planreal",
            Titulo = "Plan vs Real",
            Categoria = "Análisis contable",
            Origen = "Libro Excel + dbo.AsaldoCtacentro (módulo PlanReal)",
            OrigenLargo = "Comparación del plan mensual del libro contra el Real contable (dbo.AsaldoCtacentro), por área, partida y subgrupo, con exportador propio a Excel. Módulo con ViewModel y filtros dedicados.",
            Descripcion = "Resumen de plan, real y desviación por área/partida/subgrupo, selección de meses del ejercicio (el período 13 de cierre se mantiene aparte) y exportación a Excel desde el módulo Plan vs Real.",
            Parametros = "Año · Partida · Área · Meses (12 + período 13 aparte) · Paginación. Requiere el libro del plan para el ejercicio.",
            ModuloDestino = "planreal",
        },
    };

    public ConsultasView(ValesView vales)
    {
        InitializeComponent();
        _vales = vales;
        Catalogo.ItemsSource = CatalogoReal;
        // Entrada por defecto: la única consulta ejecutable dentro del catálogo.
        Catalogo.SelectedIndex = 0;
        SeleccionarConsultaVales();
    }

    private void Catalogo_Cambio(object sender, SelectionChangedEventArgs e)
    {
        if (Catalogo.SelectedItem is not ConsultaInfo info) return;
        if (info.Id == "vales")
        {
            FichaInfo.Visibility = Visibility.Collapsed;
            AreaTrabajo.Content = _vales;
            AreaTrabajo.Visibility = Visibility.Visible;
        }
        else
        {
            // Consulta que vive en su módulo: ficha descriptiva + apertura.
            AreaTrabajo.Visibility = Visibility.Collapsed;
            AreaTrabajo.Content = null;
            FichaInfo.DataContext = info;
            FichaInfo.Visibility = Visibility.Visible;
            BtnAbrirModulo.Content = info.ModuloDestino == "planreal" ? "Abrir Plan vs Real" : "Abrir Diagnóstico";
        }
    }

    /// <summary>Selección programática de la consulta de vales (accesos directos,
    /// MainWindow.NavegarVales: la entrada sigue siendo una consulta del catálogo).</summary>
    public void SeleccionarConsultaVales() => Catalogo.SelectedIndex = 0;

    private void AbrirModulo(object sender, RoutedEventArgs e)
    {
        if (Catalogo.SelectedItem is not ConsultaInfo { ModuloDestino: { } destino }) return;
        var main = (MainWindow)Application.Current.MainWindow;
        if (destino == "planreal") main.NavegarPlanReal();
        else main.NavegarDiagnostico();
    }
}
