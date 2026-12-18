using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using StudentRating.Common;

namespace StudentRating.Tests
{
    /// <summary>Тестова процедура: номер, назва, очікуваний результат, дія.</summary>
    public class TestCase
    {
        private string name;
        private string expected;
        private Func<string> body;

        public string Name { get { return name; } set { name = value; } }
        public string Expected { get { return expected; } set { expected = value; } }
        public Func<string> Body { get { return body; } set { body = value; } }
    }

    public class TestFailed : Exception
    {
        public TestFailed(string m) : base(m) { }
    }

    /// <summary>
    /// Інтеграційні тести системи: працюють з реальним сервером по TCP.
    /// Запуск: Tests.exe [host] [port] [файл_звіту.html]
    /// </summary>
    public static class Program
    {
        private static string host = "127.0.0.1";
        private static int port = 8888;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            if (args.Length > 0) host = args[0];
            if (args.Length > 1) port = int.Parse(args[1]);
            string report = args.Length > 2 ? args[2] : "tests_result.html";

            ServerClient anon = Connect();
            ServerClient c = Connect();
            int newId = 0;
            List<TestCase> tests = new List<TestCase>();

            Add(tests, "Перевірка зв'язку (PING)", "Сервер відповідає рядком PONG", delegate
            {
                string r = anon.Ping();
                Check(r.StartsWith("PONG"), "отримано: " + r);
                return r;
            });
            Add(tests, "Запит без авторизації", "Сервер відмовляє: потрібна авторизація", delegate
            {
                return ExpectError(delegate { anon.GetGroups(); }, "авторизац");
            });
            Add(tests, "Вхід з невірним паролем", "Помилка «Невірний логін або пароль»", delegate
            {
                return ExpectError(delegate { anon.Login("admin", "wrong"); }, "Невірний");
            });
            Add(tests, "Вхід адміністратора", "Роль admin", delegate
            {
                string role = c.Login("admin", "admin123");
                Check(role == "admin", "роль: " + role);
                return "роль = " + role;
            });
            Add(tests, "Отримання списку груп", "3 групи (КІ-301..КІ-303)", delegate
            {
                List<Group> g = c.GetGroups();
                Check(g.Count == 3, "груп: " + g.Count);
                return string.Join(", ", g.ConvertAll(delegate(Group x) { return x.Name; }).ToArray());
            });
            Add(tests, "Отримання дисциплін", "6 дисциплін, кредити > 0", delegate
            {
                List<Subject> s = c.GetSubjects();
                Check(s.Count == 6, "дисциплін: " + s.Count);
                foreach (Subject x in s) Check(x.Credits > 0, "кредити " + x.Name);
                return s.Count + " дисциплін";
            });
            Add(tests, "Додавання студента", "Студент отримує id і з'являється у списку групи", delegate
            {
                Group g = c.GetGroups()[1];
                Student s = new Student();
                s.LastName = "Тестовий"; s.FirstName = "Студент"; s.GroupId = g.Id; s.Email = "test@example.edu.ua";
                newId = c.AddStudent(s);
                Check(newId > 0, "id = " + newId);
                Check(c.GetStudents(g.Id).Exists(delegate(Student x) { return x.Id == newId; }), "немає у списку");
                return "id = " + newId + ", група " + g.Name;
            });
            Add(tests, "Додавання студента з порожнім прізвищем", "Помилка валідації", delegate
            {
                Student s = new Student();
                s.LastName = " "; s.FirstName = "Ім'я"; s.GroupId = c.GetGroups()[0].Id; s.Email = "";
                return ExpectError(delegate { c.AddStudent(s); }, "Прізвище");
            });
            Add(tests, "Додавання студента з некоректним e-mail", "Помилка «Некоректний e-mail»", delegate
            {
                Student s = new Student();
                s.LastName = "А"; s.FirstName = "Б"; s.GroupId = c.GetGroups()[0].Id; s.Email = "not-an-email";
                return ExpectError(delegate { c.AddStudent(s); }, "e-mail");
            });
            Add(tests, "Виставлення оцінок і розрахунок рейтингу", "Оцінки 95 з усіх дисциплін дають рейтинг 95", delegate
            {
                foreach (Subject s in c.GetSubjects()) c.AddGrade(newId, s.Id, 95, DateTime.Today);
                RatingRow row = c.GetRating(0).Find(delegate(RatingRow r) { return r.StudentId == newId; });
                Check(row != null && Math.Abs(row.Rating - 95) < 0.001, "рейтинг: " + (row == null ? "-" : row.Rating.ToString()));
                return "рейтинг = " + row.Rating + ", ECTS " + row.Ects + ", місце " + row.Place;
            });
            Add(tests, "Оцінка поза межами 0..100", "Помилка валідації оцінки", delegate
            {
                int subj = c.GetSubjects()[0].Id;
                return ExpectError(delegate { c.AddGrade(newId, subj, 150, DateTime.Today); }, "0..100");
            });
            Add(tests, "Повторна оцінка з тієї ж дисципліни", "Стара оцінка замінюється, кількість не зростає", delegate
            {
                int subj = c.GetSubjects()[0].Id;
                c.AddGrade(newId, subj, 80, DateTime.Today);
                List<Grade> g = c.GetGrades(newId);
                Check(g.Count == 6, "оцінок: " + g.Count);
                Check(g.Find(delegate(Grade x) { return x.SubjectId == subj; }).Score == 80, "оцінку не замінено");
                return "оцінок = " + g.Count + ", нова оцінка = 80";
            });
            Add(tests, "Сортування рейтингу", "Рейтинг за спаданням, місця 1..N", delegate
            {
                List<RatingRow> r = c.GetRating(0);
                for (int i = 0; i < r.Count; i++)
                {
                    Check(r[i].Place == i + 1, "місце " + r[i].Place);
                    if (i > 0) Check(r[i - 1].Rating >= r[i].Rating, "порушено порядок");
                }
                return r.Count + " студентів, лідер: " + r[0].FullName + " (" + r[0].Rating + ")";
            });
            Add(tests, "Пошук кращих (TOP-3)", "3 записи, перший збігається з лідером рейтингу", delegate
            {
                List<RatingRow> top = c.GetTop(3, 0, 0);
                Check(top.Count == 3, "записів: " + top.Count);
                Check(top[0].StudentId == c.GetRating(0)[0].StudentId, "лідер не збігається");
                return string.Join("; ", top.ConvertAll(delegate(RatingRow x) { return x.FullName + " " + x.Rating; }).ToArray());
            });
            Add(tests, "Пошук кращих з порогом рейтингу 90", "Усі знайдені мають рейтинг >= 90", delegate
            {
                List<RatingRow> top = c.GetTop(100, 0, 90);
                foreach (RatingRow r in top) Check(r.Rating >= 90, r.FullName + " " + r.Rating);
                return "знайдено " + top.Count;
            });
            Add(tests, "Пошук студента за прізвищем", "Знайдено доданого студента «Тестовий»", delegate
            {
                List<Student> s = c.Search("Тестов");
                Check(s.Exists(delegate(Student x) { return x.Id == newId; }), "не знайдено");
                return "знайдено " + s.Count;
            });
            Add(tests, "Пошук з 1 символом", "Помилка: щонайменше 2 символи", delegate
            {
                return ExpectError(delegate { c.Search("А"); }, "2 символи");
            });
            Add(tests, "Редагування студента (переведення в іншу групу)", "Група студента змінилась", delegate
            {
                Group g = c.GetGroups()[2];
                Student s = c.GetStudents(0).Find(delegate(Student x) { return x.Id == newId; });
                s.GroupId = g.Id;
                c.UpdateStudent(s);
                Student after = c.GetStudents(g.Id).Find(delegate(Student x) { return x.Id == newId; });
                Check(after != null, "студента немає в новій групі");
                return "нова група: " + after.GroupName;
            });
            Add(tests, "Одночасна робота двох клієнтів", "Обидва клієнти отримують однакову статистику", delegate
            {
                ServerClient c2 = Connect();
                c2.Login("teacher", "teacher");
                Stats a = null, b = null;
                Thread t = new Thread(delegate() { b = c2.GetStats(); });
                t.Start();
                a = c.GetStats();
                t.Join();
                c2.Dispose();
                Check(a.Students == b.Students && a.Grades == b.Grades, "розбіжність");
                return "студентів " + a.Students + ", оцінок " + a.Grades + ", середній рейтинг " + a.AverageRating;
            });
            Add(tests, "Видалення студента", "Студент і його оцінки зникають з рейтингу", delegate
            {
                c.DeleteStudent(newId);
                Check(!c.GetRating(0).Exists(delegate(RatingRow r) { return r.StudentId == newId; }), "залишився в рейтингу");
                return "id " + newId + " видалено";
            });
            Add(tests, "Додавання студента викладачем", "Відмова: дія лише для адміністратора", delegate
            {
                using (ServerClient t = Connect())
                {
                    t.Login("teacher", "teacher");
                    Student s = new Student();
                    s.LastName = "А"; s.FirstName = "Б"; s.GroupId = t.GetGroups()[0].Id; s.Email = "";
                    return ExpectError(delegate { t.AddStudent(s); }, "Недостатньо прав");
                }
            });
            Add(tests, "Невідома команда", "Помилка «Невідома команда»", delegate
            {
                return ExpectError(delegate { c.Call(new Request("DROP_ALL")); }, "Невідома");
            });

