# Smoke de aceptación WPF con UI Automation real (REPAIR-006, Fase C).
# Ejecuta el DataExtractor.exe publicado, lo encuentra por PID, inspecciona su
# árbol UIA y comprueba los controles reales derivados del XAML (Fase B).
# Sin credenciales SQL, sin libro, perfil limpio LOCALAPPDATA temporal.
# Diseñado para winapp CLI v0.8.0; cada verificación es independiente y deja
# evidencia aunque falle (exit code distinto por aserción fallida).
# NOTA ENCODING: este archivo es UTF-8 CON BOM; PowerShell 5.1 lo requiere para
# que los literales acentuados lleguen intactos a winapp (run 2: mojibake en 3 aserciones).
$ErrorActionPreference = 'Continue'
$exitCode = 0
function Fail([string]$msg) {
    Write-Output "ASSERT-FAIL: $msg"
    Script:exitCode = 1
}
function Ok([string]$msg) { Write-Output "ASSERT-OK:   $msg" }

# ─────────── 1. Publicar el ejecutable (C2) ───────────
Write-Output "=== [1] publish win-x64 (Release, config del .csproj) ==="
dotnet publish src/DataExtractor.App -c Release -r win-x64 -o "$PWD\publish" *> artifacts_publish.log
if (-not (Test-Path "publish\DataExtractor.exe")) { Fail "publish no produjo DataExtractor.exe"; exit 1 }
$exe = Get-Item "publish\DataExtractor.exe"
$sha256 = (Get-FileHash "publish\DataExtractor.exe" -Algorithm SHA256).Hash
$sizeMB = [math]::Round($exe.Length / 1MB, 1)
Ok "publish OK: DataExtractor.exe ${sizeMB} MB, SHA-256=$sha256"
"SHA256=$sha256" | Out-File artifacts_publish.txt -Encoding utf8
"SizeBytes=$($exe.Length)" | Out-File artifacts_publish.txt -Append -Encoding utf8
"ExeLastWrite=$($exe.LastWriteTime)" | Out-File artifacts_publish.txt -Append -Encoding utf8

# ─────────── 2. Perfil limpio aislado (C3) ───────────
Write-Output "=== [2] perfil limpio LOCALAPPDATA temporal ==="
$labAppData = "$PWD\_lab_appdata"
if (Test-Path $labAppData) { Remove-Item $labAppData -Recurse -Force }
New-Item -ItemType Directory -Force -Path $labAppData | Out-Null
Ok "LOCALAPPDATA limpio: $labAppData (sin connections.json ni logs previos)"

# ─────────── 3. Arrancar el proceso (C3.1-C3.9) ───────────
Write-Output "=== [3] arranque del proceso (45s max) ==="
$psi = New-Object System.Diagnostics.ProcessStartInfo
$psi.FileName = "$PWD\publish\DataExtractor.exe"
$psi.WorkingDirectory = "$PWD\publish"
$psi.UseShellExecute = $false
$psi.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
$proc = [System.Diagnostics.Process]::Start($psi)
# capturar stdout/stderr del proceso (excepciones no controladas llegan aquí)
Start-Sleep -Seconds 12
$proc.Refresh()
if ($proc.HasExited) { Fail "proceso murió durante el arranque (exit=$($proc.ExitCode))"; exit 1 }
Ok "proceso vivo: PID=$($proc.Id)"

$hwnd = [IntPtr]::Zero
for ($i = 0; $i -lt 10; $i++) {
    $proc.Refresh()
    if ($proc.MainWindowTitle -and $proc.MainWindowHandle -ne 0) { $hwnd = $proc.MainWindowHandle; break }
    Start-Sleep -Seconds 2
}
$proc.Refresh()
"pid=$($proc.Id)" | Out-File artifacts_arranque.txt -Encoding utf8
"hwnd=$($proc.MainWindowHandle)" | Out-File artifacts_arranque.txt -Append -Encoding utf8
"title=$($proc.MainWindowTitle)" | Out-File artifacts_arranque.txt -Append -Encoding utf8
if ($hwnd -eq [IntPtr]::Zero) {
    Fail "MainWindowHandle == 0 tras 20s (proceso vivo pero sin ventana: WPF no dibujó)"
} else {
    Ok "MainWindowHandle=$hwnd título='$($proc.MainWindowTitle)'"
    # aserción C5: el título EXACTO derivado del XAML (MainWindow.xaml Title=...)
    if ($proc.MainWindowTitle -eq 'DataExtractor — Consultas empresariales Versat') {
        Ok "título exacto == XAML: 'DataExtractor — Consultas empresariales Versat'"
    } else { Fail "título no coincide con el XAML: '$($proc.MainWindowTitle)'" }
}

# ─────────── 4. Verificación UIA con winapp ui (C4/C5) ───────────
Write-Output "=== [4] UIA: winapp ui sobre PID $($proc.Id) ==="
$pid_ = $proc.Id
$env:WINAPP_UI_WORKFLOW_ID = [guid]::NewGuid().ToString()
$u8 = [System.Text.Encoding]::UTF8

