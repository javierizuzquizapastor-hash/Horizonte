// Lo que el asistente cuenta mirando hacia atrás: la semana, lo que ha hecho, las horas de juego y otras preguntas sueltas.
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

static class Semana {
  static string Fichero { get { return Entorno.Ruta("semana.txt"); } }
  // Una vez por semana, y nunca en los primeros siete días: no habría nada que contar.
  public static bool Toca(DateTime ahora) {
    DateTime antes;
    if (!File.Exists(Fichero) || !DateTime.TryParse(File.ReadAllText(Fichero), out antes)) { File.WriteAllText(Fichero, ahora.ToString("s")); return false; }
    return (ahora - antes).TotalDays >= 7;
  }
  public static void Hecho() { File.WriteAllText(Fichero, DateTime.Now.ToString("s")); }

  public static Contestacion Contar() {
    Hecho();
    var desde = DateTime.UtcNow.AddDays(-7);
    var l = new List<string>();
    var h = Historial.Comparar(Historial.Todo(), DateTime.Now);
    if (!String.IsNullOrEmpty(h)) l.Add(h);
    var c = Crecimiento.Comparar(Crecimiento.Todos());
    if (c != null) l.Add(Crecimiento.Frase(c));
    var e = Encendido.Todas().Where(x => x.Cuando.ToUniversalTime() > desde).ToList();
    if (e.Count > 0) l.Add("Se ha encendido " + e.Count + (e.Count == 1 ? " vez" : " veces") + " y tarda unos " + e.Average(x => x.Segundos).ToString("0") + " segundos en estar listo.");
    var j = Jugado(desde);
    if (j != null) l.Add(j);
    var n = Nucleo.Historial().Where(x => { DateTime f; return !x.Revertido && DateTime.TryParse(x.Fecha, out f) && f.ToUniversalTime() > desde; }).Select(x => x.Texto).Distinct().ToList();
    if (n.Count > 0) l.Add("Cambios hechos: " + String.Join(", ", n.Take(4)) + (n.Count > 4 ? " y " + (n.Count - 4) + " más" : "") + ".");
    if (l.Count == 0) return "Todavía no tengo datos de una semana entera. Pregúntamelo dentro de unos días.";
    var r = new Contestacion { Texto = "Tu semana:\n• " + String.Join("\n• ", l) }.Con("Ver la gráfica", "util:historial");
    if (n.Count > 0) r.Con("Ver los cambios", "pagina:8");
    return r;
  }
  public static string Jugado(DateTime desde) {
    var j = Partidas.Todas().Where(x => x.Inicio.ToUniversalTime() > desde).ToList();
    if (j.Count == 0) return null;
    var g = j.GroupBy(x => x.Juego).OrderByDescending(x => x.Sum(y => y.Minutos)).First();
    return "Has jugado " + Partidas.Tiempo(j.Sum(x => x.Minutos)) + (j.Select(x => x.Juego).Distinct().Count() > 1 ? ", sobre todo a " : " a ") + g.Key + ".";
  }
  // Lo último que se ha cambiado, cada cosa con su botón de deshacer.
  public static Contestacion Hechos() {
    var l = Nucleo.Historial().Where(e => !e.Revertido && e.Grupo != "gaming").Reverse().GroupBy(e => e.Grupo + e.Texto + e.Fecha.Substring(0, 13)).Take(5).ToList();
    if (l.Count == 0) return "No he cambiado nada que siga puesto.";
    var r = new Contestacion { Texto = "Lo último que he cambiado:\n" + String.Join("\n", l.Select(g => "• " + g.First().Texto + " (" + g.First().Fecha.Substring(0, 16) + ")")) };
    foreach (var g in l) r.Con("Deshacer: " + (g.First().Texto.Length > 34 ? g.First().Texto.Substring(0, 32) + "…" : g.First().Texto), "deshacer:" + String.Join(",", g.Select(e => e.Id)));
    return r.Con("Ver todos", "pagina:8");
  }
  // La carpeta que deja Windows al actualizarse a una versión nueva.
  public static Contestacion WindowsViejo() {
    var d = Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "Windows.old");
    if (!Directory.Exists(d)) return "No hay ninguna versión anterior de Windows guardada.";
    return new Contestacion { Texto = "Windows guarda la versión anterior en «Windows.old», que suele ocupar entre 10 y 30 GB. Sirve para volver atrás si la nueva te da problemas; Windows la borra solo a los diez días. Si todo te va bien, puedes quitarla ya marcando «Instalación anterior de Windows»." }
      .Con("Abrir los archivos temporales de Windows", "ms-settings:storagesense");
  }
  public static Contestacion Error(string que) {
    var t = Equipo_.Error(que);
    return t == null ? new Contestacion { Texto = "Ese error no lo conozco. Cópialo tal cual y lo buscamos." }.Con("Buscarlo en internet", "hacer:web|" + que) : new Contestacion { Texto = t }.Con("Buscar más", "hacer:web|error " + que);
  }
  // Lo que hace falta para entender un fallo, sin nombres ni rutas personales.
  public static string Limpio(string t) {
    foreach (var s in new[] { Environment.UserName, Environment.MachineName }.Where(s => s.Length > 1)) t = Regex.Replace(t, Regex.Escape(s), "···", RegexOptions.IgnoreCase);
    t = Regex.Replace(t, @"[\w.+-]+@[\w-]+\.[\w.]+", "···");
    t = Regex.Replace(t, @"\b\d{1,3}(?:\.\d{1,3}){3}\b", "···");
    return Regex.Replace(t, @"[A-Za-z]:\\[^\r\n""«»:;]*\\", @"···\");
  }
  public static string Informe() {
    var f = Diagnostico.Leer();
    var t = new StringBuilder("Horizon PC " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + "\r\n" + Entorno.Windows + ", compilación " + Entorno.Compilacion + "\r\n" + IA.RamGB().ToString("0") + " GB de memoria, pantalla " + Pantalla.Actual() + "\r\n\r\nÚltimas anotaciones:\r\n");
    var logs = Path.Combine(Entorno.Datos, "logs");
    var ultimo = Directory.Exists(logs) ? new DirectoryInfo(logs).GetFiles().OrderByDescending(x => x.LastWriteTime).FirstOrDefault() : null;
    if (ultimo != null) { var l = File.ReadAllLines(ultimo.FullName); t.Append(String.Join("\r\n", l.Skip(Math.Max(0, l.Length - 60)))); }
    return Limpio(t.ToString());
  }

  // El índice de Windows encuentra también por lo que pone dentro de los documentos. Vacío si está apagado.
  public static List<string> Indice(string texto, int cuantos) {
    var p = Regex.Matches(texto ?? "", @"[\w]{3,}").Cast<Match>().Select(m => m.Value).Take(6).ToList();
    var r = new List<string>();
    if (p.Count == 0) return r;
    try {
      using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) {
        c.Open();
        // Solo letras y números llegan a la consulta: no hay forma de colar otra cosa.
        var q = String.Join(" AND ", p.Select(x => "(CONTAINS(System.FileName, '\"" + x + "*\"') OR CONTAINS('\"" + x + "*\"'))"));
        using (var o = new OleDbCommand("SELECT TOP " + cuantos + " System.ItemPathDisplay FROM SYSTEMINDEX WHERE SCOPE='file:" + Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).Replace("'", "''") + "' AND System.ItemType <> 'Directory' AND " + q + " ORDER BY System.DateModified DESC", c) { CommandTimeout = 3 })
        using (var l = o.ExecuteReader()) while (l.Read()) { var f = l[0] as string; if (f != null && f.IndexOf(@"\AppData\", StringComparison.OrdinalIgnoreCase) < 0) r.Add(f); }
      }
    } catch (Exception ex) { if (!(ex is OleDbException || ex is InvalidOperationException || ex is COMException)) throw; }
    return r;
  }
}

// El brillo de los monitores sueltos, por el cable de vídeo (DDC/CI). Los portátiles van por otro camino.
static class Monitores {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Fisico { public IntPtr Asa; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Nombre; }
  delegate bool Cada(IntPtr monitor, IntPtr dc, IntPtr marco, IntPtr datos);
  [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr marco, Cada f, IntPtr datos);
  [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr m, out uint n);
  [DllImport("dxva2.dll", CharSet = CharSet.Unicode)] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr m, uint n, [Out] Fisico[] f);
  [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint n, Fisico[] f);
  [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr f, out uint min, out uint ahora, out uint max);
  [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr f, uint valor);
  static void Recorrer(Action<IntPtr> f) {
    var l = new List<IntPtr>();
    EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, a, b, c) => { l.Add(m); return true; }, IntPtr.Zero);
    foreach (var m in l) {
      uint n;
      if (!GetNumberOfPhysicalMonitorsFromHMONITOR(m, out n) || n == 0) continue;
      var x = new Fisico[n];
      if (!GetPhysicalMonitorsFromHMONITOR(m, n, x)) continue;
      try { foreach (var y in x) f(y.Asa); } finally { DestroyPhysicalMonitors(n, x); }
    }
  }
  static bool probado, sirve;   // preguntar por el cable tarda: si no contesta ninguno, no se insiste
  static int? leido;
  static DateTime cuando;
  public static int? Brillo() {
    if (probado && !sirve || probado && (DateTime.Now - cuando).TotalSeconds < 20) return leido;
    leido = null; cuando = DateTime.Now; probado = true;
    Recorrer(a => { uint min, v, max; if (leido == null && GetMonitorBrightness(a, out min, out v, out max) && max > min) leido = (int)Math.Round(100.0 * (v - min) / (max - min)); });
    sirve = leido != null;
    return leido;
  }
  public static void Poner(int p) {
    leido = p; cuando = DateTime.Now;
    lock (turno) { pedido = p; if (poniendo) return; poniendo = true; }
    System.Threading.Tasks.Task.Run(() => {
      for (;;) {
        int x;
        lock (turno) { x = pedido; pedido = -1; if (x < 0) { poniendo = false; return; } }
        try { Recorrer(a => { uint min, v, max; if (GetMonitorBrightness(a, out min, out v, out max) && max > min) SetMonitorBrightness(a, (uint)(min + (max - min) * x / 100)); }); }
        catch (Exception ex) { Registro.Anotar("Brillo del monitor: " + ex.Message); }
      }
    });
  }
  // Cada orden por el cable tarda unas décimas: va aparte y, mientras se mueve el mando, solo cuenta la última.
  static readonly object turno = new object();
  static int pedido = -1;
  static bool poniendo;
}
