/**
 * Vitest — Pruebas del SQL del catálogo, seguridad y utilidades.
 * Se ejecutan en Windows CI (y localmente en Linux sin conexión).
 */
import { describe, expect, it } from 'vitest';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { sqlGuard, safeOrderColumn, safePaging } from '../electron/main/security/sql-guard';

const CATALOG_DIR = path.join(__dirname, '..', 'electron', 'main', 'sql', 'catalog');
const OCHO = ['AactaConcProducc1', 'Acompras', 'ADisponta', 'Afzas80000',
  'AInvGastoCCosto', 'AnonTodoAD', 'AsaldoCtacentro', 'Aventas'];

describe('Catálogo SQL (requisito central de la misión §4)', () => {
  it('existen los 8 ficheros SQL del catálogo', () => {
    for (const n of OCHO) {
      expect(fs.existsSync(path.join(CATALOG_DIR, `${n}.sql`)), `${n}.sql`).toBe(true);
    }
  });

  it('cada SQL es un WITH…cte_resultado autocontenido (SELECT * FROM cte_resultado final)', () => {
    for (const n of OCHO) {
      const s = fs.readFileSync(path.join(CATALOG_DIR, `${n}.sql`), 'utf8');
      expect(s.trim().match(/SELECT\s+\*\s+FROM\s+cte_resultado\s*;?\s*$/i), `${n}: termina en cte_resultado`).toBeTruthy();
    }
  });

  it('NINGUNA referencia a vistas dbo.* (solo tablas físicas y ctes)', () => {
    for (const n of OCHO) {
      const s = fs.readFileSync(path.join(CATALOG_DIR, `${n}.sql`), 'utf8')
        .replace(/--[^\n]*/g, '')                       // comentarios fuera
        .replace(/\b(cte_[A-Za-z_0-9]+)\b/g, 'CTE');      // CTEs fuera
      const vistas = s.match(/\bdbo\.[A-Z][A-Za-z_0-9\-]*\b/g) ?? [];
      // Las tablas físicas VERSAT empiezan por minúscula (gen_, inv_, con_, fac_, fin_,
      // cos_, nom_) o Fac_/Fin_ capitales: las vistas históricas A* ya no deben existir.
      const historicas = vistas.filter((v) => /^dbo\.(A[a-z]|A[A-Z])/.test(v)
        && !/^dbo\.(Fac_|Fin_)/.test(v));
      expect(historicas, `${n}: referencias a vistas A* → ${historicas.join(',')}`).toHaveLength(0);
    }
  });

  it('cero referencias a la base del desarrollador (PacoCabrera) en el SQL', () => {
    for (const n of OCHO) {
      const s = fs.readFileSync(path.join(CATALOG_DIR, `${n}.sql`), 'utf8')
        .replace(/--[^\n]*/g, '');
      expect(s.toUpperCase(), `${n}: contiene PacoCabrera`).not.toContain('PACOCABRERA');
    }
  });

  it('sqlGuard acepta el SQL del catálogo (SELECT puro)', () => {
    for (const n of OCHO) {
      const s = fs.readFileSync(path.join(CATALOG_DIR, `${n}.sql`), 'utf8');
      expect(sqlGuard(s).ok, `${n}: violations=${sqlGuard(s).violations}`).toBe(true);
    }
  });
});

describe('sqlGuard (solo lectura, defensa en profundidad)', () => {
  it('rechaza DML/DDL', () => {
    expect(sqlGuard('DELETE FROM dbo.x').ok).toBe(false);
    expect(sqlGuard('update dbo.x set a=1').ok).toBe(false);
    expect(sqlGuard('DROP TABLE t').ok).toBe(false);
    expect(sqlGuard('EXEC sp_executesql @s').ok).toBe(false);
    expect(sqlGuard("SELECT 'insert into x' AS literal").ok).toBe(true);   // literal ≠ palabra clave activa
  });
  it('los comentarios no cuentan', () => {
    expect(sqlGuard('-- drop table x\nSELECT 1 AS a').ok).toBe(true);
  });
});

describe('Orden y paginación saneados', () => {
  it('ORDER BY solo con columnas declaradas', () => {
    const allowed = ['Importe', 'Cuenta'];
    expect(safeOrderColumn('Importe', allowed)).toBe('Importe');
    expect(safeOrderColumn('x; DROP TABLE t', allowed)).toBeNull();
  });
  it('paging acotado', () => {
    expect(safePaging(0, 0)).toEqual({ page: 1, pageSize: 500 });
    expect(safePaging(2, 999999)).toEqual({ page: 2, pageSize: 5000 });
    expect(safePaging(-5, 10)).toEqual({ page: 1, pageSize: 10 });
  });
});

describe('Precisión decimal (requisito §8)', () => {
  it('Decimal.js: sumas de importes sin deriva de float', async () => {
    const Decimal = (await import('decimal.js')).default;
    // El clásico 0.1+0.2 en float falla; Decimal exacto no.
    const d = new Decimal('0.1').plus(new Decimal('0.2'));
    expect(d.toString()).toBe('0.3');
    expect(0.1 + 0.2).not.toBe(0.3);
    // Importes contables reales:
    const importes = ['1935307.46', '278981.72', '56.48', '0.02'];
    let s = new Decimal('0');
    for (const v of importes) s = s.plus(new Decimal(v));
    expect(s.toString()).toBe('2214345.68');
  });
});
