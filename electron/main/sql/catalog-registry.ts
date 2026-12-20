/**
 * DataExtractor — Registro central del catálogo de consultas (Electron Main).
 *
 * Cada entrada del catálogo identifica UNA consulta aprobada con:
 *  - id estable, nombre, descripción y versión
 *  - el SQL autocontenido (CTEs; NUNCA depende de vistas de la base del cliente)
 *  - columnas de salida declaradas (nombre + tipo SQL + política decimal)
 *  - filtros disponibles y sus tipos (parametrizados, jamás concatenados)
 *  - timeout, política de paginación
 *
 * Los 8 informes históricos del libro Excel (BDCont…BDExist) son las primeras
 * entradas. El motor (query-engine) solo ejecuta lo que esté registrado aquí:
 * no existe SQL arbitrario introducido por el usuario.
 */
import * as fs from 'node:fs';
import * as path from 'node:path';

export type DecimalPolicy = 'exact' | 'money';

export interface CatalogColumn {
  name: string;
  /** Tipo SQL Server tal como llega del driver (nvar(…), dec(18,2)…) */
  sqlType: string;
  decimal?: DecimalPolicy;
}

export interface CatalogFilter {
  /** Nombre del parámetro en la consulta: @desde, @hasta… */
  param: string;
  label: string;
  type: 'date' | 'int' | 'string';
  required?: boolean;
}

export interface CatalogEntry {
  id: string;
  name: string;
  description: string;
  version: string;
  /** Fichero .sql en electron/main/sql/catalog (empaquetado con la app). */
  sqlFile: string;
  columns: CatalogColumn[];
  filters: CatalogFilter[];
  /** Segundos; 0 = sin timeout (no recomendado). */
  timeoutSeconds: number;
  /** Tamaño de página por defecto del servidor. */
  pageSize: number;
  /** ¿Permite ORDER BY externo sobre columnas declaradas? */
  sortable: boolean;
  origin: {
    /** Nombre de la vista original del respaldo de referencia. */
    view: string;
    /** Nombre de la conexión original del libro Excel (histórico). */
    excelConnection: string;
  };
}

// JS compilado: dist-electron/main/sql/… → el catálogo .sql vive en ./catalog (junto).
// Desarrollo (ts-node/inspección): electron/main/sql/catalog.
const CATALOG_DIR = path.join(__dirname, 'catalog');
const CATALOG_DIR_SRC = path.join(__dirname, '..', '..', '..', 'electron', 'main', 'sql', 'catalog');

function sqlDir(): string {
  return fs.existsSync(CATALOG_DIR) ? CATALOG_DIR : CATALOG_DIR_SRC;
}

/** Carga el SQL autocontenido del catálogo (recursos internos versionados). */
export function loadSql(entry: CatalogEntry): string {
  const f = path.join(sqlDir(), entry.sqlFile);
  return fs.readFileSync(f, 'utf8');
}

/** Metadatos declarativos comunes: importes CUP/CUC son DECIMAL exacto. */
const impCupCuc = (name: string): CatalogColumn => ({
  name, sqlType: 'decimal', decimal: 'exact',
});

