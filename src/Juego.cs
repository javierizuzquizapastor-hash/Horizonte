// Lo que el modo juego de Horizonte añade al de Windows: frenar lo que va por detrás, datos en pantalla,
// programas de optimización integrados y búsqueda de juegos instalados.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Win32 = Microsoft.Win32;

sealed class OpcionesJuego {
  public bool SinAvisos = true, SinEfectos = true, Frenar = true, SinAceleracion, DatosEnPantalla, Rtss, MaxHz, Silencioso, Ajustado;   // Ajustado: ya se ha configurado según el PC
  public int PerfilAlJugar;                              // perfil de Afterburner para los juegos que no tengan el suyo
  public int PerfilAlSalir;                              // perfil de Afterburner al terminar (0 = no tocar)
  public List<string> Cerrar = new List<string>();      // programas que se cierran al empezar a jugar

  static string Fichero { get { return Entorno.Ruta("juego-opciones.json"); } }
  public static OpcionesJuego Leer() { return Guardado.Leer<OpcionesJuego>(Fichero); }
  public void Guardar() { Guardado.Escribir(Fichero, this); }
}

sealed class Frenado {
  public int Id, Antes;
  public string Nombre;
}

// Baja la prioridad de lo que no es el juego. No se cierra nada: al salir cada programa vuelve a la suya.
static class Freno {
  public static readonly object Candado = new object();
  static string Fichero { get { return Entorno.Ruta("frenados.json"); } }
  static readonly string[] Intocables = { "explorer", "dwm", "horizonte", "llama-completion", "audiodg", "csrss", "winlogon",
    "fontdrvhost", "sihost", "ctfmon", "textinputhost", "msiafterburner", "rtss", "taskmgr", "obs64", "obs32",   // frenado, OBS graba a tirones
    // Las tiendas: un juego abierto desde un programa frenado nace frenado.
    "steam", "steamwebhelper", "epicgameslauncher", "galaxyclient", "battle.net", "eadesktop", "upc", "ubisoftconnect", "xboxpcapp" };

  public static bool Candidato(string nombre, int sesion, int miSesion, string juego) {
    return sesion == miSesion && !Intocables.Contains(nombre.ToLowerInvariant()) &&
      !String.Equals(nombre, juego, StringComparison.OrdinalIgnoreCase);
  }
  public static int Frenar(string juego, Func<Process, bool> solo = null) {
    var frenados = Leer();
    int antiguos = frenados.Count, mia;
    using (var yo = Process.GetCurrentProcess()) mia = yo.SessionId;
    foreach (var p in Process.GetProcesses())
      using (p) {
        try {
          if (!Candidato(p.ProcessName, p.SessionId, mia, juego) || (solo != null && !solo(p))) continue;
          var antes = p.PriorityClass;
          if (antes != ProcessPriorityClass.Normal && antes != ProcessPriorityClass.AboveNormal) continue;
          p.PriorityClass = ProcessPriorityClass.BelowNormal;
          frenados.Add(new Frenado { Id = p.Id, Nombre = p.ProcessName, Antes = (int)antes });
        } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
      }
    if (frenados.Count != antiguos) Guardado.Escribir(Fichero, frenados);
    return frenados.Count;
  }
  static List<Frenado> Leer() { return Guardado.Leer<List<Frenado>>(Fichero); }
  // Devuelve la prioridad a todos, o solo al programa que se diga. Por nombre: lo que un frenado abre nace frenado.
  public static void Soltar(string solo = null) {
    var quedan = new List<Frenado>();
    var hechos = new HashSet<string>();
    foreach (var f in Leer()) {
      if (solo != null && !String.Equals(f.Nombre, solo, StringComparison.OrdinalIgnoreCase)) { quedan.Add(f); continue; }
      if (!hechos.Add(f.Nombre)) continue;
      foreach (var p in Process.GetProcessesByName(f.Nombre))
        using (p)
          try { if (p.PriorityClass == ProcessPriorityClass.BelowNormal) p.PriorityClass = (ProcessPriorityClass)f.Antes; }
          catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
    }
    if (solo == null) File.Delete(Fichero);
    else if (hechos.Count > 0) Guardado.Escribir(Fichero, quedan);
  }
  // Mientras se juega: lo que pasa delante recupera su sitio y lo que se haya abierto después se frena.
  public static void Repasar(string juego, string delante, Func<Process, bool> solo = null) {
    if (delante != null) Soltar(delante);
    Frenar(juego ?? delante, p => !String.Equals(p.ProcessName, delante, StringComparison.OrdinalIgnoreCase) && (solo == null || solo(p)));
  }
  // El programa que más procesador gasta sin ser el juego, lo de delante ni parte de Windows; null si ninguno molesta.
  public static Tuple<string, double> Estorbo(IEnumerable<Tuple<string, double, long>> procesos, params string[] salvo) {
    var p = procesos.Where(x => x.Item2 >= 10 && !Intocables.Contains(x.Item1.ToLowerInvariant()) && !salvo.Contains(x.Item1, StringComparer.OrdinalIgnoreCase))
      .OrderByDescending(x => x.Item2).FirstOrDefault();
    return p == null ? null : Tuple.Create(p.Item1, p.Item2);
  }
  // Como pulsar la X: el programa puede pedir que se guarde; los que solo viven junto al reloj siguen.
  public static void Cerrar(IEnumerable<string> nombres) {
    foreach (var n in nombres)
      foreach (var p in Process.GetProcessesByName(n))
        using (p)
          try { p.CloseMainWindow(); } catch (InvalidOperationException) { }
  }
  // Programas con ventana abierta, para elegir cuáles cerrar al jugar.
  public static List<string> ConVentana() {
    var l = new List<string>();
    foreach (var p in Process.GetProcesses())
      using (p)
        if (p.MainWindowHandle != IntPtr.Zero && p.ProcessName != "explorer" && p.ProcessName != "Horizonte" &&
            p.ProcessName != "ApplicationFrameHost" && p.ProcessName != "TextInputHost" && p.ProcessName != "svchost" &&
            p.ProcessName != "SystemSettings") l.Add(p.ProcessName);
    return l.Distinct().OrderBy(x => x).ToList();
  }
}

