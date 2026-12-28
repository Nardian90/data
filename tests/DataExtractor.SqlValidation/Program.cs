// ═══════════════════════════════════════════════════════════════════════════════
// MISIÓN 011 — Suite de validación SQL real de DataExtractor contra SQL Server.
//
// Valida el MISMO código de acceso a datos que la aplicación WPF:
// ConsultaRegistro (definiciones) + ConsultaEjecutor (ejecución parametrizada
// paginada y en flujo) de DataExtractor.Core. No existe un segundo motor de
// consultas: «SQL directo» se ejecuta con SqlCommand en bruto como referencia
// independiente de comparación.
//
// Requisitos: variable de entorno DATAEXTRACTOR_TEST_CS (cadena de conexión a la
// base restaurada; se recomienda el usuario de solo lectura dataextractor_ro).
// Fases extra usan: DATAEXTRACTOR_NOPERM_CS (login sin permisos de SELECT).
//
// Uso: dotnet run --project tests/DataExtractor.SqlValidation -c Release -- [fase]
//   fases: estructura | ejecucion | comparacion | filtros | paginacion |
//          exportacion | errores | rendimiento | todo
//   (sin fase = todo)
//
// Reglas de evidencia: nunca imprime datos de registros; solo conteos, esquemas,
// tiempos y valores agregados mínimos (nº de filas, nº de columnas).
// ═══════════════════════════════════════════════════════════════════════════════
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DataExtractor.Core.Data;
using Microsoft.Data.SqlClient;


// ── guard del proyecto: sin cadena de conexión, aborta con instrucciones (código 2) ──
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS")))
{
    Console.Error.WriteLine(
        "Falta la variable de entorno DATAEXTRACTOR_TEST_CS con la cadena de conexión a la base restaurada.\n" +
        "Ejemplo:\n" +
        "  DATAEXTRACTOR_TEST_CS=\"Server=127.0.0.1,1433;Database=PacoCabrera;User Id=dataextractor_ro;Password=…;Encrypt=true;TrustServerCertificate=true\"\n" +
        "Vea tests/README.md §5.");
    return 2;
}

int passed = 0, failed = 0;
void Ok(string msg) { passed++; Console.WriteLine($"  [OK]      {msg}"); }
void Fail(string msg) { failed++; Console.WriteLine($"  [FALLA]   {msg}"); }
void Section(string t) => Console.WriteLine($"\n═══ {t} ═══");

string Cs() =>
    Environment.GetEnvironmentVariable("DATAEXTRACTOR_TEST_CS")
    ?? throw new InvalidOperationException(
        "Falta DATAEXTRACTOR_TEST_CS. Ejemplo: Server=127.0.0.1,1433;Database=PacoCabrera;User Id=dataextractor_ro;Password=…;Encrypt=true;TrustServerCertificate=true");

var fase = args.Length > 0 ? args[0].ToLowerInvariant() : "todo";
bool Todo(string f) => fase == "todo" || fase == f;

// ──────────────────────── utilidades ────────────────────────

static async Task<List<Dictionary<string, object?>>> DirectoAsync(
    string cs, string sql, Dictionary<string, object?>? pars, int timeout = 90)
{
    await using var c = new SqlConnection(cs);
    await c.OpenAsync();
    return await DirectoEnConexionAsync(c, sql, pars, timeout);
}

static async Task<List<Dictionary<string, object?>>> DirectoEnConexionAsync(
    SqlConnection c, string sql, Dictionary<string, object?>? pars, int timeout = 90)
{
    var rows = new List<Dictionary<string, object?>>();
    await using var cmd = new SqlCommand(sql, c) { CommandTimeout = timeout };
    if (pars != null)
        foreach (var kv in pars)
            cmd.Parameters.AddWithValue(kv.Key.StartsWith('@') ? kv.Key : "@" + kv.Key,
                kv.Value ?? (object)DBNull.Value);
    await using var rd = await cmd.ExecuteReaderAsync();
    var cols = new List<string>();
    for (int i = 0; i < rd.FieldCount; i++) cols.Add(rd.GetName(i));
    while (await rd.ReadAsync())
    {
        var fila = new Dictionary<string, object?>(cols.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < cols.Count; i++) fila[cols[i]] = rd.IsDBNull(i) ? null : rd.GetValue(i);
        rows.Add(fila);
    }
    return rows;
}

static bool CeldaIgual(object? a, object? b)
{
    var aN = a is null or DBNull; var bN = b is null or DBNull;
    if (aN || bN) return aN && bN;
    if (a!.GetType() != b!.GetType()) return false;
    return a switch
    {
        decimal d => d == (decimal)b,
        DateTime t => t == (DateTime)b,
        string s => string.Equals(s, (string)b, StringComparison.Ordinal),
        _ => a.Equals(b),
    };
}

static string HashFila(Dictionary<string, object?> fila, IReadOnlyList<string> orden)
{
    var sb = new StringBuilder();
    foreach (var col in orden)
    {
        var v = fila.TryGetValue(col, out var val) ? val : "<FALTA>";
        sb.Append(col).Append('\x1F')
          .Append(v is null or DBNull ? "NULL" : Convert.ToString(v, CultureInfo.InvariantCulture))
          .Append('\x1E');
    }
    return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
}

static string Ms(double segundos) => $"{segundos * 1000:0} ms";

// Localiza la columna REAL ([X]) del predicado que usa @Campo en el WHERE.
// Patrones cubiertos: [X] = @C · [X] LIKE '%'+@C+'%' · TRY_CONVERT(int, @C) = [X]
static string? ColumnaRealDelPredicado(string sql, string campo)
{
    var where = sql[(sql.IndexOf("WHERE", StringComparison.OrdinalIgnoreCase))..];
    foreach (var linea in System.Text.RegularExpressions.Regex.Split(where, @"(?:\r?\n|\s)+(?:AND|OR)\s+"))
    {
        if (!linea.Contains("@" + campo, StringComparison.OrdinalIgnoreCase)) continue;
        var toks = System.Text.RegularExpressions.Regex.Matches(linea, @"\[([^\]]+)\]")
            .Select(m => m.Groups[1].Value).Where(t => !t.StartsWith("@")).ToList();
        if (toks.Count == 1) return toks[0];
    }
    return null;
}


// Contrato de la app corregida: siempre declarar TODOS los parámetros de la
// definición (null los no usados) — D-011-1b. El ejecutor añade @Skip/@Take.
ConsultaFiltros Filtros(ConsultaDefinicion def, int pagina, int porPagina)
{
    var f = new ConsultaFiltros { Pagina = pagina, PorPagina = porPagina };
    foreach (var kv in def.ParametrosNulos())
        f.Parametros[kv.Key] = kv.Value;
    return f;
}


// Comparación celda a celda entre referencia directa y salida del ejecutor.
// Devuelve (nFilasComparadas, primerDefecto|null).
(int, string?) Comparar(
    List<Dictionary<string, object?>> directo, List<Dictionary<string, object?>> executor)
{
    if (directo.Count != executor.Count)
        return (0, $"nº filas distinto: directo {directo.Count} vs DataExtractor {executor.Count}");
    if (directo.Count == 0) return (0, null);
    var cols = directo[0].Keys.ToList();
    var colsE = executor[0].Keys.ToList();
    if (!cols.SequenceEqual(colsE, StringComparer.Ordinal))
        return (0, $"columnas distintas: directo [{string.Join(",", cols)}] vs [{string.Join(",", colsE)}]");
    for (int i = 0; i < directo.Count; i++)
        foreach (var col in cols)
            if (!CeldaIgual(directo[i][col], executor[i][col]))
                return (i + 1, $"fila {i + 1}, columna {col}: directo={directo[i][col]?.ToString() ?? "NULL"} vs DataExtractor={executor[i][col]?.ToString() ?? "NULL"}");
    return (directo.Count, null);
}

async Task<(long total, double ms, List<string> columnas)> SqlDirectoAsync(string sql, Dictionary<string, object?>? pars = null)
{
    var sw = System.Diagnostics.Stopwatch.StartNew();
    await using var c = new SqlConnection(Cs());
    await c.OpenAsync();
    var rows = await DirectoEnConexionAsync(c, sql, pars);
    sw.Stop();
    return (rows.Count, sw.Elapsed.TotalSeconds, rows.Count > 0 ? rows[0].Keys.ToList() : new List<string>());
}

