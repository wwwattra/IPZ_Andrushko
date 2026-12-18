using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Sockets;
using StudentRating.Common;

namespace StudentRating.Common
{
    /// <summary>Виняток, який повертає сервер у полі Error.</summary>
    public class ServerException : Exception
    {
        public ServerException(string message) : base(message) { }
    }

    /// <summary>Клієнт API сервера: кожен метод відповідає одній команді протоколу.</summary>
    public class ServerClient : IDisposable
    {
        private JsonConnection connection;
        private string host;
        private int port;
        private string role;
        private readonly object sync = new object();

        public string Host { get { return host; } }
        public int Port { get { return port; } }
        public string Role { get { return role; } }
        public bool IsConnected { get { return connection != null; } }

        public void Connect(string host, int port)
        {
            this.host = host;
            this.port = port;
            TcpClient tcp = new TcpClient();
            tcp.Connect(host, port);
            tcp.ReceiveTimeout = 10000;
            connection = new JsonConnection(tcp);
        }

        /// <summary>Відправляє запит і повертає поле Data відповіді.</summary>
        public object Call(Request request)
        {
            if (connection == null) throw new InvalidOperationException("Немає з'єднання з сервером");
            Response resp;
            lock (sync)
            {
                connection.Send(request);
                resp = connection.Read<Response>();
            }
            if (!resp.Ok) throw new ServerException(resp.Error);
            return resp.Data;
        }

        private T Call<T>(Request request)
        {
            object data = Call(request);
            return JsonConnection.Serializer.ConvertToType<T>(data);
        }

        public string Ping() { return Convert.ToString(Call(new Request(Commands.Ping))); }

        public string Login(string login, string password)
        {
            role = Convert.ToString(Call(new Request(Commands.Login).With("login", login).With("password", password)));
            return role;
        }

        public List<Group> GetGroups() { return Call<List<Group>>(new Request(Commands.GetGroups)); }
        public List<Subject> GetSubjects() { return Call<List<Subject>>(new Request(Commands.GetSubjects)); }

        public List<Student> GetStudents(int groupId)
        {
            return Call<List<Student>>(new Request(Commands.GetStudents).With("groupId", groupId));
        }

        public int AddStudent(Student s)
        {
            return Convert.ToInt32(Call(StudentRequest(Commands.AddStudent, s)));
        }

        public void UpdateStudent(Student s) { Call(StudentRequest(Commands.UpdateStudent, s)); }

        public void DeleteStudent(int id) { Call(new Request(Commands.DeleteStudent).With("id", id)); }

        private static Request StudentRequest(string cmd, Student s)
        {
            return new Request(cmd).With("id", s.Id).With("lastName", s.LastName).With("firstName", s.FirstName)
                .With("groupId", s.GroupId).With("email", s.Email);
        }

        public List<Grade> GetGrades(int studentId)
        {
            return Call<List<Grade>>(new Request(Commands.GetGrades).With("studentId", studentId));
        }

        public int AddGrade(int studentId, int subjectId, int score, DateTime date)
        {
            return Convert.ToInt32(Call(new Request(Commands.AddGrade).With("studentId", studentId)
                .With("subjectId", subjectId).With("score", score).With("date", date.ToString("yyyy-MM-dd"))));
        }

        public void DeleteGrade(int id) { Call(new Request(Commands.DeleteGrade).With("id", id)); }

        public List<RatingRow> GetRating(int groupId)
        {
            return Call<List<RatingRow>>(new Request(Commands.GetRating).With("groupId", groupId));
        }

        public List<RatingRow> GetTop(int count, int groupId, double minRating)
        {
            return Call<List<RatingRow>>(new Request(Commands.GetTop).With("count", count).With("groupId", groupId)
                .With("minRating", minRating));
        }

        public List<Student> Search(string text)
        {
            return Call<List<Student>>(new Request(Commands.Search).With("text", text));
        }

        public Stats GetStats() { return Call<Stats>(new Request(Commands.GetStats)); }

        public void Dispose()
        {
            if (connection != null) connection.Dispose();
            connection = null;
        }
    }
}
