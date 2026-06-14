using System;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private int CubicacionPageStartIndex => Math.Max(0, cubicacionGridPageIndex) * Math.Max(1, cubicacionGridPageSize);

    private int CubicacionPageCount(int totalRows)
    {
        int size = Math.Max(1, cubicacionGridPageSize);
        return Math.Max(1, (int)Math.Ceiling(totalRows / (double)size));
    }

    private int ToAbsoluteCubicacionRowIndex(int visualRow)
    {
        if (visualRow < 0) return -1;
        return CubicacionPageStartIndex + visualRow;
    }

    private int ToVisualCubicacionRowIndex(int absoluteRow)
    {
        if (absoluteRow < 0) return -1;
        return absoluteRow - CubicacionPageStartIndex;
    }

    private void ResetCubicacionPaging()
    {
        cubicacionGridPageIndex = 0;
    }

    private void GoToCubicacionRowPage(int absoluteRow)
    {
        int size = Math.Max(1, cubicacionGridPageSize);
        cubicacionGridPageIndex = Math.Max(0, absoluteRow / size);
    }

    private void EnsureCubicacionPageIndexInRange(int totalRows)
    {
        int pages = CubicacionPageCount(totalRows);
        if (cubicacionGridPageIndex >= pages)
            cubicacionGridPageIndex = pages - 1;
        if (cubicacionGridPageIndex < 0)
            cubicacionGridPageIndex = 0;
    }

    private void UpdateCubicacionPager(int totalRows)
    {
        cubicacionGridTotalRows = totalRows;
        EnsureCubicacionPageIndexInRange(totalRows);

        int pages = CubicacionPageCount(totalRows);
        int start = totalRows == 0 ? 0 : CubicacionPageStartIndex + 1;
        int end = totalRows == 0 ? 0 : Math.Min(totalRows, CubicacionPageStartIndex + cubicacionGridPageSize);

        if (lblCubicacionPageInfo != null && !lblCubicacionPageInfo.IsDisposed)
        {
            lblCubicacionPageInfo.Text = totalRows <= cubicacionGridPageSize
                ? $"{totalRows:N0} fila(s)"
                : $"{start:N0}-{end:N0} / {totalRows:N0} · pág. {cubicacionGridPageIndex + 1:N0}/{pages:N0}";
        }

        bool hasPages = totalRows > cubicacionGridPageSize;
        bool canPrev = hasPages && cubicacionGridPageIndex > 0;
        bool canNext = hasPages && cubicacionGridPageIndex < pages - 1;

        if (btnCubicacionFirstPage != null && !btnCubicacionFirstPage.IsDisposed) btnCubicacionFirstPage.Enabled = canPrev;
        if (btnCubicacionPrevPage != null && !btnCubicacionPrevPage.IsDisposed) btnCubicacionPrevPage.Enabled = canPrev;
        if (btnCubicacionNextPage != null && !btnCubicacionNextPage.IsDisposed) btnCubicacionNextPage.Enabled = canNext;
        if (btnCubicacionLastPage != null && !btnCubicacionLastPage.IsDisposed) btnCubicacionLastPage.Enabled = canNext;
    }

    private void ChangeCubicacionPage(int delta)
    {
        if (delta == 0) return;
        EndCubicacionGridEdits();
        SaveCubicacionFromGrids();
        int pages = CubicacionPageCount(cubicacionGridTotalRows);
        cubicacionGridPageIndex = Math.Max(0, Math.Min(pages - 1, cubicacionGridPageIndex + delta));
        LoadCubicacionGrids();
    }

    private void SetCubicacionPage(int pageIndex)
    {
        EndCubicacionGridEdits();
        SaveCubicacionFromGrids();
        int pages = CubicacionPageCount(cubicacionGridTotalRows);
        cubicacionGridPageIndex = Math.Max(0, Math.Min(pages - 1, pageIndex));
        LoadCubicacionGrids();
    }

    private void ChangeCubicacionPageSize(int pageSize)
    {
        if (pageSize <= 0 || pageSize == cubicacionGridPageSize) return;
        EndCubicacionGridEdits();
        SaveCubicacionFromGrids();
        cubicacionGridPageSize = pageSize;
        cubicacionGridPageIndex = 0;
        LoadCubicacionGrids();
    }

    private int CurrentCubicacionItemRowCount()
    {
        return Cubicacion.Count(x => string.Equals(x.ItemId, currentItemId, StringComparison.OrdinalIgnoreCase));
    }
}
