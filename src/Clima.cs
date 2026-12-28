// El tiempo dicho para lo que se quiere hacer: «qué tal día hace mañana para subir La Maliciosa».
// El sitio se busca en Open-Meteo y, si no lo conoce, en Photon (OpenStreetMap). El consejo sale de reglas fijas, no del modelo.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;

sealed class Lugar_ { public string Nombre = "", Zona = ""; public double Lat, Lon; public double? Alto; public bool Monte, Pueblo; }

static class Clima {
  static readonly CultureInfo Es = new CultureInfo("es-ES"), Inv = CultureInfo.InvariantCulture;
  const string Dias = "lunes|martes|miercoles|jueves|viernes|sabado|domingo";
  const string Cuando = @"(?:(?:para |de )?pasado manana|(?:para |de )?manana(?: por la (?:manana|tarde|noche))?|(?:para |de )?hoy|ahora(?: mismo)?|esta (?:manana|tarde|noche|semana)|(?:(?:para |por )?el |este |proximo |que viene )*(?:" + Dias + @"|finde|fin de semana)(?: que viene)?|(?:en |para )?los proximos dias)";
  // Lo que se reconoce como pregunta del tiempo, sin tildes. Nunca si se habla del equipo.
  public const string Regla = @"^(?<x>(?!.*\b(?:pc|ordenador|equipo|portatil|grafica|procesador|cpu|disco|horizonte|juego)\b)(?!(?:por que|que es|como se)\b)(?:" +
    @"(?:(?:que|como|el|cual es el|como (?:esta|estara) el) )(?:tiempo|clima|temperatura)(?: (?:hace|hara|hay|va a hacer|habra))?(?! que\b)(?=$| (?:" + Cuando + @"|en|para|por|de)\b).*" +
    @"|.*\b(?:va a llover|va a nevar|llovera|nevara|llueve|nieva)\b.*" +
    @"|(?:.* )?(?:que|buen|mal)(?: tal)? dia (?:hace|hara|va a hacer|habra|para)\b.*" +
    @"|(?:va a )?(?:hace|hacer|hara) (?:mucho |mucha |buen |mal )?(?:frio|calor|viento|sol|bueno|malo|tiempo)\b.*" +
    @"|(?:se puede|puedo|podemos|podre|es buena idea|merece la pena|conviene) (?:ir a )?(?:subir|escalar|esquiar|correr|la playa|hacer (?:una |la )?(?:ruta|excursion))\b.*))$";

  // ---------- entender ----------
  public static List<int> Dia(string t, DateTime hoy) {
    if (Regex.IsMatch(t, "pasado manana")) return new List<int> { 2 };
    if (Regex.IsMatch(t, @"(?<!(?:esta|la) )\bmanana\b")) return new List<int> { 1 };
    if (Regex.IsMatch(t, "finde|fin de semana")) { int s = ((int)DayOfWeek.Saturday - (int)hoy.DayOfWeek + 7) % 7; return hoy.DayOfWeek == DayOfWeek.Sunday ? new List<int> { 0 } : new List<int> { s, s + 1 }; }
    var d = Regex.Match(t, @"\b(?:" + Dias + @")\b");
    if (d.Success) { int n = (Array.IndexOf(Dias.Split('|'), d.Value) + 1) % 7, faltan = (n - (int)hoy.DayOfWeek + 7) % 7; return new List<int> { faltan }; }
    if (Regex.IsMatch(t, "esta semana|proximos dias")) return Enumerable.Range(0, 5).ToList();
    return Regex.IsMatch(t, @"\b(?:hoy|ahora|esta (?:manana|tarde|noche))\b") ? new List<int> { 0 } : new List<int> { 0, 1 };
  }
  public static string Lugar(string t) {
    t = Regex.Replace(t, @"\b" + Cuando + @"\b", " ");
    t = Regex.Replace(t, @"\b(?:con|sin|si|porque|solo)\b.*$", " ");
    t = Regex.Replace(t, @"\s+", " ").Trim();
    t = Regex.Replace(t, @" (?:para|a) (?:ir a |salir a |hacer )?(?:\w+(?:ar|er|ir)|ruta|senderismo|deporte)(?: en (?:bici|moto|coche))?$", "");
    var m = Regex.Match(t, @"^.*\b(?:en|a|al|por|hacia|subir|escalar|coronar|visitar|recorrer|tiempo de)\s+(?<x>.+)$");
    var x = m.Groups["x"].Value.Trim();
    return Regex.IsMatch(x, @"^(?:(?:una?|mi|la|el) )?(?:llover|nevar|hacer|correr|pasear|andar|salir|esquiar|subir|escalar|hacer .*|playa|monte|montana|sierra|campo|calle|piscina|ruta|excursion|casa|bici|moto|coche|aqui|fuera|frio|calor|viento)$") ? "" : x;
  }
  public static bool Fuera(string t) { return Regex.IsMatch(t, @"\b(?:subir|escalar|coronar|ruta|excursion|senderismo|correr|bici|playa|pasear|andar|esquiar|caminar|cima|pico|dia para)\b"); }
  static readonly Regex Subir = new Regex(@"\b(?:subir|escalar|coronar|cima|pico)\b");

