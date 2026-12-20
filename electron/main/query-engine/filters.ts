/**
 * DataExtractor — Filtros declarativos para el envoltorio de cte_resultado.
 *
 * Cada filtro del catálogo declara sobre QUÉ columna de salida aplica y cómo
 * (rango de fechas, igualdad entera, prefijo de texto). El motor construye
 * el WHERE con parámetros tipados (@desde, @hasta…): jamás concatena valores.
 */
import { CatalogEntry } from '../sql/catalog-registry';

export interface QueryFilterValues {
  [param: string]: string | number | null | undefined;
}

/** Columna de salida sobre la que aplica un parámetro, por id de consulta. */
const FILTER_COLUMNS: Record<string, Record<string, string>> = {
  'asaldo-ctacentro': {
    anio: 'Año', mes: 'Mes', cuenta: 'Cuenta', centro: 'C Costo',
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
    anio: 'Año', mes: 'Mes', cuenta: 'Cuenta',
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

/** WHERE con parámetros bind; valida que la columna exista en la salida. */
export function filterClause(entry: CatalogEntry, values: QueryFilterValues): string {
  const cols = FILTER_COLUMNS[entry.id] ?? {};
  const outCols = new Set(entry.columns.map((c) => c.name));
  const parts: string[] = [];
  for (const f of entry.filters) {
    const v = values[f.param];
    if (v === undefined || v === null || v === '') continue;
    const col = cols[f.param];
    if (!col || !outCols.has(col)) continue;      // no declarado: ignorado (fail-closed)
    const range = DATE_RANGE[f.param];
    if (f.type === 'date' && range === 'from') parts.push(`[${col}] >= @${f.param}`);
    else if (f.type === 'date' && range === 'to') parts.push(`[${col}] < DATEADD(day, 1, @${f.param})`);
    else if (f.type === 'int') parts.push(`[${col}] = @${f.param}`);
    else parts.push(`[${col}] LIKE @${f.param} + '%'`);
  }
  return parts.join(' AND ');
}
