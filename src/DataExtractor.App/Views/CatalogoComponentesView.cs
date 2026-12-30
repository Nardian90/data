using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using DataExtractor.Core.Analytics;
using DataExtractor.Core.Contabilidad;
using DataExtractor.Platform.Runtime;

namespace DataExtractor.App.Views;

/// <summary>
/// MISIÓN 014 §8 — experiencia de configuración del catálogo unificado:
///  · lista de componentes (plantillas del sistema + personalizados) con tipo, estado y procedencia;
///  · crear desde plantilla o desde cero eligiendo KPI o Cuadre;
///  · editar (cuenta/prefijo, expresión de operandos, tolerancia, severidad, frecuencia, visual);
///  · duplicar, desactivar, eliminar (solo personalizados), restaurar plantilla original;
///  · previsualizar con datos reales (si hay conexión) y añadir al dashboard abierto.
/// El editor usa CONTROLES estándar (sin SQL, sin expresiones en texto libre:
/// el modelo controlado valida todo al guardar).
/// </summary>
public sealed class CatalogoComponentesView : UserControl
{
    private readonly CatalogoComponentes _catalogo = new();
    private readonly EvaluadorComponentes _evaluador = new();
    private MotorContableSql? _motorSql;
    private DatosContables? _datos;
    private readonly Action _alVolver;
    private readonly Action<ComponenteAnalitico> _alAnadirAlDashboard;
    private readonly StackPanel _lista = new();
    private readonly TextBlock _estado = new() { FontSize = 11.5, Opacity = 0.8, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) };

    public CatalogoComponentesView(Action alVolver, Action<ComponenteAnalitico> alAnadirAlDashboard)
    {
        _alVolver = alVolver;
        _alAnadirAlDashboard = alAnadirAlDashboard;
        var cs = AppState.Instance.CadenaConexionActiva;
        if (cs is { Length: > 0 }) _motorSql = new MotorContableSql(cs);
        Construir();
    }

    private void Construir()
    {
        var raiz = new Grid();
        raiz.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        raiz.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var cab = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        raiz.Children.Add(cab);
        Grid.SetRow(cab, 0);
        var btnVolver = new Button { Content = "← Volver al dashboard", Padding = new Thickness(10, 6, 10, 6), VerticalAlignment = VerticalAlignment.Center };
        btnVolver.Click += (_, _) => _alVolver();
        DockPanel.SetDock(btnVolver, Dock.Left);
        cab.Children.Add(btnVolver);
        var id = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        id.Children.Add(new TextBlock { Text = "Catálogo de componentes analíticos", FontSize = 18, FontWeight = FontWeights.SemiBold });
        id.Children.Add(new TextBlock
        {
            Text = "Un único sistema para KPI y Cuadres: plantillas predefinidas, componentes propios, edición controlada (sin SQL arbitrario) y previsualización con datos reales.",
            FontSize = 10.5, Opacity = 0.7, TextWrapping = TextWrapping.Wrap,
        });
        // MISIÓN 015 (H-28): las acciones se acoplan a la derecha ANTES del bloque de título; así el título y el
        // subtítulo ocupan el espacio restante (con ajuste de línea) en vez de correr por debajo de los botones
        // en ventanas estrechas (evidencia: captura real del runner a 1024 px de ancho).
        var acciones = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(acciones, Dock.Right);
        var btnKpi = new Button { Content = "+ KPI", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 6, 0) };
        btnKpi.SetValue(AutomationProperties.NameProperty, "Crear componente KPI desde cero");
        btnKpi.Click += (_, _) => CrearDesdeCero(TipoComponente.Kpi);
        var btnCuadre = new Button { Content = "+ Cuadre", Padding = new Thickness(10, 4, 10, 4) };
        btnCuadre.SetValue(AutomationProperties.NameProperty, "Crear componente Cuadre desde cero");
        btnCuadre.Click += (_, _) => CrearDesdeCero(TipoComponente.Cuadre);
        acciones.Children.Add(btnKpi);
        acciones.Children.Add(btnCuadre);
        cab.Children.Add(acciones);
        cab.Children.Add(id); // último hijo: rellena el resto de la fila

        var cuerpo = new StackPanel();
        cuerpo.Children.Add(_estado);
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        scroll.Content = _lista;
        cuerpo.Children.Add(scroll);
        raiz.Children.Add(cuerpo);
        Grid.SetRow(cuerpo, 1);
        Content = raiz;

        if (_motorSql is null)
            _estado.Text = "Sin conexión SQL activa: puede crear y editar componentes; la previsualización con datos requerirá conexión (no se muestran cifras ficticias).";
        Redibujar();
    }

    private void Redibujar()
    {
        _lista.Children.Clear();
        var componentes = _catalogo.Listar();
        foreach (var c in componentes)
            _lista.Children.Add(CrearTarjeta(c));
        // MISIÓN 015: los archivos que el catálogo no pudo cargar se muestran (antes desaparecían sin rastro).
        if (_catalogo.ArchivosIgnorados.Count > 0)
        {
            var aviso = new Border
            {
                Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(10, 6, 10, 6), CornerRadius = new CornerRadius(6),
                Background = TryFindResource("SystemFillColorCautionBackgroundBrush") as Brush,
                Child = new TextBlock
                {
                    Text = "Archivos no cargados (se conservan en la carpeta del catálogo): " + string.Join(" · ", _catalogo.ArchivosIgnorados),
                    FontSize = 11, TextWrapping = TextWrapping.Wrap,
                },
            };
            aviso.SetValue(AutomationProperties.NameProperty, "Aviso de archivos de componentes no cargados");
            _lista.Children.Add(aviso);
        }
    }

    private Border CrearTarjeta(ComponenteAnalitico c)
    {
        var border = new Border
        {
            Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(12), CornerRadius = new CornerRadius(8),
            Background = TryFindResource("ControlFillColorDefaultBrush") as Brush,
            BorderBrush = TryFindResource("ControlElevationBorderBrush") as Brush,
            BorderThickness = new Thickness(1),
            Opacity = c.Activo ? 1.0 : 0.55,
        };
        var sp = new StackPanel();
        border.Child = sp;

        var fila1 = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var titulo = new StackPanel();
        DockPanel.SetDock(titulo, Dock.Left);
        titulo.Children.Add(new TextBlock
        {
            Text = c.Nombre + (c.Activo ? "" : " (inactivo)"),
            FontSize = 14, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var chipTexto = c.EsSistema ? "Plantilla del sistema" : c.DerivadaDe is { Length: > 0 } ? "Personalizado (derivado)" : "Personalizado";
        titulo.Children.Add(new TextBlock
        {
            Text = (c.Tipo == TipoComponente.Kpi ? "KPI" : "Cuadre") + " · " + chipTexto + " · v" + c.Version,
            // MISIÓN 015 (H-27): AccentTextFillColorPrimary es el color del texto SOBRE el acento y resultaba
            // invisible en tema claro (evidencia: captura real del runner). El chip hereda el primer plano de la
            // ventana —que sí sigue al tema en caliente— y solo baja su opacidad, como la descripción de debajo.
            FontSize = 10, Opacity = 0.72,
        });
        fila1.Children.Add(titulo);
        sp.Children.Add(fila1);
        sp.Children.Add(new TextBlock { Text = c.Descripcion, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) });

        // resumen de configuración legible
        sp.Children.Add(new TextBlock { Text = ResumenConfig(c), FontSize = 10.5, Opacity = 0.65, Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap });

        var botones = new WrapPanel();
        void Boton(string texto, Action al, string? nombreAccesible = null)
        {
            var b = new Button { Content = texto, Padding = new Thickness(9, 3, 9, 3), FontSize = 10.5, Margin = new Thickness(0, 0, 6, 4) };
            if (nombreAccesible != null) b.SetValue(AutomationProperties.NameProperty, nombreAccesible);
            b.Click += (_, _) => al();
            botones.Children.Add(b);
        }
        Boton("Editar", () => Editar(c), $"Editar componente {c.Nombre}");
        Boton("Duplicar", () => { try { _catalogo.Guardar(c.Clonar(c.Nombre + " (copia)")); Notificar($"Componente duplicado: «{c.Nombre} (copia)»"); Redibujar(); } catch (Exception ex) { Notificar(ex.Message, "error"); } }, $"Duplicar componente {c.Nombre}");
        Boton(c.Activo ? "Desactivar" : "Activar", () =>
        {
            try
            {
                // MISIÓN 015: las plantillas del sistema nunca se desactivan (antes el indicador quedaba
                // invertido en memoria durante toda la sesión, contradiciendo el aviso).
                if (c.EsSistema) { Notificar("Las plantillas del sistema permanecen activas: duplíquela para personalizar.", "aviso"); return; }
                c.Activo = !c.Activo;
                _catalogo.Guardar(c);
                Redibujar();
            }
            catch (Exception ex) { Notificar(ex.Message, "error"); }
        }, $"{(c.Activo ? "Desactivar" : "Activar")} componente {c.Nombre}"); // MISIÓN 015: nombre de automatización único (lectores de pantalla y smoke)
        Boton("Previsualizar", () => _ = Previsualizar(c), $"Previsualizar componente {c.Nombre}");
        if (!c.EsSistema)
            Boton("Eliminar", () =>
            {
                // MISIÓN 015: acción destructiva con confirmación; el archivo se conserva renombrado (.eliminado-…).
                if (MessageBox.Show($"¿Eliminar el componente «{c.Nombre}»?\nLos dashboards que lo usen mostrarán «Componente no encontrado». El archivo se conserva en la carpeta del catálogo como .eliminado-…",
                        "Eliminar componente", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                if (_catalogo.Eliminar(c.Id)) { Notificar($"Componente «{c.Nombre}» eliminado (archivo conservado como .eliminado-…)."); Redibujar(); }
                else Notificar("No se pudo eliminar el componente.", "error");
            }, $"Eliminar componente {c.Nombre}");
        else
            Boton("Restaurar original", () => Notificar($"Plantilla «{c.Nombre}» intacta (las plantillas del sistema no se modifican: los derivados conservan su configuración)."), $"Restaurar original de {c.Nombre}");
        Boton("Añadir al dashboard", () => _alAnadirAlDashboard(c), $"Añadir al dashboard el componente {c.Nombre}");
        sp.Children.Add(botones);
        return border;
    }

    private static string ResumenConfig(ComponenteAnalitico c) => c.Tipo switch
    {
        TipoComponente.Kpi => c.CuentaKpi is null ? "sin cuenta configurada" : $"cuenta/prefijo {c.CuentaKpi.Prefijo}{(c.CuentaKpi.TodasLasSubcuentas ? "*" : "")} · visual {c.Visual}",
        _ => c.ModoCuentaIndividual
            ? $"evaluación INDIVIDUAL por cuenta {c.RangoDesde}–{c.RangoHasta} · tolerancia {c.Tolerancia:0.##} · {c.Frecuencia} · severidad {c.Severidad}"
            : string.Join(" ", (c.Expresion ?? new List<OperandoCuadre>()).Select(o => (o.Signo < 0 ? "− " : "+ ") + o.Selector.Prefijo + (o.Selector.TodasLasSubcuentas ? "*" : "")))
              + $" = 0 · tolerancia {c.Tolerancia:0.##} · {c.Frecuencia} · severidad {c.Severidad}",
    };

    private async Task Previsualizar(ComponenteAnalitico c)
    {
        if (_motorSql is null) { Notificar("La previsualización requiere conexión SQL activa.", "aviso"); return; }
        try
        {
            _datos ??= await _motorSql.CargarAsync(null, CancellationToken.None);
            var texto = c.Tipo == TipoComponente.Kpi
                ? PrevisualizarKpi(c)
                : PrevisualizarCuadre(c);
            Notificar(texto, "info");
        }
        catch (Exception ex) { Notificar("Error al previsualizar: " + ex.Message, "error"); }
    }

    private string PrevisualizarKpi(ComponenteAnalitico c)
    {
        var r = _evaluador.EvaluarKpi(c, _datos!, 2026, 11);
        return r.Error ?? $"KPI «{c.Nombre}» · 2026/11: valor {r.Valor:N2}, anterior {r.ValorAnterior:N2}, variación {r.VariacionAbsoluta:N2} ({r.VariacionPorcentual:0.##}%)";
    }

    private string PrevisualizarCuadre(ComponenteAnalitico c)
    {
        if (c.ModoCuentaIndividual)
        {
            var rs = _evaluador.EvaluarCuadreIndividual(c, _datos!, 2026, 11);
            return $"Cuadre «{c.Nombre}» · 2026/11: " + string.Join(" · ", rs.Select(x => $"{x.Cuenta} {x.Resultado.Estado} ({x.Resultado.Obtenido:N2})"));
        }
        var r = _evaluador.EvaluarCuadre(c, _datos!, 2026, 11);
        return $"Cuadre «{c.Nombre}» · 2026/11: {r.Estado} · esperado {r.Esperado:N2}, obtenido {r.Obtenido:N2}, diferencia {r.Diferencia:N2}";
    }

    private void CrearDesdeCero(TipoComponente tipo)
    {
        var c = new ComponenteAnalitico
        {
            Tipo = tipo,
            Nombre = tipo == TipoComponente.Kpi ? "KPI sin nombre" : "Cuadre sin nombre",
            Descripcion = "Componente creado desde cero.",
            CuentaKpi = tipo == TipoComponente.Kpi ? new SelectorCuenta { Prefijo = "900", TodasLasSubcuentas = true } : null,
            Expresion = tipo == TipoComponente.Cuadre ? new List<OperandoCuadre> { new() { Signo = 1, Selector = new SelectorCuenta { Prefijo = "0", TodasLasSubcuentas = true } } } : null,
        };
        Editar(c, esNuevo: true);
    }

    /// <summary>Editor controlado: propiedades según el tipo (misión §8.5–8.8). Guardar valida el modelo.</summary>
    private void Editar(ComponenteAnalitico c, bool esNuevo = false)
    {
        var esSistema = c.EsSistema;
        // MISIÓN 015: se edita SIEMPRE una copia; «Cancelar» no deja rastro en el componente vivo
        // (antes los cambios de signo, operandos, severidad o frecuencia se aplicaban al objeto en memoria).
        var trabajo = esSistema ? c.Clonar(c.Nombre + " (copia)") : c.Copiar();
        if (esSistema) Notificar("Las plantillas del sistema no se editan: se edita una COPIA derivada.", "aviso");

        var ventana = new Window
        {
            Title = (esNuevo ? "Crear componente" : "Editar componente") + " — DataExtractor",
            Width = 620, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = Application.Current.MainWindow,
            Background = TryFindResource("ApplicationBackgroundBrush") as Brush,
        };
        var sp = new StackPanel { Margin = new Thickness(16) };
        var scroll = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        ventana.Content = scroll;

        sp.Children.Add(new TextBlock { Text = "Nombre", FontSize = 11, Opacity = 0.8 });
        var txtNombre = new TextBox { Text = trabajo.Nombre, Padding = new Thickness(4, 2, 4, 2), Margin = new Thickness(0, 2, 0, 8) };
        txtNombre.SetValue(AutomationProperties.NameProperty, "Nombre del componente");
        sp.Children.Add(txtNombre);
        sp.Children.Add(new TextBlock { Text = "Descripción", FontSize = 11, Opacity = 0.8 });
        var txtDesc = new TextBox { Text = trabajo.Descripcion, Padding = new Thickness(4, 2, 4, 2), Margin = new Thickness(0, 2, 0, 8) };
        txtDesc.SetValue(AutomationProperties.NameProperty, "Descripción del componente");
        sp.Children.Add(txtDesc);

        var txtPrefijo = new TextBox();
        var chkSub = new CheckBox { Content = "todas las subcuentas", IsChecked = true, FontSize = 10.5 };
        var comboVisual = new ComboBox();
        var chkIndividual = new CheckBox { Content = "evaluar CADA cuenta general del rango por separado (misión §7.2)", FontSize = 10.5 };
        var txtDesde = new TextBox { Width = 60 }; var txtHasta = new TextBox { Width = 60 };
        var txtTolerancia = new TextBox { Width = 80, Text = "0" };
        var listaOps = new StackPanel();

        if (trabajo.Tipo == TipoComponente.Kpi)
        {
            sp.Children.Add(new TextBlock { Text = "Cuenta o prefijo que mide el KPI (regla de cálculo según su tipo contable)", FontSize = 11, Opacity = 0.8 });
            var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 8) };
            txtPrefijo = new TextBox { Width = 110, Text = trabajo.CuentaKpi?.Prefijo ?? "", Padding = new Thickness(4, 2, 4, 2) };
            txtPrefijo.SetValue(AutomationProperties.NameProperty, "Prefijo de cuenta del KPI");
            chkSub = new CheckBox { Content = "todas las subcuentas", IsChecked = trabajo.CuentaKpi?.TodasLasSubcuentas ?? true, FontSize = 10.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            fila.Children.Add(txtPrefijo); fila.Children.Add(chkSub);
            sp.Children.Add(fila);
            sp.Children.Add(new TextBlock { Text = "Visual inicial", FontSize = 11, Opacity = 0.8 });
            comboVisual = new ComboBox { Width = 180, Margin = new Thickness(0, 2, 0, 8) };
            foreach (var v in new[] { "tarjeta", "tarjeta-variacion", "linea", "barras", "columnas", "dona", "tabla", "cumplimiento" }) comboVisual.Items.Add(v);
            comboVisual.SelectedItem = string.IsNullOrEmpty(trabajo.Visual) ? "tarjeta" : trabajo.Visual;
            comboVisual.SetValue(AutomationProperties.NameProperty, "Visual del KPI");
            sp.Children.Add(comboVisual);
        }
        else
        {
            chkIndividual.IsChecked = trabajo.ModoCuentaIndividual;
            chkIndividual.SetValue(AutomationProperties.NameProperty, "Modo evaluación individual por cuenta");
            sp.Children.Add(chkIndividual);

            var modoRango = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            txtDesde = new TextBox { Width = 60, Text = trabajo.RangoDesde ?? "710", Padding = new Thickness(4, 2, 4, 2) };
            txtHasta = new TextBox { Width = 60, Text = trabajo.RangoHasta ?? "799", Padding = new Thickness(4, 2, 4, 2) };
            txtDesde.SetValue(AutomationProperties.NameProperty, "Rango desde (cuadre individual)");
            txtHasta.SetValue(AutomationProperties.NameProperty, "Rango hasta (cuadre individual)");
            modoRango.Children.Add(new TextBlock { Text = "Rango de cuentas generales", FontSize = 11, Opacity = 0.8 });
            var fr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
            fr.Children.Add(txtDesde); fr.Children.Add(new TextBlock { Text = "a", Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center });
            fr.Children.Add(txtHasta);
            modoRango.Children.Add(fr);
            sp.Children.Add(modoRango);
            modoRango.Visibility = trabajo.ModoCuentaIndividual ? Visibility.Visible : Visibility.Collapsed;


            var opsPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            opsPanel.Children.Add(new TextBlock { Text = "Expresión controlada (operandos con signo — sin SQL ni código libre)", FontSize = 11, Opacity = 0.8 });
            listaOps = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
            opsPanel.Children.Add(listaOps);
            void RedibujarOps()
            {
                listaOps.Children.Clear();
                for (int i = 0; i < trabajo.Expresion?.Count; i++)
                {
                    var op = trabajo.Expresion[i];
                    var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                    var signo = op.Signo < 0 ? "−" : "+";
                    var btnSigno = new Button { Content = signo, Width = 26, Padding = new Thickness(0, 1, 0, 1), FontSize = 12 };
                    var indice = i;
                    btnSigno.Click += (_, _) => { trabajo.Expresion[indice].Signo = -trabajo.Expresion[indice].Signo; RedibujarOps(); };
                    var txtP = new TextBox { Width = 100, Text = op.Selector.Prefijo, Padding = new Thickness(3, 1, 3, 1) };
                    txtP.LostFocus += (_, _) => trabajo.Expresion[indice].Selector.Prefijo = txtP.Text.Trim();
                    var chkS = new CheckBox { Content = "subcuentas", IsChecked = op.Selector.TodasLasSubcuentas, FontSize = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
                    chkS.Checked += (_, _) => trabajo.Expresion[indice].Selector.TodasLasSubcuentas = true;
                    chkS.Unchecked += (_, _) => trabajo.Expresion[indice].Selector.TodasLasSubcuentas = false;
                    var btnX = new Button { Content = "✕", Width = 26, Padding = new Thickness(0, 1, 0, 1), FontSize = 10 };
                    btnX.Click += (_, _) => { trabajo.Expresion.RemoveAt(indice); RedibujarOps(); };
                    fila.Children.Add(btnSigno); fila.Children.Add(txtP); fila.Children.Add(chkS); fila.Children.Add(btnX);
                    listaOps.Children.Add(fila);
                }
            }
            RedibujarOps();
            var btnMas = new Button { Content = "+ operando", Padding = new Thickness(6, 1, 6, 1), FontSize = 10.5 };
            btnMas.Click += (_, _) =>
            {
                trabajo.Expresion ??= new List<OperandoCuadre>();
                trabajo.Expresion.Add(new OperandoCuadre { Signo = 1, Selector = new SelectorCuenta { Prefijo = "0", TodasLasSubcuentas = true } });
                RedibujarOps();
            };
            opsPanel.Children.Add(btnMas);
            sp.Children.Add(opsPanel);
            opsPanel.Visibility = trabajo.ModoCuentaIndividual ? Visibility.Collapsed : Visibility.Visible;
            chkIndividual.Checked += (_, _) => { modoRango.Visibility = Visibility.Visible; opsPanel.Visibility = Visibility.Collapsed; };
            chkIndividual.Unchecked += (_, _) => { modoRango.Visibility = Visibility.Collapsed; opsPanel.Visibility = Visibility.Visible; };

            sp.Children.Add(new TextBlock { Text = "Tolerancia (0 = exacto)", FontSize = 11, Opacity = 0.8 });
            txtTolerancia.Text = trabajo.Tolerancia.ToString("0.##", CultureInfo.InvariantCulture);
            txtTolerancia.SetValue(AutomationProperties.NameProperty, "Tolerancia del cuadre");
            sp.Children.Add(txtTolerancia);
            sp.Children.Add(new TextBlock { Text = "Severidad", FontSize = 11, Opacity = 0.8, Margin = new Thickness(0, 8, 0, 2) });
            var comboSev = new ComboBox { Width = 140 };
            foreach (var s in new[] { "Informativa", "Advertencia", "Critica" }) comboSev.Items.Add(s);
            comboSev.SelectedItem = trabajo.Severidad.ToString();
            comboSev.SelectionChanged += (_, _) => trabajo.Severidad = Enum.Parse<SeveridadCuadre>((string)comboSev.SelectedItem);
            comboSev.SetValue(AutomationProperties.NameProperty, "Severidad del cuadre");
            sp.Children.Add(comboSev);
            sp.Children.Add(new TextBlock { Text = "Frecuencia", FontSize = 11, Opacity = 0.8, Margin = new Thickness(0, 8, 0, 2) });
            var comboFreq = new ComboBox { Width = 160 };
            foreach (var f in new[] { "Mensual", "AlCierreDelAnio" }) comboFreq.Items.Add(f);
            comboFreq.SelectedItem = trabajo.Frecuencia.ToString();
            comboFreq.SelectionChanged += (_, _) => trabajo.Frecuencia = Enum.Parse<FrecuenciaEvaluacion>((string)comboFreq.SelectedItem);
            comboFreq.SetValue(AutomationProperties.NameProperty, "Frecuencia del cuadre");
            sp.Children.Add(comboFreq);
        }

        var pie = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        var btnGuardar = new Button { Content = "Guardar", Padding = new Thickness(14, 5, 14, 5), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 8, 0) };
        var btnCancelar = new Button { Content = "Cancelar", Padding = new Thickness(12, 5, 12, 5) };
        pie.Children.Add(btnGuardar);
        pie.Children.Add(btnCancelar);
        sp.Children.Add(pie);

        btnGuardar.Click += (_, _) =>
        {
            trabajo.Nombre = string.IsNullOrWhiteSpace(txtNombre.Text) ? "Componente sin nombre" : txtNombre.Text.Trim();
            trabajo.Descripcion = txtDesc.Text.Trim();
            if (trabajo.Tipo == TipoComponente.Kpi)
                trabajo.CuentaKpi = new SelectorCuenta { Prefijo = txtPrefijo.Text.Trim(), TodasLasSubcuentas = chkSub.IsChecked == true };
            if (trabajo.Tipo == TipoComponente.Kpi && comboVisual.SelectedItem is string vis) trabajo.Visual = vis;
            if (trabajo.Tipo == TipoComponente.Cuadre)
            {
                trabajo.ModoCuentaIndividual = chkIndividual.IsChecked == true;
                trabajo.RangoDesde = txtDesde.Text.Trim();
                trabajo.RangoHasta = txtHasta.Text.Trim();
                var txtTol = txtTolerancia.Text.Trim();
                if (!(decimal.TryParse(txtTol, NumberStyles.Number, CultureInfo.CurrentCulture, out var tol)
                      || decimal.TryParse(txtTol, NumberStyles.Number, CultureInfo.InvariantCulture, out tol)))
                {
                    // MISIÓN 015: antes «0,5» en una cultura con coma se convertía en silencio en 0 (exacto).
                    Notificar("Tolerancia no válida: use un número (p. ej. 0,50). No se guardó nada.", "error");
                    return;
                }
                trabajo.Tolerancia = tol;
            }
            try
            {
                _catalogo.Guardar(trabajo);
                Notificar($"Componente guardado: «{trabajo.Nombre}»");
                ventana.Close();
                Redibujar();
            }
            catch (InvalidOperationException ex) { Notificar("No se pudo guardar: " + ex.Message, "error"); }
        };
        btnCancelar.Click += (_, _) => ventana.Close();
        ventana.ShowDialog();
    }

    private void Notificar(string msg, string tipo = "info") =>
        ((MainWindow)Application.Current.MainWindow).Notificar(msg, tipo);
}