  // «¿y el domingo?», «¿y en Peñalara?»: se completa con lo último que se preguntó.
  static DateTime ultima; static string sitio = "", momento = "", plan = "";
  static DateTime espera; static string esperaT = "";   // se ha preguntado dónde, y para qué pregunta
  static void Falta(string t) { espera = DateTime.Now; esperaT = t; }
  // «En Madrid», contestando a «¿dónde?». Null si parece otra cosa.
  public static string Respuesta(string texto, string pregunta) {
    var t = Regex.Replace(Ayuda.Llano(texto), @"[^\w\s]", " ").Trim();
    var m = Regex.Match(t, @"^(?:(?:pues|vale|es|vivo|estoy|estamos|aqui|hoy|manana) )*(?:en |a |al |de |por )?(?<x>\w+(?: \w+){0,5})$");
    if (!m.Success || Regex.IsMatch(m.Groups["x"].Value, @"^(?:que|quien|como|cuando|cual|cuanto|donde|cuenta\w*|dime|abre|pon|busca|quita|recom\w*|explica\w*|escrib\w*|nada|no|si|da igual|dejalo|gracias|hola|ni idea|what|who|how|when|which|where|why|tell|open|set|find|remove|recommend|explain|write|nothing|yes|never|forget|thanks|hello|hi)\b")) return null;
    var plan_ = Subir.IsMatch(pregunta) ? " para subir" : Fuera(pregunta) ? " para andar" : "";
    var dia = Regex.Match(t, @"\b" + Cuando + @"\b").Value;
    return "el tiempo en " + Regex.Replace(m.Groups["x"].Value, @"\b" + Cuando + @"\b", "").Trim() + " " + (dia.Length > 0 ? dia : Regex.Match(pregunta, @"\b" + Cuando + @"\b").Value) + plan_;
  }
  public static string Sigue(string texto) {
    texto = Idioma.Orden(texto);
    if ((DateTime.Now - espera).TotalMinutes < 5) { espera = DateTime.MinValue; var r = Acciones.Exacta(texto) == null ? Respuesta(texto, esperaT) : null; if (r != null) return r; }
    if ((DateTime.Now - ultima).TotalMinutes > 10) return null;
    var t = Regex.Replace(Ayuda.Llano(texto), @"[^\w\s]", " ").Trim();
    if (Regex.IsMatch(t, @"^y (?:para )?" + Cuando + "$")) return "el tiempo en " + sitio + " " + t.Substring(2) + plan;
    var m = Regex.Match(t, @"^y (?:en|para subir(?: al?)?|subir(?: al?)?) (?<x>[\w ]+)$");
    return m.Success ? "el tiempo en " + m.Groups["x"].Value + " " + momento + plan : null;
  }

