using System;
using System.Collections.Generic;
using System.IO;
using System.Data;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static class SQLiteProjectStore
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

    private static ProjectInfoRow PrepareProjectInfoForSave(ProjectFileData data, string savedAtUtc)
    {
        data.Proyecto ??= new ProjectInfoRow();
        data.Proyecto.LastSQLiteSavedAt = DateTime.TryParse(savedAtUtc, out var savedAt)
            ? savedAt.ToLocalTime()
            : DateTime.Now;
        return data.Proyecto;
    }

    private static void InsertProjectInfo(SqliteConnection connection, SqliteTransaction transaction, ProjectInfoRow row, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO project_info (id, nombre, cliente, moneda, estado, ubicacion, fecha_modificacion, carta_presentacion_titulo, carta_presentacion_incluida, herramientas_pct, mermas_pct, apu_costing_mode, riesgo_pct, descuento_pct, iva_pct, incluir_iva_en_total, json, updated_at)
            VALUES (1, $nombre, $cliente, $moneda, $estado, $ubicacion, $fecha_modificacion, $carta_presentacion_titulo, $carta_presentacion_incluida, $herramientas_pct, $mermas_pct, $apu_costing_mode, $riesgo_pct, $descuento_pct, $iva_pct, $incluir_iva_en_total, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                nombre = excluded.nombre,
                cliente = excluded.cliente,
                moneda = excluded.moneda,
                estado = excluded.estado,
                ubicacion = excluded.ubicacion,
                fecha_modificacion = excluded.fecha_modificacion,
                carta_presentacion_titulo = excluded.carta_presentacion_titulo,
                carta_presentacion_incluida = excluded.carta_presentacion_incluida,
                herramientas_pct = excluded.herramientas_pct,
                mermas_pct = excluded.mermas_pct,
                apu_costing_mode = excluded.apu_costing_mode,
                riesgo_pct = excluded.riesgo_pct,
                descuento_pct = excluded.descuento_pct,
                iva_pct = excluded.iva_pct,
                incluir_iva_en_total = excluded.incluir_iva_en_total,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        string fechaModificacion = row.FechaModificacion == DateTime.MinValue
            ? now
            : row.FechaModificacion.ToUniversalTime().ToString("O");

        cmd.Parameters.AddWithValue("$nombre", row.Nombre ?? "Proyecto sin nombre");
        cmd.Parameters.AddWithValue("$cliente", row.Cliente ?? "Cliente sin nombre");
        cmd.Parameters.AddWithValue("$moneda", row.MonedaPresupuesto ?? Moneda.UF);
        cmd.Parameters.AddWithValue("$estado", row.EstadoPresupuesto ?? EstadoPartida.Borrador);
        cmd.Parameters.AddWithValue("$ubicacion", row.Ubicacion ?? "");
        cmd.Parameters.AddWithValue("$fecha_modificacion", fechaModificacion);
        cmd.Parameters.AddWithValue("$carta_presentacion_titulo", row.OfertaPdf?.PresentationLetterTitle ?? "");
        cmd.Parameters.AddWithValue("$carta_presentacion_incluida", (row.OfertaPdf?.IncludePresentationLetter ?? true) ? 1 : 0);
        cmd.Parameters.AddWithValue("$herramientas_pct", (double)row.HerramientasPct);
        cmd.Parameters.AddWithValue("$mermas_pct", (double)row.MermasPct);
        cmd.Parameters.AddWithValue("$apu_costing_mode", string.IsNullOrWhiteSpace(row.ApuCostingMode) ? "CubicacionMasApuComplementarios" : row.ApuCostingMode);
        cmd.Parameters.AddWithValue("$riesgo_pct", (double)row.RiesgoPct);
        cmd.Parameters.AddWithValue("$descuento_pct", (double)row.DescuentoPct);
        cmd.Parameters.AddWithValue("$iva_pct", (double)row.IvaPct);
        cmd.Parameters.AddWithValue("$incluir_iva_en_total", row.IncluirIvaEnTotal ? 1 : 0);
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(row, JsonOptions));
        cmd.Parameters.AddWithValue("$updated_at", now);
        cmd.ExecuteNonQuery();
    }

    private static void UpsertCollections(SqliteConnection connection, SqliteTransaction transaction, ProjectInfoRow row, string now)
    {
        UpsertJsonCollection(connection, transaction, "cubicacion_cell_comments",   "id",      row.CubicacionCellComments,   x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "technical_validation_rules", "id",      row.TechnicalValidationRules, x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "real_costs",                 "id",      row.RealCosts,                x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "partida_workflow",           "item_id", row.PartidaWorkflow,          x => x.ItemId, now);
        UpsertJsonCollection(connection, transaction, "partida_timeline",           "id",      row.PartidaTimeline,          x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "proactive_alert_rules",      "id",      row.ProactiveAlertRules,      x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "estados_pago",               "id",      row.EstadosPago,              x => x.Id,     now);
        UpsertJsonCollection(connection, transaction, "antecedentes_tecnicos",      "id",      row.AntecedentesTecnicos,     x => x.Id,     now);
    }

    private static void UpsertJsonCollection<T>(
        SqliteConnection connection, SqliteTransaction transaction,
        string table, string pkColumn, List<T> rows, Func<T, string> getKey, string now)
    {
        if (rows.Count == 0)
        {
            DeleteMissingKeys(connection, transaction, table, pkColumn, Enumerable.Empty<string>());
            return;
        }

        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"""
            INSERT INTO {table} ({pkColumn}, json, updated_at)
            VALUES ($pk, $json, $updated_at)
            ON CONFLICT({pkColumn}) DO UPDATE SET
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$pk", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        var keys = new List<string>(rows.Count);
        foreach (var row in rows)
        {
            string key = getKey(row) ?? "";
            if (string.IsNullOrWhiteSpace(key)) continue;
            keys.Add(key);
            cmd.Parameters["$pk"].Value = key;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }

        DeleteMissingKeys(connection, transaction, table, pkColumn, keys);
    }

    private static void ReadCollections(SqliteConnection connection, ProjectInfoRow row)
    {
        row.CubicacionCellComments   = ReadJsonRows<CubicacionCellCommentRow>(connection, "SELECT json FROM cubicacion_cell_comments;");
        row.TechnicalValidationRules = ReadJsonRows<TechnicalValidationRuleRow>(connection, "SELECT json FROM technical_validation_rules;");
        row.RealCosts                = ReadJsonRows<RealCostRow>(connection, "SELECT json FROM real_costs;");
        row.PartidaWorkflow          = ReadJsonRows<PartidaWorkflowRow>(connection, "SELECT json FROM partida_workflow;");
        row.PartidaTimeline          = ReadJsonRows<PartidaChangeTimelineRow>(connection, "SELECT json FROM partida_timeline;");
        row.ProactiveAlertRules      = ReadJsonRows<ProactiveAlertRuleRow>(connection, "SELECT json FROM proactive_alert_rules;");
        row.EstadosPago              = ReadJsonRows<EstadoPagoRow>(connection, "SELECT json FROM estados_pago;");
        row.AntecedentesTecnicos     = ReadJsonRows<AntecedenteTecnicoRow>(connection, "SELECT json FROM antecedentes_tecnicos;");
    }

    private static void InsertItemizado(SqliteConnection connection, SqliteTransaction transaction, List<ItemizadoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO itemizado (id, sort_order, item, descripcion, unidad, cantidad, es_titulo, json, updated_at)
            VALUES ($id, $sort_order, $item, $descripcion, $unidad, $cantidad, $es_titulo, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                item = excluded.item,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                cantidad = excluded.cantidad,
                es_titulo = excluded.es_titulo,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        AddCommonParameters(cmd, "$id", "$sort_order", "$json", "$updated_at");
        cmd.Parameters.Add("$item", SqliteType.Text);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$cantidad", SqliteType.Real);
        cmd.Parameters.Add("$es_titulo", SqliteType.Integer);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            SetCommonParameters(cmd, row.Id, i, row, now);
            cmd.Parameters["$item"].Value = row.Item ?? "";
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$cantidad"].Value = (double)row.Cantidad;
            cmd.Parameters["$es_titulo"].Value = row.EsTitulo ? 1 : 0;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertMateriales(SqliteConnection connection, SqliteTransaction transaction, List<MaterialRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO materiales (codigo, sort_order, descripcion, unidad, categoria, subcategoria, subcategoria2, tipo_instalacion, especificacion_tecnica, mat_uf, mo_uf, json, updated_at)
            VALUES ($codigo, $sort_order, $descripcion, $unidad, $categoria, $subcategoria, $subcategoria2, $tipo_instalacion, $especificacion_tecnica, $mat_uf, $mo_uf, $json, $updated_at)
            ON CONFLICT(codigo) DO UPDATE SET
                sort_order = excluded.sort_order,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                categoria = excluded.categoria,
                subcategoria = excluded.subcategoria,
                subcategoria2 = excluded.subcategoria2,
                tipo_instalacion = excluded.tipo_instalacion,
                especificacion_tecnica = excluded.especificacion_tecnica,
                mat_uf = excluded.mat_uf,
                mo_uf = excluded.mo_uf,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$categoria", SqliteType.Text);
        cmd.Parameters.Add("$subcategoria", SqliteType.Text);
        cmd.Parameters.Add("$subcategoria2", SqliteType.Text);
        cmd.Parameters.Add("$tipo_instalacion", SqliteType.Text);
        cmd.Parameters.Add("$especificacion_tecnica", SqliteType.Text);
        cmd.Parameters.Add("$mat_uf", SqliteType.Real);
        cmd.Parameters.Add("$mo_uf", SqliteType.Real);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string code = string.IsNullOrWhiteSpace(row.Codigo) ? $"MAT_{i + 1:000000}" : row.Codigo.Trim();
            while (!used.Add(code)) code = code + "_" + used.Count.ToString("000");
            row.Codigo = code;

            cmd.Parameters["$codigo"].Value = row.Codigo;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$categoria"].Value = row.Categoria ?? "";
            cmd.Parameters["$subcategoria"].Value = row.Subcategoria ?? "";
            cmd.Parameters["$subcategoria2"].Value = row.Subcategoria2 ?? "";
            cmd.Parameters["$tipo_instalacion"].Value = row.TipoInstalacion ?? "";
            cmd.Parameters["$especificacion_tecnica"].Value = row.EspecificacionTecnica ?? "";
            cmd.Parameters["$mat_uf"].Value = (double)row.MatUf;
            cmd.Parameters["$mo_uf"].Value = (double)row.MoUf;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacion(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion (id, sort_order, item_id, codigo, descripcion, unidad, cantidad, mat_uf, mo_uf, area, json, updated_at)
            VALUES ($id, $sort_order, $item_id, $codigo, $descripcion, $unidad, $cantidad, $mat_uf, $mo_uf, $area, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                item_id = excluded.item_id,
                codigo = excluded.codigo,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                cantidad = excluded.cantidad,
                mat_uf = excluded.mat_uf,
                mo_uf = excluded.mo_uf,
                area = excluded.area,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$cantidad", SqliteType.Real);
        cmd.Parameters.Add("$mat_uf", SqliteType.Real);
        cmd.Parameters.Add("$mo_uf", SqliteType.Real);
        cmd.Parameters.Add("$area", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$codigo"].Value = row.Codigo ?? "";
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$cantidad"].Value = (double)row.Cantidad;
            cmd.Parameters["$mat_uf"].Value = (double)row.MatUf;
            cmd.Parameters["$mo_uf"].Value = (double)row.MoUf;
            cmd.Parameters["$area"].Value = row.Area ?? "General";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertPlantillas(SqliteConnection connection, SqliteTransaction transaction, List<TemplateRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO plantillas (nombre, sort_order, descripcion, unidad_base, area, json, updated_at)
            VALUES ($nombre, $sort_order, $descripcion, $unidad_base, $area, $json, $updated_at)
            ON CONFLICT(nombre) DO UPDATE SET
                sort_order = excluded.sort_order,
                descripcion = excluded.descripcion,
                unidad_base = excluded.unidad_base,
                area = excluded.area,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad_base", SqliteType.Text);
        cmd.Parameters.Add("$area", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            string name = string.IsNullOrWhiteSpace(row.Nombre) ? $"Plantilla {i + 1}" : row.Nombre.Trim();
            while (!used.Add(name)) name = name + "_" + used.Count.ToString("000");
            row.Nombre = name;

            cmd.Parameters["$nombre"].Value = row.Nombre;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad_base"].Value = row.UnidadBase ?? "";
            cmd.Parameters["$area"].Value = row.Area ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertConjuntosElectricos(SqliteConnection connection, SqliteTransaction transaction, List<ConjuntoElectricoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO conjuntos_electricos (id, sort_order, codigo, nombre, tipo, json, updated_at)
            VALUES ($id, $sort_order, $codigo, $nombre, $tipo, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                codigo = excluded.codigo,
                nombre = excluded.nombre,
                tipo = excluded.tipo,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$tipo", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$codigo"].Value = row.Codigo ?? "";
            cmd.Parameters["$nombre"].Value = row.Nombre ?? "";
            cmd.Parameters["$tipo"].Value = row.TipoConjunto ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionComposition(SqliteConnection connection, SqliteTransaction transaction, ProjectFileData data, string now)
    {
        var recursos = data.CubicacionRecursos ?? new List<CubicacionRecursoRow>();
        InsertCubicacionRecursos(connection, transaction, recursos, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_recursos", "id", recursos.Select(x => x.Id));

        var zonas = data.CubicacionZonaCantidades ?? new List<CubicacionZonaCantidadRow>();
        InsertCubicacionZonaCantidades(connection, transaction, zonas, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_zona_cantidades", "id", zonas.Select(x => x.Id));

        var valorizaciones = data.CubicacionValorizaciones ?? new List<CubicacionValorizacionRow>();
        InsertCubicacionValorizaciones(connection, transaction, valorizaciones, now);
        DeleteMissingKeys(connection, transaction, "cubicacion_valorizaciones", "id", valorizaciones.Select(x => x.Id));

        var links = data.PartidaApuVinculos ?? new List<PartidaApuVinculoRow>();
        InsertPartidaApuVinculos(connection, transaction, links, now);
        DeleteMissingKeys(connection, transaction, "partida_apu_vinculos", "item_id", links.Select(x => x.ItemId));
    }

    private static void InsertCubicacionRecursos(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionRecursoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_recursos (id, item_id, sort_order, json, updated_at)
            VALUES ($id, $item_id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                item_id = excluded.item_id,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionZonaCantidades(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionZonaCantidadRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_zona_cantidades (id, recurso_id, item_id, sort_order, json, updated_at)
            VALUES ($id, $recurso_id, $item_id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                recurso_id = excluded.recurso_id,
                item_id = excluded.item_id,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$recurso_id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$recurso_id"].Value = row.RecursoId ?? "";
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionValorizaciones(SqliteConnection connection, SqliteTransaction transaction, List<CubicacionValorizacionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_valorizaciones (id, recurso_id, item_id, json, updated_at)
            VALUES ($id, $recurso_id, $item_id, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                recurso_id = excluded.recurso_id,
                item_id = excluded.item_id,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$recurso_id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$recurso_id"].Value = row.RecursoId ?? "";
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertPartidaApuVinculos(SqliteConnection connection, SqliteTransaction transaction, List<PartidaApuVinculoRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO partida_apu_vinculos (item_id, apu_id, json, updated_at)
            VALUES ($item_id, $apu_id, $json, $updated_at)
            ON CONFLICT(item_id) DO UPDATE SET
                apu_id = excluded.apu_id,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$apu_id", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            if (string.IsNullOrWhiteSpace(row.ItemId)) continue;
            cmd.Parameters["$item_id"].Value = row.ItemId;
            cmd.Parameters["$apu_id"].Value = row.ApuId ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertQtyHeaders(SqliteConnection connection, SqliteTransaction transaction, Dictionary<string, string[]> headers, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO qty_headers (item_id, json, updated_at)
            VALUES ($item_id, $json, $updated_at)
            ON CONFLICT(item_id) DO UPDATE SET
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var kv in headers)
        {
            if (string.IsNullOrWhiteSpace(kv.Key)) continue;
            cmd.Parameters["$item_id"].Value = kv.Key;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(kv.Value ?? Array.Empty<string>(), JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCalculadora(SqliteConnection connection, SqliteTransaction transaction, List<CalcCellRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO calculadora (row_idx, col_idx, value, updated_at)
            VALUES ($row_idx, $col_idx, $value, $updated_at)
            ON CONFLICT(row_idx, col_idx) DO UPDATE SET
                value = excluded.value,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$row_idx", SqliteType.Integer);
        cmd.Parameters.Add("$col_idx", SqliteType.Integer);
        cmd.Parameters.Add("$value", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        foreach (var row in rows)
        {
            cmd.Parameters["$row_idx"].Value = row.Row;
            cmd.Parameters["$col_idx"].Value = row.Col;
            cmd.Parameters["$value"].Value = row.Value ?? "";
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertVersiones(SqliteConnection connection, SqliteTransaction transaction, List<BudgetVersionRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO versiones (id, sort_order, codigo, nombre, estado, json, updated_at)
            VALUES ($id, $sort_order, $codigo, $nombre, $estado, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                codigo = excluded.codigo,
                nombre = excluded.nombre,
                estado = excluded.estado,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$codigo", SqliteType.Text);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$estado", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$codigo"].Value = row.Codigo ?? "";
            cmd.Parameters["$nombre"].Value = row.Nombre ?? "";
            cmd.Parameters["$estado"].Value = row.Estado ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }


    private static void InsertApus(SqliteConnection connection, SqliteTransaction transaction, List<ApuRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO apu (id, sort_order, item_id, descripcion, unidad, precio_unit_uf, estado, fuente_precio, proveedor, fecha_precio, json, updated_at)
            VALUES ($id, $sort_order, $item_id, $descripcion, $unidad, $precio_unit_uf, $estado, $fuente_precio, $proveedor, $fecha_precio, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                item_id = excluded.item_id,
                descripcion = excluded.descripcion,
                unidad = excluded.unidad,
                precio_unit_uf = excluded.precio_unit_uf,
                estado = excluded.estado,
                fuente_precio = excluded.fuente_precio,
                proveedor = excluded.proveedor,
                fecha_precio = excluded.fecha_precio,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$descripcion", SqliteType.Text);
        cmd.Parameters.Add("$unidad", SqliteType.Text);
        cmd.Parameters.Add("$precio_unit_uf", SqliteType.Real);
        cmd.Parameters.Add("$estado", SqliteType.Text);
        cmd.Parameters.Add("$fuente_precio", SqliteType.Text);
        cmd.Parameters.Add("$proveedor", SqliteType.Text);
        cmd.Parameters.Add("$fecha_precio", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$descripcion"].Value = row.Descripcion ?? "";
            cmd.Parameters["$unidad"].Value = row.Unidad ?? "";
            cmd.Parameters["$precio_unit_uf"].Value = (double)row.PrecioUnitUf;
            cmd.Parameters["$estado"].Value = row.Estado ?? EstadoRecurso.OK;
            cmd.Parameters["$fuente_precio"].Value = row.FuentePrecio ?? "";
            cmd.Parameters["$proveedor"].Value = row.Proveedor ?? "";
            cmd.Parameters["$fecha_precio"].Value = (row.FechaPrecio == DateTime.MinValue ? DateTime.Today : row.FechaPrecio).ToString("yyyy-MM-dd");
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertOrdenesCambio(SqliteConnection connection, SqliteTransaction transaction, List<ChangeOrderRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO ordenes_cambio (id, sort_order, numero, titulo, estado, delta_costo_uf, delta_venta_uf, json, updated_at)
            VALUES ($id, $sort_order, $numero, $titulo, $estado, $delta_costo_uf, $delta_venta_uf, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                numero = excluded.numero,
                titulo = excluded.titulo,
                estado = excluded.estado,
                delta_costo_uf = excluded.delta_costo_uf,
                delta_venta_uf = excluded.delta_venta_uf,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$numero", SqliteType.Text);
        cmd.Parameters.Add("$titulo", SqliteType.Text);
        cmd.Parameters.Add("$estado", SqliteType.Text);
        cmd.Parameters.Add("$delta_costo_uf", SqliteType.Real);
        cmd.Parameters.Add("$delta_venta_uf", SqliteType.Real);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(row.Numero)) row.Numero = $"OC-{i + 1:000}";
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$numero"].Value = row.Numero ?? "";
            cmd.Parameters["$titulo"].Value = row.Titulo ?? "";
            cmd.Parameters["$estado"].Value = row.Estado ?? EstadoPartida.Borrador;
            cmd.Parameters["$delta_costo_uf"].Value = (double)row.DeltaCostoUf;
            cmd.Parameters["$delta_venta_uf"].Value = (double)row.DeltaVentaUf;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }


    private static void DeleteMissingKeys(SqliteConnection connection, SqliteTransaction transaction, string table, string keyColumn, IEnumerable<string?> currentKeys)
    {
        var current = new HashSet<string>(
            currentKeys.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var existing = new List<string>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = $"SELECT {keyColumn} FROM {table};";
            using var reader = read.ExecuteReader();
            while (reader.Read())
            {
                if (!reader.IsDBNull(0)) existing.Add(reader.GetString(0));
            }
        }

        using var delete = connection.CreateCommand();
        delete.Transaction = transaction;
        delete.CommandText = $"DELETE FROM {table} WHERE {keyColumn} = $key;";
        delete.Parameters.Add("$key", SqliteType.Text);
        delete.Prepare();

        foreach (string key in existing)
        {
            if (current.Contains(key)) continue;
            delete.Parameters["$key"].Value = key;
            delete.ExecuteNonQuery();
        }
    }

    private static void DeleteMissingCalcCells(SqliteConnection connection, SqliteTransaction transaction, List<CalcCellRow> rows)
    {
        var current = rows
            .Select(x => $"{x.Row}:{x.Col}")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var existing = new List<(int Row, int Col)>();
        using (var read = connection.CreateCommand())
        {
            read.Transaction = transaction;
            read.CommandText = "SELECT row_idx, col_idx FROM calculadora;";
            using var reader = read.ExecuteReader();
            while (reader.Read())
                existing.Add((reader.GetInt32(0), reader.GetInt32(1)));
        }

        using var delete = connection.CreateCommand();
        delete.Transaction = transaction;
        delete.CommandText = "DELETE FROM calculadora WHERE row_idx = $row_idx AND col_idx = $col_idx;";
        delete.Parameters.Add("$row_idx", SqliteType.Integer);
        delete.Parameters.Add("$col_idx", SqliteType.Integer);
        delete.Prepare();

        foreach (var cell in existing)
        {
            if (current.Contains($"{cell.Row}:{cell.Col}")) continue;
            delete.Parameters["$row_idx"].Value = cell.Row;
            delete.Parameters["$col_idx"].Value = cell.Col;
            delete.ExecuteNonQuery();
        }
    }

    private static ProjectInfoRow? ReadProjectInfo(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT json FROM project_info WHERE id = 1;";
        object? value = cmd.ExecuteScalar();
        if (value == null || value == DBNull.Value) return null;
        return JsonSerializer.Deserialize<ProjectInfoRow>(Convert.ToString(value) ?? "{}", JsonOptions);
    }

    private static List<T> ReadJsonRows<T>(SqliteConnection connection, string sql)
    {
        var rows = new List<T>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = sql;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string json = reader.GetString(0);
            var row = JsonSerializer.Deserialize<T>(json, JsonOptions);
            if (row != null) rows.Add(row);
        }
        return rows;
    }

    private static List<CalcCellRow> ReadCalcCells(SqliteConnection connection)
    {
        var rows = new List<CalcCellRow>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT row_idx, col_idx, value FROM calculadora ORDER BY row_idx, col_idx;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new CalcCellRow
            {
                Row = reader.GetInt32(0),
                Col = reader.GetInt32(1),
                Value = reader.GetString(2)
            });
        }
        return rows;
    }

    private static Dictionary<string, string[]> ReadQtyHeaders(SqliteConnection connection)
    {
        var result = new Dictionary<string, string[]>();
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT item_id, json FROM qty_headers ORDER BY item_id;";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            string itemId = reader.GetString(0);
            string json = reader.GetString(1);
            result[itemId] = JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? Array.Empty<string>();
        }
        return result;
    }

    private static void UpsertMeta(SqliteConnection connection, SqliteTransaction transaction, string key, string value)
    {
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

    private static string? ReadMeta(SqliteConnection connection, string key)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT value FROM app_meta WHERE key = $key;";
        cmd.Parameters.AddWithValue("$key", key);
        object? value = cmd.ExecuteScalar();
        return value == null || value == DBNull.Value ? null : Convert.ToString(value);
    }

    private static void AddCommonParameters(SqliteCommand cmd, string id, string sortOrder, string json, string updatedAt)
    {
        cmd.Parameters.Add(id, SqliteType.Text);
        cmd.Parameters.Add(sortOrder, SqliteType.Integer);
        cmd.Parameters.Add(json, SqliteType.Text);
        cmd.Parameters.Add(updatedAt, SqliteType.Text);
    }

    private static void SetCommonParameters<T>(SqliteCommand cmd, string id, int sortOrder, T row, string now)
    {
        cmd.Parameters["$id"].Value = id;
        cmd.Parameters["$sort_order"].Value = sortOrder;
        cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
        cmd.Parameters["$updated_at"].Value = now;
    }

    private static void InsertZonas(SqliteConnection connection, SqliteTransaction transaction, List<ZonaProyecto> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO zonas (id, sort_order, json, updated_at)
            VALUES ($id, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertMediciones(SqliteConnection connection, SqliteTransaction transaction, List<MeasurementLineRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO mediciones (id, item_id, cubicacion_row_id, zona_offset, sort_order, json, updated_at)
            VALUES ($id, $item_id, $cubicacion_row_id, $zona_offset, $sort_order, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                item_id = excluded.item_id,
                cubicacion_row_id = excluded.cubicacion_row_id,
                zona_offset = excluded.zona_offset,
                sort_order = excluded.sort_order,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$item_id", SqliteType.Text);
        cmd.Parameters.Add("$cubicacion_row_id", SqliteType.Text);
        cmd.Parameters.Add("$zona_offset", SqliteType.Integer);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$item_id"].Value = row.ItemId ?? "";
            cmd.Parameters["$cubicacion_row_id"].Value = row.CubicacionRowId ?? "";
            cmd.Parameters["$zona_offset"].Value = row.ZonaOffset;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static List<ZonaProyecto> ReadZonas(SqliteConnection connection)
        => ReadJsonRows<ZonaProyecto>(connection, "SELECT json FROM zonas ORDER BY sort_order, id;");

    private static List<MeasurementLineRow> ReadMediciones(SqliteConnection connection)
        => ReadJsonRows<MeasurementLineRow>(connection, "SELECT json FROM mediciones ORDER BY sort_order, id;");

    private static void InsertCubicacionSC(SqliteConnection connection, SqliteTransaction transaction, List<CuadroCargaSCRow> rows, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_sc (id, sort_order, nombre, json, updated_at)
            VALUES ($id, $sort_order, $nombre, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                sort_order = excluded.sort_order,
                nombre = excluded.nombre,
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.Add("$id", SqliteType.Text);
        cmd.Parameters.Add("$sort_order", SqliteType.Integer);
        cmd.Parameters.Add("$nombre", SqliteType.Text);
        cmd.Parameters.Add("$json", SqliteType.Text);
        cmd.Parameters.Add("$updated_at", SqliteType.Text);
        cmd.Prepare();

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (string.IsNullOrWhiteSpace(row.Id)) row.Id = Guid.NewGuid().ToString("N");
            cmd.Parameters["$id"].Value = row.Id;
            cmd.Parameters["$sort_order"].Value = i;
            cmd.Parameters["$nombre"].Value = row.Nombre ?? "";
            cmd.Parameters["$json"].Value = JsonSerializer.Serialize(row, JsonOptions);
            cmd.Parameters["$updated_at"].Value = now;
            cmd.ExecuteNonQuery();
        }
    }

    private static void InsertCubicacionScConfig(SqliteConnection connection, SqliteTransaction transaction, CubicacionScConfig config, string now)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO cubicacion_sc_config (id, json, updated_at)
            VALUES (1, $json, $updated_at)
            ON CONFLICT(id) DO UPDATE SET
                json = excluded.json,
                updated_at = excluded.updated_at;
            """;
        cmd.Parameters.AddWithValue("$json", JsonSerializer.Serialize(config, JsonOptions));
        cmd.Parameters.AddWithValue("$updated_at", now);
        cmd.ExecuteNonQuery();
    }

    private static CubicacionScConfig ReadCubicacionScConfig(SqliteConnection connection)
    {
        if (!TableExistsStatic(connection, "cubicacion_sc_config")) return CubicacionScConfig.Default();

        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT json FROM cubicacion_sc_config WHERE id = 1;";
        object? value = cmd.ExecuteScalar();
        if (value == null || value == DBNull.Value) return CubicacionScConfig.Default();

        var config = JsonSerializer.Deserialize<CubicacionScConfig>(Convert.ToString(value) ?? "{}", JsonOptions);
        return config ?? CubicacionScConfig.Default();
    }

    private static bool TableExistsStatic(SqliteConnection connection, string table)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;";
        cmd.Parameters.AddWithValue("$name", table);
        object? value = cmd.ExecuteScalar();
        return Convert.ToInt32(value ?? 0) > 0;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction? transaction, string sql)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }
}
