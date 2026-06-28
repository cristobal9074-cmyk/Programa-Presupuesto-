using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using QubiCostElectrical.Wpf.Auth;
using QubiCostElectrical.Wpf.Infrastructure;
using QubiCostElectrical.Wpf.Infrastructure.Diagnostics;

namespace QubiCostElectrical.Wpf.Features.Preferences;

public sealed partial class PreferencesViewModel : ViewModelBase
{
    private readonly WpfAppHost host;
    private UserPreferences _saved;
    private UserPreferences _draft = new();
    private BitmapImage? _logoImageSource;

    public PreferencesViewModel(WpfAppHost host)
    {
        this.host = host;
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

    [ObservableProperty] private string _defaultProjectFolder = "";
    [ObservableProperty] private string _priceBankDatabasePath = "";
    [ObservableProperty] private string _companyName = "";
    [ObservableProperty] private string _rut = "";
    [ObservableProperty] private string _address = "";
    [ObservableProperty] private string _phone = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _website = "";
    [ObservableProperty] private string _professionalName = "";
    [ObservableProperty] private string _professionalRut = "";
    [ObservableProperty] private string _professionalRole = "";
    [ObservableProperty] private string _professionalRegistroSec = "";
    [ObservableProperty] private string _professionalSignatureImagePath = "";

    [ObservableProperty]
    private string _logoPath = "";

    partial void OnLogoPathChanged(string value)
    {
        HasPendingChanges = true;
        _logoImageSource = LoadImageSafe(value);
        OnPropertyChanged(nameof(LogoImageSource));
    }

    public BitmapImage? LogoImageSource => _logoImageSource;

    [ObservableProperty] private bool _hasPendingChanges;
    [ObservableProperty] private string? _validationError;
    [ObservableProperty] private string _saveStatus = "";

    [ObservableProperty]
    private bool _isDarkMode;

    partial void OnIsDarkModeChanged(bool value)
    {
        DesignSystem.ThemeManager.SetDarkMode(value);
        HasPendingChanges = true;
    }

    partial void OnDefaultProjectFolderChanged(string value) => HasPendingChanges = true;
    partial void OnPriceBankDatabasePathChanged(string value) => HasPendingChanges = true;
    partial void OnCompanyNameChanged(string value) => HasPendingChanges = true;
    partial void OnRutChanged(string value) => HasPendingChanges = true;
    partial void OnAddressChanged(string value) => HasPendingChanges = true;
    partial void OnPhoneChanged(string value) => HasPendingChanges = true;
    partial void OnEmailChanged(string value) => HasPendingChanges = true;
    partial void OnWebsiteChanged(string value) => HasPendingChanges = true;
    partial void OnProfessionalNameChanged(string value) => HasPendingChanges = true;
    partial void OnProfessionalRutChanged(string value) => HasPendingChanges = true;
    partial void OnProfessionalRoleChanged(string value) => HasPendingChanges = true;
    partial void OnProfessionalRegistroSecChanged(string value) => HasPendingChanges = true;
    partial void OnProfessionalSignatureImagePathChanged(string value) => HasPendingChanges = true;

    public UpdatesViewModel Updates { get; }

    public bool IsSettingsReadOnly => !host.Permissions.CanManageAppSettings;

    public string AppVersion => ProductVersionInfo.ProductVersionLabel;
    public string LogsFolderPath => new LogConfiguration().LogsFolderPath();
    public string RecoveryFolderPath => AutoSaveService.GetAutoSaveRecoveryDir();

    public string? ValidateLogoPath(string? path) => LetterheadApplicator.ValidateImagePath(path);
    public string? ValidateSignaturePath(string? path) => LetterheadApplicator.ValidateImagePath(path);

    public bool ApplyChanges()
    {
        if (IsSettingsReadOnly)
        {
            ValidationError = "Solo administradores pueden cambiar la configuración global de la aplicación.";
            SaveStatus = "";
            return false;
        }
        ValidationError = Validate();
        if (ValidationError != null) { SaveStatus = ""; return false; }
        CommitDraftToSaved();
        UserPreferencesStore.Save(_saved);
        HasPendingChanges = false;
        SaveStatus = "Preferencias guardadas correctamente.";
        return true;
    }

    public void TrySave()
    {
        if (IsSettingsReadOnly)
        {
            ValidationError = "Solo administradores pueden cambiar la configuración global de la aplicación.";
            return;
        }
        ValidationError = Validate();
        if (ValidationError != null) return;
        CommitDraftToSaved();
        UserPreferencesStore.Save(_saved);
        HasPendingChanges = false;
        SaveStatus = "Preferencias guardadas correctamente.";
    }

    public void Discard()
    {
        _saved = UserPreferencesStore.Load();
        _draft = Clone(_saved);
        LoadFromDraft();
        HasPendingChanges = false;
        ValidationError = null;
        SaveStatus = "";
    }

    public void Cancel() => Discard();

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

    private string? Validate()
    {
        if (!string.IsNullOrWhiteSpace(Email) && !Email.Contains('@'))
            return "El correo no tiene un formato válido.";
        if (!string.IsNullOrWhiteSpace(DefaultProjectFolder) && !Directory.Exists(DefaultProjectFolder))
            return $"La carpeta de proyectos no existe: {DefaultProjectFolder}";
        if (!string.IsNullOrWhiteSpace(PriceBankDatabasePath))
        {
            var path = PriceBankDatabasePath.Trim();
            if (!ProductPaths.IsAbsolutePriceBankPath(path))
                return "La ruta del banco de precios debe ser absoluta (ej. C:\\Datos\\banco.db o \\\\servidor\\share\\banco.db).";
            if (!ProductPaths.IsUncPath(path))
            {
                var folder = Path.GetDirectoryName(path);
                if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
                    return $"La carpeta del banco de precios no existe: {folder}";
            }
        }
        var logoError = LetterheadApplicator.ValidateImagePath(LogoPath);
        if (logoError != null) return $"Logo: {logoError}";
        var sigError = LetterheadApplicator.ValidateImagePath(ProfessionalSignatureImagePath);
        if (sigError != null) return $"Firma: {sigError}";
        return null;
    }

    private void CommitDraftToSaved()
    {
        _saved.DefaultProjectFolder            = DefaultProjectFolder;
        _saved.PriceBankDatabasePath           = PriceBankDatabasePath;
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
        _saved.DarkMode                        = IsDarkMode;
    }

    private void LoadFromDraft()
    {
        DefaultProjectFolder = _draft.DefaultProjectFolder;
        PriceBankDatabasePath = _draft.PriceBankDatabasePath;
        CompanyName = _draft.LetterheadCompanyName;
        Rut = _draft.LetterheadRut;
        Address = _draft.LetterheadAddress;
        Phone = _draft.LetterheadPhone;
        Email = _draft.LetterheadEmail;
        Website = _draft.LetterheadWebsite;
        LogoPath = _draft.LetterheadLogoPath;
        _logoImageSource = LoadImageSafe(_draft.LetterheadLogoPath);
        OnPropertyChanged(nameof(LogoImageSource));
        ProfessionalName = _draft.ProfessionalName;
        ProfessionalRut = _draft.ProfessionalRut;
        ProfessionalRole = _draft.ProfessionalRole;
        ProfessionalRegistroSec = _draft.ProfessionalRegistroSec;
        ProfessionalSignatureImagePath = _draft.ProfessionalSignatureImagePath;
        IsDarkMode = _draft.DarkMode;
        HasPendingChanges = false;
    }

    private static UserPreferences Clone(UserPreferences src) => new()
    {
        DefaultProjectFolder       = src.DefaultProjectFolder,
        PriceBankDatabasePath      = src.PriceBankDatabasePath,
        LetterheadCompanyName      = src.LetterheadCompanyName,
        LetterheadRut              = src.LetterheadRut,
        LetterheadAddress          = src.LetterheadAddress,
        LetterheadPhone            = src.LetterheadPhone,
        LetterheadEmail            = src.LetterheadEmail,
        LetterheadWebsite          = src.LetterheadWebsite,
        LetterheadLogoPath         = src.LetterheadLogoPath,
        ProfessionalName           = src.ProfessionalName,
        ProfessionalRut            = src.ProfessionalRut,
        ProfessionalRole           = src.ProfessionalRole,
        ProfessionalRegistroSec    = src.ProfessionalRegistroSec,
        ProfessionalSignatureImagePath = src.ProfessionalSignatureImagePath,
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
}
