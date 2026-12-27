using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using DataExtractor.App.Themes;
using DataExtractor.App.Views;
using DataExtractor.Core.Data;

namespace DataExtractor.App.Services;

/// <summary>
/// MISIÓN 010 (D-009-1) — autoprueba REAL de accesibilidad UI Automation del
/// módulo Consultas. Se invoca con `DataExtractor.exe --selftest-uia-consultas`
/// (STA real) y reproduce el recorrido exigido por la misión:
///
///   1. Ventana real que hospeda el módulo Consultas en un ContentControl
///      (el mismo patrón de navegación del MainWindow).
///   2. Inspección del árbol UIA (cliente System.Windows.Automation) ANTES de
///      navegar: las 8 tarjetas deben ser Localizables por nombre, con tipo
///      ListItem, y cada una debe exponer su botón «Abrir consulta: …» con
///      patrón Invoke.
///   3. Apertura REAL de una consulta invocando el botón por UIA.
///   4. Desacople/reacople del módulo (la navegación del MainWindow cambia el
///      Content del host con la biblioteca colapsada) y vuelta con el botón
///      «← Volver a consultas» — el flujo donde la auditoría 009 midió el
///      defecto D-009-1 (DataItem sin hijos y con Nombre=ToString del VM).
///   5. Re-inspección del árbol: mismas 8/8 condiciones. El ciclo se repite
///      tres veces (estabilidad en sucesivas navegaciones).
///   6. Teclado: la primera tarjeta debe poder recibir el foco (SetFocus real
///      por UIA y propiedad IsKeyboardFocused).
///
/// No se relaja ningún criterio: si la estructura UIA degrada, el selftest
/// falla y vuelca el árbol observado como diagnóstico (selftest_uia_consultas.json
/// junto al exe o en la ruta que el smoke pase con --selftest-uia-evidencia).
/// </summary>
public static class SelftestUiaBiblioteca
{
    private const string TituloVentana = "DataExtractor — selftest UIA consultas";
    private const string NombreVolver = "← Volver a consultas";

    public static int Ejecutar()
    {
        var resultados = new List<(string id, bool ok, string detalle)>();
        var diagnostico = new List<string>();
        void Check(string id, bool ok, string detalle = "") => resultados.Add((id, ok, detalle));

        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        Window ventana = null!;
        ContentControl host = null!;
        ConsultasView vista = null!;

        // Ventana real en el hilo de UI (STA) que hospeda el módulo como hace
        // MainWindow; la parte cliente de UIA corre en otro hilo STA mientras
        // este bombea (Dispatcher.Run): los InvokePattern re-entran aquí.
        dispatcher.Invoke(() =>
        {
            ThemeManager.ApplyTheme(ThemeSettings.Load());
            host = new ContentControl { Focusable = false };
            vista = new ConsultasView();
            host.Content = vista;
            ventana = new Window
            {
                Title = TituloVentana,
                Width = 1180,
                Height = 800,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ShowActivated = true,
                Content = host,
            };
            ventana.Show();
        });

        int exit;
        var worker = new Thread(() =>
        {
            try { exit = Flujo(ventana, host, vista, Check, diagnostico); }
            catch (Exception ex)
            {
                Check("U25-FATAL", false, $"{ex.GetType().FullName}: {ex.Message}");
                exit = 1;
            }
            finally { dispatcher.BeginInvokeShutdown(DispatcherPriority.Background); }
        })
        {
            IsBackground = true,
        };
        worker.SetApartmentState(ApartmentState.STA);
        worker.Start();
        Dispatcher.Run();
        ventana.Close();

        var fallas = resultados.Where(r => !r.ok).ToList();
        var veredicto = fallas.Count == 0 ? "PASS" : "FAIL";
        var json = "{" +
            "\"veredicto\":\"" + veredicto + "\",\"verdict\":\"" + veredicto + "\"," +
            "\"total\":" + resultados.Count + ",\"ok\":" + (resultados.Count - fallas.Count) +
            ",\"fallas\":" + fallas.Count + "," +
            "\"checks\":[" + string.Join(",",
                resultados.Select(r => $"{{\"id\":\"{Escape(r.id)}\",\"ok\":{(r.ok ? "true" : "false")},\"detalle\":\"{Escape(r.detalle)}\"}}")) + "]," +
            "\"diagnostico\":[" + (diagnostico.Count == 0
                ? ""
                : string.Join(",", diagnostico.Select(d => $"\"{Escape(d)}\""))) + "]}";
        var outPath = Environment.GetCommandLineArgs()
            .SkipWhile(a => a != "--selftest-uia-evidencia")
            .Skip(1).FirstOrDefault();
        if (string.IsNullOrWhiteSpace(outPath))
            outPath = Path.Combine(Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory,
                                   "selftest_uia_consultas.json");
        try { File.WriteAllText(outPath, json); }
        catch (Exception exw) { Console.WriteLine("SELFTEST-UIA: no se pudo escribir evidencia: " + exw.Message); }

        Console.WriteLine("SELFTEST-UIA-CONSULTAS: " + veredicto +
                          $" ({resultados.Count - fallas.Count}/{resultados.Count}) → {outPath}");
        foreach (var f in fallas) Console.WriteLine("  FAIL " + f.id + ": " + f.detalle);
        return fallas.Count == 0 ? 0 : 1;
    }

