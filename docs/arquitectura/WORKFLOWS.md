# WORKFLOWS — Procesos operativos reales del propietario con 02-GE.xlsm

> Reconstrucción del uso diario a partir del VBA (65 procedimientos), de la matriz `Correos`, de las áreas de impresión y del layout de los tableros. Los pasos en cursiva son inferencias razonables del diseño; el resto está evidenciado en el código.

## W1. Apertura y sesión (automatizado)

1. El usuario abre `02-GE.xlsm`; `Workbook_Open` se ejecuta: pantalla completa, barra de fórmulas y pestañas ocultas, todas las hojas protegidas (con pivotes habilitados) y el menú de `Inicio` desbloqueado ("Bloqueo", "MenuIzquierdo", "MenuDerecho" como formas visibles).
2. `InicSes` muestra el formulario `IniciarSesion`: usuario/contraseña/perfil validados contra la hoja `Usuarios` (2 registros; ⚠ contraseñas en texto plano).
3. `ProgresBar` muestra una barra de progreso decorativa durante el arranque.

## W2. Refresco de datos (manual, controlado por el usuario)

1. Tras la actualización mensual de Versat en el servidor, el usuario ejecuta el refresco externo: las 8 queryTables vuelven a leer `dbo.A*` y sobrescriben las hojas `BD*` (≈ 490.000 filas acumuladas).
2. Los catálogos (`02-Areas.xlsm`, `02-Costo.xlsm`, `Costo.xlsx`) se refrescan desde los libros hermanos; `BDPlan` (el plan del ejercicio) llega por el enlace a `02-Costo.xlsm`.
3. `ActTablaHoja` (y equivalentes) refrescan las tablas dinámicas de cada hoja al activarla. No hay `refreshOnLoad`: **el usuario decide cuándo refrescar**; los tableros pueden presentar datos desactualizados sin advertencia.

*El orden típico es: servidor actualizado → refresco de consultas → refresco de catálogos → recorrido de tableros.*

## W3. Análisis mensual por área (interactivo)

1. El usuario navega por `Tablero0…VI`, `Desviaciones`, `AreaDet*`, `SerTiemp`, `DetTransp` (todo oculto excepto el menú; las hojas se muestran al navegar con las formas del menú / `ExpandirAreas`/`ContraerAreas`).
2. Filtra por **Área, Año y Mes** con segmentadores compartidos (35 caches); los pivotes recalculan `Suma de Plan` vs `Suma de Importe 2` por Partida/Subelemento.
3. La vista de `Desviaciones` es el corazón del análisis: qué partidas de cada área se desviaron del plan en el mes.

## W4. Generación de informes (semi-automatizado)

1. Cada área tiene un informe imprimible con `Print_Area` definida (`AreaDet`/`AreaDetIII`/`AreaDetIIIVI`/`Tablero*`).
2. `GuardarInformeConDetalle` exporta `TableroIII + AreaDetIII` a **un solo PDF** (`01-InformeMetunas.pdf`) en la carpeta configurada en `Correos!E34`.
3. Los PDF por área se nombran `NN-Area.pdf` mediante las fórmulas de `Correos` (`=$E$33&"\"&LEFT(D1,2)&".pdf"`); las 17 áreas están codificadas de `01-Estructura` a `17-Casas`.

## W5. Distribución por correo (automatizado, frágil)

1. Para cada área, el procedimiento `CorreoNN<Area>Ejec` lee de la fila correspondiente de `Correos`: destinatario (`F`), asunto (`K`), cuerpo (`H`) y adjuntos (`E`, `I` — los PDF del área).
2. Crea un `MailItem` de Outlook con `SentOnBehalfOfName` de un buzón corporativo (redactado) y **lo envía directamente (`Send`, sin revisión)**.
3. `EnviarMensajesTodos` encadena los 17 envíos; hay variantes especiales (`CorreoInformeGeneral`, `CorreoComedor`, `CorreoTransp`, `CorreoMediosProt`, `CorreosTaxi`).
4. **Riesgos evidenciados:** dependencia de Outlook instalado y con sesión abierta; rangos de `Correos` fijos por fila; si un PDF no existe, el envío falla a mitad de la cadena.

## W6. Mantenimiento de catálogos (manual, en libros hermanos)

Áreas, subgrupos, partidas y el plan se mantienen en `02-Areas.xlsm` / `02-Costo.xlsm` / `Costo.xlsx`; 02-GE solo los consume. Cualquier cambio de estructura (área nueva, partida nueva) debe propagarse manualmente.

## Mapa Excel → SQL → cálculo → salida

```mermaid
flowchart TD
    U[Usuario abre 02-GE] --> L[Login contra hoja Usuarios]
    L --> R1[Refresco manual dbo.A* → BD*]
    R1 --> R2[Refresco catálogos desde libros hermanos + BDPlan]
    R2 --> P[Filtros Área/Año/Mes con segmentadores]
    P --> D[Desviaciones: Plan vs Real por Partida/Subelemento]
    P --> T[Tableros y detalle por área]
    T --> PDF[Exportación PDF con Print_Area · NN-Area.pdf]
    PDF --> M[Correo por área vía Outlook · 17 áreas + especiales]
    M --> ARCH[Archivo de resultados en carpeta local]
```

## Balance automatización / intervención manual

| Proceso | Automatización | Intervención |
|---|---|---|
| Conexión y extracción | OLE DB con credenciales fijas | Refresco manual; credenciales embebidas |
| Cálculos | Servidor + modelo | Ninguno (no editable en el libro) |
| Filtrado/análisis | Segmentadores | Elección de área/período |
| Informes PDF | VBA con áreas fijas | Ejecución manual del procedimiento |
| Correos | VBA total (envío directo) | Mantenimiento de la matriz `Correos` |
| Catálogos/plan | — | Manual en libros hermanos |

## Qué debe heredar la plataforma

1. **Un solo flujo de datos → N salidas**: los 17 informes no recalculan nada; la plataforma debe mantener esa unidad (catálogo de consultas → dataset → cálculo → reportes).
2. **Segmentación por Área/Año/Mes** como filtros de primera clase (dashboards configurables).
3. **Plantillas de reporte con parámetros** (asunto, cuerpo, adjuntos) en lugar de 17 procedimientos clónicos.
4. **Envío controlado**: revisión antes de enviar, registro de envíos y reintentos (el Excel envía ciego).
5. **Catálogos versionados** dentro de la plataforma (o lectura directa del servidor) para eliminar los libros hermanos.
