namespace QubiCostElectrical;

public sealed class ProjectEditSnapshot
{
    public string Nombre { get; set; } = "";
    public string Cliente { get; set; } = "";
    public string Ubicacion { get; set; } = "";
    public string TipoProyecto { get; set; } = "";
    public string UsuarioNombre { get; set; } = "";
    public string UsuarioRol { get; set; } = "";
    public string MonedaPresupuesto { get; set; } = "CLP";
    public string EstadoPresupuesto { get; set; } = "Borrador";
    public decimal ValorUfClp { get; set; }
    public decimal TipoCambioUsdClp { get; set; }
    public decimal GastosGeneralesPct { get; set; }
    public decimal UtilidadPct { get; set; }
    public decimal IvaPct { get; set; }
    public decimal MetrosCuadrados { get; set; }
    public string ScopeText { get; set; } = "";
    public string ExclusionsText { get; set; } = "";
    public int ValidityDays { get; set; } = 30;

    public ProjectEditSnapshot Clone() => new()
    {
        Nombre = Nombre,
        Cliente = Cliente,
        Ubicacion = Ubicacion,
        TipoProyecto = TipoProyecto,
        UsuarioNombre = UsuarioNombre,
        UsuarioRol = UsuarioRol,
        MonedaPresupuesto = MonedaPresupuesto,
        EstadoPresupuesto = EstadoPresupuesto,
        ValorUfClp = ValorUfClp,
        TipoCambioUsdClp = TipoCambioUsdClp,
        GastosGeneralesPct = GastosGeneralesPct,
        UtilidadPct = UtilidadPct,
        IvaPct = IvaPct,
        MetrosCuadrados = MetrosCuadrados,
        ScopeText = ScopeText,
        ExclusionsText = ExclusionsText,
        ValidityDays = ValidityDays
    };

    public bool ContentEquals(ProjectEditSnapshot other) =>
        other != null
        && Nombre == other.Nombre && Cliente == other.Cliente && Ubicacion == other.Ubicacion
        && TipoProyecto == other.TipoProyecto && UsuarioNombre == other.UsuarioNombre && UsuarioRol == other.UsuarioRol
        && MonedaPresupuesto == other.MonedaPresupuesto && EstadoPresupuesto == other.EstadoPresupuesto
        && ValorUfClp == other.ValorUfClp && TipoCambioUsdClp == other.TipoCambioUsdClp
        && GastosGeneralesPct == other.GastosGeneralesPct && UtilidadPct == other.UtilidadPct
        && IvaPct == other.IvaPct
        && MetrosCuadrados == other.MetrosCuadrados && ScopeText == other.ScopeText
        && ExclusionsText == other.ExclusionsText && ValidityDays == other.ValidityDays;
}

public interface IProjectEditWorkspaceService
{
    ProjectEditSnapshot Load();
    IReadOnlyList<string> Validate(ProjectEditSnapshot snapshot);
    void Apply(ProjectEditSnapshot snapshot);
    void Discard();
    bool HasWorkingCopy { get; }
}

public sealed class ProjectEditWorkspaceService : IProjectEditWorkspaceService
{
    private readonly BudgetProjectSession session;
    private ProjectEditSnapshot? workingCopy;

