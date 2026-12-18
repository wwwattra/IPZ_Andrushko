using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.RegularExpressions;
using StudentRating.Common;
using Group = StudentRating.Common.Group;

namespace StudentRating.Client
{
    /// <summary>Базовий клас для Data binding: сповіщає UI про зміну властивостей.</summary>
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void OnPropertyChanged(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }

        protected bool Set<T>(ref T field, T value, string name)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(name);
            return true;
        }
    }

    /// <summary>Дані вікна входу.</summary>
    public class LoginModel : ObservableObject
    {
        private string host = "127.0.0.1";
        private string portText = "8888";
        private string login = "admin";
        private string status = "Введіть адресу сервера та облікові дані";
        private bool busy;

        public string Host { get { return host; } set { Set(ref host, value, "Host"); } }
        public string PortText { get { return portText; } set { Set(ref portText, value, "PortText"); } }
        public string Login { get { return login; } set { Set(ref login, value, "Login"); } }
        public string Status { get { return status; } set { Set(ref status, value, "Status"); } }
        public bool Busy { get { return busy; } set { Set(ref busy, value, "Busy"); OnPropertyChanged("NotBusy"); } }
        public bool NotBusy { get { return !busy; } }
    }

    /// <summary>Модель редагування студента з перевіркою полів (IDataErrorInfo).</summary>
    public class StudentEditModel : ObservableObject, IDataErrorInfo
    {
        private static readonly Regex EmailRegex = new Regex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        private int id;
        private string lastName = "";
        private string firstName = "";
        private string email = "";
        private Group group;

        public int Id { get { return id; } set { Set(ref id, value, "Id"); } }
        public string LastName { get { return lastName; } set { Set(ref lastName, value, "LastName"); } }
        public string FirstName { get { return firstName; } set { Set(ref firstName, value, "FirstName"); } }
        public string Email { get { return email; } set { Set(ref email, value, "Email"); } }
        public Group Group { get { return group; } set { Set(ref group, value, "Group"); } }
        public string Title { get { return id == 0 ? "Новий студент" : "Редагування студента"; } }

        public static StudentEditModel From(Student s, IList<Group> groups)
        {
            StudentEditModel m = new StudentEditModel();
            m.Id = s.Id;
            m.LastName = s.LastName;
            m.FirstName = s.FirstName;
            m.Email = s.Email;
            foreach (Group g in groups) if (g.Id == s.GroupId) m.Group = g;
            return m;
        }

        public Student ToStudent()
        {
            Student s = new Student();
            s.Id = id;
            s.LastName = (lastName ?? "").Trim();
            s.FirstName = (firstName ?? "").Trim();
            s.Email = (email ?? "").Trim();
            s.GroupId = group == null ? 0 : group.Id;
            return s;
        }

        public string Error { get { return null; } }

        public string this[string column]
        {
            get
            {
                switch (column)
                {
                    case "LastName": return string.IsNullOrWhiteSpace(lastName) ? "Введіть прізвище" : null;
                    case "FirstName": return string.IsNullOrWhiteSpace(firstName) ? "Введіть ім'я" : null;
                    case "Email":
                        return !string.IsNullOrWhiteSpace(email) && !EmailRegex.IsMatch(email.Trim()) ? "Некоректний e-mail" : null;
                    case "Group": return group == null ? "Оберіть групу" : null;
                }
                return null;
            }
        }

        public bool IsValid
        {
            get { return this["LastName"] == null && this["FirstName"] == null && this["Email"] == null && this["Group"] == null; }
        }
    }

    /// <summary>Дані вікна оцінок студента.</summary>
    public class GradesModel : ObservableObject, IDataErrorInfo
    {
        private Student student;
        private ObservableCollection<Grade> grades = new ObservableCollection<Grade>();
        private List<Subject> subjects = new List<Subject>();
        private Subject selectedSubject;
        private string scoreText = "";
        private DateTime date = DateTime.Today;
        private double rating;

        public Student Student { get { return student; } set { Set(ref student, value, "Student"); } }
        public ObservableCollection<Grade> Grades { get { return grades; } set { Set(ref grades, value, "Grades"); } }
        public List<Subject> Subjects { get { return subjects; } set { Set(ref subjects, value, "Subjects"); } }
        public Subject SelectedSubject { get { return selectedSubject; } set { Set(ref selectedSubject, value, "SelectedSubject"); } }
        public string ScoreText { get { return scoreText; } set { Set(ref scoreText, value, "ScoreText"); } }
        public DateTime Date { get { return date; } set { Set(ref date, value, "Date"); } }
        public double Rating { get { return rating; } set { Set(ref rating, value, "Rating"); OnPropertyChanged("RatingText"); } }
        public string RatingText { get { return "Рейтинг: " + rating.ToString("0.00") + " (" + RatingMath.ToEcts((int)Math.Round(rating)) + ")"; } }

        public string Error { get { return null; } }

        public string this[string column]
        {
            get
            {
                if (column == "ScoreText" && scoreText.Length > 0)
                {
                    int s;
                    if (!int.TryParse(scoreText, out s) || s < 0 || s > 100) return "Оцінка - ціле число 0..100";
                }
                return null;
            }
        }
    }

    /// <summary>Модель головного вікна.</summary>
    public class MainModel : ObservableObject
    {
        private ObservableCollection<Group> groupFilter = new ObservableCollection<Group>();
        private List<Group> groups = new List<Group>();
        private Group ratingGroup;
        private Group studentsGroup;
        private Group topGroup;
        private ObservableCollection<RatingRow> rating = new ObservableCollection<RatingRow>();
        private ObservableCollection<Student> students = new ObservableCollection<Student>();
        private Student selectedStudent;
        private ObservableCollection<RatingRow> top = new ObservableCollection<RatingRow>();
        private string topCountText = "5";
        private string topMinRatingText = "75";
        private bool onlyScholarship;
        private string searchText = "";
        private ObservableCollection<Student> searchResults = new ObservableCollection<Student>();
        private Stats stats = new Stats();
        private string status = "";
        private string user = "";

        /// <summary>Групи + пункт «Усі групи» (Id = 0) для фільтрів.</summary>
        public ObservableCollection<Group> GroupFilter { get { return groupFilter; } set { Set(ref groupFilter, value, "GroupFilter"); } }
        public List<Group> Groups { get { return groups; } set { Set(ref groups, value, "Groups"); } }
        public Group RatingGroup { get { return ratingGroup; } set { Set(ref ratingGroup, value, "RatingGroup"); } }
        public Group StudentsGroup { get { return studentsGroup; } set { Set(ref studentsGroup, value, "StudentsGroup"); } }
        public Group TopGroup { get { return topGroup; } set { Set(ref topGroup, value, "TopGroup"); } }
        public ObservableCollection<RatingRow> Rating { get { return rating; } set { Set(ref rating, value, "Rating"); } }
        public ObservableCollection<Student> Students { get { return students; } set { Set(ref students, value, "Students"); } }
        public Student SelectedStudent { get { return selectedStudent; } set { Set(ref selectedStudent, value, "SelectedStudent"); OnPropertyChanged("HasSelection"); } }
        public bool HasSelection { get { return selectedStudent != null; } }
        public ObservableCollection<RatingRow> Top { get { return top; } set { Set(ref top, value, "Top"); } }
        public string TopCountText { get { return topCountText; } set { Set(ref topCountText, value, "TopCountText"); } }
        public string TopMinRatingText { get { return topMinRatingText; } set { Set(ref topMinRatingText, value, "TopMinRatingText"); } }
        public bool OnlyScholarship { get { return onlyScholarship; } set { Set(ref onlyScholarship, value, "OnlyScholarship"); } }
        public string SearchText { get { return searchText; } set { Set(ref searchText, value, "SearchText"); } }
        public ObservableCollection<Student> SearchResults { get { return searchResults; } set { Set(ref searchResults, value, "SearchResults"); } }
        public Stats Stats { get { return stats; } set { Set(ref stats, value, "Stats"); } }
        public string Status { get { return status; } set { Set(ref status, value, "Status"); } }
        public string User { get { return user; } set { Set(ref user, value, "User"); } }
    }
}
