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

## Completados (histórico)

Fases 1–2 ✅ · S9 + S11 ✅ (2026-06) · FTS5 PriceBankStore ✅ · QuestPDF licencia ✅
