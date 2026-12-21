# Checklist de validación física en Windows 10 Enterprise

**Misión MANUAL-CI-OPTIMIZATION-001 — FASE E.**

Este checklist se ejecuta **en el PC del propietario (Windows 10 Enterprise)**.
El entorno Linux de desarrollo NO puede sustituir estas comprobaciones: sin
Windows real no hay DPAPI, ni msnodesqlv8 cargando su binario nativo, ni
escalado de pantalla real, ni red de la empresa. **Ningún resultado de red
debe inventarse ni simularse**: si no hay acceso a la red privada, la
comprobación queda PENDIENTE.

## Precondiciones

- Windows 10 Enterprise x64, con el escalado de pantalla real del propietario.
- Instalador generado bajo demanda (`mode=windows_installer`, ver §CI) o
  portable `DataExtractor-Portable-1.0.0.exe`.
- Cuenta de SQL Server de **solo lectura** para la aplicación.
- Para autenticación Windows integrada: **Microsoft ODBC Driver 18 for SQL
  Server** instalado (la app lo detecta y muestra instrucciones si falta).
- **Sin credenciales en el proyecto**: usuario/contraseña se introducen en el
  formulario de la app; la contraseña viaja cifrada con DPAPI (safeStorage) y
  jamás aparece en logs, reportes, commits ni ficheros compartidos.

## Comprobaciones (14)

| # | Comprobación | Cómo verificar | Criterio PASS |
|---|---|---|---|
| 1 | Inicio de la aplicación | Lanzar el .exe instalado/portable | Ventana visible, sin crash, tema correcto |
| 2 | Apertura y cierre de ventanas | Abrir, maximizar, restaurar, cerrar | Sin cuelgues; reapertura limpia |
| 3 | Carga del renderer y preload | Navegar por todas las vistas (Inicio, Catálogo, Consultas, Conexiones) | `window.dx` operativo: catálogo, consultas y perfiles responden |
| 4 | Navegación entre vistas | Menú lateral completo | Transición fluida, sin estados rotos al ir/volver |
| 5 | Configuración de conexiones | Formulario Conexiones: crear perfil con servidor/puerto/base/auth/Encrypt/Trust/timeout | Todos los campos configurables y editables |
| 6 | Guardado y recuperación de perfiles | Guardar, cerrar la app, reabrir | El perfil persiste; la contraseña NO se muestra (solo «guardada»); fail-closed con error claro si DPAPI falla |
| 7 | Autenticación SQL Server | Perfil auth=SQL contra el servidor de pruebas | Identidad SQL (SUSER_SNAME) correcta en «Probar conexión» |
| 8 | Autenticación integrada de Windows | Perfil auth=Windows con ODBC Driver 18 | Conexión con identidad de dominio; **PENDIENTE hasta validar con dominio real** |
| 9 | Conexión real con ODBC (msnodesqlv8) | La misma prueba 8 observando el driver cargado | Conexión efectiva vía ODBC 18, no solo compilación |
| 10 | Consulta de metadatos en solo lectura | Ejecutar ADisponta y otra consulta contable con filtros | Filas y totales correctos; NINGÚN DML/DDL (cuenta de solo lectura) |
| 11 | Cancelación de operaciones | Lanzar consulta grande → «Cancelar» a mitad de materialización | La consulta aborta (no termina como completada), la sesión se limpia y la UI vuelve a estar operativa |
| 12 | Exportación Excel | Exportar resultados a .xlsx y abrir en Excel | Importes ≤15 dígitos como NÚMEROS sumables; >15 dígitos como TEXTO exacto (limitación documentada: Excel no opera numéricamente con esos valores) |
| 13 | Exportación CSV | Exportar con `;` y con `,`, abrir y releer | Campos con comas/comillas/multilínea en su columna; importes negativos intactos; fórmulas neutralizadas |
| 14 | Cierre correcto y liberación de sesiones | Cerrar la app con consultas activas y sesiones abiertas | Proceso termina (Task Manager), sin sesiones huérfanas en el SQL Server (`sys.dm_exec_sessions` del usuario de la app) |

## Parámetros de conexión (todos configurables en la UI)

Servidor · Puerto · Base de datos/catálogo · Tipo de autenticación (SQL/Windows)
· Usuario · Contraseña (cifrada con DPAPI, nunca en claro) · Cifrado
(Encrypt) · Confianza del certificado (TrustServerCertificate) · Timeouts.

## Restricción de red

El entorno Linux de desarrollo **no tiene acceso a la red privada** donde está
el SQL Server de pruebas (192.168.26.x). Ningún resultado de conexión desde
ese entorno debe darse por válido: las comprobaciones 7–10 (y la prueba
PacoCabrera con `scripts/probar-pacocabrera.ps1`) se marcan **PENDIENTES**
hasta ejecutarse en la red de la empresa. Ese script acredita
`System.Data.SqlClient`; la conexión desde la app (Tedious/msnodesqlv8) es
una validación DISTINTA que solo la app puede acreditar.

## Secuencia previa recomendada (red empresa)

1. `scripts/probar-pacocabrera.ps1` (conectividad + identidad, solo lectura).
2. Continuar con los pasos 1–14 de arriba sobre la misma máquina/red.
