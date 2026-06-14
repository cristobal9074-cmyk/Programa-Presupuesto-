# Presupuesto Electrico PRO

Aplicacion profesional de escritorio para presupuestos electricos de edificios.

## Estructura

- `src/PresupuestoElectrico.Domain`: modelos, motores y reglas puras.
- `src/PresupuestoElectrico.Application`: servicios de aplicacion, validacion y view models.
- `src/PresupuestoElectrico.Infrastructure`: SQLite, Excel, PDF, Word e intercambio.
- `src/PresupuestoElectrico.WinForms`: shell, paginas, controles y UI WinForms.
- `tests/PresupuestoElectrico.Tests`: pruebas unitarias.
- `docs`: documentacion funcional y tecnica.
- `tools`: scripts o utilidades de mantenimiento.

## Requisitos

- .NET SDK 8.
- Windows para ejecutar la aplicacion WinForms.

## Compilar

```powershell
dotnet build PresupuestoElectrico.sln
```

## Probar

```powershell
dotnet test PresupuestoElectrico.sln --no-build
```

## Ejecutar

```powershell
dotnet run --project src/PresupuestoElectrico.WinForms/PresupuestoElectrico.WinForms.csproj
```

## Paquete fuente limpio

Despues de compilar, .NET regenera carpetas `bin/` y `obj/`. Para entregar un ZIP profesional del codigo fuente, no comprimir la carpeta manualmente. Usar:

```powershell
.\tools\Create-SourcePackage.ps1
```

El ZIP generado excluye `bin/`, `obj/`, `.vs/`, `*.dll`, `*.exe`, `*.pdb`, `*.cache`, `artifacts/` y otros archivos locales.

Para limpiar generados locales:

```powershell
.\tools\Clean-Generated.ps1
```

Los binarios se generan localmente o en CI. No deben guardarse como fuente.
