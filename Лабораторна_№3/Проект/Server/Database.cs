using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using StudentRating.Common;

namespace StudentRating.Server
{
    /// <summary>
    /// Доступ до бази даних Microsoft Access (*.accdb) через провайдер ACE OLEDB.
    /// Таблиці: Groups, Subjects, Students, Grades, Users.
    /// </summary>
    public class Database
    {
        private readonly string path;
        private readonly string connectionString;
        private readonly object sync = new object();

        public Database(string path)
        {
            this.path = Path.GetFullPath(path);
            connectionString = "Provider=Microsoft.ACE.OLEDB.12.0;Data Source=" + this.path + ";";
        }

        public string FilePath { get { return path; } }

        private OleDbConnection Open()
        {
            OleDbConnection c = new OleDbConnection(connectionString);
            c.Open();
            return c;
        }

        // ---------- створення та початкове заповнення ----------

        public bool EnsureCreated()
        {
            if (File.Exists(path)) return false;
            Type catalogType = Type.GetTypeFromProgID("ADOX.Catalog");
            if (catalogType == null) throw new InvalidOperationException("ADOX не встановлено");
            object catalog = Activator.CreateInstance(catalogType);
            catalogType.InvokeMember("Create", BindingFlags.InvokeMethod, null, catalog, new object[] { connectionString });
            object conn = catalogType.InvokeMember("ActiveConnection", BindingFlags.GetProperty, null, catalog, null);
            if (conn != null) conn.GetType().InvokeMember("Close", BindingFlags.InvokeMethod, null, conn, null);

            using (OleDbConnection c = Open())
            {
                Exec(c, "CREATE TABLE Groups (Id AUTOINCREMENT PRIMARY KEY, Name TEXT(20) NOT NULL)");
                Exec(c, "CREATE TABLE Subjects (Id AUTOINCREMENT PRIMARY KEY, Name TEXT(100) NOT NULL, Credits DOUBLE NOT NULL)");
                Exec(c, "CREATE TABLE Students (Id AUTOINCREMENT PRIMARY KEY, LastName TEXT(50) NOT NULL, FirstName TEXT(50) NOT NULL, GroupId INTEGER NOT NULL, Email TEXT(100))");
                Exec(c, "CREATE TABLE Grades (Id AUTOINCREMENT PRIMARY KEY, StudentId INTEGER NOT NULL, SubjectId INTEGER NOT NULL, Score INTEGER NOT NULL, GradeDate DATETIME NOT NULL)");
                Exec(c, "CREATE TABLE Users (Login TEXT(30) PRIMARY KEY, PasswordHash TEXT(64) NOT NULL, Role TEXT(20) NOT NULL)");
            }
            return true;
        }