// Recuadro pequeño sobre el juego con procesador, memoria, gráfica y hora. No recibe clics.
// Solo se ve en juegos en ventana o «sin bordes»; en pantalla completa exclusiva Windows no deja pintar encima.
class VentanaDatos : Window {
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int indice);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr w, int indice, int valor);
  public VentanaDatos() {
    Title = "Datos de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    AllowsTransparency = true; Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(170, 0, 0, 0));
    Foreground = Brushes.White; FontFamily = new FontFamily(Estilo.Letra); FontSize = 12;
    SizeToContent = SizeToContent.WidthAndHeight; Left = 8; Top = 8;
    var texto = new TextBlock { Text = "Midiendo…", Margin = new Thickness(8, 4, 8, 4) };
    Content = texto;
    SourceInitialized += (s, e) => {
      var w = new WindowInteropHelper(this).Handle;
      SetWindowLong(w, -20, GetWindowLong(w, -20) | 0x08000000 | 0x80 | 0x20 | 0x80000);   // sin foco, sin clics
    };
    var monitor = new Monitor();
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    reloj.Tick += (s, e) => {
      var m = monitor.Leer(false);
      texto.Text = "CPU " + Monitor.Pct(m.Cpu) + "   RAM " + (m.RamTotal == 0 ? "?" : (100 - 100 * m.RamLibre / m.RamTotal).ToString()) +
        " %   GPU " + Monitor.Pct(m.Gpu) + "   " + DateTime.Now.ToString("HH:mm");
    };
    reloj.Start();
    Closed += (s, e) => { reloj.Stop(); monitor.Dispose(); };
  }
}

// Programas conocidos para jugar. Horizonte los detecta, los instala si se pide (con winget, a la vista) y los usa.
sealed class Herramienta {
  public string Id, Nombre, Para, Paquete, Ruta;
  public string Encontrada() {
    foreach (var raiz in new[] { AppDomain.CurrentDomain.BaseDirectory,   // lo que viene con Horizonte
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) }) {
      var f = Path.Combine(raiz, Ruta);
      if (File.Exists(f)) return f;
    }
    return null;
  }
  public void Instalar() {
    // Ventana a la vista: las condiciones y el permiso de administrador los acepta quien usa el equipo.
    Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/k winget install --id " + Paquete + " --exact --source winget") { UseShellExecute = true }).Dispose();
  }
}

