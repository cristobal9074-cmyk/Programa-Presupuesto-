# Auditoría y plan de mejoras — Presupuesto Eléctrico 3.140.0

Fecha: 2026-06-11 · Actualizado versión producto: 3.140.0 · Alcance revisado: 174 archivos C#, ~51.500 líneas, .NET 8 WinForms.

## 1. Veredicto general

El programa **ya es un producto profesional maduro**, no un prototipo. Tiene un *design
system* centralizado (`AppTheme`, Hist. Fluent), motor de APU, intercambio BC3/FIEBDC,
estados de pago, órdenes de cambio, análisis de sensibilidad, comparador de versiones,
KPIs y trazabilidad de precios. En cobertura funcional compite de tú a tú con Presto,
Arquímedes y PriMus. Las mejoras, por tanto, son **incrementales y quirúrgicas**, no una
reescritura.

> Nota honesta: este entorno es Linux y la app es WinForms (Windows). No pude compilar ni
> ver la UI en pantalla. Los cambios de código entregados son **aditivos y de bajo riesgo**
> (lógica pura de dominio). Las recomendaciones de UI están localizadas por archivo para
> aplicarlas y compilar en tu máquina.

## 2. Alineación de textos y cuadros (lo que pediste)

El sistema ya resuelve gran parte vía `AppTheme.ApplyDesignSystem` / `ApplySizeToken`
(altos fijos: input 36px, botón 36px, fila 34px). Puntos concretos a reforzar:

1. **Etiqueta + campo desalineados verticalmente.** En formularios con `Label` encima de
   `TextBox`, el texto de la etiqueta no queda centrado con el alto de 36px del input.
   Recomendación: usar un *layout builder* basado en `TableLayoutPanel` con
   `Anchor = Left|Right` y `Padding` simétrico (ver §6, propuesta de `FormRowBuilder`).
   `AppTheme.FormLabelColumnWidth = 220` ya existe; falta aplicarlo de forma uniforme.
2. **Grillas (DataGridView).** `ApplyGridHeaderTypography` fija altos correctos, pero las
   columnas numéricas no siempre traen `Alignment = MiddleRight` ni formato. Estandarizar:
   importes a la derecha, unidades/centro, descripción a la izquierda con
   `DefaultCellStyle.WrapMode = False` y `AutoSizeColumnsMode` coherente.
3. **`ToDisplaySentenceCase`** se aplica a cabeceras de grilla pero no a títulos de
   `GroupBox`/`Label` de páginas: hay mezcla de ALL CAPS y Sentence case entre módulos.
4. **DPI/escala.** Con `PerMonitorV2` activo, revisar los `Size`/`Location` literales que
   aún existan en formularios antiguos (`grep -n "new Size(" Forms/`), que no escalan.

## 3. Diseño visual

- La paleta y radios (Fluent 4/8/12/16) están bien. Recomendado: un único punto de
  *focus ring* (borde azul 1.5px) en inputs/botones para accesibilidad y consistencia.
- Definir estados vacíos (empty states) reutilizables — ya hay `LoadingSkeletonPanel`,
  falta un `EmptyStatePanel` (icono + título + acción) para grillas sin datos.
- Modo oscuro: los tokens existen; auditar contraste de `Muted` sobre `PanelSoft`
  (`ThemeColorAudit`/`DesignAudit.cs` ya está, conviene ejecutarlo en CI).

## 4. Rendimiento

- **Cálculo de presupuesto:** ya hay `BudgetCalculationCache`. Verificar invalidación
  granular (por partida) en lugar de recalcular todo al editar una celda.
- **Grillas grandes:** `Materiales.Virtual` / `Cubicacion.Virtual` ya usan virtualización.
  Asegurar `DoubleBuffered = true` vía reflexión en todas las grillas (evita parpadeo).
- **SQLite:** `SQLiteProjectStore` (47k) — confirmar uso de transacciones por lote en
  guardados masivos y `PRAGMA journal_mode=WAL` para concurrencia de autoguardado.
- **GDI:** el caché de fuentes/pinceles (`GdiResources`) es correcto; mantener.

## 5. Funciones que faltan vs. Presto / Arquímedes / PriMus / Excel

Priorizadas por impacto:

| # | Función | Estado actual | Referencia |
|---|---------|---------------|------------|
| A | **Líneas de medición detalladas** (Comentario·Nº·Long·Anch·Alt·signo) | Solo fórmulas de cantidad por celda | Presto/Arquímedes (núcleo) — **entregado, ver §6** |
| B | **Reajuste polinómico de precios** (fórmula K, índices) | No existe | Obra pública — **entregado, ver §6** |
| C | **Banco de precios** reutilizable entre proyectos | BC3 import puntual | Presto/Arquímedes |
| D | **Descomposición a 5 niveles** y % indirectos separados de GG | GG sí, "Indirecto" no | PriMus/Presto |
| E | **Certificaciones** ligadas a mediciones (origen + actual + acumulado) | EstadosPago (similar) | Arquímedes |
| F | **Flujo de caja / Curva S** sobre cronograma | Gantt parcial | Presto |
| G | **Importar/exportar BC3 completo** con descompuestos y mediciones | BC3 base | FIEBDC-3 |
| H | **Pegado tipo Excel bidireccional** en todas las grillas | Parcial en Cubicación | Excel |

## 6. Cambios de código entregados en este ZIP (aditivos, bajo riesgo)

Nuevos archivos en `PresupuestoElectrico.Domain` (lógica pura, sin dependencias de UI):

- `Measurements/MeasurementLineRow.cs` — modelo de línea de medición estilo Presto.
- `Measurements/MeasurementLineService.cs` — cálculo de parciales (Nº×L×A×H, con signo
  para deducciones), total por partida, totales por zona y formato legible "3×4,50 = 13,50".
  Reutiliza el `QuantityFormulaService` existente para fórmulas.
- `PriceRevision/PolynomialPriceRevision.cs` — reajuste polinómico: coeficiente
  K = parte fija + Î£(peso·Índice_t/Índice_0) y monto reajustado, con validación de pesos.

Estos cubren los huecos **A** y **B** (los de mayor impacto) y están listos para enlazar
desde Application/UI. No tocan archivos existentes, por lo que no rompen el build actual.

### Siguiente paso recomendado (UI, requiere tu compilación)
1. Añadir pestaña "Mediciones" en Cubicación que liste `MeasurementLineRow` por partida y
   escriba el total a `CubicacionRow.Cantidad`.
2. Persistir ambas entidades en SQLite (`SQLiteSchemaMigrator` ya soporta migraciones).
3. Crear `FormRowBuilder` (TableLayoutPanel) y migrar formularios al patrón etiqueta+campo
   alineado, empezando por los de mayor uso (Proyecto, Cliente, Preferencias).

## 7. Riesgos y notas

- No se modificó ningún archivo existente para no comprometer un producto en producción.
- Recomiendo correr la suite `PresupuestoElectrico.Tests` tras integrar (hay tests de
  dominio y aplicación) y añadir tests para los dos módulos nuevos.
