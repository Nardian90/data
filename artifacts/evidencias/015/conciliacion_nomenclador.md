# Conciliación del nomenclador oficial (MISIÓN 015.1 §7)

Generado por `ci/nomenclador_conciliacion.py` a partir de tres fuentes: la versión anterior del nomenclador (commit `088239b`), el archivo actual `src/DataExtractor.Core/Contabilidad/NomencladorOficial.cs` y el texto oficial (Resolución 494/2016 del MFP, Anexo 1, Gaceta Oficial No. 494, páginas 494–507 = páginas 3–16 del PDF).

«Página» es la página impresa de la Gaceta. La descripción y la naturaleza se comparan como texto exacto; la clase/régimen se compara sin puntos ni acentos («30. PATRIMONIO NETO…» ≡ «30 PATRIMONIO NETO…»).

## Resumen

| Fuente | Rangos de cuenta | Subcuentas |
|---|---:|---:|
| Versión anterior (`088239b`) | 195 | 264 |
| Anexo 1 de la Gaceta (páginas 3–16) | 242 | 266 |
| Código actual | 242 | 266 |

| Clasificación de cada rango actual frente a la versión anterior | Rangos |
|---|---:|
| sin cambio | 130 |
| descripción/naturaleza restaurada | 65 |
| código nuevo (ausente en la versión anterior) | 8 |
| régimen añadido (el código ya existía en otra clase) | 39 |

| Comparación con la Gaceta | Rangos | Subcuentas |
|---|---:|---:|
| Coinciden (códigos, clase/régimen, descripción y naturaleza) | 242 | 266 |
| Difieren o no localizadas | 0 | 0 |
| Filas de la Gaceta sin entrada en el código | 0 | 0 |
| Rangos con página de la Gaceta identificada | 242 | — |

## Códigos nuevos respecto de la versión anterior

| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza |
|---|---|---|---|---|---|
| 495 | 10.1 ACTIVOS CIRCULANTES | 154 | 154 | Adeudos con Cobros Diferidos (Uso Exclusivo de Empresas de Seguro) | Deudora |
| 501 | 20.1 PASIVOS CIRCULANTES | 421 | 424 | Cuentas por Pagar - Activos Fijos Tangibles | Acreedora |
| 502 | 20.1 PASIVOS CIRCULANTES | 470 | 479 | Préstamos Recibidos y Otras Operaciones Crediticias por Pagar | Acreedora |
| 502 | 20.1 PASIVOS CIRCULANTES | 500 | 500 | Provisión para Pagos de los Subsidios de Seguridad Social a Corto Plazo | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 616 | 619 | Otras Operaciones de Capital | Mixta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 813 | 817 | Otros Gastos de la Actividad del Seguro | Deudora |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 819 | 820 | Gastos por Creación de la Provisión Técnica de Riesgos en Curso | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 821 | 825 | Gastos por Creación de Otras Provisiones Técnicas del Seguro | Deudora |

## Entradas añadidas bajo otro régimen (el código ya existía en otra clase)

| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza |
|---|---|---|---|---|---|
| 504 | 30. CAPITAL CONTABLE | 613 | 615 | Revalorización de Activos Fijos Tangibles | Mixta |
| 504 | 30. CAPITAL CONTABLE | 620 | 620 | Donaciones Recibidas-Nacionales | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 621 | 621 | Donaciones Recibidas-Exterior | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 626 | 626 | Donaciones Entregadas-Nacionales | Deudora |
| 504 | 30. CAPITAL CONTABLE | 627 | 627 | Donaciones Entregadas - Exterior | Deudora |
| 504 | 30. CAPITAL CONTABLE | 630 | 634 | Utilidades Retenidas | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 635 | 639 | Subvención por Pérdida | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 640 | 644 | Pérdida | Deudora |
| 504 | 30. CAPITAL CONTABLE | 645 | 645 | Reservas para Contingencias | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 646 | 654 | Otras Reservas Patrimoniales | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 688 | 688 | Fondo de Contravalor para Proyectos de Inversión | Acreedora |
| 504 | 30. CAPITAL CONTABLE | 690 | 690 | Pago a Cuentas de las Utilidades Sociedades Mercantiles | Deudora |
| 504 | 30. CAPITAL CONTABLE | 691 | 691 | Pago a Cuenta de los Dividendos | Deudora |
| 504 | 30. CAPITAL CONTABLE | 696 | 696 | Operaciones entre Dependencias (Solo para el Sector Cooperativo) | Mixta |
| 504 | 30. CAPITAL CONTABLE | 697 | 697 | Revaluación de Inventarios | Mixta |
| 505 | 30. CAPITAL CONTABLE | 698 | 698 | Ganancia o Pérdida no Realizada | Mixta |
| 505 | 30. CAPITAL CONTABLE | 699 | 699 | Transitoria del Sistema Automatizado | Mixta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 818 | 818 | Costo por Exportación de Servicios | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 834 | 834 | Gastos de Administración de la OSDE | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 835 | 838 | Gastos Financieros | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 839 | 839 | Gastos por Pérdidas en Tasas de Cambio | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 840 | 840 | Financiamiento Entregado a la OSDE | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 843 | 843 | Gastos por Estadía – Otras Entidades | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 845 | 848 | Gastos por Pérdidas | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 849 | 849 | Gastos por Pérdidas - Desastres | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 850 | 854 | Gastos por Faltantes de Bienes | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 855 | 864 | Otros Impuestos, Tasas y Contribuciones | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 865 | 866 | Otros Gastos | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 867 | 867 | Gastos de Eventos | Deudora |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 873 | 873 | Gastos de Recuperación de Desastres | Deudora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 914 | 914 | Ventas de Bienes con destino a la Exportación | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 915 | 915 | Ventas por Exportación de Servicios | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 923 | 923 | Financiamiento Recibido de las Empresas (Uso exclusivo de la OSDE) | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 924 | 924 | Ingresos por Variación de Tasas de Cambio | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 925 | 925 | Ingresos por Dividendos Ganados | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 928 | 929 | Ingresos por Recobro de Estadía (importadores y otras entidades) | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 930 | 939 | Ingresos por Sobrantes | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 950 | 952 | Otros Ingresos | Acreedora |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 953 | 953 | Ingresos por Donaciones Recibidas | Acreedora |

## Tabla auditable de los rangos de cuenta

