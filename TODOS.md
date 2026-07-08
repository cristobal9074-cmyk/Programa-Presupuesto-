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

## Completados (histórico)

Fases 1–2 ✅ · S9 + S11 ✅ (2026-06) · FTS5 PriceBankStore ✅ · QuestPDF licencia ✅
