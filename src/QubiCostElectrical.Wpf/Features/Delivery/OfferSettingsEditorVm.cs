using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using PresupuestoElectrico;

namespace QubiCostElectrical.Wpf.Features.Delivery;

public sealed class OfferSettingsEditorVm : INotifyPropertyChanged
{
    private readonly BudgetProjectSession session;
    private string companyName = "";
    private string companyRut = "";
    private string companyAddress = "";
    private string companyPhone = "";
    private string companyEmail = "";
    private string companyWebsite = "";
    private string logoPath = "";
    private string offerNumber = "";
    private string revisionTag = "Rev 0";
    private string offerTitle = "PRESUPUESTO INSTALACIONES ELECTRICAS";
    private DateTime offerDate = DateTime.Today;
    private string recipientName = "Sr.";
    private string recipientCompany = "";
    private string reference = "Presupuesto Instalaciones Electricas";
    private string projectDuration = "18 meses";
    private int validityDays = 30;
    private bool includeIvaNote = true;
    private string scopeText = "...";
    private string exclusionsText = "...";
    private string commercialConditionsText = "...";
    private string observationsText = "...";
    private bool includePresentationLetter = true;
    private string presentationLetterTitle = "CARTA DE PRESENTACION";
    private string presentationLetterText = "...";
    private string signatureName = "";
    private string signatureRut = "";
    private string signatureRole = "";
    private string signatureRegistroSec = "";
    private string signaturePhone = "";
    private string signatureEmail = "";
    private string signatureImagePath = "";

