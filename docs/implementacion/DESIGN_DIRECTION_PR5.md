# DESIGN_DIRECTION_PR5 — Dirección visual de DataExtractor
**PR #5 · Experiencia de escritorio profesional · Identidad · Modo Demo**
Rama: `feature/ux-demo-theme-20261218` · Base: `main` (`ffc7462`)

---

## 1. Análisis de las referencias (investigación REAL, 18/12/2026)

### 1.1 Zen Browser — zen-browser.app (inspección con navegador headless)

**Hechos observados** (página oficial + captura `adn`/`zen` del expediente de
investigación): fondo papel cálido `#F2F0E3` dominante (60 % de pixeles), tinta
`#2E2E2E` para texto, acento coral `#F76F53` usado con moderación, grises neutros
`#5F5E5B` para texto secundario. Tipografía humanista de tamaño generoso.

**Principios declarados por el propio producto** (extraídos de su home):
- *«Calm minimalism»* — la interfaz es una herramienta, no una distracción.
- **Workspaces**: agrupación de pestañas por proyecto → **capas de navegación**.
- **Compact mode**: la barra de pestañas **se oculta cuando no se necesita** → el
  chrome aparece solo al aportar valor; el contenido manda.
- **Split view**: dos contextos lado a lado para COMPARAR.
- Cambio de contexto instantáneo («Glance»): nunca se penaliza mirar otra cosa.

**Qué trasladamos a DataExtractor** (aplicación contable, no navegador):
| Principio Zen | Traducción a DataExtractor |
|---|---|
| Compact mode | Sidebar contraíble a 56 px (solo iconos); el espacio es del DATO |
| Workspaces | Secciones fijas y planas (sin pestañas internas: un analista trabaja UNA consulta por vez; añadir pestañas crearía estado que el MVVM actual no gestiona y la misión lo prohíbe salvo ventaja real) |
| Chrome solo si aporta | Barra de título propia solo con identidad + badge; sin dobles barras |
| Superficies planas, bordes finos | Tarjetas sin sombras fuertes: borde 1 px + superficies por token |
| Calma visual | Animaciones ≤ 150 ms, solo opacidad/offset; sin rebotes ni degradados en movimiento |

### 1.2 ADNegocio / CostPro — costpro4.vercel.app (inspección con navegador headless real)

La SPA cargó y se exploró con navegador; se extrajo su design system del DOM:

**Identidad**: nombre **ADNegocio**, claim «Gestión Empresarial», todo en español.
Fondo `#05070A` (casi negro; píxel dominante 27 % de la captura), texto zinc
`#E4E4E7`, **verde de marca** `--brand-green-500:#22c55e / 600:#16a34a` (escala
completa 50→900), estados `success #10b981 · warning #f59e0b · danger #ef4444 ·
info #3b82f6`, tipografía **Geist**, escala de espaciado en rem (4/8/12/16/20/24…),
radios sm 4 · md 8 · lg 12 · xl 16, sombras «neu» sutiles (una elevación, no tres),
escala z toast 70 / splash 9999, hero con **brillo verde profundo** `#0B331A`
(iluminación de marca, no decoración).

**Qué trasladamos**: oscuro profundo como tema de TRABAJO por defecto (misión
§5.2), acento verde como color de marca DataExtractor (no azul genérico), estados
semánticos diferenciados, español como idioma de producto, jerarquía plana de
títulos, sombra única sutil, densidad informacional seria (tablas protagonista).

**Limitación documentada**: el interior de la aplicación (dashboards tras el login)
no es accesible públicamente sin credenciales; el análisis se basa en la shell
pública renderizada (splash + home + tablas de planes) y en sus tokens CSS
extraídos del build, que sí contienen el design system completo. No se atribuyen a
ADNegocio componentes no observados.

### 1.3 La combinación

Zen aporta la **estructura** (navegación compacta, calma, superficie plana);
ADNegocio aporta la **personalidad** (oscuro profesional, verde de marca, estados
claros, lenguaje financiero en español); DataExtractor aporta la **especialización**
(tablas contables densas, desviaciones con jerarquía, filtros junto a resultados).

---

## 2. Principios visuales seleccionados (rectores del PR)

1. **El dato manda**: máxima superficie para tablas; tarjetas solo si resumen.
2. **Una sola luz**: un color de marca (verde DX), estados semánticos, nada más.
3. **Calma Zen**: transiciones ≤ 150 ms, superficies planas, foco visible.
4. **Densidad de trabajo contable**: filas 28-32 px, 12-12.5 px en tablas, números
   tabulares alineados a la derecha.
