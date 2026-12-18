using System;
using System.Net.Sockets;
using System.Windows;
using StudentRating.Common;

namespace StudentRating.Client
{
    public partial class LoginWindow : Window
    {
        private readonly LoginModel model = new LoginModel();
        private ServerClient client;

        public LoginWindow()
        {
            InitializeComponent();
            DataContext = model;
            Loaded += delegate { PasswordBox.Focus(); };
        }

        public LoginModel Model { get { return model; } }
        /// <summary>Підключений та авторизований клієнт (після успішного входу).</summary>
        public ServerClient Client { get { return client; } }

        public void SetPassword(string password) { PasswordBox.Password = password; }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            TryLogin();
        }

        public bool TryLogin()
        {
            int port;
            if (!int.TryParse(model.PortText, out port) || port <= 0 || port > 65535)
            {
                model.Status = "Порт має бути числом від 1 до 65535";
                return false;
            }
            model.Busy = true;
            ServerClient c = new ServerClient();
            try
            {
                model.Status = "Підключення до " + model.Host + ":" + port + "...";
                c.Connect(model.Host, port);
                string role = c.Login(model.Login, PasswordBox.Password);
                client = c;
                model.Status = "Успішний вхід, роль: " + role;
                DialogResult = true;
                return true;
            }
            catch (SocketException ex)
            {
                c.Dispose();
                model.Status = "Сервер недоступний: " + ex.Message;
            }
            catch (ServerException ex)
            {
                c.Dispose();
                model.Status = ex.Message;
            }
            catch (Exception ex)
            {
                c.Dispose();
                model.Status = "Помилка: " + ex.Message;
            }
            finally
            {
                model.Busy = false;
            }
            return false;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
