using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private Control BuildCorporateTitleBarLogoControl()
    {
        Image? logoImage = TryLoadCorporateLogoImage(new Size(28, 28));
        if (logoImage != null)
        {
            var picture = new PictureBox
            {
                Dock = DockStyle.Left,
                Width = AppTheme.Metrics.SidebarCompactWidth,
                Image = logoImage,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = AppTheme.SidebarDark,
                Padding = AppTheme.Pad(10, 7, 10, 7),
                Cursor = Cursors.SizeAll
            };
            picture.Disposed += (_, _) => logoImage.Dispose();
            return picture;
        }

        return new Label
        {
            Dock = DockStyle.Left,
            Width = AppTheme.Metrics.SidebarCompactWidth,
            Text = "\uE950",
            ForeColor = AppTheme.SidebarAccent,
            Font = AppTheme.Fonts.Icon(17F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = AppTheme.SidebarDark
        };
    }

    private Control BuildCorporateSidebarLogoControl()
    {
        Image? logoImage = TryLoadCorporateLogoImage(new Size(42, 42));
        if (logoImage != null)
        {
            var picture = new PictureBox
            {
                Dock = DockStyle.Left,
                Width = AppTheme.Metrics.SidebarCompactWidth - 5,
                Image = logoImage,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = AppTheme.SidebarDark,
                Padding = AppTheme.Pad(10, 9, 10, 9),
                Cursor = Cursors.Hand
            };
            picture.Disposed += (_, _) => logoImage.Dispose();
            return picture;
        }

        return new Label
        {
            Dock = DockStyle.Left,
            Width = AppTheme.Metrics.SidebarCompactWidth - 5,
            Text = "\uE950",
            ForeColor = AppTheme.SidebarAccent,
            Font = AppTheme.Fonts.Icon(20F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter
        };
    }

    private Image? TryLoadCorporateLogoImage(Size targetSize)
    {
        string path = ResolveCorporateLogoPath();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;

        try
        {
            using var original = Image.FromFile(path);
            var bitmap = new Bitmap(targetSize.Width, targetSize.Height);
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;

                Rectangle dest = FitImage(original.Size, targetSize);
                g.DrawImage(original, dest);
            }
            return bitmap;
        }
        catch
        {
            return null;
        }
    }

    private string ResolveCorporateLogoPath()
    {
        string corporateLogo = _prefs.CorporateTheme?.Enabled == true ? _prefs.CorporateTheme.LogoPath : string.Empty;
        if (!string.IsNullOrWhiteSpace(corporateLogo)) return corporateLogo.Trim();
        if (!string.IsNullOrWhiteSpace(_prefs.LetterheadLogoPath)) return _prefs.LetterheadLogoPath.Trim();
        return string.Empty;
    }

    private static Rectangle FitImage(Size source, Size target)
    {
        if (source.Width <= 0 || source.Height <= 0) return new Rectangle(Point.Empty, target);
        float ratio = Math.Min(target.Width / (float)source.Width, target.Height / (float)source.Height);
        int width = Math.Max(1, (int)Math.Round(source.Width * ratio));
        int height = Math.Max(1, (int)Math.Round(source.Height * ratio));
        return new Rectangle((target.Width - width) / 2, (target.Height - height) / 2, width, height);
    }
}
