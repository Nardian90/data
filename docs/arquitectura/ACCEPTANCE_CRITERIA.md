# ACCEPTANCE_CRITERIA — Criterios objetivos de aceptación de la plataforma

> Pruebas y criterios verificables por cualquier persona. **Windows es obligatorio** (Windows 10 Enterprise, .NET 10, SDK 10.0.405, WPF, x64, SQL Server 2022 Express). Compilar en Linux no es un criterio de éxito funcional.

## 1. Puerta de calidad por incremento (todas las fases)

```powershell
dotnet restore src/DataExtractor.slnx
dotnet build src/DataExtractor.slnx -c Release
```

- [ ] Restore sin advertencias de dependencias; build `Release` con 0 errores.
- [ ] Advertencias nuevas: listadas y justificadas (0 acumuladas respecto al incremento anterior).
- [ ] Prueba de arranque WPF: la aplicación abre, las **seis vistas** se inicializan y la navegación entre ellas funciona (registro con capturas del evaluador, sin datos de negocio en las capturas).
- [ ] Suite aplicable ejecutada; resultados íntegros (los fallos se documentan, nunca se ocultan ni se re-clasifican).
- [ ] En hitos funcionales: `dotnet publish -c Release -r win-x64` y arranque real del EXE en Windows.
- [ ] `CHANGELOG.md` actualizado; sin etiquetas de versión estable ni "certificado" mientras existan verificaciones pendientes.

## 2. Criterios por incremento (ROADMAP)

**R0 — Corrección de defectos**
- [ ] D1: al conectar/desconectar, las tarjetas de Inicio **se actualizan sin reiniciar la vista** (prueba manual scripted + prueba automatizada del ViewModel con INPC).
- [ ] D2: el indicador de conexión presenta los 4 estados (Sin conexión/Probando/Conectado/Error) **sin `Fill` local** en XAML; cambio de tema no rompe el indicador.
- [ ] D3: queda medido y registrado el comportamiento del MODO B en Windows (tiempo y resultado exacto), como entrada de R9 — sin mezclar su resolución con otras fases.

**R1 — Refactor estructural**
- [ ] Suite T1-T13 íntegra OK (57 comprobaciones definidas o las vigentes).
- [ ] Perfil de conexión con campo puerto; selección de perfil predeterminado desde la UI; `connections.json` sin texto plano (DPAPI verificado).
- [ ] Publish win-x64 autónomo y arranque del EXE.

**R2 — Catálogo y motor de datos**
- [ ] Las 9 consultas del catálogo ejecutan contra la base de análisis con parámetros tipados; cancelación funciona a mitad de ejecución.
- [ ] `ExecutionMetadata` registra: consulta+versión, perfil (sin secretos), parámetros, fecha, duración, filas, resultado (Completed/Empty/Partial/Error).
- [ ] Ninguna consulta del catálogo puede ejecutar escrituras (prueba negativa: intento de UPDATE/DDL rechazado por diseño).
- [ ] Consultas de integración que requieran la base Versat real y no puedan ejecutarse: **marcadas pendientes explícitamente** (sin simulaciones).

**R3 — Cálculo y primer informe (fin MVP)**
- [ ] Desviación Plan vs Real calculada en `Domain` puro (sin BD/UI) con `decimal(19,4)` y política de redondeo documentada.
- [ ] **Paridad con Excel**: para un mes de referencia acordado, los agregados por Área/Subgrupo/Partida (Plan, Real, Desviación) coinciden con los pivotes de `02-GE` (evidencia: tabla de comparación; discrepancias justificadas una a una).
- [ ] El informe se exporta en XLSX y PDF desde los mismos datos que la vista muestra.

**R4+** — Cada módulo nuevo hereda la puerta de §1 más sus criterios específicos (a definir en el PR de cada fase, derivados de este documento).

## 3. Seguridad (siempre)

- [ ] Sin contraseñas/tokens/cadenas con credenciales en el repo (escaneo en el PR).
- [ ] Sin datos de negocio reales en fixtures, capturas o logs compartidos.
- [ ] **Ninguna prueba escribe contra `PacoCabrera`** (T13 vigente como regresión permanente).
- [ ] Credenciales solo por variable de entorno / DPAPI; logs sin secretos.

**Estado de las correcciones de seguridad (precisado por DOC-CONSISTENCY-003).** Este documento fija *criterios*; no certifica cambios ya realizados. Desglose:

- **Defecto detectado**: fallback Base64 de `PasswordProtector` (`AppServices.cs:100`) — **sigue presente** en el código vigente (@`78d9931`).
- **Decisión de diseño**: eliminar el fallback; si DPAPI falla, el secreto no se guarda (todo-o-nada).
- **Criterio de aceptación**: P-SEC-1..3 (arriba y en `TARGET_ARCHITECTURE.md` §9).
- **Implementación**: **pendiente** (R1/R6). Ninguna misión documental la ejecuta.
- **Prueba ejecutada**: **ninguna** sobre el fix; P-SEC-1..3 se ejecutarán al implementar.

## 4. Metodología de casos dorados (paridad con el Excel)

1. El propietario indica un mes de referencia y exporta (o se leen en su presencia) los pivotes de `Desviaciones`/`Tablero*` para Área × Partida.
2. Se construyen fixtures **anonimizados** o comparaciones en vivo en su equipo (sin subir valores al repo).
3. La suite de paridad compara Plan, Real y Desviación por clave; tolerancia 0 para enteros y 0,0001 para importes (política decimal).
4. Cualquier diferencia se clasifica: redondeo, filtro distinto, dato desactualizado en el Excel — se corrige la causa y el caso queda como regresión permanente.

## 5. Ruta reproducible en Windows (recuperación continua)

1. Clonar el repo (privado) → `dotnet restore src/DataExtractor.slnx`.
2. SQL Server Express 2022 con la base de análisis restaurada (o servidor remoto configurado por perfil).
3. `dotnet build src/DataExtractor.slnx -c Release` → ejecutar `DataExtractor` desde Visual Studio/EXE.
4. Variables de entorno para pruebas de integración (sin credenciales en disco del repo).
5. Hitos: `dotnet publish -c Release -r win-x64` y arranque del EXE autónomo.

## 6. Estado inicial (referencia de partida)

- Arranque validado en Windows (6 vistas, conexión `.\SQLEXPRESS`, base `PacoCabrera` ONLINE, exportaciones CSV/XLSX, publish ~62,44 MB).
- Suite del propietario en Windows: **48 comprobaciones OK + 4 fallos por timeout de 240 s en `ComparacionAB` (MODO B)** — deuda reconocida, no oculta (D3/R9).
- Defectos D1/D2 abiertos; se cierran en R0.
