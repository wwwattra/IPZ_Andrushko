using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;

namespace StudentRating.Common
{
    /// <summary>
    /// Протокол обміну: кожне повідомлення - один рядок JSON, що закінчується '\n'.
    /// Запит:   {"Command":"GET_TOP","Args":{"count":5}}
    /// Відповідь: {"Ok":true,"Error":null,"Data":[...]}
    /// </summary>
    public static class Commands
    {
        public const string Ping = "PING";
        public const string Login = "LOGIN";
        public const string GetGroups = "GET_GROUPS";
        public const string GetSubjects = "GET_SUBJECTS";
        public const string GetStudents = "GET_STUDENTS";
        public const string AddStudent = "ADD_STUDENT";
        public const string UpdateStudent = "UPDATE_STUDENT";
        public const string DeleteStudent = "DELETE_STUDENT";
        public const string GetGrades = "GET_GRADES";
        public const string AddGrade = "ADD_GRADE";
        public const string DeleteGrade = "DELETE_GRADE";
        public const string GetRating = "GET_RATING";
        public const string GetTop = "GET_TOP";
        public const string Search = "SEARCH";
        public const string GetStats = "GET_STATS";
    }

    public class Request
    {
        private string command;
        private Dictionary<string, object> args = new Dictionary<string, object>();

        public string Command { get { return command; } set { command = value; } }
        public Dictionary<string, object> Args { get { return args; } set { args = value; } }

        public Request() { }
        public Request(string command) { this.command = command; }

        public Request With(string key, object value)
        {
            args[key] = value;
            return this;
        }

        public string GetString(string key)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return null;
            return Convert.ToString(v);
        }

        public int GetInt(string key, int def)
        {
            string s = GetString(key);
            int r;
            return int.TryParse(s, out r) ? r : def;
        }

        public double GetDouble(string key, double def)
        {
            object v;
            if (args == null || !args.TryGetValue(key, out v) || v == null) return def;
            try { return Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture); }
            catch (Exception) { return def; }
        }
    }

    public class Response
    {
        private bool ok;
        private string error;
        private object data;

        public bool Ok { get { return ok; } set { ok = value; } }
        public string Error { get { return error; } set { error = value; } }
        public object Data { get { return data; } set { data = value; } }

        public static Response Success(object data)
        {
            Response r = new Response();
            r.Ok = true;
            r.Data = data;
            return r;
        }

        public static Response Fail(string error)
        {
            Response r = new Response();
            r.Ok = false;
            r.Error = error;
            return r;
        }
    }

    /// <summary>Обгортка над TcpClient: відправка/приймання JSON-рядків.</summary>
    public class JsonConnection : IDisposable
    {
        private readonly TcpClient client;
        private readonly StreamReader reader;
        private readonly StreamWriter writer;
        private static readonly JavaScriptSerializer serializer = CreateSerializer();

        public JsonConnection(TcpClient client)
        {
            this.client = client;
            NetworkStream stream = client.GetStream();
            UTF8Encoding utf8 = new UTF8Encoding(false);
            reader = new StreamReader(stream, utf8);
            writer = new StreamWriter(stream, utf8);
            writer.AutoFlush = true;
        }

        public static JavaScriptSerializer Serializer { get { return serializer; } }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer s = new JavaScriptSerializer();
            s.MaxJsonLength = int.MaxValue;
            return s;
        }

        public void Send(object message)
        {
            writer.WriteLine(serializer.Serialize(message));
        }

        /// <summary>Читає один рядок; null - з'єднання закрито.</summary>
        public string ReadLine()
        {
            return reader.ReadLine();
        }

        public T Read<T>()
        {
            string line = reader.ReadLine();
            if (line == null) throw new IOException("З'єднання закрито віддаленою стороною");
            return serializer.Deserialize<T>(line);
        }

        public void Dispose()
        {
            try { client.Close(); }
            catch (Exception) { }
        }
    }
}
