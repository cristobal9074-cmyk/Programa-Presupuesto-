using System.IO;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.Infrastructure;

public sealed class UserPreferencesStoreTests
{
    [Fact]
    public void SaveAndLoad_RoundTripsGlobalVisualPreferences()
    {
        string path = UserPreferencesStore.PreferencesFilePath;
        string? backup = File.Exists(path) ? File.ReadAllText(path) : null;

        try
        {
            var prefs = new UserPreferences
            {
                FontSize = 10.5f,
                DarkMode = true,
                ThemeName = "Dark",
                SidebarCompactMode = false,
                MaterialsPageSize = 500,
                LastPage = "Dashboard",
                PriceFeedUrls = { "https://example.com/feed.json" },
                LetterheadCompanyName = "Empresa Test SpA"
            };

            UserPreferencesStore.Save(prefs);
            var loaded = UserPreferencesStore.Load();

            Assert.Equal(10.5f, loaded.FontSize);
            Assert.True(loaded.DarkMode);
            Assert.Equal("Dark", loaded.ThemeName);
            Assert.False(loaded.SidebarCompactMode);
            Assert.Equal(500, loaded.MaterialsPageSize);
            Assert.Equal("Dashboard", loaded.LastPage);
            Assert.Contains("https://example.com/feed.json", loaded.PriceFeedUrls);
            Assert.Equal("Empresa Test SpA", loaded.LetterheadCompanyName);
        }
        finally
        {
            if (backup == null)
            {
                if (File.Exists(path)) File.Delete(path);
            }
            else
            {
                File.WriteAllText(path, backup);
            }
        }
    }
}
