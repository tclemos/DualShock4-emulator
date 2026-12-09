using System;
using System.Threading;
using System.Windows;

namespace DS4EmulatorConfig
{
    public static class Program
    {
        [STAThread]
        public static int Main()
        {
            using (var mutex = new Mutex(true, "Local\\DS4EmulatorConfigApp", out bool first))
            {
                if (!first)
                {
                    MessageBox.Show("O DS4 Emulator já está aberto.", "DS4 Emulator", MessageBoxButton.OK, MessageBoxImage.Information);
                    return 0;
                }

                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri("pack://application:,,,/DS4Emulator;component/Theme.xaml")
                });
                app.DispatcherUnhandledException += (s, e) =>
                {
                    MessageBox.Show(e.Exception.ToString(), "DS4 Emulator: erro", MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Handled = true;
                };
                AppDomain.CurrentDomain.ProcessExit += (s, e) => EngineHost.RestoreSystemCursors();

                var window = new MainWindow();
                app.MainWindow = window;
                window.Show();
                return app.Run();
            }
        }
    }
}
