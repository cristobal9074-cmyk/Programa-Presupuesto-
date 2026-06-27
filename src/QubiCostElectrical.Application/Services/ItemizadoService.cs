using System;
using System.Collections.Generic;
using System.Linq;

namespace QubiCostElectrical;

public sealed record ItemizadoTreeRow(ItemizadoRow Source, string DisplayDescription, int Nivel);
public sealed record ItemizadoEditableCell(
    string Id,
    string Item,
    string Descripcion,
    string Unidad,
    decimal Cantidad);

public sealed record ItemizadoMutationResult(int SelectedIndex, IReadOnlyList<string> RemovedItemIds);

public sealed class ItemizadoService : IItemizadoService
{
    public IReadOnlyList<ItemizadoTreeRow> FilterForCubicacion(IEnumerable<ItemizadoRow> itemizado, string filter, string itemFilter)
    {
        string f = (filter ?? "").Trim().ToUpperInvariant();
        string itemF = (itemFilter ?? "").Trim();

        return (itemizado ?? Enumerable.Empty<ItemizadoRow>())
            .Where(x =>
                (string.IsNullOrWhiteSpace(f) ||
                    (x.Item ?? "").ToUpperInvariant().Contains(f) ||
                    (x.Descripcion ?? "").ToUpperInvariant().Contains(f) ||
                    (x.Unidad ?? "").ToUpperInvariant().Contains(f)) &&
                (string.IsNullOrWhiteSpace(itemF) ||
                    x.Item == itemF ||
                    (x.Item ?? "").StartsWith(itemF + ".", StringComparison.Ordinal)))
            .Select(x => new ItemizadoTreeRow(x, BuildTreeDescription(x), Math.Max(0, (x.Item ?? "").Split('.').Length - 1)))
            .ToList();
    }

    public int CountPartidas(IEnumerable<ItemizadoRow> itemizado) => itemizado.Count(x => !x.EsTitulo);

    public int CountTitulos(IEnumerable<ItemizadoRow> itemizado) => itemizado.Count(x => x.EsTitulo);

    public string FirstEditableItemId(IEnumerable<ItemizadoRow> itemizado) => itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";

    public ItemizadoMutationResult AddBelow(List<ItemizadoRow> itemizado, int selectedIndex, string desc, string unidad)
    {
        if (itemizado.Count == 0)
        {
            itemizado.Add(new ItemizadoRow
            {
                Id = "1.0",
                Item = "1,0",
                Descripcion = desc,
                Unidad = unidad,
                Cantidad = 1,
                EsTitulo = true
            });
            return new ItemizadoMutationResult(0, Array.Empty<string>());
        }

        int row = selectedIndex < 0 ? itemizado.Count - 1 : Math.Min(selectedIndex, itemizado.Count - 1);
        var selected = itemizado[Math.Max(0, row)];
        string parent = selected.EsTitulo ? selected.Id : ParentOf(selected.Id);
        int pos = Math.Min(row + 1, itemizado.Count);

        itemizado.Insert(pos, new ItemizadoRow
        {
            Id = NextChildId(itemizado, parent),
            Descripcion = desc,
            Unidad = unidad,
            Cantidad = 1
        });

        return new ItemizadoMutationResult(pos, Array.Empty<string>());
    }

    public ItemizadoMutationResult AddTitle(List<ItemizadoRow> itemizado)
    {
        int nextTitle = 1;
        foreach (var item in itemizado.Where(x => x.EsTitulo))
        {
            string raw = (item.Item ?? "").Replace(",", ".").Trim();
            if (decimal.TryParse(raw, out var dec))
            {
                int n = (int)Math.Truncate(dec);
                if (n >= nextTitle) nextTitle = n + 1;
            }
        }

        var row = new ItemizadoRow
        {
            Id = $"{nextTitle}.0",
            Item = $"{nextTitle},0",
            Descripcion = "NUEVO TÍTULO",
            Unidad = "GL",
            Cantidad = 1,
            EsTitulo = true
        };

        itemizado.Add(row);
        return new ItemizadoMutationResult(itemizado.Count - 1, Array.Empty<string>());
    }

