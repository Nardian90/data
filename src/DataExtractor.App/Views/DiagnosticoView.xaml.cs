using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using DataExtractor.Platform.Runtime;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;

namespace DataExtractor.App.Views;

public partial class DiagnosticoView : UserControl
{
    public DiagnosticoView()
    {
        InitializeComponent();
        DpDesde.SelectedDate = new DateTime(2019, 6, 1);
        DpHasta.SelectedDate = DateTime.Today;
    }

    /// <summary>PR #5: proveedor del entorno; null si no hay (Real sin conexión, Demo sin activar).</summary>
    private static Core.Data.IValesProvider? Proveedor()
    {
        var st = AppState.Instance;
        if (st.Modo == ModoApp.Demo) return st.RepoDemo;
        return st.Repo;
    }

    private async void VerificarEsquema(object sender, RoutedEventArgs e)
    {
        var repo = Proveedor();
        if (repo is null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay conexión activa.", "error");
            return;
        }
        try
        {
            var tablas = await repo.GetEsquemaCheckAsync(CancellationToken.None);
            GridEsquema.ItemsSource = tablas;
            var esperadas = new HashSet<string> { "inv_documento","inv_movimiento","inv_concepto","inv_regdocum",
                "inv_documentoestado","inv_documentoalm","gen_almacen","gen_producto","gen_medida","gen_usuario",
                "inv_documentogasto","cos_centro","inv_movimientomlc","inv_documentocta","inv_movimientogasto",
                "cos_subelementogasto","cos_partida","inv_existencia","inv_existenciaalm" };
            var encontradas = tablas.Select(t => t.Tabla).ToHashSet();
            var faltan = esperadas.Except(encontradas).ToList();
            LbEsquema.Text = faltan.Count == 0
                ? $"Esquema compatible: {encontradas.Count}/19 tablas presentes."
                : $"Faltan tablas: {string.Join(", ", faltan)}";
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar(AppState.TraducirError(ex), "error");
        }
    }

    private async void VerRango(object sender, RoutedEventArgs e)
    {
        var repo = Proveedor();
        if (repo is null) return;
        try
        {
            var (min, max) = await repo.GetRangoFechasAsync(CancellationToken.None);
            LbRango.Text = min is null
                ? "No hay documentos en la base."
                : $"Documentos desde {min:dd/MM/yyyy} hasta {max:dd/MM/yyyy}.";
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar(AppState.TraducirError(ex), "error");
        }
    }

    private async void Comparar(object sender, RoutedEventArgs e)
    {
        var repo = Proveedor();
        if (repo is null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("No hay conexión activa.", "error");
            return;
        }
        var desde = DpDesde.SelectedDate ?? new DateTime(2019, 6, 1);
        var hasta = DpHasta.SelectedDate ?? DateTime.Today;

        PanelRes.Visibility = Visibility.Collapsed;
        ResError.Visibility = Visibility.Collapsed;
        GridDif.Visibility = Visibility.Collapsed;
        ProgresoAB.Visibility = Visibility.Visible;
        try
        {
            var res = await repo.GetComparacionAsync(desde, hasta, CancellationToken.None);
            if (res.ErrorVista is not null)
            {
                ResError.Text = "La vista original no pudo ejecutarse: " + res.ErrorVista +
                    " — Puede continuar usando el MODO A (histórico general).";
                ResError.Visibility = Visibility.Visible;
                return;
            }
            ResLineas.Text = $"{res.LineasExterna:N0} / {res.LineasVista:N0}";
            ResCoinc.Text = $"{res.ClavesCoincidentes:N0}";
            ResSolo.Text = $"{res.SoloEnExterna:N0} / {res.SoloEnVista:N0}";
            ResSumas.Text = $"Externa: cantidad {res.SumCantidadExterna:N2} · importe {res.SumImporteExterna:N2}\nVista:   cantidad {res.SumCantidadVista:N2} · importe {res.SumImporteVista:N2}";
            PanelRes.Visibility = Visibility.Visible;

            if (res.Diferencias.Count > 0)
            {
                GridDif.ItemsSource = res.Diferencias;
                GridDif.Visibility = Visibility.Visible;
            }
            var ok = res.SoloEnExterna == 0 && res.SoloEnVista == 0;
            ((MainWindow)Application.Current.MainWindow).Notificar(
                ok ? $"Comparación completada: {res.ClavesCoincidentes:N0} claves coinciden"
                   : $"Comparación completada con {res.SoloEnExterna + res.SoloEnVista} diferencias (ver detalle)",
                ok ? "ok" : "aviso");
        }
        catch (Exception ex)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar(AppState.TraducirError(ex), "error");
        }
        finally
        {
            ProgresoAB.Visibility = Visibility.Collapsed;
        }
    }

    private async void VerVistaB(object sender, RoutedEventArgs e)
    {
        var repo = Proveedor();
        if (repo is null) return;
        var desde = DpDesde.SelectedDate ?? new DateTime(2019, 6, 1);
        var hasta = DpHasta.SelectedDate ?? DateTime.Today;
        var (rows, error) = await repo.GetVistaBAsync(desde, hasta, 0, 200, CancellationToken.None);
        if (error is not null)
        {
            ((MainWindow)Application.Current.MainWindow).Notificar("Vista original: " + error, "error");
            return;
        }
        GridB.ItemsSource = rows;
        GridB.Visibility = Visibility.Visible;
        ((MainWindow)Application.Current.MainWindow).Notificar($"Vista original: {rows.Count} filas mostradas (referencia)");
    }
}