5. **Todo semántico**: ningún color literal en vistas; solo tokens.
6. **Contraste AA real**: verificado por prueba unitaria WCAG sobre los tokens.
7. **Demo identificable a primera vista**: badge permanente, nunca confundible
   con producción.

## 3. Elementos descartados (justificación)

| Descartado | Motivo |
|---|---|
| Pestañas internas (Zen tabs) | Sin ventaja real aquí: una consulta por vez; estado MVVM no preparado; la misión solo las admite con beneficio probado |
| Botón «workspace» / split view | Caso de uso inexistente en la app actual; sería decoración |
| Verde neón `#22c55e` como acento de texto | Fallo AA sobre fondo oscuro (usado solo en superficies/bordes de marca, no texto) |
| Coral de Zen como segunda marca | Dos acentos = ninguna; DataExtractor ya tenía azul → se unifica a verde DX |
| Tarjetas-decorativas de dashboard genérico | La misión lo prohíbe; los resúmenes existen SOLO ligados a datos reales |
| Fuentes descargadas (Geist) | Prohibido CDN/recursos remotos; se usa pila local con Segoe UI (sistema, ya usada) |
| Animación del splash (logo girando, etc.) | Progreso REAL de 5 pasos; sin teatro |
| Sombras múltiples elevadas | Una sombra sutil `neu` (ADN) para elevación; resto bordes 1 px |

## 4. Composición de DataExtractor

```
┌──────────────────────────────────────────────────────────────────────────┐
│ Ventana (sin chrome propio): Título = «DataExtractor — Consultas          │
│ empresariales Versat» (+ « — DEMO» en modo demo)                         │
├───────────────┬──────────────────────────────────────────────────────────┤
│  SIDEBAR      │  ÁREA PRINCIPAL                                         │
│  232 → 56 px  │  ┌──────────────────────────────────────────────────┐    │
│  (contraíble) │  │ Header de sección: título+subtítulo+acciones       │    │
│               │  ├──────────────────────────────────────────────────┤    │
│  [DX] Marca   │  │                                                  │    │
│  ──────────   │  │  FILTROS (card compacta, junto a resultados)       │    │
│  ▸ Inicio     │  │                                                  │    │
│  ▸ Conexiones │  ├──────────────────────────────────────────────────┤    │
│  ▸ Consultas  │  │  CONTENIDO (tablas densas / estados vacíos /     │    │
│  ▸ PlanReal   │  │  progreso real de consulta)                      │    │
│  ▸ Vales      │  │                                                  │    │
│  ▸ Diagnóstico│  │                                                  │    │
│  ▸ Config     │  └──────────────────────────────────────────────────┘    │
│  ──────────   ├──────────────────────────────────────────────────────────┤
│  [●] Conexión │  BARRA DE ESTADO: [DEMO — DATOS SINTÉTICOS] · estado ·   │
│  (perfil Real │  perfil activo (solo Real) · motor · versión             │
│  solo en Real)│                                                          │
└───────────────┴──────────────────────────────────────────────────────────┘
```

**Splash (480×280, frameless, centrado)**: logo vectorial DX → nombre → versión →
5 pasos reales («Cargando configuración · Inicializando módulos · Precargando
catálogos · Verificando entorno · Listo») → dos botones: **Probar Demo** (primario,
verde) y **Continuar** (secundario).

## 5. Paleta (tokens semánticos — verificado WCAG con prueba unitaria)

| Token | Dark (defecto) | Light | Uso |
|---|---|---|---|
| `Brush.Background` | `#05070A` | `#F4F6F8` | Fondo de ventana (ADN oscuro profundo) |
| `Brush.Surface` | `#0D1117` | `#FFFFFF` | Tarjetas, sidebar, diálogos |
| `Brush.SurfaceElevated` | `#161B22` | `#FFFFFF` | Inputs, hover de fila, menús |
| `Brush.Text` | `#E4E4E7` | `#1A2027` | Texto principal (zinc de ADN) |
| `Brush.TextSecondary` | `#98A2B0` | `#5A6674` | Etiquetas, subtítulos |
| `Brush.Accent` | `#34D399`→texto/`#10B981` | `#0F7B4F` | Marca DX (verde), acciones |
| `Brush.AccentSurface` | `#0B331A` | `#E7F6EF` | Fondos de marca (hero/badge/active) |
| `Brush.Border` | `#1F2937` | `#D6DBE0` | Bordes 1 px |
| `Brush.Success` | `#2E9E6B` | `#1B7A4E` | Estados éxito |
| `Brush.Warning` | `#C77D1A` | `#8A5A0E` | Advertencias, badge DEMO |
| `Brush.Danger` | `#D0453E` | `#B3261E` | Errores, desviación negativa |
| `Brush.Disabled` | `#3A4150` | `#B8BFC7` | Deshabilitados |
| `Brush.Focus` | `#10B981` | `#0F7B4F` | Foco visible AA (componentes ≥3:1) |

