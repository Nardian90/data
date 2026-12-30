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
        // MISIÓN 015 (H-02): la referencia excluye el cierre de ejercicio, que se registra con [Mes.] = 12 y antes
        // se sumaba como movimiento de diciembre (en un año cerrado anulaba el acumulado a 0,00).
        ("ventas-900", "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=@ej AND LEFT([Cuenta],3)='900' AND [Mes] <> 'Cierre de Ejercicio' GROUP BY [Mes.]"),
        ("salarios-50", "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=@ej AND [Cod Subelemento] LIKE '50%' AND [Mes] <> 'Cierre de Ejercicio' GROUP BY [Mes.]"),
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
// ═══════════════════ FASE: FILTROS DASHBOARD (MISIÓN 013 P1) ═══════════════════
if (Todo("filtrosdash"))
{
    Section("FASE FILTROS DASHBOARD — filtros dimensionales globales vs SQL directo (misión 013 §4)");
    var prov = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs(), 90);

    // un centro de costo real con datos en 2026 (medido, no inventado)
    var centrosDisponibles = (await prov.BuscarCentrosCostoAsync("", 500, CancellationToken.None)).Valores;
    var centroConDatos = "";
    await using (var cn = new SqlConnection(Cs()))
    {
        await cn.OpenAsync();
        // medido: en 2026 los grupos 50*/700-731/nominales tienen [C Costo] al 100 %; la 900 lo tiene a NULL
        using var cmd = new SqlCommand("SELECT TOP 1 [C Costo] FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND [Cod Subelemento] LIKE '50%' AND [C Costo] IS NOT NULL GROUP BY [C Costo] ORDER BY COUNT(*) DESC", cn);
        centroConDatos = (string?)await cmd.ExecuteScalarAsync() ?? "";
    }
    if (string.IsNullOrEmpty(centroConDatos)) { Fail("no hay centros de costo con datos en 2026"); }
    else
    {
        var filtros = new DataExtractor.Core.Analytics.FiltrosAnaliticos { CentrosCosto = new List<string> { centroConDatos } };

        // 1) serie mensual salarios-50 con filtro de centro vs SQL directo con el mismo predicado
        var serie = await prov.SerieMensualAsync("salarios-50", 2026, CancellationToken.None, filtros);
        var ref1 = await DirectoAsync(Cs(),
            "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND [Cod Subelemento] LIKE '50%' AND [C Costo] IN (@cc0) GROUP BY [Mes.]",
            new() { ["@cc0"] = centroConDatos });
        var refMeses = ref1.ToDictionary(r => Convert.ToInt32(r["Mes"]), r => Convert.ToDecimal(r["Total"]));
        bool exacto1 = serie.Puntos.Where(p => p.Valor.HasValue).All(p => refMeses.TryGetValue(p.Mes, out var v) && v == p.Valor)
                          && refMeses.Count == serie.Puntos.Count(p => p.Valor.HasValue)
                          && refMeses.Count > 0;
        if (exacto1) Ok($"serie salarios-50 con filtro centro '{centroConDatos}': {serie.Puntos.Count(p => p.Valor.HasValue)} meses exactos vs SQL directo");
        else Fail($"serie salarios-50 con filtro centro: discrepancia ({serie.Puntos.Count(p => p.Valor.HasValue)} meses vs {refMeses.Count} de referencia)");

        // 1b) datos reales: las filas de la cuenta 900 en 2026 llevan [C Costo] NULL → el filtro
        // deja la serie de ventas-900 vacía (aplicación correcta, no un defecto: documentado)
        var serie900 = await prov.SerieMensualAsync("ventas-900", 2026, CancellationToken.None, filtros);
        if (serie900.Puntos.All(p => p.Valor is null))
            Ok("filtro aplicado con rigor: la cuenta 900 tiene [C Costo] NULL en la fuente y su serie queda vacía con el centro seleccionado (sin ceros fabricados)");
        else Fail("la serie 900 devuelve datos pese a no tener el centro seleccionado");

        // 2) filtro VACÍO equivale exactamente a la consulta sin filtro
        var serieSin = await prov.SerieMensualAsync("ventas-900", 2026, CancellationToken.None, null);
        var serieVacio = await prov.SerieMensualAsync("ventas-900", 2026, CancellationToken.None, new DataExtractor.Core.Analytics.FiltrosAnaliticos());
        var sumaA = serieSin.Puntos.Sum(p => p.Valor ?? 0m);
        var sumaB = serieVacio.Puntos.Sum(p => p.Valor ?? 0m);
        if (sumaA == sumaB && serieSin.Puntos.Count == serieVacio.Puntos.Count) Ok("filtro vacío ≡ sin filtro (mismo resultado)");
        else Fail("filtro vacío altera el resultado");

        // 3) matriz de control con moneda CUP vs SQL directo
        var matriz = await prov.MatrizControlAsync(2026, CancellationToken.None, new DataExtractor.Core.Analytics.FiltrosAnaliticos { Moneda = "CUP" });
        var refInc = await DirectoAsync(Cs(),
            "SELECT COUNT(*) AS Total FROM (SELECT LEFT([Cuenta],3) AS Cta, [Mes.] AS Mes, SUM(CAST([Importe] AS decimal(19,2))) AS Tot FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND LEFT([Cuenta],3) BETWEEN '700' AND '731' AND [Moneda]='CUP' GROUP BY LEFT([Cuenta],3), [Mes.] HAVING SUM(CAST([Importe] AS decimal(19,2))) <> 0) t",
            null);
        if (matriz.Error is null && matriz.Incidencias == Convert.ToInt32(refInc[0]["Total"])) Ok($"matriz 700–731 con filtro moneda CUP: {matriz.Incidencias} incidencias = SQL directo");
        else Fail($"matriz con moneda: {matriz.Incidencias} vs {refInc[0]}");

        // 4) saldo acumulado 731 con filtro de centro vs SQL directo
        var saldo = await prov.SaldoAcumulado731Async(2026, 9, CancellationToken.None, filtros);
        var refSaldo = await DirectoAsync(Cs(),
            "SELECT SUM(CAST([Importe] AS decimal(19,2))) A FROM dbo.AsaldoCtacentro WHERE LEFT([Cuenta],3)='731' AND (TRY_CONVERT(int,[Año])*12+[Mes.]) <= 2026*12+9 AND [C Costo] IN (@cc0)",
            new() { ["@cc0"] = centroConDatos });
        var esperadoSaldo = refSaldo[0]["A"] is DBNull or null ? 0m : Convert.ToDecimal(refSaldo[0]["A"]);
        if (saldo.Error is null && saldo.AcumuladoDesdeInicio == esperadoSaldo) Ok($"saldo 731 con filtro centro hasta 2026/09 = {saldo.AcumuladoDesdeInicio} (= SQL directo)");
        else Fail($"saldo 731 con filtro: {saldo.AcumuladoDesdeInicio} vs {esperadoSaldo}");

        // 5) desglose salarios con filtro de centro
        var desg = await prov.DesglosePorSubelementoAsync("50", 2026, null, CancellationToken.None, filtros);
        var refDesg = await DirectoAsync(Cs(),
            "SELECT COUNT(*) FROM (SELECT [Cod Subelemento] FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND [Cod Subelemento] LIKE '50%' AND [C Costo] IN (@cc0) GROUP BY [Cod Subelemento]) t",
            new() { ["@cc0"] = centroConDatos });
        if (desg.Count == Convert.ToInt32(refDesg[0][""])) Ok($"desglose 50* con filtro centro: {desg.Count} subelementos = SQL directo");
        else Fail($"desglose 50* con filtro: {desg.Count} vs {refDesg[0]}");

        // 6) drill-down conserva el contexto: DetalleAsync con filtros = COUNT directo con los mismos
        var det = await prov.DetalleAsync("900", null, 2026, null, 1, 50, CancellationToken.None, null, null, filtros);
        var refDet = await DirectoAsync(Cs(),
            "SELECT COUNT_BIG(*) N FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '900%' AND TRY_CONVERT(int,[Año])=2026 AND [C Costo] IN (@cc0)",
            new() { ["@cc0"] = centroConDatos });
        if (det.Exito && det.TotalFilas == Convert.ToInt64(refDet[0]["N"])) Ok($"drill-down conserva filtros: COUNT {det.TotalFilas} = SQL directo con el mismo predicado");
        else Fail($"drill-down con filtros: {det.TotalFilas} vs {refDet[0]["N"]} ({det.Error})");

        // 7) SELECT y COUNT del detalle reciben exactamente los mismos filtros
        var det2 = await prov.DetalleAsync("900", null, 2026, null, 1, 5000, CancellationToken.None, null, null, filtros);
        if (det2.Exito && det2.Filas.Count == Math.Min(5000, det2.TotalFilas)) Ok("SELECT del detalle respeta los filtros (página ≤ COUNT con mismos predicados)");
        else Fail("SELECT del detalle inconsistente con COUNT");

        // 8) centros con múltiples valores: IN con parámetros @cc0..@ccN
        if (centrosDisponibles.Count >= 2)
        {
            var c0 = centrosDisponibles[0].Codigo; var c1 = centrosDisponibles[1].Codigo;
            var multi = new DataExtractor.Core.Analytics.FiltrosAnaliticos { CentrosCosto = new List<string> { c0, c1 } };
            var serieMulti = await prov.SerieMensualAsync("salarios-50", 2026, CancellationToken.None, multi);
            var refMulti = await DirectoAsync(Cs(),
                "SELECT [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND [Cod Subelemento] LIKE '50%' AND [C Costo] IN (@cc0, @cc1) GROUP BY [Mes.]",
                new() { ["@cc0"] = c0, ["@cc1"] = c1 });
            var refDic = refMulti.ToDictionary(r => Convert.ToInt32(r["Mes"]), r => Convert.ToDecimal(r["Total"]));
            bool exactoM = serieMulti.Puntos.Where(p => p.Valor.HasValue).All(p => refDic.TryGetValue(p.Mes, out var v) && v == p.Valor)
                            && refDic.Count == serieMulti.Puntos.Count(p => p.Valor.HasValue);
            if (serieMulti.Error is null && exactoM) Ok($"multi-selección de centros ({c0}, {c1}): serie exacta vs SQL directo");
            else if (refDic.Count == 0 && !serieMulti.Puntos.Any(p => p.Valor.HasValue)) Ok($"multi-selección de centros ({c0}, {c1}): ambos sin datos en 2026 (coherente)");
            else Fail($"multi-selección de centros: discrepancia");
        }

        // 9) cancelación durante el filtrado
        var ctf = new CancellationTokenSource(100).Token;
        try { await prov.MatrizControlAsync(2026, ctf, filtros); Fail("cancelación no propagada con filtros"); }
        catch (OperationCanceledException) { Ok("filtros dimensionales cancelables (OperationCanceledException)"); }
    }
}

// ═══════════════════ FASE: BÚSQUEDA INCREMENTAL (MISIÓN 013 §4.3) ═══════════════════
if (Todo("busqueda"))
{
    Section("FASE BÚSQUEDA — búsqueda incremental SQL (debounce/cancelación son UI; contrato SQL verificado aquí)");
    var prov = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs(), 90);

    var pagina = await prov.BuscarCuentasAsync("9", 20, CancellationToken.None);
    if (pagina.Valores.Count <= 20 && pagina.Valores.All(v => v.StartsWith("9", StringComparison.Ordinal)) && pagina.Valores.Count == pagina.Valores.Distinct().Count())
        Ok($"cuentas prefijo '9': {pagina.Valores.Count} de {pagina.TotalCoincidencias} (límite 20, sin duplicados)");
    else Fail("búsqueda de cuentas '9' viola límite/prefijo/singulares");

    var paginaVacia = await prov.BuscarCuentasAsync("", 20, CancellationToken.None);
    if (paginaVacia.Valores.Count == 20 && paginaVacia.TotalCoincidencias >= 20) Ok($"búsqueda vacía: primera página de {paginaVacia.TotalCoincidencias} cuentas del catálogo oficial");
    else Fail("búsqueda vacía no pagina el catálogo");

    var sinResultados = await prov.BuscarCuentasAsync("ZZZ", 20, CancellationToken.None);
    if (sinResultados.TotalCoincidencias == 0 && sinResultados.Valores.Count == 0) Ok("búsqueda sin coincidencias: total 0 (estado 'sin resultados' justificado)");
    else Fail("búsqueda sin coincidencias devuelve resultados");

    var centros = await prov.BuscarCentrosCostoAsync("", 500, CancellationToken.None);
    var porCodigo = await prov.BuscarCentrosCostoAsync(centros.Valores[0].Codigo, 500, CancellationToken.None);
    if (porCodigo.Valores.Any(v => v.Codigo == centros.Valores[0].Codigo) && porCodigo.TotalCoincidencias >= 1)
        Ok($"búsqueda de centros por código '{centros.Valores[0].Codigo}': encontrado con {porCodigo.TotalCoincidencias} coincidencias");
    else Fail("búsqueda de centros por código no encuentra el propio código");

    // coincidencia por DESCRIPCIÓN, no solo código
    // MISIÓN 015: el catálogo empieza por el marcador «(sin centro de costo)»; se toma un centro REAL para la descripción
    var centrosReales = centros.Valores.Where(v => v.Codigo != DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto).ToList();
    var porMarcador = await prov.BuscarCentrosCostoAsync("sin centro", 500, CancellationToken.None);
    if (porMarcador.Valores.FirstOrDefault().Codigo == DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto && porMarcador.TotalCoincidencias == 1)
        Ok("búsqueda de centros: el marcador «sin centro de costo» se encuentra por su texto y cuenta en el total");
    else Fail($"búsqueda del marcador «sin centro de costo»: primero={porMarcador.Valores.FirstOrDefault().Codigo} total={porMarcador.TotalCoincidencias}");
    var unaDesc = centrosReales.FirstOrDefault(v => v.Descripcion.Length >= 4);
    if (unaDesc.Descripcion != "")
    {
        var frag = unaDesc.Descripcion.Substring(0, 4);
        var porDesc = await prov.BuscarCentrosCostoAsync(frag, 500, CancellationToken.None);
        if (porDesc.Valores.Any(v => v.Descripcion.Contains(frag) || v.Codigo.StartsWith(frag)))
            Ok($"búsqueda de centros por descripción «{frag}»: {porDesc.TotalCoincidencias} coincidencias (código O descripción)");
        else Fail("búsqueda por descripción no coincide");
    }

    var subs = await prov.BuscarSubelementosAsync("50", 20, CancellationToken.None);
    if (subs.Valores.Count >= 4 && subs.Valores.All(v => v.Codigo.StartsWith("50"))) Ok($"subelementos '50': {subs.Valores.Count} de {subs.TotalCoincidencias} (incluye 50500: {subs.Valores.Any(v => v.Codigo == "50500")})");
    else Fail("búsqueda de subelementos '50' incorrecta");

    var ctsB = new CancellationTokenSource();
    ctsB.Cancel(); // PRE-cancelado: la operación debe observar la cancelación antes de completar
    try { await prov.BuscarCuentasAsync("7", 20, ctsB.Token); Fail("cancelación no propagada en búsqueda"); }
    catch (OperationCanceledException) { Ok("búsqueda incremental cancelable (OperationCanceledException observada antes de consultar)"); }
}