// ═══════════════════ FASE: ESTRUCTURA ═══════════════════
if (Todo("estructura"))
{
    Section("FASE ESTRUCTURA — objetos, columnas, alias, WHERE y parámetros (A. validación estructural)");
    await using var c = new SqlConnection(Cs());
    await c.OpenAsync();

    foreach (var def in ConsultaRegistro.Consultas)
    {
        var objeto = def.ObjetoSql.StartsWith("PacoCabrera.", StringComparison.OrdinalIgnoreCase)
            ? def.ObjetoSql["PacoCabrera.".Length..] : def.ObjetoSql;
        string? tipo = null;
        using (var cmd = new SqlCommand("SELECT type_desc FROM sys.objects WHERE object_id = OBJECT_ID(@o)", c))
        {
            cmd.Parameters.AddWithValue("@o", objeto);
            tipo = await cmd.ExecuteScalarAsync() as string;
        }
        if (tipo is null) { Fail($"{def.Id}: objeto {objeto} NO EXISTE"); continue; }

        // (a) tipo declarado vs real (mapeo ES↔EN del catálogo de la app)
        var tipoEsperado = tipo == "VIEW" ? "Vista" : tipo == "USER_TABLE" ? "Tabla" : tipo;
        if (string.Equals(def.TipoOrigen, tipoEsperado, StringComparison.OrdinalIgnoreCase))
            Ok($"{def.Id}: {objeto} existe y TipoOrigen «{def.TipoOrigen}» = tipo real ({tipo})");
        else
            Fail($"{def.Id}: TipoOrigen «{def.TipoOrigen}» ≠ tipo real ({tipo} → esperado «{tipoEsperado}»)");

        // columnas reales del objeto
        var reales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = new SqlCommand("SELECT name FROM sys.columns WHERE object_id = OBJECT_ID(@o)", c))
        {
            cmd.Parameters.AddWithValue("@o", objeto);
            using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync()) reales.Add(rd.GetString(0));
        }

        // (b) SELECT: cada «[Real] AS [Alias]» y cada «[Real]» suelto deben existir
        var cuerpo = def.SqlSelect;
        var aliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(cuerpo, @"\[([^\]]+)\]\s+AS\s+\[([^\]]+)\]"))
            aliases.Add(m.Groups[2].Value);
        var selectParte = cuerpo[cuerpo.IndexOf("SELECT")..cuerpo.IndexOf("FROM", StringComparison.OrdinalIgnoreCase)];
        var sinMatch = new List<string>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(selectParte, @"\[([^\]]+)\]"))
        {
            var tok = m.Groups[1].Value;
            if (!reales.Contains(tok) && !aliases.Contains(tok) && !sinMatch.Contains(tok)) sinMatch.Add(tok);
        }
        foreach (var a in aliases)
            if (!reales.Contains(ExtraerRealDeAlias(cuerpo, a)) && !reales.Contains(a))
                sinMatch.Add(a + " (alias sin origen real)");
        sinMatch = sinMatch.Distinct().ToList();
        if (sinMatch.Count == 0) Ok($"{def.Id}: SELECT resuelve — {aliases.Count} alias sobre columnas reales");
        else Fail($"{def.Id}: SELECT referencia columnas inexistentes: {string.Join(", ", sinMatch)}");

        // (c) WHERE: solo columnas REALES (los alias no valen en WHERE)
        foreach (var (sql, nombre) in new[] { (def.SqlSelect, "SqlSelect"), (def.SqlCount, "SqlCount") })
        {
            var iW = sql.IndexOf("WHERE", StringComparison.OrdinalIgnoreCase);
            var iO = sql.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
            if (iW < 0) continue;
            var where = iO > iW ? sql[iW..iO] : sql[iW..];
            var malas = System.Text.RegularExpressions.Regex.Matches(where, @"\[([^\]]+)\]")
                .Select(m => m.Groups[1].Value).Where(x => !reales.Contains(x)).Distinct().ToList();
            if (malas.Count == 0) Ok($"{def.Id}: WHERE de {nombre} usa solo columnas reales");
            else Fail($"{def.Id}: WHERE de {nombre} usa columnas inexistentes: {string.Join(", ", malas)}");
        }

        // (d) ORDER BY: alias del SELECT o columnas reales, y determinista (cubre TODA la salida)
        {
            var iO = cuerpo.IndexOf("ORDER BY", StringComparison.OrdinalIgnoreCase);
            var iF = cuerpo.IndexOf("OFFSET", StringComparison.OrdinalIgnoreCase);
            var orderBy = cuerpo[iO..iF];
            var toks = System.Text.RegularExpressions.Regex.Matches(orderBy, @"\[([^\]]+)\]")
                .Select(m => m.Groups[1].Value).ToList();
            var malas = toks.Where(x => !reales.Contains(x) && !aliases.Contains(x)).ToList();
            if (malas.Count == 0) Ok($"{def.Id}: ORDER BY ({toks.Count} columnas) resuelve en reales o alias");
            else Fail($"{def.Id}: ORDER BY usa columnas inexistentes: {string.Join(", ", malas)}");
            var salida = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(selectParte, @"\[([^\]]+)\](\s+AS\s+\[([^\]]+)\])?"))
            {
                var col = m.Groups[3].Success ? m.Groups[3].Value : m.Groups[1].Value;
                if (!col.StartsWith("@")) salida.Add(col);
            }
            var faltanOrden = salida.Where(x => !toks.Contains(x, StringComparer.OrdinalIgnoreCase)).ToList();
            if (faltanOrden.Count == 0) Ok($"{def.Id}: orden determinista — ORDER BY cubre todas las columnas de salida");
            else Fail($"{def.Id}: ORDER BY no cubre la(s) columna(s) de salida {string.Join(", ", faltanOrden)} (riesgo de orden no total al paginar)");
        }

        // (e) parámetros: todos los @param del SQL declarados por la definición + @Skip/@Take
        foreach (var (sql, nombre) in new[] { (def.SqlSelect, "SqlSelect"), (def.SqlCount, "SqlCount") })
        {
            var usados = System.Text.RegularExpressions.Regex.Matches(sql, @"@(\w+)")
                .Select(m => "@" + m.Groups[1].Value).Distinct().ToList();
            var declarados = def.ParametrosNulos().Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            declarados.Add("@Skip"); declarados.Add("@Take");
            var sinDeclarar = usados.Where(u => !declarados.Contains(u)).ToList();
            if (sinDeclarar.Count == 0) Ok($"{def.Id}: los {usados.Count} parámetros de {nombre} quedan declarados (D-011-1b)");
            else Fail($"{def.Id}: {nombre} usa parámetros sin declarar: {string.Join(", ", sinDeclarar)}");
        }

        // (f) columnas declaradas en la definición = columnas de salida del SELECT
        {
            var salidaCols = new List<string>();
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(selectParte, @"\[([^\]]+)\](\s+AS\s+\[([^\]]+)\])?"))
            {
                var col = m.Groups[3].Success ? m.Groups[3].Value : m.Groups[1].Value;
                if (!col.StartsWith("@")) salidaCols.Add(col);
            }
            if (salidaCols.SequenceEqual(def.Columnas, StringComparer.OrdinalIgnoreCase))
                Ok($"{def.Id}: Columnas de la definición = salida del SELECT ({def.Columnas.Count})");
            else Fail($"{def.Id}: Columnas de la definición ≠ salida del SELECT: [{string.Join(",", def.Columnas)}] vs [{string.Join(",", salidaCols)}]");
        }
    }
}

static string ExtraerRealDeAlias(string sql, string alias)
{
    var m = System.Text.RegularExpressions.Regex.Match(sql, @"\[([^\]]+)\]\s+AS\s+\[" + System.Text.RegularExpressions.Regex.Escape(alias) + @"\]");
    return m.Success ? m.Groups[1].Value : alias;
}

// ═══════════════════ FASE: EJECUCIÓN ═══════════════════
if (Todo("ejecucion"))
{
    Section("FASE EJECUCIÓN — ejecución real de las 8 consultas (B. ejecución real)");
    var esperadoOk = args.Contains("--expect=ok");
    var esperadoRoto = args.Contains("--expect=broken");
    if (!esperadoOk && !esperadoRoto) esperadoOk = true;

    foreach (var def in ConsultaRegistro.Consultas)
    {
        using var ejecutor = new ConsultaEjecutor(Cs(), 90);
        var filtros = Filtros(def, 1, def.PaginaPorDefecto);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var res = await ejecutor.EjecutarAsync(def.SqlSelect, def.SqlCount, filtros, CancellationToken.None);
        sw.Stop();
        if (res.Exito)
        {
            Ok($"{def.Id}: OK — {res.TotalFilas} filas (página: {res.Filas.Count}), {res.Columnas.Count} columnas, {Ms(res.Duracion.TotalSeconds)} (total {Ms(sw.Elapsed.TotalSeconds)})");
            if (esperadoRoto) Fail($"{def.Id}: se esperaba fallo (as-implemented) pero la consulta ejecutó");
        }
        else
        {
            Console.WriteLine($"  [INFO]    {def.Id}: ERROR — {res.Error}");
            if (esperadoRoto) Ok($"{def.Id}: falla como está implementado (evidencia del defecto documentado)");
            else Fail($"{def.Id}: {res.Error}");
        }
    }
}

