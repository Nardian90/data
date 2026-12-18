
## Novedades de instalación (PR #5)

- Icono propio integrado (`dataextractor.ico` 16-256) en exe/ventana/taskbar.
- **Modo Demo sin requisitos**: «Probar Demo» en el splash explora el producto sin
  SQL Server ni libro del plan.
- `dotnet publish src/DataExtractor.App -c Release` → `DataExtractor.exe`
  autocontenido (win-x64, single-file).
