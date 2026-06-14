using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private const string CurrentOnboardingVersion = "3.119";

    private void MaybeShowCompanySetup()
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(_prefs.LetterheadCompanyName)) return;

            using var form = new CompanySetupForm();
            if (form.ShowDialog(this) != DialogResult.OK) return;

            _prefs.LetterheadCompanyName = form.CompanyName;
            _prefs.LetterheadRut         = form.Rut;
            _prefs.LetterheadAddress     = form.Address;
            _prefs.LetterheadPhone       = form.Phone;
            _prefs.LetterheadEmail       = form.Email;
            _prefs.LetterheadWebsite     = form.Website;
            _prefs.CorporateTheme.CompanyName = form.CompanyName;
            UserPreferencesStore.Save(_prefs);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Configuración de empresa", showUser: false);
        }
    }

    private void MaybeShowFirstRunWizard()
    {
        try
        {
            if (_prefs.OnboardingCompleted) return;
            if (!string.IsNullOrWhiteSpace(currentProjectPath) && File.Exists(currentProjectPath)) return;
            if (Itemizado.Count > 0 || Materiales.Count > 0 || Cubicacion.Count > 0) return;

            using var wizard = new NewProjectWizardForm();
            var result = wizard.ShowDialog(this);

            if (result == DialogResult.OK)
            {
                ApplyOnboardingProject(wizard.Result);
                _prefs.OnboardingCompleted = true;
                _prefs.OnboardingVersion = CurrentOnboardingVersion;
                UserPreferencesStore.Save(_prefs);
                Navigate("Dashboard");
                status.Text = "Proyecto inicial creado desde asistente. Continúa con Itemizado o Cubicación.";
                return;
            }

            if (wizard.Result.DoNotShowAgain)
            {
                _prefs.OnboardingCompleted = true;
                _prefs.OnboardingVersion = CurrentOnboardingVersion;
                UserPreferencesStore.Save(_prefs);
            }
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Asistente de primer uso", showUser: false);
        }
    }

    private void ApplyOnboardingProject(NewProjectWizardResult result)
    {
        if (result == null) return;

        currentProjectPath = "";
        currentSQLiteDatabasePath = "";
        currentProjectName = result.ProjectName;
        currentClientName = result.ClientName;
        currentLocation = result.Location;
        currentUserName = Environment.UserName;
        currentUserRole = "Presupuestista";
        projectCreatedAt = DateTime.Now;
        projectModifiedAt = DateTime.Now;
        projectCurrency = "UF";
        gastosGeneralesPct = 14m;
        utilidadPct = 18m;
        ivaPct = 19m;
        incluirIvaEnTotal = false;
        autoActualizarIndicadores = true;
        ProjectInfo.TipoProyecto = result.InstallationType;

        Itemizado.Clear();
        Cubicacion.Clear();
        Plantillas.Clear();
        Apus.Clear();
        qtyHeadersByItem.Clear();

        string itemId = Guid.NewGuid().ToString("N");
        Itemizado.Add(new ItemizadoRow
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

        currentItemId = itemId;
        RefreshChrome();
        MarkProjectDirty("project_info", "itemizado", "materiales");
    }

    private void SeedMinimalElectricalCatalog()
    {
        if (Materiales.Any()) return;

        Materiales.AddRange(new[]
        {
            NewBaseMaterial("PVC20", "Tubería conduit PVC 20 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("PVC25", "Tubería conduit PVC 25 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("PVC32", "Tubería conduit PVC 32 mm", "ML", "Canalización", "Conduit", "PVC", "Interior", 0m, 0m),
            NewBaseMaterial("THHN2.5", "Conductor cobre THHN 2.5 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", 0m, 0m),
            NewBaseMaterial("THHN4", "Conductor cobre THHN 4 mm²", "ML", "Conductores", "Cobre", "THHN", "Interior", 0m, 0m),
            NewBaseMaterial("CAJA-CHUQUI", "Caja chuqui metálica / PVC", "UN", "Canalización", "Cajas", "Derivación", "Interior", 0m, 0m)
        });

        InvalidateMaterialSearchIndex();
        ReloadMaterialAdvancedFilterOptions(force: true);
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
            UltimaActualizacionPrecio = DateTime.Now,
            EstadoPrecio = "Pendiente precio"
        };
    }
}