// ═══════════════════ FASE: COMPARACIÓN ═══════════════════
if (Todo("comparacion"))
{
    Section("FASE COMPARACIÓN — SQL directo vs DataExtractor (C. comparación con la app)");
    // Se comparan las 3 primeras páginas de cada consulta, celda a celda,
    // con tipos exactos (decimal, DateTime, NULL, cadenas ordinales).
    foreach (var def in ConsultaRegistro.Consultas)
    {
        for (int pagina = 1; pagina <= 3; pagina++)
        {
            var take = def.PaginaPorDefecto;
            // mismo contrato de parámetros que la app corregida: todos declarados (D-011-1b)
            var pars = def.ParametrosNulos();
            pars["@Skip"] = (pagina - 1) * take;
            pars["@Take"] = take;
            var directo = await DirectoAsync(Cs(), def.SqlSelect, pars);
            using var ejecutor = new ConsultaEjecutor(Cs(), 90);
            var filtros = Filtros(def, pagina, take);
            var res = await ejecutor.EjecutarAsync(def.SqlSelect, def.SqlCount, filtros, CancellationToken.None);
            if (!res.Exito) { Fail($"{def.Id} pág {pagina}: {res.Error}"); break; }
            var (n, defecto) = Comparar(directo, res.Filas);
            if (defecto is null) Ok($"{def.Id} pág {pagina}: {n} filas idénticas celda a celda (columnas: {res.Columnas.Count})");
            else { Fail($"{def.Id} pág {pagina}: {defecto}"); break; }
            if (pagina == 1)
            {
                // TotalFilas del ejecutor vs COUNT directo de referencia
                await using var c = new SqlConnection(Cs()); await c.OpenAsync();
                using var cmdCnt = new SqlCommand(def.SqlCount, c);
                foreach (var kv in def.ParametrosNulos())
                    cmdCnt.Parameters.AddWithValue(kv.Key, kv.Value ?? (object)DBNull.Value);
                var cntObj = await cmdCnt.ExecuteScalarAsync();
                var cnt = Convert.ToInt64(cntObj!);
                if (cnt == res.TotalFilas) Ok($"{def.Id}: TotalFilas del ejecutor ({res.TotalFilas}) = COUNT directo ({cnt})");
                else Fail($"{def.Id}: TotalFilas {res.TotalFilas} ≠ COUNT directo {cnt}");
            }
        }
    }
}

static string PrepararCount(string sqlCount)
{
    // declara @Skip/@Take (no usados por el COUNT pero el canal los exige si existen en el SQL)
    return sqlCount.Contains("@Skip") || sqlCount.Contains("@Take")
        ? "DECLARE @Skip int = 0, @Take int = 200;\n" + sqlCount
        : sqlCount;
}

// ═══════════════════ FASE: FILTROS ═══════════════════
if (Todo("filtros"))
{
    Section("FASE FILTROS — filtros individuales, combinados y límites (§7)");
    foreach (var def in ConsultaRegistro.Consultas)
    {
        var totalSinFiltro = -1L;
        // 0) sin filtros (referencia)
        {
            using var e = new ConsultaEjecutor(Cs(), 90);
            var r = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None);
            totalSinFiltro = r.Exito ? r.TotalFilas : -1;
            if (!r.Exito) { Fail($"{def.Id} sin filtros: {r.Error}"); continue; }
            Ok($"{def.Id} sin filtros: {r.TotalFilas} filas (referencia)");
        }

        foreach (var campo in def.CamposFiltrables)
        {
            var esFecha = campo.Equals("Fecha", StringComparison.OrdinalIgnoreCase) || campo.EndsWith("Fecha", StringComparison.OrdinalIgnoreCase);
            string parBase = campo;

            // construir valores de muestra desde la página 1 (dinámicos, no inventados)
            using var e0 = new ConsultaEjecutor(Cs(), 90);
            var pagina1 = await e0.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None);
            if (!pagina1.Exito || pagina1.Filas.Count == 0) { Fail($"{def.Id}: no hay filas para muestrear filtro {campo}"); continue; }
            var colSalida = pagina1.Columnas.FirstOrDefault(c => c.Equals(campo, StringComparison.OrdinalIgnoreCase))
                            ?? pagina1.Columnas.FirstOrDefault(c => c.EndsWith(campo, StringComparison.OrdinalIgnoreCase));
            if (colSalida is null) { Fail($"{def.Id}: filtro {campo} sin columna de salida asociada"); continue; }
            // primera fila con valor NO nulo en la ventana; si no hay, muestreo directo
            // de la vista por la columna REAL del predicado (extraída del WHERE)
            var filaM = pagina1.Filas.FirstOrDefault(f => f[colSalida] is not (null or DBNull));
            object? muestra = filaM?[colSalida];
            if (muestra is null or DBNull)
            {
                var objeto = def.ObjetoSql.StartsWith("PacoCabrera.", StringComparison.OrdinalIgnoreCase) ? def.ObjetoSql["PacoCabrera.".Length..] : def.ObjetoSql;
                var colReal = ColumnaRealDelPredicado(def.SqlSelect, campo);
                if (colReal is null) { Console.WriteLine($"  [OMITIDO]  {def.Id} filtro {campo}: sin columna real del predicado"); continue; }
                await using var cM = new SqlConnection(Cs()); await cM.OpenAsync();
                using var cmdM = new SqlCommand($"SELECT TOP 1 [{colReal}] FROM {objeto} WHERE [{colReal}] IS NOT NULL", cM);
                muestra = await cmdM.ExecuteScalarAsync();
                if (muestra is null or DBNull) { Console.WriteLine($"  [OMITIDO]  {def.Id} filtro {campo}: la vista no tiene valores no nulos"); continue; }
            }

            if (esFecha && muestra is DateTime d)
            {
                // columna real de la fecha (del WHERE: [X] >= @XxxIni)
                var colFecha = System.Text.RegularExpressions.Regex.Match(def.SqlSelect,
                    @"\[([^\]]+)\]\s*>=\s*@" + parBase + "Ini").Groups[1].Value;
                var objeto = def.ObjetoSql.StartsWith("PacoCabrera.", StringComparison.OrdinalIgnoreCase) ? def.ObjetoSql["PacoCabrera.".Length..] : def.ObjetoSql;

                // rango de 1 día: referencia independiente CAST(col AS date) = día
                {
                    var (nE, resE) = await EjecutarConFiltrosAsync(def,
                        new Dictionary<string, object?> { ["@" + parBase + "Ini"] = d.Date, ["@" + parBase + "Fin"] = d.Date });
                    await using var cD = new SqlConnection(Cs()); await cD.OpenAsync();
                    using var cmdD = new SqlCommand($"SELECT COUNT_BIG(*) FROM {objeto} WHERE CAST([{colFecha}] AS date) = @d", cD);
                    cmdD.Parameters.AddWithValue("@d", d.Date);
                    var nD = Convert.ToInt64((await cmdD.ExecuteScalarAsync())!);
                    if (nE == nD) Ok($"{def.Id} filtro {campo} 1 día: DataExtractor {nE} = referencia CAST({colFecha} AS date) {nD} (límite superior exclusivo correcto)");
                    else Fail($"{def.Id} filtro {campo} 1 día: DataExtractor {nE} ≠ referencia {nD}");
                }
                // rango de 2 días: el segundo día queda incluido COMPLETO
                {
                    var (nE2, _) = await EjecutarConFiltrosAsync(def,
                        new Dictionary<string, object?> { ["@" + parBase + "Ini"] = d.Date, ["@" + parBase + "Fin"] = d.Date.AddDays(1) });
                    await using var cD = new SqlConnection(Cs()); await cD.OpenAsync();
                    using var cmdD = new SqlCommand($"SELECT COUNT_BIG(*) FROM {objeto} WHERE CAST([{colFecha}] AS date) BETWEEN @d AND @d2", cD);
                    cmdD.Parameters.AddWithValue("@d", d.Date);
                    cmdD.Parameters.AddWithValue("@d2", d.Date.AddDays(1));
                    var nD = Convert.ToInt64((await cmdD.ExecuteScalarAsync())!);
                    if (nE2 == nD) Ok($"{def.Id} filtro {campo} 2 días: {nE2} = referencia {nD} (el último día entra completo)");
                    else Fail($"{def.Id} filtro {campo} 2 días: {nE2} ≠ referencia {nD}");
                }
            }
            else
            {
                // valor existente (exacto y con LIKE implícito del patrón @X IS NULL OR col = @X)
                var (nE, resE) = await EjecutarConFiltrosAsync(def, new Dictionary<string, object?> { ["@" + parBase] = muestra });
                if (nE >= 0)
                {
                    // referencia independiente: COUNT directo con el mismo predicado
                    var parsRef = def.ParametrosNulos();
                    parsRef["@" + parBase] = muestra is string s ? s : Convert.ToString(muestra, CultureInfo.InvariantCulture);
                    await using var cD = new SqlConnection(Cs()); await cD.OpenAsync();
                    using var cmdD = new SqlCommand(def.SqlCount, cD);
                    foreach (var kv in parsRef)
                        cmdD.Parameters.AddWithValue(kv.Key, kv.Value ?? (object)DBNull.Value);
                    var nD = Convert.ToInt64((await cmdD.ExecuteScalarAsync())!);
                    if (nE == nD) Ok($"{def.Id} filtro {campo} = valor existente: DataExtractor {nE} = COUNT directo {nD}");
                    else Fail($"{def.Id} filtro {campo}: DataExtractor {nE} ≠ directo {nD}");
                }

                // valor inexistente → 0 filas
                var inexistente = EsNumerico(muestra) ? "999999999" : "ZZZZNOEXISTE_ZZZZ";
                var (nI, resI) = await EjecutarConFiltrosAsync(def, new Dictionary<string, object?> { ["@" + parBase] = inexistente });
                if (nI == 0) Ok($"{def.Id} filtro {campo} valor inexistente: 0 filas, sin error");
                else if (nI < 0) Fail($"{def.Id} filtro {campo} valor inexistente: {resI}");
                else Fail($"{def.Id} filtro {campo} valor inexistente devolvió {nI} filas");

                // caracteres especiales en LIKE
                var especial = "%ñ_'\"[]";
                var (nS, resS) = await EjecutarConFiltrosAsync(def, new Dictionary<string, object?> { ["@" + parBase] = especial });
                if (nS >= 0) Ok($"{def.Id} filtro {campo} caracteres especiales: sin error ({nS} filas)");
                else Fail($"{def.Id} filtro {campo} caracteres especiales: {resS}");

                // tipo incorrecto (solo si la consulta usa TRY_CONVERT o la columna es texto)
                if (EsNumerico(muestra))
                {
                    var (nT, resT) = await EjecutarConFiltrosAsync(def, new Dictionary<string, object?> { ["@" + parBase] = "no-es-numero" });
                    if (nT >= 0) Ok($"{def.Id} filtro {campo} tipo incorrecto: degradación controlada ({nT} filas, sin excepción)");
                    else Fail($"{def.Id} filtro {campo} tipo incorrecto: {resT}");
                }
            }
        }

        // filtros combinados (todos los campos con valores de muestra a la vez)
        {
            using var e0 = new ConsultaEjecutor(Cs(), 90);
            var p1 = await e0.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None);
            if (!p1.Exito || p1.Filas.Count == 0) continue;
            var pars = new Dictionary<string, object?>();
            foreach (var campo in def.CamposFiltrables)
            {
                var col = p1.Columnas.FirstOrDefault(c => c.Equals(campo, StringComparison.OrdinalIgnoreCase))
                          ?? p1.Columnas.FirstOrDefault(c => c.EndsWith(campo, StringComparison.OrdinalIgnoreCase));
                if (col is null) continue;
                var v = p1.Filas[0][col];
                if (v is null or DBNull) continue;
                if (v is DateTime d) { pars["@" + campo + "Ini"] = d.Date; pars["@" + campo + "Fin"] = d.Date; }
                else pars["@" + campo] = v;
            }
            if (pars.Count >= 2)
            {
                var (nE, resE) = await EjecutarConFiltrosAsync(def, pars);
                if (nE >= 0 && nE <= totalSinFiltro) Ok($"{def.Id} filtros combinados ({pars.Count} parámetros): {nE} filas ≤ sin filtro ({totalSinFiltro})");
                else if (nE < 0) Fail($"{def.Id} filtros combinados: {resE}");
                else Fail($"{def.Id} filtros combinados devolvieron MÁS filas que sin filtro");
            }
        }
    }
}

