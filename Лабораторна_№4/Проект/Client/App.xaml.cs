using System;
using System.Windows;
using System.Windows.Threading;

namespace StudentRating.Client
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            DispatcherUnhandledException += OnUnhandled;

            // Службовий режим: автоматичні знімки вікон для звітів
            if (e.Args.Length >= 2 && e.Args[0] == "--shots")
            {
                new ScreenshotTour(e.Args[1]).Start();
                return;
            }

            LoginWindow login = new LoginWindow();
            if (login.ShowDialog() == true)
            {
                MainWindow main = new MainWindow(login.Client);
                main.Closed += delegate { Shutdown(); };
                main.Show();
                main.LoadAll();
            }
            else
            {
                Shutdown();
            }
        }

        private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show("Непередбачена помилка:\n" + e.Exception.Message, "Помилка",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