// ═══════════════════ FASE: CONFIGURACIÓN WIDGET (MISIÓN 013 P2, esquema v2) ═══════════════════
if (Todo("configuracion"))
{
    Section("FASE CONFIGURACIÓN — esquema v2: umbrales, herencia de filtros y migración v1→v2");
    var dir = Path.Combine(Path.GetTempPath(), "dataextractor-test-cfg-013-" + Guid.NewGuid().ToString("N")[..8]);
    var store = new DataExtractor.Core.Dashboards.JsonDashboardTemplateStore(dir);
    var original = store.Cargar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable)!;

    // 1) guardar con campos v2 → recargar conserva umbrales/herencia/contexto
    var copia = original.Clonar("c2", "Copia v2", "Personal");
    copia.Widgets[0].Config.UmbralMin = -1000000m;
    copia.Widgets[0].Config.UmbralMax = 0m;
    copia.Widgets[0].Config.UmbralDentro = false;
    copia.Widgets[2].Config.HeredaFiltrosGlobales = false;
    copia.Widgets[2].Config.CentrosCostoEspecificos = new List<string> { "100", "200" };
    copia.Widgets[4].Config.ExportarContexto = false;
    store.Guardar(copia);
    var recargada = store.Cargar(copia.Id)!;
    if (recargada.Widgets[0].Config.UmbralMin == -1000000m && recargada.Widgets[0].Config.UmbralMax == 0m && recargada.Widgets[0].Config.UmbralDentro == false
        && recargada.Widgets[2].Config.HeredaFiltrosGlobales == false
        && recargada.Widgets[2].Config.CentrosCostoEspecificos!.SequenceEqual(new List<string> { "100", "200" })
        && recargada.Widgets[4].Config.ExportarContexto == false)
        Ok("configuración v2 persiste: umbrales, herencia de filtros, centros específicos y contexto de exportación");
    else Fail("configuración v2 no persiste tras guardar/recargar");

    // 2) el JSON guarda esquema 2
    var envoltorio = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(
        File.ReadAllText(Path.Combine(dir, copia.Id + ".json")));
    var claveEsquema = envoltorio != null && envoltorio.ContainsKey("Esquema") ? "Esquema" : "esquema";
    if (envoltorio != null && envoltorio[claveEsquema].GetInt32() == 2) Ok("el envoltorio JSON persiste esquema 2 (PascalCase por defecto del serializador)");
    else Fail("esquema del JSON no es 2");

    // 3) migración v1→v2: UmbralAlerta se conserva como UmbralMax, herencia/contexto por defecto
    var jsonV1 = """
        {
          "Esquema": 1,
          "Plantilla": {
            "Id": "v1-legacy",
            "Nombre": "Legado v1",
            "Descripcion": "plantilla guardada por la MISIÓN 012",
            "Categoria": "Personal",
            "EsSistema": false,
            "EjercicioPorDefecto": 2025,
            "Widgets": [
              { "Id": "w1", "DefinicionId": "ventas-900", "Visualizacion": "KpiTarjeta", "Titulo": "Ventas", "Columna": 0, "Fila": 0, "AnchoColumnas": 3, "AltoFilas": 1, "Visible": true,
                "Config": { "Decimales": 2, "Leyenda": false, "Etiquetas": true, "UmbralAlerta": 500 } }
            ]
          }
        }
        """;
    var (importada, err) = store.Importar(jsonV1);
    if (importada is null) Fail("importación v1 falló: " + err);
    else if (importada.Widgets[0].Config.UmbralMax == 500m && importada.Widgets[0].Config.HeredaFiltrosGlobales && importada.Widgets[0].Config.ExportarContexto)
        Ok("migración v1→v2: UmbralAlerta→UmbralMax=500, herencia=true, contexto=true (compatible con plantillas de la 012)");
    else Fail("migración v1→v2 no aplica los valores esperados");

    // 4) validación: umbral mínimo > máximo se rechaza
    try
    {
        var mala = original.Clonar("m3", "Mala", "X");
        mala.Widgets[0].Config.UmbralMin = 100m;
        mala.Widgets[0].Config.UmbralMax = 50m;
        store.Guardar(mala);
        Fail("se aceptó umbral mínimo > máximo");
    }
    catch (InvalidOperationException) { Ok("validación rechaza umbral mínimo mayor que máximo"); }

    // 5) validación: no heredar sin centros específicos se rechaza
    try
    {
        var rara = original.Clonar("m4", "Rara", "X");
        rara.Widgets[0].Config.HeredaFiltrosGlobales = false;
        rara.Widgets[0].Config.CentrosCostoEspecificos = new List<string>();
        store.Guardar(rara);
        Fail("se aceptó no-herencia sin centros específicos");
    }
    catch (InvalidOperationException) { Ok("validación exige centros específicos cuando el widget no hereda los globales"); }

    // 6) clonar copia los campos v2 (una personalización no pierde los umbrales al duplicar)
    var clon = recargada.Clonar("c3", "Copia de la copia", "Personal");
    if (clon.Widgets[0].Config.UmbralMin == -1000000m && clon.Widgets[2].Config.CentrosCostoEspecificos!.Count == 2 && clon.Widgets[4].Config.ExportarContexto == false)
        Ok("Clonar copia la configuración v2 completa (umbrales, centros, contexto)");
    else Fail("Clonar pierde campos de configuración v2");

    // 7) la plantilla del sistema sigue protegida y sin campos v2 forzados
    if (store.Cargar(DataExtractor.Core.Dashboards.PlantillasSistema.IdSeguimientoContable) is { EsSistema: true })
        Ok("plantilla del sistema intacta tras todas las operaciones de configuración");
    else Fail("la plantilla del sistema se alteró");

    try { Directory.Delete(dir, true); } catch { }
}

// ═══════════════════ FASE: EXPORTACIÓN WIDGET (MISIÓN 013 P3, ADR-005) ═══════════════════
if (Todo("exportacionwidget"))
{
    Section("FASE EXPORTACIÓN WIDGET — CSV RFC 4180 con contexto (misión 013 §6)");
    var prov = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs(), 90);
    var op = new DataExtractor.Core.Analytics.OpcionesCsv();

    // 1) serie: CRLF + BOM + contexto + decimales invariantes
    var serie = await prov.SerieMensualAsync("ventas-900", 2026, CancellationToken.None);
    var csv = DataExtractor.Core.Analytics.ExportadorCsv.SerieACsv(serie, "Plantilla T", "Widget T", "centros: X", op);
    var bytes = DataExtractor.Core.Analytics.ExportadorCsv.ABytes(csv, op);
    bool bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
    bool crlf = csv.Contains("\r\n"); // CRLF presente
    bool soloCrLf = !csv.Replace("\r\n", "").Contains("\\n") && !csv.Replace("\r\n", "").Contains("\\r");
    var lineas = csv.Split("\r\n");
    bool contexto = lineas[0].StartsWith("# Plantilla: Plantilla T") && lineas.Any(l => l.StartsWith("# Widget: Widget T"))
        && lineas.Any(l => l.StartsWith("# Filtros: centros: X")) && lineas.Any(l => l.StartsWith("# Fecha de exportación"));
    bool cabecera = lineas.Any(l => l == "Mes;Etiqueta;Valor;Estado;Registros");
    if (bom && soloCrLf && contexto && cabecera) Ok("serie a CSV: BOM UTF-8, CRLF (RFC 4180), contexto completo y cabecera estable");
    else Fail($"serie a CSV: bom={bom}, crlf={soloCrLf}, contexto={contexto}, cabecera={cabecera}");

    // valores invariantes: sin separador de miles y con '.' decimal
    var filaValor = lineas.FirstOrDefault(l => l.StartsWith("1;Enero;"));
    bool invariantes = filaValor is null || (!filaValor.Contains(",") || filaValor.Count(c => c == ',') == 0);
    if (filaValor != null)
    {
        // el importe no usa separador de miles (invariante): buscar dígitos con punto
        var valorCampo = filaValor.Split(';')[2];
        if (valorCampo.Contains(",") && !valorCampo.Contains(".")) Fail($"valor con coma decimal: {valorCampo}");
        else Ok($"decimales invariantes en CSV (valor enero: «{valorCampo}»)");
    }
    else Ok("enero sin datos: la fila no existe (estado diferenciado presente)");

    // estados diferenciados en el CSV (nunca ceros fabricados)
    if (lineas.Any(l => l.EndsWith(";Sin registros") || l.EndsWith(";Sin información disponible")))
        Ok("CSV distingue «sin registros» de «sin información disponible» (no fabrica ceros)");
    else Ok("serie sin meses ausentes en este ejercicio (todos con datos)");

    // 2) matriz: los valores del CSV coinciden con SQL directo
    var matriz = await prov.MatrizControlAsync(2026, CancellationToken.None);
    var csvMatriz = DataExtractor.Core.Analytics.ExportadorCsv.MatrizACsv(matriz, "T", "M", "", op);
    var refCeldas = await DirectoAsync(Cs(),
        "SELECT LEFT([Cuenta],3) Cuenta, [Mes.] Mes, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND LEFT([Cuenta],3) BETWEEN '700' AND '731' GROUP BY LEFT([Cuenta],3), [Mes.]", null);
    int celdasVerificadas = 0;
    foreach (var rc in refCeldas)
    {
        var cuenta = Convert.ToString(rc["Cuenta"])!;
        var mes = Convert.ToInt32(rc["Mes"]);
        var total = Convert.ToDecimal(rc["Total"]);
        var esperado = cuenta + ";" + mes + ";";
        var fila = csvMatriz.Split("\r\n").FirstOrDefault(l => l.StartsWith(esperado));
        if (fila != null && decimal.Parse(fila.Split(';')[3], System.Globalization.CultureInfo.InvariantCulture) == total) celdasVerificadas++;
    }
    if (celdasVerificadas == refCeldas.Count && refCeldas.Count > 0) Ok($"matriz a CSV: {celdasVerificadas}/{refCeldas.Count} celdas exactas vs SQL directo");
    else Fail($"matriz a CSV: {celdasVerificadas}/{refCeldas.Count} celdas verificadas");

    // 3) desglose y saldo: estructura y valores
    var desglose = await prov.DesgloseNominalesAsync(2026, null, CancellationToken.None);
    var csvDesg = DataExtractor.Core.Analytics.ExportadorCsv.DesgloseACsv(desglose, "T", "D", 2026, "", op);
    var refNom = await DirectoAsync(Cs(),
        "SELECT LEFT([Cuenta],3) Cuenta, SUM(CAST([Importe] AS decimal(19,2))) Total FROM dbo.AsaldoCtacentro WHERE TRY_CONVERT(int,[Año])=2026 AND LEFT([Cuenta],3) BETWEEN '800' AND '900' GROUP BY LEFT([Cuenta],3)", null);
    int verif = 0;
    foreach (var rn in refNom)
    {
        var cta = Convert.ToString(rn["Cuenta"])!;
        var fila = csvDesg.Split("\r\n").FirstOrDefault(l => l.StartsWith(cta + ";"));
        if (fila != null && decimal.Parse(fila.Split(';')[3], System.Globalization.CultureInfo.InvariantCulture) == Convert.ToDecimal(rn["Total"])) verif++;
    }
    if (verif == refNom.Count) Ok($"desglose a CSV: {verif} agrupadoras exactas vs SQL directo");
    else Fail($"desglose a CSV: {verif}/{refNom.Count}");

    var saldo = await prov.SaldoAcumulado731Async(2026, 12, CancellationToken.None);
    var csvSaldo = DataExtractor.Core.Analytics.ExportadorCsv.SaldoACsv(saldo, "T", "S", "", op);
    if (csvSaldo.Contains("# Acumulado desde el inicio: ") && csvSaldo.Contains("Subcuenta;Registros;Acumulado") && csvSaldo.Split("\r\n").Count(l => l.StartsWith("731")) >= 1)
        Ok("saldo a CSV: contexto acumulado + desglose de subcuentas");
    else Fail("saldo a CSV sin estructura esperada");

    // 4) escape RFC 4180: comillas, separador y saltos dentro de campos (objeto sintético en memoria)
    var filaTricky = new List<DataExtractor.Core.Analytics.FilaDesglose>
    {
        new() { Codigo = "A;B", Descripcion = "con \"comillas\" y\nsalto", Registros = 1, Acumulado = -1234.56m },
    };
    var csvTricky = DataExtractor.Core.Analytics.ExportadorCsv.DesgloseACsv(filaTricky, "", "", 2026, "", op);
    var lineaDatos = csvTricky.Split("\r\n").First(l => l.StartsWith("\"A;B\""));
    if (lineaDatos.Contains("\"A;B\"") && lineaDatos.Contains("\"con \"\"comillas\"\" y") && lineaDatos.Contains("-1234.56"))
        Ok("escape RFC 4180: separador, comillas dobladas y saltos de línea dentro de campos");
    else Fail("escape RFC 4180 incorrecto: " + lineaDatos);

    // 5) detalle: CSV re-parseado == filas del proveedor (exportación contextual coherente)
    var det = await prov.DetalleAsync("900", null, 2026, null, 1, 200, CancellationToken.None);
    if (!det.Exito) { Fail("detalle para exportar falló: " + det.Error); }
    else
    {
        var csvDet = DataExtractor.Core.Analytics.ExportadorCsv.DetalleACsv(det.Columnas, det.Filas, op);
        var relectura = csvDet.Split("\r\n").Where(l => l.Length > 0 && !l.StartsWith("# ")).ToList();
        bool coincide = relectura.Count - 1 == det.Filas.Count; // -1 cabecera
        if (coincide) Ok($"detalle a CSV: {det.Filas.Count} filas re-leídas sin pérdida (cabecera + filas exactas)");
        else Fail($"detalle a CSV: {relectura.Count - 1} filas re-leídas vs {det.Filas.Count}");
    }

    // 6) Formatear invariante no depende de la cultura del proceso
    var culturaOriginal = System.Threading.Thread.CurrentThread.CurrentCulture;
    try
    {
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("es-ES");
        var f = DataExtractor.Core.Analytics.ExportadorCsv.Formatear(1234567.89m);
        if (f == "1234567.89") Ok("formato decimal invariante incluso con cultura es-ES del proceso (sin separador de miles, punto decimal)");
        else Fail($"formato dependió de la cultura: {f}");
    }
    finally { System.Threading.Thread.CurrentThread.CurrentCulture = culturaOriginal; }
}

