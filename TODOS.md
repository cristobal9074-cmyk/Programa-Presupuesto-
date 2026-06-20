# TODOS — Presupuesto Eléctrico PRO

Items diferidos del plan. Cada uno tiene contexto suficiente para retomarlo en frío.

---

## P1 — Alta prioridad (hacer junto con el seed)

### FTS5 en PriceBankStore.Search()
**Qué:** Reemplazar el LIKE triple (`codigo LIKE $q OR UPPER(descripcion) LIKE $q OR UPPER(categoria) LIKE $q`) por una tabla virtual FTS5 en `banco_precios.db`.
**Por qué:** Con 1000+ materiales, el LIKE actual es O(n) full scan en 3 columnas. El índice `idx_price_bank_desc` no ayuda porque `UPPER()` lo bypasea.
**Cómo aplicar:** Agregar tabla FTS5 en la migración de schema (v2 en `PRAGMA user_version`). Poblar con trigger o en `UpsertCore`. Modificar `Search()` para usar `price_bank_fts MATCH $q`.
**Depende de:** T2 (seed). Sin datos reales no se nota el problema.

### Tests de infraestructura para PriceBankStore y seeder
**Qué:** Tests de integración que golpeen SQLite real (no fake) para `PriceBankStore.Search()`, `GetByCodigo()`, `UpsertMany()` y `SeedIfEmpty()`.
**Por qué:** Los tests de Application usan `FakePriceBankRepository` — no detectan bugs de SQL o migración de schema.
**Cómo aplicar:** Crear `tests/Infrastructure/PriceBankStoreIntegrationTests.cs` con SQLite en-memoria (`:memory:`).
**Depende de:** T2 (seed implementado primero).

---

## P2 — Media prioridad

### Comparativo visual entre versiones del presupuesto
**Qué:** UI para comparar dos versiones guardadas del mismo proyecto (columnas con deltas).
**Por qué:** La infraestructura de versiones ya existe (proyectos tienen historial en SQLite). La UI es la pieza que falta.
**Cómo aplicar:** Nueva página `VersionCompareWorkspacePage`. Leer dos snapshots, calcular delta por partida.
**Depende de:** Ninguno (infraestructura lista).

### QuestPDF Community License — revisar antes de distribución comercial
**Qué:** Revisar que el PDF exportado cumple con los requisitos de atribución de la licencia Community de QuestPDF antes de cobrar por el software.
**Por qué:** La licencia Community requiere mención visible de QuestPDF en el output generado (footer o similar).
**Cómo aplicar:** Leer https://www.questpdf.com/license/ y verificar si el footer del PDF exportado incluye la atribución necesaria.
**Depende de:** T5 (rediseño PDF).

---

## P3 — Baja prioridad / deuda técnica

### Refactorizar CubicacionWorkspacePage.QoL.cs
**Qué:** El archivo `QoL.cs` tiene 980 líneas y es un grab-bag sin cohesión. Dividir en archivos por responsabilidad.
**Por qué:** Difícil navegar y revisar. No causa bugs, pero hace lento cualquier cambio en Cubicación.
**Cómo aplicar:** Extraer en partials por tema: `*.Keyboard.cs`, `*.ClipboardOps.cs`, `*.ValidationHelpers.cs`.
**Depende de:** Ninguno. Hacer en sesión dedicada con tests de regresión visual.

### Política de reconciliación .pepro JSON vs .pepro.db cuando divergen
**Qué:** El proyecto vive en dos archivos (`.pepro` = JSON resumen, `.pepro.db` = SQLite datos). Si uno está corrupto o desactualizado, no hay política definida de cuál gana.
**Por qué:** Hoy es casi imposible que diverjan (siempre se escriben juntos), pero una corrupción de disco parcial crearía un estado inconsistente sin forma de recuperar.
**Cómo aplicar:** Definir y documentar: "el `.pepro.db` es la fuente de verdad; el `.pepro` JSON es solo metadatos". Agregar check de consistencia al abrir proyecto.
**Depende de:** Ninguno.

### Congelamiento de precios obligatorio antes de exportar
**Qué:** Hoy el usuario puede exportar un presupuesto sin haber fijado los precios (son "flotantes"). Agregar una validación que advierta o bloquee el export si no hay freeze de precios.
**Por qué:** Un presupuesto exportado con precios que pueden cambiar mañana es un riesgo comercial real para el contratista.
**Cómo aplicar:** En `ExportOrchestrator.ExportProjectWithDialog()`, verificar si hay un precio freeze activo. Si no, mostrar diálogo de confirmación.
**Depende de:** Ninguno.
