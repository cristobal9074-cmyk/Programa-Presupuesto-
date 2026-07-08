# TODOS — Qubi Cost Electrical

Plan operativo CEO (90 días → **1.0.0 GA**). Objetivo: producto vendible sin vergüenza a instaladoras 3–8 estimadores en Chile.

**Posicionamiento:** presupuesto y oferta eléctrica. No obra/estados de pago (post-GA).

**Versión actual:** `1.0.0`  
**Siguiente hito:** Semana 12 — GA comercial (tag, instalador firmado)

---

## Puerta Fase 1 ✅ · Fase 2 ✅

Ver `docs/PRE_WEEK5_GATE.md`, `docs/PHASE2_WEEKS_5_8_REPORT.md`.

- [x] Smoke automatizado (`docs/SMOKE_TEST.md` + `scripts/Run-SmokeAutomated.ps1`)
- [ ] Smoke humano GUI (instalador, flujo visual, DPI)

---

## Fase 3 — Diferenciación (semanas 9–12) ⏳ EN CURSO

### S9 — Export impecable ✅
- [x] Encoding QuestPDF (adelantado)
- [x] Golden-file Excel (`ExcelExportGoldenFileTests`)

### S10 — Cubicación SC ⏸️ OMITIDA
- [x] Match por código (adelantado)
- [ ] Smoke manual flujo SC — **pospuesto**

### S11 — Banco corporativo ✅
- [x] Ruta UNC Preferencias + `ProductPaths` helpers
- [x] Tests `CorporatePriceBankTests` + `ProductPathsTests`
- [x] `docs/PRICE_BANK_SHARED_FOLDER.md`

### S12 — GA comercial
- [x] Versión `1.0.0`, BC3 documentado
- [ ] Tag `v1.0.0`, instalador firmado, smoke completo

---

## Deuda de arquitectura — CubicacionViewModel ✅ RESUELTA

Auditoría CEO + refactor en `feature/rediseno-ejecutivo` (ver plan completo en
`~/.claude/plans/glittery-stargazing-hippo.md`). Los 7 archivos parciales que mezclaban
estado y lógica de negocio (`Totals.cs`, `Autocomplete.cs`, `Session.cs`, `Persistence.cs`,
`Loading.cs`, `Sectors.cs`, `RowMutations.cs`, `Clipboard.cs`) quedaron descompuestos en
clases colaboradoras reales e inyectadas (`CubicacionTotalsCalculator`,
`CubicacionAutocompleteService`, `CubicacionSessionCoordinator`,
`CubicacionPersistenceService`, `CubicacionLoadingService`, `CubicacionSectorService`,
`CubicacionRowMutationService`, `CubicacionClipboardCoordinator`), mismo patrón `parent:
CubicacionViewModel` en todas. `CubicacionViewModel.cs` y los 8 archivos `.X.cs` restantes
son ahora fachadas delgadas (wrappers de una línea) que preservan cada firma pública/internal
que ya conocían `CubicacionView.xaml.cs`, `CubicacionRightPanelVm` y `CubicacionMedicionesVm`.
Cero cambio de comportamiento observable — build limpio + 1696/1696 tests verdes verificado
después de cada uno de los 7 colaboradores, un commit por colaborador.

- [ ] **`CubicacionViewModel.FormulaBar.cs` sigue siendo código huérfano** (hallazgo
  separado, fuera de alcance de este refactor). `FormulaBarText`,
  `CommitFormulaBarToSelectedRow`, `CommitFormulaBar()`, `AbortFormulaBar()` no tienen
  ningún binding en `CubicacionView.xaml` (verificado, 0 referencias). El único caller
  (`BeginFormulaBarEdit`) es un guard clause vacío. Tiene 2 tests unitarios que pasan
  (`CubicacionViewModelTests.cs:94,534`) pero verifican algo que ningún usuario puede
  alcanzar desde la UI actual. Decidir: ¿se abandonó a medio construir (falta el binding)
  o es una feature reemplazada por otra cosa? Si es lo segundo, borrar el código y sus
  tests junto con esta línea.
- [ ] **Smoke test manual pendiente** (no automatizable: `Application.Current` es `null`
  en el entorno headless de xunit). Antes de dar el refactor por completamente cerrado,
  probar en vivo cada flujo de la tabla de verificación del plan: autocompletado de
  código, cerrar/reabrir proyecto, guardar (Ctrl+S), cambiar de partida, Hoja de
  Cubicación/Zonas, agregar/duplicar/mover/eliminar filas, pegar desde Excel y "Agregar
  material rápido".
