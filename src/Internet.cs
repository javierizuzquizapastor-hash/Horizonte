// Lo que la IA busca fuera. Solo sale la pregunta (o la ciudad), sin claves ni cuentas; lo encontrado son datos, nunca órdenes.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

sealed class Encontrado { public string Titulo, Sitio, Texto; }

static class Internet {
  public const string Marca = "Buscado en internet: ";
  static string Bajar(string url) {
    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    var p = (HttpWebRequest)WebRequest.Create(url);
    p.Timeout = p.ReadWriteTimeout = 6000;
    p.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Horizonte";
    using (var r = p.GetResponse())
    using (var s = r.GetResponseStream()) {
      var m = new MemoryStream();
      var b = new byte[16384];
      for (int n; m.Length < 1 << 20 && (n = s.Read(b, 0, b.Length)) > 0; ) m.Write(b, 0, n);
      return Encoding.UTF8.GetString(m.ToArray());
    }
  }

  // ---------- buscar ----------
  // Copias falsas conocidas que salen arriba en los buscadores.
  static readonly Regex Falsas = new Regex(@"(^|\.)rustcord\.net$", RegexOptions.IgnoreCase);
  static string Limpio(string html) { return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(html, "<[^>]*>", "")), @"\s+", " ").Trim(); }
  static Encontrado Uno(string titulo, string url, string texto) {
    Uri u;
    if (!Uri.TryCreate(url, UriKind.Absolute, out u) || Falsas.IsMatch(u.Host)) return null;
    texto = Limpio(texto);
    return new Encontrado { Titulo = Limpio(titulo), Sitio = Regex.Replace(u.Host, @"^www\.", ""), Texto = texto.Length > 300 ? texto.Substring(0, 300) + "…" : texto };
  }
  public static List<Encontrado> DeDuck(string html) {
    return Regex.Matches(html, @"(?s)class=""result__a"" href=""[^""]*?uddg=([^&""]+)[^>]*>(.*?)</a>(.*?)(?=class=""result__a""|$)").Cast<Match>()
      .Select(m => new { M = m, T = Regex.Match(m.Groups[3].Value, @"(?s)class=""result__snippet""[^>]*>(.*?)</a>") }).Where(x => x.T.Success)
      .Select(x => Uno(x.M.Groups[2].Value, Uri.UnescapeDataString(x.M.Groups[1].Value), x.T.Groups[1].Value)).Where(h => h != null).Take(4).ToList();
  }
  public static List<Encontrado> DeBing(string rss) {
    return Regex.Matches(rss, @"(?s)<item><title>(.*?)</title><link>(.*?)</link><description>(.*?)</description>").Cast<Match>()
      .Select(m => Uno(WebUtility.HtmlDecode(m.Groups[1].Value), WebUtility.HtmlDecode(m.Groups[2].Value), WebUtility.HtmlDecode(m.Groups[3].Value))).Where(h => h != null).Take(4).ToList();
  }
  public static List<Encontrado> DeWiki(string json) {
    object q;
    if (!Json(json).TryGetValue("query", out q)) return new List<Encontrado>();
    return ((Dictionary<string, object>)((Dictionary<string, object>)q)["pages"]).Values.Cast<Dictionary<string, object>>().Where(p => p.ContainsKey("extract"))
      .Select(p => Uno((string)p["title"], "https://es.wikipedia.org/", (string)p["extract"])).ToList();
  }
  static readonly Regex DeRelleno = new Regex(@"^(?:que|quien|quienes|cual|cuales|como|cuando|cuanto|cuanta|cuantos|cuantas|donde|por|para|con|sin|sobre|del|los|las|una|uno|unos|unas|hay|fue|son|esta|este|esto|ese|eso|dime|sabes|puedes|busca|mira|hoy|ahora|the|es|el|la|en|de|al|se|un|lo|me|mi|tu|su|ha|he|y|o|a)$");
  public static List<string> Claves(string que) { return Regex.Matches(Ayuda.Llano(que), @"\w+").Cast<Match>().Select(m => m.Value).Where(p => !DeRelleno.IsMatch(p)).Distinct().ToList(); }
  // ¿Va de lo que se pregunta? Tiene que llevar más de la mitad de sus palabras. Un resultado que no viene a cuento confunde al modelo más que no tener ninguno.
  public static bool Viene(Encontrado h, List<string> claves) {
    var t = Ayuda.Llano(h.Titulo + " " + h.Texto);
    return claves.Count(c => Regex.IsMatch(t, @"\b" + (c.Length > 5 ? c.Substring(0, 5) : c + @"\b"))) > claves.Count / 2;
  }
  static DateTime descanso;   // DuckDuckGo limita las consultas muy seguidas: se le deja en paz un rato
  // Cada sitio con su intento: si uno falla queda el otro. Solo es un fallo si no contesta ninguno.
  public static List<Encontrado> Buscar(string que) {
    if (que.Length > 200) que = que.Substring(0, 200);
    if (DateTime.Now > descanso)
      try {
        var l = DeDuck(Bajar("https://html.duckduckgo.com/html/?kl=es-es&q=" + Uri.EscapeDataString(que)));
        if (l.Count > 0) return l;
        descanso = DateTime.Now.AddMinutes(5);
      } catch (WebException) { } catch (IOException) { }
    var claves = Claves(que);
    if (claves.Count == 0) return new List<Encontrado>();
    var q = Uri.EscapeDataString(String.Join(" ", claves));
    var r = new List<Encontrado>();
    WebException fallo = null;
    int bien = 0;
    foreach (var sitio in new Func<List<Encontrado>>[] {
        () => DeWiki(Bajar("https://es.wikipedia.org/w/api.php?action=query&format=json&generator=search&gsrlimit=3&prop=extracts&exintro=1&explaintext=1&exsentences=2&exlimit=3&gsrsearch=" + q)),
        () => DeBing(Bajar("https://www.bing.com/search?format=rss&setlang=es&mkt=es-ES&q=" + q)) })
      try { r.AddRange(sitio().Where(h => Viene(h, claves)).Take(2)); bien++; } catch (WebException ex) { fallo = ex; }
    if (bien == 0) throw fallo;
    return r;
  }
  // Charlar, escribir o traducir no necesita buscar: la pregunta se queda en casa.
  static readonly Regex DeCasa = new Regex(@"^\W*(?:(?:me |puedes |podrias |quiero que |por favor )*(?:escrib|redact|cuenta(?:me)? un|inventa|traduc|resum|corrig|haz(?:me)? un|dame ideas|imagina)|gracias|hola|como estas|que tal|te (?:quiero|gusta)|estoy (?:triste|aburrid|cansad))|\bchiste\b|\bpoema\b|\bcontrasena\b");
  public static bool Toca(string pregunta) { var t = Ayuda.Llano(pregunta); return !DeCasa.IsMatch(t) && Regex.Matches(t, @"\w+").Count >= 2; }
  // Lo que verá el modelo, o "" si no hay red: entonces contesta con lo que sabe.
  public static string ParaIA(string pregunta) {
    try {
      var l = Buscar(pregunta);
      return Marca + "«" + pregunta + "», hoy " + DateTime.Now.ToString("d 'de' MMMM 'de' yyyy", new CultureInfo("es-ES")) + ".\n" + (l.Count == 0 ? "No ha salido nada que lo conteste." : "") + String.Join("\n", l.Select(h => "- " + h.Titulo + " (" + h.Sitio + "): " + h.Texto));
    } catch (Exception ex) {
      if (!(ex is WebException || ex is IOException)) throw;
      Registro.Anotar("Buscar en internet: " + ex.Message);
      return "";
    }
  }

  // ---------- el tiempo (open-meteo.com) ----------
  public static string Cielo(int codigo) {
    return codigo == 0 ? "despejado" : codigo <= 2 ? "algo de nubes" : codigo == 3 ? "nublado" : codigo <= 48 ? "niebla" : codigo <= 57 ? "llovizna" : codigo <= 67 ? "lluvia" : codigo <= 77 ? "nieve" : codigo <= 82 ? "chubascos" : codigo <= 86 ? "nevadas" : "tormenta";
  }
  static Dictionary<string, object> Json(string s) { return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(s); }
  static string N(object x) { return Math.Round(Convert.ToDouble(x, CultureInfo.InvariantCulture)).ToString("0"); }
  public static string Contar(string lugar, string json) {
    var j = Json(json);
    var ahora = (Dictionary<string, object>)j["current"];
    var dias = (Dictionary<string, object>)j["daily"];
    Func<string, int, object> dia = (que, i) => ((System.Collections.ArrayList)dias[que])[i];
    Func<int, string> uno = i => Cielo(Convert.ToInt32(dia("weather_code", i))) + ", entre " + N(dia("temperature_2m_min", i)) + " y " + N(dia("temperature_2m_max", i)) + " °C, " + N(dia("precipitation_probability_max", i) ?? 0) + " % de lluvia";
    return "En " + lugar + " hay " + N(ahora["temperature_2m"]) + " °C, " + Cielo(Convert.ToInt32(ahora["weather_code"])) + ".\nHoy: " + uno(0) + ".\nMañana: " + uno(1) + ".";
  }
  public static Contestacion Tiempo(string ciudad) {
    if (ciudad.Length == 0) ciudad = Sol.Actual.Ciudad;
    if (ciudad.Length == 0) return "¿De qué ciudad? Dímelo así: «qué tiempo hace en Madrid». La recordaré para la próxima.";
    try {
      object sitios;
      if (!Json(Bajar("https://geocoding-api.open-meteo.com/v1/search?count=1&language=es&name=" + Uri.EscapeDataString(ciudad))).TryGetValue("results", out sitios)) return "No encuentro «" + ciudad + "».";
      var s = (Dictionary<string, object>)((System.Collections.ArrayList)sitios)[0];
      Func<string, string> grado = k => Convert.ToDouble(s[k], CultureInfo.InvariantCulture).ToString("0.##", CultureInfo.InvariantCulture);
      var texto = Contar((string)s["name"], Bajar("https://api.open-meteo.com/v1/forecast?latitude=" + grado("latitude") + "&longitude=" + grado("longitude") +
        "&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max&timezone=auto&forecast_days=2"));
      Sol.Actual.Ciudad = (string)s["name"]; Sol.Guardar();
      return texto;
    } catch (WebException) { return "Ahora no puedo mirar el tiempo: no hay conexión o el servicio no contesta."; }
  }
}
