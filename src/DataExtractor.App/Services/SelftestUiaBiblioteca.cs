using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using DataExtractor.App.Themes;

namespace DataExtractor.App.Services;

/// <summary>
/// MISIÓN 010 (D-009-1) — autoprueba REAL de accesibilidad UI Automation del
/// módulo Consultas. Se invoca con `DataExtractor.exe --selftest-uia-consultas`
/// (STA real) y reproduce el recorrido exigido por la misión, sobre el
/// MainWindow REAL del producto (el módulo asume su host: el botón «Volver»
/// consulta Application.Current.MainWindow):
///
///   1. MainWindow real + navegación lateral real (SelectionItemPattern sobre
///      el ítem «Consultas», como haría el usuario) → biblioteca.
///   2. Inspección del árbol UIA (cliente System.Windows.Automation) ANTES de
///      navegar: las 8 tarjetas localizables por nombre, con tipo ListItem, y
///      cada una exponiendo su botón «Abrir consulta: …» con patrón Invoke.
///   3. Apertura REAL de una consulta invocando su botón por UIA.
///   4. Navegación a otro módulo y vuelta (la propia navegación del
///      MainWindow: NavModulos/Contenido, con la biblioteca colapsada) y
///      vuelta con el botón «← Volver a consultas» — el flujo donde la
///      auditoría 009 midió D-009-1 (DataItem sin hijos, Nombre=ToString VM).
///   5. Re-inspección: mismas 8/8 condiciones. El ciclo se repite tres veces.
///   6. Teclado: la primera tarjeta recibe foco real (UIA SetFocus +
///      HasKeyboardFocus).
///
/// Sin criterios relajados: si la estructura UIA degrada, el selftest falla y
/// vuelca el árbol observado como diagnóstico (selftest_uia_consultas.json
/// junto al exe, o la ruta pasada con --selftest-uia-evidencia).
/// </summary>
public static class SelftestUiaBiblioteca
{
    // Título del MainWindow en modo Real (el selftest no activa Demo: las
    // tarjetas y su exposición UIA son idénticas en ambos modos).
    private const string TituloVentana = "DataExtractor — Consultas empresariales Versat";
    private const string NombreVolver = "← Volver a consultas";

    public static int Ejecutar()
    {
        var resultados = new List<(string id, bool ok, string detalle)>();
        var diagnostico = new List<string>();
        void Check(string id, bool ok, string detalle = "") => resultados.Add((id, ok, detalle));

        Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        MainWindow main = null!;

        // MainWindow REAL en el hilo de UI (STA). La parte cliente de UIA corre en
        // otro hilo STA mientras este bombea (Dispatcher.Run): los InvokePattern y
        // SelectionItemPattern re-entran aquí de forma segura.
        dispatcher.Invoke(() =>
        {
            ThemeManager.ApplyTheme(ThemeSettings.Load());
            main = new MainWindow(new MainWindowViewModel());
            main.Show();
        });

        int exit;
        var worker = new Thread(() =>
        {
            try { exit = Flujo(main, Check, diagnostico); }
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
        main.Close();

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

    private static int Flujo(MainWindow main, Action<string, bool, string> check, List<string> diagnostico)
    {
        var raiz = AutomationElement.RootElement;
        var ventanaUia = Esperar(() => raiz.FindFirst(TreeScope.Children, new AndCondition(
            new PropertyCondition(AutomationElement.ProcessIdProperty, Environment.ProcessId),
            new PropertyCondition(AutomationElement.NameProperty, TituloVentana))), 20_000);
        check("U25-0: MainWindow expuesto a UI Automation", ventanaUia != null,
              ventanaUia == null ? "la ventana no apareció en el árbol raíz en 20 s" : "");
        if (ventanaUia == null) { VolcarArbol(raiz, diagnostico); return 1; }

        // Nombres REALES de las 8 consultas del registro (nada hardcodeado).
        var nombres = DataExtractor.Core.Data.ConsultaRegistro.Consultas.Select(c => c.Nombre).ToArray();
        check("U25-0b: el registro expone 8 consultas", nombres.Length == 8, $"n={nombres.Length}");

        // Navegación REAL del usuario a la biblioteca: seleccionar el ítem
        // «Consultas» de la barra lateral mediante UIA (SelectionItemPattern).
        var navConsultas = Esperar(() => ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem),
            new PropertyCondition(AutomationElement.NameProperty, "Consultas"))), 10_000);
        check("U25-1a: ítem de navegación «Consultas» accesible", navConsultas != null, "");
        if (navConsultas == null) { VolcarArbol(ventanaUia, diagnostico); return 1; }
        ((SelectionItemPattern)navConsultas.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        System.Threading.Thread.Sleep(500);

        // La lista de tarjetas debe existir como List con nombre propio.
        var lista = ventanaUia.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.List),
            new PropertyCondition(AutomationElement.NameProperty, "Fuentes de datos")));
        check("U25-1b: la biblioteca es una lista accesible («Fuentes de datos»)", lista != null,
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

        // B) Tres ciclos: abrir → navegar a otro módulo y volver (desacople/reacople
        //    del módulo con la biblioteca colapsada) → «Volver a consultas» → re-medir.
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

            // Navegación real del MainWindow: Inicio (desacopla el módulo con la
            // biblioteca colapsada) y vuelta a Consultas (lo reacopla). Es la misma
            // mecánica que expone NavModulos a la navegación del usuario.
            main.Dispatcher.Invoke(() => main.NavModulos.SelectedIndex = 0);   // Inicio
            main.Dispatcher.Invoke(() => main.NavModulos.SelectedIndex = 2);   // Consultas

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
              enfocada ? "" : "HasKeyboardFocus=false tras SetFocus");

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
