# Changelog

Historial de cambios del proyecto DataExtractor.
Formato basado en [Keep a Changelog](https://keepachangelog.com) y versionado según [SemVer](https://semver.org/lang/es/).

Cada versión estable se etiqueta en Git como `vMAJOR.MINOR.PATCH` y, opcionalmente, se publica como Release en GitHub.

## [Sin publicar]

### Planificado
- Incorporar la solución C#/WPF al directorio `src/`.
- Añadir las primeras consultas SQL de validación en `sql/`.
- Configurar integración continua básica (compilación automática).

## [0.1.0] - 2026-12-09

### Añadido
- Estructura profesional del repositorio: `README.md`, `docs/`, `src/`, `sql/`.
- Documentación de instalación, compilación, funcionamiento y seguridad.
- `.gitignore` para C#/.NET/WPF y Visual Studio (excluye `bin/`, `obj/`, `.vs/`, secretos y datos reales).
- `.editorconfig` con el estándar de código C#.
- Aviso de licencia propietaria.
- Plantilla de consulta SQL y convenciones de pruebas en `sql/`.

### Seguridad
- Establecidas las cinco precauciones del proyecto: repositorio privado, solo código reconstruible, cero secretos, sin carpetas temporales y copia de respaldo externa.
