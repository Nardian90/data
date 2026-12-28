# ADR-006 — Motor contable: clasificador en capas y catálogo unificado KPI/Cuadre

- **Estado:** Aceptada (MISIÓN 014)
- **Fecha:** 2026-12-29

## Contexto

La MISIÓN 014 exige un motor contable independiente, configurable y
reutilizable: clasificación de cuentas, jerarquía de saldos, reglas de
cálculo confirmadas por el usuario y un catálogo único de KPI/Cuadres.
Existe el nomenclador de la Resolución 494/2016 (Gaceta en PDF escaneado) y
la base Versat real con `dbo.AsaldoCtacentro`.

## Problema

Cómo interpretar contablemente los códigos sin acoplar el motor a SQL ni a
la UI, cómo dejar evolucionar el clasificador oficial sin destruir la
personalización empresarial, y cómo unificar KPI y Cuadres sin mezclar sus
semánticas ni permitir expresiones peligrosas.

## Alternativas

1. **Reglas de prefijo hardcodeadas** — simple pero contradice §3.1
   (configurable) y §2 (reutilizar con otras bases sin tocar código).
2. **Clasificación desde `con_cuentanat` de la base** — mezcla el origen de
   datos con la clasificación; la base de otra empresa puede no tenerla.
3. **Clasificador en dos capas (oficial versionado + empresarial JSON) con
   precedencia explícita y motor de expresiones tipado.**

## Decisión

Alternativa 3:

- **Capa A**: `NomencladorOficial` estático versionado con los rangos del
  Anexo 1 de la Resolución 494/2016 (OCR de la Gaceta; procedencia y límites
  documentados). Solo lectura.
- **Capa B**: `ClasificadorEmpresarial` JSON (perfil del usuario):
  excepciones, descripciones, agrupaciones y reglas de prefijo (0/8/9
  configurables). Precedencia empresarial > oficial > prefijo. El oficial
  nunca se modifica; la personalización sobrevive actualizaciones.
- **Naturaleza ≠ signo**: el clasificador declara naturaleza; jamás
  transforma signos almacenados.
- **Catálogo unificado**: `ComponenteAnalitico` con `Tipo` (Kpi/Cuadre);
  expresión = lista tipada de operandos (signo + selector), validada al
  guardar — sin SQL ni código de usuario. Estados, tolerancia, severidad y
  frecuencia configurables; evaluación individual por cuenta (§7.2).
- **Datos**: `MotorContableSql` produce `DatosContables` con UNA consulta
  agregada; todo el motor trabaja en memoria sobre ese modelo.

## Justificación

Los riesgos dominantes son la contaminación del clasificador oficial por
personalización (se rompería la trazabilidad normativa) y la ejecución de
expresiones inseguras. Las capas con precedencia y el modelo tipado de
expresiones eliminan ambos por construcción. La verificación contra SQL
directo (Pruebas A–F) valida las reglas confirmadas sin interpretar
significado contable (responsabilidad del propietario).

## Consecuencias

- Positivas: otra base compatible = nuevo cargador de `DatosContables`;
  otro clasificador = otra capa oficial; la UI de componentes ya funciona
  con cualquier combinación. Reglas verificadas 1:1 contra SQL.
- Negativas: el nomenclador proviene de OCR (acentos simplificados y erratas
  posibles: validación pendiente del propietario); el coste de añadir una
  dimensión a la expresión es tocar el modelo tipado (deliberado: evita
  la deriva a un intérprete genérico).
