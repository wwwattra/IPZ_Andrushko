using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using StudentRating.Common;
using Drawing = System.Drawing;

namespace StudentRating.Client
{
    /// <summary>
    /// Службовий режим (Client.exe --shots папка): проходить основні сценарії роботи
    /// і зберігає знімки вікон у PNG для звітів з лабораторних робіт.
    /// </summary>
    public class ScreenshotTour
    {
        private readonly string dir;
        private readonly List<Action> steps = new List<Action>();
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private int index;
        private ServerClient client;
        private LoginWindow login;
        private MainWindow main;
        private Window dialog;
        private int newStudentId;
        private string log = "";

        public ScreenshotTour(string dir)
        {
            this.dir = dir;
            Directory.CreateDirectory(dir);
            timer.Interval = TimeSpan.FromMilliseconds(900);
            timer.Tick += Tick;
            Build();
        }

        public void Start() { timer.Start(); }

        private void Tick(object sender, EventArgs e)
        {
            if (index >= steps.Count)
            {
                timer.Stop();
                File.WriteAllText(Path.Combine(dir, "shots.log"), log);
                Application.Current.Shutdown();
                return;
            }
            try { steps[index](); }
            catch (Exception ex) { log += "Крок " + index + ": " + ex + "\n"; }
            index++;
        }

