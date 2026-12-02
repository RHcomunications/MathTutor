using System;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using MathTutor.Core.Services;
using MathTutor.WinUI.Navigation;
using MathTutor.WinUI.Services;

namespace MathTutor.WinUI;

public partial class App : Application
{
    public static NavigationService Navigation { get; internal set; } = null!;
    public static Window? MainAppWindow { get; private set; }

    public App()
    {
        InitializeComponent();
        UnhandledException += App_UnhandledException;
    }

    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        Debug.WriteLine($"UnhandledException: {e.Exception}");
        ProfileStorageService.LogError(e.Exception, e.Message);

        bool isFatal = e.Exception is OutOfMemoryException or AccessViolationException;
        if (isFatal)
        {
            e.Handled = false;
            return;
        }

        e.Handled = true;
        try
        {
            AccessibilityManager.Instance.AnnounceAssertive(
                "Ocurrió un error inesperado. Se guardó un registro del problema.");
        }
        catch
        {
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var window = new MainWindow();
        MainAppWindow = window;
        window.Activate();
    }
}
