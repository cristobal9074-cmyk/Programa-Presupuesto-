# Changelog

## 3.140.1

- Paquete fuente excluye `.git`, `.claude`, `.cursor` y `worktrees`
- `Create-SourcePackage.ps1` falla si el repositorio está sucio o no está en `master`/`main`
- Validación post-ZIP que rechaza rutas prohibidas en el artefacto
- `.claude/` ignorado en `.gitignore`

## 3.140.0

- Se centraliza versionado en Directory.Build.props como fuente única de verdad
- ProductVersionInfo.ProductVersion ahora se obtiene via Assembly.GetName().Version
- Se elimina version duplicada de PresupuestoElectrico.WinForms.csproj
- Se elimina dependencia huérfana LiveChartsCore.SkiaSharpView.WinForms
- Se implementa CreateSnapshot/ApplySnapshot en BudgetProjectSession delegando desde MainForm
- Se agregan campos RevisionPlano, Piso, Sector, Nota a MeasurementLineRow
- Se agregan columnas Rev, Piso, Sector, Nota a la grilla de medición en CubicacionPage
- Se refactoriza BudgetEngine extrayendo métodos helper (HasValuedCubicacionRow, AddMaterialTotalFromCubicacionRow, MaterialTotalForMaterialSummary)
- Se eliminan páginas legacy: MainForm.AnalisisGraficos, MainForm.AnalisisLiveCharts.Light, MainForm.AnalisisPro, MainForm.Mediciones, AnalisisProPage, ItemizadoPage
- Se limpian wiring de DI: IItemizadoPageService, ItemizadoPageService, ItemizadoViewModel
- Se simplifica NavigationService a solo páginas del flujo comercial activo
- Se simplifica MainForm.Pages, Shell, History, NavigationRedesign, ShellArchitectureBuilders
- Se agregan BudgetProjectSession persistence tests (11 tests nuevos)
- Se agregan BudgetEngine coverage tests
- Se actualiza .gitignore con *.db, logs/, coverage/, installer/Output, appsettings.*.local.json
- Se crean scripts/Validate-Release.ps1, Publish-Release.ps1
- Se crea documentación docs/RELEASE_PROCESS.md, docs/SMOKE_TEST.md
- Se actualiza workflow CI para leer versión desde Directory.Build.props
- Se corrige workflow para usar VersionPrefix en vez de ProductVersionInfo.cs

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