  // ---------- buscar el sitio ----------
  static double D(object x) { return Convert.ToDouble(x, Inv); }
  static object De(Dictionary<string, object> d, string k) { object x; return d.TryGetValue(k, out x) ? x : null; }
  public static Lugar_ DeMeteo(Dictionary<string, object> json, bool monte) {
    var l = De(json, "results") as ArrayList;
    if (l == null) return null;
    Func<Dictionary<string, object>, string> clase = r => De(r, "feature_code") as string ?? "";
    var todos = l.Cast<Dictionary<string, object>>().ToList();
    var montes = new[] { "MT", "PK", "MTS", "VLC", "HLL", "RDGE" };
    var elegido = monte ? todos.FirstOrDefault(r => montes.Contains(clase(r))) : todos.FirstOrDefault();
    if (elegido == null) return null;
    return new Lugar_ { Nombre = (string)elegido["name"], Zona = De(elegido, "admin1") as string ?? De(elegido, "country") as string ?? "", Lat = D(elegido["latitude"]), Lon = D(elegido["longitude"]), Monte = montes.Contains(clase(elegido)), Pueblo = clase(elegido).StartsWith("PPL"),
      Alto = De(elegido, "elevation") == null ? (double?)null : D(elegido["elevation"]) };
  }
  public static Lugar_ DePhoton(Dictionary<string, object> json) {
    foreach (Dictionary<string, object> f in (ArrayList)json["features"]) {
      var p = (Dictionary<string, object>)f["properties"];
      var tipo = De(p, "osm_key") as string;
      if ((tipo != "natural" && tipo != "place" && tipo != "boundary" && tipo != "leisure") || De(p, "name") == null) continue;   // ni calles ni bares
      var c = (ArrayList)((Dictionary<string, object>)f["geometry"])["coordinates"];
      return new Lugar_ { Nombre = (string)p["name"], Zona = De(p, "state") as string ?? De(p, "country") as string ?? "", Lon = D(c[0]), Lat = D(c[1]), Monte = new[] { "peak", "volcano", "mountain_range", "ridge", "saddle" }.Contains(De(p, "osm_value") as string) };
    }
    return null;
  }
  static Lugar_ Buscar(string que, bool monte) {
    var q = Uri.EscapeDataString(que);
    Func<bool, Lugar_> meteo = m => DeMeteo(Internet.Json(Internet.Bajar("https://geocoding-api.open-meteo.com/v1/search?count=10&language=es&name=" + q)), m);
    // El centro de España solo sirve para ordenar los que se llaman igual; no es dónde está la persona.
    Func<string, Lugar_> photon = filtro => { try { return DePhoton(Internet.Json(Internet.Bajar("https://photon.komoot.io/api/?limit=8&lat=40.4&lon=-3.7" + filtro + "&q=" + q))); } catch (WebException) { return null; } };
    return monte ? meteo(true) ?? photon("&osm_tag=natural:peak&osm_tag=natural:volcano") ?? meteo(false) ?? photon("") : meteo(false) ?? photon("");
  }

  // ---------- contar ----------
  sealed class Jornada { public int Codigo; public double Min, Max, Sensacion, Lluvia, Nieve, Viento, Rachas; public string Sale, Pone; }
  static Jornada Lee(Dictionary<string, object> dias, int i) {
    Func<string, object> v = k => ((ArrayList)dias[k])[i];
    Func<string, double> n = k => v(k) == null ? 0 : D(v(k));
    return new Jornada { Codigo = (int)n("weather_code"), Min = n("temperature_2m_min"), Max = n("temperature_2m_max"), Sensacion = n("apparent_temperature_min"), Lluvia = n("precipitation_probability_max"), Nieve = n("snowfall_sum"),
      Viento = n("wind_speed_10m_max"), Rachas = n("wind_gusts_10m_max"), Sale = ((string)v("sunrise")).Substring(11), Pone = ((string)v("sunset")).Substring(11) };
  }
  // Qué hace malo ese día para estar fuera. Lo grave va en el primer grupo; con lo segundo se puede ir con cuidado.
  static string Consejo(Jornada d, bool monte, bool esquiar) {
    var mal = new List<string>(); var ojo = new List<string>();
    Action<bool, bool, string> si = (grave, leve, que) => { if (grave) mal.Add(que); else if (leve) ojo.Add(que); };
    si(d.Codigo >= 95, false, "tormenta");
    si(d.Rachas >= (monte ? 70 : 80), d.Rachas >= (monte ? 45 : 55), "viento fuerte");
    si(d.Lluvia >= 70 && d.Codigo >= 51, d.Lluvia >= 35 || d.Codigo >= 51 && d.Codigo <= 67 || d.Codigo >= 80 && d.Codigo <= 82, "lluvia");
    if (!esquiar) si(monte && d.Nieve >= 5, d.Nieve > 0, "nieve");
    si(monte && (d.Codigo == 45 || d.Codigo == 48), d.Codigo == 45 || d.Codigo == 48, "niebla");
    si(d.Sensacion <= -15, d.Sensacion <= -5, "mucho frío");
    si(d.Max >= 38, d.Max >= 32, "mucho calor");
    return mal.Count > 0 ? "Mejor otro día: " + Junta(mal.Concat(ojo)) + "." : ojo.Count > 0 ? "Se puede, con cuidado: " + Junta(ojo) + "." : "Pinta buen día.";
  }
  static string Junta(IEnumerable<string> l) { var a = l.ToList(); return a.Count < 2 ? String.Concat(a) : String.Join(", ", a.Take(a.Count - 1)) + " y " + a.Last(); }
  static string N(double x) { var s = Math.Round(x).ToString("0"); return s == "-0" ? "0" : s; }
  public static string Contar(Lugar_ l, Dictionary<string, object> json, List<int> dias, bool fuera, bool esquiar, DateTime hoy) {
    var d = (Dictionary<string, object>)json["daily"];
    var alto = l.Alto ?? (De(json, "elevation") == null ? (double?)null : D(json["elevation"]));
    var r = l.Nombre + (l.Zona.Length > 0 && l.Zona != l.Nombre ? ", " + l.Zona : "") + (l.Monte && alto != null ? " (" + N(alto.Value) + " m)" : "") + ":";
    if (dias.Contains(0) && De(json, "current") != null) { var a = (Dictionary<string, object>)json["current"]; r += "\nAhora: " + N(D(a["temperature_2m"])) + " °C, " + Internet.Cielo((int)D(a["weather_code"])) + "."; }
    foreach (var i in dias.Where(i => i < ((ArrayList)d["weather_code"]).Count)) {
      var j = Lee(d, i);
      r += "\n" + (i == 0 ? "Hoy" : i == 1 ? "Mañana" : Sol.Mayuscula(hoy.AddDays(i).ToString("dddd d", Es))) + ": " + Internet.Cielo(j.Codigo) + ", entre " + N(j.Min) + " y " + N(j.Max) + " °C, " + N(j.Lluvia) + " % de lluvia" + (j.Nieve > 0 ? ", " + j.Nieve.ToString("0.#", Es) + " cm de nieve" : "") +
        (fuera || l.Monte ? ", rachas de hasta " + N(j.Rachas) + " km/h" + (j.Sensacion < j.Min - 3 ? " y sensación de " + N(j.Sensacion) + " °C" : "") + ". Luz de " + j.Sale + " a " + j.Pone + ". " + Consejo(j, l.Monte, esquiar) : ".");
    }
    if (l.Monte) r += "\nEs una previsión. No sé cómo están la nieve ni el hielo en el camino: mira el aviso de montaña antes de salir.";
    return r;
  }

