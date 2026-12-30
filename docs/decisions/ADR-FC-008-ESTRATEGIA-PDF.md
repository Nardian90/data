# ADR-FC-008 — Estrategia de generación de PDF

- **Estado:** Propuesta — pendiente de decisión del propietario
- **Fecha:** 2026-12-30

## Contexto

ADNegocio genera el PDF en el cliente con jsPDF (diez formatos, uno llamado `res148`). DataExtractor no tiene ninguna librería de PDF ni código de impresión; sí exporta XLSX con OpenXML. El propietario aprobó el PDF como capacidad futura condicionada a un ADR.

## Problema

Elegir la tecnología para emitir la ficha en PDF con calidad documental, sin añadir dependencias antes de decidir.

## Alternativas

| Opción | Ventajas | Inconvenientes |
|---|---|---|
| A. Impresión nativa de WPF (`PrintDialog` con `FlowDocument`/`FixedDocument`) | Sin dependencias; usa la impresora del sistema, incluida «Microsoft Print to PDF» | No genera un archivo PDF por código; depende del controlador instalado; control limitado de paginación y numeración |
| B. QuestPDF | Diseño declarativo, tablas multipágina, encabezados y pies, buen mantenimiento | Licencia propia: gratuita solo por debajo de cierto volumen de ingresos, comercial por encima; requiere verificación |
| C. PDFsharp 6 | Licencia MIT, sin restricciones | API de dibujo de bajo nivel: más trabajo para tablas y texto |
| D. iText 7 | Muy completa | Licencia AGPL o comercial: incompatible con un proyecto sin decisión de licencia |
| E. SkiaSharp | Licencia MIT | Dibujo por canvas: gran esfuerzo de maquetación y binarios nativos |

Los datos de licencia son los que el equipo conoce hasta la fecha y deben confirmarse con la documentación de cada proyecto antes de decidir.

## Decisión

Pendiente. Recomendación técnica: **B (QuestPDF)** si el propietario confirma que su licencia se ajusta al uso del producto; en caso contrario, **C (PDFsharp)**. La opción A se desarrolla de todas formas como función «Imprimir», independiente del PDF.

## Justificación

- La ficha de costo es un documento tabular con anexos multipágina, firmas y numeración: requiere un motor de maquetación.
- Las opciones D y E quedan descartadas por licencia o por coste.

## Consecuencias

- Mientras no se decida, la misión de exportación produce XLSX, CSV y el documento de intercambio, más la impresión desde la vista previa.
- La decisión añadirá una dependencia NuGet y exigirá actualizar este ADR a «Aceptada».

## Riesgos

- Licencia incompatible descubierta tarde.
- Tamaño del ejecutable de archivo único y arranque en equipos modestos.

## Condiciones de revisión

- Confirmación de la licencia por el propietario.
- Resultado de una prueba de concepto con la plantilla Reinicio (misión 008 o posterior).
