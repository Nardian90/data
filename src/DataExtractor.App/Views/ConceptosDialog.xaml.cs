using System.Windows;
using System.Windows.Controls;
using DataExtractor.Core.Models;

namespace DataExtractor.App.Views;

public partial class ConceptosDialog : Window
{
    private readonly List<CatalogoItem> _todos;
    public HashSet<int> Seleccionados { get; } = new();

    /// <summary>Estilo CheckBox del tema Fluent nativo (definido en App.xaml).
    /// Se resuelve una sola vez con TryFindResource para evitar la excepción
    /// ResourceReferenceKeyNotFoundException que FindResource lanzaba cuando
    /// el recurso aún no estaba disponible (causa del cierre inesperado al
    /// pulsar «Seleccionar conceptos…»).
    /// </summary>
    private static readonly Style? EstiloCheck =
        Application.Current?.TryFindResource("Check") as Style;

    public ConceptosDialog(List<CatalogoItem> conceptos, HashSet<int> preSeleccionados)
    {
        InitializeComponent();
        _todos = conceptos ?? new List<CatalogoItem>();
        Seleccionados.UnionWith(preSeleccionados ?? new HashSet<int>());
        Pintar("");
    }

    private void Pintar(string filtro)
    {
        PanelChk.Children.Clear();
        foreach (var c in _todos)
        {
            if (!string.IsNullOrEmpty(filtro) &&
                !(c.Codigo?.Contains(filtro, StringComparison.OrdinalIgnoreCase) ?? false) &&
                !(c.Descripcion?.Contains(filtro, StringComparison.OrdinalIgnoreCase) ?? false))
                continue;
            var chk = new CheckBox
            {
                Style = EstiloCheck ?? new Style(typeof(CheckBox)),
                Content = $"{c.Codigo} — {c.Descripcion}",
                Tag = c.Id,
                IsChecked = Seleccionados.Contains(c.Id),
            };
            chk.Checked += (_, _) => Seleccionados.Add(c.Id);
            chk.Unchecked += (_, _) => Seleccionados.Remove(c.Id);
            PanelChk.Children.Add(chk);
        }
    }

    private void BuscarCambio(object sender, TextChangedEventArgs e) => Pintar(TxBuscar.Text.Trim());

    private void MarcarTodo(object sender, RoutedEventArgs e)
    {
        foreach (var c in _todos) Seleccionados.Add(c.Id);
        Pintar(TxBuscar.Text.Trim());
    }

    private void Desmarcar(object sender, RoutedEventArgs e)
    {
        Seleccionados.Clear();
        Pintar(TxBuscar.Text.Trim());
    }

    private void Aceptar(object sender, RoutedEventArgs e) { DialogResult = true; Close(); }
    private void Cerrar(object sender, RoutedEventArgs e) { DialogResult = false; Close(); }
}
