using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static class SQLiteSchemaMigrator
{
    public static int LatestSchemaVersion => ProductVersionInfo.DatabaseSchemaVersion;

    private sealed record MigrationStep(int Version, string Name, Action<SqliteConnection, SqliteTransaction> Up);

    private static readonly IReadOnlyList<MigrationStep> Steps = new List<MigrationStep>
    {
        new(1, "Base inicial: proyecto, itemizado, materiales, cubicación, plantillas y calculadora", Migration001_BaseInicial),
        new(2, "Versiones de presupuesto", Migration002_Versiones),
        new(3, "APU por partida", Migration003_Apu),
        new(4, "Órdenes de cambio", Migration004_OrdenesCambio),
        new(5, "Migrador versionado y columnas ejecutivas de proyecto", Migration005_CompatibilidadVersionada),
        new(6, "Carta de presentación para PDF de oferta", Migration006_CartaPresentacion),
        new(7, "Motor único de costos y políticas de margen", Migration007_MotorCostos),
        new(8, "Política profesional Cubicación/APU para BudgetEngine", Migration008_ApuCostingMode),
        new(9, "APU profesional: estado, proveedor, fuente y fecha de precio", Migration009_ApuProfesional),
        new(10, "Trazabilidad profesional de precios", Migration010_TrazabilidadPrecios),
        new(11, "Catálogo profesional de materiales: subcategorías, instalación y especificación técnica", Migration011_CatalogoMaterialesPro),
        new(12, "Índices de rendimiento para búsquedas grandes", Migration012_PerformanceIndexes),
        new(13, "Índices profesionales adicionales de cubicación y catálogo", Migration013_ProfessionalSearchIndexes),
        new(14, "Tablas propias para las 11 colecciones embebidas en ProjectInfoRow", Migration014_SeparateCollections),
        new(15, "Eliminar tablas de features sin uso real (workspace_layouts, partida_schedules, cubicacion_attachments, offer_digital_signatures)", Migration015_DropUnusedCollections),
        new(16, "Zonas de proyecto y libro de medición por celda", Migration016_ZonasYMediciones),
        new(17, "Cubicación de Servicios Comunes: cuadros de carga SC y configuración", Migration017_CubicacionSC),
        new(18, "Registro central de antecedentes técnicos del presupuesto", Migration018_AntecedentesTecnicos),
        new(19, "Conjuntos eléctricos reutilizables con APU integrado", Migration019_ConjuntosElectricos),
        new(20, "Capas de cubicación: recurso, zona y valorización", Migration020_CubicacionComposicion),
    };

    public static void MigrateToLatest(SqliteConnection connection)
    {
        if (connection == null) throw new ArgumentNullException(nameof(connection));

        int userVersion = GetUserVersion(connection);
        int currentVersion = userVersion == 0 ? DetectLegacySchemaVersion(connection) : userVersion;

        if (currentVersion > LatestSchemaVersion)
            throw new InvalidDataException($"La base SQLite tiene esquema v{currentVersion}, pero esta aplicación soporta hasta v{LatestSchemaVersion}. Abre el proyecto con una versión más nueva del programa.");

        bool legacyWithoutPragma = userVersion == 0 && currentVersion > 0;
        bool needsMigration = legacyWithoutPragma || currentVersion < LatestSchemaVersion;
        if (needsMigration)
            TryCreateMigrationBackup(connection, currentVersion);

        CreateMigrationLedger(connection, null);

        // Compatibilidad hacia atrás: las bases anteriores a esta versión usaban app_meta.schema_version,
        // pero PRAGMA user_version quedaba en 0. Si detectamos tablas antiguas, las marcamos como migradas
        // hasta su nivel real y desde ahí aplicamos solamente lo nuevo.
        if (legacyWithoutPragma)
        {
            BackfillMigrationLedger(connection, currentVersion);
            SetUserVersion(connection, currentVersion, null);
            UpsertMetaIfPossible(connection, null, "schema_version", currentVersion.ToString());
        }

        foreach (var step in Steps.Where(x => x.Version > currentVersion && x.Version <= LatestSchemaVersion).OrderBy(x => x.Version))
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                CreateMigrationLedger(connection, transaction);
                step.Up(connection, transaction);
                RecordMigration(connection, transaction, step.Version, step.Name);
                SetUserVersion(connection, step.Version, transaction);
                UpsertMetaIfPossible(connection, transaction, "schema_version", step.Version.ToString());
                transaction.Commit();
            }
            catch (Exception ex)
            {
                AppLog.Critical("SQLiteMigración", $"Falló la migración a v{step.Version} ('{step.Name}'); se revierte la transacción", ex);
                transaction.Rollback();
                throw new InvalidOperationException(
                    $"No se pudo actualizar la base de datos del proyecto a la versión {step.Version} ({step.Name}). "
                    + "Se intentó crear un respaldo previo en la carpeta .schema_backups junto al archivo .db. "
                    + "Si el problema persiste, restaura ese respaldo o contacta soporte con el log de la aplicación.",
                    ex);
            }
        }
    }

    public static int GetCurrentUserVersion(SqliteConnection connection)
    {
        return GetUserVersion(connection);
    }

    public static string GetSchemaSummary(SqliteConnection connection)
    {
        int version = GetUserVersion(connection);
        string applied = TableExists(connection, "schema_migrations")
            ? ExecuteScalarText(connection, "SELECT COUNT(*) FROM schema_migrations;")
            : "0";
        return $"SQLite schema v{version}/{LatestSchemaVersion} · migraciones aplicadas: {applied}";
    }

    private static void Migration001_BaseInicial(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS app_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS project_info (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                nombre TEXT NOT NULL,
                cliente TEXT NOT NULL,
                moneda TEXT NOT NULL,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS itemizado (
                id TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                item TEXT,
                descripcion TEXT,
                unidad TEXT,
                cantidad REAL,
                es_titulo INTEGER,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS materiales (
                codigo TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                descripcion TEXT,
                unidad TEXT,
                categoria TEXT,
                subcategoria TEXT,
                subcategoria2 TEXT,
                tipo_instalacion TEXT,
                especificacion_tecnica TEXT,
                mat_uf REAL,
                mo_uf REAL,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS cubicacion (
                id TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                item_id TEXT,
                codigo TEXT,
                descripcion TEXT,
                unidad TEXT,
                cantidad REAL,
                mat_uf REAL,
                mo_uf REAL,
                area TEXT,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS plantillas (
                nombre TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                descripcion TEXT,
                unidad_base TEXT,
                area TEXT,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS qty_headers (
                item_id TEXT PRIMARY KEY,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS calculadora (
                row_idx INTEGER NOT NULL,
                col_idx INTEGER NOT NULL,
                value TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                PRIMARY KEY (row_idx, col_idx)
            );

            CREATE INDEX IF NOT EXISTS idx_cubicacion_item ON cubicacion(item_id);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_codigo ON cubicacion(codigo);
            CREATE INDEX IF NOT EXISTS idx_materiales_search ON materiales(descripcion, categoria);
            CREATE INDEX IF NOT EXISTS idx_materiales_categoria_pro ON materiales(categoria, subcategoria, subcategoria2);
            """);
    }

    private static void Migration002_Versiones(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS versiones (
                id TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                codigo TEXT,
                nombre TEXT,
                estado TEXT,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            """);
    }

    private static void Migration003_Apu(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS apu (
                id TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                item_id TEXT NOT NULL,
                descripcion TEXT,
                unidad TEXT,
                precio_unit_uf REAL,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_apu_item ON apu(item_id);
            """);
    }

    private static void Migration004_OrdenesCambio(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS ordenes_cambio (
                id TEXT PRIMARY KEY,
                sort_order INTEGER NOT NULL,
                numero TEXT,
                titulo TEXT,
                estado TEXT,
                delta_costo_uf REAL,
                delta_venta_uf REAL,
                json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_oc_numero ON ordenes_cambio(numero);
            """);
    }

    private static void Migration005_CompatibilidadVersionada(SqliteConnection connection, SqliteTransaction transaction)
    {
        // Columnas ejecutivas livianas para poder listar proyectos recientes y estados sin leer todo el JSON.
        // Se agregan con DEFAULT para no romper bases existentes ni inserts antiguos.
        AddColumnIfMissing(connection, transaction, "project_info", "estado", "TEXT NOT NULL DEFAULT 'Borrador'");
        AddColumnIfMissing(connection, transaction, "project_info", "ubicacion", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "project_info", "fecha_modificacion", "TEXT NOT NULL DEFAULT ''");

        Execute(connection, transaction, """
            CREATE INDEX IF NOT EXISTS idx_project_info_estado ON project_info(estado);
            CREATE INDEX IF NOT EXISTS idx_project_info_cliente ON project_info(cliente);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_item ON cubicacion(item_id);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_codigo ON cubicacion(codigo);
            CREATE INDEX IF NOT EXISTS idx_materiales_search ON materiales(descripcion, categoria);
            CREATE INDEX IF NOT EXISTS idx_versiones_estado ON versiones(estado);
            CREATE INDEX IF NOT EXISTS idx_apu_item ON apu(item_id);
            CREATE INDEX IF NOT EXISTS idx_oc_numero ON ordenes_cambio(numero);
            CREATE INDEX IF NOT EXISTS idx_oc_estado ON ordenes_cambio(estado);
            """);
    }

    private static void Migration006_CartaPresentacion(SqliteConnection connection, SqliteTransaction transaction)
    {
        // Columnas livianas para preview/listado. El texto completo se conserva en project_info.json
        // para no duplicar contenido largo ni romper compatibilidad con proyectos antiguos.
        AddColumnIfMissing(connection, transaction, "project_info", "carta_presentacion_titulo", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "project_info", "carta_presentacion_incluida", "INTEGER NOT NULL DEFAULT 1");
    }


    private static void Migration007_MotorCostos(SqliteConnection connection, SqliteTransaction transaction)
    {
        // Columnas livianas para políticas del BudgetEngine. El JSON sigue siendo la fuente completa,
        // pero estas columnas permiten preview/listado sin leer todo el proyecto.
        AddColumnIfMissing(connection, transaction, "project_info", "herramientas_pct", "REAL NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "project_info", "mermas_pct", "REAL NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "project_info", "riesgo_pct", "REAL NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "project_info", "descuento_pct", "REAL NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "project_info", "iva_pct", "REAL NOT NULL DEFAULT 19");
        AddColumnIfMissing(connection, transaction, "project_info", "incluir_iva_en_total", "INTEGER NOT NULL DEFAULT 0");
    }

    private static void Migration008_ApuCostingMode(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumnIfMissing(connection, transaction, "project_info", "apu_costing_mode", "TEXT NOT NULL DEFAULT 'CubicacionMasApuComplementarios'");
    }

    private static void Migration009_ApuProfesional(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumnIfMissing(connection, transaction, "apu", "estado", "TEXT NOT NULL DEFAULT 'OK'");
        AddColumnIfMissing(connection, transaction, "apu", "fuente_precio", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "apu", "proveedor", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "apu", "fecha_precio", "TEXT NOT NULL DEFAULT ''");
        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS idx_apu_estado ON apu(estado);");
    }

    private static void Migration010_TrazabilidadPrecios(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumnIfMissing(connection, transaction, "materiales", "moneda_precio", "TEXT NOT NULL DEFAULT 'UF'");
        AddColumnIfMissing(connection, transaction, "materiales", "uf_usada_clp", "REAL NOT NULL DEFAULT 0");
        AddColumnIfMissing(connection, transaction, "materiales", "proveedor", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "origen_precio", "TEXT NOT NULL DEFAULT 'Lista de precios'");
        AddColumnIfMissing(connection, transaction, "materiales", "fecha_precio", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "usuario_precio", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "estado_precio", "TEXT NOT NULL DEFAULT 'OK'");
        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS idx_materiales_estado_precio ON materiales(estado_precio);");
    }

    private static void Migration011_CatalogoMaterialesPro(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumnIfMissing(connection, transaction, "materiales", "subcategoria", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "subcategoria2", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "tipo_instalacion", "TEXT NOT NULL DEFAULT ''");
        AddColumnIfMissing(connection, transaction, "materiales", "especificacion_tecnica", "TEXT NOT NULL DEFAULT ''");

        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS idx_materiales_categoria_pro ON materiales(categoria, subcategoria, subcategoria2);");
        Execute(connection, transaction, "CREATE INDEX IF NOT EXISTS idx_materiales_tipo_instalacion ON materiales(tipo_instalacion);");
    }

    private static int GetUserVersion(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA user_version;";
        object? value = cmd.ExecuteScalar();
        return value == null || value == DBNull.Value ? 0 : Convert.ToInt32(value);
    }

    private static void SetUserVersion(SqliteConnection connection, int version, SqliteTransaction? transaction)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"PRAGMA user_version = {version};";
        cmd.ExecuteNonQuery();
    }

    private static int DetectLegacySchemaVersion(SqliteConnection connection)
    {
        if (!HasAnyProjectTable(connection)) return 0;
        if (TableExists(connection, "ordenes_cambio")) return 4;
        if (TableExists(connection, "apu")) return 3;
        if (TableExists(connection, "versiones")) return 2;
        if (TableExists(connection, "project_info")) return 1;
        return 0;
    }

    private static bool HasAnyProjectTable(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT COUNT(*)
            FROM sqlite_master
            WHERE type = 'table'
              AND name NOT LIKE 'sqlite_%'
              AND name <> 'schema_migrations';
            """;
        object? value = cmd.ExecuteScalar();
        return Convert.ToInt32(value ?? 0) > 0;
    }

    private static void BackfillMigrationLedger(SqliteConnection connection, int currentVersion)
    {
        using var transaction = connection.BeginTransaction();
        try
        {
            CreateMigrationLedger(connection, transaction);
            foreach (var step in Steps.Where(x => x.Version <= currentVersion).OrderBy(x => x.Version))
            {
                RecordMigration(connection, transaction, step.Version, step.Name + " (detectada desde base antigua)");
            }
            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void CreateMigrationLedger(SqliteConnection connection, SqliteTransaction? transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version INTEGER PRIMARY KEY,
                name TEXT NOT NULL,
                applied_at TEXT NOT NULL,
                app_version TEXT NOT NULL,
                note TEXT NOT NULL DEFAULT ''
            );
            """);
    }

    private static void RecordMigration(SqliteConnection connection, SqliteTransaction transaction, int version, string name)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO schema_migrations (version, name, applied_at, app_version, note)
            VALUES ($version, $name, $applied_at, $app_version, $note)
            ON CONFLICT(version) DO UPDATE SET
                name = excluded.name,
                applied_at = excluded.applied_at,
                app_version = excluded.app_version,
                note = excluded.note;
            """;
        cmd.Parameters.AddWithValue("$version", version);
        cmd.Parameters.AddWithValue("$name", name);
        cmd.Parameters.AddWithValue("$applied_at", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$app_version", ProductVersionInfo.ProductVersionLabel);
        cmd.Parameters.AddWithValue("$note", "Migración automática con PRAGMA user_version.");
        cmd.ExecuteNonQuery();
    }

    private static void UpsertMetaIfPossible(SqliteConnection connection, SqliteTransaction? transaction, string key, string value)
    {
        if (!TableExists(connection, "app_meta", transaction)) return;

        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO app_meta (key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        cmd.Parameters.AddWithValue("$key", key);
        cmd.Parameters.AddWithValue("$value", value);
        cmd.ExecuteNonQuery();
    }

    private static void Migration012_PerformanceIndexes(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE INDEX IF NOT EXISTS idx_itemizado_item ON itemizado(item);
            CREATE INDEX IF NOT EXISTS idx_itemizado_descripcion ON itemizado(descripcion);
            CREATE INDEX IF NOT EXISTS idx_materiales_codigo ON materiales(codigo);
            CREATE INDEX IF NOT EXISTS idx_materiales_descripcion ON materiales(descripcion);
            CREATE INDEX IF NOT EXISTS idx_materiales_codigo_desc ON materiales(codigo, descripcion);
            CREATE INDEX IF NOT EXISTS idx_materiales_categoria_desc ON materiales(categoria, subcategoria, descripcion);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_item_sort ON cubicacion(item_id, sort_order);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_item_codigo ON cubicacion(item_id, codigo);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_descripcion ON cubicacion(descripcion);
            CREATE INDEX IF NOT EXISTS idx_apu_item_estado ON apu(item_id, estado);
            CREATE INDEX IF NOT EXISTS idx_qty_headers_item ON qty_headers(item_id);
            """);
    }

    private static void Migration013_ProfessionalSearchIndexes(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE INDEX IF NOT EXISTS idx_cubicacion_itemid ON cubicacion(item_id);
            CREATE INDEX IF NOT EXISTS idx_material_codigo ON materiales(codigo);
            CREATE INDEX IF NOT EXISTS idx_material_search ON materiales(descripcion, categoria);
            CREATE INDEX IF NOT EXISTS idx_material_codigo_categoria ON materiales(codigo, categoria, subcategoria);
            CREATE INDEX IF NOT EXISTS idx_material_fecha_precio ON materiales(fecha_precio);
            CREATE INDEX IF NOT EXISTS idx_partida_proyecto ON itemizado(id, item);
            """);
    }

    private static void Migration014_SeparateCollections(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS cubicacion_cell_comments (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS partida_schedules (
                item_id    TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS technical_validation_rules (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS real_costs (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS workspace_layouts (
                nombre     TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS partida_workflow (
                item_id    TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS partida_timeline (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS proactive_alert_rules (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS cubicacion_attachments (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS offer_digital_signatures (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS estados_pago (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            """);
    }

    private static void Migration015_DropUnusedCollections(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            DROP TABLE IF EXISTS workspace_layouts;
            DROP TABLE IF EXISTS partida_schedules;
            DROP TABLE IF EXISTS cubicacion_attachments;
            DROP TABLE IF EXISTS offer_digital_signatures;
            """);
    }

    private static void Migration016_ZonasYMediciones(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS zonas (
                id          TEXT NOT NULL PRIMARY KEY,
                sort_order  INTEGER NOT NULL DEFAULT 0,
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS mediciones (
                id              TEXT NOT NULL PRIMARY KEY,
                item_id         TEXT NOT NULL DEFAULT '',
                cubicacion_row_id TEXT NOT NULL DEFAULT '',
                zona_offset     INTEGER NOT NULL DEFAULT -1,
                sort_order      INTEGER NOT NULL DEFAULT 0,
                json            TEXT NOT NULL,
                updated_at      TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_mediciones_item_id ON mediciones(item_id);
            CREATE INDEX IF NOT EXISTS idx_mediciones_cubicacion_row_id ON mediciones(cubicacion_row_id);
            """);
    }

    private static void Migration017_CubicacionSC(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS cubicacion_sc (
                id          TEXT NOT NULL PRIMARY KEY,
                sort_order  INTEGER NOT NULL DEFAULT 0,
                nombre      TEXT NOT NULL DEFAULT '',
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS cubicacion_sc_config (
                id          INTEGER PRIMARY KEY CHECK (id = 1),
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_cubicacion_sc_nombre ON cubicacion_sc(nombre);
            """);
    }

    private static void Migration018_AntecedentesTecnicos(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS antecedentes_tecnicos (
                id         TEXT NOT NULL PRIMARY KEY,
                json       TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );
            """);
    }

    private static void Migration019_ConjuntosElectricos(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS conjuntos_electricos (
                id          TEXT NOT NULL PRIMARY KEY,
                sort_order  INTEGER NOT NULL DEFAULT 0,
                codigo      TEXT NOT NULL DEFAULT '',
                nombre      TEXT NOT NULL DEFAULT '',
                tipo        TEXT NOT NULL DEFAULT '',
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_conjuntos_codigo ON conjuntos_electricos(codigo);
            CREATE INDEX IF NOT EXISTS idx_conjuntos_tipo ON conjuntos_electricos(tipo);
            """);
    }

    private static void Migration020_CubicacionComposicion(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS cubicacion_recursos (
                id          TEXT NOT NULL PRIMARY KEY,
                item_id     TEXT NOT NULL DEFAULT '',
                sort_order  INTEGER NOT NULL DEFAULT 0,
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_cubicacion_recursos_item ON cubicacion_recursos(item_id);

            CREATE TABLE IF NOT EXISTS cubicacion_zona_cantidades (
                id          TEXT NOT NULL PRIMARY KEY,
                recurso_id  TEXT NOT NULL DEFAULT '',
                item_id     TEXT NOT NULL DEFAULT '',
                sort_order  INTEGER NOT NULL DEFAULT 0,
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_cubicacion_zona_recurso ON cubicacion_zona_cantidades(recurso_id);
            CREATE INDEX IF NOT EXISTS idx_cubicacion_zona_item ON cubicacion_zona_cantidades(item_id);

            CREATE TABLE IF NOT EXISTS cubicacion_valorizaciones (
                id          TEXT NOT NULL PRIMARY KEY,
                recurso_id  TEXT NOT NULL DEFAULT '',
                item_id     TEXT NOT NULL DEFAULT '',
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_cubicacion_valorizacion_recurso ON cubicacion_valorizaciones(recurso_id);

            CREATE TABLE IF NOT EXISTS partida_apu_vinculos (
                item_id     TEXT NOT NULL PRIMARY KEY,
                apu_id      TEXT NOT NULL DEFAULT '',
                json        TEXT NOT NULL,
                updated_at  TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_partida_apu_apu ON partida_apu_vinculos(apu_id);
            """);
    }

    private static void AddColumnIfMissing(SqliteConnection connection, SqliteTransaction transaction, string table, string column, string definition)
    {
        if (!TableExists(connection, table, transaction)) return;
        if (ColumnExists(connection, table, column, transaction)) return;

        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"ALTER TABLE {QuoteIdentifier(table)} ADD COLUMN {QuoteIdentifier(column)} {definition};";
        cmd.ExecuteNonQuery();
    }

    private static bool ColumnExists(SqliteConnection connection, string table, string column, SqliteTransaction? transaction = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"PRAGMA table_info({QuoteIdentifier(table)});";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string existing = reader.GetString(1);
            if (string.Equals(existing, column, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool TableExists(SqliteConnection connection, string table, SqliteTransaction? transaction = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        cmd.Parameters.AddWithValue("$name", table);
        object? value = cmd.ExecuteScalar();
        return Convert.ToInt32(value ?? 0) > 0;
    }

    private static string ExecuteScalarText(SqliteConnection connection, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        object? value = cmd.ExecuteScalar();
        return value == null || value == DBNull.Value ? "" : Convert.ToString(value) ?? "";
    }

    private static void TryCreateMigrationBackup(SqliteConnection connection, int fromVersion)
    {
        try
        {
            string databasePath = connection.DataSource;
            if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath)) return;
            if (new FileInfo(databasePath).Length == 0) return;

            using (var checkpoint = connection.CreateCommand())
            {
                checkpoint.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                checkpoint.ExecuteNonQuery();
            }

            string directory = Path.Combine(Path.GetDirectoryName(databasePath) ?? AppContext.BaseDirectory, Path.GetFileName(databasePath) + ".schema_backups");
            Directory.CreateDirectory(directory);

            string backupPath = Path.Combine(
                directory,
                $"{Path.GetFileName(databasePath)}.before_schema_v{fromVersion}_to_v{LatestSchemaVersion}_{DateTime.Now:yyyyMMdd_HHmmss}.bak");

            File.Copy(databasePath, backupPath, overwrite: false);
            RotateMigrationBackups(directory, maxBackups: 10);
        }
        catch (Exception ex)
        {
            // El backup de migración es preventivo. Si falla por bloqueo de archivo, no detenemos la apertura del proyecto.
            AppLog.Warning("SQLiteMigración", $"No se pudo crear el backup preventivo previo a migrar '{connection.DataSource}'", ex);
        }
    }

    private static void RotateMigrationBackups(string directory, int maxBackups)
    {
        var files = Directory.GetFiles(directory, "*.bak")
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Skip(maxBackups)
            .ToList();

        foreach (var file in files)
        {
            try { file.Delete(); }
            catch { }
        }
    }

    private static string QuoteIdentifier(string identifier)
    {
        if (identifier.Any(ch => !(char.IsLetterOrDigit(ch) || ch == '_')))
            throw new ArgumentException($"Identificador SQLite inválido: {identifier}", nameof(identifier));
        return "\"" + identifier.Replace("\"", "\"\"") + "\"";
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
