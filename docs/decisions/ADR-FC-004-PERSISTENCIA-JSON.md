# ADR-FC-004 — Persistencia documental JSON

- **Estado:** Aceptada (persistencia local JSON aprobada por el propietario)
- **Fecha:** 2026-12-30

## Contexto

DataExtractor guarda su configuración en `%LOCALAPPDATA%\DataExtractor\` como JSON con `System.Text.Json`. Solo el almacén de plantillas de Dashboards está versionado. ADNegocio guarda cada ficha como JSON en Supabase, con los importes como `number` de JavaScript.

## Problema

Almacenar fichas, plantillas y perfiles de forma local, versionada, íntegra y compartible entre equipos, sin depender de SQL Server.

## Alternativas

1. Base de datos local (SQLite o similar).
2. Archivos JSON versionados con escritura atómica, historial y migraciones.
3. Tablas en las bases Versat.

## Decisión

Alternativa 2. Un archivo JSON por ficha con envoltorio (`Esquema`, `IdFicha`, `VersionDocumento`, `HashContenido`, fechas, `Documento`). Los importes se escriben como cadenas en cultura invariante. Escritura atómica con verificación y respaldo; documentos corruptos apartados; migraciones encadenadas. Se distingue el formato canónico interno del formato de intercambio.

## Justificación

- Decisión aprobada por el propietario; coherente con el patrón del repositorio.
- Las cadenas decimales evitan que otra tecnología lea los importes como `double`.
- La alternativa 3 está prohibida (bases Versat solo lectura) y la 1 añade una dependencia y un mecanismo nuevo.

## Consecuencias

- Compartir fichas entre equipos se hace exportando e importando archivos.
- El módulo implementa su propio escritor atómico hasta que el PR #10 esté en `main`.
- Los importes nunca pasan por `double` al leer o escribir.

## Riesgos

- Archivos grandes por ficha (miles de filas de anexo): límite de 20 MB en importación.
- Pérdida de un archivo por borrado accidental: mitigada con historial y respaldos, no con copia externa.

## Condiciones de revisión

- Fusión del PR #10 (utilidad de escritura atómica compartida).
- Necesidad de búsqueda rápida entre miles de fichas o de uso concurrente en red.
