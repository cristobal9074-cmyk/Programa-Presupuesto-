# Changelog

Las versiones siguen el formato `MAJOR.MINOR.PATCH` y corresponden a `Directory.Build.props` + `VersionSuffix`.

## 1.0.0-rc.3

### Confianza y distribución
- Pipeline Authenticode: `deploy/Sign-Authenticode.ps1`, CI con secretos, `-Sign` en builds
- Identidad Qubi Cost congelada: `Verify-ProductIdentity.ps1`, splash y PDF sin marca legacy
- QuestPDF: licencia declarada en `QuestPdfBootstrap` + `THIRD_PARTY_NOTICES.txt`
- Docs operativos actualizados: `AGENTS.md`, `RELEASE_PROCESS.md`, `SMOKE_TEST.md`, `WPF_COMPATIBILITY_REPORT.md`
- `Validate-Release.ps1` usa `QubiCostElectrical.Wpf.sln`

## 3.140.2

### Entrega reproducible
- NavegaciÃ³n pÃºblica limpia: `OrdenesCambio` deja de registrarse como ruta activa sin borrar datos legacy.
- Tests de indicadores econÃ³micos aislados del cache real de usuario.
- Controles de importaciÃ³n de cotizaciones usan tokens de tema en vez de `Color.White` directo.
- Suite Release validada localmente: 749 pruebas correctas.

## 3.140.1

### Calidad técnica
- Catches silenciosos reemplazados por `AppLog.Warning/Error` en todos los módulos
- 10 métodos `async void` fuera de eventos corregidos a `async Task`
- `Application.DoEvents()` eliminado de `LoadingForm`
- `HttpClient` directo reemplazado por instancia `static readonly`
- `DateTime.Now` centralizado en `AppClock` (reemplazable en tests) en 63 archivos
- `MessageBox.Show` en servicios enrutado a través de `ShellPresentationAccessor.Confirm/Alert`
- Columnas de grilla inicializadas una vez (no por cada recarga) en 6 pantallas
- Paralelismo de tests activado (`xunit.runner.json`)

### Arquitectura
- `SQLiteSchemaMigrator` dividido en `SqliteMigrationSteps`, `SqliteMigrationLedger`, `SqliteMigratorHelpers`
- UI de Versiones de presupuesto: crear, activar, renombrar, eliminar snapshots
- Versionado centralizado en `Directory.Build.props` como única fuente de verdad
- `ProductVersionInfo` lee esquema, formato y motor desde `AssemblyMetadata`
- Esquema SQLite en versión 20 (migración `CubicacionComposicion`)
- Navegación reorganizada en 5 etapas del flujo de presupuesto

### Infraestructura
- CI lee versión desde `Directory.Build.props` y genera artefactos con SHA-256
- Instalador Inno Setup compilado en CI (`installer/PresupuestoElectricoPRO.iss`)
- Paquete fuente con validación de rutas y rechazo si repositorio sucio
- `.claude/`, `.cursor/` y `worktrees` excluidos del paquete fuente y `.gitignore`

### Base inicial (desarrollo previo al release 3.140.1)
- Versionado del producto, base de datos, formato de proyecto y motor de cálculo
- Clean Architecture: Domain / Application / Infrastructure / WinForms
- Exportación PDF oferta, cubicación, DOCX carta de presentación
- 742 pruebas unitarias cubriendo motor, servicios, SQLite y UI de navegación
- Cifrado DPAPI para datos sensibles de clientes
- Autoguardado, backups rotativos SQLite, recuperación ante fallo
- Banco de precios, trazabilidad de precios, congelado de precios
- APU por partida, conjuntos eléctricos, plantillas de insumos
- Revisión final con checklist, alertas y acciones directas
- Dashboard KPI, workflow de estados, historial de cambios
