using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace PulseLight;
public static class Program {
    [STAThread]
    public static void Main(string[] args) {
        bool smoke = args.Length == 1 && args[0] == "--smoke-ui";
        if (smoke) Environment.SetEnvironmentVariable("PULSELIGHT_UI_SMOKE", "1");
        string report = Path.Combine(AppContext.BaseDirectory, "UI-SMOKE.log");
        string trace = Path.Combine(AppContext.BaseDirectory, "UI-SMOKE.trace.log");
        void Record(string phase, Exception? exception = null) {
            if (!smoke) return;
            try { File.AppendAllText(trace, DateTimeOffset.UtcNow.ToString("O") + " " + phase +
                (exception == null ? "" : Environment.NewLine + exception.ToString()) + Environment.NewLine); }
            catch { /* Diagnostics must never mask the original exception. */ }
            if (exception != null) {
                try { File.WriteAllText(report, phase + Environment.NewLine + exception); }
                catch { }
            }
        }
        if (smoke) {
            try { File.WriteAllText(report, "STARTING"); File.WriteAllText(trace, ""); }
            catch { }
        }
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
            Record("AppDomain.UnhandledException", eventArgs.ExceptionObject as Exception);
        try {
            using var instance = new System.Threading.Mutex(true, "PulseLight.Studio", out bool first);
            if (!first) {
                if (smoke) { Record("Smoke refused: another PulseLight instance is running",
                    new InvalidOperationException("Chiudi PulseLight prima del test UI."));
                    Environment.ExitCode = 1; }
                else MessageBox.Show("PulseLight è già aperto in questa sessione.", "PulseLight",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try {
                Record("Creating Application");
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.DispatcherUnhandledException += (_, e) => {
                    Record("DispatcherUnhandledException", e.Exception);
                    // Do not swallow UI exceptions; fail the smoke test.
                    e.Handled = false;
                };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary {
                    Source = new Uri("pack://application:,,,/PulseLight;component/DarkInputs.xaml", UriKind.Absolute) });
                Record("Creating main window");
                Environment.ExitCode=Splash.Run(app,smoke,Record);
            } finally { instance.ReleaseMutex(); }
        } catch (Exception ex) {
            Record("Fatal exception during startup or UI smoke", ex);
            if (smoke) { Environment.ExitCode = 1; return; }
            throw;
        }
    }
}