        public void Seed()
        {
            string[] groups = { "КІ-301", "КІ-302", "КІ-303" };
            string[][] subjects = {
                new[] { "Інженерія програмного забезпечення", "5" },
                new[] { "Архітектура комп'ютерів", "6" },
                new[] { "Системне програмування", "5" },
                new[] { "Паралельні та розподілені обчислення", "4" },
                new[] { "Кросплатформні засоби програмування", "4" },
                new[] { "Периферійні пристрої", "3" }
            };
            string[][] students = {
                new[] { "Бондар", "Олена", "0" }, new[] { "Гнатюк", "Тарас", "0" }, new[] { "Дмитренко", "Ірина", "0" },
                new[] { "Костенко", "Михайло", "0" }, new[] { "Лисенко", "Софія", "0" }, new[] { "Мельник", "Остап", "0" },
                new[] { "Андрушко", "Андрій", "1" }, new[] { "Білик", "Марта", "1" }, new[] { "Вовк", "Денис", "1" },
                new[] { "Гордієнко", "Юлія", "1" }, new[] { "Задорожний", "Петро", "1" }, new[] { "Кравчук", "Анна", "1" },
                new[] { "Олійник", "Богдан", "2" }, new[] { "Пономаренко", "Дарина", "2" }, new[] { "Романюк", "Віктор", "2" },
                new[] { "Савчук", "Катерина", "2" }, new[] { "Ткаченко", "Ігор", "2" }, new[] { "Шевчук", "Наталія", "2" }
            };
            string[] translit = {
                "bondar", "hnatiuk", "dmytrenko", "kostenko", "lysenko", "melnyk",
                "andrushko", "bilyk", "vovk", "hordiienko", "zadorozhnyi", "kravchuk",
                "oliinyk", "ponomarenko", "romaniuk", "savchuk", "tkachenko", "shevchuk"
            };

            List<int> groupIds = new List<int>();
            foreach (string g in groups)
            {
                Group gr = new Group();
                gr.Name = g;
                groupIds.Add(AddGroup(gr));
            }
            List<int> subjectIds = new List<int>();
            foreach (string[] s in subjects)
            {
                Subject sub = new Subject();
                sub.Name = s[0];
                sub.Credits = double.Parse(s[1]);
                subjectIds.Add(AddSubject(sub));
            }

            Random rnd = new Random(2026);
            for (int i = 0; i < students.Length; i++)
            {
                Student st = new Student();
                st.LastName = students[i][0];
                st.FirstName = students[i][1];
                st.GroupId = groupIds[int.Parse(students[i][2])];
                st.Email = translit[i] + "@example.edu.ua";
                int sid = AddStudent(st);
                int baseLevel = 55 + rnd.Next(40);
                foreach (int subId in subjectIds)
                {
                    Grade g = new Grade();
                    g.StudentId = sid;
                    g.SubjectId = subId;
                    g.Score = Math.Max(30, Math.Min(100, baseLevel + rnd.Next(-12, 13)));
                    g.Date = new DateTime(2026, 12, 1).AddDays(rnd.Next(0, 17));
                    AddGrade(g);
                }
            }
            AddUser("admin", "admin123", "admin");
            AddUser("teacher", "teacher", "teacher");
        }

        // ---------- користувачі ----------

        public static string Hash(string password)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(password ?? ""));
                StringBuilder sb = new StringBuilder();
                foreach (byte b in bytes) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        public void AddUser(string login, string password, string role)
        {
            lock (sync)
            using (OleDbConnection c = Open())
                Exec(c, "INSERT INTO Users (Login, PasswordHash, Role) VALUES (?, ?, ?)", login, Hash(password), role);
        }

