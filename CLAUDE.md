# gstack

Use the `/browse` skill from gstack for all web browsing. Never use `mcp__claude-in-chrome__*` tools directly.

Available gstack skills:
/office-hours, /plan-ceo-review, /plan-eng-review, /plan-design-review, /design-consultation, /design-shotgun, /design-html, /review, /ship, /land-and-deploy, /canary, /benchmark, /browse, /connect-chrome, /qa, /qa-only, /design-review, /setup-browser-cookies, /setup-deploy, /setup-gbrain, /retro, /investigate, /document-release, /document-generate, /codex, /cso, /autoplan, /plan-devex-review, /devex-review, /careful, /freeze, /guard, /unfreeze, /gstack-upgrade, /learn

---

# QubiCost Electrical

Aplicacion de escritorio WPF (.NET 8) para presupuestos electricos profesionales de edificios. Reemplaza el flujo de Excel por un sistema local, trazable y rapido.

## Estructura del proyecto

- `src/QubiCostElectrical.Domain` — modelos, motores de calculo y reglas puras
- `src/QubiCostElectrical.Application` — servicios, validacion y casos de uso
- `src/QubiCostElectrical.Infrastructure` — SQLite, Excel, PDF, Word, BC3 (pendiente)
- `src/QubiCostElectrical.Wpf` — UI WPF, navegacion y composicion visual
- `tests/QubiCostElectrical.Tests` — pruebas unitarias
- `docs/` — documentacion funcional y tecnica

## Comandos

```powershell
dotnet build QubiCostElectrical.Wpf.sln
dotnet test QubiCostElectrical.Wpf.sln --no-build
dotnet run --project src/QubiCostElectrical.Wpf/QubiCostElectrical.Wpf.csproj
```

## Version vigente

La fuente de verdad de la version del producto esta en `Directory.Build.props` (`<VersionPrefix>`).
Los numeros de esquema de BD, formato de proyecto y motor se definen en `Directory.Build.props` (via `AssemblyMetadata`) y se leen en `ProductVersionInfo.cs`.

| Componente | Version |
|---|---|
| Producto | 1.0.0-rc.3 |
| Base de datos SQLite | 20 |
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

- La logica de negocio va en Domain o Application, nunca en WPF
- Las nuevas pantallas van en `QubiCostElectrical.Wpf/Features/{Modulo}/`
- El shell no agrega logica nueva, solo navega entre vistas
- No mezclar datos internos de cubicacion/APU con la oferta al cliente

## Reglas UI

- Jerarquia clara: titulo → acciones → filtros → tabla → resumen → estado
- Azul corporativo para accion principal; verde solo para correcto; rojo/ambar para alertas
- Navegacion por teclado prioritaria en grillas
- Evitar refrescar toda la grilla al cambiar una celda
- Botones con verbos claros: Agregar, Duplicar, Quitar, Validar, Exportar
- Acciones destructivas piden confirmacion

## Reglas generales para Claude

- Siempre responder en español
- No agregar features, refactors ni abstracciones fuera del alcance pedido
- No agregar comentarios salvo que el motivo no sea obvio
- Preferir editar archivos existentes antes de crear nuevos
- No crear archivos de documentacion salvo que se pida explicitamente
