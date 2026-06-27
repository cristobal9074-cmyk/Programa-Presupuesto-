# Smoke Test Checklist — Qubi Cost Electrical

> Checklist obligatorio antes de marcar una release como estable o comercial (GA).
> Versión de referencia: la de `Directory.Build.props` (ej. `1.0.0-rc.3`).

## Precondiciones

- [ ] Tag `v*` creado y coincide con `Directory.Build.props`
- [ ] `.\scripts\Validate-Release.ps1` pasó sin errores
- [ ] `.\scripts\Verify-ProductIdentity.ps1 -Strict` pasó sin errores
- [ ] Artefactos descargados del GitHub Release o generados con `.\deploy\build-release.ps1 -Sign`

## Instalación

- [ ] El instalador (`QubiCostElectrical-Setup-*.exe`) se ejecuta sin errores
- [ ] Windows SmartScreen no bloquea (binario firmado con Authenticode)
- [ ] La carpeta de instalación contiene `QubiCostElectrical.exe`
- [ ] La aplicación se inicia desde acceso directo
- [ ] Asociación `.qce` abre el proyecto en la app

## Funcionalidad básica

- [ ] Splash y login cargan sin errores visibles
- [ ] Dashboard muestra KPIs y acciones
- [ ] Proyecto nuevo se crea correctamente (`.qce`)
- [ ] Proyecto existente se carga desde archivo
- [ ] Proyecto se guarda y recarga sin pérdida de datos
- [ ] Cerrar sesión cierra el proyecto abierto
- [ ] Undo disponible tras guardar (historial reiniciado)

## Módulos principales

- [ ] Navegación: Proyecto → Itemizado → Cubicación → APU → Precios → Revisión → Entrega
- [ ] Itemizado: agregar, editar, importar, pegar (con guardado manual tras import)
- [ ] Cubicación: editar filas, fórmulas, comentarios
- [ ] Banco de precios: búsqueda de materiales
- [ ] Revisión: blockers visibles antes de exportar
- [ ] Documentos: sync planos/exclusiones marca proyecto dirty
- [ ] Exportación Excel genera archivo válido
- [ ] Exportación PDF genera archivo válido (oferta + memoria cubicación)

## Estabilidad

- [ ] Sin excepciones no controladas en uso normal (Release)
- [ ] La ventana se redimensiona correctamente
- [ ] El título muestra versión o nombre correcto del producto
- [ ] Cerrar y reabrir la app preserva preferencias

## Integridad de release

- [ ] `git status --porcelain` vacío en el commit del tag
- [ ] SHA-256 de artefactos coincide con `artifacts/SHA256SUMS.txt` o `build-manifest.json`
- [ ] Tests: `dotnet test QubiCostElectrical.Wpf.sln -c Release` — todos OK

## Firma y licencias

- [ ] Ejecutable e instalador firmados (`signtool verify /pa`)
- [ ] QuestPDF: elegibilidad Community confirmada (< USD 1M ingresos) o licencia Professional activa

## Aprobación

| Campo | Valor |
|-------|-------|
| Versión probada | |
| Artefacto (SHA-256) | |
| Probado por | |
| Fecha | |
| Resultado | PASS / FAIL |