static class Herramientas {
  public static readonly Herramienta[] Todas = {
    new Herramienta { Id = "afterburner", Nombre = "MSI Afterburner", Paquete = "Guru3D.Afterburner",
      Ruta = @"MSI Afterburner\MSIAfterburner.exe", Para = "Ajusta la tarjeta gráfica y los ventiladores. Horizon PC pone el perfil que elijas para cada juego." },
    new Herramienta { Id = "rtss", Nombre = "RivaTuner Statistics Server", Paquete = "Guru3D.RTSS",
      Ruta = @"RivaTuner Statistics Server\RTSS.exe", Para = "Muestra los FPS dentro del juego y permite limitarlos. Horizon PC lo abre al jugar." },
    new Herramienta { Id = "presentmon", Nombre = "Intel PresentMon", Paquete = "Intel.PresentMon.Console",
      Ruta = "PresentMon.exe", Para = "Mide los fotogramas y los tirones de verdad, con cualquier tarjeta. Viene incluido: se usa desde los ajustes de cada juego." },
  };
  public static Herramienta De(string id) { return Todas.First(h => h.Id == id); }
  public static List<Herramienta> Faltan() { return Todas.Where(h => h.Encontrada() == null).ToList(); }
  // Un solo permiso de administrador para todo. La ventana queda a la vista para ver cómo va.
  public static void InstalarFaltan() {
    var faltan = Faltan();
    if (faltan.Count == 0) return;
    var orden = String.Join(" & ", faltan.Select(h => "winget install --id " + h.Paquete +
      " --exact --source winget --silent --accept-package-agreements --accept-source-agreements"));
    // Recién instalados se dejan ajustados a este PC con el mismo permiso.
    var yo = Path.Combine(Instalador.Destino, "Horizonte.exe");
    if (!File.Exists(yo)) using (var p = Process.GetCurrentProcess()) yo = p.MainModule.FileName;
    orden += " & \"" + yo + "\" --elevado juego " + AjusteJuego.Para(Diagnostico.Leer()).Limite;
    Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c " + orden + " & pause") { UseShellExecute = true, Verb = "runas" }).Dispose();
    var o = OpcionesJuego.Leer(); o.Rtss = true; o.Ajustado = true; o.Guardar();   // si no se da el permiso, no llega aquí
  }

  public static void Abrir(string exe, string argumentos) {
    Process.Start(new ProcessStartInfo(exe, argumentos) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }).Dispose();
  }
  public static void Perfil(int n) {
    var exe = De("afterburner").Encontrada();
    if (exe != null && n >= 1 && n <= 5) Abrir(exe, "-Profile" + n);
  }
  public static void AbrirRtss() {
    var exe = De("rtss").Encontrada();
    if (exe != null && Process.GetProcessesByName("RTSS").Length == 0) Abrir(exe, "");
  }
}

