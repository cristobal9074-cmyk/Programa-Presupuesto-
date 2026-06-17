# Estado funcional y mejoras pendientes — Presupuesto Eléctrico PRO

Versión de referencia: 3.140.0 · DB 16 · Formato 6 · Motor 2

---

## Qué hace el producto hoy

- Presupuesto eléctrico estructurado en partidas (itemizado) con APU y cubicación.
- Motor de costos con GG, utilidad e IVA configurables por proyecto.
- Banco de precios importable desde URL (BC3/FIEBDC parcial) y editable localmente.
- Estados de pago, órdenes de cambio y comparador de versiones de presupuesto.
- Exportación a Excel (.xlsx) y PDF (oferta al cliente).
- Persistencia local en SQLite con migraciones de esquema versionadas.
- Etiqueta de revisión (`RevisionTag`) en documentos exportados.
- Análisis de sensibilidad y KPIs básicos de presupuesto.
- UI WinForms con navegación por teclado, doble buffer y soporte DPI por monitor.

## Qué no hace (limitaciones conocidas)

- No hay líneas de medición detalladas estilo Presto (Nº × Long × Anch × Alt). Las cantidades se ingresan como valor o fórmula simple por celda.
- No hay reajuste polinómico de precios (fórmula K con índices de obra pública).
- La importación BC3 es parcial: no trae descompuestos ni mediciones anidadas.
- No hay flujo de caja ni curva S sobre cronograma.
- El pegado tipo Excel bidireccional existe solo en Cubicación; no está en todas las grillas.
- No hay certificaciones ligadas a mediciones (origen / actual / acumulado) en el sentido estricto de Arquímedes.
- No hay descomposición a 5 niveles con porcentajes de indirectos separados de GG.
- No tiene instalador firmado digitalmente.

## Qué está probado

- Motor de costos (`CubicacionSCEngine`) con tests unitarios.
- Persistencia SQLite (`SQLiteProjectStore`) con tests de integración.
- Exportación Excel (`ExcelExport`) con tests de contenido y formato.
- Migraciones de esquema hasta DB 16.

## Qué está pendiente o incompleto

| Prioridad | Área | Descripción |
|---|---|---|
| Alta | Mediciones | Integrar `MeasurementLineRow/Service` (ya en Domain) con UI y persistencia |
| Alta | Grillas | Estandarizar alineación de columnas numéricas (`MiddleRight`) en todas las grillas |
| Media | UI | `EmptyStatePanel` reutilizable para grillas sin datos (el `LoadingSkeletonPanel` existe) |
| Media | Accesibilidad | Focus ring consistente (borde azul 1.5px) en inputs y botones |
| Media | BC3 | Importación completa con descompuestos y mediciones anidadas |
| Baja | Modo oscuro | Tokens existen; pendiente auditar contraste de `Muted` sobre `PanelSoft` |
| Baja | Instalador | Firma digital del ejecutable y del instalador Inno Setup |

## Riesgos conocidos

- `SQLiteProjectStore` no ha sido validado bajo concurrencia de autoguardado con `journal_mode=WAL`. Confirmar antes de activar autoguardado agresivo.
- Los `Size`/`Location` literales en formularios antiguos no escalan con DPI. Buscar con `grep -n "new Size(" Forms/` y migrar.
- `BudgetCalculationCache` invalida por proyecto completo, no por partida. Con itemizados grandes puede haber latencia perceptible al editar una celda.