    public ItemizadoMutationResult Move(List<ItemizadoRow> itemizado, int selectedIndex, int direction)
    {
        int next = selectedIndex + direction;
        if (selectedIndex < 0 || next < 0 || next >= itemizado.Count)
            return new ItemizadoMutationResult(selectedIndex, Array.Empty<string>());

        (itemizado[selectedIndex], itemizado[next]) = (itemizado[next], itemizado[selectedIndex]);
        return new ItemizadoMutationResult(next, Array.Empty<string>());
    }

    public ItemizadoMutationResult MoveTo(List<ItemizadoRow> itemizado, int fromIndex, int toIndex)
    {
        if (itemizado == null || itemizado.Count == 0)
            return new ItemizadoMutationResult(-1, Array.Empty<string>());

        if (fromIndex < 0 || fromIndex >= itemizado.Count)
            return new ItemizadoMutationResult(fromIndex, Array.Empty<string>());

        toIndex = Math.Max(0, Math.Min(toIndex, itemizado.Count - 1));
        if (fromIndex == toIndex)
            return new ItemizadoMutationResult(toIndex, Array.Empty<string>());

        var row = itemizado[fromIndex];
        itemizado.RemoveAt(fromIndex);
        if (toIndex > fromIndex)
            toIndex--;
        toIndex = Math.Max(0, Math.Min(toIndex, itemizado.Count));
        itemizado.Insert(toIndex, row);
        return new ItemizadoMutationResult(toIndex, Array.Empty<string>());
    }

    public ItemizadoMutationResult DuplicateAt(List<ItemizadoRow> itemizado, int selectedIndex)
    {
        if (itemizado == null || selectedIndex < 0 || selectedIndex >= itemizado.Count)
            return new ItemizadoMutationResult(-1, Array.Empty<string>());

        var source = itemizado[selectedIndex];
        if (source.EsTitulo)
            return new ItemizadoMutationResult(selectedIndex, Array.Empty<string>());

        string parent = ParentOf(source.Id);
        int pos = Math.Min(selectedIndex + 1, itemizado.Count);
        itemizado.Insert(pos, new ItemizadoRow
        {
            Id = NextChildId(itemizado, parent),
            Item = source.Item ?? "",
            Descripcion = string.IsNullOrWhiteSpace(source.Descripcion) ? "Copia" : source.Descripcion.Trim() + " (copia)",
            Unidad = source.Unidad ?? "GL",
            Cantidad = source.Cantidad,
            EsTitulo = false
        });
        return new ItemizadoMutationResult(pos, Array.Empty<string>());
    }

    public ItemizadoMutationResult DeleteAt(List<ItemizadoRow> itemizado, List<CubicacionRow> cubicacion, Dictionary<string, string[]> qtyHeadersByItem, int selectedIndex)
    {
        if (selectedIndex < 0 || selectedIndex >= itemizado.Count)
            return new ItemizadoMutationResult(-1, Array.Empty<string>());

        var x = itemizado[selectedIndex];
        var removedIds = new List<string>();

        if (x.EsTitulo)
        {
            string parent = x.Id;
            removedIds.AddRange(itemizado.Where(i => i.Id == parent || i.Id.StartsWith(parent + ".", StringComparison.Ordinal)).Select(i => i.Id));
            itemizado.RemoveAll(i => i.Id == parent || i.Id.StartsWith(parent + ".", StringComparison.Ordinal));
        }
        else
        {
            removedIds.Add(x.Id);
            itemizado.RemoveAt(selectedIndex);
        }

        foreach (string id in removedIds)
        {
            cubicacion.RemoveAll(i => i.ItemId == id || i.ItemId.StartsWith(id + ".", StringComparison.Ordinal));
            qtyHeadersByItem.Remove(id);
        }

        int newIndex = itemizado.Count == 0 ? -1 : Math.Min(selectedIndex, itemizado.Count - 1);
        return new ItemizadoMutationResult(newIndex, removedIds);
    }