    public OfferSettingsEditorVm(BudgetProjectSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CompanyName { get => companyName; set => SetField(ref companyName, value); }
    public string CompanyRut { get => companyRut; set => SetField(ref companyRut, value); }
    public string CompanyAddress { get => companyAddress; set => SetField(ref companyAddress, value); }
    public string CompanyPhone { get => companyPhone; set => SetField(ref companyPhone, value); }
    public string CompanyEmail { get => companyEmail; set => SetField(ref companyEmail, value); }
    public string CompanyWebsite { get => companyWebsite; set => SetField(ref companyWebsite, value); }
    public string LogoPath { get => logoPath; set => SetField(ref logoPath, value); }
    public string OfferNumber { get => offerNumber; set => SetField(ref offerNumber, value); }
    public string RevisionTag { get => revisionTag; set => SetField(ref revisionTag, value); }
    public string OfferTitle { get => offerTitle; set => SetField(ref offerTitle, value); }
    public DateTime OfferDate { get => offerDate; set => SetField(ref offerDate, value); }
    public string RecipientName { get => recipientName; set => SetField(ref recipientName, value); }
    public string RecipientCompany { get => recipientCompany; set => SetField(ref recipientCompany, value); }
    public string Reference { get => reference; set => SetField(ref reference, value); }
    public string ProjectDuration { get => projectDuration; set => SetField(ref projectDuration, value); }
    public int ValidityDays { get => validityDays; set => SetField(ref validityDays, value); }
    public bool IncludeIvaNote { get => includeIvaNote; set => SetField(ref includeIvaNote, value); }
    public string ScopeText { get => scopeText; set => SetField(ref scopeText, value); }
    public string ExclusionsText { get => exclusionsText; set => SetField(ref exclusionsText, value); }
    public string CommercialConditionsText { get => commercialConditionsText; set => SetField(ref commercialConditionsText, value); }
    public string ObservationsText { get => observationsText; set => SetField(ref observationsText, value); }
    public bool IncludePresentationLetter { get => includePresentationLetter; set => SetField(ref includePresentationLetter, value); }
    public string PresentationLetterTitle { get => presentationLetterTitle; set => SetField(ref presentationLetterTitle, value); }
    public string PresentationLetterText { get => presentationLetterText; set => SetField(ref presentationLetterText, value); }
    public string SignatureName { get => signatureName; set => SetField(ref signatureName, value); }
    public string SignatureRut { get => signatureRut; set => SetField(ref signatureRut, value); }
    public string SignatureRole { get => signatureRole; set => SetField(ref signatureRole, value); }
    public string SignatureRegistroSec { get => signatureRegistroSec; set => SetField(ref signatureRegistroSec, value); }
    public string SignaturePhone { get => signaturePhone; set => SetField(ref signaturePhone, value); }
    public string SignatureEmail { get => signatureEmail; set => SetField(ref signatureEmail, value); }
    public string SignatureImagePath { get => signatureImagePath; set => SetField(ref signatureImagePath, value); }

    public void LoadFromSession()
    {
        var settings = session.OfferPdfSettings;
        CompanyName = settings.CompanyName;
        CompanyRut = settings.CompanyRut;
        CompanyAddress = settings.CompanyAddress;
        CompanyPhone = settings.CompanyPhone;
        CompanyEmail = settings.CompanyEmail;
        CompanyWebsite = settings.CompanyWebsite;
        LogoPath = settings.LogoPath;
        OfferNumber = settings.OfferNumber;
        RevisionTag = settings.RevisionTag;
        OfferTitle = settings.OfferTitle;
        OfferDate = settings.OfferDate;
        RecipientName = settings.RecipientName;
        RecipientCompany = settings.RecipientCompany;
        Reference = settings.Reference;
        ProjectDuration = settings.ProjectDuration;
        ValidityDays = settings.ValidityDays;
        IncludeIvaNote = settings.IncludeIvaNote;
        ScopeText = settings.ScopeText;
        ExclusionsText = settings.ExclusionsText;
        CommercialConditionsText = settings.CommercialConditionsText;
        ObservationsText = settings.ObservationsText;
        IncludePresentationLetter = settings.IncludePresentationLetter;
        PresentationLetterTitle = settings.PresentationLetterTitle;
        PresentationLetterText = settings.PresentationLetterText;
        SignatureName = settings.SignatureName;
        SignatureRut = settings.SignatureRut;
        SignatureRole = settings.SignatureRole;
        SignatureRegistroSec = settings.SignatureRegistroSec;
        SignaturePhone = settings.SignaturePhone;
        SignatureEmail = settings.SignatureEmail;
        SignatureImagePath = settings.SignatureImagePath;
    }

    public void ApplyToSession()
    {
        var settings = session.OfferPdfSettings;
        settings.CompanyName = CompanyName;
        settings.CompanyRut = CompanyRut;
        settings.CompanyAddress = CompanyAddress;
        settings.CompanyPhone = CompanyPhone;
        settings.CompanyEmail = CompanyEmail;
        settings.CompanyWebsite = CompanyWebsite;
        settings.LogoPath = LogoPath;
        settings.OfferNumber = OfferNumber;
        settings.RevisionTag = RevisionTag;
        settings.OfferTitle = OfferTitle;
        settings.OfferDate = OfferDate;
        settings.RecipientName = RecipientName;
        settings.RecipientCompany = RecipientCompany;
        settings.Reference = Reference;
        settings.ProjectDuration = ProjectDuration;
        settings.ValidityDays = ValidityDays;
        settings.IncludeIvaNote = IncludeIvaNote;
        settings.ScopeText = ScopeText;
        settings.ExclusionsText = ExclusionsText;
        settings.CommercialConditionsText = CommercialConditionsText;
        settings.ObservationsText = ObservationsText;
        settings.IncludePresentationLetter = IncludePresentationLetter;
        settings.PresentationLetterTitle = PresentationLetterTitle;
        settings.PresentationLetterText = PresentationLetterText;
        settings.SignatureName = SignatureName;
        settings.SignatureRut = SignatureRut;
        settings.SignatureRole = SignatureRole;
        settings.SignatureRegistroSec = SignatureRegistroSec;
        settings.SignaturePhone = SignaturePhone;
        settings.SignatureEmail = SignatureEmail;
        settings.SignatureImagePath = SignatureImagePath;
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