        private void Build()
        {
            steps.Add(delegate
            {
                login = new LoginWindow();
                login.SetPassword("admin123");
                login.Model.Status = "Введіть адресу сервера та облікові дані";
                login.Show();
            });
            steps.Add(delegate { Capture(login, "01_login.png"); });
            steps.Add(delegate
            {
                client = new ServerClient();
                client.Connect("127.0.0.1", 8888);
                client.Login("admin", "admin123");
                login.Close();
                main = new MainWindow(client);
                main.Quiet = true;
                main.Show();
                main.LoadAll();
            });
            steps.Add(delegate { Capture(main, "02_rating.png"); });
            steps.Add(delegate
            {
                main.Model.RatingGroup = Find(main.Model.GroupFilter, "КІ-302");
                main.LoadRating();
            });
            steps.Add(delegate { Capture(main, "03_rating_group.png"); });
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 1;
                foreach (Student s in main.Model.Students) if (s.LastName == "Андрушко") main.Model.SelectedStudent = s;
            });
            steps.Add(delegate { Capture(main, "04_students.png"); });
            steps.Add(delegate
            {
                StudentDialog d = main.CreateStudentDialog(null);
                d.Model.LastName = "";
                d.Model.FirstName = "Степан";
                d.Model.Email = "stepan@";
                d.Model.Group = main.Model.Groups[1];
                d.ErrorText.Text = "Перевірте поля, виділені червоним: прізвище, ім'я та група обов'язкові, e-mail має бути коректним.";
                dialog = d;
                d.Show();
            });
            steps.Add(delegate { Capture(dialog, "05_student_validation.png"); dialog.Close(); });
            steps.Add(delegate
            {
                int id = 0;
                foreach (Student s in main.Model.Students) if (s.LastName == "Андрушко") id = s.Id;
                dialog = main.CreateGradesWindow(id);
                dialog.Show();
            });
            steps.Add(delegate { Capture(dialog, "06_grades.png"); dialog.Close(); });
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 2;
                main.Model.TopCountText = "5";
                main.Model.TopMinRatingText = "70";
                main.FindTop();
            });
            steps.Add(delegate { Capture(main, "07_top.png"); });
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 3;
                main.Model.SearchText = "ко";
                main.Search();
            });
            steps.Add(delegate { Capture(main, "08_search.png"); });

            // ---- демонстрація повного сценарію (ЛР 4) ----
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 1;
                main.Model.StudentsGroup = Find(main.Model.GroupFilter, "КІ-302");
                main.LoadStudents();
                StudentDialog d = main.CreateStudentDialog(null);
                d.Model.LastName = "Новенко";
                d.Model.FirstName = "Степан";
                d.Model.Email = "novenko@example.edu.ua";
                dialog = d;
                d.Show();
            });
            steps.Add(delegate { Capture(dialog, "09_add_student.png"); });
            steps.Add(delegate
            {
                StudentDialog d = (StudentDialog)dialog;
                newStudentId = client.AddStudent(d.Model.ToStudent());
                d.Close();
                main.LoadAll();
                foreach (Student s in main.Model.Students) if (s.Id == newStudentId) main.Model.SelectedStudent = s;
            });
            steps.Add(delegate { Capture(main, "10_student_added.png"); });
            steps.Add(delegate
            {
                GradesWindow w = main.CreateGradesWindow(newStudentId);
                int[] scores = { 96, 91, 94, 88, 99, 93 };
                int i = 0;
                foreach (Subject s in client.GetSubjects()) client.AddGrade(newStudentId, s.Id, scores[i++ % scores.Length], DateTime.Today);
                dialog = w;
                w.Show();
            });
            steps.Add(delegate
            {
                GradesWindow w = (GradesWindow)dialog;
                w.Close();
                dialog = main.CreateGradesWindow(newStudentId);
                ((GradesWindow)dialog).Message.Text = "Збережено: Системне програмування - 93 (A)";
                dialog.Show();
            });
            steps.Add(delegate { Capture(dialog, "11_grades_added.png"); dialog.Close(); });
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 0;
                main.LoadAll();
                main.Model.RatingGroup = Find(main.Model.GroupFilter, "Усі групи");
                main.LoadRating();
            });
            steps.Add(delegate { Capture(main, "12_rating_after.png"); });
            steps.Add(delegate
            {
                main.Tabs.SelectedIndex = 2;
                main.Model.TopCountText = "3";
                main.Model.TopMinRatingText = "75";
                main.Model.OnlyScholarship = true;
                main.Model.TopGroup = Find(main.Model.GroupFilter, "КІ-302");
                main.FindTop();
            });
            steps.Add(delegate { Capture(main, "13_top_after.png"); });
            steps.Add(delegate
            {
                // повертаємо БД у початковий стан
                client.DeleteStudent(newStudentId);
                main.Close();
            });
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out RECT value, int size);

        private static Group Find(IEnumerable<Group> groups, string name)
        {
            foreach (Group g in groups) if (g.Name == name) return g;
            return null;
        }

        /// <summary>Знімок вікна разом із рамкою та заголовком.</summary>
        private void Capture(Window w, string file)
        {
            w.Topmost = true;
            w.Activate();
            w.UpdateLayout();
            Matrix m = PresentationSource.FromVisual(w).CompositionTarget.TransformToDevice;
            int x = (int)Math.Round(w.Left * m.M11);
            int y = (int)Math.Round(w.Top * m.M22);
            int width = (int)Math.Round(w.ActualWidth * m.M11);
            int height = (int)Math.Round(w.ActualHeight * m.M22);
            // точні межі видимої рамки (без невидимих країв для зміни розміру)
            RECT r;
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(w).Handle;
            if (DwmGetWindowAttribute(hwnd, 9, out r, System.Runtime.InteropServices.Marshal.SizeOf(typeof(RECT))) == 0)
            {
                x = r.Left; y = r.Top; width = r.Right - r.Left; height = r.Bottom - r.Top;
            }
            using (Drawing.Bitmap bmp = new Drawing.Bitmap(width, height))
            {
                using (Drawing.Graphics g = Drawing.Graphics.FromImage(bmp))
                    g.CopyFromScreen(x, y, 0, 0, new Drawing.Size(width, height));
                bmp.Save(Path.Combine(dir, file), Drawing.Imaging.ImageFormat.Png);
            }
            w.Topmost = false;
            log += "OK " + file + "\n";
        }
    }
}
