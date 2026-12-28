using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using DataExtractor.Core.Data;
using DataExtractor.Core.Models;
using DataExtractor.Core.Services;
using DataExtractor.Platform.Runtime;
using Microsoft.Data.SqlClient;

namespace DataExtractor.App;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private string _estado = "Sin conexión";
    private string _detalle = "Configure una conexión en el módulo Conexiones";

    public string EstadoConexion
    {
        get => _estado;
        private set { _estado = value; OnPropertyChanged(); }
    }

    public string ConexionDetalle
    {
        get => _detalle;
        private set { _detalle = value; OnPropertyChanged(); }
    }

    public MainWindowViewModel()
    {
        // PR #5: los perfiles reales SOLO se cargan en modo Real (en Demo el Store
        // ni se toca: aislamiento fail-closed de la spec §3.2).
        if (AppState.Instance.Modo != ModoApp.Demo)
            AppState.Instance.CargarPerfiles();
        _estadoHandler = () => _ = RefrescarEstadoAsync();
        AppState.Instance.EstadoCambio += _estadoHandler;
    }

    /// <summary>REM-001/C6: desuscripción explícita (evita handlers vivos de VMs cerrados).</summary>
    public void Desuscribir() => AppState.Instance.EstadoCambio -= _estadoHandler;
    private Action? _estadoHandler;

    /// <summary>PR #5 / WPF-NATIVE-FLUENT-002 §6: estado fijo del entorno Demo
    /// (semántica corregida: identificado como modo, nunca como conexión).</summary>
    public void FijarEstadoDemo()
    {
        EstadoConexion = "Modo DEMO — datos sintéticos";
        ConexionDetalle = "Dataset sintético determinista (sin SQL Server)";
        OnPropertyChanged(nameof(EstadoBarra));
    }

    /// <summary>PR #5: texto de la barra de estado inferior (entorno/versión).</summary>
    public string EstadoBarra =>
        AppState.Instance.Modo == ModoApp.Demo
            ? "Entorno: DEMO — datos sintéticos no productivos · Sin conexión SQL"
            : $"Entorno: Real · {EstadoConexion}";

    public async Task RefrescarEstadoAsync()
    {
        var st = AppState.Instance;
        if (st.Modo == ModoApp.Demo) { FijarEstadoDemo(); OnPropertyChanged(nameof(EstadoBarra)); return; }
        if (st.Repo is null)
        {
            EstadoConexion = "Sin conexión";
            ConexionDetalle = "Configure una conexión en el módulo Conexiones";
            return;
        }
        EstadoConexion = "Probando…";
        try
        {
            var motor = await st.Repo.GetEngineInfoAsync(CancellationToken.None);
            st.SetMotor(motor);
            EstadoConexion = "Conectado";
            ConexionDetalle = $"{motor.Database} · {motor.ConnectedUser}";
        }
        catch (Exception)
        {
            EstadoConexion = "Error de conexión";
            ConexionDetalle = $"{st.PerfilActivo?.Server} · {st.PerfilActivo?.Database}";
        }
        OnPropertyChanged(nameof(EstadoBarra));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name ?? ""));
}
