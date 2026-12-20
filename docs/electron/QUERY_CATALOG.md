# Catálogo de consultas (v1.0.0)

Id estable · Nombre · Origen histórico (conexión Excel → vista) · Filtros · Columnas · Validación

| Id | Consulta | Origen histórico | Filtros | Col. | Equivalencia |
|---|---|---|---|---|---|
| `asaldo-ctacentro` | Saldos por cuenta y centro | `srvst … AsaldoCtacentro` → dbo.AsaldoCtacentro (BDCont) | año, mes, cuenta, centro | 15 | ✓ 87.142 filas |
| `a-inv-gasto-ccosto` | Consumos por centro de costo | BDVales → dbo.AInvGastoCCosto | fechas, almacén, partida | 24 | ✓ 106.354 |
| `anon-todo-ad` | Nómina completa | BDNom → dbo.AnonTodoADconCuenta | año, mes, código | 19+1 | ✓ 240.175 |
| `aventas` | Ventas (facturación) | BDFact → dbo.Aventas | fechas, almacén | 27 | ✓ 21.593 |
| `aacta-conc-producc` | Actas de producción | BDActa → dbo.AactaConcProducc | fechas, almacén | 25 | ✓ 19.677 |
| `afzas-80000` | Fuerzas de trabajo 80000 | BDFinan → dbo.Afzas80000 | año, mes, cuenta | 22 | ✓ 11.116 |
| `acompras` | Compras | BDEntrada → dbo.Acompras | fechas, almacén | 24 | ✓ 8.284 |
| `adisponta` | Existencias por almacén | BDExist → dbo.ADisponta | almacén | 14 | ✓ 6.845 |

Los nombres de conexión del Excel (`srvst PacoCabrera X`) identifican el SERVIDOR
(`srvst`) y la BASE original del desarrollador; el sufijo de algunos (`AactaConcProducc1`,
`AnonTodoAD`) era solo el nombre de la CONEXIÓN, no un objeto distinto. La app ejecuta el
SQL autocontenido de `electron/main/sql/catalog/*.sql` (visible y auditable desde la
propia interfaz, botón «Ver SQL»).

**Mapeo de columnas de importe → política decimal 'exact'** (Decimal.js, export como
número exacto): ver `catalog-registry.ts`.
