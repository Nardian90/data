using System.Windows;
using System.Windows.Controls;
using DataExtractor.Core.Models;

namespace DataExtractor.App.Views;

public partial class ConceptosDialog : Window
{
    private readonly List<CatalogoItem> _todos;
    public HashSet<int> Seleccionados { get; } = new();

    public ConceptosDialog(List<CatalogoItem> conceptos, HashSet<int> preSeleccionados)
    {
        InitializeComponent();
        _todos = conceptos;
        Seleccionados.UnionWith(preSeleccionados);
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
                Style = (Style)FindResource("Check"),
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
