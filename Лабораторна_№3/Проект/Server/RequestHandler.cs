using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using StudentRating.Common;

namespace StudentRating.Server
{
    /// <summary>Стан одного TCP-з'єднання (сесії клієнта).</summary>
    public class Session
    {
        private string login;
        private string role;

        public string Login { get { return login; } set { login = value; } }
        public string Role { get { return role; } set { role = value; } }
        public bool IsAuthorized { get { return role != null; } }
    }

    /// <summary>Обробка команд протоколу (API сервера).</summary>
    public class RequestHandler
    {
        private readonly Database db;
        private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");

        public RequestHandler(Database db)
        {
            this.db = db;
        }

        public Response Handle(Request req, Session session)
        {
            if (req == null || string.IsNullOrEmpty(req.Command))
                return Response.Fail("Порожня команда");
            if (req.Args == null) req.Args = new Dictionary<string, object>();

            string cmd = req.Command.Trim().ToUpperInvariant();
            if (cmd != Commands.Ping && cmd != Commands.Login && !session.IsAuthorized)
                return Response.Fail("Потрібна авторизація (команда LOGIN)");

            bool adminOnly = cmd == Commands.AddStudent || cmd == Commands.UpdateStudent || cmd == Commands.DeleteStudent;
            if (adminOnly && session.Role != "admin")
                return Response.Fail("Недостатньо прав: дія доступна лише адміністратору");

            switch (cmd)
            {
                case Commands.Ping:
                    return Response.Success("PONG " + DateTime.Now.ToString("HH:mm:ss"));

                case Commands.Login:
                {
                    string role = db.CheckUser(req.GetString("login"), req.GetString("password"));
                    if (role == null) return Response.Fail("Невірний логін або пароль");
                    session.Login = req.GetString("login");
                    session.Role = role;
                    return Response.Success(role);
                }

                case Commands.GetGroups:
                    return Response.Success(db.GetGroups());

                case Commands.GetSubjects:
                    return Response.Success(db.GetSubjects());

                case Commands.GetStudents:
                    return Response.Success(db.GetStudents(req.GetInt("groupId", 0)));

                case Commands.AddStudent:
                {
                    Student s = ReadStudent(req);
                    string err = Validate(s);
                    if (err != null) return Response.Fail(err);
                    s.Id = db.AddStudent(s);
                    return Response.Success(s.Id);
                }

                case Commands.UpdateStudent:
                {
                    Student s = ReadStudent(req);
                    if (s.Id <= 0) return Response.Fail("Не вказано id студента");
                    string err = Validate(s);
                    if (err != null) return Response.Fail(err);
                    return db.UpdateStudent(s) ? Response.Success(s.Id) : Response.Fail("Студента не знайдено");
                }

                case Commands.DeleteStudent:
                {
                    int id = req.GetInt("id", 0);
                    return db.DeleteStudent(id) ? Response.Success(id) : Response.Fail("Студента не знайдено");
                }

                case Commands.GetGrades:
                {
                    int id = req.GetInt("studentId", 0);
                    if (id <= 0) return Response.Fail("Не вказано studentId");
                    return Response.Success(db.GetGrades(id));
                }

                case Commands.AddGrade:
                {
                    Grade g = new Grade();
                    g.StudentId = req.GetInt("studentId", 0);
                    g.SubjectId = req.GetInt("subjectId", 0);
                    g.Score = req.GetInt("score", -1);
                    g.Date = DateTime.Today;
                    DateTime d;
                    if (DateTime.TryParse(req.GetString("date"), out d)) g.Date = d;
                    if (g.Score < 0 || g.Score > 100) return Response.Fail("Оцінка має бути в межах 0..100");
                    if (db.GetStudent(g.StudentId) == null) return Response.Fail("Студента не знайдено");
                    if (!db.GetSubjects().Exists(delegate(Subject x) { return x.Id == g.SubjectId; }))
                        return Response.Fail("Дисципліну не знайдено");
                    return Response.Success(db.AddGrade(g));
                }

                case Commands.DeleteGrade:
                {
                    int id = req.GetInt("id", 0);
                    return db.DeleteGrade(id) ? Response.Success(id) : Response.Fail("Оцінку не знайдено");
                }

                case Commands.GetRating:
                    return Response.Success(db.GetRating(req.GetInt("groupId", 0)));

                case Commands.GetTop:
                {
                    int count = req.GetInt("count", 5);
                    if (count <= 0) return Response.Fail("Кількість має бути більшою за 0");
                    double min = req.GetDouble("minRating", 0);
                    List<RatingRow> rating = db.GetRating(req.GetInt("groupId", 0));
                    List<RatingRow> top = new List<RatingRow>();
                    foreach (RatingRow r in rating)
                    {
                        if (top.Count >= count) break;
                        if (r.GradesCount > 0 && r.Rating >= min) top.Add(r);
                    }
                    return Response.Success(top);
                }

                case Commands.Search:
                {
                    string text = req.GetString("text");
                    if (string.IsNullOrEmpty(text) || text.Trim().Length < 2)
                        return Response.Fail("Рядок пошуку має містити щонайменше 2 символи");
                    return Response.Success(db.SearchStudents(text));
                }

                case Commands.GetStats:
                    return Response.Success(db.GetStats());

                default:
                    return Response.Fail("Невідома команда: " + req.Command);
            }
        }

        private static Student ReadStudent(Request req)
        {
            Student s = new Student();
            s.Id = req.GetInt("id", 0);
            s.LastName = (req.GetString("lastName") ?? "").Trim();
            s.FirstName = (req.GetString("firstName") ?? "").Trim();
            s.GroupId = req.GetInt("groupId", 0);
            s.Email = (req.GetString("email") ?? "").Trim();
            return s;
        }

        private string Validate(Student s)
        {
            if (s.LastName.Length == 0) return "Прізвище не може бути порожнім";
            if (s.FirstName.Length == 0) return "Ім'я не може бути порожнім";
            if (!db.GetGroups().Exists(delegate(StudentRating.Common.Group g) { return g.Id == s.GroupId; })) return "Групу не знайдено";
            if (s.Email.Length > 0 && !EmailRegex.IsMatch(s.Email)) return "Некоректний e-mail";
            return null;
        }
    }
}