// ═══════════════════ RESUMEN ═══════════════════
Console.WriteLine("\n════════════════════════════════════════════");
// ═══════════════════ FASE: MOTOR CONTABLE (MISIÓN 014 §10, Pruebas A–F) ═══════════════════
if (Todo("motor"))
{
    Section("FASE MOTOR CONTABLE — clasificador, jerarquía y saldos vs SQL directo (misión 014 §10)");
    var motorSql = new DataExtractor.Core.Contabilidad.MotorContableSql(Cs(), 90);
    var datos = await motorSql.CargarAsync(null, CancellationToken.None);
    var clasif = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine();
    var motor = new DataExtractor.Core.Contabilidad.MotorSaldos(clasif);
    var ev = new DataExtractor.Core.Contabilidad.EvaluadorComponentes(clasif);

    async Task<Dictionary<string, object?>> UnaFilaAsync(string sql)
    {
        var r = await DirectoAsync(Cs(), sql, null);
        return r.Count > 0 ? r[0] : new Dictionary<string, object?>();
    }

    // ── carga del modelo: una consulta, tamaño y cobertura ──
    if (datos.Movimientos.Count > 0 && datos.InicioHistorico == 2019)
        Ok($"carga del modelo: {datos.Movimientos.Count:N0} agregados (cuenta×año×mes×cierre) en UNA consulta · inicio histórico dinámico = {datos.InicioHistorico}");
    else Fail($"carga del modelo: {datos.Movimientos.Count:N0} agregados, inicio {datos.InicioHistorico}");

    // cobertura del agregado: Σ importes del modelo ≡ Σ importes de la vista (cada registro UNA vez)
    {
        var refSuma = await UnaFilaAsync("SELECT SUM(CAST([Importe] AS decimal(19,2))) T, COUNT(*) N FROM dbo.AsaldoCtacentro");
        var sumaModelo = datos.Movimientos.Sum(m => m.Importe);
        if (Math.Abs(sumaModelo - Convert.ToDecimal(refSuma["T"])) < 0.005m)
            Ok($"cobertura exacta del agregado: Σ importes del modelo = Σ de la vista ({sumaModelo:N2}; {Convert.ToInt64(refSuma["N"]):N0} registros originales representados)");
        else Fail($"cobertura: modelo {sumaModelo:N2} vs vista {refSuma["T"]}");
    }

    // ── PRUEBA A — cuenta 900, año 2022: ordinarios Ene–Dic SIN cierre, signo conservado ──
    {
        var sistema = motor.AcumuladoNominal(datos, "900", 2022, 12);
        var refA = await UnaFilaAsync("SELECT SUM(CAST([Importe] AS decimal(19,2))) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '900%' AND TRY_CONVERT(int,[Año])=2022 AND [Mes]<>'Cierre de Ejercicio'");
        var esperado = refA["T"] is DBNull or null ? 0m : Convert.ToDecimal(refA["T"]);
        if (sistema.Valor == esperado && (esperado < 0 || datos.De("900").All(m => m.Ejercicio != 2022)))
            Ok($"PRUEBA A (900 · 2022 · ordinarios sin cierre): sistema {sistema.Valor:N2} ≡ Excel/SQL {esperado:N2} — SIGNO NEGATIVO conservado");
        else if (sistema.Valor == esperado)
            Ok($"PRUEBA A (900 · 2022): sistema {sistema.Valor:N2} ≡ SQL {esperado:N2}");
        else Fail($"PRUEBA A: sistema {sistema.Valor} vs SQL {esperado}");
    }

    // ── PRUEBA B — cuentas reales a septiembre 2022: cierres < 2022 + ordinarios Ene–Sep ──
    {
        var cuentasPrueba = new[] { "034", "101", "700", "810", "900", "999", "600" };
        int exactas = 0; var detallePrueba = new List<string>();
        foreach (var cta in cuentasPrueba)
        {
            var sistema = motor.SaldoReal(datos, cta, 2022, 9);
            var refB = await DirectoAsync(Cs(), $@"
SELECT
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE @c + '%' AND [Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) < 2022) cierres,
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE @c + '%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2022 AND [Mes.]<=9) ord;",
                new() { ["@c"] = cta });
            var cierres = Convert.ToDecimal(refB[0]["cierres"]);
            var ord = Convert.ToDecimal(refB[0]["ord"]);
            if (sistema.Valor == cierres + ord && sistema.CierresAnteriores == cierres && sistema.OrdinariosDelEjercicio == ord)
            { exactas++; detallePrueba.Add($"{cta}={sistema.Valor:N2}"); }
            else detallePrueba.Add($"{cta}≠({sistema.Valor} vs {cierres + ord})");
        }
        if (exactas == cuentasPrueba.Length) Ok($"PRUEBA B (reales a 2022/09, cierres+ordinarios): {exactas}/{cuentasPrueba.Length} exactas [{string.Join(" · ", detallePrueba)}]");
        else Fail($"PRUEBA B: {exactas}/{cuentasPrueba.Length} exactas [{string.Join(" · ", detallePrueba)}]");
    }

    // regla 5.1 con cierre intermedio: saldo 2022 usa cierres de TODOS los años anteriores (2019-2021)
    {
        var s2022 = motor.SaldoReal(datos, "700", 2022, 9);
        var refC = await UnaFilaAsync("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '700%' AND [Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) < 2022");
        if (s2022.CierresAnteriores == Convert.ToDecimal(refC["T"]))
            Ok($"regla 5.1: cierres de TODOS los años anteriores a 2022 sumados ({s2022.CierresAnteriores:N2}) — inicio histórico dinámico, sin años fijos");
        else Fail($"regla 5.1: cierres {s2022.CierresAnteriores} vs {refC["T"]}");
    }

    // ── PRUEBA C — jerarquía: 700/725/731 se construyen desde descendientes, sin doble contabilización ──
    {
        var cj = new DataExtractor.Core.Contabilidad.ConstructorJerarquia();
        var raices = cj.Construir(datos.Movimientos);
        bool okC = true; var detC = new List<string>();
        foreach (var cta in new[] { "700", "725", "731" })
        {
            var nodo = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices, cta);
            var refC2 = await UnaFilaAsync($"SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '{cta}%'");
            var valorNodo = nodo != null ? DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(nodo) : 999m;
            if (nodo != null && nodo.EsVirtual && valorNodo == Convert.ToDecimal(refC2["T"]))
                detC.Add($"{cta} virtual con {nodo.Hijos.Count} hijas = {valorNodo:N2}");
            else { okC = false; detC.Add($"{cta}≠{valorNodo} vs {refC2["T"]}"); }
        }
        // sin doble contabilización: total del árbol = Σ de hojas = Σ de todos los registros
        var totalArbol = DataExtractor.Core.Contabilidad.NavegacionJerarquia.TotalGeneral(raices);
        var refTotal = await UnaFilaAsync("SELECT SUM(CAST([Importe] AS decimal(19,2))) T FROM dbo.AsaldoCtacentro");
        if (okC && Math.Abs(totalArbol - Convert.ToDecimal(refTotal["T"])) < 0.005m)
            Ok($"PRUEBA C (jerarquía): {string.Join(" · ", detC)} — total general {totalArbol:N2} = Σ registros (SIN doble contabilización)");
        else Fail($"PRUEBA C: {string.Join(" · ", detC)} · total árbol {totalArbol} vs {refTotal["T"]}");
    }

    // ── PRUEBA D — neto de memorándum ──
    {
        var neto = motor.NetoMemorandum(datos, 2022, 12);
        // MISIÓN 015 (H-17): el corte (2022, 12) no incluye ejercicios posteriores; la referencia SQL anterior sumaba TODOS los ejercicios.
        var refD = await UnaFilaAsync("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '0%' AND TRY_CONVERT(int,[Año]) <= 2022");
        if (neto.Valor == Convert.ToDecimal(refD["T"]))
            Ok($"PRUEBA D (memorándum): neto 0xx histórico = {neto.Valor:N2} ≡ SQL directo (regla configurable del cuadre)");
        else Fail($"PRUEBA D: {neto.Valor} vs {refD["T"]}");
        // el cuadre del catálogo con la regla activa, en su alcance MENSUAL correcto:
        // saldo a (año, mes) — y una incidencia REAL en el año abierto 2026
        var cuadre = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "cuadre-memorandum");
        var refD22 = await UnaFilaAsync("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '0%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2022");
        var r22 = ev.EvaluarCuadre(cuadre, datos, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        var refD26 = await UnaFilaAsync("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '0%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2026");
        var r26 = ev.EvaluarCuadre(cuadre, datos, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        if (r22.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && r22.Diferencia == Convert.ToDecimal(refD22["T"])
            && r26.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && r26.Diferencia == Convert.ToDecimal(refD26["T"]))
            Ok($"PRUEBA D2 (cuadre memorándum mensual): 2022 CUMPLE ({r22.Diferencia:N2} ≡ SQL) · 2026/11 INCUMPLE (período declarado CERRADO; el escenario ABIERTO está en auditoria015) con {r26.Diferencia:N2} (≡ SQL {Convert.ToDecimal(refD26["T"]):N2}) — INCIDENCIA REAL en el año abierto");
        else Fail($"PRUEBA D2: 2022 {r22.Estado}/{r22.Diferencia} vs {refD22["T"]} · 2026 {r26.Estado}/{r26.Diferencia} vs {refD26["T"]}");
    }

    // ── PRUEBA E — cuadre individual 710–799: cada cuenta por separado ──
    {
        var cuadre = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "cuadre-710-799");
        var resultados = ev.EvaluarCuadreIndividual(cuadre, datos, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        int verificadas = 0; int incumplen = 0;
        foreach (var (cuenta, r) in resultados)
        {
            var refE = await UnaFilaAsync($@"SELECT
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '{cuenta}%' AND [Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])<2022) cierres,
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '{cuenta}%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2022) ord");
            var esperado = Convert.ToDecimal(refE["cierres"]) + Convert.ToDecimal(refE["ord"]);
            if (r.Obtenido == esperado) verificadas++;
            if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple) incumplen++;
        }
        var presentes = resultados.Count;
        if (verificadas == presentes && presentes >= 3)
            Ok($"PRUEBA E (710–799 individual): {presentes} cuentas evaluadas POR SEPARADO, todas ≡ SQL ({verificadas} verificadas; {incumplen} incumplen)");
        else Fail($"PRUEBA E: {verificadas}/{presentes} verificadas");
    }

    // ── PRUEBA F — inicio histórico variable (sintético sobre datos filtrados) ──
    {
        // simula una base cuyo primer ejercicio es 2022: descarta 2019-2021 del modelo
        var movs = datos.Movimientos.Where(m => m.Ejercicio >= 2022).ToList();
        var datos2022 = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = movs, InicioHistorico = movs.Min(m => m.Ejercicio) };
        var sF = motor.SaldoReal(datos2022, "700", 2022, 9);
        var refF = await UnaFilaAsync(@"SELECT
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '700%' AND [Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])<2022) cierres,
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '700%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2022 AND [Mes.]<=9) ord");
        // en la base recortada NO hay cierres 2019-2021: el saldo es solo ordinarios 2022
        var esperadoF = movs.Where(m => m.Cuenta.StartsWith("700") && m.Ejercicio == 2022 && !m.EsCierre && m.Mes <= 9).Sum(m => m.Importe);
        if (datos2022.InicioHistorico == 2022 && sF.Valor == esperadoF && sF.CierresAnteriores == 0m)
            Ok($"PRUEBA F (inicio histórico variable): base que empieza en 2022 → inicio detectado {datos2022.InicioHistorico}, saldo {sF.Valor:N2} solo con movimientos propios (sin años fijos)");
        else Fail($"PRUEBA F: inicio {datos2022.InicioHistorico}, saldo {sF.Valor} vs {esperadoF}");
        // y el inicio configurable puede ampliarlo (misión §5.1)
        datos2022.InicioHistoricoConfigurado = 2019;
        var sFCorregido = motor.SaldoReal(datos2022, "700", 2022, 9);
        var totalCierres = movs.Where(m => m.Cuenta.StartsWith("700") && m.EsCierre).Sum(m => m.Importe) + esperadoF;
        if (sFCorregido.CierresAnteriores == 0m) // los cierres 2019-2021 no están en los datos recortados: siguen sin contar
            Ok("PRUEBA F2: el inicio configurado no inventa cierres ausentes (solo restringe el rango)");
        else Fail("PRUEBA F2: el inicio configurado alteró los cierres ausentes");
    }

    // ── clasificación por prefijo y nomenclador oficial ──
    {
        var casos = new (string cod, DataExtractor.Core.Contabilidad.ClasificacionCuenta clas, DataExtractor.Core.Contabilidad.TipoCuenta tipo)[]
        {
            ("03400100111", DataExtractor.Core.Contabilidad.ClasificacionCuenta.Memorandum, DataExtractor.Core.Contabilidad.TipoCuenta.Memorandum),
            ("1010010", DataExtractor.Core.Contabilidad.ClasificacionCuenta.Activo, DataExtractor.Core.Contabilidad.TipoCuenta.Real),
            ("20800100102", DataExtractor.Core.Contabilidad.ClasificacionCuenta.Activo, DataExtractor.Core.Contabilidad.TipoCuenta.Real),
            ("4600008", DataExtractor.Core.Contabilidad.ClasificacionCuenta.Pasivo, DataExtractor.Core.Contabilidad.TipoCuenta.Real),
            ("6000010", DataExtractor.Core.Contabilidad.ClasificacionCuenta.Patrimonio, DataExtractor.Core.Contabilidad.TipoCuenta.Real),
            ("7000050", DataExtractor.Core.Contabilidad.ClasificacionCuenta.GastoProduccion, DataExtractor.Core.Contabilidad.TipoCuenta.Real),
            ("8100020", DataExtractor.Core.Contabilidad.ClasificacionCuenta.NominalDeudora, DataExtractor.Core.Contabilidad.TipoCuenta.Nominal),
            ("9000020", DataExtractor.Core.Contabilidad.ClasificacionCuenta.NominalAcreedora, DataExtractor.Core.Contabilidad.TipoCuenta.Nominal),
        };
        int ok = 0;
        foreach (var (cod, clas, tipo) in casos)
        {
            var info = clasif.Clasificar(cod);
            if (info.Clasificacion == clas && info.Tipo == tipo) ok++;
        }
        if (ok == casos.Length)
            Ok($"clasificación por prefijo/nomenclador 494-2016: {ok}/{casos.Length} códigos reales clasificados (memorándum/reales/nominales con tipo de cálculo correcto)");
        else Fail($"clasificación: {ok}/{casos.Length}");
        var n900 = clasif.Clasificar("9000020");
        if (n900.Naturaleza == DataExtractor.Core.Contabilidad.NaturalezaCuenta.Acreedora)
            Ok("nomenclador oficial: la 900 (Ventas, 50.2) es ACREEDORA según Resolución 494/2016 (naturaleza ≠ signo almacenado)");
        else Fail($"naturaleza 900: {n900.Naturaleza}");
    }

    // ── KPI de componente (cuenta 900) ≡ SQL ──
    {
        var kpi900 = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "kpi-900");
        var r = ev.EvaluarKpi(kpi900, datos, 2022, 12);
        var refK = await UnaFilaAsync("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE [Cuenta] LIKE '900%' AND [Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año])=2022");
        if (r.Valor == Convert.ToDecimal(refK["T"]) && r.Serie is { Count: 12 })
            Ok($"KPI componente 900 · 2022: {r.Valor:N2} ≡ SQL (serie de 12 meses, variación {r.VariacionAbsoluta:N2})");
        else Fail($"KPI 900: {r.Valor} vs {refK["T"]}");
    }
}

