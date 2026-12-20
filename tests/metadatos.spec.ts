/**
 * ELECTRON-002 — Tests de coherencia del catálogo contra esquemas REALES.
 *
 * El fixture tests/fixtures/esquemas_reales.json se volcó de sys.columns
 * del laboratorio (respaldo de referencia restaurado). Si el registry y el
 * SQL divergen del esquema real, este test lo detecta (B1, Fase F).
 */
import { describe, expect, it } from 'vitest';
import * as fs from 'node:fs';
import * as path from 'node:path';
import { CATALOG, findById } from '../electron/main/sql/catalog-registry';
import { filterClause } from '../electron/main/query-engine/filters';

const esquemas: Record<string, Array<{ name: string; tipo: string; scale: number }>> =
  JSON.parse(fs.readFileSync(path.join(__dirname, 'fixtures', 'esquemas_reales.json'), 'utf8'));

const VISTA_POR_ID: Record<string, string> = {
  'asaldo-ctacentro': 'AsaldoCtacentro',
  'a-inv-gasto-ccosto': 'AInvGastoCCosto',
  'anon-todo-ad': 'AnonTodoADconCuenta',
  'aventas': 'Aventas',
  'aacta-conc-producc': 'AactaConcProducc',
  'afzas-80000': 'Afzas80000',
  'acompras': 'Acompras',
  'adisponta': 'ADisponta',
};

describe('B1/F — metadatos del catálogo = esquemas reales (sys.columns)', () => {
  it('las 8 entradas tienen el MISMO número de columnas que el esquema real', () => {
    for (const [id, vista] of Object.entries(VISTA_POR_ID)) {
      const e = findById(id)!;
      expect(e, id).toBeTruthy();
      expect(e.columns.length, `${id}: ${e.columns.length} declaradas vs ${esquemas[vista].length} reales`)
        .toBe(esquemas[vista].length);
    }
  });

  it('nombres Y orden de columnas idénticos al esquema real', () => {
    for (const [id, vista] of Object.entries(VISTA_POR_ID)) {
      const declaradas = findById(id)!.columns.map((c) => c.name);
      const reales = esquemas[vista].map((c) => c.name);
      expect(declaradas, id).toEqual(reales);
    }
  });

  it('columnas con escala decimal > 0 marcadas como exact y los tipos coinciden', () => {
    for (const [id, vista] of Object.entries(VISTA_POR_ID)) {
      const e = findById(id)!;
      esquemas[vista].forEach((real, i) => {
        const decl = e.columns[i];
        if (real.tipo === 'numeric' || real.tipo === 'decimal') {
          expect(decl.sqlType, `${id}/${real.name}`).toContain('numeric');
          if (real.scale > 0) {
            expect(decl.decimal, `${id}/${real.name} (scale=${real.scale}) debe ser exact`).toBe('exact');
          }
        }
      });
    }
  });

  it('los filtros declarados mapean a columnas que la consulta devuelve (B7)', () => {
    // filterClause lanza con valores si el mapeo no existe; con mapping válido devuelve WHERE.
    for (const e of CATALOG) {
      for (const f of e.filters) {
        const ejemplo: Record<string, string> = {};
        // valores de ejemplo válidos por tipo
        ejemplo[f.param] = f.type === 'date' ? '2026-01-01' : f.type === 'int' ? '1' : 'x';
        // NO debe lanzar (mapeo válido a columna devuelta)
        const where = filterClause(e, ejemplo);
        expect(typeof where).toBe('string');
      }
    }
  });
});

describe('B2 — filtro de mes de AsaldoCtacentro sobre [Mes.] numérico', () => {
  const entry = findById('asaldo-ctacentro')!;

  it('los 12 meses generan [Mes.] = @mes', () => {
    for (let m = 1; m <= 12; m++) {
      const where = filterClause(entry, { mes: m });
      expect(where).toBe('[Mes.] = @mes');
    }
  });

  it('año filtra [Año] y no interfiere con [Mes] textual', () => {
    const where = filterClause(entry, { anio: 2026, mes: 3 });
    expect(where).toContain('[Año] = @anio');
    expect(where).toContain('[Mes.] = @mes');
    expect(where).not.toMatch(/\[Mes\] =/);   // nunca la columna textual
  });

  it('mes inválido se rechaza en bindParams (entero)', async () => {
    const { bindParams } = await import('../electron/main/query-engine/filters');
    const mssql = (await import('mssql')).default;
    const req = new mssql.Request();
    expect(() => bindParams(req, entry, { mes: 'abc' })).toThrow(/entero inválido/);
    expect(() => bindParams(req, entry, { mes: 0 })).not.toThrow();  // el rango lo aplica SQL
  });
});

describe('B7 — filtros sin mapeo producen error EXPLÍCITO', () => {
  it('filtro con valor pero sin columna objetivo → throw, no silencio', () => {
    const e = findById('adisponta')!;
    // 'anio' no es filtro declarado de adisponta → error explícito B7
    expect(() => filterClause(e, { anio: 2026 } as never)).toThrow(
      /no está disponible|no pertenece/,
    );
  });
  it('sin valores, el WHERE queda vacío (sin filtros aplicados)', () => {
    const e = findById('aventas')!;
    expect(filterClause(e, {})).toBe('');
  });
});