            int passed = 0;
            StringBuilder html = new StringBuilder();
            Console.WriteLine("Тестування системи моніторингу рейтингу студентів, сервер " + host + ":" + port);
            Console.WriteLine(new string('-', 90));
            for (int i = 0; i < tests.Count; i++)
            {
                TestCase t = tests[i];
                string result;
                bool ok;
                try { result = t.Body(); ok = true; }
                catch (Exception ex) { result = ex.Message; ok = false; }
                if (ok) passed++;
                Console.WriteLine(string.Format("T{0:00} [{1}] {2} -> {3}", i + 1, ok ? "PASS" : "FAIL", t.Name, result));
                html.AppendFormat("<tr><td>T{0:00}</td><td>{1}</td><td>{2}</td><td>{3}</td><td class=\"{4}\">{5}</td></tr>\n",
                    i + 1, Esc(t.Name), Esc(t.Expected), Esc(result), ok ? "pass" : "fail", ok ? "Пройдено" : "Не пройдено");
            }
            Console.WriteLine(new string('-', 90));
            Console.WriteLine("Пройдено " + passed + " з " + tests.Count);
            File.WriteAllText(report, html.ToString(), new UTF8Encoding(false));
            anon.Dispose();
            c.Dispose();
            return passed == tests.Count ? 0 : 1;
        }

        private static ServerClient Connect()
        {
            ServerClient c = new ServerClient();
            c.Connect(host, port);
            return c;
        }

        private static void Add(List<TestCase> list, string name, string expected, Func<string> body)
        {
            TestCase t = new TestCase();
            t.Name = name; t.Expected = expected; t.Body = body;
            list.Add(t);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new TestFailed("Перевірку не пройдено: " + message);
        }

        private static string ExpectError(Action action, string fragment)
        {
            try { action(); }
            catch (ServerException ex)
            {
                Check(ex.Message.Contains(fragment), "інша помилка: " + ex.Message);
                return "помилка: " + ex.Message;
            }
            throw new TestFailed("Очікувалась помилка, але її не було");
        }

        private static string Esc(string s)
        {
            return (s ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}