    public void Clear(List<ItemizadoRow> itemizado, List<CubicacionRow> cubicacion, Dictionary<string, string[]> qtyHeadersByItem)
    {
        itemizado.Clear();
        cubicacion.Clear();
        qtyHeadersByItem.Clear();
    }

    public void ReplaceAll(
        List<ItemizadoRow> itemizado,
        List<CubicacionRow> cubicacion,
        Dictionary<string, string[]> qtyHeadersByItem,
        IEnumerable<ItemizadoRow> newRows)
    {
        var existingMap = itemizado
            .Where(i => !string.IsNullOrWhiteSpace(i.Item))
            .ToLookup(i => i.Item.Trim(), StringComparer.OrdinalIgnoreCase);

        Clear(itemizado, cubicacion, qtyHeadersByItem);

        foreach (var row in newRows)
        {
            if (!string.IsNullOrWhiteSpace(row.Item) && existingMap.Contains(row.Item.Trim()))
            {
                var existing = existingMap[row.Item.Trim()].First();
                row.PartidaId = existing.PartidaId;
                row.Id = existing.Id;
            }
            itemizado.Add(row);
        }
    }

    public void SyncEditableRows(List<ItemizadoRow> itemizado, IReadOnlyList<ItemizadoEditableCell> cells)
    {
        if (itemizado == null || cells == null || cells.Count == 0)
            return;

        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            if (string.IsNullOrWhiteSpace(cell.Descripcion) && string.IsNullOrWhiteSpace(cell.Item))
                continue;

            if (i >= itemizado.Count)
            {
                bool esTitulo = !string.IsNullOrWhiteSpace(cell.Item) && !cell.Item.Contains('.');
                string safeId = string.IsNullOrWhiteSpace(cell.Id)
                    ? (esTitulo ? cell.Item.Replace(",", ".") : $"0.0.{i + 1:00000}")
                    : cell.Id;

                itemizado.Add(new ItemizadoRow { Id = safeId, EsTitulo = esTitulo });
            }

            itemizado[i].Id = string.IsNullOrWhiteSpace(cell.Id) ? itemizado[i].Id : cell.Id;
            itemizado[i].Item = (cell.Item ?? "").Trim();
            itemizado[i].Descripcion = (cell.Descripcion ?? "").Trim();
            itemizado[i].Unidad = string.IsNullOrWhiteSpace(cell.Unidad) ? "GL" : cell.Unidad.Trim();
            itemizado[i].Cantidad = cell.Cantidad;
        }
    }

    public void ApplyAssistedPartidaDetails(List<ItemizadoRow> itemizado, int rowIndex, string code, string description, string unit)
    {
        if (itemizado == null || rowIndex < 0 || rowIndex >= itemizado.Count)
            return;

        itemizado[rowIndex].Item = code;
        itemizado[rowIndex].Unidad = unit;
        itemizado[rowIndex].Descripcion = description;
    }

    public string ParentOf(string id)
    {
        var parts = (id ?? "").Split('.');
        return parts.Length >= 2 ? $"{parts[0]}.{parts[1]}" : (id ?? string.Empty);
    }

    public string NextChildId(IEnumerable<ItemizadoRow> itemizado, string parent)
    {
        int max = 0;
        foreach (var x in itemizado.Where(i => (i.Id ?? "").StartsWith(parent + ".", StringComparison.Ordinal) && !i.EsTitulo))
        {
            var last = (x.Id ?? string.Empty).Split('.').LastOrDefault();
            if (int.TryParse(last, out var n)) max = Math.Max(max, n);
        }
        return $"{parent}.{max + 1:00000}";
    }

    private static string BuildTreeDescription(ItemizadoRow x)
    {
        int nivel = Math.Max(0, (x.Item ?? "").Split('.').Length - 1);
        string prefix;
        if (x.EsTitulo)
            prefix = nivel <= 1 ? "▾  ▭  " : "▸  ▭  ";
        else
            prefix = nivel >= 2 ? "     ◦  " : "  ◦  ";

        return prefix + (x.Descripcion ?? "");
    }
}