| Página | Régimen | Código inicial | Código final | Descripción | Naturaleza | Estado | Evidencia |
|---|---|---|---|---|---|---|---|
| 494 | 10.1 ACTIVOS CIRCULANTES | 101 | 108 | Efectivo en Caja | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 109 | 119 | Efectivo en Banco y en Otras Instituciones | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 120 | 129 | Inversiones a Corto Plazo o Temporales | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 130 | 133 | Efectos por Cobrar a Corto Plazo | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 134 | 134 | Cuenta en Participación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 135 | 139 | Cuentas por Cobrar a Corto Plazo | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 10.1 ACTIVOS CIRCULANTES | 140 | 140 | Pagos por Cuenta de Terceros | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 141 | 141 | Participación de Reaseguradores por Siniestros Pendientes | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 142 | 142 | Préstamos y Otras Operaciones Crediticias a Cobrar a Corto Plazo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 143 | 143 | Suscriptores de Bonos | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 144 | 144 | Bonos Emitidos en Cartera | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 146 | 149 | Pagos Anticipados a Suministradores | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 150 | 152 | Pagos Anticipados del Proceso Inversionista | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 153 | 153 | Materiales Anticipados del Proceso Inversionista | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 154 | 154 | Adeudos con Cobros Diferidos (Uso Exclusivo de Empresas de Seguro) | Deudora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 161 | 163 | Anticipos a Justificar | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 10.1 ACTIVOS CIRCULANTES | 164 | 166 | Adeudos del Presupuesto del Estado | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 167 | 170 | Adeudos del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 173 | 180 | Ingresos Acumulados por Cobrar | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 181 | 181 | Dividendos y Participaciones por Cobrar | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 182 | 182 | Ingresos Acumulados por Cobrar – Reaseguros Aceptados | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 183 | 183 | Materias Primas y Materiales | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 184 | 184 | Combustibles y Lubricantes | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 185 | 185 | Partes y Piezas de Repuesto | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 186 | 186 | Envases y Embalajes | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 187 | 187 | Útiles, Herramientas y Otros | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 188 | 188 | Producción Terminada | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 189 | 189 | Mercancías para la Venta | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 190 | 190 | Medicamentos | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 191 | 191 | Base Material de Estudio | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 192 | 192 | Vestuario y Lencería | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 193 | 193 | Alimentos | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 194 | 194 | Inventarios de Mercancías de Importación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 195 | 195 | Inventarios de Mercancías de Exportación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 196 | 196 | Producción para Insumo o Autoconsumo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 205 | 207 | Otros Inventarios | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 208 | 208 | Inventarios Ociosos | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 209 | 209 | Inventarios de Lento Movimiento | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.1 ACTIVOS CIRCULANTES | 211 | 211 | Créditos Documentarios | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 10.2 ACTIVO A LARGO PLAZO | 215 | 217 | Efectos por Cobrar a Largo Plazo | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.2 ACTIVO A LARGO PLAZO | 218 | 220 | Cuentas por Cobrar a Largo Plazo | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.2 ACTIVO A LARGO PLAZO | 221 | 224 | Préstamos Concedidos a Cobrar a Largo Plazo | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.2 ACTIVO A LARGO PLAZO | 225 | 234 | Inversiones a Largo Plazo o Permanentes | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 240 | 251 | Activos Fijos Tangibles | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 252 | 252 | Fondos Bibliotecarios | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 253 | 253 | Medios y Equipos para Alquilar | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 254 | 254 | Monumentos y Obras de Arte | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 255 | 263 | Activos Fijos Intangibles | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 264 | 264 | Activos Fijos Intangibles en Proceso | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 265 | 278 | Inversiones en Proceso | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 10.3 ACTIVOS FIJOS | 279 | 279 | Plan de Preparación de Inversiones | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 10.3 ACTIVOS FIJOS | 280 | 289 | Equipos por Instalar y Materiales para el Proceso Inversionista | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 10.3 ACTIVOS FIJOS | 290 | 290 | Adquisición de Activos Fijos Tangibles Nuevos | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 10.3 ACTIVOS FIJOS | 291 | 291 | Compra de Activos Fijos Tangibles de Uso | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 10.3 ACTIVOS FIJOS | 292 | 292 | Compra de Activos Fijos Intangibles | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 10.4 ACTIVOS DIFERIDOS | 300 | 305 | Gastos de Producción y Servicios Diferidos | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 10.4 ACTIVOS DIFERIDOS | 306 | 307 | Gastos Financieros Diferidos | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 10.4 ACTIVOS DIFERIDOS | 310 | 311 | Gastos del Proceso Inversionista Diferidos | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 10.4 ACTIVOS DIFERIDOS | 312 | 312 | Gastos por Faltantes y Pérdidas Diferidos | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 10.5 OTROS ACTIVOS | 330 | 331 | Pérdidas en Investigación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 332 | 333 | Faltantes de Bienes en Investigación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 334 | 341 | Cuentas por Cobrar Diversas - Operaciones Corrientes | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 342 | 342 | Cuentas por Cobrar - Compra de Monedas | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 343 | 345 | Cuentas por Cobrar del Proceso Inversionista | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 346 | 346 | Efectos por Cobrar en Litigio | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 347 | 347 | Cuentas por Cobrar en Litigio | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 10.5 OTROS ACTIVOS | 348 | 348 | Efectos por Cobrar Protestados | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 10.5 OTROS ACTIVOS | 349 | 349 | Cuentas por Cobrar en Proceso Judicial | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 10.5 OTROS ACTIVOS | 354 | 355 | Depósitos y Fianzas | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.5 OTROS ACTIVOS | 363 | 363 | Bonos Redimidos | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 10.5 OTROS ACTIVOS | 364 | 364 | Fondo de Amortización de Bonos – Efectivo y Valores | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 365 | 365 | Efectos por Cobrar Descontados | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 366 | 366 | Desgaste de Base Material de Estudio | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 367 | 367 | Desgaste de Vestuario y Lencería | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 369 | 369 | Provisión para Cuentas Incobrables | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 370 | 372 | Descuento Comercial e Impuesto | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 373 | 373 | Desgaste de Útiles y Herramientas | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 374 | 374 | Otras Provisiones Reguladoras de Activos | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 375 | 388 | Depreciación de Activos Fijos Tangibles | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 389 | 389 | Desgaste de Medios y Equipos para Alquilar | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 10.6 CUENTAS REGULADORAS DE ACTIVOS | 390 | 399 | Amortización de Activos Fijos Intangibles | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 20.1 PASIVOS CIRCULANTES | 400 | 400 | Sobregiro Bancario | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 20.1 PASIVOS CIRCULANTES | 401 | 404 | Efectos por Pagar a Corto Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 20.1 PASIVOS CIRCULANTES | 405 | 415 | Cuentas por Pagar a Corto Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 416 | 416 | Cobros por Cuenta de Terceros | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 417 | 417 | Dividendos y Participaciones por Pagar | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 418 | 420 | Cuentas en Participación | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 421 | 424 | Cuentas por Pagar - Activos Fijos Tangibles | Acreedora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 425 | 429 | Cuentas por Pagar del Proceso Inversionista | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 430 | 433 | Cobros Anticipados | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 434 | 434 | Materiales Recibidos de Forma Anticipada | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 435 | 439 | Depósitos Recibidos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 440 | 449 | Obligaciones con el Presupuesto del Estado | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 450 | 453 | Obligaciones con el Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 455 | 459 | Nóminas por Pagar | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 20.1 PASIVOS CIRCULANTES | 460 | 469 | Retenciones por Pagar | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 470 | 479 | Préstamos Recibidos y Otras Operaciones Crediticias por Pagar | Acreedora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 480 | 489 | Gastos Acumulados por Pagar | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 492 | 492 | Provisión para Vacaciones | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 493 | 499 | Otras Provisiones Operacionales | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 500 | 500 | Provisión para Pagos de los Subsidios de Seguridad Social a Corto Plazo | Acreedora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 502 | 20.1 PASIVOS CIRCULANTES | 501 | 501 | Fondo de Compensación para Desbalances Financieros (uso exclusivo de la OSDE) | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 510 | 514 | Efectos por Pagar a Largo Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 515 | 518 | Cuentas por Pagar a Largo Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 520 | 524 | Préstamos Recibidos por Pagar a Largo Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 525 | 532 | Obligaciones a Largo Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 533 | 539 | Otras Provisiones a Largo Plazo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 540 | 540 | Bonos por Pagar | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.2 PASIVOS A LARGO PLAZO | 541 | 541 | Bonos Suscritos | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.3 PASIVOS DIFERIDOS | 545 | 548 | Ingresos Diferidos | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.3 PASIVOS DIFERIDOS | 549 | 549 | Ingresos Diferidos por Donaciones Recibidas | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 20.4 OTROS PASIVOS | 555 | 564 | Sobrantes en Investigación | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 20.4 OTROS PASIVOS | 565 | 568 | Cuentas por Pagar Diversas | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 20.4 OTROS PASIVOS | 569 | 569 | Cuentas por Pagar - Compra de Monedas | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 20.4 OTROS PASIVOS | 570 | 574 | Ingresos de Períodos Futuros | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 20.4 OTROS PASIVOS | 575 | 575 | Obligación con el Presupuesto del Estado por Garantía Activada | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 600 | 612 | Inversión Estatal | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 613 | 615 | Revalorización de Activos Fijos Tangibles | Mixta | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 617 | 618 | Recursos Recibidos | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 619 | 619 | Recursos Entregados | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 620 | 620 | Donaciones Recibidas-Nacionales | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 621 | 621 | Donaciones Recibidas-Exterior | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 626 | 626 | Donaciones Entregadas-Nacionales | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 30. PATRIMONIO NETO (Entidades Estatales) | 627 | 627 | Donaciones Entregadas-Exterior | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 630 | 634 | Utilidades Retenidas | Acreedora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 635 | 639 | Subvención por Pérdida | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 640 | 644 | Pérdida | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 645 | 645 | Reservas para Contingencias | Acreedora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 646 | 654 | Otras Reservas Patrimoniales | Acreedora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 688 | 688 | Fondo de Contravalor para Proyectos de Inversión | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 690 | 690 | Pago a Cuenta de las Utilidades | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 691 | 691 | Pago a Cuenta de los Dividendos | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 696 | 696 | Operaciones entre Dependencias | Mixta | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 697 | 697 | Revaluación de Inventarios | Mixta | descripción/naturaleza restaurada | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 698 | 698 | Ganancia o Pérdida no Realizada | Mixta | sin cambio | coincide con la Gaceta |
| 504 | 30. PATRIMONIO NETO (Entidades Estatales) | 699 | 699 | Transitoria del Sistema Automatizado | Mixta | sin cambio | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 600 | 600 | Patrimonio y Fondo Común | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 601 | 603 | Capital Social Autorizado | Acreedora | sin cambio | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 604 | 606 | Acciones por Emitir | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 607 | 609 | Acciones Suscritas | Acreedora | sin cambio | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 610 | 610 | Subscriptores de Acciones | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 611 | 612 | Acciones en Tesorería | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 613 | 615 | Revalorización de Activos Fijos Tangibles | Mixta | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 616 | 619 | Otras Operaciones de Capital | Mixta | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 620 | 620 | Donaciones Recibidas-Nacionales | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 621 | 621 | Donaciones Recibidas-Exterior | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 626 | 626 | Donaciones Entregadas-Nacionales | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 627 | 627 | Donaciones Entregadas - Exterior | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 630 | 634 | Utilidades Retenidas | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 635 | 639 | Subvención por Pérdida | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 640 | 644 | Pérdida | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 645 | 645 | Reservas para Contingencias | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 646 | 654 | Otras Reservas Patrimoniales | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 688 | 688 | Fondo de Contravalor para Proyectos de Inversión | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 690 | 690 | Pago a Cuentas de las Utilidades Sociedades Mercantiles | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 691 | 691 | Pago a Cuenta de los Dividendos | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 696 | 696 | Operaciones entre Dependencias (Solo para el Sector Cooperativo) | Mixta | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 697 | 697 | Revaluación de Inventarios | Mixta | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 505 | 30. CAPITAL CONTABLE | 698 | 698 | Ganancia o Pérdida no Realizada | Mixta | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 505 | 30. CAPITAL CONTABLE | 699 | 699 | Transitoria del Sistema Automatizado | Mixta | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 504 | 30. CAPITAL CONTABLE | 693 | 693 | Pago a Cuenta de Utilidades Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 700 | 724 | Producción en Proceso | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 725 | 725 | Producción Propia para Insumos | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 726 | 726 | Reparaciones Capitales con Medios Propios | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 727 | 727 | Inversiones con Medios Propios Activos Fijos Intangibles | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 728 | 728 | Inversiones con Medios Propios | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 40. GASTOS DE PRODUCCION | 731 | 739 | Gastos Asociados a la Producción | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 800 | 804 | Devoluciones y Rebajas en Ventas | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 805 | 809 | Impuesto por las Ventas | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 810 | 813 | Costo de Ventas de la Producción | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 814 | 817 | Costo de Ventas de Mercancías | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 818 | 818 | Costo por Exportación de Servicios | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 819 | 821 | Gastos de Distribución y Ventas | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 822 | 824 | Gastos Generales y de Administración | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 825 | 825 | Gastos de Proyectos | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 826 | 833 | Gastos de Operación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 834 | 834 | Gastos de Administración de la OSDE | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 835 | 838 | Gastos Financieros | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 839 | 839 | Gastos por Pérdidas en Tasas de Cambio | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 840 | 840 | Financiamiento Entregado a la OSDE | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 841 | 841 | Gastos por Estadía – Importadores | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 843 | 843 | Gastos por Estadía – Otras Entidades | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 845 | 848 | Gastos por Pérdidas | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 849 | 849 | Gastos por Pérdidas - Desastres | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 850 | 854 | Gastos por Faltantes de Bienes | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 855 | 864 | Otros Impuestos, Tasas y Contribuciones | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 865 | 866 | Otros Gastos | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 867 | 867 | Gastos de Eventos | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.1 CUENTAS NOMINALES DEUDORAS (Excepto Empresas de Seguro) | 873 | 873 | Gastos de Recuperación de Desastres | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 900 | 913 | Ventas | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 914 | 914 | Ventas de Bienes con destino a la Exportación | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 915 | 915 | Ventas por Exportación de Servicios | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 916 | 919 | Subvenciones | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 920 | 922 | Ingresos Financieros | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 923 | 923 | Financiamiento Recibido de las Empresas (Uso exclusivo de la OSDE) | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 924 | 924 | Ingresos por Variación de Tasas de Cambio | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 925 | 925 | Ingresos por Dividendos Ganados | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 926 | 927 | Ingresos por Estadía (navieras y operadores) | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 928 | 929 | Ingresos por Recobro de Estadía (importadores y otras entidades) | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 930 | 939 | Ingresos por Sobrantes | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 950 | 952 | Otros Ingresos | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.2 CUENTAS NOMINALES ACREEDORAS (Excepto Empresas de Seguro) | 953 | 953 | Ingresos por Donaciones Recibidas | Acreedora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 800 | 800 | Devoluciones de Primas | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 801 | 801 | Bonificaciones | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 802 | 802 | Gastos por Cesión de Primas | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 803 | 804 | Gastos por Comisiones de Agentes y Corredores | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 810 | 811 | Gastos por Indemnizaciones | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 812 | 812 | Gastos de Reaseguros Aceptados | Deudora | sin cambio | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 813 | 817 | Otros Gastos de la Actividad del Seguro | Deudora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 818 | 818 | Costo por Exportación de Servicios | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 506 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 819 | 820 | Gastos por Creación de la Provisión Técnica de Riesgos en Curso | Deudora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 821 | 825 | Gastos por Creación de Otras Provisiones Técnicas del Seguro | Deudora | código nuevo (ausente en la versión anterior) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 826 | 829 | Gastos de Operación | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 830 | 833 | Gastos Generales y de Administración | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 834 | 834 | Gastos de Administración de la OSDE | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 835 | 838 | Gastos Financieros | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 839 | 839 | Gastos por Pérdidas en Tasas de Cambio | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 840 | 840 | Financiamiento Entregado a la OSDE | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 843 | 843 | Gastos por Estadía – Otras Entidades | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 845 | 848 | Gastos por Pérdidas | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 849 | 849 | Gastos por Pérdidas - Desastres | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 850 | 854 | Gastos por Faltantes de Bienes | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 855 | 864 | Otros Impuestos, Tasas y Contribuciones | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 865 | 866 | Otros Gastos | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 867 | 867 | Gastos de Eventos | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.3 CUENTAS NOMINALES DEUDORAS (Empresas de Seguro) | 873 | 873 | Gastos de Recuperación de Desastres | Deudora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 900 | 905 | Ingresos de la Actividad de Seguro y Reaseguros | Acreedora | sin cambio | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 906 | 909 | Otros Ingresos de la Actividad de Seguro y Reaseguros | Acreedora | sin cambio | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 910 | 911 | Recobro a Terceros | Acreedora | sin cambio | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 912 | 913 | Liberación de la Provisión de Riesgos en Curso | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 914 | 914 | Ventas de Bienes con destino a la Exportación | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 915 | 915 | Ventas por Exportación de Servicios | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 916 | 921 | Liberación de Otras Provisiones Técnicas del Seguro | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 922 | 922 | Ingresos Financieros | Acreedora | sin cambio | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 923 | 923 | Financiamiento Recibido de las Empresas (Uso exclusivo de la OSDE) | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 924 | 924 | Ingresos por Variación de Tasas de Cambio | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 925 | 925 | Ingresos por Dividendos Ganados | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 928 | 929 | Ingresos por Recobro de Estadía (importadores y otras entidades) | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 930 | 939 | Ingresos por Sobrantes | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 950 | 952 | Otros Ingresos | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 50.4 CUENTAS NOMINALES ACREEDORAS (Empresas de Seguro) | 953 | 953 | Ingresos por Donaciones Recibidas | Acreedora | régimen añadido (el código ya existía en otra clase) | coincide con la Gaceta |
| 507 | 60. CUENTA DE CIERRE | 999 | 999 | Resultado | Mixta | sin cambio | coincide con la Gaceta |

