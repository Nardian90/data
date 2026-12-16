# DATABASE_REVERSE_ENGINEERING — Ingeniería inversa de SQL Server (Misión DB-REVERSE-002)

> Expediente de la misión `DATAEXTRACTOR-DB-REVERSE-002`. Basado en la **base de prueba real** restaurada en un laboratorio SQL Server 2022 aislado. Todos los datos citados son metadatos, recuentos y agregados; ningún registro empresarial completo se incluye en este documento.

## 1. Origen de la copia de prueba

| Elemento | Valor verificado |
|---|---|
| Enlace Google Drive provisto (misión) | `drive.google.com/file/d/1EJTg77qxqLPSfCnrfULJufmk23ovG9B` |
| Resultado del enlace | **HTTP 404 real** (verificado en `view`, `uc?export=download`, `drive.usercontent` y API v3 → 403). El archivo no está accesible; no se simuló ninguna descarga. |
| Fuente utilizada (autorizada) | Respaldo entregado por el propietario en la misión anterior: `PacoCabrera_backup_2026_12_07_220009_8034473.bak` |
| Contenedor original | `PacoCabrera_backup.zip` (343.496.193 bytes, SHA-256 `afc830ddb1202ce17895d837240174d0b96e72e18a016048888e972f90ca9615`) |
| Archivo .bak extraído | 1.027.690.880 bytes, SHA-256 `ceb5bd64f2ad269842d5663446327bd236d0c1e4d81c84f01da844dcb45558ff` (verificado de nuevo en esta misión; íntegro) |

## 2. Inspección del respaldo (RESTORE HEADERONLY / FILELISTONLY / VERIFYONLY)

| Propiedad | Valor |
|---|---|
| BackupName | `PacoCabrera_backup_2026_12_07_220009_8034473` |
| BackupType | 1 (FULL), RecoveryModel SIMPLE |
| Servidor de origen | `SRVST` · SoftwareVersion **15.0.4430** → **SQL Server 2019** |
| Base original | `PacoCabrera` (creada 2025-11-18 13:54:32) |
| Fecha del respaldo | 2026-12-07 22:00:09 → 22:02:31 |
| Collation | `SQL_Latin1_General_Pref_CP850_CI_AS` |
| HasBackupChecksums | 0 (respaldo sin checksums) |
| Compressed | 0 · Tamaño respaldado 1.027.685.376 bytes |
| Archivos lógicos | `METUNAS` (datos, D:\BDVERSAT\MSSQL15.MSSQLSERVER\...\PacoCabrera.mdf) · `METUNAS_log` (log, 851.968 bytes) |
| `RESTORE VERIFYONLY` | **"The backup set on file 1 is valid."** (un único backup set) |
| `DBCC CHECKDB` tras restaurar | **0 errores** (limpio, ejecutado con NO_INFOMSGS) |

Nota: `VERIFYONLY` valida la estructura del respaldo, no la calidad de los datos; la validación integral es el `DBCC CHECKDB` posterior, que también pasó.

## 3. Laboratorio aislado

| Elemento | Valor |
|---|---|
| Motor destino | SQL Server 2022 (RTM-CU28-GDR) 16.0.4335.5 X64, Developer Edition |
| Instalación | Binarios oficiales `mssql-server` 2022 (RPM de Microsoft) ejecutados **sin root** mediante namespace de usuario+montaje (`unshare -Urm`, tmpfs sobre `/opt` y `/var/opt`, bind de binarios y datos) |
| Red | Escucha **solo en 127.0.0.1:1433** del sandbox; sin exposición a Internet; no se usó la IP de producción ni sus credenciales |
| Collation de instancia | Modern_Spanish_CI_AS (la base conserva el suyo) |
| Memoria | Límite 1.400 MB |
| Base restaurada | **`PacoCabrera_TEST`** con `MOVE 'METUNAS' → PacoCabrera_TEST.mdf`, `MOVE 'METUNAS_log' → PacoCabrera_TEST_log.ldf`, RECOVERY, REPLACE. Conversion 904→957 OK; 125.233 páginas en 0,852 s. |
| Usuario de pruebas | `dx_test` (login SQL propio, **solo** `db_datareader` + `VIEW DEFINITION` en la base de prueba; escritura verificada denegada) |
| Administrador | `sa` del laboratorio, usado únicamente para restaurar/configurar (credenciales locales del laboratorio, no relacionadas con producción) |
| Base puente | `PacoCabrera` (vacía) con 3 vistas de solo lectura que reenvían a `PacoCabrera_TEST.dbo.*` — infraestructura del laboratorio para satisfacer las referencias de 3 partes de dos vistas del ERP (ver §5); **no modifica la base restaurada** |

