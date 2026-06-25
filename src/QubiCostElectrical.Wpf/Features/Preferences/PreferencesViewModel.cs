using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Media.Imaging;
using PresupuestoElectrico;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

namespace QubiCostElectrical.Wpf.Features.Preferences;

public sealed class PreferencesViewModel : INotifyPropertyChanged, IDisposable
{
    // _saved = el objeto que se cargó/guardó desde disco; _draft = copia editable en memoria.
    private UserPreferences _saved;
    private UserPreferences _draft = new();

    // ── General ───────────────────────────────────────────────────────────
    private string _defaultProjectFolder = "";

    // ── Membrete (Bloque 3) ───────────────────────────────────────────────
    private string _companyName = "";
    private string _rut = "";
    private string _address = "";
    private string _phone = "";
    private string _email = "";
    private string _website = "";
    private string _logoPath = "";

    // ── Firmante (Bloque 3) ───────────────────────────────────────────────
    private string _professionalName = "";
    private string _professionalRut = "";
    private string _professionalRole = "";
    private string _professionalRegistroSec = "";
    private string _professionalSignatureImagePath = "";

    // ── Estado ────────────────────────────────────────────────────────────
    private bool _hasPendingChanges;
    private string? _validationError;
    private string _saveStatus = "";

    public PreferencesViewModel(WpfAppHost host)
    {
        _saved = UserPreferencesStore.Load();
        _draft = Clone(_saved);
        LoadFromDraft();
        Updates = new UpdatesViewModel(
            service: new VelopackUpdateService(ProductVersionInfo.GitHubReleasesUrl),
            confirmInstallFn: () => WpfDialogService.Confirm(
                "Instalar y reiniciar",
                "La aplicación se cerrará y reiniciará para instalar la actualización.\n¿Continuar?"),
            hasUnsavedProjectFn: () =>
            {
                try { return host.Session?.IsDirty == true; }
                catch { return false; }
            });
    }

    // ── General ───────────────────────────────────────────────────────────

    public string DefaultProjectFolder
    {
        get => _defaultProjectFolder;
        set { if (Set(ref _defaultProjectFolder, value)) SetDirty(); }
    }

    // ── Membrete (Bloque 3, campos presentes para persistencia) ────────────

    public string CompanyName      { get => _companyName;      set { if (Set(ref _companyName, value)) SetDirty(); } }
    public string Rut              { get => _rut;              set { if (Set(ref _rut, value)) SetDirty(); } }
    public string Address          { get => _address;          set { if (Set(ref _address, value)) SetDirty(); } }
    public string Phone            { get => _phone;            set { if (Set(ref _phone, value)) SetDirty(); } }
    public string Email            { get => _email;            set { if (Set(ref _email, value)) SetDirty(); } }
    public string Website          { get => _website;          set { if (Set(ref _website, value)) SetDirty(); } }
    public string LogoPath
    {
        get => _logoPath;
        set
        {
            if (!Set(ref _logoPath, value)) return;
            SetDirty();
            Set(ref _logoImageSource, LoadImageSafe(value), nameof(LogoImageSource));
        }
    }

    public BitmapImage? LogoImageSource => _logoImageSource;
    private BitmapImage? _logoImageSource;

    public string ProfessionalName               { get => _professionalName;               set { if (Set(ref _professionalName, value)) SetDirty(); } }
    public string ProfessionalRut                { get => _professionalRut;                set { if (Set(ref _professionalRut, value)) SetDirty(); } }
    public string ProfessionalRole               { get => _professionalRole;               set { if (Set(ref _professionalRole, value)) SetDirty(); } }
    public string ProfessionalRegistroSec        { get => _professionalRegistroSec;        set { if (Set(ref _professionalRegistroSec, value)) SetDirty(); } }
    public string ProfessionalSignatureImagePath { get => _professionalSignatureImagePath; set { if (Set(ref _professionalSignatureImagePath, value)) SetDirty(); } }

    // ── Validación de imagen ─────────────────────────────────────────────

    public string? ValidateLogoPath(string? path) => LetterheadApplicator.ValidateImagePath(path);
    public string? ValidateSignaturePath(string? path) => LetterheadApplicator.ValidateImagePath(path);

