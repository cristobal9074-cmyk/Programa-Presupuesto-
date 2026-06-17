using System.Linq;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class BudgetWorkflowStatusServiceTests
{
    private static ProjectInfoRow Project(string status = "Borrador")
        => new() { Nombre = "Test", EstadoPresupuesto = status };

    [Theory]
    [InlineData("Borrador", "En revisión", true)]
    [InlineData("Borrador", "Anulado", true)]
    [InlineData("Borrador", "Aprobado", false)]
    [InlineData("Borrador", "Borrador", true)]
    [InlineData("Ejecutado", "Anulado", true)]
    [InlineData("Ejecutado", "Borrador", false)]
    [InlineData("Anulado", "Borrador", true)]
    [InlineData("Anulado", "Aprobado", false)]
    public void IsAllowedTransition_Various(string current, string next, bool expected)
    {
        Assert.Equal(expected, BudgetWorkflowStatusService.IsAllowedTransition(current, next));
    }

    [Fact]
    public void TryApplyTransition_ValidTransition_Succeeds()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "En revisión", "Usuario", "Revisar", true, true);

        Assert.True(result.Ok);
        Assert.Equal("En revisión", project.EstadoPresupuesto);
        Assert.NotNull(result.HistoryRow);
    }

    [Fact]
    public void TryApplyTransition_InvalidTransition_Fails()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "Aprobado", "Usuario", "", true, true);

        Assert.False(result.Ok);
        Assert.Equal("Borrador", project.EstadoPresupuesto);
    }

    [Fact]
    public void TryApplyTransition_EnforceOff_AllowsAny()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "Ejecutado", "User", "", true, false);

        Assert.True(result.Ok);
        Assert.Equal("Ejecutado", project.EstadoPresupuesto);
    }

    [Fact]
    public void TryApplyTransition_SameStatus_NoChange()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "Borrador", "User", "", true, true);

        Assert.True(result.Ok);
        Assert.Equal("Borrador", project.EstadoPresupuesto);
        Assert.Contains("sin cambios", result.Message);
    }

    [Fact]
    public void TryApplyTransition_NoHistory_RowIsNull()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "En revisión", "User", "", false, true);

        Assert.True(result.Ok);
        Assert.Null(result.HistoryRow);
        Assert.Empty(project.HistorialEstados);
    }

    [Fact]
    public void TryApplyTransition_WithHistory_AddsRow()
    {
        var project = Project("Borrador");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "En revisión", "TestUser", "Nota de prueba", true, true);

        Assert.NotNull(result.HistoryRow);
        Assert.Equal("Borrador", result.HistoryRow.EstadoAnterior);
        Assert.Equal("En revisión", result.HistoryRow.EstadoNuevo);
        Assert.Equal("TestUser", result.HistoryRow.Usuario);
        Assert.Equal("Nota de prueba", result.HistoryRow.Nota);
    }

    [Fact]
    public void TryApplyTransition_ToApproved_AddsSignatureHash()
    {
        var project = Project("En revisión");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "Aprobado", "Jefe", "Aprobado", true, true);

        Assert.NotNull(result.HistoryRow);
        Assert.NotNull(result.HistoryRow.DigitalSignatureHash);
        Assert.NotEmpty(result.HistoryRow.DigitalSignatureHash);
        Assert.NotNull(result.HistoryRow.TransitionHash);
        Assert.NotEmpty(result.HistoryRow.TransitionHash);
    }

    [Fact]
    public void TryApplyTransition_Adjudicated_AddsSignature()
    {
        var project = Project("Aprobado");
        var result = BudgetWorkflowStatusService.TryApplyTransition(project, "Adjudicado", "User", "", true, true);

        Assert.NotNull(result.HistoryRow?.DigitalSignatureHash);
    }

    [Fact]
    public void TryApplyTransition_NullProject_Throws()
    {
        Assert.Throws<System.ArgumentNullException>(() =>
            BudgetWorkflowStatusService.TryApplyTransition(null!, "En revisión", "User", "", true, true));
    }

    [Theory]
    [InlineData("borrador", "Borrador")]
    [InlineData("BORRADOR", "Borrador")]
    [InlineData("en revisión", "En revisión")]
    [InlineData("ENVIADO", "Enviado")]
    [InlineData("aprobado", "Aprobado")]
    [InlineData("rechazado", "Rechazado")]
    [InlineData("adjudicado", "Adjudicado")]
    [InlineData("ejecutado", "Ejecutado")]
    [InlineData("perdido", "Perdido")]
    [InlineData("anulado", "Anulado")]
    [InlineData("draft", "Borrador")]
    [InlineData("", "Borrador")]
    [InlineData(null, "Borrador")]
    [InlineData("anul", "Anulado")]
    [InlineData("perd", "Perdido")]
    [InlineData("ejec", "Ejecutado")]
    [InlineData("adjudi", "Adjudicado")]
    [InlineData("rechaz", "Rechazado")]
    [InlineData("aprob", "Aprobado")]
    [InlineData("envi", "Enviado")]
    [InlineData("revis", "En revisión")]
    [InlineData("borr", "Borrador")]
    public void Normalize_VariousInputs(string? input, string expected)
    {
        Assert.Equal(expected, BudgetWorkflowStatusService.Normalize(input));
    }

    [Fact]
    public void Statuses_ReturnsAllNine()
    {
        Assert.Equal(9, BudgetWorkflowStatusService.Statuses.Count);
    }

    [Fact]
    public void FullWorkflow_AllowsCorrectTransitions()
    {
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("Borrador", "En revisión"));
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("En revisión", "Enviado"));
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("Enviado", "Aprobado"));
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("Aprobado", "Adjudicado"));
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("Adjudicado", "Ejecutado"));
        Assert.True(BudgetWorkflowStatusService.IsAllowedTransition("Ejecutado", "Anulado"));

        Assert.False(BudgetWorkflowStatusService.IsAllowedTransition("Borrador", "Ejecutado"));
        Assert.False(BudgetWorkflowStatusService.IsAllowedTransition("En revisión", "Perdido"));
        Assert.False(BudgetWorkflowStatusService.IsAllowedTransition("Anulado", "Ejecutado"));
    }
}
