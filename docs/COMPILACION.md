# Compilación

Cómo compilar la aplicación a partir del código fuente de `src/`.

## Opción A: Visual Studio

1. Abrir `src/DataExtractor.sln`.
2. Seleccionar la configuración: `Debug` para desarrollo, `Release` para entrega.
3. Compilar con **Compilar → Compilar solución** (`Ctrl+Mayús+B`) o ejecutar directamente con `F5`.

## Opción B: línea de comandos (SDK de .NET)

```bash
# Restaurar paquetes
dotnet restore src/DataExtractor.sln

# Compilar en Release
dotnet build src/DataExtractor.sln -c Release

# Publicar para distribución (opcional)
dotnet publish src/DataExtractor/DataExtractor.csproj -c Release -r win-x64 --self-contained false -o publish/
```

Nota: ajustar la ruta del `.csproj` a la estructura real una vez incorporada la solución en `src/`.

## Salidas de compilación

| Configuración | Carpeta de salida | ¿Se versiona en Git? |
| --- | --- | --- |
| Debug | `src/.../bin/Debug/` | No (excluida por `.gitignore`) |
| Release | `src/.../bin/Release/` | No (excluida por `.gitignore`) |
| Publicación | `publish/` | No (excluida por `.gitignore`) |

Las carpetas `bin/`, `obj/` y `publish/` son temporales: GitHub conserva el código fuente y cualquiera puede regenerar los binarios compilando (precaución nº 2 y nº 4 del proyecto).

## Problemas comunes de compilación

| Síntoma | Solución |
| --- | --- |
| "SDK no encontrado" | Instalar el SDK de .NET indicado en el `.csproj`; comprobar con `dotnet --list-sdks` |
| Errores de restauración de NuGet | Revisar conexión/proxy; limpiar caché con `dotnet nuget locals all --clear` |
| Errores de WPF/XAML | Confirmar en Visual Studio la carga de trabajo "Desarrollo de escritorio de .NET" |
| Referencias rotas tras clonar | Ejecutar `dotnet restore` y recompilar desde cero |

## Regla del proyecto

Nunca subir al repositorio: `bin/`, `obj/`, `.vs/`, ejecutables, DLL ni paquetes NuGet. Todo eso está excluido por `.gitignore` (precaución nº 4).