    // ── Estado ────────────────────────────────────────────────────────────

    public bool HasPendingChanges  { get => _hasPendingChanges; private set => Set(ref _hasPendingChanges, value); }
    public string? ValidationError { get => _validationError;   private set => Set(ref _validationError, value); }
    public string SaveStatus       { get => _saveStatus;        private set => Set(ref _saveStatus, value); }

    // ── Actualizaciones ──────────────────────────────────────────────────

    public UpdatesViewModel Updates { get; }

    // ── Diagnóstico (read-only) ───────────────────────────────────────────

    public string AppVersion => ProductVersionInfo.ProductVersionLabel;

    public string LogsFolderPath => new LogConfiguration().LogsFolderPath();

    public string RecoveryFolderPath => AutoSaveService.GetAutoSaveRecoveryDir();

    // ── Acciones ─────────────────────────────────────────────────────────

    /// <summary>Aplica el borrador: valida y persiste. La pantalla permanece abierta.</summary>
    public bool ApplyChanges()
    {
        ValidationError = Validate();
        if (ValidationError != null) { SaveStatus = ""; return false; }
        CommitDraftToSaved();
        UserPreferencesStore.Save(_saved);
        HasPendingChanges = false;
        SaveStatus = "Preferencias guardadas correctamente.";
        return true;
    }

    /// <summary>Alias de ApplyChanges para compatibilidad con tests existentes.</summary>
    public void TrySave()
    {
        ValidationError = Validate();
        if (ValidationError != null) return;
        CommitDraftToSaved();
        UserPreferencesStore.Save(_saved);
        HasPendingChanges = false;
        SaveStatus = "Preferencias guardadas correctamente.";
    }

    /// <summary>Descarta el borrador y recarga desde disco.</summary>
    public void Discard()
    {
        _saved = UserPreferencesStore.Load();
        _draft = Clone(_saved);
        LoadFromDraft();
        HasPendingChanges = false;
        ValidationError = null;
        SaveStatus = "";
    }

    /// <summary>Descarta el borrador. Alias de Discard para la UI.</summary>
    public void Cancel() => Discard();

    /// <summary>
    /// Restablece el borrador a valores predeterminados.
    /// Requiere confirmación mediante <paramref name="confirmFn"/>.
    /// No guarda en disco hasta que el usuario llame a ApplyChanges o TrySave.
    /// </summary>
    public bool RestoreDefaults(Func<bool> confirmFn)
    {
        if (!confirmFn()) return false;
        _draft = new UserPreferences();
        LoadFromDraft();
        HasPendingChanges = true;
        ValidationError = null;
        SaveStatus = "";
        return true;
    }

    public void OpenLogsFolder(IFileOpenService opener)
    {
        var path = EnsureWritableFolder(LogsFolderPath, "Logs");
        opener.OpenFolder(path);
    }

    public void OpenRecoveryFolder(IFileOpenService opener)
    {
        var path = EnsureWritableFolder(RecoveryFolderPath, "Autosave");
        opener.OpenFolder(path);
    }

    // ── Validación ────────────────────────────────────────────────────────