    // ─────────────── Flujo UIA (hilo cliente STA) ───────────────

    private static int Flujo(Window ventana, ContentControl host, ConsultasView vista,
                              Action<string, bool, string> check, List<string> diagnostico)
    {
        var raiz = AutomationElement.RootElement;
        var ventanaUia = Esperar(() => raiz.FindFirst(TreeScope.Children, new AndCondition(
            new PropertyCondition(AutomationElement.ProcessIdProperty, Environment.ProcessId),
            new PropertyCondition(AutomationElement.NameProperty, TituloVentana))), 20_000);
        check("U25-0: ventana expuesta a UI Automation", ventanaUia != null,
              ventanaUia == null ? "la ventana no apareció en el árbol raíz en 20 s" : "");
        if (ventanaUia == null) { VolcarArbol(raiz, diagnostico); return 1; }

        // Nombres REALES de las 8 consultas del registro (nada hardcodeado).
        var nombres = ConsultaRegistro.Consultas.Select(c => c.Nombre).ToArray();
        check("U25-0b: el registro expone 8 consultas", nombres.Length == 8, $"n={nombres.Length}");

        // La lista de tarjetas debe existir como List con nombre propio.
        var lista = ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.List),
            new PropertyCondition(AutomationElement.NameProperty, "Fuentes de datos")));
        check("U25-1: la biblioteca es una lista accesible («Fuentes de datos»)", lista != null,
              lista == null ? "List 'Fuentes de datos' no encontrada" : "");
        if (lista == null) VolcarArbol(ventanaUia, diagnostico);

        // A) Estado INICIAL: 8/8 tarjetas accesibles (nombre + tipo + acción invocable).
        int iniciales = ContarTarjetas(ventanaUia, nombres, "inicial", check, diagnostico);
        check("U25-2: 8/8 tarjetas accesibles por UIA ANTES de navegar (ListItem + botón Invoke)", iniciales == 8,
              $"{iniciales}/8");
        var tecnicos = ventanaUia.FindAll(TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty,
                                  "DataExtractor.App.Views.ConsultaTarjetaVm"));
        check("U25-3: sin nombres técnicos del ViewModel en el árbol", tecnicos.Count == 0,
              $"encontrados={tecnicos.Count}");

        // B) Tres ciclos: abrir → desacople/reacople del módulo → volver → re-medir.
        for (int ciclo = 1; ciclo <= 3; ciclo++)
        {
            var btnAbrir = Esperar(() => ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.NameProperty, $"Abrir consulta: {nombres[0]}"))), 10_000);
            check($"U25-4.{ciclo}: botón de apertura de «{nombres[0]}» accesible", btnAbrir != null, "");
            if (btnAbrir == null) { VolcarArbol(ventanaUia, diagnostico); return 1; }

            ((InvokePattern)btnAbrir.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
            var btnVolver = Esperar(() => ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.NameProperty, NombreVolver))), 10_000);
            check($"U25-5.{ciclo}: la consulta abrió el espacio de trabajo (botón «Volver» presente)", btnVolver != null, "");
            if (btnVolver == null) { VolcarArbol(ventanaUia, diagnostico); return 1; }

            // Desacople/reacople del módulo: la navegación del MainWindow sustituye el
            // Content del host mientras la biblioteca queda colapsada (espacio abierto).
            ventana.Dispatcher.Invoke(() => host.Content = new TextBlock { Text = "otro módulo" });
            ventana.Dispatcher.Invoke(() => host.Content = vista);

            btnVolver = Esperar(() => ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.NameProperty, NombreVolver))), 10_000);
            check($"U25-6.{ciclo}: «Volver a consultas» accesible tras el reacople", btnVolver != null, "");
            if (btnVolver == null) { VolcarArbol(ventanaUia, diagnostico); return 1; }
            ((InvokePattern)btnVolver.GetCurrentPattern(InvokePattern.Pattern)).Invoke();

            int tras = ContarTarjetas(ventanaUia, nombres, $"tras-volver-{ciclo}", check, diagnostico);
            check($"U25-7.{ciclo}: 8/8 tarjetas accesibles por UIA TRAS volver (ciclo {ciclo})", tras == 8, $"{tras}/8");
            if (tras != 8) VolcarArbol(ventanaUia, diagnostico);
        }

        // C) Teclado: la primera tarjeta recibe el foco real (SetFocus por UIA).
        var tarjeta1 = ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
            new PropertyCondition(AutomationElement.NameProperty, nombres[0])));
        if (tarjeta1 == null)
        {
            check("U25-8: tarjeta inicial enfocable por teclado", false, "ListItem no encontrado");
            return 1;
        }
        tarjeta1.SetFocus();
        System.Threading.Thread.Sleep(400);
        bool enfocada = tarjeta1.GetCurrentPropertyValue(AutomationElement.HasKeyboardFocusProperty) is true;
        check("U25-8: navegación por teclado — la tarjeta recibe foco real (UIA SetFocus)", enfocada,
              enfocada ? "" : "IsKeyboardFocused=false tras SetFocus");

        // El veredicto lo computa el llamador con los `check` registrados.
        return 0;
    }

    /// <summary>Cuenta las tarjetas accesibles: nombre exacto + tipo ListItem +
    /// botón «Abrir consulta: …» descendiente con patrón Invoke.</summary>
    private static int ContarTarjetas(AutomationElement ventanaUia, string[] nombres, string contexto,
                                      Action<string, bool, string> check, List<string> diagnostico)
    {
        int ok = 0;
        foreach (var n in nombres)
        {
            bool tarjetaOk = false;
            var encontrados = ventanaUia.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.NameProperty, n));
            foreach (AutomationElement el in encontrados)
            {
                if (el.Current.ControlType != ControlType.ListItem) continue;
                var btn = el.FindFirst(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                    new PropertyCondition(AutomationElement.NameProperty, $"Abrir consulta: {n}")));
                if (btn?.GetCurrentPattern(InvokePattern.Pattern) is InvokePattern)
                {
                    tarjetaOk = true;
                    break;
                }
            }
            if (tarjetaOk) ok++;
            else
            {
                check($"{contexto}: tarjeta «{n}» no accesible", false,
                      "sin ListItem con ese nombre y botón de apertura invocable");
                diagnostico.Add($"{contexto}: '{n}' → encontrados por nombre={encontrados.Count}, " +
                                "ninguno es ListItem con botón Invoke");
            }
        }
        return ok;
    }

    /// <summary>Espera activa con plazo (ms) para elementos que aparecen en caliente.</summary>
    private static AutomationElement? Esperar(Func<AutomationElement?> buscar, int plazoMs)
    {
        var limite = Environment.TickCount64 + plazoMs;
        do
        {
            var el = buscar();
            if (el != null) return el;
            System.Threading.Thread.Sleep(150);
        } while (Environment.TickCount64 < limite);
        return null;
    }

    /// <summary>Volcado del árbol (vista de control) para diagnóstico en fallos.</summary>
    private static void VolcarArbol(AutomationElement raiz, List<string> diagnostico)
    {
        diagnostico.Add("=== VOLCADO UIA (vista de control, máx. 240 nodos) ===");
        int nodos = 0;
        void Recorrer(AutomationElement el, int profundidad)
        {
            if (nodos >= 240 || profundidad > 14) return;
            nodos++;
            string nombre;
            try { nombre = el.Current.Name; } catch { nombre = "?"; }
            string tipo;
            try { tipo = el.Current.ControlType.ToString(); } catch { tipo = "?"; }
            diagnostico.Add(new string(' ', Math.Min(profundidad, 12) * 2) + tipo + " «" + (nombre ?? "") + "»");
            AutomationElement hijo = TreeWalker.ControlViewWalker.GetFirstChild(el);
            while (hijo != null)
            {
                Recorrer(hijo, profundidad + 1);
                hijo = TreeWalker.ControlViewWalker.GetNextSibling(hijo);
            }
        }
        Recorrer(raiz, 0);
    }

    private static string Escape(string s) =>
        (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
}
