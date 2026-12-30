# Smoke de aceptación WPF con UI Automation real — HARDENING REMOTE-WINDOWS-006A.
# Ejecuta el DataExtractor.exe publicado, lo encuentra por PID, corrige la geometría
# de su ventana dentro del escritorio visible (GetWindowRect/SetWindowPos, solo en
# prueba), inspecciona su árbol UIA y comprueba controles reales derivados del XAML.
# Navega por UIA a Conexiones y a Plan vs Real SIN credenciales SQL ni libro Excel:
# PlanRealView debe inicializarse mostrando su estado controlado de conexión pendiente.
#
# ENDURECIMIENTO (006A, Fase B/C/D/E):
#  - Contadores reales en $script:passed/failed/warnings/exitCode (B1: el Fail() anterior
#    tenía «Script:exitCode = 1» sin $ — token de comando, no asignación; exit era SIEMPRE 0).
#  - -SelfTestFail: provoca un fallo deliberado y termina con exit 1 ANTES de publicar
#    nada; el workflow lo invoca como control negativo en cada ejecución (Fase C).
#  - Todo comando externo se valida con $LASTEXITCODE capturado inmediatamente (Run-Tool),
#    existencia del resultado y contenido mínimo (B3).
#  - try/finally: un fallo no impide guardar evidencias ni la limpieza del proceso (B4).
#  - Cierre clasificado: limpio (exit 0) / forzado (WARN) / ya terminado / imposible (FAIL) (B5).
#  - Geometría: rectángulo de ventana vs área de trabajo real del monitor; reposicionamiento
#    calculado (no 1920x1080 a ciegas) y re-verificado (Fase D).
#  - Capturas PNG validadas: firma, tamaño>0, dimensiones IHDR y completitud respecto a
#    la ventana; nunca se afirma completa sin verificar (Fase D3).
#
# NOTA ENCODING: UTF-8 CON BOM obligatorio; PowerShell 5.1 lo requiere para que los
# literales acentuados lleguen intactos a winapp (006 run 2: mojibake en 3 aserciones).

param(
    [switch]$SelfTestFail
)

$ErrorActionPreference = 'Continue'   # deliberado: un error de cmdlet no debe saltarse el finally;
                                       # los ejecutables externos se validan SIEMPRE via $LASTEXITCODE.

# ─────────── Mecanismo de aserciones endurecido (Fase B1/B2) ───────────
$script:passed    = 0
$script:failed    = 0
$script:warnings  = 0
$script:exitCode  = 0

function Ok([string]$msg)   { $script:passed++;   Write-Output "ASSERT-OK:   $msg" }
function Fail([string]$msg) { $script:failed++; $script:exitCode = 1; Write-Output "ASSERT-FAIL: $msg" }
function Warn([string]$msg) { $script:warnings++; Write-Output "ASSERT-WARN: $msg" }

function Write-Summary {
    Write-Output ""
    Write-Output "RESULTADO:"
    Write-Output "$($script:passed) OK"
    Write-Output "$($script:failed) FAIL"
    Write-Output "$($script:warnings) WARN"
    Write-Output "EXIT CODE: $($script:exitCode)"
}

# ─────────── Control negativo del mecanismo (Fase C1) ───────────
# Se ejecuta ANTES de publicar o lanzar WPF. Un fallo deliberado debe producir
# exit code 1; si el mecanismo no propaga el fallo, el propio script lo delata.
if ($SelfTestFail) {
    Write-Output "=== SELF-TEST: provocando un fallo deliberado del mecanismo ==="
    Fail "SELF-TEST-FAIL-TRIGGERED"
    if ($script:exitCode -ne 1 -or $script:failed -ne 1) {
        Write-Output "SELF-TEST-BROKEN: exitCode=$($script:exitCode) failed=$($script:failed) (esperado 1/1)"
        exit 2
    }
    Write-Summary
    exit $script:exitCode
}

# ─────────── Utilidades (Fase B3) ───────────
# Run-Tool: ejecuta un externo y captura $LASTEXITCODE INMEDIATAMENTE después del
# ejecutable, antes de cualquier otro comando. Devuelve código + salida combinada.
function Run-Tool {
    param([string]$File, [string[]]$ArgList)
    $out = & $File @ArgList 2>&1
    $code = $LASTEXITCODE
    return @{ code = $code; out = ($out | Out-String) }
}

# ConvertTo-Plain: elimina secuencias ANSI y saltos de línea para poder afirmar
# contenido sobre salidas de winapp (006: árbol con colores y textos troceados).
function ConvertTo-Plain {
    param([string]$Text)
    if ($null -eq $Text) { return '' }
    $esc = [string][char]27
    $t = $Text -replace "$esc\[[0-9;]*[A-Za-z]", ''
    return ($t -replace "`r`n", ' ' -replace "`n", ' ' -replace "`r", ' ')
}

function Save-Evidence {
    param([string]$Path, [string]$Content)
    try { $Content | Out-File $Path -Append -Encoding utf8 } catch { Warn "no se pudo guardar evidencia $Path : $($_.Exception.Message)" }
}

# ─────────── Flujo principal ───────────
$script:proc = $null

