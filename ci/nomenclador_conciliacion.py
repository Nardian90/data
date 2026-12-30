#!/usr/bin/env python3
# ═══════════════════════════════════════════════════════════════════════════════════════
# MISIÓN 015.1 §7 — Conciliación reproducible del NOMENCLADOR OFICIAL
# (Resolución 494/2016 del MFP, Anexo 1 — Gaceta Oficial No. 494, págs. 494–507).
#
# Compara TRES fuentes y escribe una tabla auditable en Markdown:
#   1. La versión anterior del nomenclador en el repositorio (p. ej. el commit de la MISIÓN 014).
#   2. La versión actual de src/DataExtractor.Core/Contabilidad/NomencladorOficial.cs.
#   3. El texto oficial: páginas 3–16 del PDF de la Gaceta (pdftotext -layout).
#
# Uso:
#   python3 ci/nomenclador_conciliacion.py --repo . --pdf gaceta.pdf --base 088239b \
#          --salida artifacts/evidencias/015/conciliacion_nomenclador.md
# Requiere: python3 (stdlib), git, pdftotext (poppler-utils). Salida ≠ 0 si hay diferencias con el PDF.
# No modifica ningún archivo del repositorio salvo la salida indicada.
# ═══════════════════════════════════════════════════════════════════════════════════════
import argparse
import collections
import re
import subprocess
import sys
import unicodedata

RUTA_CS = "src/DataExtractor.Core/Contabilidad/NomencladorOficial.cs"
PAGINAS_PDF = range(3, 17)          # Gaceta 494 … 507
DESDE_GACETA = 491                  # página PDF 3 = Gaceta 494
NAT = r"(Deudora|Acreedora|Mixta)"
RX_ENTRADA = re.compile(r'new\("([^"]*)",\s*"([^"]*)",\s*"((?:[^"\\]|\\.)*)",\s*"((?:[^"\\]|\\.)*)",\s*"([^"]*)"\)')
RX_CLASE = re.compile(r"^\s?(\d{2}(?:\.\d)?)\.?\s+([A-ZÑ].*)$")
RX_CUENTA = re.compile(r"^\s?(\d{3})(?:\s+a\s+(\d{3}))?\s+(.*)$")
RX_SUBCUENTA = re.compile(r"^\s+(\d{4})\s+(.*)$")


def normalizar(texto: str) -> str:
    """Sin acentos, sin diferencias de guión largo/corto, espacios colapsados, minúsculas."""
    t = unicodedata.normalize("NFKD", texto)
    t = "".join(c for c in t if not unicodedata.combining(c))
    return re.sub(r"\s+", " ", t).replace("–", "-").replace("—", "-").strip().lower()


def clase_canonica(clase: str) -> str:
    """«30. PATRIMONIO NETO (Entidades Estatales)» y «30 PATRIMONIO NETO (Entidades Estatales)» son la misma."""
    return normalizar(clase).replace(".", "").replace(" ", "")


def leer_cs(texto: str):
    i_cuentas = texto.index("Cuentas = ")
    i_subcuentas = texto.index("Subcuentas = ")
    cuentas = [m.groups() for m in RX_ENTRADA.finditer(texto, i_cuentas, i_subcuentas)]
    subcuentas = [m.groups() for m in RX_ENTRADA.finditer(texto, i_subcuentas)]
    return cuentas, subcuentas


def separar_descripcion(bloque: str):
    nats = re.findall(NAT, bloque)
    desc = re.sub(NAT, " ", bloque)
    return re.sub(r"\s+", " ", desc).strip(), (nats[-1] if nats else "")