Contraste (cálculo real en la prueba U14): Text/Background dark `#E4E4E7` vs
`#05070A` ≈ 16.9:1 ✓ · TextSecondary ≈ 7.4:1 ✓ · Accent (texto) ≥ 4.5:1 ✓ ·
Warning (badge con texto negro) ≥ 4.5:1 ✓.

## 6. Tipografía

Pila local **«Segoe UI»** (sistema, ya usada en la app; sin descargas):
títulos de sección 20 px/SemiBold · cuerpo 13 px · tablas 12 px · subtítulos
12 px/TextSecondary · datos numéricos con `TextOptions.TextRenderingMode` y
alineación derecha en columnas de importe (los `DataGridTextColumn` ya lo hacen
por `StringFormat`).

## 7. Espaciado (escala ADN 4/8)

`Space.XS=4 · S=8 · M=12 · L=16 · XL=24 · XXL=32`. Tarjetas con padding `L`,
margen entre tarjetas `M`, filtros en fila con gap `S`, sidebar item padding
`12,10`. Radios: tarjetas `12`, botones/inputs `8`, chips/badge `999`.

## 8. Iconografía (vectorial, local, sin emojis)

`Assets/Icons.xaml` con ~22 `StreamGeometry` (24×24, stroke 1.75, esquinas
redondeadas) + control `Icon` que hereda `Foreground`: nav-home, nav-conexiones,
nav-consultas, nav-planreal (tabla+pulse), nav-vales (recibo), nav-diagnostico
(pulso), nav-config, search, export, refresh, chevron-izq/der (paginación),
chevron-collapse (sidebar), sun, moon, demo-pill, close, check, warn, error,
info, database, theme. **Todos los emojis actuales se sustituyen** (7 nav de
MainWindow, títulos de vistas, icono de notificación ✔/⚠/ℹ, botón borrar 🗑,
Comparación 🔍, Seguridad 🔐, cierre ✕).

## 9. Icono de marca

`art/icon_master.svg`: monograma **DX** con la D como «cilindro de extracción»
(una D rectangular incompleta) y la X como cruce de barras de datos, verde
`#10B981` sobre fondo `#0D1117` radio 22 %, + hoja disuelta en 3 barras (alusión
a vales/análisis). Generados del MISMO maestro: `dataextractor.ico`
(16/24/32/48/64/128/256), PNG 256/512. Integrado: `<ApplicationIcon>`, ventana,
taskbar, splash.

## 10. Navegación

- Sidebar expandida 232 px → contraída 56 px (botón persistente; estado en
  memoria de sesión, sin persistencia de archivo).
- Ítem activo: fondo `AccentSurface` + barra 3 px accent + icono accent
  (Zen: estado activo reconocible SIN recurrir solo a color → barra + peso).
- Foco visible: `Focus` ring 2 px en todos los ítems.
- Navegación por teclado: Ctrl+1..7 cambia de sección (viejo comportamiento de
  click intacto; UIA sigue encontrando los RadioButton por nombre).
- Las vistas SEGUIRÁN siendo los 7 UserControl existentes intercambiados en el
  ContentControl (sin segunda navegación ni ventanas nuevas).

## 11. Vistas principales (diagramas)

**Conexiones**: lista de perfiles (izquierda) + editor (derecha) — ya lo es; solo
retokenizar. **Plan vs Real**: filtros arriba (año/meses/partida/área), KPIs en
franja horizontal SOLO con datos de la consulta, tabla densa con paginación,
columna Desviación en color semántico + signo. **Vales**: filtros compactos
(fecha/almacén/concepto), totales, tabla 12 px, export. **Diagnóstico**: tarjetas
de verificación con estados Success/Warning/Danger. **Config**: tema (radios +
vista previa), entorno, versión. **Inicio**: estado del entorno + accesos.

## 12. Boceto del estado vacío estándar

Icono 24 px gris → título 14 SemiBold → texto 12.5 TextSecondary → acción
(BtnSecundario). Componente `EmptyState` reutilizable en las 7 vistas.

---

**Aprobación**: este documento dirige la implementación de las fases E-I;
cualquier desviación debe justificarse en el informe final.
