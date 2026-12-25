// 五十音分类默写：IIS 直接运行的 ASP.NET 后台。
// 行为与原来的 server.py 一致：注册、登录、退出、当前用户、成绩读写、修改密码。
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using System.Web.Script.Serialization;

public class KanaApi : IHttpHandler
{
    static readonly object Gate = new object();
    static readonly Dictionary<string, string[]> Sessions = new Dictionary<string, string[]>();
    const int Iterations = 120000;

    public bool IsReusable { get { return true; } }

    class ApiError : Exception
    {
        public int Code;
        public ApiError(int code, string message) : base(message) { Code = code; }
    }

    static string DataDir { get { return HttpContext.Current.Server.MapPath("~/data"); } }
    static string UsersFile { get { return Path.Combine(DataDir, "users.json"); } }
    static string ScoresDir { get { return Path.Combine(DataDir, "scores"); } }

    static JavaScriptSerializer NewSerializer()
    {
        JavaScriptSerializer s = new JavaScriptSerializer();
        s.MaxJsonLength = 8 * 1024 * 1024;
        s.RecursionLimit = 1000;
        return s;
    }

    static void EnsureData()
    {
        Directory.CreateDirectory(ScoresDir);
        if (!File.Exists(UsersFile)) WriteJson(UsersFile, NewUsers());
    }

    static Dictionary<string, object> NewUsers()
    {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["users"] = new ArrayList();
        return d;
    }

    static Dictionary<string, object> EmptyScores()
    {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["version"] = 1;
        d["legacy"] = new Dictionary<string, object>();
        d["rounds"] = new ArrayList();
        return d;
    }

    static object ReadJson(string path, object fallback)
    {
        if (!File.Exists(path)) return fallback;
        string text = File.ReadAllText(path, Encoding.UTF8);
        if (text.Trim().Length == 0) return fallback;
        return NewSerializer().DeserializeObject(text);
    }