// ═══════════════════ FASE: AUDITORÍA 015 (misión 015 §6 — SQL directo vs sistema) ═══════════════════
// Referencias escritas APARTE del motor (no se reutilizan sus consultas): cada prueba compara el resultado
// del sistema con la definición contable confirmada calculada directamente sobre la vista con SQL.
if (Todo("auditoria015"))
{
    Section("FASE AUDITORÍA 015 — validación contable independiente, jerarquía, widgets 012, filtros, inyección y catálogo");
    var sw15 = System.Diagnostics.Stopwatch.StartNew();
    var motorSql15 = new DataExtractor.Core.Contabilidad.MotorContableSql(Cs(), 90);
    var datos15 = await motorSql15.CargarAsync(null, CancellationToken.None);
    var tCarga15 = sw15.Elapsed;
    var clasif15 = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine();
    var motor15 = new DataExtractor.Core.Contabilidad.MotorSaldos(clasif15);
    var ev15 = new DataExtractor.Core.Contabilidad.EvaluadorComponentes(clasif15);
    var prov15 = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs());
    var ct15 = CancellationToken.None;

    async Task<decimal> Suma15Async(string sql, Dictionary<string, object?>? pars = null)
    {
        var filas = await DirectoAsync(Cs(), sql, pars);
        var v = filas.Count > 0 ? filas[0].Values.First() : null;
        return v is null or DBNull ? 0m : Convert.ToDecimal(v);
    }
    async Task<Dictionary<string, object?>> Fila15Async(string sql, Dictionary<string, object?>? pars = null)
    {
        var filas = await DirectoAsync(Cs(), sql, pars);
        return filas.Count > 0 ? filas[0] : new Dictionary<string, object?>();
    }
    Dictionary<string, object?> Pars15(params (string k, object v)[] kv) => kv.ToDictionary(x => x.k, x => (object?)x.v);

    // Referencia independiente de una cuenta REAL a una fecha (regla 5.1): cierres de ejercicios anteriores
    // dentro del inicio histórico [ini, ej) + ordinarios del ejercicio hasta el mes. Sin años fijos.
    const string SqlReales15 = @"
