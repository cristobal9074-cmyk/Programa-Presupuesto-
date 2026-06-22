# Presupuesto Eléctrico PRO — Guía para agentes (WPF Fase 1)

## Raíz del proyecto

`C:\Users\cristobal1\Desktop\pruebas nuevo excel pega\1`

## Comandos

```powershell
Set-Location "C:\Users\cristobal1\Desktop\pruebas nuevo excel pega\1"
dotnet build PresupuestoElectrico.sln -c Debug
dotnet build PresupuestoElectrico.sln -c Release
dotnet test PresupuestoElectrico.sln -c Debug
dotnet run --project src/QubiCostElectrical.Wpf/QubiCostElectrical.Wpf.csproj
```

## Arquitectura

- **Domain / Application / Infrastructure**: fuente de verdad de negocio, SQLite, cálculos, import/export.
- **PresupuestoElectrico.WinForms**: UI legada; **no eliminar** en Fase 1.
- **QubiCostElectrical.Wpf**: nueva UI; **prohibido** referenciar WinForms.

## Diseño visual

- Fuente de verdad: `prototipo-presupuesto-electrico-pro.html`
- Tokens centralizados: `src/QubiCostElectrical.Wpf/DesignSystem/*.xaml`
- Skill UI: `ui-ux-pro-max` en `~/.cursor/skills/ui-ux-pro-max/` — usar para UX/accesibilidad; **paleta y tipografía del prototipo prevalecen**.
- **Sin sidebar principal**. Shell: cabecera oscura + navegación horizontal + barra contextual + contenido ancho completo.

## Fase 1 — alcance

Implementado: shell, navegación provisional, placeholders.

**No implementar aún:** itemizado/cubicación/APU/banco completos, login real, WebView2, HTML embebido.

## Fase 8 — Delivery & Exportación (implementada)

Entrega comercial completa: `Features/Delivery/`, `Infrastructure/IFileDialogService.cs`, `WpfFileDialogService.cs`, `IFileOpenService.cs`, `WpfFileOpenService.cs`.
- 6 documentos: PDF (QuestPDF), XLSX (ClosedXML), DOCX (OpenXML) — sin MS Office.
- `DeliveryView` + `DeliveryViewModel` + `OfferSettingsEditorVm` + `DeliveryDocumentSelectorVm`.
- Vista previa temporal + exportación por documento.
- `IsBusy` protege contra exportación simultánea.
- `CanExport()` bloquea si `Blockers > 0`.
- Archivos temporales (>24h) se limpian al generar nueva preview.
- `ReviewSummary` clonado (`Issues.ToList()`) en `GetSelectedContext()` — sin referencias mutables al dashboard.
- `IFileOpenService` abstrae apertura de archivos/carpetas (tres resultados: Success / ViewerFailed / FileNotFound).
- Botón "Abrir carpeta de preview" disponible tras generar preview.
- `WpfDialogService.Warning()` añadido.
- 842/842 pruebas: 823 original + 10 delivery + 9 frozen/cleanup/file-open.
- Reportes: `docs/WPF_PHASE8_DELIVERY_REPORT.md`, `docs/WPF_PHASE8_EXPORT_COMPATIBILITY_REPORT.md`.

## Reglas

- No cambiar SQLite, migraciones, cálculos ni fórmulas sin tarea explícita.
- No migrar toda la solución de framework en la misma tarea que UI.
- Lógica de negocio en Domain/Application, nunca en WPF code-behind de vistas finales.
- Exportadores existen en Infrastructure — los nuevos archivos WPF solo los invocan, no los reemplazan.