    public ProjectEditWorkspaceService(BudgetProjectSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public bool HasWorkingCopy => workingCopy != null;

    public ProjectEditSnapshot Load()
    {
        workingCopy ??= FromProject(session.ProjectInfo);
        return workingCopy.Clone();
    }

    public IReadOnlyList<string> Validate(ProjectEditSnapshot snapshot)
    {
        var errors = new List<string>();
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.Nombre, "Nombre del proyecto", "Proyecto sin nombre", 120, required: true, mustBeFileNameSafe: true));
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.Cliente, "Cliente", "Cliente sin nombre", 120, required: true, mustBeFileNameSafe: false));
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.Ubicacion, "Ubicación", "Sin ubicación", 200, required: false, mustBeFileNameSafe: false));
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.TipoProyecto, "Tipo de proyecto", "Edificio habitacional", 80, required: false, mustBeFileNameSafe: false));
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.UsuarioNombre, "Responsable", Environment.UserName, 80, required: false, mustBeFileNameSafe: false));
        ValidateField(errors, ProjectTextValidator.ValidateText(snapshot.UsuarioRol, "Rol", "Usuario", 40, required: false, mustBeFileNameSafe: false));

        if (snapshot.ValorUfClp < 0)
            errors.Add("Valor UF (CLP): no puede ser negativo.");
        if (snapshot.TipoCambioUsdClp < 0)
            errors.Add("Tipo de cambio USD: no puede ser negativo.");
        if (snapshot.GastosGeneralesPct < 0 || snapshot.GastosGeneralesPct > 100)
            errors.Add("Gastos generales %: debe estar entre 0 y 100.");
        if (snapshot.UtilidadPct < 0 || snapshot.UtilidadPct > 100)
            errors.Add("Utilidad %: debe estar entre 0 y 100.");
        if (snapshot.IvaPct < 0 || snapshot.IvaPct > 100)
            errors.Add("IVA %: debe estar entre 0 y 100.");
        if (snapshot.MetrosCuadrados < 0)
            errors.Add("Metros cuadrados: no puede ser negativo.");
        if (snapshot.ValidityDays < 1 || snapshot.ValidityDays > 365)
            errors.Add("Validez de oferta (días): debe estar entre 1 y 365.");

        return errors;
    }

    public void Apply(ProjectEditSnapshot snapshot)
    {
        session.EnsureWritable("aplicar cambios al proyecto");
        var errors = Validate(snapshot);
        if (errors.Count > 0)
            throw new InvalidOperationException(string.Join(Environment.NewLine, errors));

        var project = session.ProjectInfo;
        project.Nombre = ProjectTextValidator.NormalizeText(snapshot.Nombre, "Proyecto sin nombre", 120);
        project.Cliente = ProjectTextValidator.NormalizeText(snapshot.Cliente, "Cliente sin nombre", 120);
        project.Ubicacion = ProjectTextValidator.NormalizeText(snapshot.Ubicacion, "Sin ubicación", 200);
        project.TipoProyecto = ProjectTextValidator.NormalizeText(snapshot.TipoProyecto, "Edificio habitacional", 80);
        project.UsuarioNombre = ProjectTextValidator.NormalizeText(snapshot.UsuarioNombre, Environment.UserName, 80);
        project.UsuarioRol = ProjectTextValidator.NormalizeText(snapshot.UsuarioRol, "Usuario", 40);
        project.MonedaPresupuesto = string.IsNullOrWhiteSpace(snapshot.MonedaPresupuesto) ? "CLP" : snapshot.MonedaPresupuesto.Trim().ToUpperInvariant();
        project.EstadoPresupuesto = string.IsNullOrWhiteSpace(snapshot.EstadoPresupuesto) ? "Borrador" : snapshot.EstadoPresupuesto.Trim();
        project.ValorUfClp = snapshot.ValorUfClp;
        project.TipoCambioUsdClp = snapshot.TipoCambioUsdClp;
        project.GastosGeneralesPct = snapshot.GastosGeneralesPct;
        project.UtilidadPct = snapshot.UtilidadPct;
        project.IvaPct = snapshot.IvaPct;
        project.MetrosCuadrados = snapshot.MetrosCuadrados;
        project.FechaModificacion = AppClock.Now;
        project.OfertaPdf ??= new OfferPdfSettings();
        project.OfertaPdf.ScopeText = snapshot.ScopeText ?? "";
        project.OfertaPdf.ExclusionsText = snapshot.ExclusionsText ?? "";
        project.OfertaPdf.ValidityDays = snapshot.ValidityDays;
        workingCopy = snapshot.Clone();
        session.MarkDirty("project_info");
    }

    public void Discard() => workingCopy = null;

    private static void ValidateField(List<string> errors, ProjectTextValidationResult result)
    {
        if (result.IsValid)
            return;
        errors.AddRange(result.Errors);
    }

    private static ProjectEditSnapshot FromProject(ProjectInfoRow project)
    {
        project.OfertaPdf ??= new OfferPdfSettings();
        return new ProjectEditSnapshot
        {
            Nombre = project.Nombre,
            Cliente = project.Cliente,
            Ubicacion = project.Ubicacion,
            TipoProyecto = project.TipoProyecto,
            UsuarioNombre = project.UsuarioNombre,
            UsuarioRol = project.UsuarioRol,
            MonedaPresupuesto = project.MonedaPresupuesto,
            EstadoPresupuesto = project.EstadoPresupuesto,
            ValorUfClp = project.ValorUfClp,
            TipoCambioUsdClp = project.TipoCambioUsdClp,
            GastosGeneralesPct = project.GastosGeneralesPct,
            UtilidadPct = project.UtilidadPct,
            IvaPct = project.IvaPct,
            MetrosCuadrados = project.MetrosCuadrados,
            ScopeText = project.OfertaPdf.ScopeText,
            ExclusionsText = project.OfertaPdf.ExclusionsText,
            ValidityDays = project.OfertaPdf.ValidityDays
        };
    }
}
