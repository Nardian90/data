using System.Windows;
using System.Windows.Controls;

namespace DataExtractor.App.Controls;

/// <summary>
/// Diálogo de aviso/error propio de DataExtractor (PR #5).
/// WPF-NATIVE-FLUENT-002: botones, textos y ventana se estilan con el tema
/// Fluent NATIVO de WPF (Application.ThemeMode); los colores semánticos se
/// toman de los recursos Fluent (SystemFillColor*), la única fuente de
/// verdad de la apariencia. Funciona en ambos temas automáticamente.
/// </summary>
public static class AlertDialog
{
    public enum Nivel { Info, Aviso, Error }

    /// <summary>Muestra un diálogo modal con título, mensaje y botón Aceptar.</summary>
    public static void Mostrar(string titulo, string mensaje, Nivel nivel = Nivel.Info)
    {
        var owner = Application.Current?.MainWindow;

        var dlg = new Window
        {
            Owner = owner,
            Title = "DataExtractor",
            Width = 460,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
        };

        var iconKey = nivel switch
        {
            Nivel.Aviso => "Icon.Estado.Aviso",
            Nivel.Error => "Icon.Estado.Error",
            _ => "Icon.Estado.Info",
        };
        // Colores semánticos del tema Fluent NATIVO (SystemFillColor*).
        var colorKey = nivel switch
        {
            Nivel.Aviso => "SystemFillColorCautionBrush",
            Nivel.Error => "SystemFillColorCriticalBrush",
            _ => "AccentTextFillColorPrimaryBrush",
        };

        var icono = new Icon
        {
            Geometry = (System.Windows.Media.Geometry)Application.Current.FindResource(iconKey),
            Width = 22, Height = 22,
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource(colorKey),
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 0, 0),
        };
        var tbTitulo = new TextBlock
        {
            Text = titulo, FontSize = 15, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
        };
        var tbMsg = new TextBlock
        {
            Text = mensaje, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
            Foreground = (System.Windows.Media.Brush)Application.Current.FindResource("TextFillColorSecondaryBrush"),
        };
        var btn = new Button
        {
            Content = "Aceptar",
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 96,
            Margin = new Thickness(0, 18, 0, 0),
            IsCancel = true,
            IsDefault = true,
        };
        btn.Click += (_, _) => dlg.Close();

        var contenido = new Border
        {
            Padding = new Thickness(22),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            BorderBrush = (System.Windows.Media.Brush)Application.Current.FindResource("ControlStrokeColorDefaultBrush"),
            Margin = new Thickness(10),
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Auto) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(icono, 0);
        Grid.SetColumn(tbTitulo, 1);
        Grid.SetColumn(tbMsg, 1);
        Grid.SetRow(btn, 1); Grid.SetColumnSpan(btn, 2); Grid.SetColumn(btn, 0);
        grid.RowDefinitions.Add(new RowDefinition());
        grid.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(tbTitulo, 0);
        Grid.SetRow(tbMsg, 0);
        grid.Children.Add(icono);
        grid.Children.Add(tbTitulo);
        grid.Children.Add(tbMsg);
        grid.Children.Add(btn);
        Grid.SetColumnSpan(tbMsg, 1);
        icono.Margin = new Thickness(0, 2, 12, 0);
        contenido.Child = grid;
        dlg.Content = contenido;

        dlg.ShowDialog();
    }
}
