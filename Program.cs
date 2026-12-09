using SmartCampus.Client.Database;
using SmartCampus.Client.GUI;
using SmartCampus.Client.GUI.Network;
using SmartCampus.Client.DataAccess;
using SmartCampus.Client.Utilities;

namespace SmartCampus.Client;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, eventArgs) =>
        {
            ClientLog.Write($"FATAL UI: {eventArgs.Exception}");
            ShowFatalError(eventArgs.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
        {
            if (eventArgs.ExceptionObject is Exception exception)
            {
                ClientLog.Write($"FATAL DOMAIN: {exception}");
                ShowFatalError(exception);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, eventArgs) => eventArgs.SetObserved();

        ApplicationConfiguration.Initialize();

        var mode = args.Length > 0 ? args[0].Trim().ToLowerInvariant() : string.Empty;
        if (mode is "--client" or "-client" or "/client")
        {
            Application.Run(new NetworkClientForm());
            return;
        }

        try
        {
            Task.Run(DatabaseInitializer.EnsureCreatedAsync).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            ClientLog.Write($"DATABASE STARTUP: {ex}");
            MessageBox.Show(
                ex.Message,
                "Smart Campus Database",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        var dataService = new SqlCampusDataService();
        using var login = new LoginForm(dataService);
        if (login.ShowDialog() != DialogResult.OK || login.AuthenticatedUser is null)
        {
            return;
        }

        if (mode is "--server" or "-server" or "/server")
        {
            Application.Run(new NetworkServerForm(dataService));
            return;
        }

        Application.Run(new MainForm(dataService, login.AuthenticatedUser));
    }

    private static void ShowFatalError(Exception exception)
    {
        MessageBox.Show(
            $"The application encountered an unexpected error:\n\n{exception.Message}",
            "Integrated Smart Campus System",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
    }
}

