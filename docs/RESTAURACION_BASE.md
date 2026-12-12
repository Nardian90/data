# Restauración de la base de análisis

Procedimiento para restaurar el respaldo de la empresa como `PacoCabrera_ANALISIS`, la base que DataExtractor consulta.

## 1. Qué se va a restaurar

| Elemento | Valor (comprobado en la restauración original) |
|---|---|
| Respaldo | `PacoCabrera_backup_2026_12_07_220009_8034473.bak` (~981 MB) — **no se incluye en este repositorio** |
| SHA-256 del .bak | `ceb5bd64f2ad269842d5663446327bd236d0c1e4d81c84f01da844dcb45558ff` |
| Motor generador | SQL Server 2019 (15.0.4430) |
| Restaurable en | SQL Server 2019 o 2022 (Express o superior) — nunca en 2017 o anterior |
| Archivos lógicos | `METUNAS` (datos) y `METUNAS_log` (log) — **detecte los reales con FILELISTONLY; no los asuma** |
| Base destino | `PacoCabrera_ANALISIS` (~1 GB; deje 3 GB libres) |
| Resultado esperado | **ONLINE · 1429 tablas · 187 vistas** · collation `SQL_Latin1_General_Pref_CP850_CI_AS` |

> El respaldo se descarga y conserva **fuera del repositorio** (precaución nº 3 y nº 5 del proyecto). Verifique siempre su SHA-256 tras descargarlo.

## 2. Procedimiento manual (SSMS o sqlcmd), verificado paso a paso

```sql
-- 1) Verificar integridad del respaldo
RESTORE VERIFYONLY FROM DISK = N'C:\Ruta\PacoCabrera_backup_2026_12_07_220009_8034473.bak';

-- 2) Leer metadatos (anote LogicalName de los archivos D y L)
RESTORE HEADERONLY FROM DISK = N'C:\Ruta\....bak';
RESTORE FILELISTONLY FROM DISK = N'C:\Ruta\....bak';

-- 3) Comprobar que NO existe ya (si devuelve 1, decida antes de continuar; nunca sobrescriba)
SELECT COUNT(*) FROM sys.databases WHERE name = 'PacoCabrera_ANALISIS';

-- 4) Restaurar (sustituya los MOVE por los LogicalName reales del paso 2)
RESTORE DATABASE [PacoCabrera_ANALISIS]
FROM DISK = N'C:\Ruta\PacoCabrera_backup_2026_12_07_220009_8034473.bak'
WITH MOVE N'METUNAS'      TO N'C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\DATA\PacoCabrera_ANALISIS.mdf',
     MOVE N'METUNAS_log'  TO N'C:\Program Files\Microsoft SQL Server\MSSQL16.SQLEXPRESS\MSSQL\DATA\PacoCabrera_ANALISIS_log.ldf',
     RECOVERY, STATS = 10;

-- 5) Verificar
SELECT name, state_desc FROM sys.databases WHERE name='PacoCabrera_ANALISIS';   -- ONLINE
USE PacoCabrera_ANALISIS; SELECT COUNT(*) FROM sys.tables;                       -- 1429
```

Notas de permisos: SQL Server abre el `.bak` con la **cuenta del servicio**, no con la suya. Si obtiene «Operating system error 5 (Acceso denegado)», mueva el archivo a la carpeta de datos/backup de la instancia o conceda lectura a `NT SERVICE\MSSQL$SQLEXPRESS`.

## 3. Después de restaurar

1. Abra DataExtractor → Conexiones → servidor `.\SQLEXPRESS` (o su instancia), base `PacoCabrera_ANALISIS`, Windows → *Probar*.
2. Diagnóstico → **Verificar esquema** (debe dar 19/19 tablas del modelo Versat) y **Consultar rango** (mostrará el rango histórico real de la base).
3. Vales de salida → *Consultar*: los indicadores deben mostrar líneas, vales y recursos mayores que cero.
4. Opcional: ejecute la suite de pruebas completa — ver [VALIDACION_SQL.md](VALIDACION_SQL.md) y [../tests/README.md](../tests/README.md).

> **Importante:** el respaldo original no se modifica en ningún paso; la restauración crea archivos nuevos (`PacoCabrera_ANALISIS.mdf/.ldf`) dejando el `.bak` intacto.

## 4. Errores frecuentes

| Error | Causa | Solución |
|---|---|---|
| `Operating system error 5 (Acceso denegado)` | El servicio SQL no puede leer el .bak | Muévalo a la carpeta `...\MSSQL\DATA\Backup` de la instancia, o conceda lectura a `NT SERVICE\MSSQL$SQLEXPRESS` |
| `The backup set holds a backup of a database other than the existing` | Intento de sobrescribir | No use REPLACE: la base ya existe; decida qué hacer |
| `Directory lookup failed` | Carpeta destino inexistente | Use la ruta de datos devuelta por `SERVERPROPERTY('InstanceDefaultDataPath')` |
| Restauración muy lenta | Disco lento / antivirus escaneando el .bak | Espere (normal: 1–5 min en Express); excluya la carpeta de datos del antivirus |
| `Media family ... incorrectly formed` | .bak corrupto o truncado | Verifique el SHA-256; vuelva a descargar el respaldo y extraer |
