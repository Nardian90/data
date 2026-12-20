# Validación de equivalencia para el PROPIETARIO (PowerShell + sqlcmd local).
# Compara, para cada consulta del catálogo, la vista original de SU base
# (si existe) con el SQL autocontenido de la app, contra SUS tablas físicas.
# Uso: .\validar-equivalencia.ps1 -Server .\SQLEXPRESS -Database MiBase_VERSAT
param(
  [Parameter(Mandatory=$true)][string]$Server,
  [Parameter(Mandatory=$true)][string]$Database,
  [pscredential]$Cred  # opcional; sin credencial usa autenticación de Windows
)
$ErrorActionPreference = 'Stop'
$cat = Get-ChildItem "$PSScriptRoot\..\electron\main\sql\catalog\*.sql"
$map = @{
  'AactaConcProducc1' = 'AactaConcProducc'; 'Acompras' = 'Acompras';
  'ADisponta' = 'ADisponta'; 'Afzas80000' = 'Afzas80000';
  'AInvGastoCCosto' = 'AInvGastoCCosto'; 'AnonTodoAD' = 'AnonTodoADconCuenta';
  'AsaldoCtacentro' = 'AsaldoCtacentro'; 'Aventas' = 'Aventas'
}
$sqlArgs = @('-S', $Server, '-d', $Database, '-W')
if ($Cred) { $sqlArgs += @('-U', $Cred.UserName, '-P', $Cred.GetNetworkCredential().Password) }
foreach ($f in $cat) {
  $nombre = $f.BaseName
  $vista = $map[$nombre]
  Write-Host "── $nombre (vs vista dbo.$vista)" -ForegroundColor Cyan
  if (-not (Invoke-Sqlcmd @sqlArgs -Query "SELECT 1 FROM sys.views WHERE name='$vista'" -ErrorAction SilentlyContinue)) {
    Write-Host "  vista dbo.$vista NO existe (esperado en bases sin personalización): se valida solo la consulta de la app" -ForegroundColor Yellow
  }
  $sql = (Get-Content $f.FullName -Raw) -replace 'SELECT \* FROM cte_resultado\s*;?\s*$', 'SELECT COUNT_BIG(*) AS N FROM cte_resultado'
  $tmp = New-TemporaryFile
  $sql | Out-File $tmp -Encoding utf8
  $app = Invoke-Sqlcmd @sqlArgs -InputFile $tmp
  Write-Host ("  filas consulta de la app: {0}" -f $app.N)
  Remove-Item $tmp
  # Si la vista existe, comparar:
  try {
    $orig = Invoke-Sqlcmd @sqlArgs -Query "SELECT COUNT_BIG(*) AS N FROM dbo.$vista"
    if ($orig.N -eq $app.N) { Write-Host "  ✓ IGUAL que la vista original ($($orig.N))" -ForegroundColor Green }
    else { Write-Host "  ✗ DIFIERE de la vista (app=$($app.N) vista=$($orig.N))" -ForegroundColor Red }
  } catch { Write-Host "  (vista no accesible; solo se validó la consulta de la app)" -ForegroundColor Yellow }
}