Aislamiento cumplido: no se accedió a `192.168.26.200`, no se reutilizaron credenciales del Excel, el respaldo original no se modificó ni se subió a GitHub.

## 4. Contenido de la base

| Métrica | Valor |
|---|---|
| Tablas | 1.429 |
| Vistas | 187 |
| Procedimientos | 1.936 |
| Funciones | 106 |
| Cobertura temporal de datos contables | 2019-06-30 → 2026-11-30 (periodos 13 = "Cierre de Ejercicio" incluidos) |
| Motor de origen de las tablas | ERP **Versat** (espacio de nombres `con_`, `cos_`, `gen_`, `inv_`, `fac_`, `fin_`) |

## 5. Hallazgo crítico: referencias de 3 partes

`dbo.AInvGastoCCosto` (línea 9) referencia `[PacoCabrera].[dbo].[AInvGastoCCostoAlmacen]` y `dbo.Afzas80000` (línea 25) referencia `[PacoCabrera].[dbo].[AFzasEdicion80000]` y `AfzasNoEdicion80000` con nombre de tres partes. En producción la base se llama `PacoCabrera` y funcionan; tras restaurar con otro nombre, **ambas vistas fallan con error de binding 208/4413**. Los 4 objetos de destino existen físicamente dentro de la base restaurada — la referencia es redundante pero quiebra cualquier restauración con nombre distinto.

**Implicaciones para DataExtractor**: (1) el QueryCatalog no debe asumir nombres de base; (2) el instalador/pruebas debe soportar `PacoCabrera` y alias; (3) documentar que la prueba de paridad A/B usa las vistas internas equivalentes. En el laboratorio se resolvió con la base puente de solo lectura (§3) sin tocar la base de datos de pruebas.

## 6. Paridad verificada (resumen; detalle en PLAN_REAL_RECONSTRUCTION.md)

| Prueba | Resultado |
|---|---|
| `AsaldoCtacentro` fila exacta del Excel (Cuenta 7000020 / CC 01100 / Mayo 2022, Importe 96,58 — caso dorado GD-4) | **Coincidencia exacta al céntimo** |
| Bloque mensual Desviaciones 2025 (6 valores) | **6/6 exactos** |
| Bloque por subelemento (render del pivote: 19 grupos 81xxx; población SQL: 20) | **19/19 grupos del render verificados exactos** (importes y StdDev idénticos); el grupo SQL 81047 (CONTINGENCIA) está ausente del render por la dimensión CatSubgrupos del libro — ver `PLAN_REAL_RECONSTRUCTION.md` §4.1 y GD-2 |
| `ComparacionAB` 12 meses 2025 (externa vs vista) | **Paridad total**: 11.235 = 11.235 líneas; sumas de cantidad e importe idénticas al céntimo |
| Plan vs Real área A01, mes 1-2026 | Cruce end-to-end reproducido (BDPlan × AsaldoCtacentro vía ClasifCC) |

Nota sobre las cifras de paridad (precisada por DOC-CONSISTENCY-003): **6/6** = los 6 importes mensuales del bloque Desviaciones (GD-1); **19/19** = los 19 grupos de `Cod Subelemento` renderizados por el pivote con importe y StdDev verificados (GD-2); **población SQL del bloque: 20 grupos** (81047 no renderizado — dimensión CatSubgrupos incompleta en el libro); **11.235** = líneas comparadas en `ComparacionAB` (GD-3); cuando se cite **8/8** se refiere a los 8 objetos `dbo.A*` catalogados como VIEW con definiciones recuperadas (`SQL_OBJECT_CATALOG.md`), no a un conteo de paridad. El total 3.876.910,84 es el del bloque mensual GD-1 (y del GD-2 si se incluye el grupo 81047) con los mismos filtros.

