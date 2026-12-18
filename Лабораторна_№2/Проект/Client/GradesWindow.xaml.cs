using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using StudentRating.Common;

namespace StudentRating.Client
{
    /// <summary>Вікно перегляду та виставлення оцінок студента.</summary>
    public partial class GradesWindow : Window
    {
        private readonly ServerClient client;
        private readonly GradesModel model = new GradesModel();

        public GradesWindow(ServerClient client, Student student)
        {
            InitializeComponent();
            this.client = client;
            model.Student = student;
            Title = "Оцінки: " + student.FullName;
            DataContext = model;
            try
            {
                model.Subjects = client.GetSubjects();
                if (model.Subjects.Count > 0) model.SelectedSubject = model.Subjects[0];
                Reload();
            }
            catch (Exception ex)
            {
                Message.Text = "Помилка завантаження: " + ex.Message;
            }
        }

        public GradesModel Model { get { return model; } }

        private void Reload()
        {
            List<Grade> grades = client.GetGrades(model.Student.Id);
            model.Grades = new ObservableCollection<Grade>(grades);
            model.Rating = RatingMath.Weighted(grades);
        }

        private void AddGrade_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int score;
                if (model.SelectedSubject == null) throw new FormatException("Оберіть дисципліну");
                if (!int.TryParse(model.ScoreText, out score) || score < 0 || score > 100)
                    throw new FormatException("Оцінка має бути цілим числом від 0 до 100");
                client.AddGrade(model.Student.Id, model.SelectedSubject.Id, score, model.Date);
                Reload();
                Message.Text = "Збережено: " + model.SelectedSubject.Name + " - " + score + " (" + RatingMath.ToEcts(score) + ")";
                model.ScoreText = "";
            }
            catch (FormatException ex) { Message.Text = ex.Message; }
            catch (ServerException ex) { Message.Text = "Сервер відхилив запит: " + ex.Message; }
            catch (Exception ex) { Message.Text = "Помилка: " + ex.Message; }
        }

        private void DeleteGrade_Click(object sender, RoutedEventArgs e)
        {
            Grade g = GradesGrid.SelectedItem as Grade;
            if (g == null) { Message.Text = "Оберіть оцінку в таблиці"; return; }
            try
            {
                client.DeleteGrade(g.Id);
                Reload();
                Message.Text = "Оцінку з дисципліни «" + g.SubjectName + "» видалено";
            }
            catch (Exception ex) { Message.Text = "Помилка: " + ex.Message; }
        }
    }
}