    private string? Validate()
    {
        if (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@'))
            return "El correo no tiene un formato válido.";
        if (!string.IsNullOrWhiteSpace(DefaultProjectFolder) && !Directory.Exists(DefaultProjectFolder))
            return $"La carpeta de proyectos no existe: {DefaultProjectFolder}";
        var logoError = LetterheadApplicator.ValidateImagePath(LogoPath);
        if (logoError != null) return $"Logo: {logoError}";
        var sigError = LetterheadApplicator.ValidateImagePath(ProfessionalSignatureImagePath);
        if (sigError != null) return $"Firma: {sigError}";
        return null;
    }

    // ── Helpers internos ──────────────────────────────────────────────────

    private void CommitDraftToSaved()
    {
        _saved.DefaultProjectFolder            = DefaultProjectFolder;
        _saved.LetterheadCompanyName           = CompanyName;
        _saved.LetterheadRut                   = Rut;
        _saved.LetterheadAddress               = Address;
        _saved.LetterheadPhone                 = Phone;
        _saved.LetterheadEmail                 = Email;
        _saved.LetterheadWebsite               = Website;
        _saved.LetterheadLogoPath              = LogoPath;
        _saved.ProfessionalName                = ProfessionalName;
        _saved.ProfessionalRut                 = ProfessionalRut;
        _saved.ProfessionalRole                = ProfessionalRole;
        _saved.ProfessionalRegistroSec         = ProfessionalRegistroSec;
        _saved.ProfessionalSignatureImagePath  = ProfessionalSignatureImagePath;
    }

    private void LoadFromDraft()
    {
        _defaultProjectFolder             = _draft.DefaultProjectFolder;
        _companyName                      = _draft.LetterheadCompanyName;
        _rut                              = _draft.LetterheadRut;
        _address                          = _draft.LetterheadAddress;
        _phone                            = _draft.LetterheadPhone;
        _email                            = _draft.LetterheadEmail;
        _website                          = _draft.LetterheadWebsite;
        _logoPath                         = _draft.LetterheadLogoPath;
        _logoImageSource                  = LoadImageSafe(_draft.LetterheadLogoPath);
        _professionalName                 = _draft.ProfessionalName;
        _professionalRut                  = _draft.ProfessionalRut;
        _professionalRole                 = _draft.ProfessionalRole;
        _professionalRegistroSec          = _draft.ProfessionalRegistroSec;
        _professionalSignatureImagePath   = _draft.ProfessionalSignatureImagePath;
        OnPropertyChanged("");
    }

    private static UserPreferences Clone(UserPreferences src) => new()
    {
        DefaultProjectFolder       = src.DefaultProjectFolder,
        LetterheadCompanyName      = src.LetterheadCompanyName,
        LetterheadRut              = src.LetterheadRut,
        LetterheadAddress          = src.LetterheadAddress,
        LetterheadPhone            = src.LetterheadPhone,
        LetterheadEmail            = src.LetterheadEmail,
        LetterheadWebsite          = src.LetterheadWebsite,
        LetterheadLogoPath         = src.LetterheadLogoPath,
        ProfessionalName                = src.ProfessionalName,
        ProfessionalRut                 = src.ProfessionalRut,
        ProfessionalRole                = src.ProfessionalRole,
        ProfessionalRegistroSec         = src.ProfessionalRegistroSec,
        ProfessionalSignatureImagePath  = src.ProfessionalSignatureImagePath,
        MaterialsPageSize          = src.MaterialsPageSize,
        FontSize                   = src.FontSize,
        ThemeName                  = src.ThemeName,
        DarkMode                   = src.DarkMode,
        LastPage                   = src.LastPage,
        ExperimentalFeaturesEnabled = src.ExperimentalFeaturesEnabled,
        RecentFiles                = new List<string>(src.RecentFiles),
        PriceFeedUrls              = new List<string>(src.PriceFeedUrls),
    };

    private static string EnsureWritableFolder(string preferredPath, string leafFolderName)
    {
        try
        {
            if (!Directory.Exists(preferredPath))
                Directory.CreateDirectory(preferredPath);

            return preferredPath;
        }
        catch (UnauthorizedAccessException ex)
        {
            return CreateTempFallbackFolder(leafFolderName, ex);
        }
        catch (IOException ex)
        {
            return CreateTempFallbackFolder(leafFolderName, ex);
        }
    }

    private static string CreateTempFallbackFolder(string leafFolderName, Exception ex)
    {
        var fallback = Path.Combine(Path.GetTempPath(), "QubiCostElectrical", leafFolderName);
        Directory.CreateDirectory(fallback);
        AppLog.Warning("Preferences", $"No se pudo usar la carpeta principal de preferencias; se usará '{fallback}'.", ex);
        return fallback;
    }

    private void SetDirty() => HasPendingChanges = true;

    internal static BitmapImage? LoadImageSafe(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        try
        {
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length == 0) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.StreamSource = new MemoryStream(bytes);
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 200;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch { return null; }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    private void OnPropertyChanged(string? name) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose() { }
}
