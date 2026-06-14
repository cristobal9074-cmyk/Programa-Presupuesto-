using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private readonly List<MaterialRow> materialGridVirtualRows = new();
    private bool materialGridVirtualModeInstalled;
    private bool materialGridVirtualDirty;
    private bool materialGridVirtualTaxonomyDirty;

    private void InstallMaterialesVirtualMode()
    {
        if (gridMateriales == null || gridMateriales.IsDisposed || materialGridVirtualModeInstalled) return;

        materialGridVirtualModeInstalled = true;
        gridMateriales.VirtualMode = true;
        gridMateriales.AllowUserToAddRows = false; // altas mediante botón + Agregar precio, evita fila fantasma en virtual mode
        gridMateriales.CellValueNeeded += MaterialesGrid_CellValueNeeded;
        gridMateriales.CellValuePushed += MaterialesGrid_CellValuePushed;
        gridMateriales.DataError += (_, e) =>
        {
            e.ThrowException = false;
            e.Cancel = true;
        };
    }

    private void LoadMaterialesVirtualRows(List<MaterialRow> pageRows)
    {
        if (gridMateriales == null || gridMateriales.IsDisposed) return;

        InstallMaterialesVirtualMode();
        materialGridVirtualRows.Clear();
        materialGridVirtualRows.AddRange(pageRows);
        materialGridVirtualDirty = false;
        materialGridVirtualTaxonomyDirty = false;

        BeginSmoothUpdate(gridMateriales);
        try
        {
            gridMateriales.RowCount = 0;
            gridMateriales.RowCount = materialGridVirtualRows.Count;
            ApplyMaterialesVirtualRowStyles();
        }
        finally
        {
            EndSmoothUpdate(gridMateriales);
        }
    }

    private void ApplyMaterialesVirtualRowStyles()
    {
        if (gridMateriales == null || gridMateriales.IsDisposed) return;

        for (int i = 0; i < gridMateriales.Rows.Count && i < materialGridVirtualRows.Count; i++)
        {
            var row = gridMateriales.Rows[i];
            row.Height = AppTheme.Metrics.GridRowHeight;
            var material = materialGridVirtualRows[i];
            var semantic = GridConditionalFormatter.ForMaterial(material, i);
            GridConditionalFormatter.ApplyRowStyle(row, semantic);
            if (gridMateriales.Columns.Contains("Antiguedad"))
                row.Cells["Antiguedad"].ToolTipText = string.IsNullOrWhiteSpace(semantic.Tooltip)
                    ? "Días desde fecha de precio."
                    : semantic.Tooltip;
            if (gridMateriales.Columns.Contains("EstadoPrecio"))
                row.Cells["EstadoPrecio"].ToolTipText = semantic.Badge;
        }
    }

    private void MaterialesGrid_CellValueNeeded(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (e.RowIndex < 0 || e.RowIndex >= materialGridVirtualRows.Count || gridMateriales == null) return;
        var material = materialGridVirtualRows[e.RowIndex];
        string columnName = gridMateriales.Columns[e.ColumnIndex].Name;
        e.Value = GetMaterialVirtualCellValue(material, columnName);
    }

    private object GetMaterialVirtualCellValue(MaterialRow material, string columnName)
    {
        return columnName switch
        {
            "Codigo" => material.Codigo,
            "Descripcion" => material.Descripcion,
            "Unidad" => material.Unidad,
            "Categoria" => material.Categoria,
            "Subcategoria" => material.Subcategoria,
            "Subcategoria2" => material.Subcategoria2,
            "TipoInstalacion" => material.TipoInstalacion,
            "EspecificacionTecnica" => material.EspecificacionTecnica,
            "Marca" => material.Marca,
            "Equivalencia" => material.EquivalenciaKey,
            "Proveedor" => material.Proveedor,
            "FechaPrecio" => (material.FechaPrecio == default ? DateTime.Today : material.FechaPrecio).ToString("dd/MM/yyyy"),
            "Antiguedad" => material.PrecioAntiguedadDias.ToString("N0"),
            "Mat" => ConvertUfToProjectCurrency(material.MatUf).ToString(ProjectCurrencyNumberFormat()),
            "Mo" => ConvertUfToProjectCurrency(material.MoUf).ToString(ProjectCurrencyNumberFormat()),
            _ => ""
        };
    }

    private void MaterialesGrid_CellValuePushed(object? sender, DataGridViewCellValueEventArgs e)
    {
        if (loadingMaterialGrid) return;
        if (e.RowIndex < 0 || e.RowIndex >= materialGridVirtualRows.Count || gridMateriales == null) return;

        var material = materialGridVirtualRows[e.RowIndex];
        string columnName = gridMateriales.Columns[e.ColumnIndex].Name;
        string value = Convert.ToString(e.Value) ?? "";

        bool taxonomyChanged = columnName is "Categoria" or "Subcategoria" or "Subcategoria2" or "TipoInstalacion";
        string oldCode = material.Codigo;

        switch (columnName)
        {
            case "Codigo":
                value = value.Trim();
                if (string.IsNullOrWhiteSpace(value)) value = NextNewMaterialCode();
                if (!string.Equals(oldCode, value, StringComparison.OrdinalIgnoreCase)
                    && Materiales.Any(m => !ReferenceEquals(m, material) && string.Equals(m.Codigo, value, StringComparison.OrdinalIgnoreCase)))
                {
                    status.Text = $"Código duplicado no guardado: {value}. Cambia el código para evitar sobrescribir otro material.";
                    return;
                }
                material.Codigo = value;
                break;
            case "Descripcion": material.Descripcion = value.Trim(); break;
            case "Unidad": material.Unidad = string.IsNullOrWhiteSpace(value) ? "UN" : value.Trim(); break;
            case "Categoria": material.Categoria = string.IsNullOrWhiteSpace(value) ? "General" : value.Trim(); break;
            case "Subcategoria": material.Subcategoria = value.Trim(); break;
            case "Subcategoria2": material.Subcategoria2 = value.Trim(); break;
            case "TipoInstalacion": material.TipoInstalacion = value.Trim(); break;
            case "EspecificacionTecnica": material.EspecificacionTecnica = value.Trim(); break;
            case "Marca": material.Marca = value.Trim(); break;
            case "Equivalencia": material.EquivalenciaKey = value.Trim(); break;
            case "Proveedor": material.Proveedor = value.Trim(); break;
            case "FechaPrecio":
                if (DateTime.TryParse(value, out var fecha)) material.FechaPrecio = fecha.Date;
                break;
            case "Antiguedad":
                break;
            case "Mat": material.MatUf = ConvertProjectCurrencyToUf(ParseDecimal(value)); break;
            case "Mo": material.MoUf = ConvertProjectCurrencyToUf(ParseDecimal(value)); break;
        }

        materialGridVirtualDirty = true;
        materialGridVirtualTaxonomyDirty |= taxonomyChanged;
        material.UltimaActualizacionPrecio = DateTime.Now;
        material.EstadoPrecio = "OK";
    }

    private void SaveMaterialesVirtualRowsFromGrid()
    {
        if (!materialGridVirtualDirty) return;

        InvalidateMaterialSearchIndex();
        if (materialGridVirtualTaxonomyDirty)
            ReloadMaterialAdvancedFilterOptions(force: true);

        materialGridVirtualDirty = false;
        materialGridVirtualTaxonomyDirty = false;
        MarkProjectDirty("materiales");
        status.Text = "Catálogo actualizado en modo virtual.";
    }

    private string GetMaterialCodeFromCurrentGridRow()
    {
        if (gridMateriales == null || gridMateriales.CurrentRow == null) return "";
        int rowIndex = gridMateriales.CurrentRow.Index;
        if (gridMateriales.VirtualMode && rowIndex >= 0 && rowIndex < materialGridVirtualRows.Count)
            return materialGridVirtualRows[rowIndex].Codigo;

        return Convert.ToString(gridMateriales.CurrentRow.Cells["Codigo"].Value) ?? "";
    }
}
