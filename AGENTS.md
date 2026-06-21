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

## Reglas

- No cambiar SQLite, migraciones, cálculos ni fórmulas sin tarea explícita.
- No migrar toda la solución de framework en la misma tarea que UI.
- Lógica de negocio en Domain/Application, nunca en WPF code-behind de vistas finales.