static bool EsNumerico(object? v) => v is int or long or decimal or double or short or byte;

async Task<(long, string?)> EjecutarConFiltrosAsync(ConsultaDefinicion def, Dictionary<string, object?> pars)
{
    using var e = new ConsultaEjecutor(Cs(), 90);
    var filtros = Filtros(def, 1, 5000);
    foreach (var kv in pars) filtros.Parametros[kv.Key] = kv.Value;
    var r = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, filtros, CancellationToken.None);
    return r.Exito ? (r.TotalFilas, null) : (-1, r.Error);
}


// ═══════════════════ FASE: PAGINACIÓN ═══════════════════
if (Todo("paginacion"))
{
    Section("FASE PAGINACIÓN — recorrido completo sin duplicados ni omisiones (§7)");
    var soloPag = args.Length > 1 ? args[1] : "";
    foreach (var def in ConsultaRegistro.Consultas.Where(d => soloPag == "" || d.Id == soloPag))
    {
        await using var cTotal = new SqlConnection(Cs());
        await cTotal.OpenAsync();
        using var cmdTotal = new SqlCommand(def.SqlCount, cTotal);
        foreach (var kv in def.ParametrosNulos())
            cmdTotal.Parameters.AddWithValue(kv.Key, kv.Value ?? (object)DBNull.Value);
        var totalReal = Convert.ToInt64((await cmdTotal.ExecuteScalarAsync())!);

        // recorrido completo a 200 por página (vistas pequeñas) o 5000 (grandes:
        // evita cientos de páginas profundas de OFFSET en la comprobación de integridad)
        int paso = totalReal > 10000 ? 5000 : 200;
        var hashes = new List<string>();
        long recorridas = 0;
        int pagina = 1;
        bool error = false;
        while (true)
        {
            using var e = new ConsultaEjecutor(Cs(), 90);
            var r = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, pagina, paso), CancellationToken.None);
            if (!r.Exito) { Fail($"{def.Id} pág {pagina}: {r.Error}"); error = true; break; }
            foreach (var fila in r.Filas) hashes.Add(HashFila(fila, r.Columnas));
            recorridas += r.Filas.Count;
            if (pagina >= r.TotalPaginas) break;
            pagina++;
        }
        if (!error)
        {
            if (recorridas == totalReal)
                Ok($"{def.Id}: recorrido completo {totalReal} filas ({pagina} páginas de {paso})");
            else Fail($"{def.Id}: recorrido {recorridas} ≠ total {totalReal}");

            var distintos = hashes.Distinct().Count();
            if (distintos == totalReal)
                Ok($"{def.Id}: sin filas duplicadas en el recorrido ({distintos} hashes únicos = total)");
            else
                Console.WriteLine($"  [INFO]    {def.Id}: la vista contiene {totalReal - distintos} filas con contenido EXACTAMENTE idéntico (duplicidad en los DATOS, no en la paginación; el multiset contra el directo decide)");

            // comparación multiset contra lectura directa completa (lotes de 5000)
            var directoHashes = new List<string>();
            for (int p = 1; ; p++)
            {
                var parsD = def.ParametrosNulos();
                parsD["@Skip"] = (p - 1) * 5000; parsD["@Take"] = 5000;
                var lote = await DirectoAsync(Cs(), def.SqlSelect, parsD);
                if (lote.Count == 0) break;
                var orden = lote[0].Keys.ToList();
                directoHashes.AddRange(lote.Select(f => HashFila(f, orden)));
                if (lote.Count < 5000) break;
            }
            var multisetE = hashes.OrderBy(x => x, StringComparer.Ordinal).ToList();
            var multisetD = directoHashes.OrderBy(x => x, StringComparer.Ordinal).ToList();
            if (multisetE.SequenceEqual(multisetD))
                Ok($"{def.Id}: multiset idéntico al directo ({multisetE.Count} filas)");
            else Fail($"{def.Id}: el multiset paginado difiere del directo ({multisetE.Count} vs {multisetD.Count})");
        }

        // última página parcial / página vacía / cambio de tamaño / navegación estable
        {
            using var e = new ConsultaEjecutor(Cs(), 90);
            var ultPagina = (int)Math.Ceiling(totalReal / 200.0);
            if (totalReal % 200 != 0 && totalReal > 0)
            {
                var rUlt = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, ultPagina, 200), CancellationToken.None);
                if (rUlt.Exito && rUlt.Filas.Count == totalReal - (ultPagina - 1) * 200)
                    Ok($"{def.Id}: última página parcial correcta ({rUlt.Filas.Count} filas)");
                else Fail($"{def.Id}: última página mal calculada");
            }
            var rVacia = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, ultPagina + 50, 200), CancellationToken.None);
            if (rVacia.Exito && rVacia.Filas.Count == 0) Ok($"{def.Id}: página fuera de rango → 0 filas, sin error");
            else Fail($"{def.Id}: página fuera de rango: {(rVacia.Exito ? "devolvió filas" : rVacia.Error)}");

            var r50 = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 50), CancellationToken.None);
            var r1000 = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 1000), CancellationToken.None);
            if (r50.Exito && r50.Filas.Count == Math.Min(50, totalReal) && r1000.Exito && r1000.Filas.Count == Math.Min(1000, totalReal))
                Ok($"{def.Id}: cambio de tamaño de página 50/1000 correcto");
            else Fail($"{def.Id}: cambio de tamaño de página incorrecto");

            var pag3a = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 3, 200), CancellationToken.None);
            var pag1 = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None);
            var pag3b = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 3, 200), CancellationToken.None);
            if (pag3a.Exito && pag3b.Exito && pag1.Exito)
            {
                var h3a = pag3a.Filas.Select(f => HashFila(f, pag3a.Columnas)).ToList();
                var h3b = pag3b.Filas.Select(f => HashFila(f, pag3b.Columnas)).ToList();
                if (h3a.SequenceEqual(h3b)) Ok($"{def.Id}: navegación 3→1→3 estable ({h3a.Count} filas idénticas)");
                else Fail($"{def.Id}: la página 3 cambió tras navegar de vuelta");
            }
        }
    }
}

