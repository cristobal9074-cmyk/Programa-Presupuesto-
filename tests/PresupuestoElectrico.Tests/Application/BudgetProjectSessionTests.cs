using System;
using System.Collections.Generic;
using System.Linq;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Application;

public sealed class BudgetProjectSessionTests
{
    [Fact]
    public void ApplySnapshot_PreservesZeroPercentages()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Proyecto cero",
                Cliente = "Test",
                GastosGeneralesPct = 0m,
                UtilidadPct = 0m,
                IvaPct = 0m,
                HerramientasPct = 0m,
                MermasPct = 0m,
                RiesgoPct = 0m,
                DescuentoPct = 0m,
                RetencionPctDefault = 0m
            }
        };

        session.ApplySnapshot(data, markDirty: false);

        Assert.Equal(0m, session.ProjectInfo.GastosGeneralesPct);
        Assert.Equal(0m, session.ProjectInfo.UtilidadPct);
        Assert.Equal(0m, session.ProjectInfo.IvaPct);
        Assert.Equal(0m, session.ProjectInfo.HerramientasPct);
        Assert.Equal(0m, session.ProjectInfo.MermasPct);
        Assert.Equal(0m, session.ProjectInfo.RiesgoPct);
        Assert.Equal(0m, session.ProjectInfo.DescuentoPct);
        Assert.Equal(0m, session.ProjectInfo.RetencionPctDefault);
    }

    [Fact]
    public void ApplySnapshot_PreservesExactPercentages()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Proyecto exacto",
                Cliente = "Test",
                GastosGeneralesPct = 7.5m,
                UtilidadPct = 12.3m,
                IvaPct = 18.5m,
                HerramientasPct = 2.1m,
                MermasPct = 3.7m,
                RiesgoPct = 1.9m,
                DescuentoPct = 5.0m,
                RetencionPctDefault = 8.5m
            }
        };

        session.ApplySnapshot(data, markDirty: false);

        Assert.Equal(7.5m, session.ProjectInfo.GastosGeneralesPct);
        Assert.Equal(12.3m, session.ProjectInfo.UtilidadPct);
        Assert.Equal(18.5m, session.ProjectInfo.IvaPct);
        Assert.Equal(2.1m, session.ProjectInfo.HerramientasPct);
        Assert.Equal(3.7m, session.ProjectInfo.MermasPct);
        Assert.Equal(1.9m, session.ProjectInfo.RiesgoPct);
        Assert.Equal(5.0m, session.ProjectInfo.DescuentoPct);
        Assert.Equal(8.5m, session.ProjectInfo.RetencionPctDefault);
    }

    [Fact]
    public void ApplySnapshot_PreservesTipoProyectoAndEstadosPago()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Proyecto completo",
                Cliente = "Test",
                TipoProyecto = "Edificio comercial",
                EstadosPago = new List<EstadoPagoRow>
                {
                    new EstadoPagoRow { Id = "E1", Glosa = "Avance 1", RetencionPct = 5m },
                    new EstadoPagoRow { Id = "E2", Glosa = "Avance 2", RetencionPct = 5m }
                },
                RetencionPctDefault = 7.5m,
                LastSQLiteSavedAt = new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Local)
            }
        };

        session.ApplySnapshot(data, markDirty: false);

        Assert.Equal("Edificio comercial", session.ProjectInfo.TipoProyecto);
        Assert.Equal(2, session.ProjectInfo.EstadosPago.Count);
        Assert.Equal("Avance 1", session.ProjectInfo.EstadosPago[0].Glosa);
        Assert.Equal(7.5m, session.ProjectInfo.RetencionPctDefault);
        Assert.Equal(new DateTime(2026, 6, 15, 10, 0, 0, DateTimeKind.Local), session.ProjectInfo.LastSQLiteSavedAt);
    }

    [Fact]
    public void CreateSnapshot_AfterSetSQLiteSavedAt_IncludesTimestampInSnapshot()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.SetSQLiteSavedAt(new DateTime(2026, 6, 18, 14, 30, 0));

        var snapshot = session.CreateSnapshot();

        Assert.Equal(new DateTime(2026, 6, 18, 14, 30, 0), snapshot.Proyecto!.LastSQLiteSavedAt);
    }

    [Fact]
    public void ApplySnapshot_CargaCompleta_TodasLasColecciones()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = BuildFullProject();
        session.ApplySnapshot(data, markDirty: false);

        Assert.Equal(2, session.Itemizado.Count);
        Assert.Equal(1, session.Materiales.Count);
        Assert.Equal(1, session.Cubicacion.Count);
        Assert.Single(session.Plantillas);
        Assert.Single(session.ConjuntosElectricos);
        Assert.Single(session.ProjectInfo.AntecedentesTecnicos);
        Assert.NotNull(session.Apus[0].CondicionesLaborales);
        Assert.Equal(15m, session.Apus[0].CondicionesLaborales.FactorAlturaPct);
        Assert.Single(session.Versiones);
        Assert.Single(session.Apus);
        Assert.Single(session.OrdenesCambio);
        Assert.Single(session.ZonasProyecto);
        Assert.Single(session.Mediciones);
        Assert.Single(session.Data.Calculadora);
        Assert.Single(session.Data.CubicacionSC);
        Assert.NotNull(session.Data.CubicacionScConfig);
        Assert.Equal("V1", session.ActiveVersionId);
        Assert.Single(session.QtyHeadersByItem);
        Assert.Equal(2, session.ProjectInfo.Variables.Count);
        Assert.Single(session.ProjectInfo.EstadosPago);
        Assert.Single(session.ProjectInfo.HistorialEstados);
        Assert.Single(session.ProjectInfo.CubicacionCellComments);
        Assert.Single(session.ProjectInfo.TechnicalValidationRules);
        Assert.Single(session.ProjectInfo.RealCosts);
        Assert.Single(session.ProjectInfo.PartidaWorkflow);
        Assert.Single(session.ProjectInfo.PartidaTimeline);
        Assert.Single(session.ProjectInfo.ProactiveAlertRules);
    }

    [Fact]
    public void ApplySnapshot_NoCrossContamination()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var projectA = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Proyecto A", Cliente = "Cliente A", TipoProyecto = "Edificio habitacional" },
            Itemizado = new List<ItemizadoRow>
            {
                new() { Id = "A1", Item = "1.1", Descripcion = "Partida A", Unidad = "ML", Cantidad = 100m }
            },
            Cubicacion = new List<CubicacionRow>
            {
                new() { Id = "C-A1", ItemId = "A1", Codigo = "MAT-A", Descripcion = "Material A", Unidad = "ML", Cantidad = 100m }
            },
            Materiales = new List<MaterialRow>
            {
                new() { Codigo = "MAT-A", Descripcion = "Material A", Unidad = "ML", MatUf = 10m }
            }
        };

        var projectB = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Proyecto B", Cliente = "Cliente B", TipoProyecto = "Oficina" },
            Itemizado = new List<ItemizadoRow>
            {
                new() { Id = "B1", Item = "2.1", Descripcion = "Partida B", Unidad = "UN", Cantidad = 5m }
            },
            Cubicacion = new List<CubicacionRow>
            {
                new() { Id = "C-B1", ItemId = "B1", Codigo = "MAT-B", Descripcion = "Material B", Unidad = "UN", Cantidad = 5m }
            },
            Materiales = new List<MaterialRow>
            {
                new() { Codigo = "MAT-B", Descripcion = "Material B", Unidad = "UN", MatUf = 50m }
            }
        };

        session.ApplySnapshot(projectA, markDirty: false);
        session.ApplySnapshot(projectB, markDirty: false);

        Assert.Equal("Proyecto B", session.ProjectInfo.Nombre);
        Assert.Equal("Cliente B", session.ProjectInfo.Cliente);
        Assert.Equal("Oficina", session.ProjectInfo.TipoProyecto);
        Assert.Single(session.Itemizado);
        Assert.Equal("Partida B", session.Itemizado[0].Descripcion);
        Assert.Single(session.Cubicacion);
        Assert.Equal("MAT-B", session.Cubicacion[0].Codigo);
        Assert.Single(session.Materiales);
        Assert.Equal("Material B", session.Materiales[0].Descripcion);

        Assert.DoesNotContain(session.Itemizado, i => i.Id == "A1");
        Assert.DoesNotContain(session.Cubicacion, c => c.ItemId == "A1");
        Assert.DoesNotContain(session.Materiales, m => m.Codigo == "MAT-A");
    }

    [Fact]
    public void CreateSnapshot_ApplySnapshot_RoundTrip_AllFieldsIdentical()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var original = BuildFullProject();
        session.ApplySnapshot(original, markDirty: false);

        var snapshot = session.CreateSnapshot();

        Assert.Equal(original.Proyecto.Nombre, snapshot.Proyecto.Nombre);
        Assert.Equal(original.Proyecto.Cliente, snapshot.Proyecto.Cliente);
        Assert.Equal(original.Proyecto.Ubicacion, snapshot.Proyecto.Ubicacion);
        Assert.Equal(original.Proyecto.UsuarioNombre, snapshot.Proyecto.UsuarioNombre);
        Assert.Equal(original.Proyecto.UsuarioRol, snapshot.Proyecto.UsuarioRol);
        Assert.Equal(original.Proyecto.TipoProyecto, snapshot.Proyecto.TipoProyecto);
        Assert.Equal(original.Proyecto.MonedaPresupuesto, snapshot.Proyecto.MonedaPresupuesto);
        Assert.Equal(original.Proyecto.EstadoPresupuesto, snapshot.Proyecto.EstadoPresupuesto);
        Assert.Equal(original.Proyecto.GastosGeneralesPct, snapshot.Proyecto.GastosGeneralesPct);
        Assert.Equal(original.Proyecto.UtilidadPct, snapshot.Proyecto.UtilidadPct);
        Assert.Equal(original.Proyecto.IvaPct, snapshot.Proyecto.IvaPct);
        Assert.Equal(original.Proyecto.HerramientasPct, snapshot.Proyecto.HerramientasPct);
        Assert.Equal(original.Proyecto.MermasPct, snapshot.Proyecto.MermasPct);
        Assert.Equal(original.Proyecto.RiesgoPct, snapshot.Proyecto.RiesgoPct);
        Assert.Equal(original.Proyecto.DescuentoPct, snapshot.Proyecto.DescuentoPct);
        Assert.Equal(original.Proyecto.IncluirIvaEnTotal, snapshot.Proyecto.IncluirIvaEnTotal);
        Assert.Equal(original.Proyecto.MetrosCuadrados, snapshot.Proyecto.MetrosCuadrados);
        Assert.Equal(original.Proyecto.ValorUfClp, snapshot.Proyecto.ValorUfClp);
        Assert.Equal(original.Proyecto.TipoCambioUsdClp, snapshot.Proyecto.TipoCambioUsdClp);
        Assert.Equal(original.Proyecto.AutoActualizarIndicadores, snapshot.Proyecto.AutoActualizarIndicadores);
        Assert.Equal(original.Proyecto.ApuCostingMode, snapshot.Proyecto.ApuCostingMode);
        Assert.Equal(original.Proyecto.RetencionPctDefault, snapshot.Proyecto.RetencionPctDefault);
        Assert.Equal(original.Proyecto.PriceExpiryWarningDays, snapshot.Proyecto.PriceExpiryWarningDays);
        Assert.Equal(original.Proyecto.PriceExpiryCriticalDays, snapshot.Proyecto.PriceExpiryCriticalDays);

        Assert.Equal(original.Itemizado.Count, snapshot.Itemizado.Count);
        Assert.Equal(original.Materiales.Count, snapshot.Materiales.Count);
        Assert.Equal(original.Cubicacion.Count, snapshot.Cubicacion.Count);
        Assert.Equal(original.Plantillas.Count, snapshot.Plantillas.Count);
        Assert.Equal(original.ConjuntosElectricos.Count, snapshot.ConjuntosElectricos.Count);
        Assert.Equal(original.Versiones.Count, snapshot.Versiones.Count);
        Assert.Equal(original.Apus.Count, snapshot.Apus.Count);
        Assert.Equal(original.OrdenesCambio.Count, snapshot.OrdenesCambio.Count);
        Assert.Equal(original.Zonas.Count, snapshot.Zonas.Count);
        Assert.Equal(original.Mediciones.Count, snapshot.Mediciones.Count);
        Assert.Equal(original.ActiveVersionId, snapshot.ActiveVersionId);
        Assert.Equal(original.CubicacionSC.Count, snapshot.CubicacionSC.Count);

        Assert.Equal(original.Proyecto.EstadosPago.Count, snapshot.Proyecto.EstadosPago.Count);
        Assert.Equal(original.Proyecto.HistorialEstados.Count, snapshot.Proyecto.HistorialEstados.Count);
        Assert.Equal(original.Proyecto.Variables.Count, snapshot.Proyecto.Variables.Count);
        Assert.Equal(original.Proyecto.CubicacionCellComments.Count, snapshot.Proyecto.CubicacionCellComments.Count);
        Assert.Equal(original.Proyecto.TechnicalValidationRules.Count, snapshot.Proyecto.TechnicalValidationRules.Count);
        Assert.Equal(original.Proyecto.RealCosts.Count, snapshot.Proyecto.RealCosts.Count);
        Assert.Equal(original.Proyecto.PartidaWorkflow.Count, snapshot.Proyecto.PartidaWorkflow.Count);
        Assert.Equal(original.Proyecto.PartidaTimeline.Count, snapshot.Proyecto.PartidaTimeline.Count);
        Assert.Equal(original.Proyecto.ProactiveAlertRules.Count, snapshot.Proyecto.ProactiveAlertRules.Count);
        Assert.Equal(original.Proyecto.AntecedentesTecnicos.Count, snapshot.Proyecto.AntecedentesTecnicos.Count);
        Assert.Equal(original.Proyecto.AntecedentesTecnicos[0].Codigo, snapshot.Proyecto.AntecedentesTecnicos[0].Codigo);
        Assert.Equal(original.Proyecto.LaborDaySettings.HorasPorJornada, snapshot.Proyecto.LaborDaySettings.HorasPorJornada);
        Assert.Equal(original.Apus[0].CondicionesLaborales.FactorAlturaPct, snapshot.Apus[0].CondicionesLaborales.FactorAlturaPct);
        Assert.Equal(original.Apus[0].CondicionesLaborales.EdificioEnOperacion, snapshot.Apus[0].CondicionesLaborales.EdificioEnOperacion);
        Assert.Equal(original.ConjuntosElectricos[0].Codigo, snapshot.ConjuntosElectricos[0].Codigo);
        Assert.Single(snapshot.ConjuntosElectricos[0].Recursos);

        Assert.Equal(original.QtyHeadersByItem.Count, snapshot.QtyHeadersByItem.Count);
        foreach (var kv in original.QtyHeadersByItem)
            Assert.Equal(kv.Value, snapshot.QtyHeadersByItem[kv.Key]);
    }

    [Fact]
    public void CreateSnapshot_ProducesDeepCopy()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Original", Cliente = "Test", TipoProyecto = "Casa" },
            Itemizado = new List<ItemizadoRow>
            {
                new() { Id = "P1", Item = "1.1", Descripcion = "Partida original", Unidad = "ML", Cantidad = 50m }
            },
            Cubicacion = new List<CubicacionRow>
            {
                new() { Id = "C1", ItemId = "P1", Codigo = "MAT001", Descripcion = "Material original", Unidad = "ML", Cantidad = 50m }
            }
        };

        session.ApplySnapshot(data, markDirty: false);
        var snapshot = session.CreateSnapshot();

        snapshot.Proyecto.Nombre = "Modificado";
        snapshot.Itemizado[0].Descripcion = "Partida modificada";
        snapshot.Cubicacion[0].Descripcion = "Material modificado";

        Assert.Equal("Original", session.ProjectInfo.Nombre);
        Assert.Equal("Partida original", session.Itemizado[0].Descripcion);
        Assert.Equal("Material original", session.Cubicacion[0].Descripcion);
    }

    [Fact]
    public void NewProject_SetsDefaults()
    {
        var session = new BudgetProjectSession();
        session.NewProject("Juan Perez", "Arquitecto");

        Assert.Equal("Proyecto sin nombre", session.ProjectInfo.Nombre);
        Assert.Equal("Cliente sin nombre", session.ProjectInfo.Cliente);
        Assert.Equal("Sin ubicación", session.ProjectInfo.Ubicacion);
        Assert.Equal("Juan Perez", session.ProjectInfo.UsuarioNombre);
        Assert.Equal("Arquitecto", session.ProjectInfo.UsuarioRol);
        Assert.Equal("UF", session.ProjectInfo.MonedaPresupuesto);
        Assert.Equal("Borrador", session.ProjectInfo.EstadoPresupuesto);
        Assert.Equal(14m, session.ProjectInfo.GastosGeneralesPct);
        Assert.Equal(18m, session.ProjectInfo.UtilidadPct);
        Assert.Equal(19m, session.ProjectInfo.IvaPct);
        Assert.Equal("Edificio habitacional", session.ProjectInfo.TipoProyecto);
        Assert.Equal(5m, session.ProjectInfo.RetencionPctDefault);
        Assert.False(session.IsDirty);
        Assert.Empty(session.Itemizado);
        Assert.Empty(session.Materiales);
        Assert.Empty(session.Cubicacion);
    }

    [Fact]
    public void ApplySnapshot_PreservesPriceExpiryDays()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Test vencimiento",
                Cliente = "Test",
                PriceExpiryWarningDays = 0,
                PriceExpiryCriticalDays = 0
            }
        };

        session.ApplySnapshot(data, markDirty: false);

        Assert.Equal(0, session.ProjectInfo.PriceExpiryWarningDays);
        Assert.Equal(0, session.ProjectInfo.PriceExpiryCriticalDays);
    }

    [Fact]
    public void ApplySnapshot_RestoresIsDirtyState()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Sucio", Cliente = "Test" }
        };

        session.ApplySnapshot(data, markDirty: true);

        Assert.True(session.IsDirty);
    }

    [Fact]
    public void MultipleSnapshots_ScopeVersionsReset()
    {
        var session = new BudgetProjectSession();
        session.NewProject("test", "Tester");
        session.MarkDirty("itemizado");

        var data = new ProjectFileData
        {
            Proyecto = new ProjectInfoRow { Nombre = "Nuevo", Cliente = "Test" }
        };

        session.ApplySnapshot(data, markDirty: false);

        Assert.False(session.IsDirty);
        Assert.Empty(session.GetDirtyScopes());
    }

    private static ProjectFileData BuildFullProject()
    {
        return new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = "Proyecto completo test",
                Cliente = "Cliente test",
                Ubicacion = "Santiago",
                UsuarioNombre = "Test User",
                UsuarioRol = "Ingeniero",
                TipoProyecto = "Edificio comercial",
                MonedaPresupuesto = "UF",
                EstadoPresupuesto = "Revisado",
                FechaCreacion = new DateTime(2026, 1, 15),
                FechaModificacion = new DateTime(2026, 6, 18),
                ValorUfClp = 38000m,
                TipoCambioUsdClp = 950m,
                FechaTipoCambio = new DateTime(2026, 6, 18),
                AutoActualizarIndicadores = true,
                GastosGeneralesPct = 12.5m,
                UtilidadPct = 15.0m,
                HerramientasPct = 1.5m,
                MermasPct = 2.0m,
                ApuCostingMode = "CubicacionManda",
                RiesgoPct = 3.0m,
                DescuentoPct = 0m,
                IvaPct = 19m,
                IncluirIvaEnTotal = true,
                MetrosCuadrados = 2500m,
                RetencionPctDefault = 5m,
                PriceExpiryWarningDays = 90,
                PriceExpiryCriticalDays = 120,
                Variables = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["factor_altura"] = 1.15m,
                    ["factor_dificultad"] = 1.05m
                },
                EstadosPago = new List<EstadoPagoRow>
                {
                    new() { Id = "EP1", Glosa = "Avance 30%" }
                },
                HistorialEstados = new List<BudgetStatusHistoryRow>
                {
                    new() { Id = "H1", EstadoAnterior = "Borrador", EstadoNuevo = "Revisado" }
                },
                CubicacionCellComments = new List<CubicacionCellCommentRow>
                {
                    new() { Id = "CC1", ItemId = "P1", Comment = "Verificar precio" }
                },
                TechnicalValidationRules = new List<TechnicalValidationRuleRow>
                {
                    new() { Id = "TV1", Nombre = "Cantidad > 0" }
                },
                RealCosts = new List<RealCostRow>
                {
                    new() { Id = "RC1", ItemId = "P1", CostoRealUf = 100m }
                },
                PartidaWorkflow = new List<PartidaWorkflowRow>
                {
                    new() { ItemId = "P1", Estado = "Completo" }
                },
                PartidaTimeline = new List<PartidaChangeTimelineRow>
                {
                    new() { Id = "PT1", ItemId = "P1", Campo = "Cantidad", ValorAnterior = "10", ValorNuevo = "20" }
                },
                ProactiveAlertRules = new List<ProactiveAlertRuleRow>
                {
                    new() { Id = "AR1", Nombre = "Alerta costo", Tipo = "CostoTotalUf", Umbral = 10m }
                },
                AntecedentesTecnicos = new List<AntecedenteTecnicoRow>
                {
                    new()
                    {
                        Id = "AT1",
                        Tipo = AntecedenteTecnicoTipo.Plano,
                        Codigo = "EL-001",
                        Revision = "A",
                        Descripcion = "Plano eléctrico general",
                        EsVigente = true,
                        IncluidoEnAlcance = true
                    }
                },
                LaborDaySettings = new LaborDaySettingsRow
                {
                    HorasPorJornada = 8m,
                    DiasPorSemana = 5m,
                    FactorProductividad = 1m,
                    ValorJornadaUf = 0.5m,
                    CuadrillaDefault = "1 maestro + 1 ayudante"
                },
                OfertaPdf = new OfferPdfSettings()
            },
            Itemizado = new List<ItemizadoRow>
            {
                new() { Id = "P1", Item = "1.1", Descripcion = "Canalización", Unidad = "ML", Cantidad = 100m },
                new() { Id = "P2", Item = "1.2", Descripcion = "Tablero", Unidad = "UN", Cantidad = 3m }
            },
            Materiales = new List<MaterialRow>
            {
                new() { Codigo = "MAT001", Descripcion = "Cable 2.5mm²", Unidad = "ML", Categoria = "Cables", MatUf = 0.35m }
            },
            Cubicacion = new List<CubicacionRow>
            {
                new() { Id = "C1", ItemId = "P1", Tipo = "MAT", Codigo = "MAT001", Descripcion = "Cable 2.5mm²", Unidad = "ML", Cantidad = 100m, MatUf = 0.35m }
            },
            Plantillas = new List<TemplateRow>
            {
                new() { Nombre = "Plantilla base" }
            },
            ConjuntosElectricos = new List<ConjuntoElectricoRow>
            {
                new()
                {
                    Id = "CE1",
                    Codigo = "PE-01",
                    Nombre = "Punto enchufe estándar",
                    TipoConjunto = ConjuntoTipo.PuntoEnchufe,
                    Recursos = new List<ConjuntoRecursoRow>
                    {
                        new() { Id = "CR1", Codigo = "MAT001", Descripcion = "Cable 2.5mm²", Unidad = "ML", Rendimiento = 3m }
                    }
                }
            },
            Versiones = new List<BudgetVersionRow>
            {
                new() { Id = "V1", Codigo = "V1", Nombre = "Preliminar" }
            },
            Apus = new List<ApuRow>
            {
                new()
                {
                    Id = "A1",
                    ItemId = "P1",
                    Descripcion = "APU Canalización",
                    CondicionesLaborales = new ApuCondicionesLaboralesRow
                    {
                        FactorAlturaPct = 15m,
                        EdificioEnOperacion = true,
                        RecargoOperacionPct = 20m,
                        NivelDificultad = ApuNivelDificultad.Alta,
                        Ubicacion = ApuUbicacionLabor.Altura
                    }
                }
            },
            OrdenesCambio = new List<ChangeOrderRow>
            {
                new() { Id = "OC1", Titulo = "Cambio tablero", DeltaVentaUf = 15m }
            },
            Zonas = new List<ZonaProyecto>
            {
                new() { Id = "Z1", Nombre = "Piso 1", Orden = 1, Activa = true }
            },
            Mediciones = new List<MeasurementLineRow>
            {
                new() { Id = "M1", ItemId = "P1", Comentario = "Medición piso 1", Unidades = 100m }
            },
            Calculadora = new List<CalcCellRow>
            {
                new() { Row = 1, Col = 1, Value = "200" }
            },
            CubicacionSC = new List<CuadroCargaSCRow>
            {
                new() { Id = "SC1", Nombre = "TDA SC", CircuitosProyectados = 40 }
            },
            CubicacionScConfig = CubicacionScConfig.Default(),
            QtyHeadersByItem = new Dictionary<string, string[]>
            {
                ["P1"] = new[] { "Piso 1", "Piso 2" }
            },
            ActiveVersionId = "V1"
        };
    }
}
