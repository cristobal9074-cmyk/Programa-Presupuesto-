using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Domain;

public sealed class ProjectSnapshotIntegrityTests
{
    [Fact]
    public void Ensure_InitializesConjuntosAntecedentesAndApuCondiciones()
    {
        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow(),
            Apus = [new ApuRow { Id = "A1" }],
            ConjuntosElectricos = [new ConjuntoElectricoRow { Id = "C1" }]
        };

        ProjectSnapshotIntegrity.Ensure(data);

        Assert.NotNull(data.Proyecto.AntecedentesTecnicos);
        Assert.NotNull(data.Proyecto.LaborDaySettings);
        Assert.NotNull(data.Apus[0].CondicionesLaborales);
        Assert.NotNull(data.Apus[0].Recursos);
        Assert.NotNull(data.ConjuntosElectricos[0].Recursos);
        Assert.NotNull(data.CubicacionSC);
        Assert.NotNull(data.CubicacionScConfig);
    }

    [Fact]
    public void FromProjectFileData_CopiesExtendedFields()
    {
        var source = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Test",
                AntecedentesTecnicos =
                [
                    new AntecedenteTecnicoRow { Id = "AT1", Codigo = "EL-01" }
                ]
            },
            ConjuntosElectricos =
            [
                new ConjuntoElectricoRow
                {
                    Id = "CE1",
                    Codigo = "PE-01",
                    Recursos = [new ConjuntoRecursoRow { Id = "R1", Codigo = "MAT001" }]
                }
            ],
            Apus =
            [
                new ApuRow
                {
                    Id = "A1",
                    CondicionesLaborales = new ApuCondicionesLaboralesRow { FactorAlturaPct = 12m }
                }
            ],
            CubicacionSC = [new CuadroCargaSCRow { Id = "SC1", Nombre = "TDA" }]
        };

        var version = BudgetVersionData.FromProjectFileData(source);

        Assert.Single(version.Proyecto.AntecedentesTecnicos);
        Assert.Equal("EL-01", version.Proyecto.AntecedentesTecnicos[0].Codigo);
        Assert.Single(version.ConjuntosElectricos);
        Assert.Equal("PE-01", version.ConjuntosElectricos[0].Codigo);
        Assert.Single(version.ConjuntosElectricos[0].Recursos);
        Assert.Equal(12m, version.Apus[0].CondicionesLaborales.FactorAlturaPct);
        Assert.Single(version.CubicacionSC);
    }
}