        /// <summary>Повертає роль користувача або null, якщо логін/пароль невірні.</summary>
        public string CheckUser(string login, string password)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            using (OleDbCommand cmd = Cmd(c, "SELECT Role FROM Users WHERE Login = ? AND PasswordHash = ?", login ?? "", Hash(password)))
            {
                object r = cmd.ExecuteScalar();
                return r == null || r == DBNull.Value ? null : (string)r;
            }
        }

        // ---------- групи та дисципліни ----------

        public int AddGroup(Group g)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                Exec(c, "INSERT INTO Groups (Name) VALUES (?)", g.Name);
                return LastId(c);
            }
        }

        public List<Group> GetGroups()
        {
            List<Group> list = new List<Group>();
            lock (sync)
            using (OleDbConnection c = Open())
            using (OleDbCommand cmd = Cmd(c, "SELECT Id, Name FROM Groups ORDER BY Name"))
            using (OleDbDataReader r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Group g = new Group();
                    g.Id = Convert.ToInt32(r["Id"]);
                    g.Name = (string)r["Name"];
                    list.Add(g);
                }
            return list;
        }

        public int AddSubject(Subject s)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                Exec(c, "INSERT INTO Subjects (Name, Credits) VALUES (?, ?)", s.Name, s.Credits);
                return LastId(c);
            }
        }

        public List<Subject> GetSubjects()
        {
            List<Subject> list = new List<Subject>();
            lock (sync)
            using (OleDbConnection c = Open())
            using (OleDbCommand cmd = Cmd(c, "SELECT Id, Name, Credits FROM Subjects ORDER BY Name"))
            using (OleDbDataReader r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Subject s = new Subject();
                    s.Id = Convert.ToInt32(r["Id"]);
                    s.Name = (string)r["Name"];
                    s.Credits = Convert.ToDouble(r["Credits"]);
                    list.Add(s);
                }
            return list;
        }

        // ---------- студенти ----------

        private const string StudentSelect =
            "SELECT s.Id, s.LastName, s.FirstName, s.GroupId, s.Email, g.Name AS GroupName " +
            "FROM Students AS s INNER JOIN Groups AS g ON s.GroupId = g.Id";

        public List<Student> GetStudents(int groupId)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                OleDbCommand cmd = groupId > 0
                    ? Cmd(c, StudentSelect + " WHERE s.GroupId = ? ORDER BY s.LastName, s.FirstName", groupId)
                    : Cmd(c, StudentSelect + " ORDER BY s.LastName, s.FirstName");
                using (cmd) return ReadStudents(cmd);
            }
        }

        public Student GetStudent(int id)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            using (OleDbCommand cmd = Cmd(c, StudentSelect + " WHERE s.Id = ?", id))
            {
                List<Student> l = ReadStudents(cmd);
                return l.Count > 0 ? l[0] : null;
            }
        }

        public List<Student> SearchStudents(string text)
        {
            string like = "%" + (text ?? "").Trim() + "%";
            lock (sync)
            using (OleDbConnection c = Open())
            using (OleDbCommand cmd = Cmd(c, StudentSelect +
                " WHERE s.LastName LIKE ? OR s.FirstName LIKE ? OR s.Email LIKE ? OR g.Name LIKE ? ORDER BY s.LastName",
                like, like, like, like))
                return ReadStudents(cmd);
        }

        private static List<Student> ReadStudents(OleDbCommand cmd)
        {
            List<Student> list = new List<Student>();
            using (OleDbDataReader r = cmd.ExecuteReader())
                while (r.Read())
                {
                    Student s = new Student();
                    s.Id = Convert.ToInt32(r["Id"]);
                    s.LastName = (string)r["LastName"];
                    s.FirstName = (string)r["FirstName"];
                    s.GroupId = Convert.ToInt32(r["GroupId"]);
                    s.GroupName = (string)r["GroupName"];
                    s.Email = r["Email"] == DBNull.Value ? "" : (string)r["Email"];
                    list.Add(s);
                }
            return list;
        }

        public int AddStudent(Student s)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                Exec(c, "INSERT INTO Students (LastName, FirstName, GroupId, Email) VALUES (?, ?, ?, ?)",
                    s.LastName, s.FirstName, s.GroupId, s.Email ?? "");
                return LastId(c);
            }
        }

        public bool UpdateStudent(Student s)
        {
            lock (sync)
            using (OleDbConnection c = Open())
                return Exec(c, "UPDATE Students SET LastName = ?, FirstName = ?, GroupId = ?, Email = ? WHERE Id = ?",
                    s.LastName, s.FirstName, s.GroupId, s.Email ?? "", s.Id) > 0;
        }

        public bool DeleteStudent(int id)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                Exec(c, "DELETE FROM Grades WHERE StudentId = ?", id);
                return Exec(c, "DELETE FROM Students WHERE Id = ?", id) > 0;
            }
        }

        // ---------- оцінки ----------

        private const string GradeSelect =
            "SELECT gr.Id, gr.StudentId, gr.SubjectId, gr.Score, gr.GradeDate, sb.Name AS SubjectName, sb.Credits " +
            "FROM Grades AS gr INNER JOIN Subjects AS sb ON gr.SubjectId = sb.Id";

        public List<Grade> GetGrades(int studentId)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                OleDbCommand cmd = studentId > 0
                    ? Cmd(c, GradeSelect + " WHERE gr.StudentId = ? ORDER BY sb.Name", studentId)
                    : Cmd(c, GradeSelect);
                using (cmd)
                {
                    List<Grade> list = new List<Grade>();
                    using (OleDbDataReader r = cmd.ExecuteReader())
                        while (r.Read())
                        {
                            Grade g = new Grade();
                            g.Id = Convert.ToInt32(r["Id"]);
                            g.StudentId = Convert.ToInt32(r["StudentId"]);
                            g.SubjectId = Convert.ToInt32(r["SubjectId"]);
                            g.Score = Convert.ToInt32(r["Score"]);
                            g.Date = Convert.ToDateTime(r["GradeDate"]);
                            g.SubjectName = (string)r["SubjectName"];
                            g.Credits = Convert.ToDouble(r["Credits"]);
                            list.Add(g);
                        }
                    return list;
                }
            }
        }

        /// <summary>Додає оцінку; якщо з цієї дисципліни вже є оцінка - замінює її.</summary>
        public int AddGrade(Grade g)
        {
            lock (sync)
            using (OleDbConnection c = Open())
            {
                Exec(c, "DELETE FROM Grades WHERE StudentId = ? AND SubjectId = ?", g.StudentId, g.SubjectId);
                Exec(c, "INSERT INTO Grades (StudentId, SubjectId, Score, GradeDate) VALUES (?, ?, ?, ?)",
                    g.StudentId, g.SubjectId, g.Score, g.Date.Date);
                return LastId(c);
            }
        }

        public bool DeleteGrade(int id)
        {
            lock (sync)
            using (OleDbConnection c = Open())
                return Exec(c, "DELETE FROM Grades WHERE Id = ?", id) > 0;
        }

        // ---------- рейтинг ----------

        public List<RatingRow> GetRating(int groupId)
        {
            List<Student> students = GetStudents(groupId);
            List<Grade> all = GetGrades(0);
            Dictionary<int, List<Grade>> byStudent = new Dictionary<int, List<Grade>>();
            foreach (Grade g in all)
            {
                List<Grade> l;
                if (!byStudent.TryGetValue(g.StudentId, out l)) { l = new List<Grade>(); byStudent[g.StudentId] = l; }
                l.Add(g);
            }

            List<RatingRow> rows = new List<RatingRow>();
            foreach (Student s in students)
            {
                List<Grade> l;
                if (!byStudent.TryGetValue(s.Id, out l)) l = new List<Grade>();
                RatingRow row = new RatingRow();
                row.StudentId = s.Id;
                row.FullName = s.FullName;
                row.GroupName = s.GroupName;
                row.Rating = RatingMath.Weighted(l);
                row.GradesCount = l.Count;
                int min = l.Count == 0 ? 0 : 100;
                foreach (Grade g in l) if (g.Score < min) min = g.Score;
                row.MinScore = min;
                rows.Add(row);
            }
            rows.Sort(delegate(RatingRow a, RatingRow b)
            {
                int cmp = b.Rating.CompareTo(a.Rating);
                return cmp != 0 ? cmp : string.Compare(a.FullName, b.FullName, StringComparison.CurrentCulture);
            });
            for (int i = 0; i < rows.Count; i++) rows[i].Place = i + 1;
            return rows;
        }

        public Stats GetStats()
        {
            List<RatingRow> rating = GetRating(0);
            Stats st = new Stats();
            st.Students = rating.Count;
            st.Groups = GetGroups().Count;
            st.Subjects = GetSubjects().Count;
            st.Grades = GetGrades(0).Count;
            double sum = 0; int n = 0;
            foreach (RatingRow r in rating) if (r.GradesCount > 0) { sum += r.Rating; n++; }
            st.AverageRating = n == 0 ? 0 : Math.Round(sum / n, 2);
            return st;
        }

        // ---------- службові ----------

        private static OleDbCommand Cmd(OleDbConnection c, string sql, params object[] args)
        {
            OleDbCommand cmd = new OleDbCommand(sql, c);
            foreach (object a in args)
            {
                OleDbParameter p = cmd.CreateParameter();
                if (a is DateTime) { p.OleDbType = OleDbType.Date; }
                p.Value = a ?? DBNull.Value;
                cmd.Parameters.Add(p);
            }
            return cmd;
        }

        private static int Exec(OleDbConnection c, string sql, params object[] args)
        {
            using (OleDbCommand cmd = Cmd(c, sql, args)) return cmd.ExecuteNonQuery();
        }

        private static int LastId(OleDbConnection c)
        {
            using (OleDbCommand cmd = new OleDbCommand("SELECT @@IDENTITY", c))
                return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }
}
