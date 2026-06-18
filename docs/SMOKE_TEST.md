# Smoke Test Checklist

> Checklist obligatorio antes de marcar una release como estable.

## Instalación

- [ ] El instalador se ejecuta sin errores
- [ ] La carpeta de instalación contiene `PresupuestoElectrico.exe`
- [ ] La aplicación se inicia desde acceso directo

## Funcionalidad básica

- [ ] Pantalla de inicio carga sin errores visibles
- [ ] Proyecto nuevo se crea correctamente
- [ ] Proyecto existente se carga desde archivo
- [ ] Proyecto se guarda y recarga sin pérdida de datos

## Módulos principales

- [ ] Navegación entre tabs: Proyecto → Itemizado → Cubicación → Precios → Revisión → Exportar
- [ ] Itemizado muestra partidas correctamente
- [ ] Cubicación permite editar filas
- [ ] Búsqueda de materiales funciona
- [ ] Exportación a Excel genera archivo válido
- [ ] Exportación a PDF genera archivo válido

## Estabilidad

- [ ] No hay errores en consola (Debug o Release)
- [ ] La ventana se redimensiona correctamente
- [ ] El título de la ventana muestra la versión correcta
- [ ] Cerrar y reabrir la app preserva el último proyecto

## Integridad

- [ ] `git status --porcelain` vacío
- [ ] Tag `vX.Y.Z` existe y coincide con `Directory.Build.props`
- [ ] SHA-256 de artefactos coincide con `build-manifest.json`
- [ ] Tests pasan: `dotnet test PresupuestoElectrico.sln --configuration Release`
