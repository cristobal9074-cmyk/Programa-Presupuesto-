using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class OnboardingService
{
    internal const string CurrentOnboardingVersion = "0.1";

    private readonly IProjectLifecycleShell _shell;

    internal OnboardingService(IProjectLifecycleShell shell) => _shell = shell;

    internal void MaybeShowCompanySetup()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_shell.Preferences.LetterheadCompanyName)) return;

            using var form = new CompanySetupForm();
            if (form.ShowDialog(_shell.ShellForm) != DialogResult.OK) return;

            _shell.Preferences.LetterheadCompanyName = form.CompanyName;
            _shell.Preferences.LetterheadRut = form.Rut;
            _shell.Preferences.LetterheadAddress = form.Address;
            _shell.Preferences.LetterheadPhone = form.Phone;
            _shell.Preferences.LetterheadEmail = form.Email;
            _shell.Preferences.LetterheadWebsite = form.Website;
            _shell.Preferences.CorporateTheme.CompanyName = form.CompanyName;
            _shell.ShellOps.SaveUserPreferences();
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Configuración de empresa", showUser: false);
        }
    }

    internal void MaybeShowFirstRunWizard()
    {
        try
        {
            if (_shell.Preferences.OnboardingCompleted) return;
            if (!string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectPath) && File.Exists(_shell.ShellState.CurrentProjectPath)) return;
            if (_shell.ShellState.Session.Itemizado.Count > 0 || _shell.ShellState.Session.Materiales.Count > 0 || _shell.ShellState.Session.Cubicacion.Count > 0) return;

            using var wizard = new NewProjectWizardForm();
            var result = wizard.ShowDialog(_shell.ShellForm);

            if (result == DialogResult.OK)
            {
                ApplyOnboardingProject(wizard.Result);
                MarkOnboardingCompleted();
                _shell.ShellOps.SaveUserPreferences();
                _shell.ShellNavigation.Navigate(NavigationPage.Dashboard);
                _shell.ShellLayout.Status.Text = "Proyecto inicial creado desde asistente. Continúa con Itemizado o Cubicación.";
                return;
            }

            if (wizard.Result.DoNotShowAgain)
            {
                MarkOnboardingCompleted();
                _shell.ShellOps.SaveUserPreferences();
            }
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Asistente de primer uso", showUser: false);
        }
    }

    internal void ApplyOnboardingProject(NewProjectWizardResult result)
    {
        if (result == null) return;

        _shell.ShellState.CurrentProjectPath = "";
        _shell.ShellPersistence.SetCurrentSQLiteDatabasePath("");
        _shell.ShellState.CurrentProjectName = result.ProjectName;
        _shell.ShellState.CurrentClientName = result.ClientName;
        _shell.ShellState.CurrentLocation = result.Location;
        _shell.ShellState.CurrentUserName = Environment.UserName;
        _shell.ShellState.CurrentUserRole = "Presupuestista";
        _shell.ShellState.ProjectCreatedAt = AppClock.Now;
        _shell.ShellState.ProjectModifiedAt = AppClock.Now;
        _shell.ShellState.ProjectCurrency = "UF";
        _shell.ShellState.GastosGeneralesPct = 14m;
        _shell.ShellState.UtilidadPct = 18m;
        _shell.ShellState.IvaPct = 19m;
        _shell.ShellState.IncluirIvaEnTotal = false;
        _shell.ShellState.AutoActualizarIndicadores = true;
        _shell.ShellState.Session.ProjectInfo.TipoProyecto = result.InstallationType;

        var session = _shell.ShellState.Session;
        session.Itemizado.Clear();
        session.Cubicacion.Clear();
        session.Plantillas.Clear();
        session.Apus.Clear();
        session.QtyHeadersByItem.Clear();

        string itemId = Guid.NewGuid().ToString("N");
        session.Itemizado.Add(new ItemizadoRow
        {
            Id = itemId,
            Item = result.FirstItemCode,
            Descripcion = result.FirstItemDescription,
            Unidad = result.FirstItemUnit,
            Cantidad = 1m,
            EsTitulo = false
        });

        if (result.BaseCatalog.Contains("mínima", StringComparison.OrdinalIgnoreCase)
            || result.BaseCatalog.Contains("minima", StringComparison.OrdinalIgnoreCase))
            SeedMinimalElectricalCatalog();

        _shell.ShellState.CurrentItemId = itemId;
        _shell.ShellPresentation.RefreshChrome();
        _shell.ShellPersistence.MarkProjectDirty("project_info", "itemizado", "materiales");
    }

    internal void MarkOnboardingCompleted()
    {
        _shell.Preferences.OnboardingCompleted = true;
        _shell.Preferences.OnboardingVersion = CurrentOnboardingVersion;
    }

    private void SeedMinimalElectricalCatalog()
    {
        var materiales = _shell.ShellState.Session.Materiales;
        if (materiales.Any()) return;

        materiales.AddRange(new[]
        {
            NewBaseMaterial("PVC20", "Tubería conduit PVC 20 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("PVC25", "Tubería conduit PVC 25 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("PVC32", "Tubería conduit PVC 32 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("THHN2.5", "Conductor cobre THHN 2.5 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", 0m, 0m),
            NewBaseMaterial("THHN4", "Conductor cobre THHN 4 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", 0m, 0m),
            NewBaseMaterial("CAJA-CHUQUI", "Caja chuqui metálica / PVC", "UN", "Canalización", "Cajas", "Derivación", "Interior", 0m, 0m)
        });

        _shell.ShellOps.InvalidateMaterialSearchIndex();
    }

    private static MaterialRow NewBaseMaterial(
        string codigo,
        string descripcion,
        string unidad,
        string categoria,
        string subcategoria,
        string familia,
        string instalacion,
        decimal matUf,
        decimal moUf)
    {
        return new MaterialRow
        {
            Codigo = codigo,
            Descripcion = descripcion,
            Unidad = unidad,
            Categoria = categoria,
            Subcategoria = subcategoria,
            Subcategoria2 = familia,
            TipoInstalacion = instalacion,
            EspecificacionTecnica = "Base inicial editable",
            MatUf = matUf,
            MoUf = moUf,
            MonedaPrecio = "UF",
            OrigenPrecio = "Wizard inicial",
            FechaPrecio = DateTime.Today,
            UltimaActualizacionPrecio = AppClock.Now,
            EstadoPrecio = "Pendiente precio"
        };
    }
}