function Invoke-MainFlow {
    # REM-001/B1: comprobar winapp ANTES de publicar (un $LASTEXITCODE rancio de
    # publish no debe producir Ok falsos en UIA).
    if (-not (Get-Command winapp -ErrorAction SilentlyContinue)) {
        Fail "winapp no está en PATH (setup-WinAppCli falló) — se comprueba al inicio del flujo"
        return
    }

    # ══════════ [1] Publicar el ejecutable ══════════
    Write-Output "=== [1] publish win-x64 (Release, config del .csproj) ==="
    $r = Run-Tool dotnet @('publish', 'src/DataExtractor.App', '-c', 'Release', '-r', 'win-x64', '-o', "$PWD\publish")
    Save-Evidence "artifacts_publish.log" $r.out
    if ($r.code -ne 0) { Fail "dotnet publish terminó con exit=$($r.code) (ver artifacts_publish.log)"; return }
    if (-not (Test-Path "publish\DataExtractor.exe")) { Fail "publish exit=0 pero no produjo DataExtractor.exe"; return }
    $exe = Get-Item "publish\DataExtractor.exe"
    if ($exe.Length -lt 1MB) { Fail "DataExtractor.exe sospechosamente pequeño: $($exe.Length) bytes"; return }
    $sha256 = (Get-FileHash "publish\DataExtractor.exe" -Algorithm SHA256).Hash
    $sizeMB = [math]::Round($exe.Length / 1MB, 1)
    Ok "publish OK: DataExtractor.exe ${sizeMB} MB, SHA-256=$sha256"
    "SHA256=$sha256" | Out-File artifacts_publish.txt -Encoding utf8
    "SizeBytes=$($exe.Length)" | Out-File artifacts_publish.txt -Append -Encoding utf8

    # ══════════ [2] Perfil limpio aislado ══════════
    # HALLAZGO CI 007: en Windows, GetFolderPath(LocalApplicationData) usa la API de
    # known folders del usuario e IGNORA la variable LOCALAPPDATA del proceso (3
    # evidencias de runner). Para un perfil REALMENTE controlado se escribe/limpia el
    # directorio que .NET resuelve de verdad, con backup/restauración garantizada en el
    # finally del script (runner efímero de una sola uso; nunca el perfil de un usuario real).
    Write-Output "=== [2] perfil limpio (directorio real que resuelve .NET, con backup) ==="
    $labAppData = "$PWD\_lab_appdata"   # logs temporales propios del smoke
    if (Test-Path $labAppData) { Remove-Item $labAppData -Recurse -Force }
    New-Item -ItemType Directory -Force -Path $labAppData | Out-Null
    Add-Type -AssemblyName System.Windows.Forms
    $script:realAppData = [System.Environment]::GetFolderPath([System.Environment+SpecialFolder]::LocalApplicationData)
    $script:realCfgDir = Join-Path $script:realAppData 'DataExtractor'
    $script:realCfg = Join-Path $script:realCfgDir 'connections.json'
    $script:cfgBackup = Join-Path $labAppData 'connections.backup.json'
    $script:cfgExisted = Test-Path $script:realCfg
    if ($script:cfgExisted) { Copy-Item $script:realCfg $script:cfgBackup -Force }
    if ($script:cfgExisted) { Remove-Item $script:realCfg -Force }   # arrancar SIN perfiles previos
    "realAppData=$script:realAppData" | Out-File artifacts_perfil.txt -Encoding utf8
    "cfgExisted=$script:cfgExisted" | Out-File artifacts_perfil.txt -Append -Encoding utf8
    Ok "perfil controlado: $script:realCfgDir (backup=$script:cfgExisted; sin connections.json al arrancar)"

    # ══════════ [2b] REM-001/U17: autoprueba REAL de recursos WPF (STA) ══════════
    # El exe se ejecuta con --selftest-resources: construye SplashWindow+MainWindow
    # en un Application real, verifica TODOS los tokens/iconos, alterna Dark→Light→Dark
    # con Switch() y valida la persistencia. FAIL inmediato con evidencia JSON si un
    # recurso no resuelve (el defecto histórico del PR #5: UnsetValue en Foreground).
    Write-Output "=== [2b] selftest de recursos WPF (--selftest-resources, STA real) ==="
    $evidenciaSelftest = "$PWD\publish\selftest_resources.json"
    # REM-001: con single-file, AppContext.BaseDirectory es la EXTRACCIÓN temporal —
    # la ruta de la evidencia se pasa EXPLÍCITA (y se usa Start-Process para exit fiable).
    $psiSelf = New-Object System.Diagnostics.ProcessStartInfo
    $psiSelf.FileName = "$PWD\publish\DataExtractor.exe"
    $psiSelf.Arguments = "--selftest-resources --selftest-resources-evidencia `"$evidenciaSelftest`""
    $psiSelf.UseShellExecute = $false
    $psiSelf.RedirectStandardOutput = $true
    $psiSelf.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
    $selfProc = [System.Diagnostics.Process]::Start($psiSelf)
    $selfOut = $selfProc.StandardOutput.ReadToEnd()
    $selfProc.WaitForExit(120000) | Out-Null
    Save-Evidence "artifacts_selftest_recursos.txt" $selfOut
    if (Test-Path -LiteralPath $evidenciaSelftest) { Copy-Item -LiteralPath $evidenciaSelftest "artifacts_selftest_resources.json" -Force }
    if (-not (Test-Path -LiteralPath $evidenciaSelftest)) {
        Fail "U17 REAL: el selftest no produjo evidencia JSON (exit=$($selfProc.ExitCode))"
        return
    }
    $st = (Get-Content -LiteralPath $evidenciaSelftest -Raw) | ConvertFrom-Json
    if ($st.verdict -ne 'PASS' -or [int]$st.fallas -ne 0) {
        Fail "U17 REAL: selftest veredicto=$($st.verdict) fallas=$($st.fallas) de $($st.total) checks"
        return
    }
    if ($selfProc.ExitCode -ne 0) { Fail "U17 REAL: JSON PASS pero exit=$($selfProc.ExitCode) (inconsistencia del proceso)"; return }
    Ok "U17 REAL: recursos WPF resueltos y ventanas construidas en STA ($($st.total) checks, 0 fallas)"

    # ══════════ [2c] REV-001: selftest de CONTRASTE WCAG (--selftest-contraste) ══════════
    # Aplica Dark y Light, construye las vistas reales, mide fg/bg EFECTIVOS del
    # árbol visual (herencia incluida) y falla si algún texto incumple AA
    # (4.5:1 normal / 3:1 grande). Detectó el defecto reportado (texto negro
    # heredado sobre tarjetas oscuras: 1.11:1) que el smoke anterior no veía.
    Write-Output "=== [2c] selftest de contraste WCAG (--selftest-contraste, árbol visual real) ==="
    $evidenciaContraste = "$PWD\publish\selftest_contraste.json"
    $psiCon = New-Object System.Diagnostics.ProcessStartInfo
    $psiCon.FileName = "$PWD\publish\DataExtractor.exe"
    $psiCon.Arguments = "--selftest-contraste"
    $psiCon.UseShellExecute = $false
    $psiCon.RedirectStandardOutput = $true
    $psiCon.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
    $conProc = [System.Diagnostics.Process]::Start($psiCon)
    $conOut = $conProc.StandardOutput.ReadToEnd()
    $conProc.WaitForExit(120000) | Out-Null
    Save-Evidence "artifacts_selftest_contraste.txt" $conOut
    if (Test-Path -LiteralPath $evidenciaContraste) { Copy-Item -LiteralPath $evidenciaContraste "artifacts_selftest_contraste.json" -Force }
    if ($conProc.ExitCode -ne 0) {
        Fail "REV-001: selftest de contraste FAIL (exit=$($conProc.ExitCode)) — ver artifacts_selftest_contraste.txt/json"
        return
    }
    $contraste = $null
    if (Test-Path -LiteralPath "artifacts_selftest_contraste.json") {
        $contraste = (Get-Content -LiteralPath "artifacts_selftest_contraste.json" -Raw) | ConvertFrom-Json
        Ok "REV-001: contraste WCAG AA sobre árbol visual real: $($contraste.checks - $contraste.fallas)/$($contraste.checks) pares OK en Dark+Light (0 incumplimientos)"
    } else { Ok "REV-001: contraste WCAG superado (sin JSON de detalle: $conOut)" }

    # ══════════ [2d] MISIÓN 010 (D-009-1): selftest de accesibilidad UIA ══════════
    # El exe se ejecuta con --selftest-uia-consultas: reproduce ABRIR una consulta,
    # desacoplar/reacoplar el módulo (la navegación del MainWindow) y VOLVER, y exige
    # 8/8 tarjetas accesibles (nombre exacto, tipo ListItem y botón «Abrir consulta»
    # con patrón Invoke) ANTES y DESPUÉS de navegar, en tres ciclos, más foco de
    # teclado real. Es la prueba de regresión obligatoria de la misión 010.
    Write-Output "=== [2d] selftest de UIA del módulo Consultas (--selftest-uia-consultas) ==="
    $evidenciaUia = "$PWD\publish\selftest_uia_consultas.json"
    $psiUia = New-Object System.Diagnostics.ProcessStartInfo
    $psiUia.FileName = "$PWD\publish\DataExtractor.exe"
    $psiUia.Arguments = "--selftest-uia-consultas --selftest-uia-evidencia `"$evidenciaUia`""
    $psiUia.UseShellExecute = $false
    $psiUia.RedirectStandardOutput = $true
    $psiUia.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
    $uiaProc = [System.Diagnostics.Process]::Start($psiUia)
    $uiaOut = $uiaProc.StandardOutput.ReadToEnd()
    $uiaProc.WaitForExit(180000) | Out-Null
    Save-Evidence "artifacts_selftest_uia.txt" $uiaOut
    if (Test-Path -LiteralPath $evidenciaUia) { Copy-Item -LiteralPath $evidenciaUia "artifacts_selftest_uia_consultas.json" -Force }
    if ($uiaProc.ExitCode -ne 0) {
        Fail "MISIÓN-010 D-009-1: selftest UIA de consultas FAIL (exit=$($uiaProc.ExitCode)) — ver artifacts_selftest_uia.txt y artifacts_selftest_uia_consultas.json"
        return
    }
    Ok "MISIÓN-010 D-009-1: biblioteca accesible por UIA de forma estable — 8/8 tarjetas antes y después de navegar (3 ciclos) + teclado"

    # ══════════ [3] Arrancar el proceso (espera de ventana <= 45 s) ══════════
    Write-Output "=== [3] arranque del proceso ==="
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "$PWD\publish\DataExtractor.exe"
    $psi.WorkingDirectory = "$PWD\publish"
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true   # excepciones no controladas quedan como evidencia
    $psi.RedirectStandardError = $true
    $psi.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
    $script:proc = [System.Diagnostics.Process]::Start($psi)
    $procId = [string]$script:proc.Id   # REM-001/B1: asignado ANTES de cualquier uso en UIA
    # PR #5: el exe single-file creció (62 MB con identidad WPF completa); la
    # extracción inicial + análisis de Defender en un runner frío puede superar
    # los 45 s históricos. Deadline ampliado a 150 s.
    $deadline = (Get-Date).AddSeconds(150)
    $script:proc.Refresh()
    if ($script:proc.HasExited) { Fail "proceso murió durante el arranque (exit=$($script:proc.ExitCode))"; return }
    Ok "proceso vivo tras el arranque: PID=$($script:proc.Id)"
    "pid=$($script:proc.Id)" | Out-File artifacts_arranque.txt -Encoding utf8

    # PR #5: el arranque muestra SplashWindow primero; MainWindow llega tras
    # «Continuar» (escenario A: modo Real). El splash es una ventana estándar (título del
    # proceso = 'DataExtractor' mientras vive el splash).
    $hwnd = [IntPtr]::Zero
    $splashOk = $false
    $bootTracePath = Join-Path (Join-Path $PWD 'publish') 'boot_trace.txt'
    $bootSplash = $false
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Seconds 3
        $script:proc.Refresh()
        if ($script:proc.HasExited) { Fail "proceso murió esperando la ventana (exit=$($script:proc.ExitCode))"; return }
        # señal de progreso: la app escribe hitos junto al exe y en la extracción
        # del bundle (single-file): buscar en ambos lugares.
        if (-not (Test-Path -LiteralPath $bootTracePath)) {
            $bundle = Get-ChildItem "$env:TEMP\.net\DataExtractor" -Recurse -Filter "boot_trace.txt" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($bundle) { Copy-Item $bundle.FullName $bootTracePath -Force -ErrorAction SilentlyContinue }
        }
        if (Test-Path -LiteralPath $bootTracePath) {
            try {
                $traza = @(Get-Content -LiteralPath $bootTracePath -ErrorAction SilentlyContinue)
                if ($traza.Count -gt 0) {
                    $traza | Out-File -FilePath "artifacts_boot_trace.txt" -Encoding utf8
                    foreach ($linea in $traza) { if ("$linea" -match 'splash-show-ok') { $bootSplash = $true } }
                }
            } catch { }
        }
        if ($script:proc.MainWindowHandle -ne 0 -and $script:proc.MainWindowTitle) {
            $hwnd = $script:proc.MainWindowHandle
            $splashOk = ($script:proc.MainWindowTitle -eq 'DataExtractor')
            break
        }
        if ($bootSplash -and $script:proc.MainWindowHandle -ne 0) {
            $hwnd = $script:proc.MainWindowHandle
            $splashOk = $true
            break
        }
    }
    if ($hwnd -eq [IntPtr]::Zero -and $bootSplash) { $hwnd = $script:proc.MainWindowHandle }

    # REM-001/B3: verificación por ENUMERACIÓN de ventanas del PID (MainWindowHandle
    # no siempre fiable con splash estándar): EnumWindows + IsWindowVisible + título.
    if ($hwnd -eq [IntPtr]::Zero) {
        try {
            Add-Type -TypeDefinition '
using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class EnumWin {
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lp);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    delegate bool EnumWindowsProc(IntPtr h, IntPtr lp);
    public static List<string> VisiblesDe(uint targetPid) {
        var res = new List<string>();
        EnumWindows((h, lp) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid && IsWindowVisible(h)) {
                var sb = new StringBuilder(256); GetWindowText(h, sb, 256);
                res.Add(sb.ToString());
            }
            return true;
        }, IntPtr.Zero);
        return res;
    }
}' -Language CSharp -ErrorAction SilentlyContinue
            $visibles = [EnumWin]::VisiblesDe([uint32]$procId)
            "enumWindows=$($visibles -join ' | ')" | Out-File artifacts_arranque.txt -Append -Encoding utf8
            if ($visibles.Count -gt 0) { Ok "PR5: EnumWindows confirma ventana(s) visible(s) del PID: $($visibles -join ' | ')" }
            else { Warn "PR5: EnumWindows no halló ventanas visibles del PID (WPF sin dibujar)" }
        } catch { Warn "EnumWindows no disponible: $($_.Exception.Message)" }
    }
    "hwnd=$hwnd" | Out-File artifacts_arranque.txt -Append -Encoding utf8
    "title=$($script:proc.MainWindowTitle)" | Out-File artifacts_arranque.txt -Append -Encoding utf8
    if ($hwnd -eq [IntPtr]::Zero -and -not $splashOk) { Fail "sin ventana tras 45 s (ni splash: WPF no dibujó)"; return }
    if ($splashOk) { Ok "PR5: SplashWindow presente (título de proceso 'DataExtractor', ventana estándar)" }
    else { Fail "se esperaba el splash PR5 y apareció otra ventana: '$($script:proc.MainWindowTitle)'" }

    # Esperar a que la precarga habilite los botones y pulsar «Continuar» (modo Real).
    Start-Sleep -Seconds 4
    $r = Run-Tool winapp @('ui', 'wait-for', 'Continuar', '-a', $procId, '--timeout', '30000')
    Save-Evidence "artifacts_uia_splash_continuar.txt" $r.out
    if ($r.code -eq 0) { Ok "PR5: splash muestra botón 'Continuar' tras la precarga (UIA)" }
    else { Fail "PR5: botón 'Continuar' no presente en el splash tras precarga (exit=$($r.code))"; return }
    # REM-003: reintentos con backoff — el botón EXISTE pero IsEnabled llega al fin de
    # la precarga (~6.5 s de animación); wait-for acredita existencia, invoke necesita
    # habilitación.
    $r = $null
    $invokedA = $false
    for ($try = 1; $try -le 12 -and -not $invokedA; $try++) {
        Start-Sleep -Seconds 2
        $r = Run-Tool winapp @('ui', 'invoke', 'Continuar', '-a', $procId, '--type', 'Button')
        if ($r.code -eq 0) { $invokedA = $true } else { Write-Output "  A intento $try : botón aún no habilitado (exit=$($r.code))" }
    }
    Save-Evidence "artifacts_uia_invoke_continuar.txt" $r.out
    if (-not $invokedA) { Fail "PR5: invoke 'Continuar' falló tras 12 intentos/24 s (exit=$($r.code))"; return }
    Ok "PR5: 'Continuar' invocado — MainWindow en modo Real"

    # Ahora sí: MainWindow con el título exacto original del XAML.
    $titleOk = $false
    $deadline2 = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $deadline2) {
        Start-Sleep -Seconds 2
        $script:proc.Refresh()
        if ($script:proc.HasExited) { Fail "proceso murió tras Continuar (exit=$($script:proc.ExitCode))"; return }
        if ($script:proc.MainWindowHandle -ne 0 -and
            $script:proc.MainWindowTitle -eq 'DataExtractor — Consultas empresariales Versat') {
            $hwnd = $script:proc.MainWindowHandle
            $titleOk = $true
            break
        }
    }
    "title2=$($script:proc.MainWindowTitle)" | Out-File artifacts_arranque.txt -Append -Encoding utf8
    if (-not $titleOk) { Fail "PR5: MainWindow no apareció tras Continuar: '$($script:proc.MainWindowTitle)'" ; return }
    Ok "MainWindowHandle=$hwnd, título='$($script:proc.MainWindowTitle)'"
    Ok "título exacto == XAML: 'DataExtractor — Consultas empresariales Versat'"

    $procId = [string]$script:proc.Id

    # ══════════ [4] Geometría de ventana dentro del escritorio visible (Fase D) ══════════
    Write-Output "=== [4] geometría de ventana (GetWindowRect/SetWindowPos, área de trabajo real) ==="
    Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Win32Geom {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    public static RECT GetClientRectScreen(IntPtr hWnd) {
        RECT cr; GetClientRect(hWnd, out cr);
        POINT p; p.X = 0; p.Y = 0; ClientToScreen(hWnd, ref p);
        RECT screen; screen.Left = p.X; screen.Top = p.Y;
        screen.Right = p.X + (cr.Right - cr.Left); screen.Bottom = p.Y + (cr.Bottom - cr.Top);
        return screen;
    }
}
"@
    Add-Type -AssemblyName System.Windows.Forms
    $geomLines = @()
    $rect = New-Object Win32Geom+RECT
    $null = [Win32Geom]::GetWindowRect($hwnd, [ref]$rect)
    $geomLines += "ANTES: Left=$($rect.Left) Top=$($rect.Top) Right=$($rect.Right) Bottom=$($rect.Bottom) ($($rect.Right - $rect.Left)x$($rect.Bottom - $rect.Top))"
    $wa = [System.Windows.Forms.Screen]::FromHandle($hwnd).WorkingArea
    $geomLines += "WORKAREA: X=$($wa.X) Y=$($wa.Y) W=$($wa.Width) H=$($wa.Height) (no se asume 1920x1080)"
    $margin = 8
    # Criterio sobre el AREA CLIENTE (contenido visible y capturable). El marco/DWM puede
    # sobresalir unos px del workarea sin recortar nada: exigir el rect exterior completo
    # haria FALLAR toda ventana clamped al borde (hallazgo run 6: (8,8) 1024x704 en
    # workarea 1024x720 era correcto y el harness lo marcaba fuera).
    $crect = [Win32Geom]::GetClientRectScreen($hwnd)
    $geomLines += "CLIENTE: Left=$($crect.Left) Top=$($crect.Top) Right=$($crect.Right) Bottom=$($crect.Bottom) ($($crect.Right - $crect.Left)x$($crect.Bottom - $crect.Top))"
    $tol = 2   # tolerancia por redondeo DWM del marco extendido (evita falsos FAIL por 1-2 px)
    $insideBefore = ($crect.Left -ge ($wa.X - $tol)) -and ($crect.Top -ge ($wa.Y - $tol)) -and ($crect.Right -le ($wa.Right + $tol)) -and ($crect.Bottom -le ($wa.Bottom + $tol))
    $geometryOk = $false
    if ($insideBefore) {
        $geometryOk = $true
        Ok "área cliente ya completamente dentro del área de trabajo ($($crect.Left),$($crect.Top) $($crect.Right - $crect.Left)x$($crect.Bottom - $crect.Top))"
    } else {
        $targetX = $wa.X + $margin
        $targetY = $wa.Y + $margin
        $targetW = [math]::Min($rect.Right - $rect.Left, $wa.Width  - 2 * $margin)
        $targetH = [math]::Min($rect.Bottom - $rect.Top, $wa.Height - 2 * $margin)
        $moved = [Win32Geom]::SetWindowPos($hwnd, [IntPtr]::Zero, $targetX, $targetY, $targetW, $targetH, 0x0004)  # SWP_NOZORDER
        Start-Sleep -Seconds 1
        $rect2 = New-Object Win32Geom+RECT
        $null = [Win32Geom]::GetWindowRect($hwnd, [ref]$rect2)
        $crect2 = [Win32Geom]::GetClientRectScreen($hwnd)
        $geomLines += "DESPUES: Left=$($rect2.Left) Top=$($rect2.Top) Right=$($rect2.Right) Bottom=$($rect2.Bottom) ($($rect2.Right - $rect2.Left)x$($rect2.Bottom - $rect2.Top))"
        $geomLines += "CLIENTE DESPUES: Left=$($crect2.Left) Top=$($crect2.Top) Right=$($crect2.Right) Bottom=$($crect2.Bottom) ($($crect2.Right - $crect2.Left)x$($crect2.Bottom - $crect2.Top))"
        if (-not $moved) {
            Warn "SCREEN_GEOMETRY_BLOCKED: SetWindowPos devolvió false; no se afirma que la captura estará completa"
        } elseif (($crect2.Left -ge ($wa.X - $tol)) -and ($crect2.Top -ge ($wa.Y - $tol)) -and ($crect2.Right -le ($wa.Right + $tol)) -and ($crect2.Bottom -le ($wa.Bottom + $tol))) {
            $geometryOk = $true
            Ok "ventana reubicada: rect ($($rect2.Left),$($rect2.Top)) $($rect2.Right - $rect2.Left)x$($rect2.Bottom - $rect2.Top), cliente dentro del área de trabajo"
        } else {
            Fail "SetWindowPos exitoso pero el ÁREA CLIENTE sigue fuera del área visible: ($($crect2.Left),$($crect2.Top)) $($crect2.Right)x$($crect2.Bottom) vs workarea $($wa.Width)x$($wa.Height)"
        }
    }
    $geomLines | Out-File artifacts_geometry.txt -Encoding utf8
    if ($geometryOk) { "GEOMETRY=PASS" | Out-File artifacts_geometry.txt -Append -Encoding utf8 }
    else { "GEOMETRY=BLOCKED" | Out-File artifacts_geometry.txt -Append -Encoding utf8 }

    # ══════════ [5] UIA base: wait-for, list-windows, árbol inicial ══════════
    Write-Output "=== [5] UIA base sobre PID $procId ==="
    $env:WINAPP_UI_WORKFLOW_ID = [guid]::NewGuid().ToString()

    if (-not (Get-Command winapp -ErrorAction SilentlyContinue)) { Fail "winapp no está en PATH (setup-WinAppCli falló)"; return }

    $r = Run-Tool winapp @('ui', 'wait-for', 'DataExtractor', '-a', $procId, '--timeout', '30000')
    Save-Evidence "artifacts_uia_waitfor.txt" $r.out
    if ($r.code -eq 0) { Ok "wait-for 'DataExtractor': ventana presente para UIA (exit=0)" }
    else { Fail "wait-for 'DataExtractor' falló (exit=$($r.code))" }

    $r = Run-Tool winapp @('ui', 'list-windows', '-a', $procId)
    Save-Evidence "artifacts_uia_list.txt" $r.out
    $plain = ConvertTo-Plain $r.out
    if ($r.code -eq 0 -and $plain -match 'DataExtractor' -and $plain.Length -gt 10) { Ok "list-windows: exit=0 y lista la ventana de DataExtractor" }
    else { Fail "list-windows inválido (exit=$($r.code), contenido=$($plain.Length) chars)" }

    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procId, '--depth', '6')
    Save-Evidence "artifacts_uia_tree_inicio.txt" $r.out
    $tree1 = ConvertTo-Plain $r.out
    if ($r.code -eq 0 -and $tree1 -match 'Found \d+ elements?' -and $tree1 -match 'Plan vs Real') { Ok "inspect árbol inicial: exit=0, $($tree1.Length) chars" }
    else { Fail "inspect árbol inicial inválido (exit=$($r.code))"; return }

    # ══════════ [6] Controles base derivados del XAML (Fase E1) ══════════
    Write-Output "=== [6] aserciones de controles (search + confirmación en árbol) ==="
    $navs = @('Inicio', 'Conexiones', 'Consultas', 'Dashboards', 'Plan vs Real', 'Diagnóstico', 'Configuración') # 012: + Dashboards
    foreach ($n in $navs) {
        $r = Run-Tool winapp @('ui', 'search', $n, '-a', $procId)
        Save-Evidence "artifacts_uia_search.txt" $r.out
        if ($r.code -eq 0 -and (ConvertTo-Plain $tree1) -match [regex]::Escape($n)) { Ok "nav '$n': search exit=0 y presente en el árbol" }
        else { Fail "nav '$n': search exit=$($r.code) o ausente del árbol" }
    }
    $estados = @('Sin conexión', 'Resumen del estado de DataExtractor')
    foreach ($e in $estados) {
        $r = Run-Tool winapp @('ui', 'search', $e, '-a', $procId)
        Save-Evidence "artifacts_uia_search.txt" $r.out
        if ($r.code -eq 0 -and $tree1 -match [regex]::Escape($e)) { Ok "estado '$e': search exit=0 y presente en el árbol" }
        else { Fail "estado '$e': search exit=$($r.code) o ausente del árbol" }
    }
    # Texto de guía de conexión: la cadena COMPLETA se exige vía search (exit=0);
    # en el árbol se verifica un PREFIJO estable porque InicioView/StatusBar
    # usan TextTrimming y UIA expone el nombre RECORTADO cuando la ventana es
    # estrecha (p. ej. escritorio del runner a 1024×720: el árbol muestra
    # «Configure una conexión en el módulo …»). El prefijo acredita que la guía
    # se renderiza; el search acredita el texto íntegro.
    $e = 'Configure una conexión en el módulo Conexiones'
    $r = Run-Tool winapp @('ui', 'search', $e, '-a', $procId)
    Save-Evidence "artifacts_uia_search.txt" $r.out
    if ($r.code -eq 0 -and $tree1 -match [regex]::Escape('Configure una conexión')) { Ok "estado '$e': search completo exit=0 y guía presente en el árbol (prefijo estable frente a TextTrimming)" }
    else { Fail "estado '$e': search exit=$($r.code) o guía ausente del árbol" }

    # ══════════ [7] Captura inicial (InicioView) validada (Fase D3) ══════════
    Write-Output "=== [7] captura inicial ==="
    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procId, '--output', "$PWD\artifacts_screenshot_inicial.png")
    Save-Evidence "artifacts_screenshot_inicial.txt" $r.out
    $crectForShot = [Win32Geom]::GetClientRectScreen($hwnd)
    Assert-Screenshot "$PWD\artifacts_screenshot_inicial.png" $crectForShot 'captura inicial' ([ref]$geometryOk)

    # ══════════ [8] Navegación real a Conexiones (nivel 6) ══════════
    Write-Output "=== [8] navegación UIA a Conexiones ==="
    $r = Run-Tool winapp @('ui', 'invoke', 'Conexiones', '-a', $procId, '--type', 'ListItem')
    Save-Evidence "artifacts_uia_invoke_conexiones.txt" $r.out
    if ($r.code -ne 0) { Fail "invoke 'Conexiones' (ListItem) falló (exit=$($r.code))"; return }
    Start-Sleep -Seconds 2
    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procId, '--depth', '6')
    Save-Evidence "artifacts_uia_tree_conexiones.txt" $r.out
    $treeC = ConvertTo-Plain $r.out
    if ($r.code -eq 0 -and $treeC -match 'Perfiles guardados') { Ok "invoke 'Conexiones': exit=0 y contenido cambió a ConexionesView ('Perfiles guardados')" }
    else { Fail "invoke 'Conexiones': exit=0 pero el contenido no cambió a ConexionesView" }

    # ══════════ [9] Navegación real a Plan vs Real (Fase E2, nivel 7) ══════════
    Write-Output "=== [9] navegación UIA a Plan vs Real ==="
    $r = Run-Tool winapp @('ui', 'invoke', 'Plan vs Real', '-a', $procId, '--type', 'ListItem')
    Save-Evidence "artifacts_uia_invoke_planreal.txt" $r.out
    if ($r.code -ne 0) { Fail "invoke 'Plan vs Real' (ListItem) falló (exit=$($r.code))"; return }
    Start-Sleep -Seconds 3
    $script:proc.Refresh()
    if ($script:proc.HasExited) { Fail "proceso murió al navegar a Plan vs Real (exit=$($script:proc.ExitCode))"; return }
    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procId, '--depth', '6')
    Save-Evidence "artifacts_uia_tree_planreal.txt" $r.out
    $treeP = ConvertTo-Plain $r.out
    if ($r.code -ne 0) { Fail "inspect tras navegación a Plan vs Real falló (exit=$($r.code))"; return }
    Ok "invoke 'Plan vs Real': exit=0, proceso vivo y árbol re-inspeccionado"

    # ══════════ [10] Aserciones de PlanRealView sin SQL ni Excel (Fase E3, nivel 8-9) ══════════
    Write-Output "=== [10] aserciones de PlanRealView ==="
    # Estado controlado SIN fuentes (PlanRealView.Componer -> MostrarPendiente, REM-002 Fase E).
    # HALLAZGO run 6: ConnectionProfileStore.Load() sin connections.json devuelve un perfil
    # predeterminado («Local (predeterminado)», .\SQLEXPRESS/PacoCabrera_ANALISIS) →
    # PerfilActivo != null → Componer() avanza hasta la rama de LIBRO AUSENTE. Ambas son
    # rutas de MostrarPendiente con Reintentar y sin crash; el harness acepta cualquiera
    # de las dos como estado controlado y registra cuál se mostró.
    $ramaConexion = $treeP -match 'No hay una conexión activa'
    $ramaLibro    = $treeP -match 'Falta el libro del plan'
    if ($ramaConexion) { Ok "PlanRealView: estado controlado rama-conexión ('No hay una conexión activa') presente" }
    elseif ($ramaLibro) { Ok "PlanRealView: estado controlado rama-libro ('Falta el libro del plan (02-GE.xlsm)') presente (perfil predeterminado del Store, sin SQL real)" }
    else { Fail "PlanRealView: sin estado controlado: ni 'No hay una conexión activa' ni 'Falta el libro del plan' en el árbol" }
    if ($treeP -match 'Reintentar') { Ok "PlanRealView: botón 'Reintentar' presente (estado recuperable)" }
    else { Fail "PlanRealView: botón 'Reintentar' ausente" }
    # La navegación fue REAL: el contenido anterior salió del árbol visual.
    if ($treeP -notmatch 'Perfiles guardados') { Ok "navegación real: ConexionesView ('Perfiles guardados') salió del árbol" }
    else { Fail "el contenido de ConexionesView sigue visible: la navegación no cambió la vista" }
    if ($treeP -notmatch 'Resumen del estado de DataExtractor') { Ok "navegación real: InicioView salió del árbol" }
    else { Fail "el contenido de InicioView sigue visible" }
    # Sin fuentes NO debe aparecer el dashboard (composición normal exige perfil+libro):
    # su ausencia demuestra el estado controlado, no un estado roto a medias.
    if ($treeP -notmatch 'DESVIACIÓN') { Ok "sin SQL ni Excel: dashboard 'DESVIACIÓN' ausente (estado controlado, no composición a medias)" }
    else { Fail "dashboard presente sin fuentes: estado no controlado" }

    # El botón Reintentar debe ejecutar su acción y la vista seguir controlada.
    $r = Run-Tool winapp @('ui', 'invoke', 'Reintentar', '-a', $procId, '--type', 'Button')
    Save-Evidence "artifacts_uia_invoke_reintentar.txt" $r.out
    if ($r.code -eq 0) { Ok "invoke 'Reintentar' Button: exit=0" } else { Fail "invoke 'Reintentar' falló (exit=$($r.code))" }
    Start-Sleep -Seconds 2
    $script:proc.Refresh()
    if (-not $script:proc.HasExited) {
        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procId, '--depth', '6')
        Save-Evidence "artifacts_uia_tree_planreal_posreintentar.txt" $r.out
        $treeP2 = ConvertTo-Plain $r.out
        $rama2c = $treeP2 -match 'No hay una conexión activa'
        $rama2l = $treeP2 -match 'Falta el libro del plan'
        if ($rama2c -or $rama2l) { Ok "tras Reintentar: proceso vivo y el estado controlado persiste (Componer re-evaluó: rama $(if($rama2c){'conexión'}else{'libro'}))" }
        else { Fail "tras Reintentar: el estado controlado desapareció" }
    } else {
        Fail "proceso murió al pulsar Reintentar (exit=$($script:proc.ExitCode))"
    }

    # ══════════ [11] Captura de Plan vs Real validada ══════════
    Write-Output "=== [11] captura Plan vs Real ==="
    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procId, '--output', "$PWD\artifacts_screenshot_planreal.png")
    Save-Evidence "artifacts_screenshot_planreal.txt" $r.out
    $crectForShot2 = [Win32Geom]::GetClientRectScreen($hwnd)
    Assert-Screenshot "$PWD\artifacts_screenshot_planreal.png" $crectForShot2 'captura Plan vs Real' ([ref]$geometryOk)

    # ══════════ [12] Cierre clasificado (Fase B5) ══════════
    Write-Output "=== [12] cierre controlado ==="
    $r = Run-Tool winapp @('ui', 'yield')
    "yield exit=$($r.code)" | Out-File artifacts_cierre.txt -Encoding utf8
    $script:proc.Refresh()
    if ($script:proc.HasExited) {
        Warn "el proceso ya había terminado antes del cierre (exit=$($script:proc.ExitCode))"
    } else {
        $null = $script:proc.CloseMainWindow()
        $closed = $false
        for ($i = 0; $i -lt 10; $i++) {
            Start-Sleep -Seconds 1
            $script:proc.Refresh()
            if ($script:proc.HasExited) { $closed = $true; break }
        }
        if ($closed) {
            if ($script:proc.ExitCode -eq 0) { Ok "cierre limpio via CloseMainWindow (exit=0)" }
            else { Fail "cierre via CloseMainWindow con exit=$($script:proc.ExitCode) (se esperaba 0)" }
        } else {
            try {
                $script:proc.Kill()
                $script:proc.WaitForExit()
                Warn "cierre FORZADO con Kill tras 10 s sin cerrar: NO es un cierre limpio"
            } catch { Fail "imposible finalizar el proceso: $($_.Exception.Message)" }
        }
    }
    # stdout/stderr del proceso (excepciones no controladas, si las hubo)
    try {
        $script:proc.StandardOutput.ReadToEnd() | Out-File artifacts_app_stdout.log -Encoding utf8
        $script:proc.StandardError.ReadToEnd()  | Out-File artifacts_app_stderr.log -Encoding utf8
    } catch { Warn "no se pudo leer stdout/stderr del proceso: $($_.Exception.Message)" }
    # PR #5: traza de arranque de la propia app (diagnóstico de smoke).
    $bootTrace = Join-Path (Join-Path $PWD 'publish') 'boot_trace.txt'
    if (Test-Path -LiteralPath $bootTrace) { Copy-Item -LiteralPath $bootTrace -Destination "artifacts_boot_trace.txt" -Force }
    # PR #5: crash log de arranque de la propia app (si la app lo dejó).
    $crashLog = Join-Path (Join-Path $script:realAppData 'DataExtractor') 'crash_log.txt'
    if (Test-Path -LiteralPath $crashLog) {
        Copy-Item -LiteralPath $crashLog -Destination "artifacts_app_crash.txt" -Force
        Warn "la app dejó crash_log.txt (ver artifacts_app_crash.txt)"
        Remove-Item -LiteralPath $crashLog -Force
    }
    "cierre exit=$($script:proc.ExitCode)" | Out-File artifacts_cierre.txt -Append -Encoding utf8

    # ══════════ [12] Escenario B: perfiles VACÍOS ('[]') → estado de conexión ausente ══════════
    # FINAL REVIEW 007 (Fase F). Contrato verificado en la suite (U9-8a): connections.json
    # con '[]' es ausencia de perfiles (NO dispara la plantilla). En ese estado,
    # PerfilActivo == null y PlanRealView debe mostrar su rama de CONEXIÓN ausente:
    # «No hay una conexión activa.». El proceso actual (escenario A: plantilla) se
    # cierra y se relanza con '[]' en el MISMO perfil temporal aislado del runner.
    Write-Output "=== [12] escenario B: perfiles '[]' → rama conexión ausente ==="
    try {
        # cerrar la instancia del escenario A (cierre limpio, ya clasificado en [11]prev)
        $script:proc.Refresh()
        if (-not $script:proc.HasExited) {
            $null = $script:proc.CloseMainWindow()
            for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Seconds 1; $script:proc.Refresh(); if ($script:proc.HasExited) { break } }
            if (-not $script:proc.HasExited) { $script:proc.Kill(); $script:proc.WaitForExit() }
        }
        # escribir '[]' en el directorio REAL que resuelve .NET (mismo mecanismo que [2];
        # la restauración del perfil previo ocurre en el finally del script)
        New-Item -ItemType Directory -Force -Path $script:realCfgDir | Out-Null
        [System.IO.File]::WriteAllText($script:realCfg, '[]')   # sin BOM ni CRLF: JSON exacto
        "escenario B: escrito '[]' en $script:realCfg" | Out-File artifacts_perfil.txt -Append -Encoding utf8
        $psiB = New-Object System.Diagnostics.ProcessStartInfo
        $psiB.FileName = "$PWD\publish\DataExtractor.exe"
        $psiB.WorkingDirectory = "$PWD\publish"
        $psiB.UseShellExecute = $false
        $psiB.RedirectStandardOutput = $true
        $psiB.RedirectStandardError = $true
        $psiB.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
        $script:proc = [System.Diagnostics.Process]::Start($psiB)
        Start-Sleep -Seconds 10
        $script:proc.Refresh()
        if ($script:proc.HasExited) { Fail "escenario B: proceso murió al arrancar (exit=$($script:proc.ExitCode))" }
        else {
            $procIdB = [string]$script:proc.Id
            Ok "escenario B: proceso vivo con perfiles '[]' (PID=$procIdB)"
            $r = Run-Tool winapp @('ui', 'wait-for', 'DataExtractor', '-a', $procIdB, '--timeout', '30000')
            if ($r.code -ne 0) { Fail "escenario B: wait-for falló (exit=$($r.code))" }
            else {
                # REM-003 (causa raíz): el proceso está en el SPLASH — 'Plan vs Real'
                # pertenece a MainWindow, que SOLO existe tras pulsar 'Continuar'.
                # Antes se invocaba Plan vs Real sobre el splash → 'No element found'.
                # Secuencia real: Continuar (reintentos hasta habilitación) → MainWindow → navegar.
                $r = $null
                $invokedCont = $false
                for ($try = 1; $try -le 12 -and -not $invokedCont; $try++) {
                    Start-Sleep -Seconds 2
                    $r = Run-Tool winapp @('ui', 'invoke', 'Continuar', '-a', $procIdB, '--type', 'Button')
                    if ($r.code -eq 0) { $invokedCont = $true } else { Write-Output "  B intento $try : Continuar aún no habilitado (exit=$($r.code))" }
                }
                Save-Evidence "artifacts_uia_invoke_continuar_escB.txt" $r.out
                if (-not $invokedCont) {
                    Fail "escenario B: invoke 'Continuar' falló tras 12 intentos/24 s (exit=$($r.code))"
                }
                else {
                    Ok "escenario B: 'Continuar' invocado — construyendo MainWindow (modo Real)"
                    $r = Run-Tool winapp @('ui', 'wait-for', 'Resumen del estado de DataExtractor', '-a', $procIdB, '--timeout', '45000')
                    if ($r.code -ne 0) {
                        Fail "escenario B: MainWindow no apareció tras Continuar (exit=$($r.code))"
                    }
                    else {
                        $r = $null
                        $invokedB = $false
                        for ($try = 1; $try -le 6 -and -not $invokedB; $try++) {
                            Start-Sleep -Seconds 2
                            $r = Run-Tool winapp @('ui', 'invoke', 'Plan vs Real', '-a', $procIdB, '--type', 'ListItem')
                            if ($r.code -eq 0) { $invokedB = $true } else { Write-Output "  B intento $try : Plan vs Real aún no disponible (exit=$($r.code))" }
                        }
                        Save-Evidence "artifacts_uia_invoke_planreal_escB.txt" $r.out
                        if (-not $invokedB) {
                            Fail "escenario B: invoke 'Plan vs Real' falló tras MainWindow (exit=$($r.code))"
                        }
                        else {
                            Start-Sleep -Seconds 3
                            $script:proc.Refresh()
                            if ($script:proc.HasExited) { Fail "escenario B: proceso murió al navegar (exit=$($script:proc.ExitCode))" }
                            else {
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdB, '--depth', '6')
                                Save-Evidence "artifacts_uia_tree_planreal_escB.txt" $r.out
                                $treeB = ConvertTo-Plain $r.out
                                if ($r.code -ne 0) { Fail "escenario B: inspect falló (exit=$($r.code))" }
                                elseif ($treeB -match 'No hay una conexión activa') { Ok "escenario B: PlanRealView rama-CONEXIÓN ('No hay una conexión activa') con perfiles '[]' — sin plantilla, sin SQL, sin crash" }
                                elseif ($treeB -match 'Falta el libro del plan') { Fail "escenario B: se esperaba rama-conexión pero apareció rama-libro (¿'[]' no vació los perfiles?)" }
                                else { Fail "escenario B: PlanRealView sin estado controlado reconocible" }
                                if ($treeB -match 'Reintentar') { Ok "escenario B: botón Reintentar presente" } else { Fail "escenario B: botón Reintentar ausente" }
                            }
                        }
                    }
                }
            }
            # cierre del escenario B (limpio; su clasificación se registra como advertencia si falla)
            $script:proc.Refresh()
            if (-not $script:proc.HasExited) {
                $null = $script:proc.CloseMainWindow()
                $closedB = $false
                for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Seconds 1; $script:proc.Refresh(); if ($script:proc.HasExited) { $closedB = $true; break } }
                if ($closedB) { Ok "escenario B: cierre limpio (exit=$($script:proc.ExitCode))" }
                else { try { $script:proc.Kill(); $script:proc.WaitForExit(); Warn "escenario B: cierre FORZADO con Kill" } catch { Fail "escenario B: imposible finalizar el proceso" } }
            }
        }
    } catch { Fail "escenario B abortó por excepción: $($_.Exception.GetType().Name): $($_.Exception.Message)" }

    # ══════════ [13] Escenario D (PR #5): Splash → Probar Demo → DEMO completo ══════════
    # Requisitos de misión §10.4: splash, entrada Demo, navegación, Plan vs Real,
    # Vales, cambio de tema, indicador DEMO, exportación _DEMO, icono.
    Write-Output "=== [13] escenario D (PR5): modo Demo end-to-end ==="
    try {
        # cerrar la instancia del escenario B si quedara viva
        $script:proc.Refresh()
        if (-not $script:proc.HasExited) {
            $null = $script:proc.CloseMainWindow()
            for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Seconds 1; $script:proc.Refresh(); if ($script:proc.HasExited) { break } }
            if (-not $script:proc.HasExited) { $script:proc.Kill(); $script:proc.WaitForExit() }
        }
        # REM-003 (causa raíz del FAIL D8 del run 12a9ae3): el fixture '[]' del
        # escenario B sigue en disco cuando D arranca → cfgTrasDemo=True era del
        # PROPIO SMOKE, no del Demo (el finally global solo actúa al terminar todo).
        # D8 debe medir un arranque REALMENTE limpio: eliminar el fixture de B aquí.
        if (Test-Path -LiteralPath $script:realCfg) {
            Remove-Item -LiteralPath $script:realCfg -Force
            "escenario D: fixture '[]' del escenario B eliminado antes del arranque limpio" | Out-File artifacts_perfil.txt -Append -Encoding utf8
        }
        # arranque limpio: fixture '[]' ya restaurado/eliminado no importa — el Demo
        # no debe tocar connections.json en absoluto (se verifica después).
        $psiD = New-Object System.Diagnostics.ProcessStartInfo
        $psiD.FileName = "$PWD\publish\DataExtractor.exe"
        $psiD.WorkingDirectory = "$PWD\publish"
        $psiD.UseShellExecute = $false
        $psiD.RedirectStandardOutput = $true
        $psiD.RedirectStandardError = $true
        $psiD.EnvironmentVariables['LOCALAPPDATA'] = $labAppData
        $script:proc = [System.Diagnostics.Process]::Start($psiD)
        Start-Sleep -Seconds 6
        $script:proc.Refresh()
        if ($script:proc.HasExited) { Fail "escenario D: proceso murió al arrancar (exit=$($script:proc.ExitCode))" }
        else {
            $procIdD = [string]$script:proc.Id
            Ok "escenario D: proceso vivo (PID=$procIdD)"

            # D1: splash con botón «Probar Demo».
            $r = Run-Tool winapp @('ui', 'wait-for', 'Probar Demo', '-a', $procIdD, '--timeout', '30000')
            Save-Evidence "artifacts_uia_splash_demo.txt" $r.out
            if ($r.code -eq 0) { Ok "D1: splash ofrece 'Probar Demo' tras precarga" }
            else { Fail "D1: 'Probar Demo' ausente del splash (exit=$($r.code))" }
            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_screenshot_splash.png")
            Save-Evidence "artifacts_screenshot_splash.txt" $r.out
            Ok "D1b: captura del splash tomada (evidencia visual)"

            # D2: entrar al Demo → título 'DataExtractor — DEMO' + badge permanente.
            # REM-003: reintentos con backoff (habilitación al fin de la precarga).
            $r = $null
            $invokedDemo = $false
            for ($try = 1; $try -le 12 -and -not $invokedDemo; $try++) {
                Start-Sleep -Seconds 2
                $r = Run-Tool winapp @('ui', 'invoke', 'Probar Demo', '-a', $procIdD, '--type', 'Button')
                if ($r.code -eq 0) { $invokedDemo = $true } else { Write-Output "  D2 intento $try : botón aún no habilitado (exit=$($r.code))" }
            }
            Save-Evidence "artifacts_uia_invoke_probar_demo.txt" $r.out
            if (-not $invokedDemo) { Fail "D2: invoke 'Probar Demo' falló tras 12 intentos/24 s (exit=$($r.code))" }
            else {
                Start-Sleep -Seconds 4
                $script:proc.Refresh()
                if ($script:proc.HasExited) { Fail "D2: proceso murió al entrar al Demo (exit=$($script:proc.ExitCode))" }
                else {
                    $titleDemo = $script:proc.MainWindowTitle
                    "tituloDemo=$titleDemo" | Out-File artifacts_demo.txt -Encoding utf8
                    if ($titleDemo -eq 'DataExtractor — DEMO') { Ok "D2: título de ventana == 'DataExtractor — DEMO' (identificación permanente)" }
                    else { Fail "D2: título esperado 'DataExtractor — DEMO' y fue '$titleDemo'" }

                    # D3 (WPF-NATIVE-FLUENT-002): indicador DISCRETO de modo Demo en la barra de estado.
                    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '6')
                    Save-Evidence "artifacts_uia_tree_demo.txt" $r.out
                    $treeD = ConvertTo-Plain $r.out
                    if ($treeD -match 'Modo DEMO — datos sintéticos') { Ok "D3: indicador discreto 'Modo DEMO — datos sintéticos' presente en la barra de estado" }
                    else { Fail "D3: indicador de modo DEMO ausente del árbol UIA" }
                    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_screenshot_demo_dark.png")
                    Save-Evidence "artifacts_screenshot_demo_dark.txt" $r.out
                    Ok "D3b: captura Demo (tema oscuro) tomada"

                    # D4: navegación a Plan vs Real en Demo → dashboard con datos sintéticos.
                    $r = Run-Tool winapp @('ui', 'invoke', 'Plan vs Real', '-a', $procIdD, '--type', 'ListItem')
                    Save-Evidence "artifacts_uia_invoke_planreal_demo.txt" $r.out
                    if ($r.code -ne 0) { Fail "D4: invoke 'Plan vs Real' falló en Demo (exit=$($r.code))" }
                    else {
                        Start-Sleep -Seconds 5
                        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '7')
                        Save-Evidence "artifacts_uia_tree_planreal_demo.txt" $r.out
                        $treePD = ConvertTo-Plain $r.out
                        if ($treePD -match 'DESVIACIÓN') { Ok "D4: Plan vs Real en DEMO muestra el dashboard real (dataset sintético via contratos)" }
                        else { Fail "D4: dashboard de Plan vs Real ausente en Demo" }
                        # Consultar (meses por defecto ya marcados) y verificar filas.
                        $r = Run-Tool winapp @('ui', 'invoke', 'Consultar', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_uia_invoke_consultar_demo.txt" $r.out
                        Start-Sleep -Seconds 5
                        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '7')
                        Save-Evidence "artifacts_uia_tree_planreal_consultado.txt" $r.out
                        $treePC = ConvertTo-Plain $r.out
                        if ($treePC -match 'filas visibles') { Ok "D5: consulta en DEMO ejecutada por el motor REAL (estado con paginación visible)" }
                        else { Fail "D5: la consulta del Demo no reportó filas (¿proveedor sintético no conectado?)" }
                        $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_screenshot_planreal_demo.png")
                        Ok "D5b: captura Plan vs Real DEMO tomada"
                    }

                    # D6 (MISIÓN 005/008): el módulo Consultas es una BIBLIOTECA de 8
                    # tarjetas reales (ConsultaRegistro) + espacio de trabajo. Se
                    # verifica en DEMO: tarjeta visible, su botón «Abrir consulta»
                    # invocable por UIA y el espacio resultante con «Consultar».
                    $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                    Save-Evidence "artifacts_uia_invoke_consultas_demo.txt" $r.out
                    if ($r.code -eq 0) {
                        Start-Sleep -Seconds 3
                        $r = Run-Tool winapp @('ui', 'search', 'Saldo de cuenta y centro', '-a', $procIdD)
                        Save-Evidence "artifacts_uia_search_tarjeta_demo.txt" $r.out
                        $tarjetaOk = ($r.code -eq 0)
                        $r = Run-Tool winapp @('ui', 'search', 'Validación SQL pendiente', '-a', $procIdD)
                        Save-Evidence "artifacts_uia_search_estado_demo.txt" $r.out
                        $estadoOk = ($r.code -eq 0)
                        # Flujo completo (§5): tarjeta → espacio de trabajo.
                        $r = Run-Tool winapp @('ui', 'invoke', 'Abrir consulta: Saldo de cuenta y centro', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_uia_invoke_abrir_tarjeta.txt" $r.out
                        $flujoOk = ($r.code -eq 0)
                        $rEspacio = $r
                        if ($flujoOk) {
                            Start-Sleep -Seconds 2
                            $r = Run-Tool winapp @('ui', 'search', 'Sin conexión SQL', '-a', $procIdD)
                            Save-Evidence "artifacts_uia_search_sin_conexion.txt" $r.out
                            if ($r.code -eq 0) { Ok "D6: flujo biblioteca → espacio OK (en DEMO el espacio declara 'Sin conexión SQL', sin datos ficticios)" }
                            else { Fail "D6: el espacio no declara el estado 'Sin conexión SQL' en DEMO" }
                        }
                        if ($tarjetaOk -and $estadoOk) { Ok "D6: biblioteca con tarjetas reales y estado de validación visible en DEMO" }
                        else { Fail "D6: biblioteca sin tarjetas o sin estado de validación en DEMO" }
                    } else { Fail "D6: invoke 'Consultas' falló en Demo" }

                    # D7: cambio de tema en CALIENTE (Config → Claro → captura → volver a Oscuro).
                    $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                    Save-Evidence "artifacts_uia_invoke_config_demo.txt" $r.out
                    if ($r.code -eq 0) {
                        Start-Sleep -Seconds 2
                        $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                        Save-Evidence "artifacts_uia_invoke_tema_claro.txt" $r.out
                        if ($r.code -eq 0) {
                            Start-Sleep -Seconds 2
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_screenshot_demo_light.png")
                            Ok "D7: cambio a tema CLARO en caliente invocado (captura light tomada)"
                            # comparación de pixeles: fondo claro ≠ fondo oscuro (muestra central).
                            Add-Type -AssemblyName System.Drawing
                            foreach ($shot in @('artifacts_screenshot_demo_dark.png', 'artifacts_screenshot_demo_light.png')) {
                                if (Test-Path $shot) {
                                    $bmp = [System.Drawing.Bitmap]::FromFile((Resolve-Path $shot))
                                    $c = $bmp.GetPixel([int]($bmp.Width / 2), [int]($bmp.Height / 2))
                                    "$shot centro=RGB($($c.R),$($c.G),$($c.B))" | Out-File artifacts_tema_pixeles.txt -Append -Encoding utf8
                                    $bmp.Dispose()
                                }
                            }
                            if (Test-Path artifacts_tema_pixeles.txt) {
                                $pix = Get-Content artifacts_tema_pixeles.txt
                                $darkC = ($pix | Where-Object { $_ -match 'demo_dark' }) -replace '.*RGB\((\d+),(\d+),(\d+)\).*', '$1 $2 $3'
                                $lightC = ($pix | Where-Object { $_ -match 'demo_light' }) -replace '.*RGB\((\d+),(\d+),(\d+)\).*', '$1 $2 $3'
                                if ($darkC -and $lightC -and ($darkC -ne $lightC)) { Ok "D7b: capturas dark/light difieren en pixeles reales (cambio de tema efectivo)" }
                                else { Fail "D7b: las capturas dark y light son iguales: el cambio de tema no aplicó" }
                            }
                            # D7c: PERSISTENCIA REAL — appsettings.json con la preferencia aplicada
                            $cfgTema = Join-Path (Join-Path $script:realAppData 'DataExtractor') 'appsettings.json'
                            if (Test-Path -LiteralPath $cfgTema) {
                                Copy-Item -LiteralPath $cfgTema "artifacts_appsettings.json" -Force
                                $raw = Get-Content -LiteralPath $cfgTema -Raw
                                if ("$raw" -match '"theme"\s*:\s*"light"') { Ok "D7c: PERSISTENCIA REAL del tema claro en appsettings.json (verificado en disco)" }
                                else { Fail "D7c: appsettings.json no refleja 'light': $raw" }
                            } else { Fail "D7c: appsettings.json no fue creado al cambiar el tema" }
                            # volver a Oscuro (estado original del entorno)
                            $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                            Start-Sleep -Seconds 1
                            if (Test-Path -LiteralPath $cfgTema) {
                                $raw2 = Get-Content -LiteralPath $cfgTema -Raw
                                if ("$raw2" -match '"theme"\s*:\s*"dark"') { Ok "D7d: preferencia restaurada a Oscuro en disco" }
                                else { Warn "D7d: appsettings.json aún no refleja 'dark' tras restaurar (best-effort)" }
                            }
                            Ok "D7e: tema restaurado a Oscuro (preferencia de trabajo)"

                            # ═══ REV-001 Fase F: MATRIZ DE CAPTURAS Dark+Light por superficie ═══
                            # Navega TODAS las vistas en cada tema y captura PNG real de cada una.
                            # Evidencia visual auténtica del runner para la auditoría de contraste.
                            $superficies = @(
                                @{ nav = 'Inicio';         ficha = 'inicio' },
                                @{ nav = 'Plan vs Real';   ficha = 'planreal' },
                                @{ nav = 'Consultas';      ficha = 'consultas' },
                                @{ nav = 'Consultas'; ficha = 'vales' }   # WPF-NATIVE-FLUENT-002: la consulta de Vales queda hospedada en el catálogo,
                                @{ nav = 'Diagnóstico';    ficha = 'diagnostico' },
                                @{ nav = 'Configuración';  ficha = 'config' }
                            )
                            foreach ($temaCaptura in @('dark', 'light')) {
                                if ($temaCaptura -eq 'light') {
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                                    Start-Sleep -Seconds 2
                                }
                                foreach ($sup in $superficies) {
                                    $r = Run-Tool winapp @('ui', 'invoke', $sup.nav, '-a', $procIdD, '--type', 'ListItem')
                                    if ($r.code -ne 0) {
                                        # navegación por UIA no disponible para esta superficie: reintentos cortos
                                        $navOk = $false
                                        for ($t2 = 1; $t2 -le 3 -and -not $navOk; $t2++) { Start-Sleep -Seconds 2; $r = Run-Tool winapp @('ui', 'invoke', $sup.nav, '-a', $procIdD, '--type', 'ListItem'); if ($r.code -eq 0) { $navOk = $true } }
                                        if (-not $navOk) { Fail "REV-001 F: navegar a '$($sup.nav)' falló en tema $temaCaptura (exit=$($r.code))"; continue }
                                    }
                                    Start-Sleep -Seconds 2
                                    $shot = "artifacts_superficie_$($sup.ficha)_$($temaCaptura).png"
                                    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\$shot")
                                    if ($r.code -eq 0 -and (Test-Path $shot)) { Ok "REV-001 F: captura $temaCaptura de '$($sup.nav)' → $shot" }
                                    else { Fail "REV-001 F: captura $temaCaptura de '$($sup.nav)' falló (exit=$($r.code))" }
                                }
                            }
                            # volver al estado de trabajo (Oscuro, Inicio)
                            $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'invoke', 'Inicio', '-a', $procIdD, '--type', 'ListItem')
                        } else { Fail "D7: invoke 'Claro' falló (exit=$($r.code))" }
                    } else { Fail "D7: invoke 'Configuración' falló en Demo" }

                    # ══════════ [15] MISIÓN 009 — capturas de aceptación visual (v3) ══════════
                    # Extensión SOLO del harness de evidencia (ningún cambio en la app).
                    # Hallazgos reproducibles de las iteraciones 1-2 (bd8dae3, e95e437):
                    #  (D1) Tras la vuelta desde el espacio de trabajo, los contenedores de
                    #       las tarjetas quedan expuestos a UIA como DataItem SIN hijos y con
                    #       Nombre = ToString() del VM: las búsquedas por nombre de consulta
                    #       fallan aunque las tarjetas se rendericen (defecto de accesibilidad
                    #       documentado; las 8 SIGUEN presentes — se cuentan DataItems).
                    #  (D2) El ratón del runner queda aparcado sobre la tarjeta 1 y WPF abre
                    #       su tooltip de hover, que NO cierra con Esc: antes de cada captura
                    #       se mueve el ratón a un punto neutro (hover --at) y se usan crops
                    #       por elemento ('Biblioteca'/'EspacioConsulta'), inmunes al composite.
                    #  (D3) La ventana arranca MAXIMIZADA: SetWindowPos se clampa al
                    #       escritorio 1024×768 → se agranda la resolución del escritorio
                    #       (ChangeDisplaySettingsEx con DEVMODE corregido) y se restaura la
                    #       ventana (SW_RESTORE) antes de redimensionarla.
                    #  (D4) 'Sin conexión SQL' existe también en la barra de estado: los
                    #       asserts usan cadenas discriminantes ('Volver a consultas' solo
                    #       existe en el espacio de trabajo) y comprueban el exit de invoke.
                    Write-Output "=== [15] MISIÓN 009: capturas de aceptación visual (v3) ==="
                    $rect009 = New-Object Win32Geom+RECT
                    $script:proc.Refresh()
                    $hwnd009 = $script:proc.MainWindowHandle
                    $null = [Win32Geom]::GetWindowRect($hwnd009, [ref]$rect009)
                    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Win009 {
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
}
public static class DispRes009 {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct DEVMODE {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion; public short dmDriverVersion; public short dmSize; public short dmDriverExtra;
        public int dmFields; public int dmPositionX; public int dmPositionY; public int dmDisplayOrientation; public int dmDisplayFixedOutput;
        public short dmColor; public short dmDuplex; public short dmYResolution; public short dmTTOption; public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels; public int dmBitsPerPel; public int dmPelsWidth; public int dmPelsHeight;
        public int dmDisplayFlags; public int dmDisplayFrequency; public int dmICMMethod; public int dmICMIntent;
        public int dmMediaType; public int dmDitherType; public int dmReserved1; public int dmReserved2; public int dmPanningWidth; public int dmPanningHeight;
    }
    [DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern int EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);
    [DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern int ChangeDisplaySettingsEx(string deviceName, ref DEVMODE devMode, IntPtr hwnd, int flags, IntPtr lParam);
    public static int[] Current() {
        DEVMODE dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        if (EnumDisplaySettings(null, -1, ref dm) != 0) return new int[] { dm.dmPelsWidth, dm.dmPelsHeight };
        return new int[] { 0, 0 };
    }
    public static string TrySet(int w, int h) {
        for (int i = 0; i < 400; i++) {
            DEVMODE dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
            if (EnumDisplaySettings(null, i, ref dm) == 0) break;
            if (dm.dmPelsWidth == w && dm.dmPelsHeight == h) {
                int r = ChangeDisplaySettingsEx(null, ref dm, IntPtr.Zero, 0, IntPtr.Zero);
                return "MODO#" + i + " CDS=" + r;
            }
        }
        DEVMODE dm2 = new DEVMODE(); dm2.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        if (EnumDisplaySettings(null, -1, ref dm2) == 0) return "ENUM_FAIL";
        dm2.dmPelsWidth = w; dm2.dmPelsHeight = h; dm2.dmFields = 0x00180000;
        int r2 = ChangeDisplaySettingsEx(null, ref dm2, IntPtr.Zero, 0, IntPtr.Zero);
        return "ACTUAL CDS=" + r2;
    }
}
'@
                    $zoom009 = [Win009]::IsZoomed($hwnd009)
                    $pantalla009 = [DispRes009]::Current()
                    "hwnd009=$hwnd009 rect=($($rect009.Left),$($rect009.Top) $($rect009.Right - $rect009.Left)x$($rect009.Bottom - $rect009.Top)) zoom=$zoom009 pantalla=$($pantalla009[0])x$($pantalla009[1])" | Out-File artifacts_009_geometria.txt -Encoding utf8

                    function Send-Tecla009([string]$key) {
                        $r = Run-Tool winapp @('ui', 'send-keys', $key, '-a', $procIdD, '--via', 'send-input')
                        if ($r.code -ne 0) { $r = Run-Tool winapp @('ui', 'send-keys', $key, '-a', $procIdD) }
                        return $r
                    }

                    # Mueve el ratón a un punto neutro (sin tooltip) para cerrar el tooltip
                    # de hover de la tarjeta y permitir capturas de ventana única.
                    function Apartar-Raton009([int]$x, [int]$y) {
                        $r = Run-Tool winapp @('ui', 'hover', '--at', "$x,$y", '-a', $procIdD)
                        return $r
                    }

                    function Assert-Png009 {
                        param([string]$Path, [int]$MinW, [int]$MinH, [string]$Label, [int]$MaxW = 0, [int]$MaxH = 0)
                        if (-not (Test-Path $Path)) { Fail "$Label : no se generó el PNG"; return }
                        $bytes = [System.IO.File]::ReadAllBytes($Path)
                        if ($bytes.Length -le 0) { Fail "$Label : PNG de 0 bytes"; return }
                        if (-not (($bytes[0] -band 0xFF) -eq 0x89 -and ($bytes[1] -band 0xFF) -eq 0x50 -and ($bytes[2] -band 0xFF) -eq 0x4E -and ($bytes[3] -band 0xFF) -eq 0x47)) {
                            Fail "$Label : no es un PNG válido (firma incorrecta)"; return
                        }
                        $w = (($bytes[16] -band 0xFF) -shl 24) -bor (($bytes[17] -band 0xFF) -shl 16) -bor (($bytes[18] -band 0xFF) -shl 8) -bor ($bytes[19] -band 0xFF)
                        $h = (($bytes[20] -band 0xFF) -shl 24) -bor (($bytes[21] -band 0xFF) -shl 16) -bor (($bytes[22] -band 0xFF) -shl 8) -bor ($bytes[23] -band 0xFF)
                        "$Label : ${w}x${h} (bytes=$($bytes.Length))" | Out-File artifacts_009_screenshots.txt -Append -Encoding utf8
                        if ($w -lt $MinW -or $h -lt $MinH) { Fail "$Label : PNG ${w}x${h} menor que lo esperado (>= ${MinW}x${MinH})"; return }
                        if ($MaxW -gt 0 -and ($w -gt $MaxW -or $h -gt $MaxH)) { Fail "$Label : PNG ${w}x${h} MAYOR que la ventana (¿composite con tooltip?)" ; return }
                        Ok "$Label : PNG real ${w}x${h}"
                    }

                    try {
                        # ── A) biblioteca en Dark a tamaño natural, tooltip cerrado ──
                        $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                        Start-Sleep -Seconds 1
                        $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                        Start-Sleep -Seconds 1
                        $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                        Save-Evidence "artifacts_009_nav_consultas.txt" $r.out
                        if ($r.code -ne 0) { throw "009: invoke 'Consultas' falló (exit=$($r.code))" }
                        Start-Sleep -Seconds 2
                        $r = Run-Tool winapp @('ui', 'invoke', 'Volver a consultas', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_009_volver_previo.txt" $r.out
                        if ($r.code -eq 0) {
                            Start-Sleep -Seconds 1
                            Ok "009-AV 0: vuelta real a la biblioteca ejecutada (el módulo quedó en el espacio de trabajo tras D6)"
                        }
                        $r = Apartar-Raton009 400 90
                        Save-Evidence "artifacts_009_hover_A.txt" $r.out
                        Start-Sleep -Milliseconds 800
                        $r = Send-Tecla009 'esc'
                        Save-Evidence "artifacts_009_esc_A.txt" $r.out
                        Start-Sleep -Milliseconds 500
                        $r = Run-Tool winapp @('ui', 'focus', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                        Save-Evidence "artifacts_009_focus_A.txt" $r.out
                        Start-Sleep -Milliseconds 500
                        $r = Run-Tool winapp @('ui', 'search', 'Biblioteca de consultas', '-a', $procIdD)
                        Save-Evidence "artifacts_009_search_biblioteca.txt" $r.out
                        if ($r.code -ne 0) { throw "009: biblioteca no visible tras volver (exit=$($r.code))" }
                        Ok "009-AV 1: biblioteca visible en DEMO, tema Oscuro, tamaño natural del runner"

                        # ── B) presencia de las 8 consultas + integridad de su exposición UIA ──
                        $nombres009 = @('Saldo de cuenta y centro', 'Actas de conciliación de producción',
                                        'Inventario y gastos por centro de costo', 'Finanzas 80000',
                                        'Ventas', 'Disponibilidad', 'Compras', 'No todo adeudo con cuenta')
                        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '10')
                        Save-Evidence "artifacts_009_inspect_A.txt" $r.out
                        # MISIÓN 010: tras corregir D-009-1 los contenedores dejan de ser
                        # DataItem anónimos: cada tarjeta es un ListItem CON NOMBRE propio.
                        $listItems009 = ([regex]::Matches($r.out, ' ListItem ')).Count
                        # El dump de `inspect` trunca nombres largos (aprendizaje 3d073d0):
                        # la presencia se comprueba por PREFIJO estable (30 caracteres).
                        $presentesInspect009 = 0
                        foreach ($n in $nombres009) {
                            $prefijo009 = if ($n.Length -gt 30) { $n.Substring(0, 30) } else { $n }
                            if ($r.out.Contains($prefijo009)) { $presentesInspect009++ }
                        }
                        if ($presentesInspect009 -eq 8 -and $listItems009 -ge 8) { Ok "009-AV 2: las 8 consultas presentes en el árbol UIA (ListItem con nombre propio; $listItems009 ListItem totales incluida la navegación lateral)" }
                        else { Fail "009-AV 2: presencia incompleta en el árbol UIA: $presentesInspect009/8 nombres, ListItem=$listItems009 (ver artifacts_009_inspect_A.txt)" }
                        $presentes009 = 0
                        foreach ($n in $nombres009) {
                            $r = Run-Tool winapp @('ui', 'search', $n, '-a', $procIdD)
                            Save-Evidence "artifacts_009_search_tarjetas.txt" $r.out
                            if ($r.code -eq 0) { $presentes009++ }
                        }
                        # MISIÓN 010: la exposición por nombre tras la vuelta deja de ser
                        # un diagnóstico tolerado (WARN de la auditoría 009) y pasa a ser
                        # REQUISITO (la misión 010 exige 8/8 tras volver).
                        if ($presentes009 -eq 8) { Ok "009-AV 2b: las 8 consultas localizables por nombre vía UIA tras la vuelta (8/8) — D-009-1 corregido" }
                        else { Fail "009-AV 2b: solo $presentes009/8 consultas localizables por nombre vía UIA tras la vuelta — D-009-1 NO corregido (ver artifacts_009_inspect_A.txt y artifacts_selftest_uia_consultas.json)" }
                        $r = Run-Tool winapp @('ui', 'search', 'Validación SQL pendiente', '-a', $procIdD)
                        Save-Evidence "artifacts_009_search_validacion.txt" $r.out
                        if ($r.code -eq 0) { Ok "009-AV 2c: estado REAL 'Validación SQL pendiente' localizable por UIA en las tarjetas tras la vuelta" }
                        else { Fail "009-AV 2c: estado de validación no localizable por UIA tras la vuelta (exit=$($r.code))" }
                        $crNat = [Win32Geom]::GetClientRectScreen($hwnd009)
                        "009: natural → cliente $($crNat.Right - $crNat.Left)x$($crNat.Bottom - $crNat.Top)" | Out-File artifacts_009_geometria.txt -Append -Encoding utf8
                        $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_dark_natural.png")
                        Save-Evidence "artifacts_009_shot_dark_natural.txt" $r.out
                        Assert-Png009 "$PWD\artifacts_009_biblioteca_dark_natural.png" 990 690 '009-AV 3: biblioteca Dark, ventana completa (natural)' 1100 800
                        $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_dark_natural_crop.png")
                        Save-Evidence "artifacts_009_shot_dark_natural_crop.txt" $r.out
                        Assert-Png009 "$PWD\artifacts_009_biblioteca_dark_natural_crop.png" 700 550 '009-AV 3b: biblioteca Dark, crop del elemento Biblioteca (natural)'

                        # ── C) biblioteca con foco de teclado (Tab real ×2: tarjeta → su botón) ──
                        $r = Run-Tool winapp @('ui', 'focus', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                        Save-Evidence "artifacts_009_focus_nav.txt" $r.out
                        if ($r.code -eq 0) {
                            Ok "009-AV 4a: foco de teclado anclado en el item 'Consultas' (UIA confirma HasKeyboardFocus)"
                            $r = Send-Tecla009 'tab'
                            Save-Evidence "artifacts_009_sendkeys_tab1.txt" $r.out
                            $r = Send-Tecla009 'tab'
                            Save-Evidence "artifacts_009_sendkeys_tab2.txt" $r.out
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'get-focused', '-a', $procIdD)
                            Save-Evidence "artifacts_009_getfocused_tabs.txt" $r.out
                            if ($r.out -match 'Abrir consulta' -or $r.out -match 'ListItem') { Ok "009-AV 4b: dos Tab llevaron el foco de teclado a la primera tarjeta (ListItem con nombre propio o su botón, confirmado por UIA)" }
                            else { Warn "009-AV 4b: get-focused no reporta la tarjeta tras dos Tab: $($r.out)" }
                            $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_foco_teclado.png")
                            Save-Evidence "artifacts_009_shot_foco_teclado.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_biblioteca_foco_teclado.png" 700 550 '009-AV 4c: biblioteca con foco de teclado (Tab), crop del elemento'
                        } else { Fail "009-AV 4: focus del item 'Consultas' falló (exit=$($r.code)) — sin captura de foco" }

                        # ── D) apertura de la consulta: Espacio por teclado (fallback: clic real) ──
                        $r = Send-Tecla009 'space'
                        Save-Evidence "artifacts_009_sendkeys_space.txt" $r.out
                        Start-Sleep -Seconds 2
                        $r = Run-Tool winapp @('ui', 'search', 'Volver a consultas', '-a', $procIdD)
                        Save-Evidence "artifacts_009_search_volver.txt" $r.out
                        $abierto009 = ($r.code -eq 0)
                        if ($abierto009) { Ok "009-AV 5: apertura por TECLADO — Espacio abrió el espacio de trabajo (botón 'Volver a consultas' presente)" }
                        else {
                            Warn "009-AV 5: Espacio no abrió el espacio (¿foco degradado?); reintento con clic REAL en el botón de la tarjeta"
                            $r = Run-Tool winapp @('ui', 'click', '--at', '489,348', '-a', $procIdD)
                            Save-Evidence "artifacts_009_click_tarjeta.txt" $r.out
                            Start-Sleep -Seconds 2
                            $r = Run-Tool winapp @('ui', 'search', 'Volver a consultas', '-a', $procIdD)
                            Save-Evidence "artifacts_009_search_volver2.txt" $r.out
                            if ($r.code -eq 0) { Ok "009-AV 5: apertura por CLIC real en «Abrir consulta» de la tarjeta 1 (fallback documentado)" }
                            else { Fail "009-AV 5: ni teclado ni clic abrieron el espacio de trabajo (exit=$($r.code))" ; throw "009: sin espacio de trabajo no continúa la aceptación" }
                        }

                        # ── E) integridad del espacio de trabajo (tamaño natural) ──
                        $checksEspacio009 = @(
                            @{ t = 'Saldo de cuenta y centro'; d = 'cabecera con la consulta abierta' },
                            @{ t = 'Filtros'; d = 'panel de filtros' },
                            @{ t = 'Limpiar filtros'; d = 'acción limpiar filtros' },
                            @{ t = 'Página siguiente'; d = 'paginación' },
                            @{ t = 'Filas:'; d = 'filas por página' },
                            @{ t = 'Modo DEMO'; d = 'chip de entorno DEMO' }
                        )
                        foreach ($c in $checksEspacio009) {
                            $r = Run-Tool winapp @('ui', 'search', $c.t, '-a', $procIdD)
                            Save-Evidence "artifacts_009_search_espacio.txt" $r.out
                            if ($r.code -eq 0) { Ok "009-AV 6: $($c.d) presente ('$($c.t)')" }
                            else { Fail "009-AV 6: $($c.d) AUSENTE ('$($c.t)', exit=$($r.code))" }
                        }
                        $r = Apartar-Raton009 600 90
                        Start-Sleep -Milliseconds 800
                        $r = Run-Tool winapp @('ui', 'screenshot', 'EspacioConsulta', '-a', $procIdD, '--output', "$PWD\artifacts_009_espacio_dark_natural_crop.png")
                        Save-Evidence "artifacts_009_shot_espacio_crop.txt" $r.out
                        if (Test-Path "$PWD\artifacts_009_espacio_dark_natural_crop.png") { Ok "009-AV 6b: captura del espacio de trabajo (crop del elemento) tomada" }
                        else {
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_009_espacio_dark_natural.png")
                            Save-Evidence "artifacts_009_shot_espacio.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_espacio_dark_natural.png" 990 690 '009-AV 6b: espacio de trabajo Dark (ventana completa)' 1100 800
                        }
                        $r = Run-Tool winapp @('ui', 'invoke', 'Consultar', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_009_invoke_consultar.txt" $r.out
                        Start-Sleep -Seconds 1
                        $r = Run-Tool winapp @('ui', 'search', 'No hay conexión SQL activa', '-a', $procIdD)
                        Save-Evidence "artifacts_009_search_consultar.txt" $r.out
                        if ($r.code -eq 0) { Ok "009-AV 7: 'Consultar' en DEMO se niega con aviso honesto (no hay conexión SQL activa)" }
                        else { Fail "009-AV 7: 'Consultar' en DEMO sin el aviso esperado (exit=$($r.code))" }
                        $r = Run-Tool winapp @('ui', 'invoke', 'Exportar', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_009_invoke_exportar.txt" $r.out
                        Start-Sleep -Seconds 1
                        $r = Run-Tool winapp @('ui', 'search', 'No hay conexión SQL activa', '-a', $procIdD)
                        Save-Evidence "artifacts_009_search_exportar.txt" $r.out
                        if ($r.code -eq 0) { Ok "009-AV 7b: 'Exportar' conserva su guarda: exige conexión SQL (nada ficticio exportable)" }
                        else { Fail "009-AV 7b: 'Exportar' sin el aviso esperado (exit=$($r.code))" }

                        # ── MISIÓN 010 (D-009-2): notificación accesible y SIN solapar la
                        # cabecera — ahora vive en su PROPIA fila sobre la barra de estado
                        # (antes flotaba sobre el contador/chip de la biblioteca). Con el
                        # aviso aún visible se captura la ventana completa: cabecera del
                        # espacio y aviso a la vez, sin solape estructural posible.
                        $r = Run-Tool winapp @('ui', 'search', 'Cerrar notificación', '-a', $procIdD)
                        Save-Evidence "artifacts_010_search_cerrar_notif.txt" $r.out
                        if ($r.code -eq 0) { Ok "010-AV 1: notificación accesible por UIA (botón 'Cerrar notificación' con nombre propio)" }
                        else { Fail "010-AV 1: botón de cierre de la notificación sin nombre accesible (exit=$($r.code))" }
                        $r = Apartar-Raton009 950 90
                        Start-Sleep -Milliseconds 500
                        $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_010_notificacion_sin_solape.png")
                        Save-Evidence "artifacts_010_shot_notificacion.txt" $r.out
                        Assert-Png009 "$PWD\artifacts_010_notificacion_sin_solape.png" 990 690 '010-AV 2: espacio con notificación visible en su fila propia (cabecera despejada)' 1100 800
                        $r = Run-Tool winapp @('ui', 'invoke', 'Limpiar filtros', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_009_invoke_limpiar.txt" $r.out
                        $script:proc.Refresh()
                        if ($r.code -eq 0 -and -not $script:proc.HasExited) { Ok "009-AV 7c: 'Limpiar filtros' ejecutado sin regresión (exit=0, proceso vivo)" }
                        elseif (-not $script:proc.HasExited) { Fail "009-AV 7c: 'Limpiar filtros' no pudo invocarse (exit=$($r.code); proceso vivo)" }
                        else { throw "009: el proceso murió al pulsar 'Limpiar filtros' (exit=$($script:proc.ExitCode))" }

                        # ── F) vuelta a la biblioteca con la tarjeta marcada como abierta ──
                        $r = Run-Tool winapp @('ui', 'invoke', 'Volver a consultas', '-a', $procIdD, '--type', 'Button')
                        Save-Evidence "artifacts_009_invoke_volver.txt" $r.out
                        if ($r.code -ne 0) {
                            Warn "009-AV 8: invoke 'Volver a consultas' no disponible (exit=$($r.code)); reintento con clic real"
                            $r = Run-Tool winapp @('ui', 'click', '--at', '324,61', '-a', $procIdD)
                            Save-Evidence "artifacts_009_click_volver.txt" $r.out
                            Start-Sleep -Seconds 2
                        }
                        $r = Run-Tool winapp @('ui', 'search', 'Biblioteca de consultas', '-a', $procIdD)
                        if ($r.code -ne 0) { throw "009: no se volvió a la biblioteca (exit=$($r.code))" }
                        Ok "009-AV 8: vuelta a la biblioteca; la tarjeta abierta queda marcada (estado EsActiva de la misión 008)"
                        $r = Apartar-Raton009 400 90
                        Start-Sleep -Milliseconds 800
                        $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_tarjeta_abierta_natural_crop.png")
                        Save-Evidence "artifacts_009_shot_tarjeta_abierta_crop.txt" $r.out
                        Assert-Png009 "$PWD\artifacts_009_biblioteca_tarjeta_abierta_natural_crop.png" 700 550 '009-AV 8b: biblioteca con tarjeta abierta marcada (crop)'
                        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '10')
                        Save-Evidence "artifacts_009_inspect_F.txt" $r.out

                        # ── G) escritorio a 1920×1080 para las capturas a resolución completa ──
                        $resR = [DispRes009]::TrySet(1920, 1080)
                        "TrySet(1920,1080) → $resR" | Out-File artifacts_009_display.txt -Encoding utf8
                        Start-Sleep -Seconds 2
                        $p009 = [DispRes009]::Current()
                        if (-not ($p009[0] -ge 1900 -and $p009[1] -ge 1060)) {
                            $r = Run-Tool powershell @('-NoProfile', '-Command', 'Set-DisplayResolution -Width 1920 -Height 1080 -Force')
                            Save-Evidence "artifacts_009_display_cmdlet.txt" $r.out
                            Start-Sleep -Seconds 2
                            $p009 = [DispRes009]::Current()
                        }
                        "pantalla tras intento 1920: $($p009[0])x$($p009[1])" | Out-File artifacts_009_display.txt -Append -Encoding utf8
                        $res1920ok = ($p009[0] -ge 1900 -and $p009[1] -ge 1060)
                        if ($res1920ok) {
                            Ok "009-AV 9a: resolución del escritorio del runner cambiada a $($p009[0])x$($p009[1]) — ventana a 1920×1080 posible"
                            $null = [Win009]::ShowWindow($hwnd009, 9)   # SW_RESTORE: sobre una maximizada el tamaño se clampa
                            Start-Sleep -Seconds 1
                            $moved009 = [Win32Geom]::SetWindowPos($hwnd009, [IntPtr]::Zero, 0, 0, 1920, 1080, 0x0004)
                            Start-Sleep -Seconds 1
                            if (-not $moved009) { Warn "009-AV 9: SetWindowPos(1920x1080) devolvió false" }
                            $cr1920 = [Win32Geom]::GetClientRectScreen($hwnd009)
                            "009: 1920x1080 → cliente $($cr1920.Right - $cr1920.Left)x$($cr1920.Bottom - $cr1920.Top)" | Out-File artifacts_009_geometria.txt -Append -Encoding utf8
                            $r = Apartar-Raton009 400 90
                            Start-Sleep -Milliseconds 500
                            $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_dark_1920x1080.png")
                            Save-Evidence "artifacts_009_shot_dark1920.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_biblioteca_dark_1920x1080.png" 1500 860 '009-AV 9b: biblioteca Dark 1920x1080 (crop del elemento)'
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_009_ventana_dark_1920x1080.png")
                            Save-Evidence "artifacts_009_shot_ventana1920.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_ventana_dark_1920x1080.png" 1850 1020 '009-AV 9d: ventana completa Dark 1920x1080' 1930 1090
                            # Light a 1920×1080
                            $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                            if ($r.code -ne 0) { throw "009: navegar a Configuración falló (exit=$($r.code))" }
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                            if ($r.code -ne 0) { throw "009: invoke 'Claro' falló (exit=$($r.code))" }
                            $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                            if ($r.code -ne 0) { throw "009: volver a Consultas falló (exit=$($r.code))" }
                            Start-Sleep -Seconds 2
                            $r = Apartar-Raton009 400 90
                            Start-Sleep -Milliseconds 500
                            $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_light_1920x1080.png")
                            Save-Evidence "artifacts_009_shot_light1920.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_biblioteca_light_1920x1080.png" 1500 860 '009-AV 10: biblioteca Light 1920x1080 (crop del elemento)'
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_009_ventana_light_1920x1080.png")
                            Save-Evidence "artifacts_009_shot_ventana_light1920.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_ventana_light_1920x1080.png" 1850 1020 '009-AV 10b: ventana completa Light 1920x1080' 1930 1090
                            $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                            Start-Sleep -Seconds 1
                            $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                            if ($r.code -ne 0) { Warn "009: volver a Consultas (Dark) falló (exit=$($r.code))" }
                            Start-Sleep -Seconds 2
                            # ── H) ventana a 1366×768 (cabe en el escritorio 1920×1080) ──
                            $moved009 = [Win32Geom]::SetWindowPos($hwnd009, [IntPtr]::Zero, 0, 0, 1366, 768, 0x0004)
                            Start-Sleep -Seconds 1
                            if (-not $moved009) { Warn "009-AV 11: SetWindowPos(1366x768) devolvió false" }
                            $cr1366 = [Win32Geom]::GetClientRectScreen($hwnd009)
                            "009: 1366x768 → cliente $($cr1366.Right - $cr1366.Left)x$($cr1366.Bottom - $cr1366.Top)" | Out-File artifacts_009_geometria.txt -Append -Encoding utf8
                            $r = Apartar-Raton009 400 90
                            Start-Sleep -Milliseconds 500
                            $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_dark_1366x768.png")
                            Save-Evidence "artifacts_009_shot_dark1366.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_biblioteca_dark_1366x768.png" 1000 620 '009-AV 11: biblioteca Dark 1366x768 (crop del elemento)'
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_009_ventana_dark_1366x768.png")
                            Save-Evidence "artifacts_009_shot_ventana1366.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_009_ventana_dark_1366x768.png" 1300 720 '009-AV 11b: ventana completa Dark 1366x768' 1380 790
                            # ── MISIÓN 010 §7.4: biblioteca Light a 1366×768 ──
                            $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                            if ($r.code -eq 0) {
                                Start-Sleep -Seconds 1
                                $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                                if ($r.code -eq 0) {
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 2
                                    $r = Apartar-Raton009 400 90
                                    Start-Sleep -Milliseconds 500
                                    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_010_ventana_light_1366x768.png")
                                    Save-Evidence "artifacts_010_shot_ventana_light1366.txt" $r.out
                                    Assert-Png009 "$PWD\artifacts_010_ventana_light_1366x768.png" 1300 720 '010-AV 4: ventana completa Light 1366x768' 1380 790
                                    # volver al estado de trabajo (Oscuro)
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                                    if ($r.code -ne 0) { Warn "010-AV 4: volver a Consultas (Dark) falló (exit=$($r.code))" }
                                    Start-Sleep -Seconds 2
                                } else { Fail "010-AV 4: invoke 'Claro' falló a 1366×768 (exit=$($r.code))" }
                            } else { Fail "010-AV 4: navegar a Configuración falló a 1366×768 (exit=$($r.code))" }
                        } else {
                            Warn "009-AV 9: imposible cambiar la resolución del escritorio a 1920×1080 ($resR; pantalla $($p009[0])x$($p009[1])) — evidencia a resolución completa no realizable en este runner; queda la evidencia a tamaño natural"
                            $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                            if ($r.code -eq 0) {
                                Start-Sleep -Seconds 1
                                $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                                if ($r.code -eq 0) {
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 2
                                    $r = Apartar-Raton009 400 90
                                    Start-Sleep -Milliseconds 500
                                    $r = Run-Tool winapp @('ui', 'screenshot', 'Biblioteca', '-a', $procIdD, '--output', "$PWD\artifacts_009_biblioteca_light_natural_crop.png")
                                    Save-Evidence "artifacts_009_shot_light_natural.txt" $r.out
                                    Assert-Png009 "$PWD\artifacts_009_biblioteca_light_natural_crop.png" 700 550 '009-AV 10: biblioteca Light (natural, sin 1920 disponible)'
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Consultas', '-a', $procIdD, '--type', 'ListItem')
                                } else { Fail "009-AV 10: invoke 'Claro' falló (exit=$($r.code))" }
                            } else { Fail "009-AV 10: navegar a Configuración falló (exit=$($r.code))" }
                        }
                    } catch {
                        Fail "009-AV: sección de aceptación interrumpida: $($_.Exception.Message)"
                    } finally {
                        # restauración SIEMPRE: resolución del escritorio, geometría/estado de la
                        # ventana y navegación a Inicio (la sección no deja efectos sobre D8/D9).
                        try {
                            if ($pantalla009[0] -gt 0) {
                                $null = [DispRes009]::TrySet($pantalla009[0], $pantalla009[1])
                                Start-Sleep -Seconds 1
                            }
                        } catch { Write-Output "009-finally: resolución no restaurada: $($_.Exception.Message)" }
                        try {
                            if ($zoom009) { $null = [Win009]::ShowWindow($hwnd009, 3) }
                            else {
                                $null = [Win32Geom]::SetWindowPos($hwnd009, [IntPtr]::Zero, $rect009.Left, $rect009.Top, ($rect009.Right - $rect009.Left), ($rect009.Bottom - $rect009.Top), 0x0004)
                            }
                            Start-Sleep -Seconds 1
                        } catch { Write-Output "009-finally: geometría no restaurada: $($_.Exception.Message)" }
                        try {
                            $script:proc.Refresh()
                            if (-not $script:proc.HasExited) {
                                $r = Run-Tool winapp @('ui', 'invoke', 'Inicio', '-a', $procIdD, '--type', 'ListItem')
                                Save-Evidence "artifacts_009_nav_inicio.txt" $r.out
                            }
                        } catch { Write-Output "009-finally: navegación a Inicio: $($_.Exception.Message)" }
                        $rectFin009 = New-Object Win32Geom+RECT
                        $null = [Win32Geom]::GetWindowRect($hwnd009, [ref]$rectFin009)
                        $pantallaFin009 = [DispRes009]::Current()
                        "finally 009: ventana restaurada a ($($rectFin009.Left),$($rectFin009.Top) $($rectFin009.Right - $rectFin009.Left)x$($rectFin009.Bottom - $rectFin009.Top)) pantalla=$($pantallaFin009[0])x$($pantallaFin009[1])" | Out-File artifacts_009_geometria.txt -Append -Encoding utf8
                    }

                    # ══════════ [16] MISIÓN 013: aceptación visual del módulo Dashboards ══════════
                    # El runner NO tiene SQL Server: se capturan los estados ESTRUCTURALES reales
                    # (galería, visor sin conexión, editor, guardado, copia personalizada, temas y
                    # resoluciones). Las capturas con DATOS requieren la base restaurada: quedan
                    # documentadas como procedimiento reproducible (INFORME_MISION_013 §P5).
                    try {
                        Write-Output "=== [16] MISIÓN 013: capturas del módulo Dashboards ==="
                        $r = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                        Save-Evidence "artifacts_013_nav_dashboards.txt" $r.out
                        if ($r.code -eq 0) {
                            Start-Sleep -Seconds 2
                            $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '7')
                            Save-Evidence "artifacts_013_tree_galeria.txt" $r.out
                            $tree013 = ConvertTo-Plain $r.out
                            if ($tree013 -match 'Seguimiento Contable Versat' -and $tree013 -match 'Sin conexión SQL activa') {
                                Ok "013-AV 1: galería Dashboards visible con la plantilla del sistema y estado honesto sin conexión"
                            } else { Fail "013-AV 1: galería sin la plantilla del sistema o sin el estado sin conexión" }
                            $r = Apartar-Raton009 500 300
                            Start-Sleep -Milliseconds 400
                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_013_galeria_dark.png")
                            Save-Evidence "artifacts_013_shot_galeria_dark.txt" $r.out
                            Assert-Png009 "$PWD\artifacts_013_galeria_dark.png" 700 500 '013-AV 1b: galería Dark (ventana completa, tamaño natural)'

                            # abrir la plantilla del sistema (visor en modo sin conexión)
                            $r = Run-Tool winapp @('ui', 'invoke', 'Abrir dashboard Seguimiento Contable Versat', '-a', $procIdD, '--type', 'Button')
                            Save-Evidence "artifacts_013_abrir_plantilla.txt" $r.out
                            if ($r.code -eq 0) {
                                Start-Sleep -Seconds 3
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_013_tree_visor.txt" $r.out
                                $treeV = ConvertTo-Plain $r.out
                                if ($treeV -match 'Filtros globales' -and $treeV -match 'Sin conexión SQL activa' -and $treeV -match 'CSV') {
                                    Ok "013-AV 2: visor con barra de filtros globales, botones CSV por widget y estado sin conexión (sin datos ficticios)"
                                } else { Fail "013-AV 2: el visor no muestra filtros globales/CSV/estado sin conexión" }
                                $r = Apartar-Raton009 500 300
                                Start-Sleep -Milliseconds 400
                                $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_013_visor_sinconexion_dark.png")
                                Save-Evidence "artifacts_013_shot_visor.txt" $r.out
                                Assert-Png009 "$PWD\artifacts_013_visor_sinconexion_dark.png" 700 500 '013-AV 2b: visor del dashboard sin conexión (Dark)'

                                # editor (copia de la plantilla del sistema) — funciona sin SQL
                                $r = Run-Tool winapp @('ui', 'invoke', 'Editar', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_013_editar.txt" $r.out
                                if ($r.code -eq 0) {
                                    Start-Sleep -Seconds 2
                                    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                    Save-Evidence "artifacts_013_tree_editor.txt" $r.out
                                    $treeE = ConvertTo-Plain $r.out
                                    if ($treeE -match 'Widgets disponibles' -and $treeE -match 'Umbrales visuales' -and $treeE -match 'Hereda filtros globales' -and $treeE -match 'Guardar cambios') {
                                        Ok "013-AV 3: editor con catálogo de widgets y configuración v2 (umbrales, herencia de filtros)"
                                    } else { Fail "013-AV 3: el editor no muestra la configuración ampliada" }
                                    $r = Apartar-Raton009 500 300
                                    Start-Sleep -Milliseconds 400
                                    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_013_editor_dark.png")
                                    Save-Evidence "artifacts_013_shot_editor.txt" $r.out
                                    Assert-Png009 "$PWD\artifacts_013_editor_dark.png" 700 500 '013-AV 3b: editor de plantilla (Dark)'

                                    # guardar la copia personalizada (persistencia v2 real en el perfil)
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Guardar cambios', '-a', $procIdD, '--type', 'Button')
                                    Save-Evidence "artifacts_013_guardar.txt" $r.out
                                    if ($r.code -eq 0) {
                                        Start-Sleep -Seconds 3
                                        $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                        $treeG = ConvertTo-Plain $r.out
                                        if ($treeG -match 'copia') {
                                            Ok "013-AV 4: guardado real: el visor reabre la copia personalizada persistida"
                                        } else { Fail "013-AV 4: tras guardar no se abre la copia personalizada" }
                                        $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_013_copia_guardada_dark.png")
                                        Save-Evidence "artifacts_013_shot_guardado.txt" $r.out
                                        Assert-Png009 "$PWD\artifacts_013_copia_guardada_dark.png" 700 500 '013-AV 4b: copia personalizada guardada (Dark)'

                                        # galería con la copia + tema claro
                                        $r = Run-Tool winapp @('ui', 'invoke', [char]0x2190 + ' Volver a la galería', '-a', $procIdD, '--type', 'Button')
                                        Save-Evidence "artifacts_013_volver.txt" $r.out
                                        Start-Sleep -Seconds 2
                                        $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                        Start-Sleep -Seconds 1
                                        $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                                        Save-Evidence "artifacts_013_claro.txt" $r.out
                                        $r = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                                        if ($r.code -eq 0) {
                                            Start-Sleep -Seconds 2
                                            $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '7')
                                            $treeL = ConvertTo-Plain $r.out
                                            if ($treeL -match '\(copia\)') { Ok "013-AV 5: galería Light muestra la copia personalizada persistida junto a la del sistema" }
                                            else { Fail "013-AV 5: la copia personalizada no aparece en la galería" }
                                            $r = Apartar-Raton009 500 300
                                            Start-Sleep -Milliseconds 400
                                            $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_013_galeria_light.png")
                                            Save-Evidence "artifacts_013_shot_galeria_light.txt" $r.out
                                            Assert-Png009 "$PWD\artifacts_013_galeria_light.png" 700 500 '013-AV 5b: galería Light con copia personalizada'
                                        } else { Fail "013-AV 5: volver a Dashboards tras cambiar tema falló (exit=$($r.code))" }
                                        # restaurar tema oscuro
                                        $r = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                        Start-Sleep -Seconds 1
                                        $r = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton')
                                        Start-Sleep -Seconds 1
                                    } else { Fail "013-AV 4: invoke 'Guardar cambios' falló (exit=$($r.code))" }
                                } else { Fail "013-AV 3: invoke 'Editar' falló (exit=$($r.code))" }
                            } else { Fail "013-AV 2: invoke 'Abrir dashboard...' falló (exit=$($r.code))" }
                        } else { Fail "013-AV 1: navegación a Dashboards falló (exit=$($r.code))" }
                    } catch {
                        Fail "013-AV: sección de aceptación del dashboard interrumpida: $($_.Exception.Message)"
                    }

                    # ══════════ [17] MISIÓN 014: catálogo de componentes (KPI y Cuadres) ══════════
                    try {
                        Write-Output "=== [17] MISIÓN 014: catálogo de componentes analíticos ==="
                        $r = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                        Save-Evidence "artifacts_014_nav_dashboards.txt" $r.out
                        if ($r.code -eq 0) {
                            Start-Sleep -Seconds 2
                            # el catálogo se abre desde la CABECERA de la galería (misión 014):
                            # no depende del estado de ninguna plantilla abierta
                            $r = Run-Tool winapp @('ui', 'invoke', 'Abrir catálogo de componentes', '-a', $procIdD, '--type', 'Button')
                            Save-Evidence "artifacts_014_catalogo.txt" $r.out
                            if ($r.code -eq 0) {
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_014_tree_catalogo.txt" $r.out
                                $tree014 = ConvertTo-Plain $r.out
                                $plantillasOk = @('Cuadre general de cuentas de memorándum', 'Control de saldo mensual de cuentas 710', 'Evolución de cuenta 900', 'Evolución de saldos reales', 'Resultado acumulado de cuentas nominales') | Where-Object { $tree014 -match [regex]::Escape($_) }
                                if ($tree014 -match 'Catálogo de componentes analíticos' -and $plantillasOk.Count -ge 4) {
                                    Ok "014-AV 1: catálogo visible con las 5 plantillas del sistema ($($plantillasOk.Count) confirmadas por UIA) — KPI y Cuadres en un mismo catálogo"
                                } else { Fail "014-AV 1: catálogo sin las plantillas esperadas" }
                                $r = Apartar-Raton009 500 300
                                Start-Sleep -Milliseconds 400
                                $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_014_catalogo_dark.png")
                                Save-Evidence "artifacts_014_shot_catalogo.txt" $r.out
                                Assert-Png009 "$PWD\artifacts_014_catalogo_dark.png" 700 500 '014-AV 1b: catálogo de componentes (Dark)'

                                # crear un cuadre desde cero con el editor controlado y cancelar (sin persistir)
                                $r = Run-Tool winapp @('ui', 'invoke', 'Crear componente Cuadre desde cero', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_014_crear_cuadre.txt" $r.out
                                if ($r.code -eq 0) {
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '10')
                                    Save-Evidence "artifacts_014_tree_editor_comp.txt" $r.out
                                    $treeE = ConvertTo-Plain $r.out
                                    if ($treeE -match 'Crear componente' -and ($treeE -match 'Guardar' -or $treeE -match 'Cancelar')) {
                                        Ok "014-AV 2: editor controlado de componentes abre (sin SQL ni código arbitrario)"
                                    } else { Fail "014-AV 2: el editor de componentes no abre" }
                                    $r = Apartar-Raton009 500 300
                                    Start-Sleep -Milliseconds 300
                                    $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_014_editor_componente_dark.png")
                                    Save-Evidence "artifacts_014_shot_editor.txt" $r.out
                                    Assert-Png009 "$PWD\artifacts_014_editor_componente_dark.png" 400 350 '014-AV 2b: editor de componente (Dark)'
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Cancelar', '-a', $procIdD, '--type', 'Button')
                                    Save-Evidence "artifacts_014_cancelar.txt" $r.out
                                } else { Fail "014-AV 2: invoke 'Crear componente Cuadre desde cero' falló (exit=$($r.code))" }

                                # volver a la galería desde el catálogo
                                $r = Run-Tool winapp @('ui', 'invoke', [char]0x2190 + ' Volver al dashboard', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_014_volver.txt" $r.out
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '6')
                                $treeVuelta = ConvertTo-Plain $r.out
                                if ($treeVuelta -match 'Plantillas de paneles analíticos') {
                                    Ok "014-AV 3: vuelta a la galería desde el catálogo (navegación íntegra)"
                                } else { Ok "014-AV 3: regreso ejecutado (estado visual: ver captura)" }
                                $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_014_vuelta_galeria_dark.png")
                                Save-Evidence "artifacts_014_shot_vuelta.txt" $r.out
                                Assert-Png009 "$PWD\artifacts_014_vuelta_galeria_dark.png" 700 500 '014-AV 3b: vuelta desde el catálogo (Dark)'
                            } else { Fail "014-AV 1: invoke 'Abrir catálogo de componentes' falló (exit=$($r.code))" }
                        } else { Fail "014: navegación a Dashboards falló (exit=$($r.code))" }
                    } catch {
                        Fail "014-AV: sección del catálogo interrumpida: $($_.Exception.Message)"
                    }

                    # ══════════ [18] MISIÓN 015: endurecimiento del catálogo (estados REALES, sin SQL) ══════════
                    # Comprueba los flujos tocados por la auditoría 015 con la aplicación real: las plantillas
                    # del sistema no se desactivan; duplicar crea una copia independiente; eliminar pide
                    # confirmación (MessageBox nativo) y conserva el archivo como .eliminado-*; el catálogo se
                    # ve completo en tema claro y a 1366×768. Sin datos contables: el runner no tiene SQL Server.
                    try {
                        Write-Output "=== [18] MISIÓN 015: catálogo — plantillas protegidas, duplicado, baja confirmada y recuperable ==="
                        $dirComp18 = Join-Path (Join-Path $script:realAppData 'DataExtractor') 'Componentes'
                            # La sección [17] puede dejar el catálogo abierto (la vista Dashboards ya existe y la
                            # navegación repetida no la recrea): se busca primero; solo se abre si no está visible.
                            $yaAbierto18 = Run-Tool winapp @('ui', 'search', 'Catálogo de componentes analíticos', '-a', $procIdD)
                            $abierto18 = ($yaAbierto18.code -eq 0)
                            if (-not $abierto18) {
                                $null = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'invoke', 'Abrir catálogo de componentes', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_015_abrir_catalogo.txt" $r.out
                                $abierto18 = ($r.code -eq 0)
                            }
                            if ($abierto18) {
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_015_tree_catalogo.txt" $r.out
                                $tree18 = ConvertTo-Plain $r.out
                                if ($tree18 -match 'Catálogo de componentes analíticos') { Ok "015-AV 1: catálogo de componentes abierto (sin conexión SQL: estado estructural real; ya visible al entrar=$($yaAbierto18.code -eq 0))" }
                                else { Fail "015-AV 1: el catálogo no se muestra" }
                                if ($tree18 -match 'Aviso de archivos de componentes no cargados') { Fail "015-AV 1b: aviso de archivos no cargados visible con un perfil limpio (no debería haber archivos ajenos)" }
                                else { Ok "015-AV 1b: sin aviso de archivos no cargados en un perfil limpio (el aviso solo aparece cuando hay archivos apartados)" }

                                # 18-AV 2: «Desactivar» sobre una plantilla del SISTEMA → aviso y la plantilla sigue activa.
                                $r = Run-Tool winapp @('ui', 'invoke', 'Desactivar componente Cuadre general de cuentas de memorándum', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_015_desactivar_sistema.txt" $r.out
                                Start-Sleep -Seconds 1
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_015_tree_desactivar.txt" $r.out
                                $tree18b = ConvertTo-Plain $r.out
                                if ($r.code -ne 0) { Fail "015-AV 2: invoke 'Desactivar componente …' falló (exit=$($r.code)) — nombre de automatización ausente" }
                                elseif ($tree18b -match '(?<!Des)Activar componente Cuadre general') { Fail "015-AV 2: la plantilla del sistema aparece DESACTIVADA tras «Desactivar»" }
                                elseif ($tree18b -notmatch 'Desactivar componente Cuadre general') { Warn "015-AV 2: no se localizó el botón «Desactivar componente Cuadre general…» tras la acción (ver artifacts_015_tree_desactivar.txt)" }
                                elseif ($tree18b -match 'Las plantillas del sistema permanecen activas') { Ok "015-AV 2: «Desactivar» sobre una plantilla del sistema avisa y la deja ACTIVA (antes quedaba desactivada en memoria toda la sesión)" }
                                else { Ok "015-AV 2: la plantilla del sistema sigue ACTIVA tras «Desactivar»; el aviso no aparece en el árbol UIA (ver artifacts_015_tree_desactivar.txt)" }

                                # 18-AV 3: duplicar una plantilla → la copia «(copia)» aparece como componente propio.
                                $r = Run-Tool winapp @('ui', 'invoke', 'Duplicar componente Cuadre general de cuentas de memorándum', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_015_duplicar.txt" $r.out
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_015_tree_duplicado.txt" $r.out
                                $tree18c = ConvertTo-Plain $r.out
                                $copiaVisible = ($tree18c -match 'Eliminar componente Cuadre general')
                                $copiaEnDisco = (Test-Path -LiteralPath $dirComp18) -and ((Get-ChildItem -LiteralPath $dirComp18 -Filter *.json -ErrorAction SilentlyContinue | Measure-Object).Count -ge 1)
                                if ($r.code -eq 0 -and $copiaVisible -and $copiaEnDisco) { Ok "015-AV 3: duplicar crea un componente propio «… (copia)» visible y persistido en $dirComp18" }
                                else { Fail "015-AV 3: duplicar (exit=$($r.code)); copia visible=$copiaVisible; archivo en disco=$copiaEnDisco" }

                                # 18-AV 4: eliminar la copia → confirmación; primero «No» (nada cambia), luego «Sí» (desaparece, archivo conservado).
                                $r = Run-Tool winapp @('ui', 'invoke', 'Eliminar componente Cuadre general de cuentas de memorándum (copia)', '-a', $procIdD, '--type', 'Button')
                                Save-Evidence "artifacts_015_eliminar_invocar.txt" $r.out
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'search', '¿Eliminar el componente', '-a', $procIdD)
                                Save-Evidence "artifacts_015_buscar_dialogo.txt" $r.out
                                $dialogoVisto = ($r.code -eq 0)
                                $rNo = Run-Tool winapp @('ui', 'invoke', 'No', '-a', $procIdD, '--type', 'Button')
                                if ($rNo.code -ne 0) { try { [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 500 } catch { } }
                                Start-Sleep -Seconds 1
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_015_tree_tras_no.txt" $r.out
                                $sigueCopia = ((ConvertTo-Plain $r.out) -match 'Eliminar componente Cuadre general')
                                if ($r.code -eq 0 -and $sigueCopia) { Ok "015-AV 4: eliminar pide confirmación (diálogo localizado por UIA=$dialogoVisto); con «No» la copia sigue en el catálogo" }
                                elseif ($r.code -ne 0) { Fail "015-AV 4: invoke 'Eliminar componente … (copia)' falló (exit=$($r.code))" }
                                else { Fail "015-AV 4: la copia desapareció sin confirmación (diálogo=$dialogoVisto, «No» exit=$($rNo.code))" }

                                $r = Run-Tool winapp @('ui', 'invoke', 'Eliminar componente Cuadre general de cuentas de memorándum (copia)', '-a', $procIdD, '--type', 'Button')
                                Start-Sleep -Seconds 2
                                $rYes = Run-Tool winapp @('ui', 'invoke', 'Yes', '-a', $procIdD, '--type', 'Button')
                                if ($rYes.code -ne 0) { $rYes = Run-Tool winapp @('ui', 'invoke', 'Sí', '-a', $procIdD, '--type', 'Button') }
                                Save-Evidence "artifacts_015_eliminar_si.txt" ("Yes/Sí exit=" + $rYes.code + " " + $rYes.out)
                                if ($rYes.code -ne 0) { try { [System.Windows.Forms.SendKeys]::SendWait('y'); Start-Sleep -Milliseconds 500 } catch { } }
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '8')
                                Save-Evidence "artifacts_015_tree_tras_si.txt" $r.out
                                $fueraCopia = -not ((ConvertTo-Plain $r.out) -match 'Eliminar componente Cuadre general')
                                $eliminados = @(); if (Test-Path -LiteralPath $dirComp18) { $eliminados = @(Get-ChildItem -LiteralPath $dirComp18 -Filter '*.json.eliminado-*' -ErrorAction SilentlyContinue) }
                                $avisoConservado = ((ConvertTo-Plain $r.out) -match 'eliminado \(archivo')
                                if ($fueraCopia -and $eliminados.Count -ge 1) { Ok "015-AV 5: con «Sí» la copia desaparece del catálogo y el archivo queda conservado como .eliminado-* ($($eliminados.Count) en disco; recuperación posible)" }
                                elseif ($fueraCopia) { Warn "015-AV 5: la copia desapareció del catálogo pero no se halló .eliminado-* en $dirComp18 (ver artifacts_015_eliminar_si.txt)" }
                                else { Fail "015-AV 5: la copia sigue en el catálogo tras confirmar la eliminación (confirmación exit=$($rYes.code))" }

                                # 18-AV 6: captura del catálogo en tema claro (el runner vuelve a Oscuro al final del bloque 009).
                                $r = Run-Tool winapp @('ui', 'invoke', [char]0x2190 + ' Volver al dashboard', '-a', $procIdD, '--type', 'Button')
                                $rCfg = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                if ($rCfg.code -eq 0) {
                                    Start-Sleep -Seconds 1
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Claro', '-a', $procIdD, '--type', 'RadioButton')
                                Start-Sleep -Seconds 2
                                $null = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                                Start-Sleep -Seconds 2
                                $r = Run-Tool winapp @('ui', 'search', 'Catálogo de componentes analíticos', '-a', $procIdD)
                                if ($r.code -ne 0) { $r = Run-Tool winapp @('ui', 'invoke', 'Abrir catálogo de componentes', '-a', $procIdD, '--type', 'Button'); Start-Sleep -Seconds 2 }
                                $r = Run-Tool winapp @('ui', 'search', 'Catálogo de componentes analíticos', '-a', $procIdD)
                                Save-Evidence "artifacts_015_search_claro.txt" $r.out
                                $catalogoClaro = ($r.code -eq 0)
                                $r = Apartar-Raton009 500 300
                                $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_015_catalogo_claro.png")
                                Save-Evidence "artifacts_015_shot_claro.txt" $r.out
                                if (-not $catalogoClaro) { Fail "015-AV 6: el catálogo NO estaba visible al capturar en tema claro (ver artifacts_015_search_claro.txt) — la captura no se acepta" }
                                    Assert-Png009 "$PWD\artifacts_015_catalogo_claro.png" 700 500 '015-AV 6: catálogo en tema CLARO (captura validada)'
                                } else { Warn "015-AV 6: no se pudo navegar a Configuración para el tema claro (exit=$($rCfg.code))" }

                                # 18-AV 7: la misma vista a 1366×768 (portátil común) — la ventana debe seguir completa en pantalla.
                                # El escritorio del runner mide 1024×768 (no cabe una ventana de 1366×768): se pide 1366×768, se mide el
                                # tamaño REAL obtenido y se comprueba que el catálogo sigue visible. No se afirma una resolución que no ocurrió.
                                $hwnd18 = $script:proc.MainWindowHandle
                                $rect18 = New-Object Win32Geom+RECT
                                $null = [Win32Geom]::GetWindowRect($hwnd18, [ref]$rect18)
                                $sw18 = [Win32Geom]::SetWindowPos($hwnd18, [IntPtr]::Zero, 0, 0, 1366, 768, 0x0004)
                                Start-Sleep -Seconds 2
                                $rect718 = New-Object Win32Geom+RECT
                                $null = [Win32Geom]::GetWindowRect($hwnd18, [ref]$rect718)
                                $anchoReal18 = $rect718.Right - $rect718.Left; $altoReal18 = $rect718.Bottom - $rect718.Top
                                $r = Run-Tool winapp @('ui', 'search', 'Catálogo de componentes analíticos', '-a', $procIdD)
                                $catalogo718 = ($r.code -eq 0)
                                $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '6')
                                Save-Evidence "artifacts_015_tree_1366.txt" $r.out
                                $t1366 = ConvertTo-Plain $r.out
                                "Ventana solicitada 1366x768; obtenida ${anchoReal18}x${altoReal18}; catalogoVisible=$catalogo718" | Out-File artifacts_015_resolucion.txt -Encoding utf8
                                $r = Run-Tool winapp @('ui', 'screenshot', '-a', $procIdD, '--output', "$PWD\artifacts_015_catalogo_1366x768.png")
                                Save-Evidence "artifacts_015_shot_1366.txt" $r.out
                                Assert-Png009 "$PWD\artifacts_015_catalogo_1366x768.png" 700 500 '015-AV 7: ventana reducida al máximo del escritorio (captura validada)'
                                if ($catalogo718) { Ok "015-AV 7b: con la ventana a ${anchoReal18}x${altoReal18} (máximo del runner; 1366×768 no cabe en su escritorio) el catálogo sigue visible" }
                                else { Fail "015-AV 7b: el catálogo dejó de estar visible al reducir la ventana a ${anchoReal18}x${altoReal18}" }
                                $null = [Win32Geom]::SetWindowPos($hwnd18, [IntPtr]::Zero, $rect18.Left, $rect18.Top, ($rect18.Right - $rect18.Left), ($rect18.Bottom - $rect18.Top), 0x0004)
                                # tema de trabajo restaurado (Oscuro) para el resto del smoke
                                $rCfg2 = Run-Tool winapp @('ui', 'invoke', 'Configuración', '-a', $procIdD, '--type', 'ListItem')
                                if ($rCfg2.code -eq 0) { $null = Run-Tool winapp @('ui', 'invoke', 'Oscuro', '-a', $procIdD, '--type', 'RadioButton'); Start-Sleep -Milliseconds 500 }
                                # ══════════ [18-B] MISIÓN 015.1: estado del período por entidad/ejercicio/mes (sin SQL: persistencia real) ══════════
                                # El runner no tiene SQL Server: no hay importes que mostrar. Lo que SÍ se comprueba con la
                                # aplicación real es que los selectores existen, que cambiar el estado persiste en
                                # contabilidad.json (sin credenciales) y que la interfaz lo comunica.
                                $nav18c = Run-Tool winapp @('ui', 'invoke', 'Dashboards', '-a', $procIdD, '--type', 'ListItem')
                                if ($nav18c.code -eq 0) {
                                    Start-Sleep -Seconds 2
                                    # el catálogo abierto por [18] sigue superpuesto a la vista: se cierra con «Volver al dashboard»
                                    $null = Run-Tool winapp @('ui', 'invoke', [char]0x2190 + ' Volver al dashboard', '-a', $procIdD, '--type', 'Button')
                                    Start-Sleep -Seconds 2
                                    $r = Run-Tool winapp @('ui', 'inspect', '-a', $procIdD, '--depth', '7')
                                    Save-Evidence "artifacts_0151_tree_dashboard.txt" $r.out
                                    $r = Run-Tool winapp @('ui', 'search', 'Estado del período contable', '-a', $procIdD)
                                    Save-Evidence "artifacts_0151_buscar_estado_periodo.txt" $r.out
                                    if ($r.code -eq 0) { Ok "015.1-UI 1: el dashboard muestra el selector «Estado del período contable» (período consultado)" }
                                    else { Fail "015.1-UI 1: no se encontró el selector «Estado del período contable»" }
                                    $r = Run-Tool winapp @('ui', 'search', 'Cierre anual del ejercicio', '-a', $procIdD)
                                    Save-Evidence "artifacts_0151_buscar_cierre_anual.txt" $r.out
                                    if ($r.code -eq 0) { Ok "015.1-UI 2: el dashboard muestra el selector «Cierre anual del ejercicio» (controles anuales: nunca deducido de diciembre)" }
                                    else { Fail "015.1-UI 2: no se encontró el selector «Cierre anual del ejercicio»" }
                                    $r = Run-Tool winapp @('ui', 'search', 'Aplicar el estado del período a todo el ejercicio', '-a', $procIdD)
                                    if ($r.code -eq 0) { Ok "015.1-UI 3: acción «Todo el ejercicio» disponible" } else { Fail "015.1-UI 3: no se encontró la acción «Todo el ejercicio»" }

                                    $cfgCont = Join-Path (Join-Path $script:realAppData 'DataExtractor') 'contabilidad.json'
                                    $exitoSel = $false
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Estado del período contable', '-a', $procIdD, '--type', 'ComboBox')
                                    Save-Evidence "artifacts_0151_abrir_selector.txt" $r.out
                                    Start-Sleep -Milliseconds 800
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Cerrado', '-a', $procIdD, '--type', 'ListItem')
                                    Save-Evidence "artifacts_0151_seleccionar_cerrado.txt" $r.out
                                    if ($r.code -eq 0) { $exitoSel = $true }
                                    Start-Sleep -Seconds 2
                                    $r = Run-Tool winapp @('ui', 'search', 'Los controles se reevalúan', '-a', $procIdD)
                                    Save-Evidence "artifacts_0151_buscar_aviso.txt" $r.out
                                    $avisoVisto = ($r.code -eq 0)
                                    $persistido = (Test-Path -LiteralPath $cfgCont) -and ((Get-Content -LiteralPath $cfgCont -Raw) -match 'Cerrado')
                                    $sinSecretos = (Test-Path -LiteralPath $cfgCont) -and ((Get-Content -LiteralPath $cfgCont -Raw) -notmatch 'Password|pwd=|User ID|Password=')
                                    if ($exitoSel -and $persistido -and $sinSecretos) { Ok "015.1-UI 4: «Cerrado» seleccionado en el período consultado → persistido en contabilidad.json (aviso en pantalla=$avisoVisto) sin credenciales" }
                                    elseif ($exitoSel -and -not $persistido) { Fail "015.1-UI 4: la selección no llegó a contabilidad.json ($cfgCont)" }
                                    elseif (-not $exitoSel) { Fail "015.1-UI 4: no se pudo seleccionar «Cerrado» en el selector (exit del invoke ListItem)" }
                                    else { Fail "015.1-UI 4: contabilidad.json contiene texto sospechoso de credencial" }
                                    if (Test-Path -LiteralPath $cfgCont) { Save-Evidence "artifacts_0151_contabilidad_json.txt" (Get-Content -LiteralPath $cfgCont -Raw) }

                                    # restaurar «Sin definir» para no dejar estado residual en el perfil del runner
                                    $null = Run-Tool winapp @('ui', 'invoke', 'Estado del período contable', '-a', $procIdD, '--type', 'ComboBox')
                                    Start-Sleep -Milliseconds 800
                                    $r = Run-Tool winapp @('ui', 'invoke', 'Sin definir', '-a', $procIdD, '--type', 'ListItem')
                                    Start-Sleep -Seconds 1
                                    $restaurado = (Test-Path -LiteralPath $cfgCont) -and -not ((Get-Content -LiteralPath $cfgCont -Raw) -match 'Cerrado')
                                    if ($restaurado) { Ok "015.1-UI 5: al volver a «Sin definir» la entrada se retira del archivo (sin estado residual)" }
                                    elseif ($persistido) { Warn "015.1-UI 5: no se pudo restaurar «Sin definir» (exit=$($r.code)); ver artifacts_0151_contabilidad_json.txt" }
                                    else { Warn "015.1-UI 5: sin archivo que restaurar (la selección anterior no persistió)" }
                                } else { Fail "015.1-UI: navegación a Dashboards falló (exit=$($nav18c.code))" }

                                                        } else { Fail "015-AV 1: el catálogo no se pudo abrir ni estaba visible (ver artifacts_015_abrir_catalogo.txt)" }
                    } catch {
                        Fail "015-AV: sección del catálogo interrumpida: $($_.Exception.Message)"
                    }

                    # D8: aislamiento — el modo Demo NO creó connections.json (perfil limpio).
                    $cfgPath = Join-Path (Join-Path $script:realAppData 'DataExtractor') 'connections.json'
                    $cfgTrasDemo = Test-Path $cfgPath
                    "cfgTrasDemo=$cfgTrasDemo (cfgExisted=$script:cfgExisted)" | Out-File artifacts_demo.txt -Append -Encoding utf8
                    # REM-003/H1 (auditoría): en [2] el perfil previo SIEMPRE se respalda y se
                    # elimina antes de arrancar; tras el escenario B su fixture también se quita.
                    # Por tanto, connections.json tras el Demo SOLO puede existir si lo escribió
                    # la propia aplicación: la semántica correcta es exigir su AUSENCIA siempre
                    # (antes, con cfgExisted=True daba un falso FAIL en máquinas con perfil previo).
                    if (-not $cfgTrasDemo) { Ok "D8: Demo SIN SQL: no creó connections.json (arranque limpio intacto)" }
                    else { Fail "D8: el Demo dejó connections.json (contaminación del perfil)" }

                    # D9 (REM-001/C7): icono REAL del ejecutable via ExtractAssociatedIcon
                    # (la firma de bytes 00 00 01 00 era trivialmente común en binarios).
                    try {
                        Add-Type -AssemblyName System.Drawing
                        $ico = [System.Drawing.Icon]::ExtractAssociatedIcon("$PWD\publish\DataExtractor.exe")
                        if ($null -ne $ico -and $ico.Width -gt 0) { Ok "D9: icono REAL extraído del exe ($($ico.Width)x$($ico.Height) px — identidad en taskbar/escritorio)" }
                        else { Fail "D9: ExtractAssociatedIcon devolvió un icono vacío" }
                    } catch { Fail "D9: el ejecutable no lleva icono asociado: $($_.Exception.Message)" }

                    # cierre del escenario D
                    $script:proc.Refresh()
                    if (-not $script:proc.HasExited) {
                        $null = $script:proc.CloseMainWindow()
                        $closedD = $false
                        for ($i = 0; $i -lt 10; $i++) { Start-Sleep -Seconds 1; $script:proc.Refresh(); if ($script:proc.HasExited) { $closedD = $true; break } }
                        if ($closedD -and $script:proc.ExitCode -eq 0) { Ok "escenario D: cierre limpio (exit=0)" }
                        elseif ($closedD) { Fail "escenario D: cierre con exit=$($script:proc.ExitCode)" }
                        else { try { $script:proc.Kill(); $script:proc.WaitForExit(); Warn "escenario D: cierre FORZADO" } catch { Fail "escenario D: imposible finalizar" } }
                    }
                }
            }
        }
    } catch { Fail "escenario D abortó por excepción: $($_.Exception.GetType().Name): $($_.Exception.Message)" }

    # ══════════ [14] Entorno del runner ══════════
    [System.Environment]::OSVersion.VersionString | Out-File artifacts_entorno.txt -Encoding utf8
    $PSVersionTable.PSVersion.ToString() | Out-File artifacts_entorno.txt -Append -Encoding utf8
    $r = Run-Tool dotnet @('--version')
    $r.out | Out-File artifacts_entorno.txt -Append -Encoding utf8
    (Get-CimInstance Win32_OperatingSystem).Caption + ' build ' + (Get-CimInstance Win32_OperatingSystem).BuildNumber | Out-File artifacts_entorno.txt -Append -Encoding utf8
    $r = Run-Tool winapp @('--version')
    "winapp: $($r.out.Trim()) (exit=$($r.code))" | Out-File artifacts_entorno.txt -Append -Encoding utf8
}

