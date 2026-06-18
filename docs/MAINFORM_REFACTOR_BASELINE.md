# MainForm Refactor — Línea Base

> Fecha: 2026-06-18
> Rama: `refactor/modularize-mainform`
> Commit inicial: `9f862bd`

## Métricas de MainForm

| Métrica | Valor |
|---|---|
| Archivos `MainForm*.cs` | 73 |
| Líneas totales | 26,615 |
| Campos privados (aprox.) | 124 |
| Métodos (aprox.) | 723 |

## Métricas del proyecto WinForms

| Métrica | Valor |
|---|---|
| Archivos C# totales | 151 |
| Líneas totales | 48,540 |

## Top 20 partials más grandes

| Archivo | Líneas |
|---|---|
| MainForm.Shell.cs | 2,051 |
| MainForm.Plantillas.cs | 1,104 |
| MainForm.Dashboard.cs | 1,085 |
| MainForm.Materiales.cs | 1,080 |
| MainForm.Versiones.cs | 815 |
| MainForm.RevisionFinal.cs | 804 |
| MainForm.Comparador.cs | 784 |
| MainForm.ChangeOrders.cs | 762 |
| MainForm.OfferPdf.cs | 748 |
| MainForm.ApuPro.cs | 746 |
| MainForm.Preferences.cs | 726 |
| MainForm.Project.cs | 588 |
| MainForm.History.cs | 569 |
| MainForm.TemplateImportExport.cs | 539 |
| MainForm.Database.cs | 526 |
| MainForm.LayoutFixes.cs | 520 |
| MainForm.Itemizado.cs | 515 |
| MainForm.Export.cs | 504 |
| MainForm.UiFactory.cs | 483 |
| MainForm.Clientes.cs | 444 |

## Compilación y pruebas

| Comando | Resultado |
|---|---|
| `dotnet restore` | OK |
| `dotnet build -c Release --no-restore` | 0 errores, 71 warnings |
| `dotnet test -c Release --no-build` | 530 aprobados, 0 fallidos |

## Dependencias principales de MainForm

- `BudgetProjectSession` — estado de sesión completo
- `AppServices` — contenedor de servicios
- `NavigationService` — enrutamiento
- `PageRenderRegistry` — registro de páginas
- `IShellHost` — interfaz que expone session, services, workspace
- `SQLiteProjectStore` — persistencia
- `ClosedXML` — exportación Excel directa
- `LiveChartsCore.SkiaSharpView.WinForms` — eliminado, era huérfano

## Controles DataGridView en MainForm

Según campos privados detectados:
- `gridItemizado`
- `gridPartidas`
- `gridFixed`
- `gridMateriales`
- `gridPlantillas`
- `gridPlantillaItems`
- `gridRevisionFinal`
- (potencialmente más declarados inline)

## Funciones candidatas a eliminar (según epics anteriores)

- Calculadora (`MainForm.Calculadora.cs`, 95 líneas)
- CRM / Clientes (`MainForm.Clientes.cs`, 444 líneas)
- Estados de pago (`MainForm.EstadosPago.cs`, 652 líneas)
- Órdenes de cambio (`MainForm.ChangeOrders.cs`, 762 líneas)
- Varianza (`MainForm.Varianza.cs`, 141 líneas)
- Comparador (`MainForm.Comparador.cs`, 784 líneas)
- Mano de obra por jornada (no tiene archivo propio, parte de otro)
- Precios vencidos como página separada
- Reajuste polinómico (`MainForm.ReajustePrecios.cs`, 304 líneas)
- Sensibilidad como pantalla independiente (`MainForm.Sensibilidad.cs`, 632 líneas)

## Estado de páginas ya extraídas parcialmente

| Página | Archivo(s) | Estado |
|---|---|---|
| CubicacionPage | `Pages/CubicacionPage/` | Extraída pero usa `IShellHost` |
| DashboardPage | `Pages/DashboardPage.cs` | Extraída pero duplicada con MainForm.Dashboard |
| ExportarPage | `Pages/ExportarPage.cs` | Extraída, recibe `this` (MainForm) |
| ProyectoPage | `Pages/ProyectoPage.cs` | Extraída, recibe MainForm |
| MonedasPage | `Pages/MonedasPage.cs` | Extraída, recibe MainForm |
| RevisionFinal (no extraída) | `MainForm.RevisionFinal.cs` | Aún en MainForm |
| Precios (no extraída) | `MainForm.Materiales.cs` | Aún en MainForm |
| APU (no extraída) | `MainForm.ApuPro.cs` | Aún en MainForm |
| Plantillas (no extraída) | `MainForm.Plantillas.cs` | Aún en MainForm |
| Itemizado (no extraída) | `MainForm.Itemizado.cs` | Aún en MainForm |
