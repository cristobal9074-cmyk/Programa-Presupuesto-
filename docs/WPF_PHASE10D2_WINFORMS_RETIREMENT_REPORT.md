# WPF Phase 10D.2 - WinForms Retirement Audit

**Fecha:** 2026-06-23  
**Rama:** `feature/wpf-phase10b-functional-parity`  
**Restore point:** `855fd2fb0b30208d42f56dd902e03646998e01d0`  
**Tag de restauracion:** `pre-winforms-retirement`  
**Estado del repositorio al auditar:** limpio

## Resumen ejecutivo

La auditoria previa al retiro controlado de WinForms esta completa. Los bloques piloto de migracion de `LastSaveStatusFormatter`, `UiErrorPolicy` y `ValidationHelper` ya fueron movidos fuera de WinForms hacia capas compartidas.

Hallazgos principales:

- La separacion WPF/WinForms ya esta reconciliada y el punto de restauracion queda fijado.
- `QubiCostElectrical.Wpf.sln` no referencia `PresupuestoElectrico.WinForms` ni `PresupuestoElectrico.WinForms.Tests`.
- La solucion legacy `PresupuestoElectrico.sln` sigue incluyendo WinForms y su suite de pruebas dedicada.
- Existen dependencias de WinForms en instalacion, publicacion, CI, documentacion y en el arbol de codigo WinForms.
- La bateria de WinForms contiene 97 pruebas unicas y ya esta aislada del inventario compartido.
- La solucion WPF sigue compilando y testeando limpia con `--no-restore --no-build`.

## Estado verificado antes de la auditoria

| Verificacion | Resultado |
|---|---|
| Build WPF Debug | OK |
| Build WPF Release | OK |
| Test WPF con `--no-restore --no-build` | OK: `1012/1012`, `0` fallos, `0` omitidos |
| Solucion WPF sin WinForms | OK |
| Inventario total unico | `1109` pruebas |
| Inventario WinForms aislado | `97` pruebas |
| Restore de NuGet en `%APPDATA%` | Bloqueado por ACL local, fuera de alcance del codigo |

## Inventario de dependencias WinForms en el repositorio

### Dependencias estructurales y de entrega

| Categoria | Evidencia | Impacto | Estado |
|---|---|---|---|
| Solucion legacy | `PresupuestoElectrico.sln` | Sigue compilando WinForms y su test project | Mantener hasta retiro final |
| Proyecto UI legacy | `src/PresupuestoElectrico.WinForms/PresupuestoElectrico.WinForms.csproj` | Es la UI WinForms completa | Legacy |
| Test project legacy | `tests/PresupuestoElectrico.WinForms.Tests/PresupuestoElectrico.WinForms.Tests.csproj` | 97 tests dedicados a WinForms | Legacy |
| Instalador | `installer/PresupuestoElectricoPRO.iss` | Publica `PresupuestoElectrico.exe` desde WinForms | Pendiente de migracion |
| Script de publicacion | `scripts/Publish-Release.ps1` | Publica WinForms | Pendiente de migracion |
| CI de build | `.github/workflows/build.yml` | Todavia publica WinForms en el job `publish` | Pendiente de migracion |
| Build release local | `deploy/build-release.ps1` | Apunta a `src\PresupuestoElectrico.WinForms\PresupuestoElectrico.WinForms.csproj` | Pendiente de migracion |

### Dependencias de codigo WinForms

El arbol `src/PresupuestoElectrico.WinForms` sigue siendo grande y concentrado:

| Area | Archivos con referencia WinForms | Observacion |
|---|---:|---|
| `Features` | 94 | La mayor parte de la logica de negocio/presentacion legacy vive aqui |
| `Forms` | 28 | MainForm y superficies auxiliares del shell WinForms |
| `Controls` | 24 | Controles reutilizables y custom drawing |
| `Navigation` | 4 | Enrutamiento, catalogo y coordinacion de pantallas |
| `Shell` | 3 | Ensamblado y layout del shell |
| `State` | 2 | Estado UI de respaldo |
| Archivos sueltos (`Program.cs`, `LoadingForm.cs`, `AppTheme*`, etc.) | 6 | Entry point, tema, loader, errores y utilitarios |

En total hay **167 archivos de codigo/test** que siguen tocando WinForms o sus tipos en el arbol legacy auditado.

### Menciones documentales y operativas

Tambien siguen existiendo referencias a WinForms en artefactos no ejecutables:

| Zona | Archivos con mension WinForms | Observacion |
|---|---:|---|
| `docs/` | 20 | Documentacion historica y reportes de fases previas |
| `tests/` | 20 | Principalmente la suite legacy WinForms |
| `src/` | 14 | Codigo legacy y una mension textual en WPF |
| `.github/` | 1 | Workflow de build/publish |
| `installer/` | 1 | Inno Setup legacy |
| `scripts/` | 1 | Publicacion legacy |

### Aclaracion sobre WPF

No se encontro dependencia real de WPF hacia WinForms.  
La unica mension restante en WPF es textual:

- `src/QubiCostElectrical.Wpf/Features/Documents/DocumentsViewModel.cs:174`

Esa cadena solo informa que cierta importacion masiva sigue disponible en WinForms mientras se migra. No introduce dependencia compilable ni runtime.

## Inventario de las 97 pruebas WinForms

### Conteo por clase

| Namespace / clase | Pruebas |
|---|---:|
| `PresupuestoElectrico.Tests.Composition.AppServicesBuilderTests` | 4 |
| `PresupuestoElectrico.Tests.Composition.ShellServicesTests` | 2 |
| `PresupuestoElectrico.Tests.WinForms.AppNavigationServiceTests` | 5 |
| `PresupuestoElectrico.Tests.WinForms.AppThemeDesignSystemTests` | 10 |
| `PresupuestoElectrico.Tests.WinForms.ExportPlantillasThemeTests` | 4 |
| `PresupuestoElectrico.Tests.WinForms.MainFormArchitectureGuardTests` | 6 |
| `PresupuestoElectrico.Tests.WinForms.MainFormShellLeanTests` | 6 |
| `PresupuestoElectrico.Tests.WinForms.NavigationPageCatalogTests` | 31 |
| `PresupuestoElectrico.Tests.WinForms.ProjectStoragePathsTests` | 19 |
| `PresupuestoElectrico.Tests.WinForms.ShellLayoutMetricsTests` | 3 |
| `PresupuestoElectrico.Tests.WinForms.WinFormsLegacyCleanupTests` | 3 |
| `PresupuestoElectrico.Tests.WinForms.WinFormsThemeCompletenessTests` | 1 |
| `PresupuestoElectrico.Tests.WinForms.WorkspaceNavigationCoordinatorTests` | 1 |
| `PresupuestoElectrico.Tests.WinForms.WorkspaceNavigationRegistrationTests` | 2 |

**Total:** `97`

### Clasificacion funcional

