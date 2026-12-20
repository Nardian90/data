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
      { name: "Cuenta", sqlType: 'varchar(50)' },
      { name: "C Costo", sqlType: 'varchar(50)' },
      { name: "Desc C Costo", sqlType: 'varchar(255)' },
      { name: "OP", sqlType: 'varchar(25)' },
      { name: "descripcion", sqlType: 'varchar(255)' },
      { name: "Partida", sqlType: 'varchar(50)' },
      { name: "Cod Subelemento", sqlType: 'varchar(50)' },
      { name: "Desc Subelemento", sqlType: 'varchar(255)' },
      { name: "Moneda", sqlType: 'nvarchar(3)' },
      { name: "Importe", sqlType: 'numeric(38,2)', decimal: 'exact' },
      { name: "Mes", sqlType: 'nvarchar(30)' },
      { name: "Año", sqlType: 'nvarchar(30)' },
      { name: "Mes.", sqlType: 'int' },
      { name: "Expr1", sqlType: 'varchar(255)' },
      { name: "naturaleza", sqlType: 'smallint(1)' },
    ],
    filters: [
      { param: 'anio', label: 'Año', type: 'int' },
      { param: 'mes', label: 'Mes numérico (1-12)', type: 'int' },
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
      { name: "Cod CC", sqlType: 'varchar(50)' },
      { name: "Desc CC", sqlType: 'varchar(255)' },
      { name: "COD OP", sqlType: 'varchar(25)' },
      { name: "OP", sqlType: 'varchar(255)' },
      { name: "codigo", sqlType: 'varchar(50)' },
      { name: "Desc Producto", sqlType: 'varchar(400)' },
      { name: "fecha", sqlType: 'smalldatetime' },
      { name: "Cantidad", sqlType: 'numeric(31,4)', decimal: 'exact' },
      { name: "Importe CUP", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "Importe CUC", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "Almacen", sqlType: 'nvarchar(6)' },
      { name: "numero", sqlType: 'int' },
      { name: "Partida", sqlType: 'varchar(50)' },
      { name: "Subelemento", sqlType: 'varchar(50)' },
      { name: "descripcion", sqlType: 'varchar(255)' },
      { name: "Cuenta CUP", sqlType: 'varchar(50)' },
      { name: "Cuenta CUC", sqlType: 'varchar(50)' },
      { name: "Cta Inv CUP", sqlType: 'varchar(50)' },
      { name: "UM", sqlType: 'char(3)' },
      { name: "numctrl", sqlType: 'varchar(50)' },
      { name: "Estado", sqlType: 'char(10)' },
      { name: "CodCustodio", sqlType: 'varchar(30)' },
      { name: "NomCustodio", sqlType: 'nvarchar(150)' },
      { name: "ordenv", sqlType: 'char(25)' },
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
      { name: "codigo", sqlType: 'nvarchar(6)' },
      { name: "nombre", sqlType: 'nvarchar(252)' },
      { name: "A Cobrar", sqlType: 'numeric(38,2)', decimal: 'exact' },
      { name: "tiempo", sqlType: 'numeric(18,3)', decimal: 'exact' },
      { name: "CodTipopago", sqlType: 'varchar(4)' },
      { name: "DescTipoPago", sqlType: 'varchar(60)' },
      { name: "sigla", sqlType: 'nvarchar(3)' },
      { name: "tiempoacumulado", sqlType: 'numeric(18,6)', decimal: 'exact' },
      { name: "importeAcumulado", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "Mes", sqlType: 'int' },
      { name: "Año", sqlType: 'int' },
      { name: "idmoneda", sqlType: 'int' },
      { name: "Nomina", sqlType: 'varchar(5)' },
      { name: "Cuenta", sqlType: 'varchar(50)' },
      { name: "OP", sqlType: 'varchar(50)' },
      { name: "Subelemento", sqlType: 'varchar(50)' },
      { name: "DescCentro", sqlType: 'varchar(255)' },
      { name: "CodArea", sqlType: 'varchar(50)' },
      { name: "DescArea", sqlType: 'varchar(255)' },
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
      { name: "NumCons", sqlType: 'varchar(30)' },
      { name: "Codigo", sqlType: 'varchar(50)' },
      { name: "Descripcion", sqlType: 'varchar(400)' },
      { name: "UM", sqlType: 'char(3)' },
      { name: "Cantidad", sqlType: 'numeric(18,4)', decimal: 'exact' },
      { name: "PrecioCUC", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "PrecioCUP", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "ImporteCUC", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "ImporteCUP", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "Resumen", sqlType: 'bit(0)' },
      { name: "Estado", sqlType: 'varchar(50)' },
      { name: "codEmpr", sqlType: 'nvarchar(11)' },
      { name: "nombre", sqlType: 'nvarchar(150)' },
      { name: "ALMAC", sqlType: 'nvarchar(4)' },
      { name: "fecha", sqlType: 'smalldatetime' },
      { name: "CtaCUP", sqlType: 'varchar(50)' },
      { name: "PCostoCUP", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "ImpteCtoCUP", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "PCostoCUC", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "ImpteCtoCUC", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "clavenivel", sqlType: 'varchar(25)' },
      { name: "observacion", sqlType: 'varchar(2005)' },
      { name: "Contrato", sqlType: 'varchar(100)' },
      { name: "nombretrans", sqlType: 'varchar(40)' },
      { name: "chapa", sqlType: 'varchar(40)' },
      { name: "licenciatrans", sqlType: 'varchar(15)' },
      { name: "citrans", sqlType: 'varchar(11)' },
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
      { name: "CodAlm", sqlType: 'nvarchar(4)' },
      { name: "NomAlm", sqlType: 'nvarchar(30)' },
      { name: "fecha", sqlType: 'smalldatetime' },
      { name: "numero", sqlType: 'int' },
      { name: "Pedido", sqlType: 'char(5)' },
      { name: "Acta", sqlType: 'varchar(50)' },
      { name: "codigo", sqlType: 'varchar(50)' },
      { name: "descripcion", sqlType: 'varchar(100)' },
      { name: "clave", sqlType: 'char(3)' },
      { name: "cant", sqlType: 'numeric(29,4)', decimal: 'exact' },
      { name: "PcCUP", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "impCUP", sqlType: 'numeric(29,2)', decimal: 'exact' },
      { name: "PcCUC", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "impCUC", sqlType: 'numeric(29,2)', decimal: 'exact' },
      { name: "PvCUP", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "ImpVcup", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "PvCUC", sqlType: 'numeric(18,7)', decimal: 'exact' },
      { name: "ImpVcuc", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "Cod concepto", sqlType: 'varchar(4)' },
      { name: "Concepto", sqlType: 'varchar(100)' },
      { name: "CodCentroC", sqlType: 'varchar(50)' },
      { name: "DesCCosto", sqlType: 'varchar(255)' },
      { name: "clavenivel", sqlType: 'varchar(25)' },
      { name: "DesClaveNivel", sqlType: 'varchar(255)' },
      { name: "iddocumento", sqlType: 'int' },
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
      { name: "Cuenta", sqlType: 'varchar(50)' },
      { name: "Cod CC", sqlType: 'varchar(50)' },
      { name: "Desc CC", sqlType: 'varchar(255)' },
      { name: "OP", sqlType: 'varchar(25)' },
      { name: "Desc OP", sqlType: 'varchar(255)' },
      { name: "nrodoc", sqlType: 'varchar(15)' },
      { name: "descripcion", sqlType: 'varchar(7950)' },
      { name: "fechaemision", sqlType: 'smalldatetime' },
      { name: "fechaprocesam", sqlType: 'smalldatetime' },
      { name: "Cod Entidad", sqlType: 'nvarchar(11)' },
      { name: "Nombre Entidad", sqlType: 'nvarchar(150)' },
      { name: "Cod Trabajador", sqlType: 'nvarchar(6)' },
      { name: "Nombre trabajador", sqlType: 'nvarchar(252)' },
      { name: "Partida", sqlType: 'varchar(50)' },
      { name: "Cod Subelem", sqlType: 'varchar(50)' },
      { name: "Desc Subelem", sqlType: 'varchar(255)' },
      { name: "Importe", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "MONEDA", sqlType: 'varchar(3)' },
      { name: "Fecha Operación", sqlType: 'smalldatetime' },
      { name: "Estado Dcto", sqlType: 'varchar(30)' },
      { name: "T Dcto", sqlType: 'varchar(50)' },
      { name: "idoperacion", sqlType: 'int' },
    ],
    filters: [
      { param: 'desde', label: 'Procesado desde', type: 'date' },
      { param: 'hasta', label: 'Procesado hasta', type: 'date' },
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
      { name: "codAlmacen", sqlType: 'nvarchar(4)' },
      { name: "NombAlmacen", sqlType: 'nvarchar(30)' },
      { name: "NroDoc", sqlType: 'int' },
      { name: "factura", sqlType: 'varchar(50)' },
      { name: "ImptefactCUP", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "ImptefactCUC", sqlType: 'numeric(18,2)', decimal: 'exact' },
      { name: "CodProducto", sqlType: 'varchar(50)' },
      { name: "NombreProducto", sqlType: 'varchar(100)' },
      { name: "UM", sqlType: 'char(3)' },
      { name: "Cantidad", sqlType: 'numeric(29,4)', decimal: 'exact' },
      { name: "ImporteCUP", sqlType: 'numeric(29,2)', decimal: 'exact' },
      { name: "ImporteCUC", sqlType: 'numeric(29,2)', decimal: 'exact' },
      { name: "CodTipoDoc", sqlType: 'varchar(4)' },
      { name: "TipoDoc", sqlType: 'varchar(100)' },
      { name: "EstadoDoc", sqlType: 'char(10)' },
      { name: "CodEntidad", sqlType: 'nvarchar(11)' },
      { name: "NombEntidad", sqlType: 'nvarchar(150)' },
      { name: "CtaCUP", sqlType: 'varchar(50)' },
      { name: "CtaCUC", sqlType: 'varchar(50)' },
      { name: "CtaObligCUP", sqlType: 'varchar(50)' },
      { name: "CtaObligCUC", sqlType: 'varchar(50)' },
      { name: "fecha", sqlType: 'smalldatetime' },
      { name: "Mes", sqlType: 'int' },
      { name: "Año", sqlType: 'int' },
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
      { name: "CodAlm", sqlType: 'nvarchar(4)' },
      { name: "NombAlm", sqlType: 'nvarchar(30)' },
      { name: "codigo", sqlType: 'varchar(50)' },
      { name: "descripcion", sqlType: 'varchar(400)' },
      { name: "UM", sqlType: 'char(3)' },
      { name: "CtaCUP", sqlType: 'varchar(50)' },
      { name: "CtaCUC", sqlType: 'varchar(50)' },
      { name: "Existencia", sqlType: 'numeric(38,4)', decimal: 'exact' },
      { name: "Reservada", sqlType: 'numeric(38,4)', decimal: 'exact' },
      { name: "Disponible", sqlType: 'numeric(38,4)', decimal: 'exact' },
      { name: "Precio CUP", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "ImpteCUP", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "Precio CUC", sqlType: 'numeric(38,6)', decimal: 'exact' },
      { name: "ImpteCUC", sqlType: 'numeric(38,6)', decimal: 'exact' },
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
