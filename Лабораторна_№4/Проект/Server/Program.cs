using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using StudentRating.Common;

namespace StudentRating.Server
{
    /// <summary>
    /// Консольний TCP-сервер системи моніторингу рейтингу студентів.
    /// Запуск: Server.exe [порт] [шлях_до_БД]
    /// </summary>
    public static class Program
    {
        private static readonly object logSync = new object();
        private static StreamWriter logFile;
        private static int clientCounter;

        public static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            int port = 8888;
            string dbPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "rating.accdb");
            try
            {
                if (args.Length > 0) port = int.Parse(args[0]);
                if (args.Length > 1) dbPath = args[1];

                logFile = new StreamWriter(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "server.log"), true, new UTF8Encoding(false));
                logFile.AutoFlush = true;

                Database db = new Database(dbPath);
                if (db.EnsureCreated())
                {
                    Log("Створено нову БД: " + db.FilePath);
                    db.Seed();
                    Log("БД заповнено початковими даними");
                }
                else Log("Використовується БД: " + db.FilePath);

                RequestHandler handler = new RequestHandler(db);
                TcpListener listener = new TcpListener(IPAddress.Any, port);
                listener.Start();
                Log("Сервер запущено, порт " + port + ". Очікування клієнтів...");

                while (true)
                {
                    TcpClient client = listener.AcceptTcpClient();
                    int id = Interlocked.Increment(ref clientCounter);
                    Thread t = new Thread(delegate() { Serve(client, id, handler); });
                    t.IsBackground = true;
                    t.Start();
                }
            }
            catch (Exception ex)
            {
                Log("ПОМИЛКА: " + ex.Message);
                return 1;
            }
        }

        private static void Serve(TcpClient client, int id, RequestHandler handler)
        {
            string endpoint = client.Client.RemoteEndPoint.ToString();
            Log("[#" + id + "] Підключено клієнта " + endpoint);
            Session session = new Session();
            JavaScriptSerializer json = JsonConnection.Serializer;
            using (JsonConnection conn = new JsonConnection(client))
            {
                try
                {
                    string line;
                    while ((line = conn.ReadLine()) != null)
                    {
                        Response resp;
                        string cmdName = "?";
                        try
                        {
                            Request req = json.Deserialize<Request>(line);
                            cmdName = req == null ? "?" : req.Command;
                            Log("[#" + id + "] <= " + Shorten(line.Contains("password") ? MaskPassword(cmdName) : line));
                            resp = handler.Handle(req, session);
                        }
                        catch (Exception ex)
                        {
                            resp = Response.Fail("Помилка обробки запиту: " + ex.Message);
                        }
                        conn.Send(resp);
                        Log("[#" + id + "] => " + cmdName + (resp.Ok ? " OK" : " ПОМИЛКА: " + resp.Error));
                    }
                }
                catch (IOException) { }
                catch (Exception ex) { Log("[#" + id + "] Помилка з'єднання: " + ex.Message); }
            }
            Log("[#" + id + "] Клієнт відключився");
        }

        private static string MaskPassword(string cmd)
        {
            return "{\"Command\":\"" + cmd + "\",\"Args\":{...пароль приховано...}}";
        }

        private static string Shorten(string s)
        {
            return s.Length > 160 ? s.Substring(0, 160) + "..." : s;
        }

        public static void Log(string message)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message;
            lock (logSync)
            {
                Console.WriteLine(line);
                if (logFile != null) logFile.WriteLine(line);
            }
        }
    }
}