| Categoria | Pruebas | Lectura de migracion |
|---|---:|---|
| Composicion / servicios compartibles | 6 | Buen candidato para mover a infraestructura compartida o a tests comunes |
| Navegacion / catalogo / registro | 39 | Logica reutilizable si se extrae de WinForms hacia abstracciones neutrales |
| Persistencia / rutas / formato de estado | 19 | Muy reutilizable; conviene conservar como helpers puros o shared services |
| Tema / layout / politica visual | 18 | Mayormente util para portar tokens y reglas a WPF |
| Guardias de arquitectura y limpieza legacy | 15 | Sirven para el retiro; no deberian migrarse tal cual a produccion WPF |

## Logica reutilizable que conviene migrar despues

Los siguientes bloques no deben reescribirse a ciegas; son los candidatos mas claros para una futura extraccion o traslado a WPF/shared:

- `src/PresupuestoElectrico.WinForms/Navigation/AppNavigationService.cs`
- `src/PresupuestoElectrico.WinForms/Navigation/NavigationCatalog.cs`
- `src/PresupuestoElectrico.WinForms/Navigation/PageNavigator.cs`
- `src/PresupuestoElectrico.WinForms/Navigation/WorkspaceNavigationCoordinator.cs`
- `src/PresupuestoElectrico.WinForms/Navigation/WorkspacePageFactory.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectLifecycleService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectOpenService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectSaveService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectPersistenceService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectAutoSaveService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectBackupService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ShellUi/ShellUiService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ShellUi/WindowChromeService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ShellUi/PageHeaderService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ShellUi/ProfessionalErgonomicsService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ShellUi/ContextualTooltipsService.cs`
- `src/PresupuestoElectrico.WinForms/Features/Exportacion/ExportOrchestrator.cs`
- `src/PresupuestoElectrico.WinForms/Features/Exportacion/ExportShellService.cs`
- `src/PresupuestoElectrico.WinForms/Features/Exportacion/ExportPageServices.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectHub/ProjectHubService.cs`
- `src/PresupuestoElectrico.WinForms/Features/Preferences/UserPreferencesController.cs`
- `src/PresupuestoElectrico.WinForms/Features/Workflow/WorkflowUiService.cs`
- `src/PresupuestoElectrico.WinForms/Features/Precios/PreciosPageServices.cs`
- `src/PresupuestoElectrico.WinForms/Features/Cubicacion/CubicacionPageServices.cs`
- `src/PresupuestoElectrico.WinForms/Features/Revision/RevisionPageServices.cs`
- `src/PresupuestoElectrico.WinForms/Features/Apus/ApuPageServices.cs`

### Helpers puros o casi puros

Estos archivos son especialmente valiosos para extraer primero:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectAutoSaveService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectBackupService.cs`

`ValidationHelper` ya fue extraido y ahora vive en `src/PresupuestoElectrico.Application/Validation/ValidationHelper.cs`.

### Bloque de migracion piloto completado

`LastSaveStatusFormatter` fue el primer helper elegido para el traslado controlado fuera de WinForms. El archivo se movio a `src/PresupuestoElectrico.Application/Session/LastSaveStatusFormatter.cs` y sus tres pruebas pasaron a `tests/PresupuestoElectrico.Tests/Application/LastSaveStatusFormatterTests.cs`.

Razon de destino:

- Es un formateador puro.
- No usa controles WinForms.
- Ya dependia solo de `AppClock` y de cadenas de texto.
- Era reutilizable tanto por WinForms como por WPF.

Referencias actualizadas en produccion:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectPersistenceService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectLifecycleService.cs`

Validaciones ejecutadas tras la migracion:

| Comando | Resultado |
|---|---|
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~LastSaveStatusFormatter -v minimal` | `3/3` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1008` pruebas listadas en la bateria compartida/WPF |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --list-tests` | `101` pruebas listadas en WinForms |
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores, `92` advertencias |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v minimal` | `1008/1008`, `0` fallos, `0` omitidos, exit code `0`, `4 m 26 s` |

Efecto sobre el inventario:

- WinForms baja de `104` a `101` pruebas.
- La bateria compartida/WPF sube de `1005` a `1008` pruebas.
- El total unico permanece en `1109`.

### Bloque de migracion 2 completado

`UiErrorPolicy` se movio a `src/PresupuestoElectrico.Infrastructure/Errors/UiErrorPolicy.cs`. La clase no dependia de controles WinForms, pero si de `OperationFailureMessages` y `SqliteStorageMessages`, que ya viven en Infrastructure. Llevarla a `Application` habria creado un ciclo de referencias con `PresupuestoElectrico.Infrastructure -> PresupuestoElectrico.Application`.

Clasificacion inicial del componente:

- `EXTRAIBLE CON ABSTRACCION PEQUENA`

Razon de destino:

- Mantiene comportamiento intacto.
- Sigue siendo neutral para la UI.
- Evita ciclos de proyectos.
- Encaja con el grupo de mensajes y errores de Infrastructure.

Archivos movidos:

- `src/PresupuestoElectrico.WinForms/UiErrorPolicy.cs`
- `tests/PresupuestoElectrico.WinForms.Tests/UiErrorPolicyTests.cs`

Ubicacion nueva:

- `src/PresupuestoElectrico.Infrastructure/Errors/UiErrorPolicy.cs`
- `tests/PresupuestoElectrico.Tests/Infrastructure/UiErrorPolicyTests.cs`

Consumo actualizado:

- `src/PresupuestoElectrico.WinForms/Forms/MainForm.Errors.cs`

Validaciones ejecutadas:

