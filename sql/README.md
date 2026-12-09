# Pruebas: consultas SQL y validaciones

Este directorio almacena las consultas SQL utilizadas para probar, validar y reproducir la extracción de datos de la aplicación.

## Convenciones

- **Un archivo por consulta**, nombrado `NN-descripcion-corta.sql` (ejemplo: `01-clientes-activos.sql`). El número mantiene el orden lógico de las pruebas.
- **Cabecera obligatoria** en cada archivo: propósito, tablas implicadas, autor, fecha y resultado esperado. Usar la plantilla [`plantilla_consulta.sql`](plantilla_consulta.sql).
- **Reproducibilidad**: cada consulta debe poder ejecutarse de nuevo y dar el mismo resultado estructural (mismas columnas; el número de filas esperado se anota en la cabecera como valor de control).
- **Validaciones**: incluir consultas de control (conteos, sumas, detección de duplicados) que permitan confirmar que la extracción fue correcta.

## Reglas de seguridad

- Solo se versionan las **consultas**: nunca los resultados de ejecución ni datos reales del entorno PacoCabrera.
- No incluir credenciales ni cadenas de conexión en los scripts.
- Si una consulta necesita datos de ejemplo, usar registros ficticios.

## Ejecución

Las consultas pueden ejecutarse:

- Desde SQL Server Management Studio (SSMS) o `sqlcmd`.
- Desde la propia aplicación, en su flujo de extracción.

## Checklist antes de subir una consulta

- [ ] La consulta ejecuta sin errores.
- [ ] Tiene cabecera completa (propósito, tablas, autor, fecha, resultado esperado).
- [ ] No contiene datos reales ni credenciales.
- [ ] El nombre sigue el patrón `NN-descripcion-corta.sql`.
