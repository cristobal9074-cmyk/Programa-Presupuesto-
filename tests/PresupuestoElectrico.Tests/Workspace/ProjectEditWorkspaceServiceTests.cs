using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Workspace;

public sealed class ProjectEditWorkspaceServiceTests
{
    [Fact]
    public void Validate_RejectsEmptyNombre()
    {
        var session = new BudgetProjectSession();
        session.NewProject("tester");
        var service = new ProjectEditWorkspaceService(session);
        var snapshot = service.Load();
        snapshot.Nombre = "   ";

        var errors = service.Validate(snapshot);

        Assert.Contains(errors, e => e.Contains("Nombre del proyecto", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Apply_MarksSessionDirtyAndPersistsFields()
    {
        var session = new BudgetProjectSession();
        session.NewProject("tester");
        var service = new ProjectEditWorkspaceService(session);
        var snapshot = service.Load();
        snapshot.Nombre = "Torre Central";
        snapshot.Cliente = "Inmobiliaria Norte";
        snapshot.ScopeText = "Alcance de prueba";
        snapshot.ValidityDays = 45;

        service.Apply(snapshot);

        Assert.True(session.IsDirty);
        Assert.Equal("Torre Central", session.ProjectInfo.Nombre);
        Assert.Equal("Inmobiliaria Norte", session.ProjectInfo.Cliente);
        Assert.Equal("Alcance de prueba", session.ProjectInfo.OfertaPdf.ScopeText);
        Assert.Equal(45, session.ProjectInfo.OfertaPdf.ValidityDays);
    }

    [Fact]
    public void Discard_ClearsWorkingCopy()
    {
        var session = new BudgetProjectSession();
        session.NewProject("tester");
        var service = new ProjectEditWorkspaceService(session);
        _ = service.Load();
        service.Discard();
        Assert.False(service.HasWorkingCopy);
    }
}
