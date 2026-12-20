/**
 * DataExtractor — Filtros declarativos para el envoltorio de cte_resultado.
 *
 * Cada filtro del catálogo declara sobre QUÉ columna de salida aplica y cómo
 * (rango de fechas, igualdad entera, prefijo de texto). El motor construye
 * el WHERE con parámetros tipados (@desde, @hasta…): jamás concatena valores.
 */
import sql from 'mssql';
import { CatalogEntry } from '../sql/catalog-registry';

export interface QueryFilterValues {
  [param: string]: string | number | null | undefined;
}

/** Columna de salida sobre la que aplica un parámetro, por id de consulta.
 * Fuente: sys.columns del laboratorio (tests/fixtures/esquemas_reales.json). */
const FILTER_COLUMNS: Record<string, Record<string, string>> = {
  'asaldo-ctacentro': {
    // Mes es texto (nombre del período); el mes NUMÉRICO es [Mes.] = MONTH(fecha).
    anio: 'Año', mes: 'Mes.', cuenta: 'Cuenta', centro: 'C Costo',
  },
  'a-inv-gasto-ccosto': {
    desde: 'fecha', hasta: 'fecha', almacen: 'Almacen', partida: 'Partida',
  },
  'anon-todo-ad': {
    anio: 'Año', mes: 'Mes', codigo: 'codigo',
  },
  'aventas': {
    desde: 'fecha', hasta: 'fecha', almacen: 'ALMAC',
  },
  'aacta-conc-producc': {
    desde: 'fecha', hasta: 'fecha', almacen: 'CodAlm',
  },
  'afzas-80000': {
    // Sin columnas Mes/Año: filtrar por fechas de procesamiento (reales en el esquema).
    desde: 'fechaprocesam', hasta: 'fechaprocesam', cuenta: 'Cuenta',
  },
  'acompras': {
    desde: 'fecha', hasta: 'fecha', almacen: 'codAlmacen',
  },
  'adisponta': {
    almacen: 'CodAlm',
  },
};

const DATE_RANGE: Record<string, 'from' | 'to' | 'none'> = {
  desde: 'from', hasta: 'to',
};

/**
 * WHERE con parámetros bind. REGLA B7: si el usuario solicitó un filtro con
 * valor pero la consulta NO tiene mapeo válido hacia una columna real, se
 * lanza un error explícito — nunca se ignora en silencio (eso ejecutaría una
 * consulta SIN el filtro pedido y devolvería datos de más).
 */
export function filterClause(entry: CatalogEntry, values: QueryFilterValues): string {
  const cols = FILTER_COLUMNS[entry.id] ?? {};
  const outCols = new Set(entry.columns.map((c) => c.name));
  const declarados = new Set(entry.filters.map((f) => f.param));
  const parts: string[] = [];
  // B7: un valor cuyo parámetro NO está declarado para esta consulta también es un
  // error explícito (evita creer que se filtró cuando el motor lo ignoró).
  for (const k of Object.keys(values)) {
    const v = values[k];
    if (v === undefined || v === null || v === '') continue;
    if (!declarados.has(k)) {
      throw new Error(
        `El filtro «${k}» no pertenece a la consulta «${entry.name}». ` +
        'Revise los filtros disponibles en el catálogo.',
      );
    }
  }
  for (const f of entry.filters) {
    const v = values[f.param];
    if (v === undefined || v === null || v === '') continue;
    const col = cols[f.param];
    if (!col) {
      throw new Error(
        `El filtro «${f.label}» no está disponible para la consulta «${entry.name}». ` +
        'Consulte el catálogo para ver los filtros admitidos.',
      );
    }
    if (!outCols.has(col)) {
      throw new Error(
        `Error interno: el filtro «${f.label}» apunta a la columna «${col}», ` +
        `que la consulta «${entry.name}» no devuelve. Repórtelo como defecto.`,
      );
    }
    const range = DATE_RANGE[f.param];
    if (f.type === 'date' && range === 'from') parts.push(`[${col}] >= @${f.param}`);
    else if (f.type === 'date' && range === 'to') parts.push(`[${col}] < DATEADD(day, 1, @${f.param})`);
    else if (f.type === 'int') parts.push(`[${col}] = @${f.param}`);
    else parts.push(`[${col}] LIKE @${f.param} + '%'`);
  }
  return parts.join(' AND ');
}

/** Bindea los valores de filtro al Request con el tipo correcto (nunca concatenación). */
export function bindParams(req: sql.Request, entry: CatalogEntry, values: QueryFilterValues): void {
  for (const f of entry.filters) {
    const v = values[f.param];
    if (v === undefined || v === null || v === '') {
      continue; // filtro opcional no aplicado
    }
    if (f.type === 'date') {
      const d = new Date(String(v));
      if (Number.isNaN(d.getTime())) throw new Error(`Filtro ${f.label}: fecha inválida`);
      req.input(f.param, sql.Date, d);
    } else if (f.type === 'int') {
      if (!/^-?\d+$/.test(String(v))) throw new Error(`Filtro ${f.label}: entero inválido`);
      req.input(f.param, sql.Int, Number(v));
    } else {
      req.input(f.param, sql.NVarChar(200), String(v));
    }
  }
}