export const CATALOG: CatalogEntry[] = [
  {
    id: 'asaldo-ctacentro',
    name: 'Saldos por cuenta y centro de costo',
    description:
      'Saldo/movimiento contable por cuenta, centro de costo, subelemento y partida, mensual (BDCont). ' +
      'Base de los tableros Plan vs Real del libro histórico.',
    version: '1.0.0',
    sqlFile: 'AsaldoCtacentro.sql',
    columns: [
      { name: 'Cuenta', sqlType: 'nvarchar(20)' },
      { name: 'C Costo', sqlType: 'nvarchar(20)' },
      { name: 'Desc C Costo', sqlType: 'nvarchar(120)' },
      { name: 'OP', sqlType: 'nvarchar(120)' },
      { name: 'descripcion', sqlType: 'nvarchar(255)' },
      { name: 'Partida', sqlType: 'nvarchar(20)' },
      { name: 'Cod Subelemento', sqlType: 'nvarchar(20)' },
      { name: 'Desc Subelemento', sqlType: 'nvarchar(255)' },
      { name: 'Moneda', sqlType: 'nvarchar(8)' },
      impCupCuc('Importe'),
      { name: 'Mes', sqlType: 'int' },
      { name: 'Año', sqlType: 'int' },
      { name: 'Mes.', sqlType: 'int' },
      { name: 'Expr1', sqlType: 'nvarchar(255)' },
      { name: 'naturaleza', sqlType: 'nvarchar(20)' },
    ],
    filters: [
      { param: 'anio', label: 'Año', type: 'int' },
      { param: 'mes', label: 'Mes (1-12)', type: 'int' },
      { param: 'cuenta', label: 'Cuenta (prefijo)', type: 'string' },
      { param: 'centro', label: 'Centro de costo', type: 'string' },
    ],
    timeoutSeconds: 120,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.AsaldoCtacentro', excelConnection: 'srvst PacoCabrera AsaldoCtacentro' },
  },
  {
    id: 'a-inv-gasto-ccosto',
    name: 'Consumos y gastos por centro de costo',
    description:
      'Vales de consumo/gasto por centro de costo con partida, subelemento y custodio (BDVales). ' +
      'Equivale al MODO A de la versión WPF.',
    version: '1.0.0',
    sqlFile: 'AInvGastoCCosto.sql',
    columns: [
      { name: 'Cod CC', sqlType: 'nvarchar(20)' },
      { name: 'Desc CC', sqlType: 'nvarchar(120)' },
      { name: 'COD OP', sqlType: 'nvarchar(20)' },
      { name: 'OP', sqlType: 'nvarchar(120)' },
      { name: 'codigo', sqlType: 'nvarchar(20)' },
      { name: 'Desc Producto', sqlType: 'nvarchar(255)' },
      { name: 'fecha', sqlType: 'datetime' },
      impCupCuc('Cantidad'),
      impCupCuc('Importe CUP'),
      impCupCuc('Importe CUC'),
      { name: 'Almacen', sqlType: 'nvarchar(20)' },
      { name: 'numero', sqlType: 'nvarchar(20)' },
      { name: 'Partida', sqlType: 'nvarchar(20)' },
      { name: 'Subelemento', sqlType: 'nvarchar(20)' },
      { name: 'descripcion', sqlType: 'nvarchar(255)' },
      { name: 'Cuenta CUP', sqlType: 'nvarchar(20)' },
      { name: 'Cuenta CUC', sqlType: 'nvarchar(20)' },
      { name: 'Cta Inv CUP', sqlType: 'nvarchar(20)' },
      { name: 'UM', sqlType: 'nvarchar(8)' },
      { name: 'numctrl', sqlType: 'nvarchar(20)' },
      { name: 'Estado', sqlType: 'nvarchar(20)' },
      { name: 'CodCustodio', sqlType: 'nvarchar(20)' },
      { name: 'NomCustodio', sqlType: 'nvarchar(255)' },
      { name: 'ordenv', sqlType: 'int' },
    ],
    filters: [
      { param: 'desde', label: 'Desde (fecha)', type: 'date' },
      { param: 'hasta', label: 'Hasta (fecha)', type: 'date' },
      { param: 'almacen', label: 'Almacén', type: 'string' },
      { param: 'partida', label: 'Partida', type: 'string' },
    ],
    timeoutSeconds: 180,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.AInvGastoCCosto', excelConnection: 'srvst PacoCabrera AInvGastoCCosto' },
  },
  {
    id: 'anon-todo-ad',
    name: 'Nómina completa con acumulados',
    description:
      'Nómina con cobros, tiempo, acumulados por trabajador, cuenta, centro y área (BDNom).',
    version: '1.0.0',
    sqlFile: 'AnonTodoAD.sql',
    columns: [
      { name: 'codigo', sqlType: 'nvarchar(20)' },
      { name: 'nombre', sqlType: 'nvarchar(255)' },
      impCupCuc('A Cobrar'),
      impCupCuc('tiempo'),
      { name: 'CodTipopago', sqlType: 'nvarchar(20)' },
      { name: 'DescTipoPago', sqlType: 'nvarchar(120)' },
      { name: 'sigla', sqlType: 'nvarchar(8)' },
      impCupCuc('tiempoacumulado'),
      impCupCuc('importeAcumulado'),
      { name: 'Mes', sqlType: 'int' },
      { name: 'Año', sqlType: 'int' },
      { name: 'Nomina', sqlType: 'nvarchar(60)' },
      { name: 'Cod CC', sqlType: 'nvarchar(20)' },
      { name: 'Cuenta', sqlType: 'nvarchar(20)' },
      { name: 'OP', sqlType: 'nvarchar(120)' },
      { name: 'Subelemento', sqlType: 'nvarchar(20)' },
      { name: 'DescCentro', sqlType: 'nvarchar(255)' },
      { name: 'CodArea', sqlType: 'nvarchar(20)' },
      { name: 'DescArea', sqlType: 'nvarchar(255)' },
      { name: 'Fecha', sqlType: 'datetime' },
    ],
    filters: [
      { param: 'anio', label: 'Año', type: 'int' },
      { param: 'mes', label: 'Mes', type: 'int' },
      { param: 'codigo', label: 'Código de trabajador', type: 'string' },
    ],
    timeoutSeconds: 180,
    pageSize: 1000,
    sortable: true,
    origin: { view: 'dbo.AnonTodoADconCuenta', excelConnection: 'srvst PacoCabrera AnonTodoAD' },
  },
  {
    id: 'aventas',
    name: 'Ventas (facturación)',
    description:
      'Facturación con producto/servicio, cantidades, precios e importes CUP/CUC, costo y transporte (BDFact).',
    version: '1.0.0',
    sqlFile: 'Aventas.sql',
    columns: [
      { name: 'NumCons', sqlType: 'nvarchar(20)' },
      { name: 'Codigo', sqlType: 'nvarchar(20)' },
      { name: 'Descripcion', sqlType: 'nvarchar(255)' },
      { name: 'UM', sqlType: 'nvarchar(8)' },
      impCupCuc('Cantidad'),
      impCupCuc('PrecioCUC'),
      impCupCuc('PrecioCUP'),
      impCupCuc('ImporteCUC'),
      impCupCuc('ImporteCUP'),
      { name: 'Resumen', sqlType: 'int' },
      { name: 'Estado', sqlType: 'nvarchar(60)' },
      { name: 'codEmpr', sqlType: 'nvarchar(20)' },
      { name: 'nombre', sqlType: 'nvarchar(255)' },
      { name: 'ALMAC', sqlType: 'nvarchar(20)' },
      { name: 'fecha', sqlType: 'datetime' },
      { name: 'CtaCUP', sqlType: 'nvarchar(20)' },
      impCupCuc('PCostoCUP'),
      impCupCuc('ImpteCtoCUP'),
      impCupCuc('PCostoCUC'),
      impCupCuc('ImpteCtoCUC'),
      { name: 'clavenivel', sqlType: 'nvarchar(20)' },
      { name: 'observacion', sqlType: 'nvarchar(255)' },
      { name: 'Contrato', sqlType: 'nvarchar(255)' },
      { name: 'nombretrans', sqlType: 'nvarchar(255)' },
      { name: 'chapa', sqlType: 'nvarchar(20)' },
      { name: 'licenciatrans', sqlType: 'nvarchar(20)' },
      { name: 'citrans', sqlType: 'nvarchar(20)' },
    ],
    filters: [
      { param: 'desde', label: 'Desde (fecha)', type: 'date' },
      { param: 'hasta', label: 'Hasta (fecha)', type: 'date' },
      { param: 'almacen', label: 'Almacén', type: 'string' },
    ],
    timeoutSeconds: 180,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.Aventas', excelConnection: 'srvst PacoCabrera Aventas' },
  },
  {
    id: 'aacta-conc-producc',
    name: 'Actas de conciliación de producción',
    description: 'Actas con cantidades y precios costo/venta CUP-CUC por almacén y pedido (BDActa).',
    version: '1.0.0',
    sqlFile: 'AactaConcProducc1.sql',
    columns: [
      { name: 'CodAlm', sqlType: 'nvarchar(20)' },
      { name: 'NomAlm', sqlType: 'nvarchar(120)' },
      { name: 'fecha', sqlType: 'datetime' },
      { name: 'numero', sqlType: 'nvarchar(20)' },
      { name: 'Pedido', sqlType: 'nvarchar(20)' },
      { name: 'Acta', sqlType: 'nvarchar(20)' },
      { name: 'codigo', sqlType: 'nvarchar(20)' },
      { name: 'descripcion', sqlType: 'nvarchar(255)' },
      { name: 'clave', sqlType: 'nvarchar(8)' },
      impCupCuc('cant'),
      impCupCuc('PcCUP'),
      impCupCuc('impCUP'),
      impCupCuc('PcCUC'),
      impCupCuc('impCUC'),
      impCupCuc('PvCUP'),
      impCupCuc('ImpVcup'),
      impCupCuc('ImpVcuc'),
      { name: 'CodAlm1', sqlType: 'nvarchar(20)' },
      { name: 'NomAlm1', sqlType: 'nvarchar(120)' },
      { name: 'Destino', sqlType: 'nvarchar(20)' },
      { name: 'CC', sqlType: 'nvarchar(20)' },
      { name: 'DescCC', sqlType: 'nvarchar(120)' },
      { name: 'Concepto', sqlType: 'nvarchar(20)' },
      { name: 'DescConcepto', sqlType: 'nvarchar(120)' },
      { name: 'TipoDocto', sqlType: 'nvarchar(60)' },
    ],
    filters: [
      { param: 'desde', label: 'Desde (fecha)', type: 'date' },
      { param: 'hasta', label: 'Hasta (fecha)', type: 'date' },
      { param: 'almacen', label: 'Almacén', type: 'string' },
    ],
    timeoutSeconds: 180,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.AactaConcProducc', excelConnection: 'srvst PacoCabrera AactaConcProducc1' },
  },
  {
    id: 'afzas-80000',
    name: 'Fuerzas de trabajo 80000',
    description: 'Movimientos de fuerza de trabajo (fondos 80000): anticipos, liquidaciones y dietas (BDFinan).',
    version: '1.0.0',
    sqlFile: 'Afzas80000.sql',
    columns: [
      { name: 'Cuenta', sqlType: 'nvarchar(20)' },
      { name: 'Cod CC', sqlType: 'nvarchar(20)' },
      { name: 'Desc CC', sqlType: 'nvarchar(120)' },
      { name: 'OP', sqlType: 'nvarchar(120)' },
      { name: 'descripcion', sqlType: 'nvarchar(255)' },
      { name: 'Partida', sqlType: 'nvarchar(20)' },
      { name: 'Subelemento', sqlType: 'nvarchar(20)' },
      { name: 'Moneda', sqlType: 'nvarchar(8)' },
      impCupCuc('Importe'),
      { name: 'Mes', sqlType: 'int' },
      { name: 'Año', sqlType: 'int' },
      { name: 'Mes.', sqlType: 'int' },
      { name: 'Expr1', sqlType: 'nvarchar(255)' },
      { name: 'naturaleza', sqlType: 'nvarchar(20)' },
      { name: 'Tipo', sqlType: 'nvarchar(20)' },
      { name: 'fecha', sqlType: 'datetime' },
      { name: 'entidad', sqlType: 'nvarchar(255)' },
      { name: 'Banco', sqlType: 'nvarchar(20)' },
      { name: 'NoCheque', sqlType: 'nvarchar(20)' },
      { name: 'Documento', sqlType: 'nvarchar(20)' },
      { name: 'Estado', sqlType: 'nvarchar(60)' },
      { name: 'Dias', sqlType: 'int' },
    ],
    filters: [
      { param: 'anio', label: 'Año', type: 'int' },
      { param: 'mes', label: 'Mes', type: 'int' },
      { param: 'cuenta', label: 'Cuenta (prefijo)', type: 'string' },
    ],
    timeoutSeconds: 180,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.Afzas80000', excelConnection: 'srvst PacoCabrera Afzas80000' },
  },
  {
    id: 'acompras',
    name: 'Compras (entradas)',
    description: 'Compras con proveedor, factura, cantidades e importes CUP/CUC y cuentas (BDEntrada).',
    version: '1.0.0',
    sqlFile: 'Acompras.sql',
    columns: [
      { name: 'codAlmacen', sqlType: 'nvarchar(20)' },
      { name: 'NombAlmacen', sqlType: 'nvarchar(120)' },
      { name: 'NroDoc', sqlType: 'nvarchar(20)' },
      { name: 'factura', sqlType: 'nvarchar(20)' },
      impCupCuc('ImptefactCUP'),
      impCupCuc('ImptefactCUC'),
      { name: 'CodProducto', sqlType: 'nvarchar(20)' },
      { name: 'NombreProducto', sqlType: 'nvarchar(255)' },
      { name: 'UM', sqlType: 'nvarchar(8)' },
      impCupCuc('Cantidad'),
      impCupCuc('ImporteCUP'),
      impCupCuc('ImporteCUC'),
      { name: 'CodTipoDoc', sqlType: 'nvarchar(20)' },
      { name: 'TipoDoc', sqlType: 'nvarchar(120)' },
      { name: 'EstadoDoc', sqlType: 'nvarchar(60)' },
      { name: 'CodEntidad', sqlType: 'nvarchar(20)' },
      { name: 'NombEntidad', sqlType: 'nvarchar(255)' },
      { name: 'CtaCUP', sqlType: 'nvarchar(20)' },
      { name: 'CtaCUC', sqlType: 'nvarchar(20)' },
      { name: 'CtaObligCUP', sqlType: 'nvarchar(20)' },
      { name: 'CtaObligCUC', sqlType: 'nvarchar(20)' },
      { name: 'fecha', sqlType: 'datetime' },
      { name: 'Mes', sqlType: 'int' },
      { name: 'Año', sqlType: 'int' },
    ],
    filters: [
      { param: 'desde', label: 'Desde (fecha)', type: 'date' },
      { param: 'hasta', label: 'Hasta (fecha)', type: 'date' },
      { param: 'almacen', label: 'Almacén', type: 'string' },
    ],
    timeoutSeconds: 120,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.Acompras', excelConnection: 'srvst PacoCabrera Acompras' },
  },
  {
    id: 'adisponta',
    name: 'Existencias disponibles por almacén',
    description: 'Existencia, reservada y disponible por producto y almacén con importes CUP/CUC (BDExist).',
    version: '1.0.0',
    sqlFile: 'ADisponta.sql',
    columns: [
      { name: 'CodAlm', sqlType: 'nvarchar(20)' },
      { name: 'NombAlm', sqlType: 'nvarchar(120)' },
      { name: 'codigo', sqlType: 'nvarchar(20)' },
      { name: 'descripcion', sqlType: 'nvarchar(255)' },
      { name: 'UM', sqlType: 'nvarchar(8)' },
      { name: 'CtaCUP', sqlType: 'nvarchar(20)' },
      { name: 'CtaCUC', sqlType: 'nvarchar(20)' },
      impCupCuc('Existencia'),
      impCupCuc('Reservada'),
      impCupCuc('Disponible'),
      impCupCuc('Precio CUP'),
      impCupCuc('ImpteCUP'),
      impCupCuc('Precio CUC'),
      impCupCuc('ImpteCUC'),
    ],
    filters: [{ param: 'almacen', label: 'Almacén', type: 'string' }],
    timeoutSeconds: 120,
    pageSize: 500,
    sortable: true,
    origin: { view: 'dbo.ADisponta', excelConnection: 'srvst PacoCabrera ADisponta' },
  },
];

export function findById(id: string): CatalogEntry | undefined {
  return CATALOG.find((c) => c.id === id);
}

/** Nombres de columnas ordenables: SOLO columnas declaradas (bloquea inyección). */
export function sortableColumns(entry: CatalogEntry): string[] {
  return entry.columns.map((c) => c.name);
}