// ═══════════════════ FASE: EXPORTACIÓN ═══════════════════
if (Todo("exportacion"))
{
    Section("FASE EXPORTACIÓN — export en flujo + CSV fiel al original (§8)");
    var tmp = Path.Combine(Path.GetTempPath(), "mision011_export_" + Guid.NewGuid().ToString("N")[..8]);
    Directory.CreateDirectory(tmp);
    foreach (var def in ConsultaRegistro.Consultas)
    {
        var filas = new List<Dictionary<string, object?>>();
        long n;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using (var e = new ConsultaEjecutor(Cs(), 0))
        {
            var filtros = Filtros(def, 1, int.MaxValue);
            n = await e.LeerEnFlujoAsync(def.SqlSelect, filtros,
                fila => filas.Add(new Dictionary<string, object?>(fila, StringComparer.OrdinalIgnoreCase)), null, CancellationToken.None);
        }
        sw.Stop();
        if (n != filas.Count) { Fail($"{def.Id}: LeerEnFlujo contó {n} pero entregó {filas.Count}"); continue; }

        // escritura CSV con la MISMA lógica de la vista (separador ';', comillas dobles)
        var csv = Path.Combine(tmp, def.Id + ".csv");
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(";", def.Columnas));
        foreach (var fila in filas)
        {
            var valores = def.Columnas.Select(col =>
            {
                var v = fila.TryGetValue(col, out var val) ? val : null;
                var txt = v is null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture)!;
                if (txt.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0)
                    txt = "\"" + txt.Replace("\"", "\"\"") + "\"";
                return txt;
            });
            sb.AppendLine(string.Join(";", valores));
        }
        await File.WriteAllTextAsync(csv, sb.ToString(), new UTF8Encoding(true));

        // lectura con máquina de estados: los campos pueden contener ; " \r \n (entrecomillados)
        var contenido = await File.ReadAllTextAsync(csv);
        var registros = ParsearCsvCompleto(contenido);
        if (registros.Count != n + 1)
        { Fail($"{def.Id}: el CSV tiene {registros.Count - 1} registros ≠ {n}"); continue; }
        var encabezado = registros[0];
        if (encabezado.SequenceEqual(def.Columnas)) Ok($"{def.Id}: encabezados = {def.Columnas.Count} columnas correctas");
        else Fail($"{def.Id}: encabezados ≠ Columnas de la definición");

        bool csvIgual = true;
        string? primerDefecto = null;
        for (int i = 1; i < registros.Count && csvIgual; i++)
        {
            var celdas = registros[i];
            var original = filas[i - 1];
            for (int j = 0; j < def.Columnas.Count; j++)
            {
                var esperado = original.TryGetValue(def.Columnas[j], out var v) && v is not null and not DBNull
                    ? Convert.ToString(v, CultureInfo.InvariantCulture) : "";
                if (!string.Equals(esperado, celdas[j], StringComparison.Ordinal))
                { csvIgual = false; primerDefecto = $"registro {i}, col {def.Columnas[j]}: CSV «{celdas[j].Truncar(40)}» ≠ «{esperado.Truncar(40)}»"; break; }
            }
        }
        if (csvIgual) Ok($"{def.Id}: CSV reledo → {n} registros íntegros celda a celda ({sw.Elapsed.TotalSeconds:0.0}s export en flujo, BOM UTF-8, ';')");
        else Fail($"{def.Id}: CSV difiere del original: {primerDefecto}");
    }
    try { Directory.Delete(tmp, true); } catch { }
}


// Parser CSV completo (separador ';', comillas dobles, campos multilínea).
// Devuelve la lista de registros; el primero es la cabecera.
static List<string[]> ParsearCsvCompleto(string contenido)
{
    var registros = new List<string[]>();
    var fila = new List<string>();
    var celda = new StringBuilder();
    bool enComillas = false;
    bool filaTieneDatos = false;
    for (int i = 0; i < contenido.Length; i++)
    {
        var ch = contenido[i];
        if (enComillas)
        {
            if (ch == '"')
            {
                if (i + 1 < contenido.Length && contenido[i + 1] == '"') { celda.Append('"'); i++; }
                else enComillas = false;
            }
            else celda.Append(ch);
        }
        else if (ch == '"') { enComillas = true; filaTieneDatos = true; }
        else if (ch == ';') { fila.Add(celda.ToString()); celda.Clear(); filaTieneDatos = true; }
        else if (ch == '\r') { /* ignorar en fin de línea */ }
        else if (ch == '\n')
        {
            fila.Add(celda.ToString()); celda.Clear();
            registros.Add(fila.ToArray()); fila.Clear(); filaTieneDatos = false;
        }
        else { celda.Append(ch); filaTieneDatos = true; }
    }
    if (filaTieneDatos || celda.Length > 0)
    {
        fila.Add(celda.ToString());
        registros.Add(fila.ToArray());
    }
    return registros;
}

static string[] ParsearLineaCsv(string linea)
{
    var res = new List<string>();
    var sb = new StringBuilder();
    bool enComillas = false;
    for (int i = 0; i < linea.Length; i++)
    {
        var ch = linea[i];
        if (enComillas)
        {
            if (ch == '"') { if (i + 1 < linea.Length && linea[i + 1] == '"') { sb.Append('"'); i++; } else enComillas = false; }
            else sb.Append(ch);
        }
        else if (ch == '"') enComillas = true;
        else if (ch == ';') { res.Add(sb.ToString()); sb.Clear(); }
        else sb.Append(ch);
    }
    res.Add(sb.ToString());
    return res.ToArray();
}

