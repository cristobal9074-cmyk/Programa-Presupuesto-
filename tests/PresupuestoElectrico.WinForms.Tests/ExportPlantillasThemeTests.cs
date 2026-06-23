using System.Drawing;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

[Collection("AppTheme")]
public sealed class ExportPlantillasThemeTests
{
  [Fact]
  public void ExportWarningBannerTokens_MeetContrast_InLightAndDark()
  {
    foreach (var apply in new Action[] { AppTheme.ApplyDefaultTheme, AppTheme.ApplyDarkMode })
    {
      apply();
      var warning = AppTheme.State.Warning;
      Assert.True(AppTheme.MeetsWcagAa(warning.Foreground, warning.Background));
    }

    AppTheme.ApplyDefaultTheme();
  }

  [Theory]
  [InlineData(nameof(AppTheme.WarningSoft))]
  [InlineData(nameof(AppTheme.ErrorSoft))]
  public void PlantillasRowHighlights_ChangeBetweenLightAndDark(string tokenName)
  {
    AppTheme.ApplyDefaultTheme();
    Color light = ReadToken(tokenName);

    AppTheme.ApplyDarkMode();
    Color dark = ReadToken(tokenName);

    Assert.NotEqual(light, dark);
    AppTheme.ApplyDefaultTheme();
  }

  [Fact]
  public void SecondaryButtonPattern_UsesPanelNotHardcodedWhite()
  {
    AppTheme.ApplyDarkMode();
    Color secondaryBg = AppTheme.Panel;
    Color secondaryFg = AppTheme.Navy;
    Assert.NotEqual(Color.White, secondaryBg);
    Assert.True(AppTheme.MeetsWcagAa(secondaryFg, secondaryBg));
    AppTheme.ApplyDefaultTheme();
  }

  private static Color ReadToken(string name) => name switch
  {
    nameof(AppTheme.WarningSoft) => AppTheme.WarningSoft,
    nameof(AppTheme.ErrorSoft) => AppTheme.ErrorSoft,
    _ => throw new ArgumentOutOfRangeException(nameof(name))
  };
}