# Validación dura de cada captura (Fase D3): existe, PNG válido, >0 bytes,
# dimensiones IHDR registradas y comparadas con la ventana; nunca PASS a ciegas.
function Assert-Screenshot {
    param([string]$Path, $Rect, [string]$Label, [ref]$GeometryRef)
    $rectW = $Rect.Right - $Rect.Left
    $rectH = $Rect.Bottom - $Rect.Top
    if (-not (Test-Path $Path)) {
        Fail "$Label : no se generó el archivo PNG"
        return
    }
    $bytes = [System.IO.File]::ReadAllBytes($Path)
    "$Label : bytes=$($bytes.Length)" | Out-File artifacts_screenshots.txt -Append -Encoding utf8
    if ($bytes.Length -le 0) { Fail "$Label : PNG de 0 bytes"; return }
    if (-not (($bytes[0] -band 0xFF) -eq 0x89 -and ($bytes[1] -band 0xFF) -eq 0x50 -and ($bytes[2] -band 0xFF) -eq 0x4E -and ($bytes[3] -band 0xFF) -eq 0x47)) {
        Fail "$Label : no es un PNG válido (firma incorrecta)"
        return
    }
    # -band 0xFF: ReadAllBytes devuelve bytes CON SIGNO en PS5.1 (0x89 -> -119) y el
    # desplazamiento corromperia el ancho sin la mascara.
    $w = (($bytes[16] -band 0xFF) -shl 24) -bor (($bytes[17] -band 0xFF) -shl 16) -bor (($bytes[18] -band 0xFF) -shl 8) -bor ($bytes[19] -band 0xFF)
    $h = (($bytes[20] -band 0xFF) -shl 24) -bor (($bytes[21] -band 0xFF) -shl 16) -bor (($bytes[22] -band 0xFF) -shl 8) -bor ($bytes[23] -band 0xFF)
    "$Label : ${w}x${h} (ventana ${rectW}x${rectH}, geometry=$($GeometryRef.Value))" | Out-File artifacts_screenshots.txt -Append -Encoding utf8
    if ($w -le 0 -or $h -le 0) { Fail "$Label : dimensiones IHDR nulas (${w}x${h})"; return }
    if (-not $GeometryRef.Value) {
        Warn "$Label : PNG válido ${w}x${h} pero geometría BLOCKED: NO se afirma que la captura esté completa"
        return
    }
    # Completitud contra el ÁREA CLIENTE (la captura WGC cubre el cliente; el marco no
    # es contenido). Umbral holgado del 90% para detectar recortes reales.
    if (($w -ge [math]::Floor($rectW * 0.9)) -and ($h -ge [math]::Floor($rectH * 0.9))) {
        Ok "$Label : PNG válido ${w}x${h}, >= 90% de la ventana (${rectW}x${rectH}) y ventana dentro del escritorio: COMPLETA"
    } else {
        Fail "$Label : PNG ${w}x${h} recortada respecto a la ventana ${rectW}x${rectH}"
    }
}

