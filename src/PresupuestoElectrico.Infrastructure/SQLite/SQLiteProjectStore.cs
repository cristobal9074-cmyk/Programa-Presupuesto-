using System;
using System.Collections.Generic;
using System.IO;
using System.Data;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    public static void SaveSnapshot(string databasePath, ProjectFileData data)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Ruta SQLite vacía.", nameof(databasePath));

        Directory.CreateDirectory(Path.GetDirectoryName(databasePath) ?? AppContext.BaseDirectory);

        using var connection = Open(databasePath);
        EnsureSchema(connection);

        using var transaction = BeginWriteTransaction(connection);
        try
        {
            string now = DateTime.UtcNow.ToString("O");
            UpsertMeta(connection, transaction, "schema_version", SQLiteSchemaMigrator.LatestSchemaVersion.ToString());
            UpsertMeta(connection, transaction, "product_version", ProductVersionInfo.ProductVersion);
            UpsertMeta(connection, transaction, "project_format_version", ProductVersionInfo.ProjectFormatVersion.ToString());
            UpsertMeta(connection, transaction, "calculation_engine_version", ProductVersionInfo.CalculationEngineVersion.ToString());
            UpsertMeta(connection, transaction, "saved_at", now);
            UpsertMeta(connection, transaction, "active_version_id", data.ActiveVersionId ?? "");

            var proyecto = PrepareProjectInfoForSave(data, now);
            InsertProjectInfo(connection, transaction, proyecto, now);
            UpsertCollections(connection, transaction, proyecto, now);

            var itemizado = data.Itemizado ?? new List<ItemizadoRow>();
            InsertItemizado(connection, transaction, itemizado, now);
            DeleteMissingKeys(connection, transaction, "itemizado", "id", itemizado.Select(x => x.Id));

            var materiales = data.Materiales ?? new List<MaterialRow>();
            InsertMateriales(connection, transaction, materiales, now);
            DeleteMissingKeys(connection, transaction, "materiales", "codigo", materiales.Select(x => x.Codigo));

            var cubicacion = data.Cubicacion ?? new List<CubicacionRow>();
            InsertCubicacion(connection, transaction, cubicacion, now);
            DeleteMissingKeys(connection, transaction, "cubicacion", "id", cubicacion.Select(x => x.Id));

            var plantillas = data.Plantillas ?? new List<TemplateRow>();
            InsertPlantillas(connection, transaction, plantillas, now);
            DeleteMissingKeys(connection, transaction, "plantillas", "nombre", plantillas.Select(x => x.Nombre));

            var conjuntos = data.ConjuntosElectricos ?? new List<ConjuntoElectricoRow>();
            InsertConjuntosElectricos(connection, transaction, conjuntos, now);
            DeleteMissingKeys(connection, transaction, "conjuntos_electricos", "id", conjuntos.Select(x => x.Id));

            InsertCubicacionComposition(connection, transaction, data, now);

            var qtyHeaders = data.QtyHeadersByItem ?? new Dictionary<string, string[]>();
            InsertQtyHeaders(connection, transaction, qtyHeaders, now);
            DeleteMissingKeys(connection, transaction, "qty_headers", "item_id", qtyHeaders.Keys);

            var calculadora = data.Calculadora ?? new List<CalcCellRow>();
            InsertCalculadora(connection, transaction, calculadora, now);
            DeleteMissingCalcCells(connection, transaction, calculadora);

            var versiones = data.Versiones ?? new List<BudgetVersionRow>();
            InsertVersiones(connection, transaction, versiones, now);
            DeleteMissingKeys(connection, transaction, "versiones", "id", versiones.Select(x => x.Id));

            var apus = data.Apus ?? new List<ApuRow>();
            InsertApus(connection, transaction, apus, now);
            DeleteMissingKeys(connection, transaction, "apu", "id", apus.Select(x => x.Id));

            var ordenes = data.OrdenesCambio ?? new List<ChangeOrderRow>();
            InsertOrdenesCambio(connection, transaction, ordenes, now);
            DeleteMissingKeys(connection, transaction, "ordenes_cambio", "id", ordenes.Select(x => x.Id));

            var zonas = data.Zonas ?? new List<ZonaProyecto>();
            InsertZonas(connection, transaction, zonas, now);
            DeleteMissingKeys(connection, transaction, "zonas", "id", zonas.Select(x => x.Id));

            var mediciones = data.Mediciones ?? new List<MeasurementLineRow>();
            InsertMediciones(connection, transaction, mediciones, now);
            DeleteMissingKeys(connection, transaction, "mediciones", "id", mediciones.Select(x => x.Id));

            var cubicacionSc = data.CubicacionSC ?? new List<CuadroCargaSCRow>();
            InsertCubicacionSC(connection, transaction, cubicacionSc, now);
            DeleteMissingKeys(connection, transaction, "cubicacion_sc", "id", cubicacionSc.Select(x => x.Id));

            InsertCubicacionScConfig(connection, transaction, data.CubicacionScConfig ?? CubicacionScConfig.Default(), now);

            transaction.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Error("SQLite", $"Falló el guardado completo del proyecto en '{databasePath}'; se revierte la transacción", ex);
            transaction.Rollback();
            throw;
        }
    }

    public static void SaveIncremental(string databasePath, ProjectFileData data, IReadOnlyCollection<string> dirtyScopes)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
            throw new ArgumentException("Ruta SQLite vacía.", nameof(databasePath));

        if (dirtyScopes == null || dirtyScopes.Count == 0)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(databasePath) ?? AppContext.BaseDirectory);

        using var connection = Open(databasePath);
        EnsureSchema(connection);

        var scopes = new HashSet<string>(dirtyScopes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
        string now = DateTime.UtcNow.ToString("O");

        using var transaction = BeginWriteTransaction(connection);
        try
        {
            UpsertMeta(connection, transaction, "schema_version", SQLiteSchemaMigrator.LatestSchemaVersion.ToString());
            UpsertMeta(connection, transaction, "product_version", ProductVersionInfo.ProductVersion);
            UpsertMeta(connection, transaction, "project_format_version", ProductVersionInfo.ProjectFormatVersion.ToString());
            UpsertMeta(connection, transaction, "calculation_engine_version", ProductVersionInfo.CalculationEngineVersion.ToString());
            UpsertMeta(connection, transaction, "saved_at", now);

            if (scopes.Contains("meta") || scopes.Contains("versiones") || scopes.Contains("apu") || scopes.Contains("ordenes_cambio") || scopes.Contains("project_info"))
                UpsertMeta(connection, transaction, "active_version_id", data.ActiveVersionId ?? "");

            if (scopes.Contains("project_info") || scopes.Contains("meta"))
            {
                var proyecto = PrepareProjectInfoForSave(data, now);
                InsertProjectInfo(connection, transaction, proyecto, now);
                if (scopes.Contains("project_info"))
                    UpsertCollections(connection, transaction, proyecto, now);
            }

            if (scopes.Contains("itemizado"))
            {
                var rows = data.Itemizado ?? new List<ItemizadoRow>();
                InsertItemizado(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "itemizado", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("materiales"))
            {
                var rows = data.Materiales ?? new List<MaterialRow>();
                InsertMateriales(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "materiales", "codigo", rows.Select(x => x.Codigo));
            }

            if (scopes.Contains("cubicacion"))
            {
                var rows = data.Cubicacion ?? new List<CubicacionRow>();
                InsertCubicacion(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "cubicacion", "id", rows.Select(x => x.Id));

                InsertCubicacionComposition(connection, transaction, data, now);

                InsertQtyHeaders(connection, transaction, data.QtyHeadersByItem ?? new Dictionary<string, string[]>(), now);
                DeleteMissingKeys(connection, transaction, "qty_headers", "item_id", (data.QtyHeadersByItem ?? new Dictionary<string, string[]>()).Keys);
            }

            if (scopes.Contains("apu"))
            {
                var rows = data.Apus ?? new List<ApuRow>();
                InsertApus(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "apu", "id", rows.Select(x => x.Id));

                var links = data.PartidaApuVinculos ?? new List<PartidaApuVinculoRow>();
                InsertPartidaApuVinculos(connection, transaction, links, now);
                DeleteMissingKeys(connection, transaction, "partida_apu_vinculos", "item_id", links.Select(x => x.ItemId));
            }

            if (scopes.Contains("qty_headers"))
            {
                var headers = data.QtyHeadersByItem ?? new Dictionary<string, string[]>();
                InsertQtyHeaders(connection, transaction, headers, now);
                DeleteMissingKeys(connection, transaction, "qty_headers", "item_id", headers.Keys);
            }

            if (scopes.Contains("plantillas"))
            {
                var rows = data.Plantillas ?? new List<TemplateRow>();
                InsertPlantillas(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "plantillas", "nombre", rows.Select(x => x.Nombre));
            }

            if (scopes.Contains("conjuntos_electricos"))
            {
                var rows = data.ConjuntosElectricos ?? new List<ConjuntoElectricoRow>();
                InsertConjuntosElectricos(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "conjuntos_electricos", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("calculadora"))
            {
                var rows = data.Calculadora ?? new List<CalcCellRow>();
                InsertCalculadora(connection, transaction, rows, now);
                DeleteMissingCalcCells(connection, transaction, rows);
            }

            if (scopes.Contains("versiones"))
            {
                var rows = data.Versiones ?? new List<BudgetVersionRow>();
                InsertVersiones(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "versiones", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("ordenes_cambio"))
            {
                var rows = data.OrdenesCambio ?? new List<ChangeOrderRow>();
                InsertOrdenesCambio(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "ordenes_cambio", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("zonas") || scopes.Contains("cubicacion"))
            {
                var rows = data.Zonas ?? new List<ZonaProyecto>();
                InsertZonas(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "zonas", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("mediciones") || scopes.Contains("cubicacion"))
            {
                var rows = data.Mediciones ?? new List<MeasurementLineRow>();
                InsertMediciones(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "mediciones", "id", rows.Select(x => x.Id));
            }

            if (scopes.Contains("cubicacion_sc"))
            {
                var rows = data.CubicacionSC ?? new List<CuadroCargaSCRow>();
                InsertCubicacionSC(connection, transaction, rows, now);
                DeleteMissingKeys(connection, transaction, "cubicacion_sc", "id", rows.Select(x => x.Id));

                InsertCubicacionScConfig(connection, transaction, data.CubicacionScConfig ?? CubicacionScConfig.Default(), now);
            }

            transaction.Commit();
        }
        catch (Exception ex)
        {
            AppLog.Error("SQLite", $"Falló el guardado incremental del proyecto en '{databasePath}'; se revierte la transacción", ex);
            transaction.Rollback();
            throw;
        }
    }

    public static ProjectFileData LoadSnapshot(string databasePath)
    {
        if (!File.Exists(databasePath))
            throw new FileNotFoundException("No existe la base SQLite del proyecto.", databasePath);

        using var connection = Open(databasePath);
        EnsureSchema(connection);

        var proyecto = ReadProjectInfo(connection) ?? new ProjectInfoRow();
        ReadCollections(connection, proyecto);

        var data = new ProjectFileData
        {
            Proyecto = proyecto,
            Itemizado = ReadJsonRows<ItemizadoRow>(connection, "SELECT json FROM itemizado ORDER BY sort_order, id;"),
            Materiales = ReadJsonRows<MaterialRow>(connection, "SELECT json FROM materiales ORDER BY sort_order, codigo;"),
            Cubicacion = ReadJsonRows<CubicacionRow>(connection, "SELECT json FROM cubicacion ORDER BY sort_order, id;"),
            Plantillas = ReadJsonRows<TemplateRow>(connection, "SELECT json FROM plantillas ORDER BY sort_order, nombre;"),
            ConjuntosElectricos = ReadJsonRows<ConjuntoElectricoRow>(connection, "SELECT json FROM conjuntos_electricos ORDER BY sort_order, codigo;"),
            CubicacionRecursos = ReadJsonRows<CubicacionRecursoRow>(connection, "SELECT json FROM cubicacion_recursos ORDER BY sort_order, id;"),
            CubicacionZonaCantidades = ReadJsonRows<CubicacionZonaCantidadRow>(connection, "SELECT json FROM cubicacion_zona_cantidades ORDER BY sort_order, id;"),
            CubicacionValorizaciones = ReadJsonRows<CubicacionValorizacionRow>(connection, "SELECT json FROM cubicacion_valorizaciones ORDER BY recurso_id, id;"),
            PartidaApuVinculos = ReadJsonRows<PartidaApuVinculoRow>(connection, "SELECT json FROM partida_apu_vinculos ORDER BY item_id;"),
            Calculadora = ReadCalcCells(connection),
            Versiones = ReadJsonRows<BudgetVersionRow>(connection, "SELECT json FROM versiones ORDER BY sort_order, id;"),
            Apus = ReadJsonRows<ApuRow>(connection, "SELECT json FROM apu ORDER BY sort_order, id;"),
            OrdenesCambio = ReadJsonRows<ChangeOrderRow>(connection, "SELECT json FROM ordenes_cambio ORDER BY sort_order, numero;"),
            QtyHeadersByItem = ReadQtyHeaders(connection),
            Zonas = ReadZonas(connection),
            Mediciones = ReadMediciones(connection),
            CubicacionSC = ReadJsonRows<CuadroCargaSCRow>(connection, "SELECT json FROM cubicacion_sc ORDER BY sort_order, id;"),
            CubicacionScConfig = ReadCubicacionScConfig(connection),
            ActiveVersionId = ReadMeta(connection, "active_version_id") ?? ""
        };

        return data;
    }

    public static DateTime GetLastSavedAt(string databasePath)
    {
        if (!File.Exists(databasePath)) return DateTime.MinValue;

        using var connection = Open(databasePath);
        EnsureSchema(connection);
        string? value = ReadMeta(connection, "saved_at");
        return DateTime.TryParse(value, out DateTime result) ? result.ToLocalTime() : File.GetLastWriteTime(databasePath);
    }

    private static SqliteTransaction BeginWriteTransaction(SqliteConnection connection)
    {
        // Hist. CRÍTICO/ALTO:
        // Todas las escrituras compuestas usan una transacción explícita y única.
        // Serializable evita que otro escritor intercale cambios mientras se eliminan/insertan
        // múltiples tablas del proyecto. Si ocurre una excepción antes del Commit(), el catch
        // ejecuta Rollback() y SQLite conserva el último estado consistente.
        return connection.BeginTransaction(IsolationLevel.Serializable);
    }

    private static SqliteConnection Open(string databasePath)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        };

        var connection = new SqliteConnection(builder.ToString());
        connection.Open();

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "PRAGMA journal_mode=WAL;";
            cmd.ExecuteNonQuery();
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "PRAGMA synchronous=NORMAL;";
            cmd.ExecuteNonQuery();
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "PRAGMA foreign_keys=ON;";
            cmd.ExecuteNonQuery();
        }

        return connection;
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        SQLiteSchemaMigrator.MigrateToLatest(connection);
    }
}
