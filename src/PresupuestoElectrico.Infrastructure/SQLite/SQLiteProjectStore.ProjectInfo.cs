using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace PresupuestoElectrico;

public static partial class SQLiteProjectStore
{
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
}
