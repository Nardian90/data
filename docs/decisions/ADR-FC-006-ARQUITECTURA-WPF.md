# ADR-FC-006 — Arquitectura WPF y MVVM

- **Estado:** Aceptada
- **Fecha:** 2026-12-30

## Contexto

DataExtractor usa WPF con el tema Fluent nativo, MVVM manual (`RelayCommand` y `AsyncRelayCommand` propios en `PlanRealViewModel.cs`), composición en las vistas, un menú lateral de siete elementos construido a mano y pruebas que dependen de ese número (`SelftestRecursos.cs:93`, `ci/wpf-ui-smoke.ps1:453`). No existe ninguna cuadrícula editable en el producto.

## Problema

Integrar Fichas de Costo en el shell sin rediseñarlo, ofrecer un editor tipo hoja de cálculo y mantener la interfaz fluida en equipos modestos.

## Alternativas

1. Vista nueva con `DataGrid` de WPF y comportamiento propio; entrada de menú al final.
2. Cuadrícula dibujada a mano.
3. Componente de terceros.
4. Mover la entrada antes de «Diagnóstico» o «Configuración».

## Decisión

Alternativa 1. Una vista (`FichasCostoView`) con un `ViewModel` propio que consume `IGestorFichasCosto`. Editor basado en `DataGrid` con pegado de rangos, filas jerárquicas aplanadas, indicadores y anchos persistentes. El motor se ejecuta en `Task.Run` con cancelación. La entrada de menú se añade en octava posición y el atajo pasa a `Ctrl+7`.

## Justificación

- Añadir al final evita reindexar la navegación programática y el selftest UIA.
- `DataGrid` aporta edición, teclado, selección y virtualización; lo que falta es acotado y se especifica.
- No se añaden dependencias ni se rompe la identidad visual.

## Consecuencias

- Hay que actualizar en la misión de interfaz: `SelftestRecursos` (7 → 8), `$navs` del smoke, la lista de vistas del selftest de contraste, `Icons.xaml` y `NavegacionTeclado`.
- Las reglas de cálculo viven en el motor; el `ViewModel` solo orquesta.

## Riesgos

- Primera celda editable del producto: puede revelar carencias de accesibilidad y de teclado.
- Reglas textuales de CI (sin hexadecimal, sin emoji, sin `Brush.` en vistas) pueden romper la compilación de pruebas si se pasan por alto.

## Condiciones de revisión

- Incorporación de un toolkit MVVM o de una raíz de composición en la aplicación.
- Necesidad de un editor con más de 20 000 filas visibles.