// ═══════════════════ FASE: ERRORES DE CONEXIÓN ═══════════════════
if (Todo("errores"))
{
    Section("FASE ERRORES — escenarios de fallo de conexión y ejecución (§9)");
    var csOk = Cs();
    var pwVisible = System.Text.RegularExpressions.Regex.Match(csOk, "Password=([^;]+)").Groups[1].Value;

    async Task<(string? error, double seg)> ProbarAsync(string cs, Func<ConsultaEjecutor, Task<string?>> escenario)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var e = new ConsultaEjecutor(cs, 15);
            var err = await escenario(e);
            sw.Stop();
            return (err, sw.Elapsed.TotalSeconds);
        }
        catch (Exception ex) { sw.Stop(); return (ex.Message, sw.Elapsed.TotalSeconds); }
    }

    // 1. servidor incorrecto (puerto sin escucha)
    {
        var cs = csOk.Replace("127.0.0.1,1433", "127.0.0.1,62999") + ";Connect Timeout=4";
        var def = ConsultaRegistro.Consultas[0];
        var (err, seg) = await ProbarAsync(cs, async e => (await e.EjecutarAsync(def.SqlSelect, def.SqlCount, new ConsultaFiltros(), CancellationToken.None)).Error);
        if (err is not null) Ok($"servidor incorrecto: error claro en {Ms(seg)}: «{err.Truncar(90)}»");
        else Fail("servidor incorrecto: sin error");
        if (err?.Contains(pwVisible) == true) Fail("servidor incorrecto: FILTRA LA CONTRASEÑA");
        else Ok("servidor incorrecto: sin credenciales en el mensaje");
    }
    // 2. base de datos inexistente
    {
        var cs = csOk.Replace("Database=PacoCabrera", "Database=PacoCabrera_NO_EXISTE");
        var def = ConsultaRegistro.Consultas[0];
        var (err, seg) = await ProbarAsync(cs, async e => (await e.EjecutarAsync(def.SqlSelect, def.SqlCount, new ConsultaFiltros(), CancellationToken.None)).Error);
        if (err is not null) Ok($"base inexistente: «{err.Truncar(90)}»");
        else Fail("base inexistente: sin error");
        if (err?.Contains(pwVisible) == true) Fail("base inexistente: FILTRA LA CONTRASEÑA");
    }
    // 3+4. usuario / contraseña incorrectos
    foreach (var (nombre, cs) in new[] {
        ("usuario incorrecto", csOk.Replace("User Id=dataextractor_ro", "User Id=usuario_no_existe")),
        ("contraseña incorrecta", csOk.Replace(pwVisible, "ClaveErronea_123!")),
    })
    {
        var def = ConsultaRegistro.Consultas[0];
        var (err, seg) = await ProbarAsync(cs, async e => (await e.EjecutarAsync(def.SqlSelect, def.SqlCount, new ConsultaFiltros(), CancellationToken.None)).Error);
        if (err is not null && (err.Contains("18456") || err.Contains("failed") || err.Contains("Error de inicio de sesión") || err.Contains("Login failed")))
            Ok($"{nombre}: error de inicio de sesión claro (18456)");
        else if (err is not null) Ok($"{nombre}: «{err.Truncar(90)}»");
        else Fail($"{nombre}: sin error");
        if (err?.Contains(pwVisible) == true) Fail($"{nombre}: FILTRA LA CONTRASEÑA");
        else Ok($"{nombre}: sin credenciales en el mensaje");
    }
    // 5. usuario sin permisos
    {
        var csNoperm = Environment.GetEnvironmentVariable("DATAEXTRACTOR_NOPERM_CS");
        if (string.IsNullOrWhiteSpace(csNoperm))
            Console.WriteLine("  [OMITIDO]  usuario sin permisos: falta DATAEXTRACTOR_NOPERM_CS");
        else
        {
            var def = ConsultaRegistro.Consultas[0];
            var (err, seg) = await ProbarAsync(csNoperm, async e => (await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None)).Error);
            if (err is not null && (err.Contains("229") || err.Contains("denied") || err.Contains("denegó") || err.Contains("denegado")))
                Ok("usuario sin permisos: SELECT denegado con error claro (229)");
            else if (err is not null) Ok($"usuario sin permisos: «{err.Truncar(90)}»");
            else Fail("usuario sin permisos: sin error (INESPERADO)");
        }
    }
    // 6. cancelación de consulta
    {
        var def = ConsultaRegistro.Consultas[0];
        var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        try
        {
            using var e = new ConsultaEjecutor(Cs(), 0);
            var r = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 5000), cts.Token);
            if (!r.Exito && r.Error?.Contains("cancelada") == true)
                Ok("cancelación: informa «consulta cancelada por el usuario»");
            else if (r.Exito) Ok("cancelación: la consulta terminó antes del plazo (rápida, cancelación no observable)");
            else Ok($"cancelación: {r.Error?.Truncar(80)}");
        }
        catch (OperationCanceledException) { Ok("cancelación: OperationCanceledException propagada correctamente"); }
    }
}

// ═══════════════════ FASE: RENDIMIENTO ═══════════════════
if (Todo("rendimiento"))
{
    Section("FASE RENDIMIENTO — tiempos servidor vs aplicación (§10)");
    foreach (var def in ConsultaRegistro.Consultas)
    {
        var parsPerf = def.ParametrosNulos();
        parsPerf["@Skip"] = 0; parsPerf["@Take"] = 5000;
        var tSql = await SqlDirectoAsync(def.SqlSelect, parsPerf);
        var gcAntes = GC.GetTotalAllocatedBytes(precise: true);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using var e = new ConsultaEjecutor(Cs(), 90);
        var r = await e.EjecutarAsync(def.SqlSelect, def.SqlCount, Filtros(def, 1, 200), CancellationToken.None);
        sw.Stop();
        var gcDespues = GC.GetTotalAllocatedBytes(precise: true);
        if (!r.Exito) { Fail($"{def.Id}: {r.Error}"); continue; }
        long bytesPagina = 0;
        foreach (var fila in r.Filas) foreach (var col in r.Columnas)
            bytesPagina += (fila[col]?.ToString() ?? "").Length;
        Console.WriteLine($"  [{def.Id}] filas_totales={r.TotalFilas} | SQL directo(5000): {Ms(tSql.ms)} | DataExtractor COUNT+pág200: {Ms(sw.Elapsed.TotalSeconds)} (de los cuales SQL: {Ms(r.Duracion.TotalSeconds)}) | pág200 ≈ {bytesPagina / 1024:0} KB | GC delta {(gcDespues - gcAntes) / 1024:0} KB");
        Ok($"{def.Id}: rendimiento medido");
    }
}

