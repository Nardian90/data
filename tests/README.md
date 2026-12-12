# Pruebas automatizadas (`tests/`)

Suite de integración de la capa Core de DataExtractor (`tests/DataExtractor.Tests`): **52 comprobaciones en 13 bloques (T1–T13)** contra la base de análisis restaurada, usando el mismo `ValesRepository`, `SqlQueries` y `Exporters` que la aplicación WPF. Metodología y alcance: [../docs/VALIDACION_SQL.md](../docs/VALIDACION_SQL.md).

## 1. Configurar la cadena de conexión (obligatorio)

La cadena de conexión **nunca se versiona**. Defina la variable de entorno `DATAEXTRACTOR_TEST_CS`:

```bash
# Windows (PowerShell)
$env:DATAEXTRACTOR_TEST_CS = "Server=.\SQLEXPRESS;Database=PacoCabrera_ANALISIS;Integrated Security=true;Encrypt=true;TrustServerCertificate=true"

# Linux/macOS (bash)
export DATAEXTRACTOR_TEST_CS="Server=127.0.0.1,1433;Database=PacoCabrera_ANALISIS;User Id=<usuario>;Password=<contraseña>;Encrypt=true;TrustServerCertificate=true"
```

Sin la variable, la suite aborta inmediatamente con instrucciones (código de salida 2) y no toca la base.

## 2. Oráculo local (opcional, comprobaciones exactas)

Las comprobaciones exactas (T3, T5, T6, T10) comparan contra valores de referencia de **su** base:

```bash
cp tests/DataExtractor.Tests/oracle.example.json tests/DataExtractor.Tests/oracle.local.json
# edite oracle.local.json con los valores de referencia de su base
```

- Los campos rellenos activan la comparación exacta; los `null`, la estructural.
- `oracle.local.json` está **excluido por `.gitignore`**: contiene cifras reales del negocio (precaución nº 3 de [../docs/SEGURIDAD.md](../docs/SEGURIDAD.md)).

## 3. Ejecutar

```bash
dotnet run --project tests/DataExtractor.Tests -c Release
```

Resultado: `RESULTADO: N OK · M FALLOS` y código de salida 0 (todo OK) o 1 (algún fallo).

## 4. Qué cubre cada bloque

T1 conexión/motor · T2 esquema (19 tablas) · T3 rango histórico · T4 catálogos · T5 MODO A completo · T6 último día incluido · T7 paginación · T8 filtros (dinámicos) · T9 regla de signos · T10 MODO B y comparación · T11 exportaciones CSV/XLSX en flujo · T12 cancelación · T13 la base no se modifica.

## 5. Limitaciones conocidas

- Requiere la base `PacoCabrera_ANALISIS` restaurada y accesible ([../docs/RESTAURACION_BASE.md](../docs/RESTAURACION_BASE.md)); sin base de datos, la suite no puede ejecutarse (no se simulan resultados).
- La suite prueba la **capa de datos y la lógica**; la interfaz gráfica se valida aparte, abriendo la aplicación en Windows.
- Los archivos temporales de exportación (`test_export.*`) se generan en la carpeta `bin/` (ignorada por Git) y se eliminan al terminar.
