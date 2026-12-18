using System.Collections.Generic;
using System.Windows;
using StudentRating.Common;

namespace StudentRating.Client
{
    /// <summary>Діалогове вікно додавання/редагування студента.</summary>
    public partial class StudentDialog : Window
    {
        private readonly StudentEditModel model;

        public StudentDialog(StudentEditModel model, IList<Group> groups)
        {
            InitializeComponent();
            this.model = model;
            GroupBox.ItemsSource = groups;
            DataContext = model;
        }

        public StudentEditModel Model { get { return model; } }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            if (!model.IsValid)
            {
                ErrorText.Text = "Перевірте поля, виділені червоним: прізвище, ім'я та група обов'язкові, e-mail має бути коректним.";
                return;
            }
            DialogResult = true;
        }
    }
}
