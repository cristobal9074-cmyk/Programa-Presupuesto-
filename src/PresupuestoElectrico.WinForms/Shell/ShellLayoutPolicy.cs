using System.Windows.Forms;

namespace PresupuestoElectrico;

/// <summary>
/// Hist.: reglas de composición visual del shell fuera de MainForm.
/// No contiene lógica de negocio ni handlers; solo decisiones de layout reutilizables.
/// </summary>
internal static class ShellLayoutPolicy
{
    public const int SidebarFooterHeight = 48;
    public const string SidebarFooterBrandText = "";

    public static void ConfigureHeaderColumns(TableLayoutPanel layout)
    {
        layout.ColumnStyles.Clear();
        // Header flexible: titulo, contexto de proyecto, acciones contextuales y acciones globales.
        // Hist.: la columna de acciones contextuales recibe algo más de ancho (de la del
        // contexto de proyecto, que tiene auto-ellipsis) para que entren toolbars con más
        // botones (p.ej. Materiales: Importar/Base/Actualizar/Compra/Auditoría/Plantilla).
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 23F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15F));
    }

    public static void ConfigureStatusBarColumns(TableLayoutPanel layout)
    {
        layout.ColumnStyles.Clear();
        // Sin anchos absolutos: dos áreas elásticas + cápsulas AutoSize.
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
    }
}
