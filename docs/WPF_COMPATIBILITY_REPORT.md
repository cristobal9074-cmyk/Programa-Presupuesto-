# WPF Compatibility Report — Qubi Cost Electrical

> Actualizado para **1.0.0-rc.3**. Producto WPF-only; WinForms retirado.

## Resumen

Qubi Cost Electrical usa una única fuente de verdad de datos:

- `BudgetProjectSession`, `IProjectRepository`, `ProjectJsonSerializer`
- Formato nativo `.qce` (SQLite)
- `.pepro` solo para compatibilidad legacy (abrir/importar proyectos antiguos)

## Estado funcional WPF (2026-06)

| Módulo | Estado |
|--------|--------|
| Shell / navegación | Implementado |
| Login / sesión | Implementado |
| Dashboard | Implementado |
| Proyecto | Implementado |
| Itemizado | Implementado |
| Cubicación | Implementado |
| APU | Implementado |
| Banco de precios / cotizaciones | Implementado |
| Revisión final | Implementado |
| Documentos / antecedentes | Implementado |
| Entrega / exportación (PDF, XLSX, DOCX) | Implementado |
| Preferencias | Implementado |
| Historial / versiones | Implementado |
| Órdenes de cambio | Implementado |

## Pruebas automatizadas (representativas)

| Área | Cobertura |
|------|-----------|
| Persistencia `.qce` | Roundtrip proyecto, itemizado, documentos |
| Cubicación | Rendimiento 3000 filas, fórmulas |
| Exportación | Delivery, export view models |
| Shell | Navegación, ciclo de vida proyecto |

Ejecutar suite completa:

```powershell
dotnet test QubiCostElectrical.Wpf.sln -c Release
```

## Compatibilidad de datos

- Itemizado, cubicación, APU y oferta comparten el mismo modelo Domain/Application que el producto legacy.
- Ediciones en WPF persisten en `.qce` con esquema SQLite v20.
- Importar `.pepro` migra a `.qce` cuando corresponde.

## Verificación manual recomendada (pre-release)

1. Abrir `.pepro` legacy → verificar migración a `.qce`.
2. Flujo completo: proyecto → itemizado → cubicación → revisión → exportar PDF/XLSX.
3. Guardar, cerrar, reabrir: sin pérdida de datos.
4. DPI 100 % / 125 % / 150 % en pantallas con grillas.
5. Instalador firmado en máquina limpia (sin SmartScreen bloqueante).

Checklist detallado: `docs/SMOKE_TEST.md`.

## Limitaciones conocidas

- BC3: importación pendiente de implementación completa.
- Cubicación SC: paridad funcional parcial respecto al flujo legacy.
- Columnas de zona (q1..qN): edición por zona individual limitada en panel derecho.
- Documentos históricos `docs/WPF_PHASE*.md` describen fases de migración; no reflejan el estado actual si contradicen este informe.

## Referencias históricas

Los informes `WPF_PHASE*.md` y `WPF_MIGRATION_*.md` documentan la migración WinForms → WPF. Para operación y releases, usar `AGENTS.md`, `CLAUDE.md` y `docs/RELEASE_PROCESS.md`.
