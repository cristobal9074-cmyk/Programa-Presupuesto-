using System;
using System.Linq;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private void RecordCommandPaletteUse(GlobalSearchItem item)
    {
        try
        {
            string key = CommandPaletteKey(item);
            if (string.IsNullOrWhiteSpace(key)) return;

            _prefs.CommandHistory ??= new();
            _prefs.CommandHistory.RemoveAll(x => string.Equals(x, key, StringComparison.OrdinalIgnoreCase));
            _prefs.CommandHistory.Insert(0, key);
            while (_prefs.CommandHistory.Count > 18)
                _prefs.CommandHistory.RemoveAt(_prefs.CommandHistory.Count - 1);

            UserPreferencesStore.Save(_prefs);
        }
        catch
        {
            // El historial de comandos no debe bloquear navegación.
        }
    }

    private static string CommandPaletteKey(GlobalSearchItem item)
    {
        if (item == null) return string.Empty;
        return string.IsNullOrWhiteSpace(item.TargetId)
            ? $"{item.Page}|{item.Title}"
            : $"{item.Page}|{item.TargetId}|{item.Title}";
    }
}