  public static Contestacion Decir(string t) {
    var nombre = Lugar(t);
    bool fuera = Fuera(t);
    if (nombre.Length == 0) nombre = Sol.Actual.Ciudad;
    if (nombre.Length == 0) { Falta(t); return "¿En qué sitio? Dime solo el nombre. Recordaré tu ciudad para la próxima."; }
    try {
      var l = Buscar(nombre, Subir.IsMatch(t));
      if (l == null) Falta(t);
      if (l == null) return new Contestacion { Texto = "No encuentro «" + nombre + "». Prueba con el nombre completo o con el pueblo de al lado." }.Con("Buscarlo en internet", "hacer:web|el tiempo en " + nombre);
      Func<double, string> g = x => x.ToString("0.###", Inv);
      var json = Internet.Json(Internet.Bajar("https://api.open-meteo.com/v1/forecast?latitude=" + g(l.Lat) + "&longitude=" + g(l.Lon) + (l.Alto != null ? "&elevation=" + g(l.Alto.Value) : "") +
        "&current=temperature_2m,weather_code&daily=weather_code,temperature_2m_max,temperature_2m_min,apparent_temperature_min,precipitation_probability_max,snowfall_sum,wind_speed_10m_max,wind_gusts_10m_max,sunrise,sunset&timezone=auto&forecast_days=8"));
      var c = new Contestacion { Texto = Contar(l, json, Dia(t, DateTime.Now), fuera, t.Contains("esquiar"), DateTime.Now) };
      if (l.Pueblo) { Sol.Actual.Ciudad = l.Nombre; Sol.Guardar(); }
      sitio = nombre; plan = Subir.IsMatch(t) ? " para subir" : fuera ? " para andar" : ""; ultima = DateTime.Now;
      momento = Regex.Match(t, @"\b" + Cuando + @"\b").Value;
      return l.Monte ? c.Con("Aviso de montaña (AEMET)", "https://www.aemet.es/es/eltiempo/prediccion/montana") : c;
    } catch (WebException ex) { Registro.Anotar("El tiempo: " + ex.Message); return "Ahora no puedo mirar el tiempo: no hay conexión o el servicio no contesta."; }
  }
}