function AssertSearch([string]$texto, [string]$archivo) {
    # buscar con winapp ui search; exit 0 si hay match (los search devuelven 0 con matches)
    $out = & winapp ui search $texto -a $pid_ --quiet 2>&1
    $code = $LASTEXITCODE
    ($out | Out-String) | Out-File $archivo -Append -Encoding utf8
    if ($code -eq 0) { Ok "UIA search '$texto': presente" }
    else { Fail "UIA search '$texto': NO encontrado (exit=$code)" }
}

if (Get-Command winapp -ErrorAction SilentlyContinue) {
    # 4a. ventana y título por UIA (list-windows + status)
    & winapp ui list-windows -a $pid_ *> artifacts_uia_list.txt
    Ok "list-windows ejecutado (ver artefacto)"
    # 4b. wait-for del elemento raíz con el texto del título (aserción nativa CI)
    $wf = & winapp ui wait-for "DataExtractor" -a $pid_ --timeout 30000 --quiet 2>&1
    $wf | Out-File artifacts_uia_waitfor.txt -Encoding utf8
    if ($LASTEXITCODE -eq 0) { Ok "wait-for 'DataExtractor': ventana presente para UIA" } else { Fail "wait-for 'DataExtractor' falló" }
    # 4c. árbol completo (evidencia de controles)
    & winapp ui inspect -a $pid_ --depth 6 *> artifacts_uia_tree.txt
    Ok "inspect (árbol UIA completo, depth 6) guardado"
    # 4d. aserciones de controles (Fase B): 7 nav items — texto EXACTO del XAML
    $navs = @('Inicio', 'Conexiones', 'Consultas', 'Plan vs Real', 'Vales de salida', 'Diagnóstico', 'Configuración')
    foreach ($n in $navs) { AssertSearch $n "artifacts_uia_search.txt" }
    # 4e. estados controlados sin conexión (Fase B: MainWindowViewModel)
    AssertSearch 'Sin conexión' "artifacts_uia_estado.txt"
    AssertSearch 'Configure una conexión en el módulo Conexiones' "artifacts_uia_estado.txt"
    # contenido inicial (InicioView) también presente
    AssertSearch 'Resumen del estado de DataExtractor' "artifacts_uia_estado.txt"
    # 4f. interacción básica headless (UIA invoke): cambiar de sección con el nav
    #    'Conexiones' (RadioButton) — invoke usa SelectionItemPattern, sin inyección de input.
    #    Filtro --type RadioButton: el texto "Conexiones" coincide con 6 elementos del árbol
    #    (run 3, ambiguous_selector); el RadioButton de navegación es único en su tipo.
    & winapp ui invoke "Conexiones" -a $pid_ --type RadioButton --quiet *> artifacts_uia_invoke.txt
    if ($LASTEXITCODE -eq 0) {
        Ok "invoke 'Conexiones' RadioButton (navegación real por UIA)"
        # verificar que el contenido cambió: ConexionesView tiene el texto 'Perfiles guardados'
        Start-Sleep -Seconds 2
        AssertSearch 'Perfiles guardados' "artifacts_uia_invoke.txt"
    } else {
        Fail "invoke 'Conexiones' RadioButton falló (exit=$LASTEXITCODE)"
    }
    # volver a Inicio para la captura
    & winapp ui invoke "Inicio" -a $pid_ --type RadioButton --quiet *> $null
    Start-Sleep -Seconds 2
    # 4g. captura PNG (best-effort: WGC; puede requerir escritorio utilizable)
    & winapp ui screenshot -a $pid_ --output "$PWD\artifacts_screenshot.png" *> artifacts_screenshot.txt
    if (Test-Path "artifacts_screenshot.png") {
        $png = Get-Item "artifacts_screenshot.png"
        Ok "captura PNG: $($png.Length) bytes ($($png.Name))"
    } else {
        Write-Output "ASSERT-WARN: screenshot no disponible (sin escritorio interactivo)"
    }
    & winapp ui yield *> $null
} else {
    Fail "winapp no está en PATH (setup-WinAppCli falló)"
}

# ─────────── 5. Cierre controlado (C3.10) ───────────
Write-Output "=== [5] cierre controlado ==="
if (-not $proc.HasExited) {
    $proc.CloseMainWindow() | Out-Null
    Start-Sleep -Seconds 5
    $proc.Refresh()
    if (-not $proc.HasExited) { $proc.Kill(); Ok "proceso terminado con Kill tras rechazar cierre" }
    else { Ok "cierre limpio via CloseMainWindow (exit=$($proc.ExitCode))" }
} else { Ok "el proceso ya había salido" }

# entorno del runner
[System.Environment]::OSVersion.VersionString | Out-File artifacts_entorno.txt -Encoding utf8
$PSVersionTable.PSVersion.ToString() | Out-File artifacts_entorno.txt -Append -Encoding utf8
(dotnet --version) | Out-File artifacts_entorno.txt -Append -Encoding utf8
(Get-CimInstance Win32_OperatingSystem).Caption + ' build ' + (Get-CimInstance Win32_OperatingSystem).BuildNumber | Out-File artifacts_entorno.txt -Append -Encoding utf8
"winapp: " + (& winapp --version) | Out-File artifacts_entorno.txt -Append -Encoding utf8

Write-Output "=== RESULTADO SMOKE: exitCode=$exitCode ==="
exit $exitCode
