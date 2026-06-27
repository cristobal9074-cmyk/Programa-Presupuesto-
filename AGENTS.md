# Qubi Cost Electrical — Guía para agentes

## Raíz del proyecto

`C:\Users\cristobal1\Desktop\pruebas nuevo excel pega\1`

## Producto

- **Nombre comercial:** Qubi Cost Electrical
- **Ejecutable:** `QubiCostElectrical.exe`
- **Formato de proyecto:** `.qce` (SQLite)
- **UI:** WPF (`src/QubiCostElectrical.Wpf`) — WinForms retirado
- **Versión vigente:** ver `Directory.Build.props` (`1.0.0-rc.3` al escribir esto)

## Comandos

```powershell
Set-Location "C:\Users\cristobal1\Desktop\pruebas nuevo excel pega\1"
dotnet build QubiCostElectrical.Wpf.sln -c Release
dotnet test QubiCostElectrical.Wpf.sln -c Release
dotnet run --project src/QubiCostElectrical.Wpf/QubiCostElectrical.Wpf.csproj
.\scripts\Validate-Release.ps1
.\scripts\Verify-ProductIdentity.ps1
```

## Arquitectura

- **QubiCostElectrical.Domain / Application / Infrastructure:** negocio, SQLite, cálculos, import/export.
- **QubiCostElectrical.Wpf:** UI WPF; pantallas en `Features/{Modulo}/`.
- **tests/QubiCostElectrical.Tests:** pruebas unitarias.

## Diseño visual

- Prototipo de referencia: `prototipo-presupuesto-electrico-pro.html`
- Tokens: `src/QubiCostElectrical.Wpf/DesignSystem/*.xaml`
- Shell: cabecera oscura + navegación horizontal + barra contextual + contenido ancho completo.

## Módulos implementados (WPF)

Shell, login, dashboard, proyecto, itemizado, cubicación, APU, banco de precios, cotizaciones, revisión, documentos, entrega/exportación (PDF/XLSX/DOCX), preferencias, historial, órdenes de cambio.

## Distribución

- Build local: `.\deploy\build-release.ps1` (Velopack)
- Firma Authenticode: `.\deploy\Sign-Authenticode.ps1` con `CODE_SIGNING_CERT_PFX` y `CODE_SIGNING_CERT_PASSWORD`
- Proceso de release: `docs/RELEASE_PROCESS.md`
- Smoke test humano: `docs/SMOKE_TEST.md`

## Licencias de terceros

- **QuestPDF:** Community si ingresos anuales &lt; USD 1M; configurar `QuestPDF.Settings.License` en `QuestPdfBootstrap`. Para licencia comercial, variable `QUESTPDF_LICENSE=Professional`.
- Detalle operativo en `docs/RELEASE_PROCESS.md` sección Licencias.

## Reglas

- No cambiar SQLite, migraciones, cálculos ni fórmulas sin tarea explícita.
- Lógica de negocio en Domain/Application, nunca en code-behind de vistas.
- No reintroducir nombres `PresupuestoElectrico` en scripts operativos ni UI visible.
- Documentación histórica en `docs/WPF_*` puede mencionar WinForms; la fuente de verdad operativa es este archivo y `CLAUDE.md`.