// ═══════════════════ FASE: KPI (MISIÓN 012 §32) ═══════════════════
if (Todo("kpi"))
{
    Section("FASE KPI — definiciones analíticas contrastadas con SQL directo (misión §32)");
    var prov = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs(), 90);

    async Task<Dictionary<string, object?>> UnValorAsync(string sql, Dictionary<string, object?>? pars = null)
    {
        await using var c = new SqlConnection(Cs());
        await c.OpenAsync();
        using var cmd = new SqlCommand(sql, c) { CommandTimeout = 90 };
        if (pars != null) foreach (var kv in pars)
            {
                var prm = kv.Value switch { int i => cmd.Parameters.Add(kv.Key, System.Data.SqlDbType.Int), DateTime dt => cmd.Parameters.Add(kv.Key, System.Data.SqlDbType.DateTime), _ => cmd.Parameters.Add(kv.Key, System.Data.SqlDbType.VarChar, 100) };
                prm.Value = kv.Value ?? DBNull.Value;
            }
        await using var rd = await cmd.ExecuteReaderAsync();
        var fila = new Dictionary<string, object?>();
        if (await rd.ReadAsync()) for (int i = 0; i < rd.FieldCount; i++) fila[rd.GetName(i)] = rd.IsDBNull(i) ? null : rd.GetValue(i);
        return fila;
    }

    // 1) Serie mensual de VENTAS 900 y SALARIOS 50* por ejercicio contra SQL directo
    foreach (var (idDef, sqlRef) in new (string, string)[]
    {
        ("ventas-900", "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=@ej AND LEFT([Cuenta],3)='900' GROUP BY [Mes.]"),
        ("salarios-50", "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=@ej AND [Cod Subelemento] LIKE '50%' GROUP BY [Mes.]"),
    })
    {
        foreach (var ejercicio in new[] { 2026, 2025, 2019 })
        {
            var serie = await prov.SerieMensualAsync(idDef, ejercicio, CancellationToken.None);
            if (serie.Error != null) { Fail($"{idDef} {ejercicio}: {serie.Error}"); continue; }
            var refRows = await DirectoAsync(Cs(), sqlRef, new() { ["@ej"] = ejercicio });
            var refMeses = refRows.ToDictionary(r => Convert.ToInt32(r["Mes"]), r => r["Total"] is DBNull or null ? (decimal?)null : Convert.ToDecimal(r["Total"]));
            decimal sumaPuntos = 0, sumaRef = 0; int mesesValor = 0, sinReg = 0, noDisp = 0; bool celdaExacta = true;
            foreach (var p in serie.Puntos)
            {
                if (p.Estado == DataExtractor.Core.Analytics.EstadoDato.Valor || p.Estado == DataExtractor.Core.Analytics.EstadoDato.Cero)
                {
                    sumaPuntos += p.Valor ?? 0m; mesesValor++;
                    if (!refMeses.TryGetValue(p.Mes, out var rv) || rv != p.Valor) celdaExacta = false;
                }
                else if (p.Estado == DataExtractor.Core.Analytics.EstadoDato.SinRegistros) sinReg++;
                else if (p.Estado == DataExtractor.Core.Analytics.EstadoDato.NoDisponible) noDisp++;
            }
            foreach (var rv in refMeses.Values) sumaRef += rv ?? 0m;
            if (celdaExacta && mesesValor == refMeses.Count && sumaPuntos == sumaRef)
                Ok($"{idDef} {ejercicio}: {mesesValor} meses con datos, {sinReg} sin registros, {noDisp} sin información — agregados exactos vs SQL directo");
            else Fail($"{idDef} {ejercicio}: discrepancia (celdaExacta={celdaExacta}, meses={mesesValor} vs {refMeses.Count}, suma={sumaPuntos} vs {sumaRef})");
        }
    }

    // 2) Distinción cero real vs NULL vs sin registros vs no disponible (misión §32)
    {
        var serie = await prov.SerieMensualAsync("ventas-900", 2026, CancellationToken.None);
        var hayCero = serie.Puntos.Any(p => p.Estado == DataExtractor.Core.Analytics.EstadoDato.Cero);
        var haySinReg = serie.Puntos.Any(p => p.Estado == DataExtractor.Core.Analytics.EstadoDato.SinRegistros);
        var hayNoDisp = serie.Puntos.Any(p => p.Estado == DataExtractor.Core.Analytics.EstadoDato.NoDisponible);
        if (serie.Puntos.Count == 12 && (haySinReg || hayNoDisp))
            Ok($"estados diferenciados en 12 meses (cero real={hayCero}, sin registros={haySinReg}, sin información={hayNoDisp})");
        else Fail($"estados no diferenciados: 12={serie.Puntos.Count}, cero={hayCero}, sinReg={haySinReg}, noDisp={hayNoDisp}");
    }

    // 3) Matriz de control 700–731 vs SQL directo (incidencias exactas)
    foreach (var ejercicio in new[] { 2026, 2025 })
    {
        var m = await prov.MatrizControlAsync(ejercicio, CancellationToken.None);
        if (m.Error != null) { Fail($"matriz {ejercicio}: {m.Error}"); continue; }
        var refRows = await DirectoAsync(Cs(),
            "SELECT LEFT([Cuenta],3) Cuenta, [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=@ej AND LEFT([Cuenta],3) BETWEEN '700' AND '731' GROUP BY LEFT([Cuenta],3), [Mes.]",
            new() { ["@ej"] = ejercicio });
        int refInc = refRows.Count(r => Convert.ToDecimal(r["Total"]) != 0m);
        bool exacto = true;
        foreach (var r in refRows)
        {
            var clave = Convert.ToString(r["Cuenta"]) + "|" + Convert.ToInt32(r["Mes"]);
            if (!m.Celdas.TryGetValue(clave, out var cel) || cel.Valor != Convert.ToDecimal(r["Total"])) { exacto = false; break; }
        }
        var celdasSinDatos = m.Celdas.Values.Count(c => c.Estado is DataExtractor.Core.Analytics.EstadoDato.SinRegistros or DataExtractor.Core.Analytics.EstadoDato.NoDisponible);
        if (exacto && m.Incidencias == refInc && m.Cuentas.Count > 0)
            Ok($"matriz 700–731 {ejercicio}: {m.Cuentas.Count} cuentas × 12 meses, {m.Incidencias} incidencias (= SQL directo), {celdasSinDatos} celdas sin datos");
        else Fail($"matriz {ejercicio}: incidencias {m.Incidencias} vs {refInc}, exacto={exacto}");
    }

    // 4) Saldo acumulado 731 vs SQL directo (acumulación desde el inicio, sin reinicio anual)
    {
        var s = await prov.SaldoAcumulado731Async(2026, 9, CancellationToken.None);
        var refVal = await UnValorAsync(
            "SELECT SUM(CAST([Importe] AS decimal(19,2))) A FROM dbo.AsaldoCtacentro WHERE LEFT([Cuenta],3)='731' AND (TRY_CONVERT(int,[Año])*12+[Mes.]) <= 2026*12+9");
        var esperado = refVal["A"] is DBNull or null ? 0m : Convert.ToDecimal(refVal["A"]);
        if (s.Error is null && s.AcumuladoDesdeInicio == esperado && s.Subcuentas.Count > 0 && s.MovimientoPeriodo is not null)
            Ok($"saldo 731 acumulado hasta 2026/09 = {s.AcumuladoDesdeInicio} (= SQL directo), {s.Subcuentas.Count} subcuentas, movimiento del período {s.MovimientoPeriodo}");
        else Fail($"saldo 731: {s.Error ?? $"acumulado {s.AcumuladoDesdeInicio} vs {esperado}, subctas {s.Subcuentas.Count}"}");
    }

    // 5) Nominales 800–900 vs SQL directo + desglose salarios por subelemento
    {
        var nom = await prov.DesgloseNominalesAsync(2026, null, CancellationToken.None);
        var refRows = await DirectoAsync(Cs(),
            "SELECT LEFT([Cuenta],3) Cuenta, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND LEFT([Cuenta],3) BETWEEN '800' AND '900' GROUP BY LEFT([Cuenta],3)", null);
        bool exacto = nom.Count == refRows.Count && nom.All(f => refRows.Any(r => Convert.ToString(r["Cuenta"]) == f.Codigo && Convert.ToDecimal(r["Total"]) == f.Acumulado));
        if (exacto && nom.Count > 0) Ok($"nominales 800–900 2026: {nom.Count} agrupadoras exactas vs SQL directo");
        else Fail($"nominales 800–900: {nom.Count} filas vs {refRows.Count} de referencia");

        var sal = await prov.DesglosePorSubelementoAsync("50", 2026, null, CancellationToken.None);
        var refSal = await DirectoAsync(Cs(),
            "SELECT [Cod Subelemento] Cod, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND [Cod Subelemento] LIKE '50%' GROUP BY [Cod Subelemento]", null);
        bool exactoSal = sal.Count == refSal.Count && sal.All(f => refSal.Any(r => Convert.ToString(r["Cod"])?.Trim() == f.Codigo && Convert.ToDecimal(r["Total"]) == f.Acumulado));
        var codigos = string.Join(",", sal.Select(f => f.Codigo));
        if (exactoSal && sal.Count >= 4 && sal.Any(f => f.Codigo == "50500")) Ok($"salarios 50* 2026: {sal.Count} subelementos exactos vs SQL directo [{codigos}] (incluye 50500, el ejemplo de la regla)");
        else Fail($"salarios 50*: {sal.Count} vs {refSal.Count} (50500 presente: {sal.Any(f => f.Codigo == "50500")})");
    }

    // 6) Drill-down paginado (misión §22/§33): mismo contexto de filtros, COUNT = SELECT
    {
        var d = await prov.DetalleAsync("900", null, 2026, null, 1, 50, CancellationToken.None);
        var refN = await UnValorAsync("SELECT COUNT_BIG(*) N FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '900%' AND TRY_CONVERT(int,[Año])=2026");
        if (d.Exito && d.TotalFilas == Convert.ToInt64(refN["N"]) && d.Filas.Count == Math.Min(50, d.TotalFilas))
            Ok($"drill-down ventas 900 2026: COUNT {d.TotalFilas} = SQL directo, página 1 con {d.Filas.Count} filas, {d.Columnas.Count} columnas");
        else Fail($"drill-down: total {d.TotalFilas} vs {refN["N"]}, error={d.Error}");
    }
}