    static string Quote(string s)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append('"');
        foreach (char c in s)
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                case '\b': sb.Append("\\b"); break;
                case '\f': sb.Append("\\f"); break;
                default:
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    static void WriteValue(StringBuilder sb, object v, int depth)
    {
        if (v == null) { sb.Append("null"); return; }
        if (v is string) { sb.Append(Quote((string)v)); return; }
        if (v is bool) { sb.Append((bool)v ? "true" : "false"); return; }
        if (v is int || v is long || v is short || v is byte) { sb.Append(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)); return; }
        if (v is double || v is float || v is decimal)
        {
            double d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) sb.Append(((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture));
            else sb.Append(d.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            return;
        }
        IDictionary dict = v as IDictionary;
        if (dict != null)
        {
            if (dict.Count == 0) { sb.Append("{}"); return; }
            sb.Append("{\n");
            int i = 0;
            foreach (DictionaryEntry e in dict)
            {
                sb.Append(' ', (depth + 1) * 2).Append(Quote(Convert.ToString(e.Key))).Append(": ");
                WriteValue(sb, e.Value, depth + 1);
                if (++i < dict.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(' ', depth * 2).Append('}');
            return;
        }
        IEnumerable list = v as IEnumerable;
        if (list != null)
        {
            ArrayList items = new ArrayList();
            foreach (object o in list) items.Add(o);
            if (items.Count == 0) { sb.Append("[]"); return; }
            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                sb.Append(' ', (depth + 1) * 2);
                WriteValue(sb, items[i], depth + 1);
                if (i + 1 < items.Count) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(' ', depth * 2).Append(']');
            return;
        }
        sb.Append(Quote(Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture)));
    }

    static void WriteJson(string path, object data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        StringBuilder sb = new StringBuilder();
        WriteValue(sb, data, 0);
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
        if (File.Exists(path))
        {
            string bak = Path.ChangeExtension(path, Path.GetExtension(path) + ".bak");
            File.Copy(path, bak, true);
            File.Replace(tmp, path, null);
        }
        else File.Move(tmp, path);
    }

    static string Hex(byte[] b)
    {
        StringBuilder sb = new StringBuilder(b.Length * 2);
        foreach (byte x in b) sb.Append(x.ToString("x2"));
        return sb.ToString();
    }

    static byte[] FromHex(string s)
    {
        byte[] b = new byte[s.Length / 2];
        for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
        return b;
    }

    static string TokenHex(int bytes)
    {
        byte[] b = new byte[bytes];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
        return Hex(b);
    }

    // PBKDF2-HMAC-SHA256，120000 次，输出 32 字节，与 Python hashlib.pbkdf2_hmac("sha256", ..., 120000) 一致。
    static string HashPassword(string password, string saltHex)
    {
        byte[] salt = FromHex(saltHex);
        byte[] pwd = Encoding.UTF8.GetBytes(password);
        using (HMACSHA256 hmac = new HMACSHA256(pwd))
        {
            byte[] block = new byte[salt.Length + 4];
            Buffer.BlockCopy(salt, 0, block, 0, salt.Length);
            block[salt.Length + 3] = 1;
            byte[] u = hmac.ComputeHash(block);
            byte[] t = (byte[])u.Clone();
            for (int i = 1; i < Iterations; i++)
            {
                u = hmac.ComputeHash(u);
                for (int j = 0; j < t.Length; j++) t[j] ^= u[j];
            }
            return Hex(t);
        }
    }

    static bool SameHash(string a, string b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        int diff = 0;
        for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }

    static bool ValidUsername(string name)
    {
        if (name == null) return false;
        name = name.Trim();
        int len = name.Length;
        if (len < 1 || len > 32) return false;
        foreach (char ch in name)
            if ("\\/:*?\"<>|\n\r\t".IndexOf(ch) >= 0) return false;
        return true;
    }

    static bool ValidPassword(object password)
    {
        string p = password as string;
        return p != null && p.Length >= 4 && p.Length <= 64;
    }

    static bool Truthy(object v)
    {
        if (v == null) return false;
        if (v is string) return ((string)v).Length > 0;
        if (v is bool) return (bool)v;
        if (v is int) return (int)v != 0;
        if (v is double) return (double)v != 0;
        if (v is decimal) return (decimal)v != 0;
        IDictionary d = v as IDictionary;
        if (d != null) return d.Count > 0;
        ICollection c = v as ICollection;
        if (c != null) return c.Count > 0;
        return true;
    }

    static string PyStr(object v)
    {
        if (v is bool) return (bool)v ? "True" : "False";
        return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
    }

    // 数组统一转成 ArrayList；不是数组时返回 null。
    static ArrayList AsList(object v)
    {
        if (v == null || v is string || v is IDictionary || !(v is IEnumerable)) return null;
        if (v is ArrayList) return (ArrayList)v;
        ArrayList list = new ArrayList();
        foreach (object o in (IEnumerable)v) list.Add(o);
        return list;
    }

    static ArrayList UsersOf(Dictionary<string, object> db)
    {
        object u;
        if (db.TryGetValue("users", out u) && u is IEnumerable && !(u is string) && !(u is IDictionary))
        {
            // JavaScriptSerializer 读出的数组可能是 ArrayList，也可能是 object[]
            ArrayList list = new ArrayList();
            foreach (object o in (IEnumerable)u) list.Add(o);
            db["users"] = list;
            return list;
        }
        return new ArrayList();
    }

    static Dictionary<string, object> FindUser(ArrayList users, string username)
    {
        foreach (object o in users)
        {
            Dictionary<string, object> user = o as Dictionary<string, object>;
            if (user == null) continue;
            object n;
            if (user.TryGetValue("username", out n) && (n as string) == username) return user;
        }
        return null;
    }

    static string ScorePath(string userId)
    {
        if (string.IsNullOrEmpty(userId)) throw new Exception("bad user id");
        foreach (char ch in userId)
            if (!((ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f'))) throw new Exception("bad user id");
        return Path.Combine(ScoresDir, userId + ".json");
    }

    static string[] TokenUser(HttpContext ctx)
    {
        string header = ctx.Request.Headers["Authorization"] ?? "";
        if (!header.StartsWith("Bearer ")) return null;
        string token = header.Substring(7).Trim();
        lock (Gate)
        {
            string[] u;
            return Sessions.TryGetValue(token, out u) ? u : null;
        }
    }

    static string ApiPath(HttpContext ctx)
    {
        string path = ctx.Request.Path ?? "";
        string app = ctx.Request.ApplicationPath ?? "/";
        if (app.Length > 1 && path.StartsWith(app, StringComparison.OrdinalIgnoreCase)) path = path.Substring(app.Length);
        if (path.Length > 1 && path.EndsWith("/")) path = path.Substring(0, path.Length - 1);
        return path;
    }

    static Dictionary<string, object> ReadBody(HttpContext ctx)
    {
        long length = ctx.Request.ContentLength;
        if (length > 2000000) throw new Exception("too large");
        string raw;
        using (StreamReader r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
            raw = r.ReadToEnd();
        if (string.IsNullOrEmpty(raw)) raw = "{}";
        object o = NewSerializer().DeserializeObject(raw);
        Dictionary<string, object> d = o as Dictionary<string, object>;
        if (d == null)
        {
            if (o is ArrayList || o == null) throw new Exception("not object");
            // 非对象的 JSON（数字、字符串）交给调用方判断
            Dictionary<string, object> wrap = new Dictionary<string, object>();
            wrap["__notobject"] = o;
            return wrap;
        }
        return d;
    }

    static void SendJson(HttpContext ctx, int code, object data)
    {
        HttpResponse res = ctx.Response;
        res.Clear();
        res.StatusCode = code;
        res.TrySkipIisCustomErrors = true;
        res.ContentType = "application/json; charset=utf-8";
        res.Charset = "utf-8";
        res.Cache.SetCacheability(HttpCacheability.NoCache);
        res.Cache.SetNoStore();
        StringBuilder sb = new StringBuilder();
        WriteValue(sb, data, 0);
        res.Write(sb.ToString());
    }

    static Dictionary<string, object> Err(string message)
    {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["error"] = message;
        return d;
    }

    static Dictionary<string, object> Ok()
    {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["ok"] = true;
        return d;
    }

    public void ProcessRequest(HttpContext ctx)
    {
        string path = ApiPath(ctx);
        string method = ctx.Request.HttpMethod;
        try
        {
            lock (Gate) EnsureData();
            if (method == "GET") { DoGet(ctx, path); return; }
            if (method == "POST") { DoPost(ctx, path); return; }
            SendJson(ctx, 404, Err("not found"));
        }
        catch (ApiError e)
        {
            SendJson(ctx, e.Code, Err(e.Message));
        }
        catch (Exception)
        {
            SendJson(ctx, 400, Err("保存失败。"));
        }
    }

    static void DoGet(HttpContext ctx, string path)
    {
        if (path == "/api/me")
        {
            string[] user = TokenUser(ctx);
            if (user == null) { SendJson(ctx, 401, Err("请先登录。")); return; }
            Dictionary<string, object> d = new Dictionary<string, object>();
            d["username"] = user[1];
            SendJson(ctx, 200, d);
            return;
        }
        if (path == "/api/scores")
        {
            string[] user = TokenUser(ctx);
            if (user == null) { SendJson(ctx, 401, Err("请先登录。")); return; }
            Dictionary<string, object> data;
            lock (Gate)
            {
                object o = ReadJson(ScorePath(user[0]), EmptyScores());
                data = o as Dictionary<string, object> ?? EmptyScores();
            }
            object legacy, rounds;
            Dictionary<string, object> outp = new Dictionary<string, object>();
            outp["version"] = 1;
            outp["legacy"] = data.TryGetValue("legacy", out legacy) && Truthy(legacy) ? legacy : new Dictionary<string, object>();
            outp["rounds"] = data.TryGetValue("rounds", out rounds) && AsList(rounds) != null ? AsList(rounds) : new ArrayList();
            SendJson(ctx, 200, outp);
            return;
        }
        SendJson(ctx, 404, Err("not found"));
    }

    static void DoPost(HttpContext ctx, string path)
    {
        if (path == "/api/register" || path == "/api/login")
        {
            Dictionary<string, object> body = ReadBody(ctx);
            object uo;
            string username = (body.TryGetValue("username", out uo) && Truthy(uo) ? PyStr(uo) : "").Trim();
            object po;
            object password = body.TryGetValue("password", out po) && Truthy(po) ? po : "";
            if (!ValidUsername(username)) throw new ApiError(400, "用户名需为 1 到 32 个字符，且不能包含特殊符号。");
            if (path == "/api/register") password = "123456";
            else if (!ValidPassword(password)) throw new ApiError(400, "密码需为 4 到 64 个字符。");

            Dictionary<string, object> user;
            string token;
            lock (Gate)
            {
                object dbo = ReadJson(UsersFile, NewUsers());
                Dictionary<string, object> db = dbo as Dictionary<string, object> ?? NewUsers();
                ArrayList users = UsersOf(db);
                if (path == "/api/register")
                {
                    if (FindUser(users, username) != null) throw new ApiError(409, "这个用户名已经注册过了。");
                    string salt = TokenHex(16);
                    user = new Dictionary<string, object>();
                    user["id"] = TokenHex(16);
                    user["username"] = username;
                    user["salt"] = salt;
                    user["hash"] = HashPassword((string)password, salt);
                    users.Add(user);
                    db["users"] = users;
                    WriteJson(UsersFile, db);
                    WriteJson(ScorePath((string)user["id"]), EmptyScores());
                }
                else
                {
                    user = FindUser(users, username);
                    if (user == null || !SameHash(HashPassword((string)password, (string)user["salt"]), (string)user["hash"]))
                        throw new ApiError(401, "用户名或密码不对。");
                }
                token = TokenHex(24);
                Sessions[token] = new string[] { (string)user["id"], (string)user["username"] };
            }
            Dictionary<string, object> outp = new Dictionary<string, object>();
            outp["token"] = token;
            outp["username"] = user["username"];
            SendJson(ctx, 200, outp);
            return;
        }

        if (path == "/api/password")
        {
            string[] me = TokenUser(ctx);
            if (me == null) throw new ApiError(401, "请先登录。");
            Dictionary<string, object> body = ReadBody(ctx);
            object po;
            object password = body.TryGetValue("password", out po) && Truthy(po) ? po : "";
            if (!ValidPassword(password)) throw new ApiError(400, "密码需为 4 到 64 个字符。");
            lock (Gate)
            {
                object dbo = ReadJson(UsersFile, NewUsers());
                Dictionary<string, object> db = dbo as Dictionary<string, object> ?? NewUsers();
                ArrayList users = UsersOf(db);
                Dictionary<string, object> found = null;
                foreach (object o in users)
                {
                    Dictionary<string, object> item = o as Dictionary<string, object>;
                    if (item != null && (item["id"] as string) == me[0]) { found = item; break; }
                }
                if (found == null) throw new ApiError(404, "没有找到这个用户。");
                string salt = TokenHex(16);
                found["salt"] = salt;
                found["hash"] = HashPassword((string)password, salt);
                db["users"] = users;
                WriteJson(UsersFile, db);
            }
            SendJson(ctx, 200, Ok());
            return;
        }

        if (path == "/api/logout")
        {
            string header = ctx.Request.Headers["Authorization"] ?? "";
            if (header.StartsWith("Bearer "))
            {
                lock (Gate) Sessions.Remove(header.Substring(7).Trim());
            }
            SendJson(ctx, 200, Ok());
            return;
        }

        if (path == "/api/scores")
        {
            string[] me = TokenUser(ctx);
            if (me == null) throw new ApiError(401, "请先登录。");
            Dictionary<string, object> body;
            try { body = ReadBody(ctx); }
            catch (Exception) { throw new ApiError(400, "保存失败。"); }
            if (body.ContainsKey("__notobject")) throw new ApiError(400, "成绩格式不对。");
            object legacy, rounds;
            Dictionary<string, object> saved = new Dictionary<string, object>();
            saved["version"] = 1;
            saved["legacy"] = body.TryGetValue("legacy", out legacy) && legacy is IDictionary ? legacy : new Dictionary<string, object>();
            saved["rounds"] = body.TryGetValue("rounds", out rounds) && AsList(rounds) != null ? AsList(rounds) : new ArrayList();
            lock (Gate) WriteJson(ScorePath(me[0]), saved);
            SendJson(ctx, 200, Ok());
            return;
        }

        SendJson(ctx, 404, Err("not found"));
    }
}