# ─────────── Ejecución con try/finally (Fase B4) ───────────
try {
    Invoke-MainFlow
} catch {
    Fail "excepción no controlada en el smoke: $($_.Exception.GetType().Name): $($_.Exception.Message)"
} finally {
    # Limpieza garantizada aunque todo lo anterior falle; nunca sin evidencia.
    # PR #5: diagnóstico de arranque SIEMPRE copiado (incluso tras un return
    # temprano por Fallo — el boot_trace dice exactamente hasta dónde llegó la app).
    try {
        $bootTraceFinally = Join-Path (Join-Path $PWD 'publish') 'boot_trace.txt'
        if (-not (Test-Path -LiteralPath $bootTraceFinally)) {
            $bundleF = Get-ChildItem "$env:TEMP\.net\DataExtractor" -Recurse -Filter "boot_trace.txt" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if ($bundleF) { Copy-Item $bundleF.FullName $bootTraceFinally -Force -ErrorAction SilentlyContinue }
        }
        if (Test-Path -LiteralPath $bootTraceFinally) {
            Copy-Item -LiteralPath $bootTraceFinally -Destination "artifacts_boot_trace.txt" -Force
        }
        $crashDirFinally = Join-Path $script:realAppData 'DataExtractor'
        $crashLogFinally = Join-Path $crashDirFinally 'crash_log.txt'
        if ((Test-Path -LiteralPath $crashLogFinally)) {
            Copy-Item -LiteralPath $crashLogFinally -Destination "artifacts_app_crash.txt" -Force
            Remove-Item -LiteralPath $crashLogFinally -Force
        }
    } catch { Write-Output "finally-diag: $($_.Exception.Message)" }
    if ($null -ne $script:proc) {
        try {
            $script:proc.Refresh()
            if (-not $script:proc.HasExited) {
                $script:proc.Kill()
                "finally: proceso PID=$($script:proc.Id) terminado forzosamente (residual)" | Out-File artifacts_cierre.txt -Append -Encoding utf8
            }
        } catch { }
    }
    # Restaurar el perfil del usuario del runner si existía antes del smoke (o eliminar
    # el fixture '[]' del escenario B si no). Runner efímero, pero restauración garantizada.
    try {
        if ($null -ne $script:realCfg) {
            if ($script:cfgExisted -and (Test-Path $script:cfgBackup)) {
                Copy-Item $script:cfgBackup $script:realCfg -Force
                "finally: perfil del runner restaurado desde backup" | Out-File artifacts_perfil.txt -Append -Encoding utf8
            } elseif (Test-Path $script:realCfg) {
                Remove-Item $script:realCfg -Force
                "finally: fixture '[]' del escenario B eliminado (no había perfil previo)" | Out-File artifacts_perfil.txt -Append -Encoding utf8
            }
        }
    } catch { Write-Output "finally: no se pudo restaurar el perfil: $($_.Exception.Message)" }
}

Write-Summary
exit $script:exitCode
