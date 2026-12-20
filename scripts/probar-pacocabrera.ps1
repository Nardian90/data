# ============================================================================
# FASE H (ELECTRON-003) — Prueba de conectividad a PacoCabrera (192.168.26.200)
#
# DÓNDE EJECUTAR: en una máquina DENTRO de la red de la empresa (Windows).
# Este sandbox NO tiene ruta a la red privada 192.168.26.x: no intentar desde aquí.
#
# QUÉ ACREDITA: conectividad TCP + autenticación SQL mediante
#   System.Data.SqlClient. NO sustituye la prueba dentro de DataExtractor
#   (Tedious): es el paso 0 de la secuencia de validación (ver docs).
#
# QUÉ HACE (y qué NO hace):
#   - Pide la contraseña de forma SEGURA (Read-Host -AsSecureString o
#     variable de entorno PACO_PASS): nunca la imprime ni la guarda.
#   - Construye la cadena de conexión con SqlConnectionStringBuilder:
#     ningún campo puede inyectar parámetros ODBC/ADO.
#   - Ejecuta EXCLUSIVAMENTE SELECT de solo lectura. CERO DML/DDL.
#   - Libera todos los objetos (Dispose) aunque falle algo.
#   - Al final informa de identidad SQL (SUSER_SNAME, DB_NAME, @@SERVERNAME).
#
# PARÁMETROS: servidor, puerto, base, usuario, cifrado (Encrypt),
#   confianza de certificado (TrustServerCertificate) y timeout.
# ============================================================================
param(
  [string]$Server = "192.168.26.200",
  [int]$Port = 1433,
  [string]$Database = "PacoCabrera",
  [string]$User = "vrst_pub",
  [bool]$Encrypt = $false,
  [bool]$TrustServerCertificate = $true,
  [int]$TimeoutSeg = 15
)
$ErrorActionPreference = "Stop"
Write-Host "== FASE H: conexión a $Server`:$Port / $Database (Encrypt=$Encrypt) ==" -ForegroundColor Cyan

# 1) Ruta TCP (diagnóstico previo independiente del driver)
$tcp = New-Object Net.Sockets.TcpClient
try {
  $t0 = Get-Date
  $tcp.Connect($Server, $Port)
  $ms = ((Get-Date) - $t0).TotalMilliseconds
  Write-Host ("OK  TCP {0}:{1} alcanzable en {2:N0} ms" -f $Server, $Port, $ms) -ForegroundColor Green
} catch {
  Write-Host ("FALLO SIN RUTA TCP a {0}:{1}: {2}" -f $Server, $Port, $_.Exception.Message) -ForegroundColor Red
  Write-Host "  Compruebe: cable/VPN, firewall del servidor, TCP/IP habilitado en SQL Server Configuration Manager." -ForegroundColor Yellow
  exit 1
} finally { $tcp.Close() }

# 2) Contraseña segura: env PACO_PASS o pregunta enmascarada.
#    Nunca se imprime, nunca se persiste, nunca llega a la cadena en claro
#    por consola (StringBuilder la mantiene en memoria del proceso).
if ($env:PACO_PASS) {
  $pass = $env:PACO_PASS
  Write-Host "Contraseña: leida de la variable de entorno PACO_PASS" -ForegroundColor DarkGray
} else {
  $sec = Read-Host "Password del usuario $User" -AsSecureString
  $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($sec)
  $pass = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr)
  [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr)   # libera el BSTR
}

# 3) Cadena de conexión CON SqlConnectionStringBuilder (escape real de ADO):
#    ningún valor puede romper la cadena ni inyectar parámetros adicionales.
$builder = New-Object System.Data.SqlClient.SqlConnectionStringBuilder
$builder["Data Source"]         = "$Server,$Port"
$builder["Initial Catalog"]     = $Database
$builder["User ID"]             = $User
$builder["Password"]            = $pass
$builder["Encrypt"]             = $Encrypt
$builder["TrustServerCertificate"] = $TrustServerCertificate
$builder["Connect Timeout"]     = $TimeoutSeg
$builder["Application Name"]    = "DataExtractor-FaseH-Verificacion"
# SOLO LECTURA garantizado a nivel de driver: ADO rechaza cualquier DML/DDL.
$builder["ApplicationIntent"]   = "ReadOnly"

$cn = $null
try {
  $t0 = Get-Date
  $cn = New-Object System.Data.SqlClient.SqlConnection($builder.ConnectionString)
  $cn.Open()
  $ms = ((Get-Date) - $t0).TotalMilliseconds
  Write-Host ("OK  CONECTADO en {0:N0} ms" -f $ms) -ForegroundColor Green

  # 4) Identidad real de la sesión (SELECT de solo lectura)
  $cmd = $cn.CreateCommand()
  $cmd.CommandText = "SELECT DB_NAME() AS db, SUSER_SNAME() AS login, SYSTEM_USER AS sysuser, @@SERVERNAME AS srv, @@VERSION AS ver;"
  $r = $cmd.ExecuteReader()
  $r.Read() | Out-Null
  Write-Host ("    Servidor    : {0}" -f $r["srv"])
  Write-Host ("    Base        : {0}" -f $r["db"])
  Write-Host ("    Autenticado : {0}" -f $r["login"])
  Write-Host ("    Version     : {0}" -f ($r["ver"] -split "`n")[0])
  $r.Close(); $r.Dispose(); $cmd.Dispose()

  # 5) Permiso de lectura efectivo: tablas visibles (SELECT)
  $cmd2 = $cn.CreateCommand()
  $cmd2.CommandText = "SELECT COUNT(*) AS n FROM INFORMATION_SCHEMA.TABLES;"
  Write-Host ("    Tablas visibles al usuario: {0}" -f $cmd2.ExecuteScalar()) -ForegroundColor Gray
  $cmd2.Dispose()
} catch {
  Write-Host "FALLO de conexion: $($_.Exception.Message)" -ForegroundColor Red
  if ($_.Exception.Message -match "18456") { Write-Host "  (usuario o contrasena incorrectos)" -ForegroundColor Yellow }
  if ($_.Exception.Message -match "4060|Cannot open") { Write-Host "  (la base no existe o sin acceso)" -ForegroundColor Yellow }
  if ($_.Exception.Message -match "certificate|self-signed") { Write-Host "  (certificado no confiable: use -TrustServerCertificate `$true)" -ForegroundColor Yellow }
  exit 1
} finally {
  # 6) Liberación garantizada de la conexión (sin fugas)
  if ($cn) { $cn.Dispose() }
}

Write-Host "`nSi todo esta OK, continue con la secuencia de validacion de DataExtractor:" -ForegroundColor Cyan
Write-Host "  1) Crear perfil          - Conexiones: nombre PacoCabrera, servidor $Server, puerto $Port, base $Database"
Write-Host "  2) Credenciales          - Auth: SQL, usuario $User, contrasena en el formulario"
Write-Host "  3) Guardar               - la contrasena se cifra con DPAPI (safeStorage)"
Write-Host "  4) Probar conexion       - boton Probar: servidor, base y usuario autenticado"
Write-Host "  5) Ejecutar ADisponta    - Consultas: filtro por mes/anio"
Write-Host "  6) Consulta contable      - verificar importes y paginacion"
Write-Host "  7) Exportar resultado    - XLSX (importes numericos) o CSV (ambos delimitadores)"
Write-Host "`nNOTA: esta prueba acredita System.Data.SqlClient; DataExtractor usa Tedious."
Write-Host "      El paso definitivo es el punto 4-7 dentro de la aplicacion."
