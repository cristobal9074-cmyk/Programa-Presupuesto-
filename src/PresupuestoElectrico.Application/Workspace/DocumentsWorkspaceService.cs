namespace PresupuestoElectrico;

public interface IDocumentsWorkspaceService
{
    AntecedentesTecnicosSummary Summarize();
    IReadOnlyList<AntecedenteTecnicoRow> GetRows();
    IReadOnlyList<AntecedenteTecnicoRow> Filter(string? search, string? tipoFilter);
    AntecedenteTecnicoRow AddNew(string tipo);
    void Remove(AntecedenteTecnicoRow row);
    void Duplicate(AntecedenteTecnicoRow row);
    void MarkVigente(AntecedenteTecnicoRow row);
    void SetFechaCorte(DateTime? fecha);
    DateTime? GetFechaCorte();
    void SaveChanges();
    void DiscardChanges();
    int SyncPlanosToOffer();
    int AppendExclusionsToOffer(bool replace);
}

public sealed class DocumentsWorkspaceService : IDocumentsWorkspaceService
{
    private readonly BudgetProjectSession session;
    private readonly AntecedentesTecnicosService antecedentes = new();
    private List<AntecedenteTecnicoRow>? workingCopy;

    public DocumentsWorkspaceService(BudgetProjectSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
    }

    private ProjectInfoRow Project => session.ProjectInfo;

    private List<AntecedenteTecnicoRow> WorkingRows
    {
        get
        {
            workingCopy ??= (Project.AntecedentesTecnicos ?? new List<AntecedenteTecnicoRow>())
                .Select(CloneRow)
                .ToList();
            return workingCopy;
        }
    }

    public AntecedentesTecnicosSummary Summarize() => antecedentes.Summarize(Project);

    public IReadOnlyList<AntecedenteTecnicoRow> GetRows() => WorkingRows.AsReadOnly();

    public IReadOnlyList<AntecedenteTecnicoRow> Filter(string? search, string? tipoFilter)
    {
        IEnumerable<AntecedenteTecnicoRow> query = WorkingRows;
        if (!string.IsNullOrWhiteSpace(tipoFilter) && !tipoFilter.Equals("Todos", StringComparison.OrdinalIgnoreCase))
            query = query.Where(x => string.Equals(x.Tipo, tipoFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search))
        {
            string s = search.Trim();
            query = query.Where(x =>
                (x.Codigo ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)
                || (x.Descripcion ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)
                || (x.Revision ?? "").Contains(s, StringComparison.OrdinalIgnoreCase)
                || (x.Notas ?? "").Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        return query.OrderByDescending(x => x.FechaDocumento).ThenBy(x => x.Codigo).ToList();
    }

    public AntecedenteTecnicoRow AddNew(string tipo)
    {
        var row = new AntecedenteTecnicoRow
        {
            Tipo = string.IsNullOrWhiteSpace(tipo) ? AntecedenteTecnicoTipo.Plano : tipo.Trim(),
            FechaDocumento = DateTime.Today,
            EsVigente = true
        };
        WorkingRows.Add(row);
        return row;
    }

    public void Remove(AntecedenteTecnicoRow row) => WorkingRows.Remove(row);

    public void Duplicate(AntecedenteTecnicoRow row)
    {
        var copy = CloneRow(row);
        copy.Id = Guid.NewGuid().ToString("N");
        copy.RegistradoEn = AppClock.Now;
        WorkingRows.Add(copy);
    }

    public void MarkVigente(AntecedenteTecnicoRow row)
    {
        row.EsVigente = true;
        antecedentes.EnsureSingleVigenteRevision(WorkingRows, row);
    }

    public void SetFechaCorte(DateTime? fecha) => Project.FechaCorteAntecedentes = fecha;

    public DateTime? GetFechaCorte() => Project.FechaCorteAntecedentes;

    public void SaveChanges()
    {
        Project.AntecedentesTecnicos = WorkingRows.Select(CloneRow).ToList();
        session.MarkDirty("project_info");
        workingCopy = null;
    }

    public void DiscardChanges() => workingCopy = null;

    public int SyncPlanosToOffer() => antecedentes.SyncPlanosToOferta(Project);

    public int AppendExclusionsToOffer(bool replace) => antecedentes.AppendExclusionsToOferta(Project, replace);

    private static AntecedenteTecnicoRow CloneRow(AntecedenteTecnicoRow source) => new()
    {
        Id = source.Id,
        Tipo = source.Tipo,
        Codigo = source.Codigo,
        Revision = source.Revision,
        Descripcion = source.Descripcion,
        Disciplina = source.Disciplina,
        FechaDocumento = source.FechaDocumento,
        EsVigente = source.EsVigente,
        IncluidoEnAlcance = source.IncluidoEnAlcance,
        EsExclusion = source.EsExclusion,
        EsSupuesto = source.EsSupuesto,
        EsPendienteMandante = source.EsPendienteMandante,
        ResponsableRevision = source.ResponsableRevision,
        Notas = source.Notas,
        RutaArchivo = source.RutaArchivo,
        RegistradoEn = source.RegistradoEn
    };
}
