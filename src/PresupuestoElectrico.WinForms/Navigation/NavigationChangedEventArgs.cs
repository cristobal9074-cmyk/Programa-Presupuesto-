using System;

namespace PresupuestoElectrico;

public sealed class NavigationChangedEventArgs : EventArgs
{
    public NavigationChangedEventArgs(NavigationEntry current, NavigationEntry? previous)
    {
        Previous = previous;
        Current = current;
    }

    public NavigationEntry Current { get; }
    public NavigationEntry? Previous { get; }
}
