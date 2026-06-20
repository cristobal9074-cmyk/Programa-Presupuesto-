using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace PresupuestoElectrico;

public sealed record BudgetWorkflowTransitionResult(
    bool Ok,
    string PreviousStatus,
    string NextStatus,
    string Message,
    BudgetStatusHistoryRow? HistoryRow = null);

/// <summary>
/// Hist.: punto único para cambiar el estado formal del presupuesto.
/// Evita que MainForm, exportes y diálogos escriban EstadoPresupuesto por caminos distintos.
/// </summary>
public static class BudgetWorkflowStatusService
{
    private static readonly string[] KnownStatuses =
    {
        "Borrador", "En revisión", "Enviado", "Aprobado", "Rechazado", "Adjudicado", "Ejecutado", "Perdido", "Anulado"
    };

    private static readonly Dictionary<string, string[]> AllowedTransitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Borrador"] = new[] { "En revisión", "Enviado", "Anulado" },
        ["En revisión"] = new[] { "Borrador", "Enviado", "Aprobado", "Rechazado", "Anulado" },
        ["Enviado"] = new[] { "En revisión", "Aprobado", "Rechazado", "Anulado" },
        ["Aprobado"] = new[] { "En revisión", "Adjudicado", "Ejecutado", "Perdido", "Anulado" },
        ["Adjudicado"] = new[] { "Ejecutado", "Anulado" },
        ["Ejecutado"] = new[] { "Anulado" },
        ["Rechazado"] = new[] { "Borrador", "En revisión", "Anulado" },
        ["Perdido"] = new[] { "Borrador", "Anulado" },
        ["Anulado"] = new[] { "Borrador" }
    };

    public static IReadOnlyList<string> Statuses => KnownStatuses;

    public static BudgetWorkflowTransitionResult TryApplyTransition(
        ProjectInfoRow project,
        string requestedStatus,
        string userName,
        string note,
        bool addHistory,
        bool enforceTransitions)
    {
        if (project == null) throw new ArgumentNullException(nameof(project));

        string previous = Normalize(project.EstadoPresupuesto);
        string next = Normalize(requestedStatus);
        project.EstadoPresupuesto = previous;

        if (string.Equals(previous, next, StringComparison.OrdinalIgnoreCase))
            return new BudgetWorkflowTransitionResult(true, previous, next, "Estado sin cambios.");

        if (enforceTransitions && !IsAllowedTransition(previous, next))
        {
            string allowed = AllowedTransitions.TryGetValue(previous, out var list)
                ? string.Join(", ", list)
                : "Borrador";

            return new BudgetWorkflowTransitionResult(
                false,
                previous,
                next,
                $"Transición no permitida: {previous} → {next}. Desde {previous} puedes pasar a: {allowed}.");
        }

        project.EstadoPresupuesto = next;

        BudgetStatusHistoryRow? row = null;
        if (addHistory)
        {
            row = CreateHistoryRow(project, previous, next, userName, note);
            project.HistorialEstados ??= new List<BudgetStatusHistoryRow>();
            project.HistorialEstados.Add(row);
        }

        return new BudgetWorkflowTransitionResult(true, previous, next, $"Estado actualizado: {previous} → {next}.", row);
    }

    public static bool IsAllowedTransition(string currentStatus, string nextStatus)
    {
        string current = Normalize(currentStatus);
        string next = Normalize(nextStatus);
        if (string.Equals(current, next, StringComparison.OrdinalIgnoreCase)) return true;
        return AllowedTransitions.TryGetValue(current, out var allowed)
            && allowed.Any(x => string.Equals(x, next, StringComparison.OrdinalIgnoreCase));
    }

    public static string Normalize(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return "Borrador";
        string value = RemoveAccents(status.Trim().ToUpperInvariant());
        if (value.Contains("ANUL")) return "Anulado";
        if (value.Contains("PERD")) return "Perdido";
        if (value.Contains("EJEC")) return "Ejecutado";
        if (value.Contains("ADJUD")) return "Adjudicado";
        if (value.Contains("RECHAZ")) return "Rechazado";
        if (value.Contains("APROB")) return "Aprobado";
        if (value.Contains("ENVI")) return "Enviado";
        if (value.Contains("REVISION") || value.Contains("REVIS")) return "En revisión";
        if (value.Contains("BORR") || value.Contains("DRAFT")) return "Borrador";
        return KnownStatuses.FirstOrDefault(x => string.Equals(x, status.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "Borrador";
    }

    private static BudgetStatusHistoryRow CreateHistoryRow(ProjectInfoRow project, string previous, string next, string userName, string note)
    {
        var now = AppClock.Now;
        string user = string.IsNullOrWhiteSpace(userName) ? Environment.UserName : userName.Trim();
        var row = new BudgetStatusHistoryRow
        {
            EstadoAnterior = previous,
            EstadoNuevo = next,
            Fecha = now,
            Usuario = user,
            Nota = string.IsNullOrWhiteSpace(note) ? "Sin nota registrada." : note.Trim()
        };

        bool approvalStatus = string.Equals(next, "Aprobado", StringComparison.OrdinalIgnoreCase)
            || string.Equals(next, "Adjudicado", StringComparison.OrdinalIgnoreCase)
            || string.Equals(next, "Ejecutado", StringComparison.OrdinalIgnoreCase);

        if (approvalStatus)
        {
            row.ApprovedBy = user;
            row.ApprovalDate = now;
            row.DigitalSignatureHash = ComputeHash(BuildSignaturePayload(project, row));
        }

        row.TransitionHash = ComputeHash($"{row.Id}|{row.EstadoAnterior}|{row.EstadoNuevo}|{row.Fecha:O}|{row.Usuario}|{row.Nota}|{row.DigitalSignatureHash}");
        return row;
    }

    private static string BuildSignaturePayload(ProjectInfoRow project, BudgetStatusHistoryRow row)
    {
        return string.Join("|",
            project.Nombre ?? "",
            project.Cliente ?? "",
            project.Ubicacion ?? "",
            project.MonedaPresupuesto ?? "UF",
            project.ValorUfClp.ToString(System.Globalization.CultureInfo.InvariantCulture),
            row.EstadoAnterior,
            row.EstadoNuevo,
            row.Fecha.ToString("O"),
            row.Usuario);
    }

    private static string ComputeHash(string payload)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(payload ?? string.Empty));
        return Convert.ToHexString(bytes);
    }

    private static string RemoveAccents(string text)
    {
        string normalized = text.Normalize(NormalizationForm.FormD);
        var chars = normalized
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(NormalizationForm.FormC);
    }
}
