# TEST_DATABASE_RUNBOOK — Guía reproducible del laboratorio de base de pruebas

> Cómo levantar, restaurar, verificar y operar el laboratorio SQL Server aislado de DataExtractor. **Sin secretos reales**: las contraseñas aquí son credenciales de laboratorio, locales al entorno de pruebas, sin relación con producción.

## 1. Requisitos del entorno de ejecución del agente

- Linux x64 con ~3 GB libres (motor limitado a 1.400 MB RAM).
- `unshare` con namespaces de usuario activos (`/proc/sys/user/max_user_namespaces > 0`).
- Binarios oficiales: `mssql-server` 2022 (RPM Microsoft), `mssql-tools18`, `msodbcsql18`; librerías `libssl1.1`, `libldap-2.4-2`, `libsss-nss-idmap0` (paquetes Debian 11 oficiales).
- El `.bak` de la base de prueba entregado por el propietario (NO se sube a GitHub; el enlace Drive de la misión DB-REVERSE-002 devolvía 404 en el momento de ejecución — se usó el respaldo de la misión anterior, verificado por SHA-256).

## 2. Instalación del motor (una vez)

```bash
# extraer binarios del RPM oficial (equivale a rpm2cpio | cpio)
python3 scripts/extract_rpm.py mssql-server-2022.rpm <dest>/opt
python3 scripts/extract_rpm.py msodbcsql18.rpm   <dest>/odbc
python3 scripts/extract_rpm.py mssql-tools18.rpm <dest>/tools18
# librerías de los .deb de Debian 11 a <dest>/libs (dpkg-deb -x)
# registrar el driver ODBC en ~/.odbcinst.ini apuntando a la ruta real de libmsodbcsql
```

## 3. Arranque del servidor aislado (sin root)

```bash
bash scripts/mssql_start_ns.sh
# mecanismo: unshare -Urm → tmpfs sobre /opt y /var/opt
#            bind <lab>/opt/mssql → /opt/mssql ; <lab>/var_opt_mssql → /var/opt/mssql
# env: ACCEPT_EULA=Y MSSQL_PID=Developer MSSQL_MEMORY_LIMIT_MB=1400
#      MSSQL_COLLATION=Modern_Spanish_CI_AS MSSQL_TCP_PORT=1433
# escucha SOLO en 127.0.0.1:1433 del sandbox
# espera "Recovery is complete" en engine.log
```

Verificación: `sqlcmd -S 127.0.0.1,1433 -U sa -P '<lab>' -C -Q "SELECT @@VERSION"` → SQL Server 2022 (RTM-CU28-GDR) 16.0.4335.5.

## 4. Restauración y verificación de integridad

```sql
RESTORE HEADERONLY FROM DISK = N'<bak>';   -- origen: SQL 2019 (15.0.4430), base PacoCabrera, FULL, SIMPLE
RESTORE FILELISTONLY FROM DISK = N'<bak>'; -- lógicos: METUNAS / METUNAS_log
RESTORE VERIFYONLY  FROM DISK = N'<bak>';  -- "The backup set on file 1 is valid."
RESTORE DATABASE [PacoCabrera_TEST]
FROM DISK = N'<bak>'
WITH MOVE 'METUNAS'      TO '<datadir>/PacoCabrera_TEST.mdf',
     MOVE 'METUNAS_log'  TO '<datadir>/PacoCabrera_TEST_log.ldf',
     RECOVERY, REPLACE;                     -- 904→957, ~125k páginas
DBCC CHECKDB([PacoCabrera_TEST]) WITH NO_INFOMSGS;  -- 0 errores
```

## 5. Base puente para las referencias de 3 partes (solo laboratorio)

Dos vistas del ERP (`AInvGastoCCosto`, `Afzas80000`) referencian `[PacoCabrera].[dbo].…` por nombre. Para operarlas sin renombrar la base restaurada:

```sql
CREATE DATABASE [PacoCabrera];  -- puente vacío, solo lectura de reenvío
USE PacoCabrera;
CREATE VIEW dbo.AInvGastoCCostoAlmacen AS SELECT * FROM PacoCabrera_TEST.dbo.AInvGastoCCostoAlmacen;
CREATE VIEW dbo.AFzasEdicion80000    AS SELECT * FROM PacoCabrera_TEST.dbo.AFzasEdicion80000;
CREATE VIEW dbo.AfzasNoEdicion80000  AS SELECT * FROM PacoCabrera_TEST.dbo.AfzasNoEdicion80000;
```

