# Changelog

## 3.140.0

- Se centraliza versionado del producto, base de datos, formato de proyecto y motor de calculo.
- Se agrega capa `WinForms/Pages` para reducir dependencia directa de `MainForm`.
- Se completa documentacion tecnica y funcional en `docs/`.
- Se profesionaliza la estructura de exportacion PDF de oferta.
- Se reorganiza el repositorio hacia `src/`, `tests/`, `docs/` y `tools/`.
- Se refactoriza `Models.cs` en 14 archivos individuales por clase en Domain.
- Se crean 5 paginas extraidas de MainForm: MonedasPage, ExportarPage, ProyectoPage, DashboardPage, CubicacionPage.
- Se implementa CompositionRoot + AppServices como contenedor DI.
- Se eliminan 2 exportadores PDF legacy obsoletos; se crea QuestPdfCubicacionReportExporter.
- Se agregan 13 suites de prueba (485 tests) para servicios de Application: QuantityFormula, SensitivityAnalysis, FinalReview, Template, BudgetWorkflowStatus, PartidaCompletion, Itemizado, Cubicacion, MaterialSearch, CurrencyConversion, BudgetKpi, BudgetVariance, TechnicalRuleValidation, PurchaseList.
- Se deshabilita ejecucion paralela de tests (xunit.runner.json) por estado estatico compartido en BudgetEngine.
- Se agrega cifrado DPAPI para datos sensibles de clientes en CRM (rut, telefono, email, direccion, notas) via `CrmDataProtector`.
- Se incorpora `System.Security.Cryptography.ProtectedData` para proteger datos CRM en reposo.
- Se agrega `.editorconfig` y cache de NuGet en workflow CI.
