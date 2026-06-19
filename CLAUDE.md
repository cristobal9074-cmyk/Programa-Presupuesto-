# gstack

Use the `/browse` skill from gstack for all web browsing. Never use `mcp__claude-in-chrome__*` tools directly.

Available gstack skills:
/office-hours, /plan-ceo-review, /plan-eng-review, /plan-design-review, /design-consultation, /design-shotgun, /design-html, /review, /ship, /land-and-deploy, /canary, /benchmark, /browse, /connect-chrome, /qa, /qa-only, /design-review, /setup-browser-cookies, /setup-deploy, /setup-gbrain, /retro, /investigate, /document-release, /document-generate, /codex, /cso, /autoplan, /plan-devex-review, /devex-review, /careful, /freeze, /guard, /unfreeze, /gstack-upgrade, /learn

---

# Presupuesto Electrico PRO

Aplicacion de escritorio WinForms (.NET 8) para presupuestos electricos profesionales de edificios. Reemplaza el flujo de Excel por un sistema local, trazable y rapido.

## Estructura del proyecto

- `src/PresupuestoElectrico.Domain` — modelos, motores de calculo y reglas puras
- `src/PresupuestoElectrico.Application` — servicios, validacion y view models
- `src/PresupuestoElectrico.Infrastructure` — SQLite, Excel, PDF, Word
- `src/PresupuestoElectrico.WinForms` — UI WinForms, navegacion y composicion visual
- `tests/PresupuestoElectrico.Tests` — pruebas unitarias
- `docs/` — documentacion funcional y tecnica

## Comandos

```powershell
dotnet build PresupuestoElectrico.sln
dotnet test PresupuestoElectrico.sln --no-build
dotnet run --project src/PresupuestoElectrico.WinForms/PresupuestoElectrico.WinForms.csproj
```

## Version vigente

La fuente de verdad de la version del producto esta en `Directory.Build.props` (`<VersionPrefix>`).
Los numeros de esquema de BD, formato de proyecto y motor se definen en `Directory.Build.props` (via `AssemblyMetadata`) y se leen en `ProductVersionInfo.cs`.

| Componente | Version |
|---|---|
| Producto | 3.140.1 |
| Base de datos SQLite | 17 |
| Formato de proyecto | 6 |
| Motor de calculo | 2 |

## Criterio de "listo"

Un cambio esta listo cuando:
- Compila sin errores
- No rompe datos existentes
- El flujo principal sigue usable
- La UI no corta textos ni controles
- Los calculos siguen saliendo desde una fuente de verdad

## Reglas de arquitectura

- La logica de negocio va en Domain o Application, nunca en WinForms
- Las nuevas pantallas van en `WinForms/Features/{Modulo}/` (`*WorkspacePage`, `*PageDeps`, `I*PageHost`) y se registran en `WorkspacePageFactory`, no como otro `switch` en `MainForm`
- `MainForm` actua como shell: no agrega logica nueva
- No mezclar datos internos de cubicacion/APU con la oferta al cliente

## Reglas UI

- Jerarquia clara: titulo → acciones → filtros → tabla → resumen → estado
- Azul corporativo para accion principal; verde solo para correcto; rojo/ambar para alertas
- Navegacion por teclado prioritaria en grillas
- Evitar refrescar toda la grilla al cambiar una celda
- Usar doble buffer en grillas con repintado frecuente
- Botones con verbos claros: Agregar, Duplicar, Quitar, Validar, Exportar
- Acciones destructivas piden confirmacion

## Reglas generales para Claude

- Siempre responder en español
- No agregar features, refactors ni abstracciones fuera del alcance pedido
- No agregar comentarios salvo que el motivo no sea obvio
- Preferir editar archivos existentes antes de crear nuevos
- No crear archivos de documentacion salvo que se pida explicitamente
