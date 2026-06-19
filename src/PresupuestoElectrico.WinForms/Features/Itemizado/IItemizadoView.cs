using System.Collections.Generic;

namespace PresupuestoElectrico;

public interface IItemizadoView
{
    IReadOnlyList<ItemizadoEditableCell> ReadEditableRows();
    int SelectedRowIndex { get; }
}