## 6. Usuario de pruebas de aplicación (mínimo privilegio)

```sql
CREATE LOGIN dx_test WITH PASSWORD = '<lab, complejidad requerida>';
USE PacoCabrera_TEST;
CREATE USER dx_test FOR LOGIN dx_test;
ALTER ROLE db_datareader ADD MEMBER dx_test;   -- solo lectura
GRANT VIEW DEFINITION TO dx_test;               -- para el catálogo de objetos
-- verificación: SELECT OK; CREATE TABLE → Msg 262 denegado ✅
```

Cadena de conexión de pruebas (Modalidad B del perfil remoto):
`Server=127.0.0.1,1433;Database=PacoCabrera_TEST;User Id=dx_test;Password=<lab>;Encrypt=True;TrustServerCertificate=True;Connect Timeout=15`
(`TrustServerCertificate=True` es aceptable **solo** en el laboratorio con certificado autofirmado; en el perfil remoto real debe configurarse explícitamente y no aceptarse en silencio).

## 7. Reglas del laboratorio

1. **Solo lectura** sobre `PacoCabrera_TEST`: nada de UPDATE/DELETE/INSERT/DDL sobre objetos del ERP; no se crean índices. (Excepción documentada: la base puente §5, que no toca la base de datos de pruebas).
2. El respaldo original queda intacto; los MDF/LDF del laboratorio viven fuera de GitHub.
3. Nunca credenciales de producción; nunca conectarse a la IP del servidor empresarial; el 1433 del laboratorio no se expone fuera del sandbox.
4. Los informes de este laboratorio citan metadatos, recuentos y agregados — jamás registros empresariales completos ni nombres de personas.
5. El usuario `sa` del laboratorio se usa solo para restaurar/configurar; la app prueba con `dx_test`.

## 8. Casos dorados de regresión (anonimizados, generados en esta misión)

Ejecutar contra `PacoCabrera_TEST` y comparar con los valores fijados:

```sql
-- GD-1: bloque mensual Desviaciones (Año=2025, Partida='80', Mes.=1..6, CUP)
SELECT [Mes.], SUM(Importe) FROM dbo.AsaldoCtacentro
WHERE Año='2025' AND [Mes.] IN (1,2,3,4,5,6) AND Partida='80' AND Moneda='CUP'
GROUP BY [Mes.] ORDER BY [Mes.];
-- esperado: 189712.10 / 269819.74 / 881048.27 / 452005.07 / 1138729.50 / 945596.16 ; total 3876910.84

-- GD-2: bloque por subelemento 81xxx (mismos filtros)
SELECT [Cod Subelemento], SUM(Importe) FROM dbo.AsaldoCtacentro
WHERE Año='2025' AND [Mes.] IN (1,2,3,4,5,6) AND Partida='80' AND Moneda='CUP'
GROUP BY [Cod Subelemento] ORDER BY 1;
-- esperado: 20 grupos; p.ej. 81001→78831.11, 81049→1327369.40; total 3876910.84

-- GD-3: comparación A/B equivalencia vista (2025 completo)
-- LineasExterna=LineasVista=11235; SumImpExt=SumImpVis=96787512.92; SumCantExt=SumCantVis=486309.9438

-- GD-4: fila puntual (mapeo Columna1-18)
SELECT COUNT(*) FROM dbo.AsaldoCtacentro
WHERE Cuenta='7000020' AND [C Costo]='01100' AND Mes='Mayo' AND Año='2022' AND Importe=96.58;
-- esperado: 1
```

Si algún caso dorado falla tras un cambio de código, el cambio altera la paridad y debe revertirse o justificarse con nueva evidencia.

## 9. Teardown

```bash
# parada limpia del motor (sin pérdida: recovery se completa en el siguiente arranque)
sqlcmd -S 127.0.0.1,1433 -U sa -P '<lab>' -C -Q "SHUTDOWN;"
# opcional: liberar espacio removiendo <lab>/var_opt_mssql/data/PacoCabrera_TEST.* (solo si ya no se prueba)
```

## 10. Datos verificados del respaldo (para auditar futuras copias)

| Campo | Valor |
|---|---|
| SHA-256 (.bak) | `ceb5bd64f2ad269842d5663446327bd236d0c1e4d81c84f01da844dcb45558ff` |
| Tamaño | 1.027.690.880 bytes |
| Fecha respaldo | 2026-12-07 22:00:09 |
| Motor origen | SQL Server 2019 (15.0.4430), servidor `SRVST` |
| Collation base | SQL_Latin1_General_Pref_CP850_CI_AS |
