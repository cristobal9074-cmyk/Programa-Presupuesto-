namespace PresupuestoElectrico;

internal sealed class TextValidationResult
{
    public string FieldName { get; init; } = "";
    public string CleanedText { get; set; } = "";
    public List<string> Errors { get; } = new();
    public bool IsValid => Errors.Count == 0;

    internal static TextValidationResult From(ProjectTextValidationResult source)
    {
        var result = new TextValidationResult
        {
            FieldName = source.FieldName,
            CleanedText = source.CleanedText
        };
        result.Errors.AddRange(source.Errors);
        return result;
    }
}

internal static class AppTextValidator
{
    public static string NormalizeText(string? value, string fallback, int maxLength)
        => ProjectTextValidator.NormalizeText(value, fallback, maxLength);

    public static TextValidationResult ValidateText(
        string? value,
        string fieldName,
        string fallback,
        int maxLength,
        bool required,
        bool mustBeFileNameSafe)
        => TextValidationResult.From(ProjectTextValidator.ValidateText(value, fieldName, fallback, maxLength, required, mustBeFileNameSafe));

    public static string MakeSafeFileName(string? value, string fallback = "Proyecto", int maxLength = 80)
        => ProjectTextValidator.MakeSafeFileName(value, fallback, maxLength);
}
