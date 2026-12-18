using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StudentRating.Common;

namespace StudentRating.Client
{
    public partial class MainWindow : Window
    {
        private readonly ServerClient client;
        private readonly MainModel model = new MainModel();
        private bool loading;

        public MainWindow(ServerClient client)
        {
            InitializeComponent();
            this.client = client;
            DataContext = model;
            model.User = "Сервер " + client.Host + ":" + client.Port + "  |  роль: " + client.Role;
            Closed += delegate { client.Dispose(); };
        }

        public MainModel Model { get { return model; } }
        public ServerClient Client { get { return client; } }

        // ---------- завантаження даних ----------

        public void LoadAll()
        {
            try
            {
                loading = true;
                List<Group> groups = client.GetGroups();
                model.Groups = groups;
                ObservableCollection<Group> filter = new ObservableCollection<Group>();
                Group all = new Group();
                all.Id = 0;
                all.Name = "Усі групи";
                filter.Add(all);
                foreach (Group g in groups) filter.Add(g);
                model.GroupFilter = filter;
                if (model.RatingGroup == null) model.RatingGroup = all;
                if (model.StudentsGroup == null) model.StudentsGroup = all;
                if (model.TopGroup == null) model.TopGroup = all;
                loading = false;

                LoadRating();
                LoadStudents();
                model.Stats = client.GetStats();
                model.Status = "Дані оновлено о " + DateTime.Now.ToString("HH:mm:ss");
            }
            catch (Exception ex)
            {
                ShowError("Не вдалося завантажити дані", ex);
            }
            finally
            {
                loading = false;
            }
        }

        private static int GroupId(Group g) { return g == null ? 0 : g.Id; }

        public void LoadRating()
        {
            try
            {
                model.Rating = new ObservableCollection<RatingRow>(client.GetRating(GroupId(model.RatingGroup)));
            }
            catch (Exception ex) { ShowError("Не вдалося отримати рейтинг", ex); }
        }

        public void LoadStudents()
        {
            try
            {
                model.Students = new ObservableCollection<Student>(client.GetStudents(GroupId(model.StudentsGroup)));
            }
            catch (Exception ex) { ShowError("Не вдалося отримати список студентів", ex); }
        }

        public void FindTop()
        {
            try
            {
                int count;
                double min;
                if (!int.TryParse(model.TopCountText, out count) || count <= 0)
                    throw new FormatException("Кількість має бути додатним цілим числом");
                string minText = (model.TopMinRatingText ?? "").Replace(',', '.');
                if (minText.Length == 0) minText = "0";
                if (!double.TryParse(minText, NumberStyles.Float, CultureInfo.InvariantCulture, out min) || min < 0 || min > 100)
                    throw new FormatException("Мінімальний рейтинг - число від 0 до 100");

                List<RatingRow> top = client.GetTop(model.OnlyScholarship ? 1000 : count, GroupId(model.TopGroup), min);
                if (model.OnlyScholarship)
                {
                    top = top.FindAll(delegate(RatingRow r) { return r.Scholarship; });
                    if (top.Count > count) top = top.GetRange(0, count);
                }
                model.Top = new ObservableCollection<RatingRow>(top);
                model.Status = "Знайдено кращих студентів: " + top.Count;
            }
            catch (FormatException ex) { model.Status = ex.Message; ShowWarning(ex.Message); }
            catch (Exception ex) { ShowError("Помилка пошуку кращих", ex); }
        }

        public void Search()
        {
            try
            {
                model.SearchResults = new ObservableCollection<Student>(client.Search(model.SearchText));
                model.Status = "Знайдено студентів: " + model.SearchResults.Count;
            }
            catch (ServerException ex) { model.Status = ex.Message; ShowWarning(ex.Message); }
            catch (Exception ex) { ShowError("Помилка пошуку", ex); }
        }

        // ---------- діалоги ----------