def leer_pdf(pdf: str):
    """Filas del Anexo 1 a partir de la capa de texto del PDF: (página_pdf, clase, inicio, fin, descripción, naturaleza)
    y (página_pdf, clase, cuenta, subcuenta, descripción, naturaleza)."""
    cuentas, subcuentas = [], []
    clase = None
    actual = None      # fila de cuenta en curso
    sub_actual = None  # subcuenta en curso (descripción que puede continuar)
    for pagina in PAGINAS_PDF:
        texto = subprocess.run(["pdftotext", "-layout", "-f", str(pagina), "-l", str(pagina), pdf, "-"],
                               check=True, capture_output=True, text=True).stdout
        for linea in texto.split("\n"):
            if not linea.strip() or "GACETA OFICIAL" in linea or "de diciembre de 2016" in linea:
                continue
            # restos de la capa de texto (p. ej. «`» antes del código 0999 en la pág. 6): no son parte de la tabla
            linea = re.sub(r"^[^\w\s]{1,2}(?=\s+\d{4}\s)", "", linea)
            if linea.startswith("Aclaraciones"):
                actual = sub_actual = None
                continue
            m = RX_CLASE.match(linea)
            if m and not re.match(r"^\s?\d{3}(\s|$)", linea) and not re.search(r"\d{3}\s+a\s+\d{3}", linea):
                clase = (m.group(1) + " " + m.group(2).strip()).replace("  ", " ")
                actual = sub_actual = None
                continue
            m = RX_CUENTA.match(linea)
            if m and not re.match(r"^\s?\d{4}", linea):
                actual = [pagina, clase, m.group(1), m.group(2) or m.group(1), m.group(3)]
                sub_actual = None
                cuentas.append(actual)
                continue
            m = RX_SUBCUENTA.match(linea)
            if m:
                sub_actual = [pagina, actual[1] if actual else clase, actual[2] if actual else "?", m.group(1), m.group(2)]
                subcuentas.append(sub_actual)
                continue
            if linea.startswith(" ") and actual is not None:
                (sub_actual if sub_actual is not None else actual)[4] += " " + linea.strip()
    C = [(p, c, i, f, *separar_descripcion(d)) for p, c, i, f, d in cuentas]
    S = [(p, c, a, s, *separar_descripcion(d)) for p, c, a, s, d in subcuentas]
    return C, S


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", default=".")
    ap.add_argument("--pdf", required=True)
    ap.add_argument("--base", required=True, help="commit que contiene la versión anterior (p. ej. 088239b)")
    ap.add_argument("--salida", required=True)
    args = ap.parse_args()

    anterior = subprocess.run(["git", "-C", args.repo, "show", f"{args.base}:{RUTA_CS}"], check=True,
                              capture_output=True, text=True).stdout
    actual = open(f"{args.repo}/{RUTA_CS}", encoding="utf-8").read()
    cs_ant, sub_ant = leer_cs(anterior)
    cs_act, sub_act = leer_cs(actual)
    pdf_c, pdf_s = leer_pdf(args.pdf)

    # ── conciliación código actual ↔ PDF ──
    idx_pdf = collections.defaultdict(list)
    for f in pdf_c:
        idx_pdf[(f[2], f[3])].append(f)
    filas, diferencias = [], []
    por_clase_ant = collections.defaultdict(list)
    for ini, fin, clase, desc, nat in cs_ant:
        por_clase_ant[(ini, fin)].append((clase, desc, nat))
    for ini, fin, clase, desc, nat in cs_act:
        candidatas = [f for f in idx_pdf.get((ini, fin), []) if clase_canonica(f[1]) == clase_canonica(clase)]
        estado_pdf, pagina, desc_pdf, nat_pdf = "NO LOCALIZADA EN EL PDF", "", "", ""
        if candidatas:
            f = max(candidatas, key=lambda x: normalizar(x[4]) == normalizar(desc))
            pagina, desc_pdf, nat_pdf = str(f[0] + DESDE_GACETA), f[4], f[5]
            igual = desc == re.sub(r"\s+", " ", desc_pdf).strip() and nat == nat_pdf
            estado_pdf = "coincide con la Gaceta" if igual else "DIFIERE de la Gaceta"
            if not igual:
                diferencias.append((ini, fin, clase, desc, nat, desc_pdf, nat_pdf))
        else:
            diferencias.append((ini, fin, clase, desc, nat, "", ""))
        # ── clasificación frente a la versión anterior ──
        previas = por_clase_ant.get((ini, fin))
        if previas is None:
            estado = "código nuevo (ausente en la versión anterior)"
        elif any(p[0] == clase for p in previas):
            estado = "sin cambio" if any(p[1] == desc and p[2] == nat for p in previas) else "descripción/naturaleza restaurada"
        else:
            estado = "régimen añadido (el código ya existía en otra clase)"
        filas.append((pagina, clase, ini, fin, desc, nat, estado, estado_pdf, desc_pdf))
    filas_pdf_sin_cs = [f for f in pdf_c if not any(clase_canonica(c[2]) == clase_canonica(f[1]) and c[0] == f[2] and c[1] == f[3] for c in cs_act)]

    # ── subcuentas ↔ PDF ──
    idx_sub = {(s[2], s[3]): s for s in pdf_s}
    # Subcuentas cuya CUENTA MATRIZ cambió: la versión anterior tenía el mismo código, texto y naturaleza bajo otra
    # cuenta que ya no lo tiene (p. ej. las seis de 421–424, atribuidas antes a 418). Emparejamiento por texto exacto
    # sin acentos, de uno a uno; lo que no se empareja es «nueva».
    actuales_sub = {(x[0], x[1]) for x in sub_act}
    anteriores_sub = {(x[0], x[1]) for x in sub_ant}
    movidas = {}
    usadas = set()
    for a in sub_ant:
        if (a[0], a[1]) in actuales_sub:
            continue
        for x in sub_act:
            if (x[0], x[1]) in anteriores_sub or (x[0], x[1]) in usadas:
                continue
            if x[1] == a[1] and x[3] != a[3] and normalizar(x[3]) == normalizar(a[3]) and x[4] == a[4]:
                movidas[(x[0], x[1])] = a[0]
                usadas.add((x[0], x[1]))
                break
    filas_sub, dif_sub = [], []
    for cuenta, sub, fin, desc, nat in sub_act:
        f = idx_sub.get((cuenta, sub))
        misma = [a for a in sub_ant if a[0] == cuenta and a[1] == sub]
        if any(a[3] == desc and a[4] == nat for a in misma):
            estado = "sin cambio"
        elif misma:
            estado = "descripción/naturaleza restaurada"
        elif (cuenta, sub) in movidas:
            estado = "cuenta matriz corregida (antes bajo " + movidas[(cuenta, sub)] + ")"
        else:
            estado = "nueva (ausente en la versión anterior)"
        if f is None:
            dif_sub.append((cuenta, sub, desc, nat, "", ""))
            filas_sub.append(("", cuenta, sub, desc, nat, estado, "NO LOCALIZADA EN EL PDF"))
            continue
        igual = desc == re.sub(r"\s+", " ", f[4]).strip() and nat == f[5]
        if not igual:
            dif_sub.append((cuenta, sub, desc, nat, f[4], f[5]))
        filas_sub.append((str(f[0] + DESDE_GACETA), cuenta, sub, desc, nat, estado, "coincide con la Gaceta" if igual else "DIFIERE de la Gaceta"))
    sub_pdf_sin_cs = [(s[2], s[3]) for s in pdf_s if (s[2], s[3]) not in {(x[0], x[1]) for x in sub_act}]

    resumen = collections.Counter(f[6] for f in filas)
    con_pagina = sum(1 for f in filas if f[0])

    # ── salida ──
    L = []
    L.append("# Conciliación del nomenclador oficial (MISIÓN 015.1 §7)\n")
    L.append("Generado por `ci/nomenclador_conciliacion.py` a partir de tres fuentes: la versión anterior del "
             f"nomenclador (commit `{args.base}`), el archivo actual `{RUTA_CS}` y el texto oficial "
             "(Resolución 494/2016 del MFP, Anexo 1, Gaceta Oficial No. 494, páginas 494–507 = páginas 3–16 del PDF).\n")
    L.append("«Página» es la página impresa de la Gaceta. La descripción y la naturaleza se comparan como texto exacto; "
             "la clase/régimen se compara sin puntos ni acentos («30. PATRIMONIO NETO…» ≡ «30 PATRIMONIO NETO…»).\n")
    L.append("## Resumen\n")
    L.append("| Fuente | Rangos de cuenta | Subcuentas |")
    L.append("|---|---:|---:|")
    L.append(f"| Versión anterior (`{args.base}`) | {len(cs_ant)} | {len(sub_ant)} |")
    L.append(f"| Anexo 1 de la Gaceta (páginas 3–16) | {len(pdf_c)} | {len(pdf_s)} |")
    L.append(f"| Código actual | {len(cs_act)} | {len(sub_act)} |")
    L.append("")
    L.append("| Clasificación de cada rango actual frente a la versión anterior | Rangos |")
    L.append("|---|---:|")
    for k in ("sin cambio", "descripción/naturaleza restaurada", "código nuevo (ausente en la versión anterior)",
              "régimen añadido (el código ya existía en otra clase)"):
        L.append(f"| {k} | {resumen.get(k, 0)} |")
    L.append("")
    L.append("| Comparación con la Gaceta | Rangos | Subcuentas |")
    L.append("|---|---:|---:|")
    L.append(f"| Coinciden (códigos, clase/régimen, descripción y naturaleza) | {len(filas) - len(diferencias)} | {len(filas_sub) - len(dif_sub)} |")
    L.append(f"| Difieren o no localizadas | {len(diferencias)} | {len(dif_sub)} |")
    L.append(f"| Filas de la Gaceta sin entrada en el código | {len(filas_pdf_sin_cs)} | {len(sub_pdf_sin_cs)} |")
    L.append(f"| Rangos con página de la Gaceta identificada | {con_pagina} | — |")
    L.append("")
    if diferencias or dif_sub or filas_pdf_sin_cs or sub_pdf_sin_cs:
        L.append("### Diferencias detectadas (deben resolverse)\n")
        for d in diferencias:
            L.append(f"- Rango {d[0]}–{d[1]} ({d[2]}): código «{d[3]}» / {d[4]} · Gaceta «{d[5]}» / {d[6]}")
        for d in dif_sub:
            L.append(f"- Subcuenta {d[0]}/{d[1]}: código «{d[2]}» / {d[3]} · Gaceta «{d[4]}» / {d[5]}")
        for f in filas_pdf_sin_cs:
            L.append(f"- Fila de la Gaceta sin entrada en el código: {f[1]} {f[2]}–{f[3]} «{f[4]}» {f[5]} (pág. {f[0] + DESDE_GACETA})")
        for s in sub_pdf_sin_cs:
            L.append(f"- Subcuenta de la Gaceta sin entrada en el código: {s[0]}/{s[1]}")
        L.append("")
    L.append("## Códigos nuevos respecto de la versión anterior\n")
    L.append("| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza |")
    L.append("|---|---|---|---|---|---|")
    for f in filas:
        if f[6].startswith("código nuevo"):
            L.append(f"| {f[0]} | {f[1]} | {f[2]} | {f[3]} | {f[4]} | {f[5]} |")
    L.append("")
    L.append("## Entradas añadidas bajo otro régimen (el código ya existía en otra clase)\n")
    L.append("| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza |")
    L.append("|---|---|---|---|---|---|")
    for f in filas:
        if f[6].startswith("régimen añadido"):
            L.append(f"| {f[0]} | {f[1]} | {f[2]} | {f[3]} | {f[4]} | {f[5]} |")
    L.append("")
    L.append("## Tabla auditable de los rangos de cuenta\n")
    L.append("| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza | Estado | Evidencia |")
    L.append("|---|---|---|---|---|---|---|---|")
    for pagina, clase, ini, fin, desc, nat, estado, estado_pdf, _ in filas:
        L.append(f"| {pagina} | {clase} | {ini} | {fin} | {desc} | {nat} | {estado} | {estado_pdf} |")
    L.append("")
    L.append("## Tabla auditable de las subcuentas\n")
    L.append("| Página | Cuenta | Subcuenta | Descripción | Naturaleza | Estado | Evidencia |")
    L.append("|---|---|---|---|---|---|---|")
    for pagina, cuenta, sub, desc, nat, estado, estado_pdf in filas_sub:
        L.append(f"| {pagina} | {cuenta} | {sub} | {desc} | {nat} | {estado} | {estado_pdf} |")
    L.append("")
    with open(args.salida, "w", encoding="utf-8") as fh:
        fh.write("\n".join(L))
    print(f"rangos: anterior {len(cs_ant)} · Gaceta {len(pdf_c)} · actual {len(cs_act)} · diferencias {len(diferencias)} · sin entrada {len(filas_pdf_sin_cs)}")
    print(f"subcuentas: anterior {len(sub_ant)} · Gaceta {len(pdf_s)} · actual {len(sub_act)} · diferencias {len(dif_sub)} · sin entrada {len(sub_pdf_sin_cs)}")
    print(dict(resumen))
    return 1 if (diferencias or dif_sub or filas_pdf_sin_cs or sub_pdf_sin_cs) else 0


if __name__ == "__main__":
    sys.exit(main())
