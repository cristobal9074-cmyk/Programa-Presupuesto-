# WPF Compatibility Report — compatibilidad y formato actual

## Resumen

WPF y WinForms comparten la misma fuente de verdad: `BudgetProjectSession`, `IProjectRepository`, `ProjectJsonSerializer` y el formato actual `.qce` / SQLite. `.pepro` queda sólo como compatibilidad legacy para abrir e importar proyectos antiguos.

## Pruebas automatizadas

| Prueba | Resultado |
|--------|-----------|
| `ProjectWorkspaceServiceRoundtripTests.SaveAsAndOpen_PreservesProjectInfoFields` | Guarda `.qce` temporal y reabre con mismos campos |
| `ProjectEditWorkspaceServiceTests` | Validación y `MarkDirty` en sesión |
| `DocumentsWorkspaceServiceTests` | Antecedentes persistidos en `ProjectInfoRow` |
| `ItemizadoCompatibilityTests.Save_and_reload_preserves_itemizado_order_and_fields` | Itemizado (orden, ítem, descripción, unidad, cantidad) en `.qce` |

## Compatibilidad WinForms — Fase 3 Itemizado

- Itemizado editado en WPF persiste en `ProjectFileData.Itemizado` con el mismo formato que WinForms.
- Importar/pegar usan los mismos use cases (`ImportarItemizadoUseCase`, `PegarItemizadoUseCase`).
- Reemplazo de itemizado sigue borrando cubicación asociada (regla sin cambios).
- No hay referencia `QubiCostElectrical.Wpf → PresupuestoElectrico.WinForms`.

## Verificación manual pendiente

1. Abrir un `.pepro` real del usuario en WPF → Itemizado, verificar migración a `.qce` cuando corresponda.
2. Agregar/editar partida y guardar copia.
3. Abrir la copia en WinForms: numeración, descripciones, unidades, cantidades, orden.
4. Reabrir copia en WPF.
5. DPI 100 % / 125 % / 150 % en pantalla Itemizado.

## Compatibilidad WinForms — Fase 4 Cubicación

- Cubicación editada en WPF escribe directamente en `session.Cubicacion` (misma lista que usa WinForms).
- `CubicacionTakeoffQueryService` usa `QuantityFormulaService.Evaluate` sin duplicar lógica; el evaluador es único en Domain.
- Variables de zona (`q1`..`qN`, `zona1`..`zonaN`, `zonas_total`) siguen la misma convención que `CubicacionWorkspacePage.Formulas.cs` de WinForms.
- Redondeo (ARRIBA/ABAJO/CERCANO) sigue la misma lógica que `RedondeoModo` en WinForms.
- Comentarios de celda persisten en `session.CubicacionCellComments` con el mismo esquema.
- Celdas editadas en WPF se guardan con `ProjectWorkspaceService.SaveAsync()` → mismo `.qce` que usa el flujo actual.
- No hay referencia `QubiCostElectrical.Wpf → PresupuestoElectrico.WinForms`.

## Pruebas automatizadas — Fase 4

| Prueba | Resultado |
|--------|-----------|
| `CubicacionPerformanceTests.RecalculateAll_ThreeThousandRows_UnderTwoSeconds` | 3000 filas con fórmulas en < 2 s |
| `CubicacionPerformanceTests.ValidateRows_ThreeThousandVms_UnderOneSecond` | Validación de 3000 filas con catálogo de 500 materiales en < 1 s |

## Verificación manual pendiente — Fase 4

1. Abrir un `.pepro` real en WPF → Cubicación → seleccionar partida y continuar trabajando sobre `.qce` migrado.
2. Agregar/editar recursos y guardar copia.
3. Abrir la copia en WinForms: verificar que los recursos, cantidades, fórmulas y comentarios coinciden.
4. Reabrir la copia en WPF.
5. Editar fórmula en WPF → verificar resultado en barra de fórmula.
6. Navegar con teclado: Insert, Delete, F2, Ctrl+D, Alt+↑↓, Ctrl+↑↓.
7. Pegar 10 filas desde Excel → diálogo previsualización → importar.
8. DPI 125 % / 150 %.

## Limitaciones conocidas

- APU, banco de precios, cotizaciones, revisión, exportación: placeholder WPF.
- Columnas de zona (q1..qN) del panel derecho muestran solo la primera expresión; la edición por zona individual está pendiente de subfase futura.