        public StudentDialog CreateStudentDialog(Student s)
        {
            StudentEditModel m = s == null ? new StudentEditModel() : StudentEditModel.From(s, model.Groups);
            if (s == null && model.StudentsGroup != null && model.StudentsGroup.Id > 0)
                foreach (Group g in model.Groups) if (g.Id == model.StudentsGroup.Id) m.Group = g;
            StudentDialog dlg = new StudentDialog(m, model.Groups);
            dlg.Owner = this;
            return dlg;
        }

        private void EditStudent(Student s)
        {
            StudentDialog dlg = CreateStudentDialog(s);
            if (dlg.ShowDialog() != true) return;
            try
            {
                Student result = dlg.Model.ToStudent();
                if (result.Id == 0)
                {
                    int id = client.AddStudent(result);
                    model.Status = "Додано студента " + result.FullName + " (id " + id + ")";
                }
                else
                {
                    client.UpdateStudent(result);
                    model.Status = "Збережено зміни: " + result.FullName;
                }
                LoadAll();
            }
            catch (Exception ex) { ShowError("Не вдалося зберегти студента", ex); }
        }

        public GradesWindow CreateGradesWindow(int studentId)
        {
            Student s = null;
            foreach (Student x in client.GetStudents(0)) if (x.Id == studentId) s = x;
            if (s == null) throw new InvalidOperationException("Студента не знайдено");
            GradesWindow w = new GradesWindow(client, s);
            w.Owner = this;
            return w;
        }

        private void OpenGrades(int studentId)
        {
            try
            {
                CreateGradesWindow(studentId).ShowDialog();
                LoadAll();
            }
            catch (Exception ex) { ShowError("Не вдалося відкрити оцінки", ex); }
        }

        // ---------- обробники подій ----------

        private void Refresh_Click(object sender, RoutedEventArgs e) { LoadAll(); }

        private void RatingGroup_Changed(object sender, SelectionChangedEventArgs e) { if (!loading) LoadRating(); }

        private void StudentsGroup_Changed(object sender, SelectionChangedEventArgs e) { if (!loading) LoadStudents(); }

        private void AddStudent_Click(object sender, RoutedEventArgs e) { EditStudent(null); }

        private void EditStudent_Click(object sender, RoutedEventArgs e)
        {
            if (model.SelectedStudent != null) EditStudent(model.SelectedStudent);
        }

        private void StudentsGrid_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (model.SelectedStudent != null) EditStudent(model.SelectedStudent);
        }

        private void Grades_Click(object sender, RoutedEventArgs e)
        {
            if (model.SelectedStudent != null) OpenGrades(model.SelectedStudent.Id);
        }

        private void RatingGrid_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            RatingRow row = ((DataGrid)sender).SelectedItem as RatingRow;
            if (row != null) OpenGrades(row.StudentId);
        }

        private void SearchGrid_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            Student s = ((DataGrid)sender).SelectedItem as Student;
            if (s != null) OpenGrades(s.Id);
        }

        private void DeleteStudent_Click(object sender, RoutedEventArgs e)
        {
            Student s = model.SelectedStudent;
            if (s == null) return;
            MessageBoxResult answer = MessageBox.Show(this, "Видалити студента " + s.FullName + " разом з усіма оцінками?",
                "Підтвердження", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
            try
            {
                client.DeleteStudent(s.Id);
                model.Status = "Видалено студента " + s.FullName;
                LoadAll();
            }
            catch (Exception ex) { ShowError("Не вдалося видалити студента", ex); }
        }

        private void FindTop_Click(object sender, RoutedEventArgs e) { FindTop(); }

        private void Search_Click(object sender, RoutedEventArgs e) { Search(); }

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ((TextBox)sender).GetBindingExpression(TextBox.TextProperty).UpdateSource();
                Search();
            }
        }

        // ---------- повідомлення ----------

        private bool quiet;
        /// <summary>У режимі знімків екрана повідомлення не показуються.</summary>
        public bool Quiet { get { return quiet; } set { quiet = value; } }

        private void ShowError(string title, Exception ex)
        {
            model.Status = title + ": " + ex.Message;
            if (!quiet) MessageBox.Show(this, title + ":\n" + ex.Message, "Помилка", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private void ShowWarning(string message)
        {
            if (!quiet) MessageBox.Show(this, message, "Увага", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
