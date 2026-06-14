# Persistencia SQLite

## Objetivo

SQLite es la base local principal del proyecto. JSON queda reservado para configuracion simple o compatibilidad, no como base de datos principal.

Archivos principales:

- `PresupuestoElectrico.Infrastructure/SQLite/SQLiteProjectStore.cs`
- `PresupuestoElectrico.Infrastructure/SQLite/SQLiteSchemaMigrator.cs`
- `PresupuestoElectrico.Infrastructure/SQLite/ProjectRepository.cs`
- `PresupuestoElectrico.Infrastructure/SQLite/ProjectExchangePackageService.cs`

## Version de esquema

La version actual del esquema esta definida en:

```csharp
SQLiteSchemaMigrator.LatestSchemaVersion
```

Al momento de esta documentacion, el esquema llega a version 13. La constante publica debe mantenerse alineada con `ProductVersionInfo.DatabaseSchemaVersion`.

El formato de proyecto vigente es version 5 (`ProductVersionInfo.ProjectFormatVersion`).

## Tablas principales

- `project_info`.
- `itemizado`.
- `materiales`.
- `cubicacion`.
- `plantillas`.
- `qty_headers`.
- `calculadora`.
- `versiones`.
- `apu`.
- `ordenes_cambio`.
- `app_meta`.
- `schema_migrations`.

## Estrategia de almacenamiento

Cada tabla guarda columnas livianas para busqueda/listado y un campo `json` con el objeto completo. Esto permite:

- compatibilidad hacia atras;
- migraciones menos fragiles;
- consultas rapidas por campos claves;
- conservar propiedades nuevas sin rehacer toda la tabla.

## Guardado

Existen dos modos:

- `SaveSnapshot`: reemplaza snapshot completo dentro de transaccion.
- `SaveIncremental`: actualiza solo scopes sucios.

Scopes comunes:

- `project_info`.
- `itemizado`.
- `materiales`.
- `cubicacion`.
- `qty_headers`.
- `plantillas`.
- `calculadora`.
- `versiones`.
- `apu`.
- `ordenes_cambio`.

## Migraciones

Toda migracion debe:

- ser idempotente cuando sea posible;
- correr dentro de transaccion;
- actualizar `PRAGMA user_version`;
- registrar en `schema_migrations`;
- crear backup si corresponde;
- no perder datos del JSON existente.

## Salud de base

La app debe poder ejecutar:

- `PRAGMA quick_check`;
- lectura de `saved_at`;
- migracion a ultima version;
- carga de snapshot completo.

## Reglas para futuros cambios

- No agregar rutas absolutas quemadas.
- No guardar credenciales.
- No borrar tablas sin migracion explicita.
- Agregar indices cuando una pantalla haga busquedas frecuentes.
- Mantener compatibilidad con proyectos antiguos.
