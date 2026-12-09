# Código fuente (`src/`)

Este directorio contiene la solución y el proyecto de la aplicación **DataExtractor** (C# / WPF) junto con su configuración.

## Estado actual

La solución aún no ha sido incorporada al repositorio. Para subirla desde el equipo de desarrollo:

1. Copiar aquí la solución y el proyecto, con esta estructura recomendada:

```text
src/
├── DataExtractor.sln
└── DataExtractor/
    ├── DataExtractor.csproj
    ├── App.xaml / App.xaml.cs
    ├── MainWindow.xaml / MainWindow.xaml.cs
    ├── Views/        Ventanas y controles
    ├── Models/       Clases de datos
    ├── Services/     Acceso a datos, conexión, exportación
    └── Properties/
```

2. Comprobar que `.gitignore` excluye lo generado antes de subir:

```bash
git status
# No debe aparecer: bin/, obj/, .vs/, *.user, *.suo
```

3. Subir con un commit descriptivo:

```bash
git add src/
git commit -m "feat: incorporar solución DataExtractor (C#/WPF)"
git push origin main
```

## Convenciones

- Estilo de código definido en [`.editorconfig`](../.editorconfig).
- Sin credenciales en el código: la configuración de conexión va en archivos locales ignorados por Git (ver [`docs/SEGURIDAD.md`](../docs/SEGURIDAD.md)).
- Un proyecto por solución en `src/`; las pruebas automatizadas de C#, si se añaden más adelante, irán en `tests/`.
- Commits con prefijo de tipo (`feat:`, `fix:`, `refactor:`, `chore:`).

## Referencias

- [Guía de instalación](../docs/INSTALACION.md)
- [Guía de compilación](../docs/COMPILACION.md)
- [Funcionamiento de la aplicación](../docs/FUNCIONAMIENTO.md)