## Tabla auditable de las subcuentas

| Página | Cuenta | Subcuenta | Descripción | Naturaleza | Estado | Evidencia |
|---|---|---|---|---|---|---|
| 494 | 130 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 494 | 130 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 494 | 130 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 130 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 130 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 130 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 135 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 494 | 135 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 494 | 135 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 135 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 135 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 494 | 135 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 146 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 146 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 146 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 146 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 146 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 146 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 150 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 150 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 150 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 150 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 150 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 150 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0001 | Impuesto sobre Ventas | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0002 | Impuesto sobre los Servicios Públicos | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 495 | 164 | 0003 | Aranceles de Aduana | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0004 | Impuesto sobre Utilidades | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0005 | Impuesto sobre Ingresos Personales | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0006 | Impuesto sobre los Recursos | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0007 | Otros Impuestos | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0008 | Contribuciones | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0009 | Tasas | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0010 | Ingresos No tributarios | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0011 | Rentas de la Propiedad | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0012 | Transferencias Corrientes | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0013 | Ingresos de Operaciones | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0014 | Recursos Propios de Capital | Deudora | sin cambio | coincide con la Gaceta |
| 495 | 164 | 0015 | Transferencias de Capital | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 164 | 0016 | Otros Recursos Financieros | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 164 | 0020 | Invalidez Parcial | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 164 | 0030 | Licencias de Maternidad | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 164 | 0040 | Reintegro Aporte de Microbrigada | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 164 | 0090 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 188 | 0020 | Producción y Ventas | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 188 | 0040 | Otros Aumentos | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 188 | 0050 | Otras Disminuciones | Acreedora | sin cambio | coincide con la Gaceta |
| 496 | 188 | 0099 | Contrapartida (Opcional) | Mixta | sin cambio | coincide con la Gaceta |
| 496 | 196 | 0020 | Producción | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 196 | 0030 | Traspaso a Producciones en Proceso | Acreedora | sin cambio | coincide con la Gaceta |
| 496 | 196 | 0040 | Otros Aumentos | Deudora | sin cambio | coincide con la Gaceta |
| 496 | 196 | 0050 | Otras Disminuciones | Acreedora | sin cambio | coincide con la Gaceta |
| 496 | 196 | 0099 | Contrapartida (Opcional) | Mixta | sin cambio | coincide con la Gaceta |
| 496 | 215 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 215 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 496 | 215 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 215 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 215 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 215 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 218 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 218 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 218 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 218 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 218 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 218 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 221 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 221 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 221 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 221 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 264 | 0001 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 264 | 0010 | Operaciones del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 264 | 0998 | Traspaso a Gastos por Faltantes y Pérdidas Diferidos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 264 | 0999 | Traspaso a Activos Fijos Intangibles | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 497 | 265 | 0001 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 265 | 0010 | Construcción y Montaje | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 265 | 0020 | Equipos | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0030 | Otros Gastos | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0050 | Fomentos Agrícolas | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 497 | 265 | 0060 | Fomentos y Desarrollo Mineros | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0070 | Fomentos y Desarrollo Forestales | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0100 | Otros no Especificados | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0200 | Fondo de Fomento Desarrollo Ganadero | Deudora | sin cambio | coincide con la Gaceta |
| 497 | 265 | 0999 | Traspaso a Activos Fijos Tangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 497 | 279 | 0001 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 279 | 0010 | Construcción y Montaje | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 279 | 0020 | Equipos | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 279 | 0030 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 279 | 0998 | Traspaso a Gastos del Proceso Inversionista | Acreedora | sin cambio | coincide con la Gaceta |
| 498 | 290 | 0100 | Compras del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 290 | 0300 | Adquisición del Período por Donaciones | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 290 | 0999 | Traspaso a Activos Fijos Tangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 498 | 291 | 0100 | Compras del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 291 | 0300 | Adquisición del Período por Donaciones | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 291 | 0999 | Traspaso a Activos Fijos Tangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 498 | 292 | 0100 | Compras del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 292 | 0300 | Adquisición del Período por Donaciones | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 292 | 0999 | Traspaso a Activos Fijos Intangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 498 | 300 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 300 | 0020 | Gastos por Elementos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 300 | 0030 | Amortización de Gastos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 306 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 306 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 306 | 0030 | Amortización de Gastos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 310 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 310 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 310 | 0030 | Amortización de Gastos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 312 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 312 | 0030 | Amortización de Gastos a las Cuentas de Gastos por Faltantes y Pérdidas | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 498 | 312 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 498 | 330 | 0010 | Pérdidas por Deterioro | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 330 | 0020 | Pérdidas Cosecha | Deudora | sin cambio | coincide con la Gaceta |
| 498 | 330 | 0030 | Pérdidas Cuentas por Cobrar | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 330 | 0040 | Pérdidas por Siniestros | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 330 | 0050 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 332 | 0010 | Medios Monetarios | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 332 | 0020 | Medios Materiales | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 332 | 0030 | Activos Fijos | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 332 | 0040 | Equipos por Instalar y Materiales de Construcción | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 332 | 0050 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0010 | Ventas a Entidades | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0020 | Deudas a Trabajadores | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0030 | Reclamaciones | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0040 | Responsabilidad Material | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 334 | 0099 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 343 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 343 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 343 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 343 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 343 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 343 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 346 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 346 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 346 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 346 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 346 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 346 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 347 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 347 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 347 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 347 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 347 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 347 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 499 | 348 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 499 | 348 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 348 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 348 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 348 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 348 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 349 | 0010 | Dentro del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 349 | 0020 | Fuera del Órgano u Organismo | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 349 | 0030 | En el Extranjero | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 349 | 0040 | Dentro del Grupo Empresarial | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 349 | 0050 | Sector Cooperativo | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 349 | 0060 | Personas Naturales | Deudora | sin cambio | coincide con la Gaceta |
| 500 | 401 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 401 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 401 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 401 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 401 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 401 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 405 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 405 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 500 | 405 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 405 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 500 | 405 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 405 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 421 | 0010 | Dentro del Órgano u Organismo | Acreedora | cuenta matriz corregida (antes bajo 418) | coincide con la Gaceta |
| 501 | 421 | 0020 | Fuera del Órgano u Organismo | Acreedora | cuenta matriz corregida (antes bajo 418) | coincide con la Gaceta |
| 501 | 421 | 0030 | En el Extranjero | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 501 | 421 | 0040 | Dentro del Grupo Empresarial | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 501 | 421 | 0050 | Sector Cooperativo | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 501 | 421 | 0060 | Personas Naturales | Acreedora | nueva (ausente en la versión anterior) | coincide con la Gaceta |
| 501 | 425 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 425 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 425 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 425 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 425 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 425 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0001 | Impuesto sobre Ventas | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0002 | Impuesto sobre los Servicios Públicos | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 501 | 440 | 0003 | Aranceles de Aduana | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0004 | Impuesto sobre Utilidades | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0005 | Impuesto sobre Ingresos Personales | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0006 | Impuesto sobre los Recursos | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0007 | Otros Impuestos | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0008 | Contribuciones | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0009 | Tasas | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0010 | Ingresos No tributarios | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0011 | Rentas de la Propiedad | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0012 | Transferencias Corrientes | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0013 | Ingresos de Operaciones | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0014 | Recursos Propios de Capital | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0015 | Transferencias de Capital | Acreedora | sin cambio | coincide con la Gaceta |
| 501 | 440 | 0016 | Otros Recursos Financieros | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 510 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 510 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 510 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 510 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 510 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 510 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 515 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 515 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 515 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 515 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 515 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 515 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 525 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 525 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 502 | 525 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 525 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 525 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 525 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 502 | 565 | 0010 | Dentro del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 565 | 0020 | Fuera del Órgano u Organismo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 565 | 0030 | En el Extranjero | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 565 | 0040 | Dentro del Grupo Empresarial | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 565 | 0050 | Sector Cooperativo | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 565 | 0060 | Personas Naturales | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 565 | 0070 | A trabajadores | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 565 | 0999 | Otros | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 619 | 0010 | Minoración de Fondos | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 503 | 620 | 0010 | Activos Fijos Tangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 620 | 0020 | Activos Fijos Intangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 620 | 0030 | Medios Monetarios | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 620 | 0040 | Insumos | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 620 | 0050 | Otros | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 621 | 0010 | Activos Fijos Tangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 621 | 0020 | Activos Fijos Intangibles | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 621 | 0030 | Medios Monetarios | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 621 | 0040 | Insumos | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 621 | 0050 | Otros | Acreedora | sin cambio | coincide con la Gaceta |
| 503 | 626 | 0010 | Activos Fijos Tangibles | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 626 | 0020 | Activos Fijos Intangibles | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 626 | 0030 | Medios Monetarios | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 626 | 0040 | Insumos | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 626 | 0050 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 627 | 0010 | Activos Fijos Tangibles | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 627 | 0020 | Activos Fijos Intangibles | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 627 | 0030 | Medios Monetarios | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 627 | 0040 | Insumos | Deudora | sin cambio | coincide con la Gaceta |
| 503 | 627 | 0050 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 693 | 0010 | Anticipo a Cooperativistas | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 693 | 0020 | Pago de Tributos | Deudora | sin cambio | coincide con la Gaceta |
| 504 | 693 | 0030 | Otros | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 700 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 700 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 700 | 0030 | Aumento | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 700 | 0040 | Disminución | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 700 | 0050 | Traspaso a Producción Terminada | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 725 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 725 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 725 | 0030 | Aumento | Deudora | sin cambio | coincide con la Gaceta |
| 505 | 725 | 0040 | Disminución | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 725 | 0050 | Traspaso a Producción en Proceso | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 725 | 0060 | Traspaso a Inventario de Producción Propia para insumo | Acreedora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 726 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 726 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 726 | 0050 | Traspaso a Inversiones en Proceso | Acreedora | sin cambio | coincide con la Gaceta |
| 505 | 727 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 727 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 727 | 0050 | Traspaso a Inversiones en Proceso | Acreedora | sin cambio | coincide con la Gaceta |
| 505 | 728 | 0010 | Saldo al Inicio del Año | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 728 | 0020 | Gastos del Período | Deudora | descripción/naturaleza restaurada | coincide con la Gaceta |
| 505 | 728 | 0050 | Traspaso a Inversiones en Proceso | Acreedora | sin cambio | coincide con la Gaceta |
