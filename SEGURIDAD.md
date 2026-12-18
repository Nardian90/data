
## Modo Demo (PR #5) — aislamiento de credenciales

El módulo `DataExtractor.Modules.Demo` referencia SOLO `Platform.Application` y
`Core` (modelos): **es incapaz por construcción de abrir SQL**, leer el libro
`02-GE.xlsm`, invocar DPAPI o tocar `connections.json` (verificado por U15-8 sobre
código sin comentarios y por el csproj sin referencia a Infrastructure). Al entrar
al Demo, la conexión Real activa se desconecta y las credenciales en memoria
(`PerfilActivo`, `PasswordActiva`) se descartan: nunca coexiste estado Real+Demo.
Las exportaciones Demo llevan sufijo `_DEMO` y una fila de metadatos de origen
sintético. La única escritura nueva (`appsettings.json` de tema) no tiene secretos.