- [ ] **Nota para quien retome trabajo futuro en esta zona:** dos lecciones de este
  refactor. (1) La premisa de "3 secuencias post-edición idénticas para consolidar" en
  `RowMutations.cs`/`Clipboard.cs`/`Sectors.cs` resultó **falsa** al verificar con grep
  directo (7+ secuencias con orden y contenido distintos) — no proponer consolidarlas sin
  releer el código real primero. (2) Antes de nombrar una clase nueva, grepear el nombre
  en todo `src/` — `CubicacionClipboardService` ya existía como utilidad estática de
  parseo de Excel en `QubiCostElectrical.Application.Services`, lo que habría causado una
  colisión de nombres silenciosa; el colaborador de Clipboard se llama
  `CubicacionClipboardCoordinator` por eso.

## Auditoría de mejora — rendimiento, código muerto, duplicados ✅ Fases 1–3 · ⏳ Fase 4 pendiente

Plan completo en `~/.claude/plans/glittery-stargazing-hippo.md`, `feature/rediseno-ejecutivo`.
Investigado con 2 agentes Explore en paralelo + verificación personal + voz externa
independiente (sin `isolation: "worktree"`, que en sesiones anteriores dio falsos negativos).

**Fase 1 — código muerto (hecho):** 10 clases sin callers de producción eliminadas
(`TechnicalRuleValidationService`, `UiErrorPolicy`, `BudgetWorkflowStatusService`,
`MaterialCurrencyService`, `CubicacionKeyboardShortcutPolicy`, `PricingRuleContext`,
`WorkflowStepStatusRow` + `EstadoWorkflowStep` huérfano, `ProactiveAlertDefaults`,
`AppTextValidator`/`TextValidationResult`). `TechnicalRuleValidationService` y `UiErrorPolicy`
eran features completas (lógica + persistencia) sin ninguna UI que las conectara — decisión
explícita del usuario fue borrar, no conectar.

**Fase 2 — rendimiento alto impacto (hecho):** `BudgetEngine.Calculate` pasó de O(N partidas
con APU × M filas/ítems) a índice precomputado (`BuildItemizadoIndex`/`BuildAreaIndex`), mismo
patrón que ya tenía `FinalReviewService`. `QuotesViewModel.FilterProvider` pasó de escanear
todo el banco de precios por proveedor visible (cuando hay categoría activa) a un `HashSet`
precomputado.

**Fase 3 — rendimiento medio/menor (hecho):** arranque ya no bloquea el hilo de UI
(`App.xaml.cs`, `TryRestoreSessionAsync` ahora `await`); `ApuTemplateStore` ya no re-ejecuta
`CREATE TABLE`/`CREATE INDEX` en cada tecla del filtro de Plantillas; `CubicacionScViewModel`
cachea las 8 colecciones de catálogo en vez de reconstruirlas por cada fila virtualizada del
`DataGrid`; `PriceBankViewModel.UpdateSummary` cachea conteos de proveedores/categorías en vez
de recalcularlos en cada refiltrado.

- [ ] **`ApuWorkspaceVm.ApplyFilter`** (`Clear()` + `foreach Add()` completo por tecla) —
  volumen bajo hoy (cientos de partidas, no miles), quedó fuera de esta ronda a propósito.
  Vigilar si crece.
- [ ] **Bug de búsqueda preexistente encontrado de paso (no corregido, fuera de alcance):**
  `ApuTemplateStore.Search` usa `UPPER()` de SQLite para el `LIKE`, que no mayusculiza
  correctamente caracteres acentuados sin la extensión ICU — buscar "tuberias" no encuentra
  "Tuberías" en el filtro de Plantillas. Bug de búsqueda, no de rendimiento; investigar si
  otros `Search()` del proyecto (banco de precios, materiales) tienen el mismo problema.
- [ ] **Fase 4 — descomposición de archivos grandes (pendiente, requiere su propio
  `/plan-eng-review`):** `CubicacionView.xaml.cs` (1682 líneas) y
  `DataGridExcelNavigation.cs` (1094 líneas) son los más urgentes. Otros 17 archivos >500
  líneas quedaron identificados pero no investigados a fondo (`QuestPdfProjectExporter.cs`
  882, `ShellViewModel.cs` 789, `ExportViewModel.cs` 778, `BudgetProjectSession.cs` 675,
  `ExcelExportInfrastructure.cs` 663, `ApuWorkspaceVm.cs` 641, `ShellWindow.xaml.cs` 631,
  `PriceBankViewModel.cs` 622, `BudgetEngine.cs` 612, `DashboardViewModel.cs` 603,
  `VersionsViewModel.cs` 555, `PreferencesViewModel.cs` 551, `SqliteMigrationSteps.cs` 548,
  `CubicacionScViewModel.cs` 542, `HojaCubicacionDialog.xaml.cs` 536,
  `CubicacionCompositionService.cs` 533, `DocumentsViewModel.cs` 507). No proponer su
  descomposición sin releer el código real de cada uno primero — mismo error que ya se
  cometió una vez con un mapeo heredado sin verificar.

## Completados (histórico)

Fases 1–2 ✅ · S9 + S11 ✅ (2026-06) · FTS5 PriceBankStore ✅ · QuestPDF licencia ✅
