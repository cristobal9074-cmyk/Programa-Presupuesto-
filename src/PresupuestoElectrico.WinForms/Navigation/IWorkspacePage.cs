using System;
using System.Windows.Forms;

namespace PresupuestoElectrico;

public interface IWorkspacePage : IDisposable
{
    NavigationPage Page { get; }

    Control View { get; }

    void OnNavigatedTo();

    void OnNavigatedFrom();
}