// El límite y el contador de fotogramas de RivaTuner, escritos en su perfil general. Lo que ese perfil no diga
// (o si RivaTuner aún no se ha abierto nunca) sale de su plantilla, que escribe «Clave<tabuladores>= valor».
static class Rtss {
  public static readonly int[] Limites = { 0, 30, 60, 90, 120, 144 };
  public static string Perfil {
    get { var exe = Herramientas.De("rtss").Encontrada(); return exe == null ? null : Path.Combine(Path.GetDirectoryName(exe), @"Profiles\Global"); }
  }
  public static int? Leer(string ini, string seccion, string clave) {
    var m = Regex.Match(ini ?? "", @"(?ms)^\[" + seccion + @"\](?:(?!^\[).)*?^" + clave + @"\s*=\s*(\d+)");
    return m.Success ? int.Parse(m.Groups[1].Value) : (int?)null;
  }
  public static string Poner(string ini, string seccion, string clave, int valor) {
    var l = (ini ?? "").Replace("\r\n", "\n").TrimEnd('\n').Split('\n').ToList();
    if (l.Count == 1 && l[0].Length == 0) l.Clear();
    var s = l.FindIndex(x => x.Trim() == "[" + seccion + "]");
    if (s < 0) { l.Add("[" + seccion + "]"); s = l.Count - 1; }
    var esta = new Regex("^" + clave + @"\s*=");
    var i = s + 1;
    while (i < l.Count && !l[i].StartsWith("[") && !esta.IsMatch(l[i])) i++;
    if (i < l.Count && esta.IsMatch(l[i])) l[i] = clave + "=" + valor; else l.Insert(s + 1, clave + "=" + valor);
    return String.Join("\r\n", l) + "\r\n";
  }
  static string Texto(string f) { return f != null && File.Exists(f) ? File.ReadAllText(f) : ""; }
  static string Actual() { return Texto(Perfil); }
  static int Valor(string seccion, string clave) {
    var f = Perfil;
    return Leer(Texto(f), seccion, clave) ?? Leer(f == null ? "" : Texto(f.Replace(@"\Profiles\", @"\ProfileTemplates\")), seccion, clave) ?? 0;
  }
  // Los de siempre, el de esta pantalla y el que haya puesto.
  public static int[] Opciones() { return Limites.Concat(new[] { Limite(), AjusteJuego.Para(Diagnostico.Leer()).Limite }).Distinct().OrderBy(x => x).ToArray(); }
  public static int Limite() { return Valor("Framerate", "Limit"); }
  // EnableOSD deja pintar encima del juego; EnableStat es lo que pone los fotogramas.
  public static bool Contador() { return Valor("OSD", "EnableOSD") != 0 && Valor("OSD", "EnableStat") != 0; }
  // Un juego con su propio límite tiene su propio perfil; 0 = el general. El nombre es el del ejecutable, sin ruta.
  static string PerfilDe(string exe) { var g = Perfil; return g == null ? null : Path.Combine(Path.GetDirectoryName(g), Path.GetFileName(exe) + ".cfg"); }
  public static int LimiteDe(string exe) { return Leer(Texto(PerfilDe(exe)), "Framerate", "Limit") ?? 0; }
  public static void LimiteDe(string exe, int fps) { var f = PerfilDe(exe); Guardar(Poner(Poner(Texto(f), "Framerate", "Limit", fps), "Framerate", "LimitDenominator", 1), f); }
  public static void Limite(int fps) { Guardar(Poner(Poner(Actual(), "Framerate", "Limit", fps), "Framerate", "LimitDenominator", 1)); }
  public static void Contador(bool si) {
    var ini = Poner(Actual(), "OSD", "EnableStat", si ? 1 : 0);
    Guardar(si ? Poner(ini, "OSD", "EnableOSD", 1) : ini);
  }
  static void Guardar(string ini, string cual = null) {
    var destino = cual ?? Perfil;
    if (destino == null) throw new InvalidOperationException("RivaTuner no está instalado.");
    var carpeta = Path.GetDirectoryName(destino);   // RivaTuner no la crea hasta que se abre por primera vez
    try { Directory.CreateDirectory(carpeta); File.WriteAllText(destino, ini); }
    catch (UnauthorizedAccessException) {   // está en Archivos de programa: hace falta permiso
      var temporal = Entorno.Ruta("rtss-global");
      File.WriteAllText(temporal, ini);
      try {
        using (var p = Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c (if not exist \"" + carpeta + "\" mkdir \"" + carpeta + "\") & copy /y \"" + temporal + "\" \"" + destino + "\"") {
          UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden })) {
          p.WaitForExit();
          if (p.ExitCode != 0) throw new IOException("No se pudo cambiar el ajuste de RivaTuner.");
        }
      } finally { File.Delete(temporal); }
    }
  }
}

// Fotogramas por segundo de un juego abierto, medidos con Intel PresentMon.
static class Fotogramas {
  public const int Espera = 10, Segundos = 30;
  // Media y «1 % más lentos» a partir del CSV; null si no hay fotogramas.
  public static Tuple<double, double> Resumen(string[] csv) {
    if (csv.Length < 2) return null;
    var columna = Array.FindIndex(csv[0].Split(','), c => c.Equals("msBetweenPresents", StringComparison.OrdinalIgnoreCase));
    if (columna < 0) return null;
    var ms = new List<double>();
    foreach (var fila in csv.Skip(1)) {
      var c = fila.Split(',');
      double v;
      if (c.Length > columna && double.TryParse(c[columna], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v > 0) ms.Add(v);
    }
    if (ms.Count == 0) return null;
    var lentos = ms.OrderByDescending(x => x).Take(Math.Max(1, ms.Count / 100)).Average();
    return Tuple.Create(1000 / ms.Average(), 1000 / lentos);
  }
  public static string Medir(string juego) {
    var herramienta = Herramientas.De("presentmon").Encontrada();
    if (herramienta == null) throw new FileNotFoundException("Falta PresentMon, que viene con Horizon PC. Vuelve a instalar Horizon PC.");
    var csv = Entorno.Ruta("fotogramas.csv");
    File.Delete(csv);
    var args = "--process_name \"" + Path.GetFileName(juego) + "\" --output_file \"" + csv + "\" --delay " + Espera + " --timed " + Segundos +
      " --terminate_after_timed --v1_metrics --no_console_stats --stop_existing_session --session_name Horizonte";
    using (var p = Process.Start(new ProcessStartInfo(herramienta, args) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }))
      if (!p.WaitForExit((Espera + Segundos + 30) * 1000)) throw new TimeoutException("La medición no terminó.");
    var r = File.Exists(csv) ? Resumen(File.ReadAllLines(csv)) : null;
    if (r == null) return "No vi fotogramas de " + Path.GetFileName(juego) + ". Tiene que estar abierto y a la vista mientras se mide.";
    return Path.GetFileName(juego) + ": " + r.Item1.ToString("0") + " fotogramas por segundo de media; en los peores momentos, " + r.Item2.ToString("0") + ".";
  }
}

static class Bibliotecas_ {
  // Carpetas de biblioteca que Steam apunta en libraryfolders.vdf.
  public static List<string> Carpetas(string vdf) {
    return Regex.Matches(vdf ?? "", "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).ToList();
  }
  // shortcut: el ejecutable del juego es el .exe más grande de su carpeta; si falla en alguno, se añade a mano.
  public static string Principal(string carpeta) {
    if (!Directory.Exists(carpeta)) return null;
    var exes = new List<FileInfo>();
    Buscar(new DirectoryInfo(carpeta), 3, exes);
    var bueno = exes.Where(f => !Regex.IsMatch(f.Name, "unins|setup|redist|crash|report|launcherhelper|vc_|dxweb|dotnet|cefprocess|easyanticheat", RegexOptions.IgnoreCase))
      .OrderByDescending(f => f.Length).FirstOrDefault();
    return bueno == null ? null : bueno.FullName;
  }
  static void Buscar(DirectoryInfo d, int niveles, List<FileInfo> l) {
    try {
      l.AddRange(d.GetFiles("*.exe"));
      if (niveles > 0) foreach (var s in d.GetDirectories()) Buscar(s, niveles - 1, l);
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
  }
  public static List<string> Steam(string steam) {
    var l = new List<string>();
    var indice = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
    var carpetas = File.Exists(indice) ? Carpetas(File.ReadAllText(indice)) : new List<string>();
    if (carpetas.Count == 0) carpetas.Add(steam);
    foreach (var c in carpetas.Distinct()) {
      var apps = Path.Combine(c, "steamapps");
      if (!Directory.Exists(apps)) continue;
      foreach (var acf in Directory.GetFiles(apps, "appmanifest_*.acf")) {
        var m = Regex.Match(File.ReadAllText(acf), "\"installdir\"\\s+\"([^\"]+)\"");
        if (!m.Success || m.Groups[1].Value.Contains("Steamworks")) continue;
        var exe = Principal(Path.Combine(apps, "common", m.Groups[1].Value));
        if (exe != null) l.Add(exe);
      }
    }
    return l;
  }
  public static List<string> Epic(string manifiestos) {
    var l = new List<string>();
    if (!Directory.Exists(manifiestos)) return l;
    foreach (var f in Directory.GetFiles(manifiestos, "*.item")) {
      try {
        var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(f));
        object donde, exe;
        if (!d.TryGetValue("InstallLocation", out donde) || !d.TryGetValue("LaunchExecutable", out exe)) continue;
        var ruta = Path.Combine(Convert.ToString(donde), Convert.ToString(exe).Replace('/', '\\'));
        if (File.Exists(ruta)) l.Add(Path.GetFullPath(ruta));
      } catch (ArgumentException ex) { Registro.Anotar("Manifiesto de Epic ilegible: " + ex.Message); }
    }
    return l;
  }
  // Añade a la lista lo que haya instalado; devuelve cuántos son nuevos.
  public static int Anadir() {
    var steam = Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
    var todos = (steam == null ? new List<string>() : Steam(steam.Replace('/', '\\')))
      .Concat(Epic(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"))).ToList();
    var antes = Gaming.Juegos().Count;
    foreach (var exe in todos) Gaming.Anadir(exe);
    return Gaming.Juegos().Count - antes;
  }
}
