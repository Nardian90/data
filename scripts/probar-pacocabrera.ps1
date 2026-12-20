# ============================================================================
# FASE E — Prueba de conexión a la base del propietario (192.168.26.200)
# Ejecutar DESDE UNA MÁQUINA DENTRO DE LA RED DE LA EMPRESA (Windows).
# No guarda contraseñas; las pide de forma segura (Read-Host -AsSecureString
# o variable de entorno PACO_PASS). Solo ejecuta SELECT.
# ============================================================================
param(
  [string]$Server = "192.168.26.200",
  [int]$Port = 1433,
  [string]$Database = "PacoCabrera",
  [string]$User = "vrst_pub",
  [int]$TimeoutSeg = 15
)
$ErrorActionPreference = "Stop"
Write-Host "== FASE E: conexión real a $Server`:$Port / $Database ==" -ForegroundColor Cyan

# 1) Ruta TCP
$tcp = New-Object Net.Sockets.TcpClient
try {
  $t0 = Get-Date
  $tcp.Connect($Server, $Port)
  $ms = ((Get-Date) - $t0).TotalMilliseconds
  Write-Host ("✓ TCP {0}:{1} alcanzable en {2:N0} ms" -f $Server, $Port, $ms) -ForegroundColor Green
} catch {
  Write-Host ("✗ SIN RUTA TCP a {0}:{1}: {2}" -f $Server, $Port, $_.Exception.Message) -ForegroundColor Red
  Write-Host "  Compruebe: cable/VPN, firewall del servidor, TCP/IP habilitado en SQL Server Configuration Manager." -ForegroundColor Yellow
  exit 1
} finally { $tcp.Close() }

# 2) Contraseña segura (env PACO_PASS o pregunta enmascarada — nunca en claro en consola)
if ($env:PACO_PASS) {
  $pass = $env:PACO_PASS
  Write-Host "Contraseña: leída de la variable de entorno PACO_PASS" -ForegroundColor DarkGray
} else {
  $sec = Read-Host "Password del usuario $User" -AsSecureString
  $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
  $pass = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
  [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)
}

# 3) Conexión + identidad (solo lectura)
$cs = "Server=$Server,$Port;Database=$Database;User Id=$User;Password=$pass;Encrypt=False;TrustServerCertificate=True;Connect Timeout=$TimeoutSeg"
try {
  $t0 = Get-Date
  $cn = New-Object System.Data.SqlClient.SqlConnection($cs)
  $cn.Open()
  $ms = ((Get-Date) - $t0).TotalMilliseconds
  $cmd = $cn.CreateCommand()
  $cmd.CommandText = "SELECT DB_NAME() AS db, SUSER_SNAME() AS login, SYSTEM_USER AS sysuser, @@SERVERNAME AS srv, @@VERSION AS ver;"
  $r = $cmd.ExecuteReader()
  $r.Read() | Out-Null
  Write-Host ("✓ CONECTADO en {0:N0} ms" -f $ms) -ForegroundColor Green
  Write-Host ("  Servidor      : {0}" -f $r["srv"])
  Write-Host ("  Base          : {0}" -f $r["db"])
  Write-Host ("  Autenticado   : {0}" -f $r["login"])
  Write-Host ("  Versión       : {0}" -f ($r["ver"] -split "`n")[0])
  $r.Close()
  # 4) permisos de lectura efectivos (SELECT)
  $cmd2 = $cn.CreateCommand()
  $cmd2.CommandText = "SELECT COUNT(*) AS n FROM INFORMATION_SCHEMA.TABLES;"
  Write-Host ("  Tablas visibles al usuario: {0}" -f $cmd2.ExecuteScalar()) -ForegroundColor Gray
  $cn.Close()
} catch {
  Write-Host "✗ Fallo de conexión: $($_.Exception.Message)" -ForegroundColor Red
  if ($_.Exception.Message -match "18456") { Write-Host "  (usuario o contraseña incorrectos)" -ForegroundColor Yellow }
  if ($_.Exception.Message -match "4060|Cannot open") { Write-Host "  (la base no existe o sin acceso)" -ForegroundColor Yellow }
  exit 1
}
Write-Host "`nSi todo está ✓, la app DataExtractor funcionará con el perfil:" -ForegroundColor Cyan
Write-Host "  Servidor: $Server   Puerto: $Port   Catálogo: $Database   Auth: SQL   Usuario: $User"
Write-Host "  (Introduzca la contraseña en el formulario; se cifra con DPAPI al guardar)"
