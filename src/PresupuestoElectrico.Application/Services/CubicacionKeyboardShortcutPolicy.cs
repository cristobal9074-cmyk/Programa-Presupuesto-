namespace PresupuestoElectrico;

public enum CubicacionKeyboardAction
{
    None = 0,
    NextPartida,
    PreviousPartida,
    DuplicateRow,
    ClonePartida,
    RepeatLastMaterial,
    EditCode
}

public static class CubicacionKeyboardShortcutPolicy
{
    public static CubicacionKeyboardAction Resolve(bool alt, bool control, bool shift, string? keyCode)
    {
        string key = (keyCode ?? string.Empty).Trim().ToUpperInvariant();

        if ((alt || control) && (key == "DOWN" || key == "J"))
            return CubicacionKeyboardAction.NextPartida;

        if ((alt || control) && (key == "UP" || key == "K"))
            return CubicacionKeyboardAction.PreviousPartida;

        if (control && !alt && shift && key == "D")
            return CubicacionKeyboardAction.ClonePartida;

        if (control && !alt && !shift && key == "D")
            return CubicacionKeyboardAction.DuplicateRow;

        if (control && !alt && !shift && key == "R")
            return CubicacionKeyboardAction.RepeatLastMaterial;

        if (!control && !alt && !shift && key == "F2")
            return CubicacionKeyboardAction.EditCode;

        return CubicacionKeyboardAction.None;
    }
}
