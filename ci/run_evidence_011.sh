#!/bin/bash
# ═══════════════════════════════════════════════════════════════════════════
# MISIÓN 011 — Corrida de evidencia completa de la suite SQL de validación.
# Uso: bash run_evidence.sh <fase|paginacion-todas>
# Requiere: DATAEXTRACTOR_TEST_CS / DATAEXTRACTOR_NOPERM_CS ya exportadas.
# ═══════════════════════════════════════════════════════════════════════════
set -u
cd /home/z/my-project/work/data
EV=artifacts/evidencias/011
mkdir -p "$EV"
export DOTNET_ROOT=/home/z/my-project/work/dotnet-sdk2
export PATH=$DOTNET_ROOT:$PATH
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_HOME=/home/z/my-project/work/dotnet-home DOTNET_NOLOGO=1

declare -A DESCR=(
  [estructura]="validacion estructural A"
  [ejecucion]="ejecucion real B"
  [comparacion]="comparacion SQL directo vs DataExtractor C"
  [filtros]="filtros §7"
  [paginacion]="paginacion §7"
  [exportacion]="exportacion §8"
  [errores]="errores de conexion §9"
  [rendimiento]="rendimiento §10"
)

case "${1:-}" in
  estructura|ejecucion|comparacion|filtros|exportacion|errores|rendimiento)
    dotnet run --project tests/DataExtractor.SqlValidation -c Release -- "$1" \
      > "$EV/suite_011_$1.txt" 2>&1
    echo "── $1 → $EV/suite_011_$1.txt"
    tail -2 "$EV/suite_011_$1.txt"
    ;;
  paginacion-todas)
    for id in saldocuentacentro actaconcproducc invgastoccosto afzas80000 ventas disponibilidad compras nontodoadeudocuenta; do
      dotnet run --project tests/DataExtractor.SqlValidation -c Release -- paginacion "$id" \
        > "$EV/suite_011_paginacion_$id.txt" 2>&1
      echo "── paginación $id → suite_011_paginacion_$id.txt"
      tail -2 "$EV/suite_011_paginacion_$id.txt"
    done
    ;;
  *)
    echo "uso: $0 <fase|paginacion-todas>"; exit 1 ;;
esac
