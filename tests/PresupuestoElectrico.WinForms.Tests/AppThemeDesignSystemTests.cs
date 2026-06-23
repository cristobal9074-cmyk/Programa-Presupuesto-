using System.Drawing;
using PresupuestoElectrico;
using Xunit;

namespace PresupuestoElectrico.Tests.WinForms;

[Collection("AppTheme")]
public sealed class AppThemeDesignSystemTests
{
    [Fact]
    public void StateTokens_MeetContrast_InLightMode()
    {
        AppTheme.ApplyDefaultTheme();
        AssertStateContrast(AppTheme.State.Success);
        AssertStateContrast(AppTheme.State.Warning);
        AssertStateContrast(AppTheme.State.Error);
        AssertStateContrast(AppTheme.State.Info);
    }

    [Fact]
    public void StateTokens_MeetContrast_InDarkMode()
    {
        AppTheme.ApplyDarkMode();
        AssertStateContrast(AppTheme.State.Success);
        AssertStateContrast(AppTheme.State.Warning);
        AssertStateContrast(AppTheme.State.Error);
        AssertStateContrast(AppTheme.State.Info);
        AppTheme.ApplyDefaultTheme();
    }

    [Theory]
    [InlineData(72, 72)]
    [InlineData(120, 120)]
    public void Scale_WithoutDpiOwner_IsIdentityAt96(int input, int expected)
    {
        Assert.Equal(expected, AppTheme.Scale(input));
    }

    [Fact]
    public void PreferredButtonWidth_GrowsWithLongText()
    {
        int shortWidth = AppTheme.Controls.PreferredButtonWidth("Guardar", minWidth: 72, maxWidth: 400);
        int longWidth = AppTheme.Controls.PreferredButtonWidth("Exportar memoria de cálculo detallada", minWidth: 72, maxWidth: 400);
        Assert.True(longWidth > shortWidth);
    }

    [Fact]
    public void PreferredChipWidth_GrowsWithLongValue()
    {
        int shortWidth = AppTheme.Controls.PreferredChipWidth("Total", "12 UF");
        int longWidth = AppTheme.Controls.PreferredChipWidth("Total venta", "1.234.567 UF");
        Assert.True(longWidth > shortWidth);
    }

    [Fact]
    public void Surfaces_ChangeBetweenLightAndDark()
    {
        AppTheme.ApplyDefaultTheme();
        Color lightCard = AppTheme.Surfaces.Card;

        AppTheme.ApplyDarkMode();
        Color darkCard = AppTheme.Surfaces.Card;

        Assert.NotEqual(lightCard, darkCard);
        AppTheme.ApplyDefaultTheme();
    }

    [Fact]
    public void WithAlpha_PreservesRgbChannels()
    {
        var c = AppTheme.WithAlpha(AppTheme.Blue, 128);
        Assert.Equal(128, c.A);
        Assert.Equal(AppTheme.Blue.R, c.R);
    }

    [Fact]
    public void Darken_ReducesChannelValues()
    {
        var darker = AppTheme.Darken(AppTheme.Blue, 0.2F);
        Assert.True(darker.R < AppTheme.Blue.R);
        Assert.True(darker.G < AppTheme.Blue.G);
        Assert.True(darker.B < AppTheme.Blue.B);
    }

    [Fact]
    public void GridSelection_ChangesBetweenLightAndDark()
    {
        AppTheme.ApplyDefaultTheme();
        Color light = AppTheme.GridSelection;

        AppTheme.ApplyDarkMode();
        Color dark = AppTheme.GridSelection;

        Assert.NotEqual(light, dark);
        AppTheme.ApplyDefaultTheme();
    }

    private static void AssertStateContrast(AppTheme.StateColors state)
    {
        Assert.True(
            AppTheme.MeetsWcagAa(state.Foreground, state.Background),
            $"Contraste insuficiente para estado con fg={state.Foreground} bg={state.Background}");
    }
}
