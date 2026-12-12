# Configuración de conexión

## 1. Conceptos

DataExtractor se conecta a SQL Server **directamente con Microsoft.Data.SqlClient** (protocolo TDS). No usa ODBC ni OLE DB: no hay que instalar controladores.

- **Perfil de conexión** = servidor + base + tipo de autenticación (+ opciones). Se guardan en `%LOCALAPPDATA%\DataExtractor\connections.json` y puede haber varios (uno por empresa/instancia).
- **Contraseñas**: se cifran con **DPAPI de Windows** (ámbito «usuario actual»). Nunca se guardan en texto plano y no son portables a otro usuario/PC (deberá re-escribirlas).
- **Cifrado en tránsito**: la cadena de conexión usa `Encrypt=true` por defecto.

## 2. Conexión inicial predeterminada

| Campo | Valor |
|---|---|
| Servidor | `.\SQLEXPRESS` |
| Base de datos | `PacoCabrera_ANALISIS` |
| Autenticación | Windows (integrada) |
| TrustServerCertificate | desactivado |

Si su instancia se llama distinto (p. ej. instancia por defecto → `.` o `localhost`; servidor de red → `SRVST` o `192.168.26.200\INSTANCIA`), edítelo antes de Probar.

## 3. Pasos en la aplicación

1. Abra el módulo **Conexiones** (panel lateral).
2. Complete/ajuste los campos. Para autenticación SQL marque *Autenticación de SQL Server* y escriba usuario/contraseña.
3. **Probar conexión**: muestra la versión del motor, la base, el usuario conectado y el collation en el módulo Inicio. Si falla, el mensaje indica la causa probable (servidor no encontrado, servicio detenido, autenticación, base inexistente…).
4. **Guardar perfil** (opcional, recomendado): cifra la contraseña con DPAPI.
5. El indicador de la barra lateral pasa a **Conectado** con `base · usuario`.

## 4. Usuario de solo lectura (recomendado)

Las consultas de DataExtractor son SELECT fijos, pero el principio de mínimo privilegio manda: cree un usuario SQL con **solo SELECT** y úselo en el perfil:

```sql
-- En la instancia (con SSMS o sqlcmd, como admin):
CREATE LOGIN dataextractor_ro WITH PASSWORD = 'CambieEstaClave_2026!';
USE PacoCabrera_ANALISIS;
CREATE USER dataextractor_ro FOR LOGIN dataextractor_ro;
-- Solo las tablas que la app consulta:
GRANT SELECT ON dbo.inv_documento         TO dataextractor_ro;
GRANT SELECT ON dbo.inv_movimiento        TO dataextractor_ro;
GRANT SELECT ON dbo.inv_concepto          TO dataextractor_ro;
GRANT SELECT ON dbo.inv_regdocum          TO dataextractor_ro;
GRANT SELECT ON dbo.inv_documentoestado   TO dataextractor_ro;
GRANT SELECT ON dbo.inv_documentoalm      TO dataextractor_ro;
GRANT SELECT ON dbo.gen_almacen           TO dataextractor_ro;
GRANT SELECT ON dbo.gen_producto          TO dataextractor_ro;
GRANT SELECT ON dbo.gen_medida            TO dataextractor_ro;
GRANT SELECT ON dbo.gen_usuario           TO dataextractor_ro;
GRANT SELECT ON dbo.inv_documentogasto    TO dataextractor_ro;
GRANT SELECT ON dbo.cos_centro            TO dataextractor_ro;
GRANT SELECT ON dbo.inv_movimientomlc     TO dataextractor_ro;
GRANT SELECT ON dbo.inv_documentocta      TO dataextractor_ro;
GRANT SELECT ON dbo.inv_movimientogasto   TO dataextractor_ro;
GRANT SELECT ON dbo.cos_subelementogasto  TO dataextractor_ro;
GRANT SELECT ON dbo.cos_partida           TO dataextractor_ro;
GRANT SELECT ON dbo.inv_existencia        TO dataextractor_ro;
GRANT SELECT ON dbo.inv_existenciaalm     TO dataextractor_ro;
-- MODO B (solo si quiere comparar con la vista original de la empresa):
GRANT SELECT ON dbo.AInvGastoCCostoAlmacen TO dataextractor_ro;
```

Con este usuario la app funciona al 100 % (MODO A, catálogos, diagnóstico; MODO B requiere la última línea). La contraseña del ejemplo es un marcador: **cámbiela** por una propia y guárdela con el resto de credenciales del entorno, nunca en el repositorio.

> `ApplicationIntent=ReadOnly` no se usa porque solo aplica a réplicas de Availability Groups y **no** limita permisos: la restricción real está en los GRANT SELECT.

## 5. Certificados y conexión remota

- **Instancia local (predeterminado):** funciona sin ajustes.
- **Instancia remota con certificado autofirmado** (habitual en SQL Server Express sin configurar TLS): active *«Confiar en certificado del servidor»* **solo si** la conexión es dentro de su red de confianza. La opción queda registrada en el perfil. Para producción correcta, instale un certificado válido en SQL Server y desactive la casilla.
- **Firewall remoto:** habilite el puerto TCP 1433 (o el que use la instancia) hacia el servidor SQL.
- `SQL Browser` (puerto UDP 1434) solo es necesario para instancias con nombre en remoto.

## 6. Errores típicos y su lectura

| Mensaje | Significado | Solución |
|---|---|---|
| «No se encontró el servidor SQL o no está accesible» | Nombre de instancia incorrecto o servicio parado | Corrija el nombre (pruebe `.`), inicie el servicio |
| «Conexión rechazada» | Servicio SQL Server detenido | `Start-Service MSSQL$SQLEXPRESS` (admin) |
| «Error de autenticación» | Login/contraseña SQL mal | Revise credenciales o use Windows |
| «No se puede abrir la base» | La base no existe/restaurada con otro nombre | Ejecute la restauración (RESTAURACION_BASE.md) |
| Timeout al conectar | Firewall/puerto | Abra 1433 o revise red |
| «El certificado no es de confianza» | TLS con certificado autofirmado | Active TrustServerCertificate (red local) o instale certificado válido |
