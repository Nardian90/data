/**
 * DataExtractor — Seguridad de consultas (solo lectura, verificación previa).
 *
 * El catálogo es SELECT puro por construcción; sqlGuard verifica el SQL del
 * catálogo (y cualquier SQL interno) ANTES de ejecutarlo y rechaza lotes con
 * DML/DDL. Esto es una capa de defensa EN PROFUNDIDAD: la garantía real es la
 * cuenta de solo lectura de la base de datos (documentada en README).
 */
const FORBIDDEN = [
  /\binsert\b/i, /\bupdate\b/i, /\bdelete\b/i, /\bmerge\b/i,
  /\bdrop\b/i, /\balter\b/i, /\bcreate\b/i, /\btruncate\b/i,
  /\bexec\b/i, /\bexecute\b/i, /\bsp_executesql\b/i, /\bxp_cmdshell\b/i,
  /\bshutdown\b/i, /\bopenrowset\b/i, /\bopendatasource\b/i,
];

export interface GuardResult {
  ok: boolean;
  violations: string[];
}

/** Comprueba UN lote SQL (sin comentarios ni literales) contra la lista. */
export function sqlGuard(sqlText: string): GuardResult {
  // 1) quitar comentarios
  let s = sqlText.replace(/--[^\n]*/g, ' ').replace(/\/\*[\s\S]*?\*\//g, ' ');
  // 2) quitar literales de cadena (evita falsos positivos tipo 'DROP TABLE' en un texto)
  s = s.replace(/'(?:[^']|'')*'/g, "''");
  // 3) quitar corchetes-identificador para normalizar
  const found: string[] = [];
  for (const re of FORBIDDEN) {
    const m = s.match(re);
    if (m) found.push(m[0].toUpperCase());
  }
  return { ok: found.length === 0, violations: [...new Set(found)] };
}

/** Identificadores de columnas permitidos para ORDER BY (anti-inyección). */
export function safeOrderColumn(column: string, allowed: string[]): string | null {
  return allowed.includes(column) ? column : null;
}

/** Números de página/size saneados. */
export function safePaging(page: unknown, pageSize: unknown, maxPageSize = 5000): { page: number; pageSize: number } {
  const p = Math.max(1, Number(page) || 1);
  const sz = Math.max(1, Math.min(Number(pageSize) || 500, maxPageSize));
  return { page: p, pageSize: sz };
}