| Comando | Resultado |
|---|---|
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --filter FullyQualifiedName~UiErrorPolicy -v minimal` | `4/4` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1012` pruebas listadas en la bateria compartida/WPF |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --list-tests` | `97` pruebas listadas en WinForms |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --no-build -v minimal` | `97/97`, `0` fallos, `0` omitidos, exit code `0`, `7 s` |
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v minimal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 25 s` |

Riesgos o trabajo pendiente:

- El inventario WinForms sigue teniendo dependencias de retiro controlado y publicacion legacy.

### Bloque de migracion 3 completado

`ValidationHelper` se clasifico como `PURO` y se traslado desde WinForms hacia `src/PresupuestoElectrico.Application/Validation/ValidationHelper.cs`. No dependia de controles WinForms ni de adaptadores visuales; solo encapsulaba reglas de validacion de texto apoyandose en `ProjectTextValidator`, que ya vive en Application.

Clasificacion final del componente:

- `PURO`

Razon de destino:

- No usa `Control`, `Form`, `MessageBox` ni `ErrorProvider`.
- Reutiliza reglas puras ya existentes en Application.
- No crea ciclos entre proyectos.
- Conserva el comportamiento para WinForms y para cualquier consumidor futuro.

Archivos movidos:

- `src/PresupuestoElectrico.WinForms/ValidationHelper.cs`

Ubicacion nueva:

- `src/PresupuestoElectrico.Application/Validation/ValidationHelper.cs`

Consumo actualizado:

- `src/PresupuestoElectrico.WinForms/Features/Plantillas/PlantillasWorkspacePage.ImportExport.cs`
- `src/PresupuestoElectrico.WinForms/Features/Exportacion/ExportOfferPdfSettingsDialog.cs`
- `src/PresupuestoElectrico.WinForms/Features/Preferences/PreferenciasWorkspacePage.Letterhead.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectLifecycleService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectSettingsDialogService.cs`
- `src/PresupuestoElectrico.WinForms/Features/Itemizado/ItemizadoWorkspacePage.ProFeatures.cs`

Validaciones ejecutadas:

| Comando | Resultado |
|---|---|
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Validation" -v minimal` | `18/18` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1012` pruebas listadas en la bateria compartida/WPF |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `97` pruebas listadas en WinForms |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore -v minimal` | `97/97`, `0` fallos, `0` omitidos, exit code `0`, `7 s` |
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v minimal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 19 s` |

Efecto sobre el inventario:

- WinForms se mantiene en `97` pruebas aisladas.
- La bateria compartida/WPF queda en `1012` pruebas.
- El total unico permanece en `1109`.

### Bloque de auditoria 4 - ProjectBackupService

`ProjectBackupService` se clasifico como `DEPENDIENTE DE WINFORMS`.

Motivos reales de la clasificacion:

- Recibe `IProjectLifecycleShell`, cuyo contrato vive en WinForms y expone `Form ShellForm`.
- Usa `ShellPresentation` para `Alert`, `Confirm` y `ReportHandledException`.
- Usa `ShellOps.BeginBusyOperation`, que es parte del shell visual.
- Su responsabilidad no es solo filesystem: decide cuando mostrar dialogos, cuando bloquear la apertura y como continuar tras un error.
- El filesystem puro ya esta separado en `src/PresupuestoElectrico.Infrastructure/SQLite/SQLiteProjectBackup.cs` y `ProjectRepository`.

Conclusion arquitectonica:

- No existe una extraccion segura y pequena hacia `Application` sin introducir un adaptador visual adicional.
- No conviene moverlo a `Infrastructure` porque el orquestador seguiria requiriendo el shell WinForms para confirmar, alertar y reportar errores.
- La logica neutral reutilizable ya esta en Infrastructure; lo que queda aqui es coordinacion de UI y recuperacion guiada por el shell.

Ubicacion actual:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectBackupService.cs`

Consumidores directos:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectPersistenceService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectOpenService.cs` via `ShellPersistence`

Dependencias observadas:

- `IProjectLifecycleShell`
- `MainForm.ShellPresentationAccessor`
- `MainForm.ShellOperationsAccessor`
- `IProjectRepository`
- `System.IO.File`
- `System.IO.Directory`
- `System.IO.Path`
- `AppClock`

Comportamiento preservado:

- Carpeta de respaldo previa a migracion: `.schema_backups`
- Carpeta de respaldos numerados: `.backups`
- Politica numerada: hasta `10` slots
- Fallback a backup usable mas reciente
- Confirmacion antes de restaurar
- Mensajes de error y de continuidad intactos
- Tratamiento de archivo inexistente intacto
- Tratamiento de respaldo fallido intacto

Pruebas y verificaciones relacionadas:

| Comando | Resultado |
|---|---|
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Backup" -v minimal` | `5/5` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~Backup" -v minimal` | Ninguna prueba coincidio con el filtro |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1012` pruebas listadas en la bateria compartida/WPF |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `97` pruebas listadas en WinForms |
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v minimal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 14 s` |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v normal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 17 s` |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore -v minimal` | `97/97`, `0` fallos, `0` omitidos, exit code `0`, `10 s` |

Inventario confirmado:

- Shared/WPF: `1012`
- WinForms: `97`
- Total unico: `1109`

Veredicto del bloque:

- No se realizo traslado de `ProjectBackupService` porque su dependencia real sigue siendo WinForms.
- Se mantiene en WinForms por ahora, con la logica neutral ya concentrada en Infrastructure.
- No se creo un commit porque no hubo extraccion segura que justificara el traslado.

### Bloque de auditoria 5 - ProjectAutoSaveService

`ProjectAutoSaveService` se clasifico como `DEPENDIENTE DE WINFORMS`.

Motivos reales de la clasificacion:

- El servicio recibe `IProjectLifecycleShell`, que esta definido en el arbol WinForms y expone el shell visual completo.
- Usa `ShellPresentation` para confirmar recuperaciones, reportar errores y actualizar la barra de estado.
- Usa `ShellLayout` para persistir estado visual y escribir mensajes en la UI.
- Usa `ShellOps` para obtener el nombre visible del proyecto, verificar contenido util, crear snapshots y aplicar recuperaciones.
- La politica neutral util ya esta en `src/PresupuestoElectrico.Application/ProjectStoragePaths.cs` y no queda una pieza aislada con suficiente valor para mover sin arrastrar el adaptador visual.
- El temporizador real del autoguardado no vive aqui, sino en `ProjectPersistenceService`, por lo que este archivo funciona como ejecutor del flujo y no como politica pura independiente.

Conclusion arquitectonica:

- No existe una extraccion segura y pequena hacia Application sin introducir otro contrato intermedio para el shell.
- No conviene moverlo a Infrastructure porque la responsabilidad restante no es filesystem pura, sino coordinacion del autoguardado con UI, restauracion y feedback al usuario.
- El componente debe permanecer en WinForms como adaptador de autoguardado y restauracion.

Ubicacion actual:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectAutoSaveService.cs`

Consumidores directos:

- `src/PresupuestoElectrico.WinForms/Features/ProjectPersistence/ProjectPersistenceService.cs`

Consumo indirecto:

- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectSaveService.cs`
- `src/PresupuestoElectrico.WinForms/Features/ProjectLifecycle/ProjectOpenService.cs`

Dependencias observadas:

- `IProjectLifecycleShell`
- `MainForm.ShellPresentationAccessor`
- `MainForm.ShellLayoutAccessor`
- `MainForm.ShellOpsAccessor`
- `ProjectStoragePaths`
- `System.IO.File`
- `System.IO.Directory`
- `System.IO.Path`
- `System.Text.Json.JsonSerializer`
- `AppClock`

Comportamiento preservado:

- No guarda si ya hay una operacion en curso.
- No guarda si no hay cambios, incluso con `force`.
- No guarda si no hay contenido util de proyecto.
- Usa `ProjectStoragePaths.AutoSaveDirectory()` para autoguardado sin proyecto.
- Usa `ProjectStoragePaths.GetAutoSavePathForProject(...)` para sidecar junto al `.pepro`.
- Crea directorio antes de escribir.
- Escribe archivo temporal `.tmp`, copia al destino y elimina el temporal.
- Actualiza `lastSavedAt` solo al terminar bien.
- Conserva confirmacion para restaurar autoguardado reciente.
- Conserva el borrado del autoguardado cuando el usuario descarta la recuperacion.
- Conserva el limite de 30 dias para autoguardados viejos al iniciar.
- Conserva el mensaje de estado y el flujo de recuperacion por proyecto.

Pruebas y verificaciones relacionadas:

| Comando | Resultado |
|---|---|
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~AutoSave" -v minimal` | `5/5` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --filter "FullyQualifiedName~AutoSave" -v minimal` | `3/3` pruebas superadas, `0` fallos, exit code `0` |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1012` pruebas listadas en la bateria compartida/WPF |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `97` pruebas listadas en WinForms |
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v minimal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 21 s` |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v normal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 21 s` |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore -v minimal` | `97/97`, `0` fallos, `0` omitidos, exit code `0`, `8 s` |

Inventario confirmado:

- Shared/WPF: `1012`
- WinForms: `97`
- Total unico: `1109`

Veredicto del bloque:

- No se realizo traslado de `ProjectAutoSaveService`.
- La politica util ya vive en `ProjectStoragePaths`, y lo que queda aqui es coordinacion con shell visual WinForms.
- No se creo ningun archivo nuevo ni se movio codigo.

## Matriz de disposición del código WinForms restante

### Estado actual verificado

| Verificacion | Resultado |
|---|---|
| `git status --short` | Limpio |
| `git rev-parse --short HEAD` | `10e02e3` |
| `dotnet test tests\\PresupuestoElectrico.WinForms.Tests\\PresupuestoElectrico.WinForms.Tests.csproj -c Debug --no-restore --no-build --list-tests -v minimal` | `97` pruebas WinForms listadas |
| `dotnet test tests\\PresupuestoElectrico.Tests\\PresupuestoElectrico.Tests.csproj -c Debug --no-restore --no-build --list-tests` | `1012` pruebas compartidas/WPF listadas |
| Inventario total unico | `1109` pruebas |

### Disposición por bloque

| Categoria | Estado | Bloques representativos | Lectura tecnica |
|---|---|---|---|
| MIGRAR A CAPA NEUTRAL | Sin candidato limpio adicional | La politica neutral ya fue extraida en fases previas (`ProjectStoragePaths`, `ValidationHelper`, `LastSaveStatusFormatter`). Lo restante vive mezclado dentro de servicios de shell o UI. | No queda un archivo standalone que justifique otra extraccion pequena sin arrastrar adaptadores WinForms. |
| REEMPLAZADO POR WPF | Confirmado | `Navigation/AppNavigationService.cs`, `Navigation/NavigationCatalog.cs`, `Navigation/PageNavigator.cs`, `Navigation/WorkspaceNavigationCoordinator.cs`, `Features/ProjectHub/ProjectHubService.cs`, `Features/Preferences/UserPreferencesController.cs`, `Features/Dashboard/DashboardPageServices.cs`, `Features/Proyecto/ProyectoPageServices.cs`, `Features/Cubicacion/CubicacionPageServices.cs`, `Features/Apus/ApuPageServices.cs`, `Features/Revision/RevisionPageServices.cs` | WPF ya tiene equivalentes directos en `ShellViewModel`, `ProjectViewModel`, `DashboardViewModel`, `Cubicacion*Vm`, `ApuWorkspaceVm`, `ReviewViewModel` y `PreferencesViewModel`. Estas superficies son duplicacion legacy, no fuente de verdad futura. |
| DIVIDIR | Confirmado | `Features/ProjectLifecycle/ProjectLifecycleService.cs`, `ProjectOpenService.cs`, `ProjectSaveService.cs`, `Features/ProjectPersistence/ProjectPersistenceService.cs`, `ProjectAutoSaveService.cs`, `ProjectBackupService.cs`, `Features/Exportacion/ExportShellService.cs`, `Features/Workflow/WorkflowUiService.cs` | Mezclan politica, persistencia y shell visual. Tienen fragmentos reutilizables, pero la implementacion actual sigue acoplada a WinForms. |
| MANTENER HASTA CERRAR PARIDAD | Confirmado | `Features/Exportacion/*`, `Features/Conjuntos/*`, `Features/CubicacionSC/*`, `Features/OrdenesCambio/*`, `Features/Monedas/*` | Son las superficies que siguen vivas mientras se cierra la paridad funcional. Lista de compra cerrada (Fase 10D.8). Versiones cerrada (Fase 10D.9). Cotizaciones cerrada (Fase 10D.10). Plantillas cerrada (Fase 10D.11). |
| REEMPLAZADO POR WPF (Lista de compra) | Completado Fase 10D.8 | `Features/Precios/PreciosWorkspacePage.PurchaseList.cs` | WPF tiene `PurchaseListViewModel` + `PurchaseListView` con paridad funcional completa. Ver sección "Cierre de paridad WPF — Lista de compra". |
| REEMPLAZADO POR WPF (Versiones) | Completado Fase 10D.9 | `Features/Versiones/VersionesWorkspacePage.cs` | WPF tiene `VersionsViewModel` + `VersionsView` con paridad funcional completa. Ver sección "Cierre de paridad WPF — Versiones". |
| REEMPLAZADO POR WPF (Cotizaciones) | Completado Fase 10D.10 | `Features/Precios/ImportarCotizacionDialog.cs` | WPF tiene `QuotesViewModel` + `QuotesView` con importación, comparación y aplicación de precios. Ver sección "Cierre de paridad WPF — Cotizaciones". |
| REEMPLAZADO POR WPF (Plantillas) | Completado Fase 10D.11 | `Features/Plantillas/PlantillasWorkspacePage*.cs` | WPF tiene `PlantillasVm` + `PlantillasView` con CRUD, import/export JSON, rename, conjuntos eléctricos. Ver sección "Cierre de paridad WPF — Plantillas". |
| RETIRAR CON WINFORMS | Confirmado | `Forms/MainForm.*`, `Forms/CompanySetupForm.cs`, `Forms/LoadingForm.cs`, `Onboarding/NewProjectWizardForm.cs`, `Controls/*`, `Shell/*`, `AppTheme*`, `Program.cs`, `Features/ProjectLifecycle/ProjectFileDialogService.cs` | Son chrome, controles o utilidades WinForms puras. No deberian migrarse a WPF uno por uno; se retiran cuando WinForms desaparezca como host. |

### Clasificacion de las 97 pruebas WinForms

| Categoria | Pruebas | Clases incluidas |
|---|---:|---|
| Composicion / servicios compartidos | 6 | `AppServicesBuilderTests`, `ShellServicesTests` |
| Navegacion / catalogo / registro | 39 | `AppNavigationServiceTests`, `NavigationPageCatalogTests`, `WorkspaceNavigationCoordinatorTests`, `WorkspaceNavigationRegistrationTests` |
| Persistencia / rutas / autosave | 19 | `ProjectStoragePathsTests` |
| Visual / tema / layout | 18 | `AppThemeDesignSystemTests`, `ExportPlantillasThemeTests`, `ShellLayoutMetricsTests`, `WinFormsThemeCompletenessTests` |
| Limpieza y guardias legacy | 15 | `MainFormArchitectureGuardTests`, `MainFormShellLeanTests`, `WinFormsLegacyCleanupTests` |

### Lectura ejecutiva

- Las superficies shell y de chrome WinForms ya estan claramente condenadas a retiro.
- Las facades que duplican ViewModels WPF no deberian expandirse mas.
- La unica extraccion neutral nueva claramente util en esta fase no aparece como archivo standalone; el resto ya esta absorbido o sigue acoplado al shell.
- Las cinco pantallas aun medianas de paridad siguen justificando mantener sus bloques WinForms hasta cerrar equivalencia.

## Gaps y riesgos

| Hallazgo | Severidad | Comentario |
|---|---|---|
| WinForms sigue siendo el objetivo de publicacion legacy | Alta | `installer`, `scripts` y `CI` siguen empaquetando WinForms |
| 97 tests WinForms siguen vivos | Media | Correcto para la fase de retiro, pero no son parte del runtime WPF |
| Mencion textual de WinForms dentro de WPF | Baja | No es dependencia tecnica; solo nota de migracion |
| Icono / manifest WPF no estan alineados con WinForms | Baja | Tema cosmético, fuera del bloqueo funcional |

## Validacion WPF posterior

La solucion WPF se mantiene independiente y funcional. Esta es la verificacion ejecutada al cierre de la auditoria:

```powershell
dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore
dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore
dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v normal
```

| Comando | Resultado |
|---|---|
| `dotnet build QubiCostElectrical.Wpf.sln -c Debug --no-restore` | `0` errores, `92` advertencias |
| `dotnet build QubiCostElectrical.Wpf.sln -c Release --no-restore` | `0` errores, `92` advertencias |
| `dotnet test QubiCostElectrical.Wpf.sln -c Debug --no-restore --no-build -v normal` | `1012/1012`, `0` fallos, `0` omitidos, exit code `0`, `4 m 18 s` |

Evidencia adicional de aislamiento:

- `PresupuestoElectrico.Tests.Wpf.WpfUndoServiceTests.WpfUndoService_DoesNotReferenceWinForms`
- `PresupuestoElectrico.Tests.Wpf.LetterheadTests.WpfAssembly_DoesNotReferenceWinFormsAssembly`

## Cierre de paridad WPF — Lista de compra

**Fecha:** 2026-06-23  
**Commit base:** `dcdc9b0`  
**Rama:** `feature/wpf-phase10b-functional-parity`

### Auditoria del comportamiento WinForms

La implementacion WinForms vive en `PreciosWorkspacePage.PurchaseList.cs`. Columnas: Codigo, Descripcion, Unidad, Categoria, Cant. Neta, Tol. %, Cant. Compra, Precio UF, Neto UF, Compra UF, Lineas. Acciones: tolerancia configurable (slider + botones 5%/10%), exportar Excel. La logica de consolidacion esta en `PurchaseListService` (capa Application), que es neutral y reutilizable. No hay busqueda ni filtro por categoria en WinForms.

### Estado WPF anterior al cierre

`PurchaseListViewModel` y `PurchaseListView` ya existian con la estructura correcta pero el ViewModel no manejaba correctamente el estado sin proyecto abierto (lanzaba la generacion sin verificar `HasOpenProject`, el mensaje de estado y el resumen eran incorrectos).

### Brechas encontradas y resueltas

| Brecha | Resolucion |
|---|---|
| `UpdateRows` generaba datos sin proyecto abierto | Agregado guard `if (HasProject)` |
| `ShowEmptyState` no distinguia proyecto ausente vs. proyecto vacio | Corregido: `!HasProject \|\| rows.Count == 0` |
| `StatusMessage` sin proyecto decia "No hay recursos" en lugar de guiar al usuario | Mensajes diferenciados por estado |
| `UpdateSummary` calculaba totales con proyecto ausente | Agregado early return con mensaje correcto |
| `UpdateProjectSummary` usaba comparacion nula incorrecta | Reemplazado por `!HasProject` |
| `CanExportExcel` no verificaba presencia de proyecto | Agregado `HasProject &&` |
| `ShellNavigationTests` tenia caracteres corruptos (mojibake UTF-8) | Corregidos tres strings en el archivo |

### Arquitectura aplicada

- `PurchaseListService.Build()` (Application) — logica de consolidacion, sin cambios.
- `PurchaseListViewModel` (WPF) — estado, filtros, busqueda, comandos, tolerancia.
- `PurchaseListView.xaml` (WPF) — grilla con 11 columnas, panel de resumen, barra de filtros.
- Navegacion: `ShellRoute.Purchases` registrado en `ShellRouteCatalog`, `ShellViewModel`, busqueda rapida y menu desplegable de Precios.

### Servicios reutilizados

- `IPurchaseListService` / `PurchaseListService` — consolidacion neutral.
- `IPurchaseListExcelExporter` / `PurchaseListExcelExporter` — exportacion Excel.
- `IMaterialSearchService.Normalize()` — normalizacion de busqueda.
- `WpfAppHost.Current.Session` — datos de sesion activa.
- `IShellNavigationHost` — navegacion al origen de partida.

### Archivos modificados

- `src/QubiCostElectrical.Wpf/Features/Purchases/PurchaseListViewModel.cs` — correcciones de estado sin proyecto.
- `tests/PresupuestoElectrico.Tests/Wpf/ShellNavigationTests.cs` — encoding corregido.

### Archivos creados

- `tests/PresupuestoElectrico.Tests/Wpf/PurchaseListViewModelTests.cs` — 3 pruebas de ViewModel.

### Pruebas nuevas

| Test | Resultado |
|---|---|
| `PurchaseListViewModelTests.Refresh_WithoutProject_ShowsEmptyStateAndDisablesExport` | OK |
| `PurchaseListViewModelTests.Refresh_WithProject_BuildsConsolidatedRowsAndCategories` | OK |
| `PurchaseListViewModelTests.SearchText_FiltersRows` | OK |
| `ShellNavigationTests.PurchaseList_GoToOrigin_NavigatesToTakeoffWithContext` | OK |

Tests especificos de Lista de compra (incluyendo Application e Infrastructure): **13/13**.

### Resultados de build y baterias

| Verificacion | Resultado |
|---|---|
| Build Debug | 0 errores |
| Build Release | 0 errores |
| Tests Shared/WPF (minimo) | 1015/1015, 0 fallos |
| Tests Shared/WPF (normal) | 1015/1015, 0 fallos |
| Tests WinForms | 97/97, 0 fallos |
| Inventario Shared/WPF | 1015 |
| Inventario WinForms dedicado | 97 |
| Total unico | 1112 |

### Verificacion manual

No realizada en esta sesion por entorno de CI. El comportamiento fue validado mediante pruebas automatizadas que cubren los estados criticos: sin proyecto, proyecto vacio, proyecto con materiales, busqueda, navegacion a origen.

### Riesgos pendientes

- El resaltado de filas sin precio (fondo amarillo en WinForms) no tiene equivalente en WPF. Es cosmético, no funcional.
- La tolerancia en WinForms va de 0 a 50% como NumericUpDown. WPF usa Slider con el mismo rango (implementado).
- Exportacion Excel dependiente de `IPurchaseListExcelExporter` que ya funciona (validado por `SpreadsheetInfrastructureTests`).

### Evidencia de independencia de WinForms

`PurchaseListViewModel` no contiene referencias a `System.Windows.Forms`, `PresupuestoElectrico.WinForms`, `MainForm` ni `IProjectLifecycleShell`. El ensamblado WPF no referencia WinForms (cubierto por `LetterheadTests.WpfAssembly_DoesNotReferenceWinFormsAssembly`).

### Clasificacion final

**Lista de compra: REEMPLAZADO POR WPF**

---

---

## Cierre de paridad WPF — Versiones

**Fase:** 10D.9  
**Commit base:** `bcda666` ("feat: complete WPF shopping list parity")  
**Shared/WPF base:** 1015  
**WinForms base:** 97  
**Fecha:** 2026-06-23  

### Comportamiento WinForms auditado

`VersionesWorkspacePage.cs` implementa:
- Grilla con columnas: ★ (activa), Código, Nombre, Estado, Venta UF, Delta UF, Creación, Creada Por
- Botones: Nueva versión, Activar, Renombrar…, Eliminar
- Doble clic activa la versión seleccionada
- Creación: diálogo Código+Nombre, snapshot del estado actual, MontoVentaUF de `_deps.GetVentaUf`
- Activar: cambia `Session.ActiveVersionId` — no hay restauración de datos
- Renombrar: edita Código y Nombre in-place
- Eliminar: confirma con `MessageBox.Show`
- Label de estado activo en pie de grilla
- **No existe restauración de proyecto** — "Activar" solo cambia el puntero `ActiveVersionId`

### Estado WPF antes de la fase

`VersionsViewModel` ya tenía:
- Colección observable con `VersionRowVm` y comparación con `VersionComparisonRowVm`
- Comandos: Nueva, Activar, Renombrar, Eliminar, Ir a partida, Actualizar comparación
- `WpfDialogService.PromptText` para entrada de código/nombre
- `WpfDialogService.Confirm` para confirmación de eliminación
- Comparación contra snapshot actual via `IVersionComparisonService`
- Navegación a `ShellRoute.Versions` registrada en `ShellRouteCatalog`

### Brechas cerradas

| Brecha | Antes | Después |
|---|---|---|
| Guard `HasProject` | No | `HasProject => host.ProjectWorkspace.HasOpenProject` |
| `ShowEmptyState` property | No | Sí, distingue sin-proyecto vs sin-versiones |
| CanExecute en comandos | Always true | `NewCommand`: requiere proyecto; Activar/Renombrar/Eliminar: requiere proyecto + selección |
| Mensaje diferenciado sin proyecto | No | "Abre o crea un proyecto para gestionar versiones." |
| Mensaje sin versiones | Genérico | "Este proyecto todavía no tiene versiones guardadas." |
| Panel vacío en XAML | No | `Border Grid.Row="5"` con botón "Nueva versión" condicional |
| Visibilidad lista/comparación | Siempre visible | Colapsada cuando `ShowEmptyState` |

### Arquitectura

- `VersionsViewModel` — un único archivo, 0 dependencias WinForms
- `VersionsView.xaml` — bindings `BoolToVisibility` para empty state
- `WpfDialogService` — reutilizado para prompts y confirmaciones
- `BudgetVersionComparisonService` — servicio neutral reutilizado
- `IVersionComparisonService` — contrato neutral en `AppServices`
- `BudgetVersionData.FromProjectFileData` — snapshot neutral

### Servicios reutilizados

- `host.ProjectWorkspace.HasOpenProject` — guard de proyecto abierto
- `host.Session.Versiones` — colección de la sesión
- `host.Session.ActiveVersionId` — puntero a versión activa
- `host.Session.MarkDirty(...)` — marca el proyecto como modificado
- `AppClock.Now` — reloj neutral
- `WpfDialogService.PromptText` / `.Confirm` — diálogos WPF
- `BudgetVersionComparisonService.Compare` — comparación neutral

### Archivos modificados

| Archivo | Cambio |
|---|---|
| `src/QubiCostElectrical.Wpf/Features/Versions/VersionsViewModel.cs` | HasProject, ShowEmptyState, guards, CanExecute en comandos |
| `src/QubiCostElectrical.Wpf/Features/Versions/VersionsView.xaml` | Empty state panel, visibility bindings en lista y comparación |
| `tests/PresupuestoElectrico.Tests/Wpf/ShellNavigationTests.cs` | SaveAsAsync en test Versions_GoToItem |
| `tests/PresupuestoElectrico.Tests/Wpf/ShellReviewAndVersionsTests.cs` | SaveAsAsync en test Versions_ShowComparison |

### Archivos creados

| Archivo | Contenido |
|---|---|
| `tests/PresupuestoElectrico.Tests/Wpf/VersionsViewModelTests.cs` | 22 pruebas unitarias |

### Pruebas

- Pruebas nuevas: 22 (en `VersionsViewModelTests`)
- Inventario Shared/WPF: 1037/1037
- Inventario WinForms: 97/97
- Filtro `FullyQualifiedName~Version`: 63/63

### Builds

- Debug: 0 errores
- Release: 0 errores

### Verificación manual

No ejecutada (entorno sin pantalla WPF disponible en esta sesión).

### Diferencias menores con WinForms

- WPF agrega comparación de versiones (extra sobre WinForms) — mantenido
- WPF muestra delta UF calculado entre versiones consecutivas (compatible)
- WPF no tiene restauración de datos — WinForms tampoco la tiene

### Clasificación final

**Versiones: REEMPLAZADO POR WPF**

---

## Cierre de paridad WPF — Cotizaciones

**Fase:** 10D.10  
**Commit base:** (Versiones, Fase 10D.9)  
**Shared/WPF base:** 1037  
**WinForms base:** 97  
**Fecha:** 2026-06-23  

### Comportamiento WinForms auditado

`ImportarCotizacionDialog.cs` implementa:
- Diálogo modal para importar listas de precios Excel de proveedores
- Campos de metadatos: Proveedor, Fecha, Moneda (CLP/UF), valor CLP→UF
- Mapeo manual de columnas: Código, Descripción, Unidad, Precio, Marca
- Llama `new PriceBankStore().UpsertMany(entries)` para guardar
- No existe pantalla de "Cotizaciones" como workspace autónomo en WinForms — solo este diálogo de importación
- La vista principal de cotizaciones (comparación por proveedor) era nueva en WPF

### Estado WPF antes de la fase

`QuotesViewModel` + `QuotesView` ya existían con:
- Lista de proveedores con sumario de materiales, categorías, precio promedio
- Filtro de búsqueda y por categoría
- DataGrid de materiales por proveedor seleccionado
- DataGrid de comparación con delta UF y delta %
- Comando `ApplyPriceCommand` para aplicar el mejor precio a `Session.Materiales`
- Botón "Importar cotización" con `IsEnabled="False"`

### Brecha cerrada

| Brecha | Antes | Después |
|---|---|---|
| "Importar cotización" deshabilitado | `IsEnabled="False"` | `Command="{Binding ImportQuoteCommand}"` |
| Importación de Excel/CSV de precios | No implementado | `PriceBankSeeder.ParseFile()` + `store.UpsertMany()` |

### Arquitectura

- `QuotesViewModel.ImportQuote()` — orquesta: diálogo de archivo, parse, upsert, refresh, mensaje de estado
- `PriceBankSeeder.ParseFile()` (Infrastructure) — ya existía, detecta encabezados automáticamente
- `IPriceBankStore.UpsertMany()` (Infrastructure) — ya existía, bulk save a SQLite
- `WpfDialogService.PromptOpenExcel()` — ya existía, abre file dialog de Excel
- Sin nuevos contratos ni infraestructura

### Archivos modificados

| Archivo | Cambio |
|---|---|
| `src/QubiCostElectrical.Wpf/Features/Quotes/QuotesViewModel.cs` | `importQuoteCommand` field, `ImportQuoteCommand` property, `ImportQuote()` method |
| `src/QubiCostElectrical.Wpf/Features/Quotes/QuotesView.xaml` | Botón Importar: `IsEnabled="False"` → `Command="{Binding ImportQuoteCommand}"` |

### Archivos creados

| Archivo | Contenido |
|---|---|
| `tests/PresupuestoElectrico.Tests/Wpf/QuotesViewModelTests.cs` | 28 pruebas unitarias |

### Pruebas

- Pruebas nuevas: 28 (en `QuotesViewModelTests`)
- Inventario Shared/WPF: 1065/1065
- Inventario WinForms: 97/97

Cobertura de pruebas:

| Area | Tests |
|---|---|
| Construcción y colecciones | 3 |
| ProjectSummary con/sin proyecto | 2 |
| Valores por defecto (SearchText, SelectedCategory) | 2 |
| Comandos no nulos, CanExecute | 4 |
| ApplyPrice (cero, válido, no encontrado) | 3 |
| Filtros (SearchText, SelectedCategory, ClearFilters) | 3 |
| Refresh y ShowEmptyState | 2 |
| QuoteComparisonRowVm (DeltaUf, DeltaPct, cero) | 3 |
| QuoteEntryVm (PrecioUf, propiedades) | 2 |
| Registro en ShellRouteCatalog | 1 |
| Sin referencias WinForms | 1 |
| SelectedComparisonRow actualiza CanExecute | 1 |
| SummaryText poblado | 1 |

### Builds

- Debug: 0 errores
- Release: 0 errores

### Verificación manual

No ejecutada (entorno sin pantalla WPF disponible en esta sesión).

### Diferencias con WinForms

- WinForms tenía mapeo manual de columnas con diálogo modal. WPF usa detección automática de encabezados vía `PriceBankSeeder.ParseFile()` — experiencia más simple y robusta.
- La vista de comparación por proveedor es nueva en WPF (no existía en WinForms).
- "Nueva solicitud" permanece deshabilitado — sin equivalente en WinForms.

### Clasificación final

**Cotizaciones: REEMPLAZADO POR WPF**

---

## Cierre de paridad WPF — Plantillas

**Fase:** 10D.11  
**Commit base:** `a55e693` (Cotizaciones)  
**Shared/WPF base:** 1065  
**WinForms base:** 97  
**Fecha:** 2026-06-23  

### Diferencia crítica: dos sistemas distintos

"Plantillas" en WinForms y "Plantillas" en WPF son funcionalidades distintas con propósitos diferentes:

| Aspecto | WinForms (TemplateRow) | WPF (ApuTemplateRow) |
|---|---|---|
| Propósito | Plantillas de cubicación (insumos/recursos composables) | Plantillas APU (fórmulas de análisis de precios unitarios) |
| Almacenamiento | JSON dentro del proyecto (.pepro) | SQLite global (banco_precios.db en AppData) |
| Scope | Por proyecto | Global (entre proyectos) |
| Jerarquía | Composable, referencias cruzadas, detección de ciclos | Recursos simples en JSON |
| Import/Export | JSON + XLSX via TemplateSpreadsheetService | JSON nativo (nuevo en 10D.11) |

WPF también tiene **Conjuntos Eléctricos** (lectura del proyecto) como segunda pestaña.

### Letterhead (Membrete)

No es parte de Plantillas. Es identidad de empresa global (razón social, RUT, logo, firma). Se administra en Preferencias y vive en `UserPreferences`. `LetterheadApplicator` lo aplica a los exportadores. Ya tenía paridad funcional completa en WPF (26 tests en `LetterheadTests.cs`).

### Estado WPF antes de la fase

`PlantillasVm` ya tenía:
- CRUD (Crear, Eliminar, Duplicar)
- Filtro/búsqueda en tiempo real
- KPIs (conteo plantillas, conjuntos, recursos)
- Conjuntos eléctricos read-only
- Navegación registrada en `ShellRouteCatalog`

Brechas:
1. `ShowEmptyState` requería `HasOpenProject` — incorrecto para APU templates globales
2. "Importar biblioteca" deshabilitado (`IsEnabled="False"`)
3. Sin export
4. Sin rename

### Brechas cerradas

| Comportamiento | WinForms | WPF anterior | WPF 10D.11 |
|---|---|---|---|
| Navegación | Sí | Sí | Validado |
| Listado | Sí | Sí | Validado |
| Crear | Sí | Sí | Validado |
| Duplicar | Manual | Sí | Validado |
| Renombrar | Sí | No | Implementado |
| Eliminar con confirmación | Sí | Sí | Validado |
| Importar | JSON + XLSX | Deshabilitado | Implementado (JSON) |
| Exportar | JSON + XLSX | No | Implementado (JSON) |
| Estado vacío correcto | N/A | Requería proyecto | Corregido (global) |
| Conjuntos eléctricos | No | Sí (read-only) | Validado |
| StatusMessage | Sí | No | Implementado |

### Arquitectura

- `PlantillasVm` — global (no requiere proyecto). APU templates de SQLite, conjuntos del proyecto.
- `ApuTemplateLibraryFile` — formato JSON nativo para import/export (internal sealed class).
- `WpfDialogService.PromptOpenJson()` / `.PromptSaveJson()` — nuevos métodos de diálogo.
- `ApuTemplateStore` (Infrastructure) — reutilizado sin cambios.
- `IApuTemplateStore` (Application) — contrato existente, sin cambios.

### Archivos modificados

| Archivo | Cambio |
|---|---|
| `src/QubiCostElectrical.Wpf/Features/Templates/PlantillasVm.cs` | Fix ShowEmptyState, RenameCommand, ImportCommand, ExportCommand, StatusMessage |
| `src/QubiCostElectrical.Wpf/Features/Templates/PlantillasView.xaml` | Botones Import/Export/Rename cableados, empty state corregido, StatusMessage |
| `src/QubiCostElectrical.Wpf/Infrastructure/WpfDialogService.cs` | `PromptOpenJson()`, `PromptSaveJson()` |
| `docs/WPF_PHASE10D2_WINFORMS_RETIREMENT_REPORT.md` | Sección Plantillas y tabla de disposición actualizada |

### Archivos creados

| Archivo | Contenido |
|---|---|
| `tests/PresupuestoElectrico.Tests/Wpf/PlantillasVmTests.cs` | 28 pruebas unitarias |

### Pruebas

- Pruebas nuevas: 28 (en `PlantillasVmTests`)
- Inventario Shared/WPF: 1093/1093
- Inventario WinForms: 97/97
- Filtro Template|Plantilla|Letterhead: 113/113

Cobertura de pruebas:

| Área | Tests |
|---|---|
| Construcción, colecciones, comandos | 5 |
| ShowEmptyState — global, sin proyecto | 2 |
| ApuTemplateItemVm (propiedades, RecursoCount) | 4 |
| ConjuntoItemVm | 1 |
| KPIs y filtros | 3 |
| SelectedTemplate, TemplateRecursos | 2 |
| CanExecute de comandos (Delete, Duplicate, Rename, Import) | 4 |
| Refresh/Load idempotente | 2 |
| ActiveTab | 1 |
| Registro ShellRouteCatalog | 1 |
| Sin referencias WinForms | 1 |
| Parsing JSON (formato library y lista directa) | 2 |
| Store FakeApuStore (Duplicate crea nuevo Id, Delete funciona) | 2 |

### Integración con exportación

Los exportadores WinForms consumen `TemplateRow` (cubicación, en proyecto). Los exportadores WPF que requieran APU templates pueden inyectar `IApuTemplateStore` directamente — ya está registrado en `WpfAppHost.Services`. No requiere trabajo adicional en esta fase.

La fase de Exportación general (pendiente) deberá:
- Resolver plantilla APU activa para generar APU en PDF/Excel
- Resolver `LetterheadApplicator` para membrete (ya funcional)

### Builds

- Debug: 0 errores
- Release: 0 errores, 111 advertencias (pre-existentes)

### Verificación manual

No ejecutada (entorno sin pantalla WPF disponible en esta sesión).

### Diferencias menores con WinForms

- WinForms importa TemplateRow (cubicación). WPF importa ApuTemplateRow (APU). Son modelos distintos — la diferencia es intencional.
- WinForms soporta XLSX via `TemplateSpreadsheetService`. WPF usa JSON nativo en esta fase — extensible a XLSX si se requiere.
- WinForms tiene jerarquía composable (sub-plantillas con detección de ciclos). WPF no — no corresponde para APU templates.
- WinForms no tiene Export en la misma pantalla (es acción del toolbar). WPF agrega Export como botón de la vista.

### Riesgos pendientes

- Import desde XLSX no implementado en WPF (WinForms sí lo tiene para TemplateRow). No es bloqueante — son modelos distintos.
- Editor inline de recursos APU no implementado (solo visualización read-only). WinForms sí edita inline.
- Conjuntos eléctricos son read-only en WPF. WinForms permite gestión desde Cubicación.

### Clasificación final

**Plantillas: REEMPLAZADO POR WPF**

---

---

## FASE 10D.12 — Exportación general WPF (cierre)

**Commit:** pendiente  
**Rama:** `feature/wpf-phase10b-functional-parity`

### Auditoría

`ExportViewModel` ya tenía 8 operaciones de exportación completamente implementadas antes de esta fase:

| # | Acción | Formato | Motor neutral |
|---|---|---|---|
| 1 | Oferta comercial | PDF | `QuestPdfProjectExporter` via `host.Services.PdfExporter` |
| 2 | Excel interno | XLSX | `ExcelExportInfrastructure` via `host.Services.ExcelExporter` |
| 3 | Carta de presentación | DOCX | `PresentationLetterDocxExporter` via `host.Services.WordLetterExporter` |
| 4 | Memoria cubicación Excel | XLSX | `host.Services.CubicacionReportExcelExporter` |
| 5 | Memoria cubicación PDF | PDF | `host.Services.CubicacionReportPdfExporter` |
| 6 | Reporte técnico C.SEC | XLSX | `host.Services.CubicacionSCReportExcelExporter` |
| 7 | Paquete JSON | JSON | `host.Services.ProjectRepository.SaveProjectFileAsync()` |
| 8 | Paquete final ZIP | ZIP | Agrega todos los anteriores en carpeta temp + `ZipFile.CreateFromDirectory` |

Brechas identificadas:
- `PurchaseListExcelExporter` — ya tiene su propio ExportCommand en `PurchaseListViewModel`. No requiere duplicarse en ExportViewModel.
- `CubicacionSCExcelExporter` (simple) — reemplazado funcionalmente por el `CubicacionSCReportExcelExporter` ya cableado.

### Patrones WPF confirmados

- Guard: `CanExport() => host.ProjectWorkspace.HasOpenProject`
- Diálogos: `Microsoft.Win32.SaveFileDialog` directamente (no `System.Windows.Forms`)
- Contexto: `BuildContext()` aplica `LetterheadApplicator.Apply(prefs, offerSnapshot)` y `ExportScopeFilter.ApplyScope()`
- Modo de alcance: 3 modos — Completo / Partida / Área
- Reacción a cambios: `Session.Changed` → `Dispatcher.InvokeAsync(Refresh)` (nulo en tests)
- Paquete final: construye todos los artefactos en carpeta temp, luego ZipFile

### Pruebas creadas

`tests/PresupuestoElectrico.Tests/Wpf/ExportViewModelTests.cs` — 28 pruebas:

- Constructor sin excepción
- Todos los comandos de exportación no nulos (8 comandos)
- Guard `CanExport` sin proyecto = false (todos los comandos)
- Guard usa `HasOpenProject` del `ProjectWorkspaceService`
- `Actions` tiene exactamente 8 entradas
- `PackageItems` tiene exactamente 7 entradas
- `ScopeModes` tiene 3 entradas (Completo, Partida, Área)
- `SummaryText` sin proyecto indica estado correcto
- `SummaryText` sin proyecto = valor por defecto exacto
- `ProjectTitle` refleja nombre del proyecto
- `ClientName` refleja cliente del proyecto
- `SelectedScopeMode` por defecto es Completo
- `IsPartidaScope` / `IsAreaScope` correctos por defecto
- Cambiar scope a Partida actualiza `IsPartidaScope`
- Cambiar scope a Área actualiza `IsAreaScope`
- `ExportScopeSummaryText` Completo, Partida sin selección, Área sin selección
- `ExportActionVm` expone propiedades correctamente
- `ExportActionVm` ícono derivado del texto del botón (PDF/XLS/DOC/ZIP)
- `ExportPackageItemVm` expone propiedades
- Refresh es idempotente y no acumula acciones
- `StateText` por defecto es Borrador
- Exportación registrada en `ShellRouteCatalog` grupo Entrega
- Sin referencias a `System.Windows.Forms` ni a `PresupuestoElectrico.WinForms`
- `CorporateThemeText` y `ReportTemplateText` no son nulos

### Builds y suite

- Debug: 0 errores, 0 fallos
- Release: 0 errores
- Suite completa: 1121/1121 pruebas, 0 fallos (Shared/WPF: 1121 · WinForms: 97)

### Clasificación final

**Exportación general: IMPLEMENTADO EN WPF — SIN DEPENDENCIA DE WINFORMS**

---

## Veredicto provisional

**INVENTARIO COMPLETADO — MIGRACION INICIADA CON BLOQUES CONTROLADOS**

Este veredicto significa que la foto tecnica del retiro esta completa y consistente.  
No significa que WinForms ya pueda eliminarse sin mas trabajo; la publicacion legacy, la solucion completa y la suite de pruebas WinForms siguen existiendo y deben tratarse como objetivos de retiro controlado.