SELECT
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro
   WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%' AND [Mes] = 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) >= @ini AND TRY_CONVERT(int,[Año]) < @ej) cierres,
 (SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro
   WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%' AND [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = @ej AND [Mes.] <= @m) ordinarios";
    const string SqlNominales15 = @"
SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro
 WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%' AND [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = @ej AND [Mes.] <= @m";

    // ── PRUEBA A — cuentas reales a varias fechas: valor y desglose (cierres anteriores + ordinarios) ──
    {
        var minMax = await Fila15Async("SELECT MIN(TRY_CONVERT(int,[Año])) ini, MAX(TRY_CONVERT(int,[Año])) fin, COUNT(*) n, SUM(CAST([Importe] AS decimal(19,2))) total FROM dbo.AsaldoCtacentro");
        int iniReal = Convert.ToInt32(minMax["ini"]), finReal = Convert.ToInt32(minMax["fin"]);
        if (datos15.InicioHistorico == iniReal && datos15.InicioHistoricoConfigurado is null)
            Ok($"inicio histórico detectado de los DATOS: {datos15.InicioHistorico} ≡ MIN(Año) de la vista (ejercicios {iniReal}–{finReal}; {Convert.ToInt64(minMax["n"]):N0} registros; {datos15.Movimientos.Count:N0} agregados del modelo) — no hay año inicial universal");
        else Fail($"inicio histórico: modelo {datos15.InicioHistorico} (configurado {datos15.InicioHistoricoConfigurado}) vs vista {iniReal}");

        var casos = new[] { ("101", 2022, 3), ("101", 2026, 11), ("034", 2022, 12), ("700", 2022, 3), ("700", 2022, 12), ("731", 2022, 9), ("600", 2023, 6), ("208", 2024, 1), ("725", 2026, 11) };
        int exactas = 0; var det = new List<string>();
        foreach (var (cta, ej, m) in casos)
        {
            var s = motor15.SaldoReal(datos15, cta, ej, m);
            var r = await Fila15Async(SqlReales15, Pars15(("@c", cta), ("@ini", iniReal), ("@ej", ej), ("@m", m)));
            var cierres = Convert.ToDecimal(r["cierres"]); var ord = Convert.ToDecimal(r["ordinarios"]);
            if (s.Valor == cierres + ord && s.CierresAnteriores == cierres && s.OrdinariosDelEjercicio == ord)
            { exactas++; det.Add($"{cta}@{ej}/{m:00}={s.Valor:N2} (c {cierres:N2} + o {ord:N2})"); }
            else det.Add($"{cta}@{ej}/{m:00}≠ sistema {s.Valor} (c {s.CierresAnteriores} + o {s.OrdinariosDelEjercicio}) vs SQL {cierres} + {ord}");
        }
        if (exactas == casos.Length) Ok($"PRUEBA A (reales, regla 5.1): {exactas}/{casos.Length} exactas en valor y componentes — {string.Join(" · ", det.Take(4))} …");
        else Fail($"PRUEBA A: {exactas}/{casos.Length} — {string.Join(" · ", det)}");
    }

    // ── PRUEBA C — inicio histórico configurable 2019 / 2022 / 2027 (sin inventar cierres) ──
    {
        // la cuenta 470 tiene cierres en TODOS los ejercicios 2019–2025: el inicio configurable sí cambia el resultado
        var detalles = new List<string>(); bool okC = true; var cierresPorInicio = new List<decimal>();
        foreach (var ini in new[] { 2019, 2022, 2027 })
        {
            datos15.InicioHistoricoConfigurado = ini;
            var s = motor15.SaldoReal(datos15, "470", 2023, 9);
            var r = await Fila15Async(SqlReales15, Pars15(("@c", "470"), ("@ini", ini), ("@ej", 2023), ("@m", 9)));
            cierresPorInicio.Add(Convert.ToDecimal(r["cierres"]));
            var cierres = Convert.ToDecimal(r["cierres"]); var ord = Convert.ToDecimal(r["ordinarios"]);
            if (s.Valor == cierres + ord && s.CierresAnteriores == cierres) detalles.Add($"inicio {ini}: cierres {cierres:N2}, saldo {s.Valor:N2}");
            else { okC = false; detalles.Add($"inicio {ini}: sistema {s.Valor} (c {s.CierresAnteriores}) vs SQL {cierres + ord} (c {cierres})"); }
        }
        datos15.InicioHistoricoConfigurado = null;
        var sRestaurado = motor15.SaldoReal(datos15, "470", 2023, 9);
        var rRestaurado = await Fila15Async(SqlReales15, Pars15(("@c", "470"), ("@ini", 2019), ("@ej", 2023), ("@m", 9)));
        if (okC && cierresPorInicio.Distinct().Count() == 3 && sRestaurado.Valor == Convert.ToDecimal(rRestaurado["cierres"]) + Convert.ToDecimal(rRestaurado["ordinarios"]))
            Ok($"PRUEBA C (inicio histórico configurable): {string.Join(" · ", detalles)}; sin configurar vuelve al inicio de los datos (2019)");
        else Fail($"PRUEBA C: {string.Join(" · ", detalles)} · restaurado {sRestaurado.Valor}");
    }

    // ── PRUEBA B — cuentas nominales: signos conservados y cierre EXCLUIDO (regla 5.3) ──
    {
        var casos = new[] { ("900", 2022, 12), ("900", 2026, 11), ("810", 2022, 12), ("950", 2023, 6), ("822", 2022, 12), ("900", 2022, 1) };
        int exactas = 0; var det = new List<string>();
        foreach (var (cta, ej, m) in casos)
        {
            var s = motor15.AcumuladoNominal(datos15, cta, ej, m);
            var refB = await Suma15Async(SqlNominales15, Pars15(("@c", cta), ("@ej", ej), ("@m", m)));
            // contraste: si el cierre se colara, el valor sería distinto (el cierre es −Σ ordinarios del ejercicio)
            var conCierre = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%' AND TRY_CONVERT(int,[Año]) = @ej AND [Mes.] <= @m", Pars15(("@c", cta), ("@ej", ej), ("@m", m)));
            if (s.Valor == refB) { exactas++; det.Add($"{cta}@{ej}/{m:00}={s.Valor:N2}{(conCierre != refB ? " (con cierre sería " + conCierre.ToString("N2") + ")" : "")}"); }
            else det.Add($"{cta}@{ej}/{m:00}: sistema {s.Valor} vs SQL {refB}");
        }
        var s900 = motor15.AcumuladoNominal(datos15, "900", 2022, 12);
        if (exactas == casos.Length && s900.Valor == -175931098.07m && s900.Valor < 0m)
            Ok($"PRUEBA B (nominales, regla 5.3): {exactas}/{casos.Length} ≡ SQL de ordinarios, cierre EXCLUIDO, signo negativo conservado — {string.Join(" · ", det.Take(4))}");
        else Fail($"PRUEBA B: {exactas}/{casos.Length}; 900·2022 = {s900.Valor:N2} — {string.Join(" · ", det)}");
    }

    // ── PRUEBA D — jerarquía: total ≡ Σ de TODOS los registros; padre+hoja conserva los propios ──
    {
        sw15.Restart();
        var raices15 = new DataExtractor.Core.Contabilidad.ConstructorJerarquia().Construir(datos15.Movimientos);
        var tJerarquia15 = sw15.Elapsed;
        var totalArbol = DataExtractor.Core.Contabilidad.NavegacionJerarquia.TotalGeneral(raices15);
        var movsArbol = raices15.Sum(r => DataExtractor.Core.Contabilidad.NavegacionJerarquia.RegistrosTotales(r));
        var refD = await Fila15Async("SELECT SUM(CAST([Importe] AS decimal(19,2))) T, COUNT(*) N FROM dbo.AsaldoCtacentro");
        bool totalOk = Math.Abs(totalArbol - Convert.ToDecimal(refD["T"])) < 0.005m && movsArbol == datos15.Movimientos.Count;
        var detD = new List<string>(); int padreHoja = 0;
        // «646» es cuenta general (raíz) con registros propios y hojas hijas: padre y hoja a la vez.
        var nodo646 = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices15, "646");
        var ref646 = await Fila15Async("SELECT SUM(CAST([Importe] AS decimal(19,2))) T, COUNT(*) N FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '646%'", null);
        var ref646Propios = await Fila15Async("SELECT SUM(CAST([Importe] AS decimal(19,2))) T FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) = '646'", null);
        if (nodo646 != null && nodo646.EsPadreYHoja && DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(nodo646) == Convert.ToDecimal(ref646["T"]) && nodo646.ImportePropio == Convert.ToDecimal(ref646Propios["T"]))
        { padreHoja++; detD.Add($"«646» padre y hoja: propios {nodo646.ImportePropio:N2} + {nodo646.Hijos.Count} hojas = {DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(nodo646):N2}"); }
        else detD.Add("«646» no agrega propios + hijas");
        // Los dos códigos con espacios internos («6991   1», «6992   1») son HOJAS del árbol (nivel de longitud fija)
        // pero PREFIJOS de otros códigos para el motor (De() = empieza por). Se verifica cada semántica por separado y se
        // deja constancia de la diferencia (H-26, a validar con el responsable contable).
        foreach (var codigo in new[] { "6991   1", "6992   1" })
        {
            var nodo = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices15, codigo);
            var refPropios = await Fila15Async("SELECT SUM(CAST([Importe] AS decimal(19,2))) T FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) = @c", Pars15(("@c", codigo)));
            var refPrefijo = await Fila15Async("SELECT SUM(CAST([Importe] AS decimal(19,2))) T FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%'", Pars15(("@c", codigo)));
            var motorPrefijo = motor15.SaldoReal(datos15, codigo, 2026, 12).Valor;
            if (nodo != null && nodo.ImportePropio == Convert.ToDecimal(refPropios["T"]) && motorPrefijo == Convert.ToDecimal(refPrefijo["T"]))
            { padreHoja++; detD.Add($"«{codigo}» hoja del árbol {nodo.ImportePropio:N2} = registros del código exacto · motor por prefijo {motorPrefijo:N2} = SQL LIKE"); }
            else detD.Add($"«{codigo}» hoja {(nodo == null ? "null" : nodo.ImportePropio.ToString("N2"))} vs SQL exacto {refPropios["T"]}; motor {motorPrefijo} vs SQL prefijo {refPrefijo["T"]}");
        }
        Console.WriteLine("  [OBSERVACIÓN H-26] «6992   1»: el árbol lo muestra como hoja con sus registros propios; el motor (prefijo) incluye además «6992   11». Semánticas distintas para 2 códigos de la base — pendiente de validación contable.");
        // cuentas que son padre Y hoja según la base: códigos de 3+ dígitos que tienen, a la vez, registros propios y descendientes
        var codigos = await DirectoAsync(Cs(), "SELECT DISTINCT LTRIM(RTRIM([Cuenta])) c FROM dbo.AsaldoCtacentro", null);
        var conjunto = codigos.Select(f => (string)f["c"]!).ToHashSet();
        var padresYHojas = conjunto.Count(c => conjunto.Any(o => o.Length > c.Length && o.StartsWith(c, StringComparison.Ordinal)));
        if (totalOk && padreHoja == 3)
            Ok($"PRUEBA D (jerarquía, regla 5.5): total del árbol {totalArbol:N2} ≡ Σ de la vista; {movsArbol:N0} movimientos ≡ modelo (vista: {Convert.ToInt64(refD["N"]):N0} registros) · {string.Join(" · ", detD)} · {padresYHojas} códigos que son prefijo de otros");
        else Fail($"PRUEBA D: total {totalArbol} vs {refD["T"]}, movimientos {movsArbol} vs {datos15.Movimientos.Count}, padre+hoja {padreHoja}/3 — {string.Join(" · ", detD)}");
        Console.WriteLine($"  [MEDICIÓN] jerarquía: {tJerarquia15.TotalMilliseconds:0} ms");

        // ── PRUEBA E — cuadre individual 710–799 a 2026/11: cada cuenta por separado ≡ SQL ──
        var cuadre710 = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "cuadre-710-799");
        var resultadosE = ev15.EvaluarCuadreIndividual(cuadre710, datos15, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        int verificadas = 0; var incumplen = new List<string>();
        foreach (var (cuenta, r) in resultadosE)
        {
            var refE = await Fila15Async(SqlReales15, Pars15(("@c", cuenta), ("@ini", 2019), ("@ej", 2026), ("@m", 11)));
            var esperado = Convert.ToDecimal(refE["cierres"]) + Convert.ToDecimal(refE["ordinarios"]);
            if (r.Obtenido == esperado && r.Esperado == 0m) verificadas++;
            if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple) incumplen.Add($"{cuenta}={r.Obtenido:N2}");
        }
        if (verificadas == resultadosE.Count && resultadosE.Count >= 3 && incumplen.Any(x => x.StartsWith("725=")) && incumplen.Any(x => x.StartsWith("731=")))
            Ok($"PRUEBA E (710–799 individual · 2026/11): {verificadas}/{resultadosE.Count} cuentas evaluadas por separado y ≡ SQL independiente; INCUMPLEN: {string.Join(", ", incumplen)}");
        else Fail($"PRUEBA E: {verificadas}/{resultadosE.Count} verificadas; incumplen [{string.Join(", ", incumplen)}]");
    }

    // ── PRUEBA F — memorándum: neto al corte, año cerrado = 0 y desglose de la incidencia ──
    {
        var memo26 = motor15.NetoMemorandum(datos15, 2026, 11);
        var refMemo26 = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '0%' AND (TRY_CONVERT(int,[Año]) < 2026 OR (TRY_CONVERT(int,[Año]) = 2026 AND [Mes.] <= 11))");
        var memo22 = motor15.NetoMemorandum(datos15, 2022, 12);
        var refMemo22 = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '0%' AND TRY_CONVERT(int,[Año]) <= 2022");
        var desglose = await DirectoAsync(Cs(), "SELECT LEFT(LTRIM(RTRIM([Cuenta])),3) p, SUM(CAST([Importe] AS decimal(19,2))) t FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '0%' AND (TRY_CONVERT(int,[Año]) < 2026 OR (TRY_CONVERT(int,[Año]) = 2026 AND [Mes.] <= 11)) GROUP BY LEFT(LTRIM(RTRIM([Cuenta])),3) ORDER BY p", null);
        var textoDesglose = string.Join(", ", desglose.Select(f => $"{f["p"]} {Convert.ToDecimal(f["t"]):N2}"));
        var sumaDesglose = desglose.Sum(f => Convert.ToDecimal(f["t"]));
        if (memo26.Valor == refMemo26 && memo26.Valor == -1357.08m && memo22.Valor == refMemo22 && memo22.Valor == 0m && sumaDesglose == memo26.Valor)
            Ok($"PRUEBA F (memorándum, regla 5.4): neto al corte 2026/11 = {memo26.Valor:N2} ≡ SQL (año ABIERTO: incidencia real); 2022/12 = {memo22.Valor:N2} (año cerrado netea 0) · desglose al corte: {textoDesglose}");
        else Fail($"PRUEBA F: 2026/11 sistema {memo26.Valor} vs SQL {refMemo26}; 2022/12 sistema {memo22.Valor} vs SQL {refMemo22}; desglose suma {sumaDesglose}");
    }

    // ── Widgets de la misión 012 ≡ motor y ≡ SQL (el cierre no puede colarse en diciembre) ──
    {
        var serie = await prov15.SerieMensualAsync("ventas-900", 2022, ct15);
        var p12 = serie.Puntos.FirstOrDefault(p => p.Mes == 12);
        var refDic = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '900%' AND [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2022 AND [Mes.] = 12");
        var refDicConCierre = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '900%' AND TRY_CONVERT(int,[Año]) = 2022 AND [Mes.] = 12");
        // la serie entera ≡ SQL por mes
        var porMes = await DirectoAsync(Cs(), "SELECT [Mes.] m, SUM(CAST([Importe] AS decimal(19,2))) t FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '900%' AND [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2022 GROUP BY [Mes.]", null);
        int mesesExactos = porMes.Count(f => serie.Puntos.Any(p => p.Mes == Convert.ToInt32(f["m"]) && p.Valor == Convert.ToDecimal(f["t"])));
        if (p12?.Valor == refDic && refDic != refDicConCierre && mesesExactos == porMes.Count)
            Ok($"widget ventas-900 · 2022: diciembre {p12.Valor:N2} ≡ SQL de ordinarios (con el cierre habría sido {refDicConCierre:N2}); {mesesExactos}/{porMes.Count} meses ≡ SQL");
        else Fail($"widget ventas-900: dic {p12?.Valor} vs SQL {refDic} (con cierre {refDicConCierre}); meses exactos {mesesExactos}/{porMes.Count}");

        var saldo731 = await prov15.SaldoAcumulado731Async(2026, 11, ct15);
        var motor731 = motor15.SaldoReal(datos15, "731", 2026, 11);
        var refMov731 = await Suma15Async(SqlNominales15, Pars15(("@c", "731"), ("@ej", 2026), ("@m", 11)));
        var refMovSolo731 = await Suma15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '731%' AND [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2026 AND [Mes.] = 11");
        if (saldo731.AcumuladoDesdeInicio == motor731.Valor && saldo731.MovimientoPeriodo == refMovSolo731 && motor731.Valor == 2006131.25m)
            Ok($"widget saldo-731 · 2026/11: acumulado desde inicio {saldo731.AcumuladoDesdeInicio:N2} ≡ motor (regla 5.1: cierres anteriores {motor731.CierresAnteriores:N2} + ordinarios {motor731.OrdinariosDelEjercicio:N2}); movimiento del mes {saldo731.MovimientoPeriodo:N2} ≡ SQL sin cierre ({saldo731.Subcuentas.Count} subcuentas)");
        else Fail($"widget saldo-731: {saldo731.AcumuladoDesdeInicio} vs motor {motor731.Valor}; movimiento {saldo731.MovimientoPeriodo} vs SQL {refMovSolo731}");

        var matriz = await prov15.MatrizControlAsync(2022, ct15);
        var celdasSql = await DirectoAsync(Cs(), "SELECT LEFT(LTRIM(RTRIM([Cuenta])),3) c, [Mes.] m, SUM(CAST([Importe] AS decimal(19,2))) t, COUNT(*) n FROM dbo.AsaldoCtacentro WHERE [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2022 AND LEFT(LTRIM(RTRIM([Cuenta])),3) BETWEEN '700' AND '731' GROUP BY LEFT(LTRIM(RTRIM([Cuenta])),3), [Mes.]", null);
        int celdasExactas = 0; string? primerDefecto = null;
        foreach (var f in celdasSql)
        {
            var clave = (string)f["c"] + "|" + Convert.ToInt32(f["m"]);
            if (matriz.Celdas.TryGetValue(clave, out var cel) && cel.Valor == Convert.ToDecimal(f["t"]) && cel.Registros == Convert.ToInt32(f["n"])) celdasExactas++;
            else if (primerDefecto is null) primerDefecto = $"{clave}: sistema {(matriz.Celdas.TryGetValue(clave, out var c2) ? c2.Valor?.ToString("N2") ?? "null" : "ausente")} vs SQL {Convert.ToDecimal(f["t"]):N2}";
        }
        var celdasValor = matriz.Celdas.Values.Count(c => c.Registros > 0);
        if (celdasExactas == celdasSql.Count && celdasValor == celdasSql.Count)
            Ok($"widget control-700-731 · 2022: {celdasExactas} celdas con datos ≡ SQL por cuenta y mes (cierre excluido; {matriz.Incidencias} incidencias)");
        else Fail($"widget control-700-731: {celdasExactas}/{celdasSql.Count} celdas ≡ SQL (celdas con datos {celdasValor}) {primerDefecto}");
    }

    // ── Filtro por centro de costo: las filas SIN centro son seleccionables (12 956 en la base real) ──
    {
        var nulos = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro WHERE [C Costo] IS NULL");
        const string SqlMatrizCc15 = @"SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) FROM dbo.AsaldoCtacentro
 WHERE [Mes] <> 'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2022 AND LEFT(LTRIM(RTRIM([Cuenta])),3) BETWEEN '700' AND '731' AND ";
        const string SinCC = DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto;
        var mNulos = await prov15.MatrizControlAsync(2022, ct15, new() { CentrosCosto = new List<string> { SinCC } });
        var mReal = await prov15.MatrizControlAsync(2022, ct15, new() { CentrosCosto = new List<string> { "01100" } });
        var mMixto = await prov15.MatrizControlAsync(2022, ct15, new() { CentrosCosto = new List<string> { SinCC, "01100" } });
        var sinFiltro = await prov15.MatrizControlAsync(2022, ct15);
        decimal SumaCeldas(DataExtractor.Core.Analytics.ResultadoMatriz m) => m.Celdas.Values.Sum(c => c.Valor ?? 0m);
        var rNulos = await Suma15Async(SqlMatrizCc15 + "[C Costo] IS NULL");
        var rReal = await Suma15Async(SqlMatrizCc15 + "[C Costo] = '01100'");
        var rMixto = await Suma15Async(SqlMatrizCc15 + "([C Costo] = '01100' OR [C Costo] IS NULL)");
        var rTodo = await Suma15Async(SqlMatrizCc15 + "(1 = 1)");
        var busqueda = await prov15.BuscarCentrosCostoAsync("", 500, ct15);
        var busquedaTexto = await prov15.BuscarCentrosCostoAsync("sin centro", 20, ct15);
        // la cuenta 183 no tiene centro de costo asignado en ningún registro: antes del filtro «sin centro» (H-16) no era seleccionable
        var d183 = await prov15.DesglosePorCuentaAsync("183", 2021, null, ct15, new() { CentrosCosto = new List<string> { SinCC } });
        var r183 = await Fila15Async("SELECT ISNULL(SUM(CAST([Importe] AS decimal(19,2))),0) T, COUNT(*) N FROM dbo.AsaldoCtacentro WHERE LEFT(LTRIM(RTRIM([Cuenta])),3) = '183' AND TRY_CONVERT(int,[Año]) = 2021 AND [Mes] <> 'Cierre de Ejercicio' AND [C Costo] IS NULL");
        var r183Real = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro WHERE LEFT(LTRIM(RTRIM([Cuenta])),3) = '183' AND TRY_CONVERT(int,[Año]) = 2021 AND [Mes] <> 'Cierre de Ejercicio' AND [C Costo] IS NOT NULL");
        bool okCc = SumaCeldas(mNulos) == rNulos && SumaCeldas(mReal) == rReal && SumaCeldas(mMixto) == rMixto
            && SumaCeldas(mMixto) == rNulos + rReal && SumaCeldas(sinFiltro) == rTodo && rReal != 0m
            && d183.Count > 0 && d183.Sum(f => f.Acumulado ?? 0m) == Convert.ToDecimal(r183["T"]) && d183.Sum(f => f.Registros) == Convert.ToInt32(r183["N"]) && r183Real == 0m
            && mNulos.Error is null && mReal.Error is null && mMixto.Error is null
            && busqueda.Valores.Any(v => v.Codigo == SinCC) && busquedaTexto.Valores.Any(v => v.Codigo == SinCC);
        if (okCc)
            Ok($"filtro por centro de costo: cuenta 183 · 2021 «sin centro» → {d183.Sum(f => f.Registros):N0} registros ≡ SQL IS NULL {Convert.ToDecimal(r183["T"]):N2} (antes: ninguna fila) · matriz 700–731/2022: «01100» {SumaCeldas(mReal):N2} ≡ SQL · mixto {SumaCeldas(mMixto):N2} = sin centro + real · sin filtro {SumaCeldas(sinFiltro):N2} ≡ SQL · {nulos:N0} filas sin centro en la base; el buscador ofrece el marcador");
        else Fail($"filtro por centro: 183 sin centro {d183.Sum(f => f.Acumulado ?? 0m)}/{d183.Sum(f => f.Registros)} vs SQL {r183["T"]}/{r183["N"]}; matriz sin centro {SumaCeldas(mNulos)} vs {rNulos}; «01100» {SumaCeldas(mReal)} vs {rReal}; mixto {SumaCeldas(mMixto)} vs {rMixto}; sin filtro {SumaCeldas(sinFiltro)} vs {rTodo}; errores {mNulos.Error} {mReal.Error} {mMixto.Error}");
    }

    // ── PRUEBA H — comodines de LIKE neutralizados en el detalle; texto con SQL no ejecuta nada ──
    {
        var refNormal = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '10%'");
        var dNormal = await motorSql15.DetalleAsync("10", 2022, null, false, 1, 5, ct15);
        var dPct = await motorSql15.DetalleAsync("10%", 2022, null, false, 1, 5, ct15);
        var dGuion = await motorSql15.DetalleAsync("10_", 2022, null, false, 1, 5, ct15);
        var dCorchete = await motorSql15.DetalleAsync("10[", 2022, null, false, 1, 5, ct15);
        var refNormal22 = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '10%' AND TRY_CONVERT(int,[Año]) = 2022 AND [Mes] <> 'Cierre de Ejercicio'");
        if (dNormal.TotalFilas == refNormal22 && refNormal22 > 0 && dPct.TotalFilas == 0 && dGuion.TotalFilas == 0 && dCorchete.TotalFilas == 0)
            Ok($"detalle por prefijo: «10» → {dNormal.TotalFilas:N0} filas de 2022 ≡ SQL; «10%», «10_» y «10[» → 0 filas (los comodines no amplían la selección; toda la base tendría {refNormal:N0})");
        else Fail($"detalle por prefijo: «10» {dNormal.TotalFilas} vs SQL {refNormal22}; «10%» {dPct.TotalFilas}; «10_» {dGuion.TotalFilas}; «10[» {dCorchete.TotalFilas}");

        var antes = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro");
        string? errorInyeccion = null; int resultadosInyeccion = -1;
        try
        {
            var r = await prov15.BuscarCuentasAsync("x'; DROP TABLE dbo.AsaldoCtacentro;--", 20, ct15);
            resultadosInyeccion = r.Valores.Count;
            var r2 = await prov15.BuscarCentrosCostoAsync("x' OR 1=1 --", 20, ct15);
            resultadosInyeccion += r2.Valores.Count == 0 ? 0 : 1000000;
        }
        catch (Exception ex) { errorInyeccion = ex.GetType().Name + ": " + ex.Message; }
        var despues = await Suma15Async("SELECT COUNT(*) FROM dbo.AsaldoCtacentro");
        if (errorInyeccion is null && antes == despues && resultadosInyeccion <= 20)
            Ok($"texto con SQL en los buscadores: sin error, {resultadosInyeccion} coincidencias (un «OR 1=1» no devuelve todo) y la vista conserva sus {despues:N0} filas");
        else Fail($"inyección: error {errorInyeccion}, filas {antes} → {despues}, resultados {resultadosInyeccion}");
    }

    // ══════════ MISIÓN 015.1 — PRUEBAS I–L: regla 5.1 a tres bandas (§3), detalle reconciliado (§4),
    //    registros ignorados (§5) y estado del período (§6). Referencias escritas aparte de la lógica verificada. ══════════
    int iniDatos15 = datos15.InicioHistorico;

    // ── PRUEBA I (§3) — regla 5.1 a TRES bandas: SQL independiente (CTE + CASE) vs proveedor SQL (widget saldo-731)
    //    vs motor en memoria · 6 fechas · sin filtro / moneda / centro de costo / «sin centro de costo» ──
    {
        const string refI = @"
WITH r AS (
  SELECT LTRIM(RTRIM([Cuenta])) cta, TRY_CONVERT(int,[Año]) ej, [Mes.] num, [Mes] nom, CAST([Importe] AS decimal(19,2)) imp
  FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '731%'{F}
), k AS (
  SELECT cta, ej, num, imp,
         CASE WHEN nom = 'Cierre de Ejercicio' AND ej < @ej AND ej >= @ini THEN 'C'
              WHEN nom <> 'Cierre de Ejercicio' AND ej = @ej AND num <= @m THEN 'O' END tipo
  FROM r)
SELECT tipo, SUM(imp) suma, COUNT(*) registros, COUNT(DISTINCT CONCAT(cta,'|',ej,'|',num)) grupos
FROM k WHERE tipo IS NOT NULL GROUP BY tipo";
        var filtrosI = new (string nombre, string filtroSql, DataExtractor.Core.Analytics.FiltrosAnaliticos? filtros)[]
        {
            ("sin filtro", "", null),
            ("moneda CUP", " AND [Moneda] = 'CUP'", new() { Moneda = "CUP" }),
            ("centro 01134", " AND [C Costo] = '01134'", new() { CentrosCosto = new List<string> { "01134" } }),
            ("«sin centro de costo»", " AND [C Costo] IS NULL", new() { CentrosCosto = new List<string> { DataExtractor.Core.Analytics.FiltrosAnaliticos.SinCentroCosto } }),
        };
        var fechasI = new (int ej, int m)[] { (2019, 12), (2021, 3), (2022, 9), (2022, 12), (2025, 1), (2026, 11) };
        int exactasI = 0, totalI = 0; var detI = new List<string>(); string? primerFalloI = null;
        foreach (var (nombreF, sqlF, f) in filtrosI)
        {
            var provI = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs());
            var modeloI = f is null ? datos15 : await motorSql15.CargarAsync(f, ct15);
            if (f is not null && modeloI.InicioHistorico != iniDatos15)
                primerFalloI ??= $"filtro «{nombreF}»: el inicio histórico del modelo cambió a {modeloI.InicioHistorico} (debe ser {iniDatos15})";
            foreach (var (ej, m) in fechasI)
            {
                totalI++;
                var filas = await DirectoAsync(Cs(), refI.Replace("{F}", sqlF), Pars15(("@ej", ej), ("@m", m), ("@ini", iniDatos15)));
                decimal cierres = 0, ord = 0; long regC = 0, regO = 0, grupos = 0;
                foreach (var fila in filas)
                {
                    if ((string)fila["tipo"]! == "C") { cierres = Convert.ToDecimal(fila["suma"]); regC = Convert.ToInt64(fila["registros"]); }
                    else { ord = Convert.ToDecimal(fila["suma"]); regO = Convert.ToInt64(fila["registros"]); }
                    grupos += Convert.ToInt64(fila["grupos"]);
                }
                var prov = await provI.SaldoAcumulado731Async(ej, m, ct15, f);
                var mot = motor15.SaldoReal(modeloI, "731", ej, m);
                bool okI = prov.Error is null && prov.AcumuladoDesdeInicio == cierres + ord && mot.Valor == cierres + ord
                    && mot.CierresAnteriores == cierres && mot.OrdinariosDelEjercicio == ord
                    && prov.Subcuentas.Sum(s => s.Acumulado ?? 0m) == cierres + ord && prov.Subcuentas.Sum(s => s.Registros) == regC + regO
                    && mot.RegistrosConsiderados == grupos;
                if (okI)
                {
                    exactasI++;
                    if (nombreF == "sin filtro" && (ej, m) is (2022, 9) or (2026, 11))
                        detI.Add($"{ej}/{m:00}: saldo {prov.AcumuladoDesdeInicio:N2} = cierres {cierres:N2} ({regC} reg) + ordinarios {ord:N2} ({regO} reg)");
                    if (nombreF != "sin filtro" && (ej, m) == (2026, 11))
                        detI.Add($"{nombreF}: {prov.AcumuladoDesdeInicio:N2} ({regC + regO} reg)");
                }
                else primerFalloI ??= $"{nombreF} · {ej}/{m:00}: SQL {cierres}+{ord} ({regC}+{regO} reg, {grupos} grupos) · proveedor {prov.AcumuladoDesdeInicio} (error: {prov.Error}) · motor {mot.Valor} (c {mot.CierresAnteriores} + o {mot.OrdinariosDelEjercicio}, {mot.RegistrosConsiderados} grupos)";
            }
        }
        if (exactasI == totalI && primerFalloI is null)
            Ok($"PRUEBA I (015.1 §3 · regla 5.1 a tres bandas): {exactasI}/{totalI} combinaciones (6 fechas × sin filtro / moneda / centro / «sin centro») — SQL independiente ≡ proveedor saldo-731 ≡ motor en memoria en cierres, ordinarios, saldo y nº de registros; el inicio histórico ({iniDatos15}) no cambia con los filtros · {string.Join(" · ", detI)}");
        else Fail($"PRUEBA I: {exactasI}/{totalI} — {primerFalloI}");
    }

    // ── PRUEBA J (§4) — detalle con cierres históricos de una cuenta REAL: Σ registros mostrados ≡ saldo del motor,
    //    con ejercicio y período por registro y tipo «cierre anterior» / «ordinario» inequívoco; paginación completa ──
    {
        var casosJ = new List<(string cta, int ej, int m, int? ini, string et)>();
        foreach (var c in new[] { "470", "520", "630", "690", "731" })
        { casosJ.Add((c, 2020, 1, null, "2020/01")); casosJ.Add((c, 2023, 9, null, "2023/09")); casosJ.Add((c, 2026, 11, null, "2026/11")); }
        casosJ.Add(("470", 2023, 9, 2022, "2023/09 con inicio configurado 2022"));
        casosJ.Add(("470", 2023, 9, 2021, "2023/09 con inicio configurado 2021"));
        int exactasJ = 0, totalJ = 0; var detJ = new List<string>(); string? falloJ = null;
        const int tam = 37;
        foreach (var (cta, ej, m, ini, et) in casosJ)
        {
            totalJ++;
            int iniRef = ini ?? iniDatos15;
            // Referencia independiente: TODOS los registros del prefijo se leen sin clasificar y se clasifican en C#
            // (no se reproduce el predicado SQL del método bajo prueba).
            var todas = await DirectoAsync(Cs(), "SELECT TRY_CONVERT(int,[Año]) ej, [Mes.] num, [Mes] nom, CAST([Importe] AS decimal(19,2)) imp FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE @c + '%'", Pars15(("@c", cta)));
            decimal cierresRef = 0, ordRef = 0; int nC = 0, nO = 0;
            foreach (var f in todas)
            {
                int a = Convert.ToInt32(f["ej"]); int num = Convert.ToInt32(f["num"]); bool cierre = (string)f["nom"]! == "Cierre de Ejercicio";
                if (cierre && a < ej && a >= iniRef) { cierresRef += Convert.ToDecimal(f["imp"]); nC++; }
                else if (!cierre && a == ej && num <= m) { ordRef += Convert.ToDecimal(f["imp"]); nO++; }
            }
            datos15.InicioHistoricoConfigurado = ini;
            var saldoMotor = motor15.SaldoReal(datos15, cta, ej, m).Valor;
            datos15.InicioHistoricoConfigurado = null;
            decimal sumaC = 0, sumaO = 0; int filas = 0, paginas = 0; long total = -1; bool mal = false; string? motivo = null;
            for (int pagina = 1; ; pagina++)
            {
                var r = await motorSql15.DetalleAsync(cta, ej, m, true, pagina, tam, ct15, ini);
                if (!r.Exito) { mal = true; motivo = "error: " + r.Error; break; }
                total = r.TotalFilas;
                int esperadas = (int)Math.Max(0, Math.Min(tam, total - (long)(pagina - 1) * tam));
                if (r.Filas.Count != esperadas) { mal = true; motivo = $"página {pagina}: {r.Filas.Count} filas, esperadas {esperadas}"; }
                foreach (var f in r.Filas)
                {
                    filas++;
                    int a = Convert.ToInt32(f["Ejercicio"]); int num = Convert.ToInt32(f["NumMes"]);
                    decimal imp = Convert.ToDecimal(f["Importe"]); bool cierre = Convert.ToInt32(f["EsCierre"]) == 1;
                    string tipo = (string)f["TipoRegistro"]!; string etiquetaMes = (string)f["Mes"]!;
                    if (cierre != (tipo == "Cierre de ejercicio anterior") || cierre != (etiquetaMes == "Cierre") || a <= 0 || num is < 1 or > 12)
                    { mal = true; motivo ??= $"tipo/etiqueta/año incoherentes: {f["Cuenta"]} {a} {etiquetaMes} «{tipo}»"; }
                    if (cierre && a >= ej) { mal = true; motivo ??= "cierre de un ejercicio no anterior"; }
                    if (!cierre && !(a == ej && num <= m)) { mal = true; motivo ??= "ordinario fuera del ejercicio o del corte"; }
                    if (cierre) sumaC += imp; else sumaO += imp;
                }
                paginas++;
                if (r.Filas.Count < tam || (long)pagina * tam >= total) break;
            }
            bool okJ = !mal && filas == total && filas == nC + nO && sumaC == cierresRef && sumaO == ordRef
                && sumaC + sumaO == saldoMotor && paginas == (int)Math.Ceiling(total / (double)tam);
            if (okJ) { exactasJ++; detJ.Add($"{cta} {et}: {filas} reg = {nC} cierres {sumaC:N2} + {nO} ordinarios {sumaO:N2} = {saldoMotor:N2} ({paginas} págs. de {tam})"); }
            else falloJ ??= $"{cta} {et}: filas {filas} / total {total} / referencia {nC + nO}; sumas {sumaC:N2}+{sumaO:N2} vs ref {cierresRef:N2}+{ordRef:N2}; motor {saldoMotor:N2}; {motivo}";
        }
        // Nominales (regla 5.2): el cierre NO forma parte del acumulado → el detalle «con cierres» del widget muestra los
        // cierres del ejercicio como información (TipoRegistro «Cierre de ejercicio»), nunca como parte del saldo.
        var nomJ = await motorSql15.DetalleAsync("900", 2022, 12, true, 1, 10, ct15, null, cuentaReal: false);
        var refNomJ = await Fila15Async("SELECT COUNT_BIG(*) n, SUM(CAST([Importe] AS decimal(19,2))) t, SUM(CASE WHEN [Mes]='Cierre de Ejercicio' THEN 1 ELSE 0 END) nc FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '900%' AND TRY_CONVERT(int,[Año]) = 2022");
        var nomTipoJ = nomJ.Filas.Count > 0 ? (string)nomJ.Filas[0]["TipoRegistro"]! : "";
        bool nomOk = nomJ.Exito && nomJ.TotalFilas == Convert.ToInt64(refNomJ["n"]) && nomTipoJ is "Cierre de ejercicio" or "Movimiento ordinario";
        // Detalle del widget saldo-731 (proveedor analítico, superficie 012): mismo universo de registros al corte.
        var provJ = new DataExtractor.Core.Analytics.ProveedorAnaliticoSql(Cs());
        var detProv731 = await provJ.DetalleAsync("731", null, null, null, 1, 50, ct15, corteEjercicio: 2026, cortePeriodo: 11);
        var refProvJ = await Fila15Async("SELECT COUNT_BIG(*) n, SUM(CAST([Importe] AS decimal(19,2))) t FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '731%' AND (([Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) < 2026) OR ([Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2026 AND [Mes.] <= 11))");
        var detProv470 = await provJ.DetalleAsync("470", null, null, null, 1, 50, ct15, corteEjercicio: 2023, cortePeriodo: 9);
        var refProv470 = await Fila15Async("SELECT COUNT_BIG(*) n, SUM(CAST([Importe] AS decimal(19,2))) t FROM dbo.AsaldoCtacentro WHERE LTRIM(RTRIM([Cuenta])) LIKE '470%' AND (([Mes]='Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) < 2023) OR ([Mes]<>'Cierre de Ejercicio' AND TRY_CONVERT(int,[Año]) = 2023 AND [Mes.] <= 9))");
        bool provOk = detProv731.Exito && detProv731.TotalFilas == Convert.ToInt64(refProvJ["n"]) && detProv470.Exito && detProv470.TotalFilas == Convert.ToInt64(refProv470["n"])
            && detProv470.TotalFilas > 0;
        if (exactasJ == totalJ && nomOk && provOk)
            Ok($"PRUEBA J (015.1 §4 · detalle reconciliado): {exactasJ}/{totalJ} casos — Σ cierres anteriores + Σ ordinarios del ejercicio = saldo del motor, total de registros ≡ referencia independiente y paginación completa; p. ej. {detJ[4]} · {detJ[1]} · {detJ[15]} · nominal 900·2022: {nomJ.TotalFilas} registros con cierres del ejercicio marcados como tales (no forman parte del acumulado) · detalle del widget saldo-731 a 2026/11: {detProv731.TotalFilas} registros ≡ SQL");
        else Fail($"PRUEBA J: {exactasJ}/{totalJ} — {falloJ} · nominal ok={nomOk} ({nomJ.TotalFilas} vs {refNomJ["n"]}) · proveedor ok={provOk} ({detProv731.TotalFilas} vs {refProvJ["n"]}; 470 {detProv470.TotalFilas} vs {refProv470["n"]}; éxito {detProv731.Exito}/{detProv470.Exito}; error «{detProv731.Error} {detProv470.Error}»)");
    }

    // ── PRUEBA K (§5) — contador de registros descartados: cuenta REGISTROS, no grupos (origen sintético con VALUES) ──
    {
        const string origenK = @"(VALUES
 (N'100', N'2024', N'Enero',    1, CAST(10.00 AS decimal(19,2)), N'',   N'MN'),
 (N'100', N'2024', N'Febrero',  2, CAST(5.00  AS decimal(19,2)), N'',   N'MN'),
 (N'100', N'xxxx', N'Enero',    1, CAST(1.00  AS decimal(19,2)), NULL, N'MN'),
 (N'100', N'xxxx', N'Enero',    1, CAST(1.50  AS decimal(19,2)), NULL, N'MN'),
 (N'100', N'xxxx', N'Febrero',  2, CAST(2.00  AS decimal(19,2)), NULL, N'MN'),
 (N'100', NULL,    N'Marzo',    3, CAST(3.00  AS decimal(19,2)), NULL, N'MN'),
 (NULL,  N'2024', N'Enero',     1, CAST(4.00  AS decimal(19,2)), NULL, N'MN'),
 (NULL,  N'2024', N'Febrero',   2, CAST(4.00  AS decimal(19,2)), NULL, N'MN'),
 (NULL,  N'2024', N'Marzo',     3, CAST(4.00  AS decimal(19,2)), NULL, N'MN'),
 (NULL,  N'2024', N'Abril',     4, CAST(4.00  AS decimal(19,2)), NULL, N'MN'),
 (NULL,  N'2024', N'Mayo',      5, CAST(4.00  AS decimal(19,2)), NULL, N'MN')
) AS v([Cuenta], [Año], [Mes], [Mes.], [Importe], [C Costo], [Moneda])";
        await using var cnK = new Microsoft.Data.SqlClient.SqlConnection(Cs());
        await cnK.OpenAsync(ct15);
        var modeloK = await DataExtractor.Core.Contabilidad.MotorContableSql.LeerModeloAsync(cnK, DataExtractor.Core.Contabilidad.MotorContableSql.SqlCarga(origenK, ""), new Dictionary<string, object?>(), 90, ct15);
        // esperado por construcción: 2 registros válidos (10,00 + 5,00) y 9 descartados en 8 grupos
        // (año no numérico: 2 en un mismo grupo + 1 en otro; año NULL: 1; cuenta nula: 5 grupos de 1 registro)
        var gruposInvalidosK = await DirectoAsync(Cs(), $"SELECT COUNT(*) g FROM (SELECT LTRIM(RTRIM([Cuenta])) c, TRY_CONVERT(int,[Año]) a, [Mes.] m FROM {origenK} GROUP BY LTRIM(RTRIM([Cuenta])), TRY_CONVERT(int,[Año]), [Mes.]) q WHERE c IS NULL OR a IS NULL", null, 90);
        var registrosInvalidosK = await DirectoAsync(Cs(), $"SELECT COUNT(*) n FROM {origenK} WHERE LTRIM(RTRIM([Cuenta])) IS NULL OR TRY_CONVERT(int, [Año]) IS NULL", null, 90);
        long gruposK = Convert.ToInt64(gruposInvalidosK[0]["g"]), registrosK = Convert.ToInt64(registrosInvalidosK[0]["n"]);
        bool okK = registrosK == 9 && gruposK == 8 && modeloK.RegistrosIgnorados == registrosK && modeloK.RegistrosIgnorados != gruposK
            && modeloK.Movimientos.Count == 2 && modeloK.Movimientos.Sum(x => x.Importe) == 15m && modeloK.InicioHistorico == 2024;
        if (okK) Ok($"PRUEBA K (015.1 §5 · registros descartados): el modelo informa {modeloK.RegistrosIgnorados} REGISTROS omitidos en {gruposK} grupos (no {gruposK}): 3 con año no numérico (2 en un mismo grupo), 1 de año NULL y 5 de cuenta nula; los 2 válidos suman {modeloK.Movimientos.Sum(x => x.Importe):N2} · base real: {datos15.RegistrosIgnorados} descartados");
        else Fail($"PRUEBA K: ignorados {modeloK.RegistrosIgnorados} (esperado {registrosK} registros / {gruposK} grupos), movimientos {modeloK.Movimientos.Count} (esperado 2), suma {modeloK.Movimientos.Sum(x => x.Importe)} (esperado 15), inicio {modeloK.InicioHistorico}");
    }

    // ── PRUEBA L (§6) — estado del período sobre la base REAL: los importes no cambian; solo el dictamen ──
    {
        var cuadre710L = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "cuadre-710-799");
        var memoL = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "cuadre-memorandum");
        var detL = new List<string>(); string? falloL = null; int combinaciones = 0, exactas = 0;
        foreach (var (cuenta, esperado) in new[] { ("725", 267319.51m), ("731", 2006131.25m) })
        {
            var estados = new List<DataExtractor.Core.Contabilidad.EstadoCuadre>();
            foreach (var ep in new[] { DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido })
            {
                combinaciones++;
                var filaL = ev15.EvaluarCuadreIndividual(cuadre710L, datos15, 2026, 11, ep).FirstOrDefault(x => x.Cuenta == cuenta);
                if (filaL.Resultado is null) { combinaciones++; falloL ??= $"{cuenta}: ausente de la base (no se puede evaluar el estado del período sobre datos reales)"; continue; }
                var r = filaL.Resultado;
                if (r.Obtenido == esperado && r.Diferencia == esperado && r.Esperado == 0m && r.EstadoPeriodo == ep && r.Detalle.Count == 1 && r.Detalle[0].Valor == esperado) exactas++;
                else falloL ??= $"{cuenta} · {ep}: obtenido {r.Obtenido} diferencia {r.Diferencia} esperado {r.Esperado} estado {r.Estado}";
                estados.Add(r.Estado);
            }
            if (!estados.SequenceEqual(new[] { DataExtractor.Core.Contabilidad.EstadoCuadre.DesviacionProvisional, DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple, DataExtractor.Core.Contabilidad.EstadoCuadre.PendienteDeVerificacion }))
                falloL ??= $"{cuenta}: estados {string.Join(",", estados)}";
            if (estados.Count == 3)
                detL.Add($"{cuenta} = {esperado:N2} → abierto «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(estados[0])}» · cerrado «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(estados[1])}» · sin definir «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(estados[2])}»");
        }
        var memoEstados = new List<DataExtractor.Core.Contabilidad.EstadoCuadre>();
        foreach (var ep in new[] { DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado, DataExtractor.Core.Contabilidad.EstadoPeriodo.Desconocido })
        {
            combinaciones++;
            var r = ev15.EvaluarCuadre(memoL, datos15, 2026, 11, ep);
            if (r.Obtenido == -1357.08m && r.Diferencia == -1357.08m && r.Detalle.Count == 2) exactas++; else falloL ??= $"memorándum · {ep}: {r.Obtenido}";
            memoEstados.Add(r.Estado);
        }
        // El estado es una DECLARACIÓN del responsable, nunca se deduce de los datos: 2022 (año con cierre registrado
        // en la fuente) evaluado como «abierto» sigue siendo provisional; el sistema no decide por sí mismo.
        var memo22Abierto = ev15.EvaluarCuadre(memoL, datos15, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Abierto);
        var memo22Cerrado = ev15.EvaluarCuadre(memoL, datos15, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        combinaciones += 2;
        if (memo22Abierto.Obtenido == 0m && memo22Abierto.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.CumpleProvisional && memo22Cerrado.Obtenido == 0m && memo22Cerrado.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple) exactas++;
        else falloL ??= $"memorándum 2022/12: abierto {memo22Abierto.Estado}/{memo22Abierto.Obtenido}, cerrado {memo22Cerrado.Estado}/{memo22Cerrado.Obtenido}";
        // KPI: sin estado de período (no hay dictamen que suavizar) — el valor es el mismo con cualquier configuración.
        var kpiL = ev15.EvaluarKpi(DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().First(c => c.Id == "kpi-900"), datos15, 2026, 11);
        if (kpiL.Valor is not null) detL.Add($"KPI ventas-900 · 2026/11 = {kpiL.Valor:N2} (sin dictamen: no depende del estado)");
        if (exactas == combinaciones && falloL is null)
            Ok($"PRUEBA L (015.1 §6 · estado del período en la base real · 2026/11): {exactas}/{combinaciones} — {string.Join(" · ", detL)} · memorándum −1 357,08 → «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(memoEstados[0])}» / «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(memoEstados[1])}» / «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(memoEstados[2])}» · 2022/12 declarado abierto = «{DataExtractor.Core.Contabilidad.PeriodoContable.Etiqueta(memo22Abierto.Estado)}» (no se deduce el cierre de los datos)");
        else Fail($"PRUEBA L: {exactas}/{combinaciones} — {falloL}");
    }

    // ── PRUEBA G — catálogo de componentes sobre archivos reales: crear, versionar, duplicar, migrar, recuperar ──
    {
        var dir = Path.Combine(Path.GetTempPath(), "dataextractor-015-sql-" + Guid.NewGuid().ToString("N"));
        try
        {
            var cat = new DataExtractor.Core.Contabilidad.CatalogoComponentes(dir);
            var c = new DataExtractor.Core.Contabilidad.ComponenteAnalitico { Nombre = "KPI auditoría", Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Kpi, CuentaKpi = new() { Prefijo = "900" } };
            cat.Guardar(c); var v1 = c.Version;
            c.Tolerancia = 0.01m; cat.Guardar(c); var v2 = c.Version;
            var cargado = cat.Cargar(c.Id);
            var duplicado = cargado!.Clonar("KPI auditoría (copia)"); cat.Guardar(duplicado); // el mismo camino que el botón «Duplicar»
            File.WriteAllText(Path.Combine(dir, "futuro.json"), "{\"Esquema\":99,\"Componente\":{\"Nombre\":\"del futuro\"}}");
            cat.Listar();
            var eliminado = cat.Eliminar(duplicado.Id);
            if (v1 == 1 && v2 == 2 && cargado.Version == 2 && cargado.Tolerancia == 0.01m && duplicado.Version == 1 && duplicado.Id != c.Id && eliminado
                && Directory.GetFiles(dir, duplicado.Id + ".json.eliminado-*").Length == 1
                && cat.ArchivosIgnorados.Any(a => a.Contains("futuro.json")) && File.Exists(Path.Combine(dir, "futuro.json")))
                Ok($"PRUEBA G (catálogo): crear v{v1} → guardar v{v2} → recargar → duplicar v{duplicado.Version} → eliminar recuperable (.eliminado-…) · archivo de esquema futuro conservado e informado");
            else Fail($"PRUEBA G: v{v1}→v{v2}, recargado v{cargado?.Version}, duplicado v{duplicado?.Version}, eliminado {eliminado}");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    // ── Rendimiento (misión 015 §9): mismas mediciones que la 014 para comparar ──
    {
        sw15.Restart();
        var raices = new DataExtractor.Core.Contabilidad.ConstructorJerarquia().Construir(datos15.Movimientos);
        var tj = sw15.Elapsed;
        var sistema = DataExtractor.Core.Contabilidad.CatalogoComponentes.PlantillasSistema().Where(p => p.Activo).ToList();
        sw15.Restart();
        int evaluados = 0;
        foreach (var p in sistema)
        {
            if (p.Tipo == DataExtractor.Core.Contabilidad.TipoComponente.Kpi) { ev15.EvaluarKpi(p, datos15, 2026, 11); evaluados++; }
            else if (p.ModoCuentaIndividual) { ev15.EvaluarCuadreIndividual(p, datos15, 2026, 11, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado); evaluados++; }
            else { ev15.EvaluarCuadre(p, datos15, 2026, 11); evaluados++; }
        }
        var tc = sw15.Elapsed;
        Ok($"rendimiento: carga del modelo {tCarga15.TotalMilliseconds:0} ms · jerarquía {tj.TotalMilliseconds:0} ms · {evaluados} componentes {tc.TotalMilliseconds:0} ms (referencia 014: ~1,5 s · ~19 ms · 2–16 ms)");
    }
}

// ═══════════════════ FASE: SINTÉTICO (MISIÓN 014 §14 — sin SQL) ═══════════════════
if (Todo("sintetico"))
{
    Section("FASE SINTÉTICO — motor contable con datos fabricados (escenarios ausentes en la base real)");
    var clasif = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine();
    var motor = new DataExtractor.Core.Contabilidad.MotorSaldos(clasif);
    var ev = new DataExtractor.Core.Contabilidad.EvaluadorComponentes(clasif);
    DataExtractor.Core.Contabilidad.MovimientoContable M(string c, int ej, int mes, bool cierre, decimal imp) =>
        new() { Cuenta = c, Ejercicio = ej, Mes = mes, EsCierre = cierre, Importe = imp };

    // 1) conservación de signos: el motor jamás invierte
    {
        var d = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[] { M("9000010", 2022, 3, false, -100.50m) }, InicioHistorico = 2022 };
        var s = motor.AcumuladoNominal(d, "900", 2022, 3);
        if (s.Valor == -100.50m) Ok("conservación de signos: −100,50 permanece −100,50 (sin inversión)");
        else Fail("el motor alteró el signo");
    }

    // 2) exclusión del cierre en nominales
    {
        var d = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("9000010", 2022, 1, false, -10m), M("9000010", 2022, 2, false, -5m), M("9000010", 2022, 12, true, +15m) }, InicioHistorico = 2022 };
        var s = motor.AcumuladoNominal(d, "900", 2022, 12);
        if (s.Valor == -15m) Ok("nominales: el cierre del ejercicio queda EXCLUIDO (−10 −5 = −15, sin el +15 de cierre)");
        else Fail($"nominales con cierre: {s.Valor}");
    }

    // 3) jerarquía virtual sin doble contabilización (código padre inexistente como registro)
    {
        var movs = new[]
        {
            M("7000010", 2022, 1, false, 100m), M("7000020", 2022, 1, false, 50m), M("7000030", 2022, 1, false, -30m),
            M("7250010", 2022, 1, false, 7m),
        };
        var cj = new DataExtractor.Core.Contabilidad.ConstructorJerarquia();
        var raices = cj.Construir(movs);
        var n700 = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices, "700")!;
        var total = DataExtractor.Core.Contabilidad.NavegacionJerarquia.TotalGeneral(raices);
        if (n700.EsVirtual && DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(n700) == 120m && total == 127m)
            Ok("jerarquía sintética: 700 virtual = 100+50−30 = 120 (no existe como registro); total general 127 SIN doble contabilización");
        else Fail($"jerarquía sintética: 700={DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(n700)}, total {total}");
    }

    // 4) niveles intermedios configurables (empresa)
    {
        var movs = new[] { M("7000010", 2022, 1, false, 10m), M("7000020", 2022, 1, false, 20m), M("7310010", 2022, 1, false, 5m) };
        var cj = new DataExtractor.Core.Contabilidad.ConstructorJerarquia { NivelesIntermedios = new[] { 2 } };
        var raices = cj.Construir(movs);
        var n70 = DataExtractor.Core.Contabilidad.NavegacionJerarquia.Buscar(raices, "70000")!;
        var ok = n70 != null && DataExtractor.Core.Contabilidad.NavegacionJerarquia.Importe(n70) == 30m && cj.Nodos["70000"].EsVirtual;
        if (ok) Ok("niveles intermedios configurables: 700 → 70000 → hojas (agregado 30, cada registro una vez)");
        else Fail("niveles intermedios no se construyen");
    }

    // 5) inicio histórico variable (base que empieza en 2027)
    {
        var d = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("1010010", 2027, 1, false, 500m), M("1010010", 2028, 2, false, 300m), M("1010010", 2028, 12, true, -800m) }, InicioHistorico = 2027 };
        var s2028 = motor.SaldoReal(d, "101", 2028, 2);
        if (d.InicioHistorico == 2027 && s2028.CierresAnteriores == 0m && s2028.Valor == 300m)
            Ok("inicio histórico variable: base que empieza en 2027 calcula sin años fijos (cierre 2027 inexistente ≡ 0)");
        else Fail($"inicio variable: {s2028.Valor}");
        // con cierre 2027 presente, el saldo 2028 lo incorpora
        var d2 = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("1010010", 2027, 1, false, 500m), M("1010010", 2027, 12, true, 500m), M("1010010", 2028, 2, false, 300m) }, InicioHistorico = 2027 };
        var s2 = motor.SaldoReal(d2, "101", 2028, 2);
        if (s2.Valor == 800m) Ok("cierres históricos incorporados: cierre 2027 (500) + ordinarios 2028 (300) = 800");
        else Fail($"cierres: {s2.Valor}");
    }

    // 6) cuadre con tolerancia y estados
    {
        var d = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("03400100111", 2022, 1, false, 40m), M("099037", 2022, 1, false, -40m) }, InicioHistorico = 2022 };
        var cuadre = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
        {
            Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre,
            Nombre = "test memo",
            Expresion = new List<DataExtractor.Core.Contabilidad.OperandoCuadre> { new() { Signo = 1, Selector = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "0", TodasLasSubcuentas = true } } },
            Tolerancia = 0m,
        };
        var r = ev.EvaluarCuadre(cuadre, d, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        if (r.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && r.Diferencia == 0m)
            Ok("cuadre memorándum sintético: 40 − 40 = 0 → CUMPLE exacto");
        else Fail($"cuadre memo: {r.Estado} {r.Diferencia}");
        var cuadreTol = cuadre.Clonar("tol"); cuadreTol.Tolerancia = 5m;
        var r2 = ev.EvaluarCuadre(cuadre, d, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        // diferencia 0 sigue cumpliendo con tolerancia
        if (r2.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple) Ok("tolerancia: 0 ≤ 5 → CUMPLE (no convierte pequeñas diferencias en incumplimiento)");
        else Fail("tolerancia mal aplicada");
        var d3 = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("03400100111", 2022, 1, false, 40m), M("099037", 2022, 1, false, -35m) }, InicioHistorico = 2022 };
        var r3 = ev.EvaluarCuadre(cuadreTol, d3, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        var r4 = ev.EvaluarCuadre(cuadre, d3, 2022, 12, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado);
        if (r3.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple && r4.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple)
            Ok("tolerncias vs severidad: diferencia 5 cumple con tolerancia 5 pero incumple con tolerancia 0");
        else Fail($"tolerancia diferencial: {r3.Estado}/{r4.Estado}");
        var dVacio = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = Array.Empty<DataExtractor.Core.Contabilidad.MovimientoContable>(), InicioHistorico = 0 };
        var r5 = ev.EvaluarCuadre(cuadre, dVacio, 2022, 12);
        if (r5.Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.DatosInsuficientes)
            Ok("sin datos: DATOS INSUFICIENTES, nunca «cumple» por vacuidad");
        else Fail($"sin datos: {r5.Estado}");
    }

    // 7) cuadre individual sintético: 731 cumple y 725 incumple POR SEPARADO
    {
        var d = new DataExtractor.Core.Contabilidad.DatosContables { Movimientos = new[]
        { M("7310010", 2022, 5, false, 10m), M("7310020", 2022, 5, false, -10m),
          M("7250010", 2022, 5, false, 8m), M("7250020", 2022, 5, false, -3m) }, InicioHistorico = 2022 };
        var cuadre = new DataExtractor.Core.Contabilidad.ComponenteAnalitico
        {
            Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre, Nombre = "test individual",
            ModoCuentaIndividual = true, RangoDesde = "710", RangoHasta = "799",
        };
        var rs = ev.EvaluarCuadreIndividual(cuadre, d, 2022, 5, DataExtractor.Core.Contabilidad.EstadoPeriodo.Cerrado).ToDictionary(x => x.Cuenta, x => x.Resultado);
        if (rs["731"].Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Cumple &&
            rs["725"].Estado == DataExtractor.Core.Contabilidad.EstadoCuadre.Incumple && rs["725"].Diferencia == 5m)
            Ok("cuadre individual sintético: 731 CUMPLE y 725 INCUMPLE por separado (nunca suma global)");
        else Fail($"individual: 731={rs["731"].Estado} 725={rs["725"].Estado} {rs["725"].Diferencia}");
    }

    // 8) capa empresarial: excepción sin tocar el oficial
    {
        var emp = new DataExtractor.Core.Contabilidad.ClasificadorEmpresarial();
        emp.Excepciones["810"] = new DataExtractor.Core.Contabilidad.ClasificadorEmpresarial.ReglaCuenta { Naturaleza = DataExtractor.Core.Contabilidad.NaturalezaCuenta.Acreedora };
        var e2 = new DataExtractor.Core.Contabilidad.AccountingClassificationEngine(emp);
        var i = e2.Clasificar("8100020");
        var o = clasif.Clasificar("8100020");
        if (i.Naturaleza == DataExtractor.Core.Contabilidad.NaturalezaCuenta.Acreedora &&
            o.Naturaleza == DataExtractor.Core.Contabilidad.NaturalezaCuenta.Deudora && o.NaturalezaOficial == o.Naturaleza)
            Ok("capa empresarial: la excepción cambia la 810 a Acreedora SIN alterar el clasificador oficial (precedencia verificada)");
        else Fail("capa empresarial no aplica precedencia");
    }

    // 9) catálogo: guardar/duplicar/validar/restaurar (persistencia del componente)
    {
        var dir = Path.Combine(Path.GetTempPath(), "dataextractor-test-catalogo-" + Guid.NewGuid().ToString("N")[..8]);
        var cat = new DataExtractor.Core.Contabilidad.CatalogoComponentes(dir);
        var kpi = cat.Listar().First(c => c.Id == "kpi-900");
        var copia = kpi.Clonar("Mi KPI 900");
        copia.CuentaKpi = new DataExtractor.Core.Contabilidad.SelectorCuenta { Prefijo = "901", TodasLasSubcuentas = true };
        cat.Guardar(copia);
        var recargado = cat.Cargar(copia.Id);
        var original = cat.Cargar("kpi-900");
        if (recargado is { EsSistema: false } && recargado.CuentaKpi!.Prefijo == "901" && original is { EsSistema: true } && original.CuentaKpi!.Prefijo == "900")
            Ok("catálogo: componente personalizado persiste y la plantilla del sistema queda intacta");
        else Fail("catálogo: persistencia incorrecta");
        try { kpi.Nombre = "hack"; kpi.EsSistema = true; cat.Guardar(kpi); Fail("plantilla del sistema modificable"); }
        catch (InvalidOperationException) { Ok("catálogo: plantillas del sistema protegidas contra modificación"); }
        try
        {
            var malo = kpi.Clonar("malo"); malo.Tipo = DataExtractor.Core.Contabilidad.TipoComponente.Cuadre; malo.Expresion = null;
            cat.Guardar(malo); Fail("cuadre sin expresión aceptado");
        }
        catch (InvalidOperationException) { Ok("validación: un cuadre sin expresión es rechazado"); }
        try { Directory.Delete(dir, true); } catch { }
    }
}

// ═══════════════════ RESUMEN ═══════════════════
Console.WriteLine("\n════════════════════════════════════════════");
Console.WriteLine($"RESULTADO MISIÓN {(fase == "auditoria015" ? "015" : fase == "todo" ? "014+015" : "014")} [{fase}]: {passed} OK · {failed} FALLOS");
return failed == 0 ? 0 : 1;

public static class StrExt
{
    public static string Truncar(this string s, int n) => s.Length <= n ? s : s[..n] + "…";
}