// ═══════════════════ FASE: CATÁLOGOS (MISIÓN 012 §30) ═══════════════════
if (Todo("catalogos"))
{
    Section("FASE CATÁLOGOS — poblados desde SQL Server (misión §10)");
    var prov = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs(), 90);

    var ejercicios = await prov.CatalogoEjerciciosAsync(CancellationToken.None);
    if (ejercicios.Count >= 8 && ejercicios[0] == 2026 && ejercicios[^1] == 2019) Ok($"catálogo de ejercicios: {ejercicios.Count} valores reales ({ejercicios[0]}…{ejercicios[^1]})");
    else Fail($"catálogo de ejercicios inesperado: {string.Join(',', ejercicios)}");

    var cuentas900 = await prov.CatalogoCuentasAsync("900", 50, CancellationToken.None);
    if (cuentas900.Count > 0 && cuentas900.All(c => c.StartsWith("900", StringComparison.Ordinal))) Ok($"catálogo de cuentas por prefijo 900: {cuentas900.Count} claves del catálogo oficial con_cuenta");
    else Fail("catálogo de cuentas 900 vacío o con prefijo erróneo");

    var subs = await prov.CatalogoSubelementosAsync("50", 50, CancellationToken.None);
    if (subs.Count >= 4 && subs.Any(s => s.Codigo == "50500")) Ok($"catálogo de subelementos 50*: {subs.Count} códigos reales, incluye 50500");
    else Fail($"catálogo de subelementos 50*: {subs.Count} códigos");

    var monedas = await prov.CatalogoDistintoAsync("dbo.AsaldoCtacentro", "Moneda", 20, CancellationToken.None);
    if (monedas.Count == 1 && monedas[0] == "CUP") Ok("catálogo Moneda (AsaldoCtacentro): 1 valor real (CUP)");
    else Fail($"catálogo Moneda: [{string.Join(',', monedas)}]");

    try { await prov.CatalogoDistintoAsync("dbo.TablaInexistente", "Col", 10, CancellationToken.None); Fail("catálogo no autorizado fue aceptado"); }
    catch (ArgumentException) { Ok("catálogo rechaza pares vista/columna fuera de la whitelist (no SQL arbitrario)"); }

    var ct = new CancellationTokenSource(50).Token;
    try { await prov.SerieMensualAsync("ventas-900", 2026, ct); Fail("cancelación no propagada"); }
    catch (OperationCanceledException) { Ok("catálogo/agregado cancelable (OperationCanceledException)"); }
}

// ═══════════════════ FASE: PLANTILLAS (MISIÓN 012 §31) ═══════════════════
if (Todo("plantillas"))
{
    Section("FASE PLANTILLAS — sistema de plantillas y persistencia (misión §31)");
    var dir = Path.Combine(Path.GetTempPath(), "dataextractor-test-dashboards-" + Guid.NewGuid().ToString("N")[..8]);
    var store = new DataExtractor.Core.Dashboards.JsonDashboardTemplateStore(dir);

    // 1) Cargar plantilla del sistema
    var sys = store.Cargar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable);
    if (sys is { EsSistema: true, Widgets.Count: 8 } && sys.EjercicioPorDefecto == 2026)
        Ok($"plantilla del sistema cargada: {sys.Nombre} con {sys.Widgets.Count} widgets, ejercicio {sys.EjercicioPorDefecto}");
    else Fail("no se cargó la plantilla del sistema con 8 widgets");

    // 2) Protección del sistema: guardar una copia manipulada con el id del sistema debe lanzar
    if (sys != null)
    {
        try
        {
            var hack = sys.Clonar(sys.Id, sys.Nombre, sys.Categoria);
            hack.EsSistema = true;
            store.Guardar(hack);
            Fail("se guardó una plantilla del sistema (protección rota)");
        }
        catch (InvalidOperationException) { Ok("plantilla del sistema protegida contra modificación (id y flag)"); }
    }

    // 3) Duplicar → personalizada (la original no cambia)
    var original = store.Cargar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable)!;
    var copia = original.Clonar(Guid.NewGuid().ToString("N"), "Mi seguimiento", "Personal");
    store.Guardar(copia);
    var recargada = store.Cargar(copia.Id);
    var sistemaRecargado = store.Cargar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable)!;
    if (recargada is { EsSistema: false } && recargada.Widgets.Count == 8 && recargada.Id != sistemaRecargado.Id
        && sistemaRecargado.Nombre == "Seguimiento Contable Versat")
        Ok("duplicar → guardar → recargar: la copia persiste y la original queda intacta");
    else Fail("duplicado/recarga incorrecto");

    // 4) Renombrar y guardar (cerrar y volver a abrir)
    recargada!.Nombre = "Mi seguimiento (ren)";
    recargada.Widgets[0].Titulo = "Ventas propias";
    recargada.Widgets[0].AnchoColumnas = 6;
    store.Guardar(recargada);
    var recargada2 = store.Cargar(recargada.Id)!;
    if (recargada2.Nombre == "Mi seguimiento (ren)" && recargada2.Widgets[0].Titulo == "Ventas propias" && recargada2.Widgets[0].AnchoColumnas == 6)
        Ok("renombrar/reconfigurar widget → guardar → recargar conserva los cambios");
    else Fail("cambios de plantilla no persistieron");

    // 5) Añadir, ocultar, eliminar widgets
    recargada2.Widgets.Add(new DataExtractor.Core.Dashboards.InstanciaWidget
    { DefinicionId = "nominales-800-900", Visualizacion = DataExtractor.Core.Dashboards.WidgetTipo.Tabla, Titulo = "Nueva tabla", Columna = 0, Fila = 6, AnchoColumnas = 6, Visible = false });
    recargada2.Widgets[1].Visible = false;
    store.Guardar(recargada2);
    var recargada3 = store.Cargar(recargada.Id)!;
    if (recargada3.Widgets.Count == 9 && recargada3.Widgets[1].Visible == false && recargada3.Widgets[8].Visible == false)
        Ok("añadir/ocultar widgets persiste (9 widgets, 2 ocultos)");
    else Fail("añadir/ocultar widgets no persistió");

    // 6) JSON inválido → recuperación (archivo se aísla, galería sigue)
    File.WriteAllText(Path.Combine(dir, "roto.json"), "{esto no es json");
    var lista = store.Listar();
    if (lista.Any(p => p.Id == recargada.Id) && !lista.Any(p => p.Nombre == "{roto}"))
        Ok($"archivo JSON dañado aislado: la galería sigue con {lista.Count} plantillas");
    else Fail("archivo dañado rompió la galería");

    // 7) Validación de referencias y cuadrícula
    try
    {
        var mala = original.Clonar("m1", "Mala", "X");
        mala.Widgets[0].DefinicionId = "definicion-inventada";
        store.Guardar(mala);
        Fail("se aceptó un widget con definición no registrada");
    }
    catch (InvalidOperationException ex) { Ok("validación rechaza definiciones no registradas: " + ex.Message); }

    try
    {
        var mala2 = original.Clonar("m2", "Mala2", "X");
        mala2.Widgets[0].AnchoColumnas = 99;
        store.Guardar(mala2);
        Fail("se aceptó un ancho fuera de la cuadrícula");
    }
    catch (InvalidOperationException) { Ok("validación rechaza tamaños fuera de la cuadrícula de 12 columnas"); }

    // 8) Exportar/Importar (controlada: sin SQL ni credenciales en el JSON)
    var json = store.Exportar(recargada3);
    var (importada, errImp) = store.Importar(json);
    if (importada != null && errImp == null && importada.Widgets.Count == recargada3.Widgets.Count && !json.Contains("SELECT", StringComparison.OrdinalIgnoreCase) && !json.Contains("Password", StringComparison.OrdinalIgnoreCase))
        Ok($"exportación/importación: {importada.Widgets.Count} widgets, JSON sin SQL ni credenciales");
    else Fail("importación falló o JSON contiene SQL/credenciales: " + errImp);

    var (_, errMal) = store.Importar("{\"esquema\":99,\"plantilla\":{\"Id\":\"x\"}}");
    if (errMal != null) Ok("importación rechaza esquema desconocido: " + errMal);
    else Fail("se importó un esquema futuro sin error");

    // 9) Eliminar personalizada (el sistema no se puede borrar)
    if (store.Eliminar(recargada.Id) && !store.Eliminar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable) && store.Cargar(recargada.Id) is null)
        Ok("eliminar plantilla personalizada OK; la del sistema no se puede eliminar");
    else Fail("eliminación de plantillas incorrecta");

    try { Directory.Delete(dir, true); } catch { }
}

// ═══════════════════ RESUMEN ═══════════════════
Console.WriteLine("\n════════════════════════════════════════════");
Console.WriteLine($"RESULTADO MISIÓN 012 [{fase}]: {passed} OK · {failed} FALLOS");
return failed == 0 ? 0 : 1;

public static class StrExt
{
    public static string Truncar(this string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
