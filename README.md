# DataExtractor

Aplicación de escritorio en **C# / WPF (.NET)** para la extracción, consulta y salvaguardado de información de bases de datos (entorno PacoCabrera). Este repositorio (`Nardian90/data`) conserva el código fuente, la documentación, las pruebas SQL y el historial de versiones, de forma que el proyecto pueda reconstruirse y continuarse desde cualquier equipo.

**Repositorio privado.** Código propietario: no hacerlo público, no distribuir ni compartir sin autorización (ver [LICENSE](LICENSE)).

## Índice

- [Características](#características)
- [Estructura del repositorio](#estructura-del-repositorio)
- [Requisitos](#requisitos)
- [Inicio rápido](#inicio-rápido)
- [Documentación](#documentación)
- [Pruebas (SQL)](#pruebas-sql)
- [Versiones](#versiones)
- [Seguridad y respaldo](#seguridad-y-respaldo)
- [Convenciones de trabajo](#convenciones-de-trabajo)
- [Licencia](#licencia)

## Características

- Extracción de datos mediante consultas SQL parametrizadas.
- Interfaz gráfica de escritorio basada en WPF.
- Guardado de resultados en el equipo local para su revisión y respaldo.
- Configuración centralizada, con credenciales gestionadas fuera del repositorio.

## Estructura del repositorio

```text
data/
├── README.md              Este archivo: visión general y guía rápida
├── CHANGELOG.md           Historial de cambios y versiones estables
├── LICENSE                Aviso de licencia propietaria
├── .gitignore             Exclusiones: bin/, obj/, secretos y datos reales
├── .editorconfig          Estándar de código C#
├── docs/                  Documentación del proyecto
│   ├── INSTALACION.md         Instalación paso a paso
│   ├── COMPILACION.md         Cómo compilar y publicar
│   ├── FUNCIONAMIENTO.md      Uso y flujo de trabajo de la aplicación
│   └── SEGURIDAD.md           Precauciones, secretos y política de respaldo
├── src/                   Código fuente (C#, WPF y configuración del proyecto)
│   └── README.md              Cómo incorporar la solución
└── sql/                   Pruebas: consultas SQL y validaciones
    ├── README.md              Convenciones de pruebas
    └── plantilla_consulta.sql Plantilla de cabecera para nuevas consultas
```

## Requisitos

- Windows 10 o 11.
- Visual Studio 2022 con la carga de trabajo **Desarrollo de escritorio de .NET** (o bien VS Code + SDK de .NET).
- SDK de .NET: la versión concreta queda definida en el archivo `.csproj` del proyecto; comprobar con `dotnet --list-sdks`.
- Git, para clonar y versionar.
- Acceso a la base de datos con credenciales configuradas **localmente** (nunca en el repositorio).

## Inicio rápido

```bash
# 1. Clonar el repositorio
git clone https://github.com/Nardian90/data.git
cd data

# 2. Incorporar la solución si aún no está en src/ (ver src/README.md)

# 3. Restaurar dependencias y compilar
dotnet restore src/DataExtractor.sln
dotnet build src/DataExtractor.sln -c Release
```

Pasos detallados: [docs/INSTALACION.md](docs/INSTALACION.md) y [docs/COMPILACION.md](docs/COMPILACION.md).

## Documentación

| Documento | Contenido |
| --- | --- |
| [docs/INSTALACION.md](docs/INSTALACION.md) | Requisitos, clonado, restauración de paquetes y configuración local. |
| [docs/COMPILACION.md](docs/COMPILACION.md) | Compilación desde Visual Studio y CLI, publicación y problemas comunes. |
| [docs/FUNCIONAMIENTO.md](docs/FUNCIONAMIENTO.md) | Funcionamiento de la aplicación, flujo de trabajo y mantenimiento. |
| [docs/SEGURIDAD.md](docs/SEGURIDAD.md) | Las cinco precauciones del proyecto y cómo aplicarlas. |

## Pruebas (SQL)

Las consultas SQL de prueba y validación se guardan en [`sql/`](sql/):

- Convenciones de nomenclatura y cabecera: [`sql/README.md`](sql/README.md).
- Plantilla lista para copiar: [`sql/plantilla_consulta.sql`](sql/plantilla_consulta.sql).

Regla: **nunca** se guardan en este directorio resultados de ejecución ni datos reales.

## Versiones

- [`CHANGELOG.md`](CHANGELOG.md): historial de cambios por versión, en formato *Keep a Changelog*.
- Etiquetas de versiones estables: `vMAJOR.MINOR.PATCH` (SemVer).

```bash
git tag -a v0.1.0 -m "Primera versión estable"
git push origin --tags
```

Las etiquetas pueden publicarse como *Releases* en GitHub para conservar los binarios de cada versión estable.

## Seguridad y respaldo

Resumen de las cinco precauciones del proyecto (detalle y procedimientos en [docs/SEGURIDAD.md](docs/SEGURIDAD.md)):

1. **Repositorio privado**: mantener siempre *Private*; nunca hacerlo público.
2. **Solo lo necesario**: código fuente y archivos imprescindibles para reconstruir la aplicación; nada de binarios ni artefactos generados.
3. **Cero secretos y cero datos reales**: sin contraseñas, claves, cadenas de conexión privadas ni datos reales de PacoCabrera. Si un secreto llegara al historial, se rota la credencial y se purga el historial.
4. **Sin carpetas temporales**: `bin/`, `obj/`, `.vs/` y similares están excluidos por `.gitignore`.
5. **Copia externa**: GitHub no sustituye el respaldo de la base de datos; mantener copia local y externa (política 3-2-1).

## Convenciones de trabajo

- Commits con prefijo de tipo: `feat:`, `fix:`, `docs:`, `chore:`, `refactor:` (ejemplo: `docs: actualizar guía de instalación`).
- Estilo de código C# definido en [`.editorconfig`](.editorconfig).
- Ramas de trabajo `feature/nombre` o `fix/nombre`, fusionadas a `main`.

## Licencia

Software propietario. Todos los derechos reservados. Véase [LICENSE](LICENSE).