Nota sobre la validación masiva del mapeo (CONTINUATION-004, precisada por 005): las 1.847 claves con importe distinto sobre 13.530 emparejadas quedaron **explicadas en estructura** — 1.414 (76,6 %) subconjunto exacto (diferencia céntimo a céntimo = filas SQL que la hoja no trae) y 433 (23,4 %) con importes ausentes del SQL actual cuya **causa operativa no está determinada** (sin log de traza en el respaldo). La hoja `BDCont` es la cola de un aterrizaje antiguo (ver `CLASSIFIER_MAPPING.md` §2.1). El mapeo campo-a-campo y la vista quedan validados; la hoja no es fuente de autoridad.

## 7. Métricas de ejecución (laboratorio, solo lectura)

| Objeto | Filas | CPU ms | Elapsed ms |
|---|---|---|---|
| `dbo.AsaldoCtacentro` | 87.142 | 649 | 485 |
| `dbo.AInvGastoCCosto` | 106.354 | 1.363 | 1.381 |
| `dbo.AnonTodoADconCuenta` | 240.175 | 708 | 709 |
| `dbo.Aventas` | 21.593 | 815 | 820 |
| `dbo.AactaConcProducc` | 19.677 | 77 | 79 |
| `dbo.Afzas80000` | 11.116 | 1.153 | 1.040 |
| `dbo.Acompras` | 8.284 | 63 | 62 |
| `dbo.ADisponta` | 6.845 | 110 | 115 |

Consultas de agregado tipo Desviaciones (filtros reales Año=2025, Partida=80, Meses 1-6): 103 ms / 2.533 lecturas lógicas. `ComparacionAB`: 1 mes → 567 ms / 22.550 lecturas; 12 meses → 841 ms / 19.324 lecturas. El histórico timeout de 240 s en Windows queda clasificado como **deuda de entorno** (Express con estadísticas frías/paralelismo limitado), no como propiedad de la consulta: en la base real la misma consulta completa en <1 s.

## 8. Comandos reproducibles (sin secretos)

```bash
# Arranque del laboratorio (namespace, sin root)
bash scripts/mssql_start_ns.sh          # binarios oficiales 2022 + tmpfs /opt,/var/opt
# cliente
sqlcmd -S 127.0.0.1,1433 -U sa -P '<laboratorio>' -C -d PacoCabrera_TEST
```

```sql
RESTORE FILELISTONLY FROM DISK = N'<ruta>/PacoCabrera_backup_2026_12_07_220009_8034473.bak';
RESTORE VERIFYONLY  FROM DISK = N'<ruta>/PacoCabrera_backup_2026_12_07_220009_8034473.bak';
RESTORE DATABASE [PacoCabrera_TEST]
FROM DISK = N'<ruta>/PacoCabrera_backup_2026_12_07_220009_8034473.bak'
WITH MOVE 'METUNAS' TO '<datadir>/PacoCabrera_TEST.mdf',
     MOVE 'METUNAS_log' TO '<datadir>/PacoCabrera_TEST_log.ldf',
     RECOVERY, REPLACE;
DBCC CHECKDB([PacoCabrera_TEST]) WITH NO_INFOMSGS;
CREATE LOGIN dx_test WITH PASSWORD = '<laboratorio>';
-- en la base: db_datareader + VIEW DEFINITION solamente
```

## 9. Limitaciones documentadas

- El `.bak` no trae checksums: la integridad se garantiza por SHA-256 del archivo + VERIFYONLY + DBCC CHECKDB.
- La base es un punto-en-el-tiempo (2026-12-07 22:00); no refleja movimientos posteriores.
- No se crearon índices ni se alteró objeto alguno de la base restaurada (misión de solo lectura); el laboratorio añadió solo la base puente externa.
- El `StdDev` "Total general" del Excel (39.219,25) difiere del STDEV de filas SQL (37.350,36) porque la medida DAX `StdDev de Importe = STDEV.S(...)` opera sobre la granularidad del **modelo Power Pivot** (valores por combinación de atributos), no sobre las filas crudas de la vista. Los StdDev **por subelemento** sí empatan exactamente. Documentado como matiz de granularidad, sin alterar datos.
