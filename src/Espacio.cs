// Qué ocupa el disco de verdad: recorre todo, sin lista de sitios, y separa lo que se puede quitar sin perder nada
// de lo que solo puede decidir la persona. Mirar no cambia nada.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Win32 = Microsoft.Win32;

sealed class Bulto {
  public string Ruta, Nombre;
  public long Bytes;
  public DateTime Fecha;     // último cambio (archivos) o última vez abierto (programas)
}

sealed class InformeDisco {
  public DateTime Cuando = DateTime.Now;
  public int Archivos;
  public long Libre, Total, Temporales, Papelera, WindowsViejo;
  public List<Bulto> Carpetas = new List<Bulto>(), Caches = new List<Bulto>(), Grandes = new List<Bulto>(), Instaladores = new List<Bulto>(), Programas = new List<Bulto>();
  public long Seguro { get { return Temporales + Caches.Sum(c => c.Bytes); } }
}

static class Espacio {
  public static InformeDisco Ultimo;
  const int EnLaNube = 0x1000 | 0x400000;     // OneDrive y parecidos: se ven, pero no ocupan aquí
  // Los nombres con los que casi todos los programas guardan lo que pueden volver a crear.
  static readonly Regex Rehace = new Regex(@"^(cache|caches|code cache|gpucache|shadercache|grshadercache|dawncache|dawngraphitecache|dawnwebgpucache|cache2|inetcache|npm-cache|pip-cache|crashdumps|crash reports|dxcache|glcache)$", RegexOptions.IgnoreCase);
  static readonly Regex Instalador_ = new Regex(@"^\.(exe|msi|msix|iso)$", RegexOptions.IgnoreCase);

  sealed class Paseo {
    public InformeDisco I;
    public string Perfil, Datos, Descargas;
    public DateTime Ahora;
    public Dictionary<string, long> Tam = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
  }
  static bool Dentro(string ruta, string de) { return de != null && ruta.StartsWith(de.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); }

  static long Medir(DirectoryInfo d, int nivel, bool programa, bool cache, Paseo p) {
    long suma = 0;
    try {
      if (nivel > 0 && (d.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
      var archivos = d.GetFiles();
      // Los archivos grandes de un juego o programa no se proponen sueltos: se quita entero o no se toca.
      programa |= d.Name.StartsWith(".") || archivos.Any(f => f.Extension.Equals(".dll", StringComparison.OrdinalIgnoreCase));
      bool mia = Dentro(d.FullName + "\\", p.Perfil) && !Dentro(d.FullName + "\\", p.Datos);
      foreach (var f in archivos) {
        if (((int)f.Attributes & (EnLaNube | (int)FileAttributes.ReparsePoint)) != 0) continue;
        p.I.Archivos++;
        suma += f.Length;
        if (cache || programa || !mia) continue;
        var b = new Bulto { Ruta = f.FullName, Nombre = f.Name, Bytes = f.Length, Fecha = f.LastWriteTime };
        if (Dentro(f.FullName, p.Descargas) && Instalador_.IsMatch(f.Extension) && f.CreationTime < p.Ahora.AddDays(-14)) p.I.Instaladores.Add(b);
        else if (f.Length > 200L << 20) p.I.Grandes.Add(b);
      }
      foreach (var s in d.GetDirectories()) {
        bool rehace = !cache && Dentro(s.FullName, p.Datos) && Rehace.IsMatch(s.Name);
        var t = Medir(s, nivel + 1, programa, cache || rehace, p);
        if (rehace && t > 20L << 20) p.I.Caches.Add(new Bulto { Ruta = s.FullName, Nombre = DeQuien(s.FullName, p.Datos), Bytes = t });
        suma += t;
      }
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
    if (nivel <= 6 && !cache) p.Tam[d.FullName] = suma;
    return suma;
  }
  // AppData\Local\Google\Chrome\User Data\… → «Google Chrome».
  public static string DeQuien(string ruta, string datos) {
    var l = ruta.Substring(datos.TrimEnd('\\').Length + 1).Split('\\').Skip(1).TakeWhile(x => !Rehace.IsMatch(x) && x != "User Data" && x != "Profiles").Take(2).ToArray();
    return l.Length == 0 ? Path.GetFileName(ruta) : l.Length == 2 && l[1].StartsWith(l[0], StringComparison.OrdinalIgnoreCase) ? l[1] : String.Join(" ", l);
  }
  // Baja por la carpeta grande hasta donde de verdad está el peso: «Usuarios» no dice nada, «Descargas» sí.
  static Bulto Concretar(string ruta, Dictionary<string, long> tam) {
    for (;;) {
      var pre = ruta.TrimEnd('\\') + "\\";
      var hija = tam.Where(k => k.Key.Length > pre.Length && k.Key.StartsWith(pre, StringComparison.OrdinalIgnoreCase) && k.Key.IndexOf('\\', pre.Length) < 0).OrderByDescending(k => k.Value).FirstOrDefault();
      if (hija.Key == null || hija.Value < tam[ruta] * 0.6) return new Bulto { Ruta = ruta, Nombre = Path.GetFileName(ruta.TrimEnd('\\')), Bytes = tam[ruta] };
      ruta = hija.Key;
    }
  }

  // Para contestar sin hacer esperar: lo último que se midió o, si no hay, lo que dé tiempo. El repaso sigue por detrás para la próxima.
  static System.Threading.Tasks.Task repaso;
  static readonly object cerrojo = new object();
  public static InformeDisco Rapido(int ms = 4000) {
    if (Ultimo != null) return Ultimo;
    System.Threading.Tasks.Task t;
    lock (cerrojo) t = repaso = repaso == null || repaso.IsCompleted ? System.Threading.Tasks.Task.Factory.StartNew(() => {
      try { Mirar(); } catch (Exception ex) { Registro.Anotar("Repaso del disco: " + ex.Message); }
    }, System.Threading.Tasks.TaskCreationOptions.LongRunning) : repaso;
    t.Wait(ms);
    return Ultimo ?? new InformeDisco();
  }

  // raices: por defecto, los discos internos menos la carpeta de Windows, que se cuida sola.
  public static InformeDisco Mirar(string[] raices = null, string perfil = null) {
    var unidad = Path.GetPathRoot(Environment.SystemDirectory);
    var p = new Paseo { I = new InformeDisco(), Ahora = DateTime.Now, Perfil = perfil ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
    p.Datos = Path.Combine(p.Perfil, "AppData"); p.Descargas = Path.Combine(p.Perfil, "Downloads");
    var i = p.I;
    if (raices == null) {
      var viejo = Path.Combine(unidad, "Windows.old");
      foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) {
        i.Libre += d.Name == unidad ? d.AvailableFreeSpace : 0; i.Total += d.Name == unidad ? d.TotalSize : 0;
        try {
          foreach (var s in d.RootDirectory.GetDirectories())
            if (!s.Name.StartsWith("$") && !(d.Name == unidad && s.Name.Equals("Windows", StringComparison.OrdinalIgnoreCase))) {
              var t = Medir(s, 1, false, false, p);
              if (s.FullName.Equals(viejo, StringComparison.OrdinalIgnoreCase)) i.WindowsViejo = t;
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
      }
      i.Temporales = global::Temporales.Buscar(global::Temporales.Carpeta).Sum(f => f.Length);
      i.Papelera = EnPapelera();
      Programas(i, p.Tam);
    } else foreach (var r in raices) Medir(new DirectoryInfo(r), 1, false, false, p);
    // Lo de dentro de Temp ya cuenta como temporal.
    i.Caches = i.Caches.Where(c => !Dentro(c.Ruta, global::Temporales.Carpeta) || raices != null).OrderByDescending(c => c.Bytes).ToList();
    i.Grandes = i.Grandes.OrderByDescending(b => b.Bytes).Take(20).ToList();
    i.Instaladores = i.Instaladores.OrderByDescending(b => b.Bytes).ToList();
    // Se reparte lo mayor: cada carpeta gorda se concreta y no se cuenta otra vez la de encima.
    // AppData se mira por programas: «Local» no le dice nada a nadie.
    var encima = new HashSet<string>(new[] { p.Perfil, Path.Combine(p.Datos, "Local"), Path.Combine(p.Datos, "Roaming"), Path.Combine(p.Datos, "LocalLow") }, StringComparer.OrdinalIgnoreCase);
    var niveles = p.Tam.Where(k => { var padre = Path.GetDirectoryName(k.Key); return padre != null && (encima.Contains(padre) || Path.GetPathRoot(k.Key) == padre); })
      .Where(k => !Dentro(p.Perfil, k.Key) && !k.Key.Equals(p.Datos, StringComparison.OrdinalIgnoreCase)).ToList();
    i.Carpetas = niveles.Where(k => k.Value > 300L << 20).Select(k => Concretar(k.Key, p.Tam)).OrderByDescending(b => b.Bytes).Take(6).ToList();
    if (raices == null) Ultimo = i;
    return i;
  }

  // ---------- programas: cuánto ocupan y cuándo se abrieron ----------
  static void Programas(InformeDisco i, Dictionary<string, long> tam) {
    var usos = Usos();
    foreach (var x in Instalados.Listar()) {
      long t;
      var sitio = (x.Carpeta ?? "").Trim('"', ' ').TrimEnd('\\');
      if (sitio.Length < 4 || !tam.TryGetValue(sitio, out t) || t == 0) t = x.Bytes;
      if (t == 0) continue;
      var u = sitio.Length < 4 ? new List<DateTime>() : usos.Where(k => Dentro(k.Key, sitio)).Select(k => k.Value).ToList();
      i.Programas.Add(new Bulto { Nombre = x.Nombre, Ruta = sitio, Bytes = t, Fecha = u.Count == 0 ? DateTime.MinValue : u.Max() });
    }
    i.Programas = i.Programas.OrderByDescending(b => b.Bytes).ToList();
  }
  public static string Rot13(string s) {
    return new String(s.Select(c => c >= 'a' && c <= 'z' ? (char)('a' + (c - 'a' + 13) % 26) : c >= 'A' && c <= 'Z' ? (char)('A' + (c - 'A' + 13) % 26) : c).ToArray());
  }
  // Windows apunta cuándo se abrió cada programa desde el escritorio o el menú. No se guarda ni sale de aquí.
  static Dictionary<string, DateTime> Usos() {
    var r = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    var sitios = new Dictionary<string, string> { { "{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.GetEnvironmentVariable("ProgramW6432") }, { "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) } };
    using (var k = Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count"))
      if (k != null) foreach (var n in k.GetValueNames()) {
        var b = k.GetValue(n) as byte[];
        if (b == null || b.Length < 68) continue;
        var cuando = BitConverter.ToInt64(b, 60);
        var ruta = Rot13(n);
        foreach (var s in sitios) if (s.Value != null) ruta = ruta.Replace(s.Key, s.Value);
        if (cuando > 0 && ruta.Contains(":\\")) r[ruta] = DateTime.FromFileTime(cuando);
      }
    return r;
  }
  // Solo lo que consta que se abrió y hace mucho: de lo que Windows no sabe nada no se dice nada.
  public static List<Bulto> Olvidados(InformeDisco i, DateTime ahora, long desde = 200L << 20) {
    return i.Programas.Where(b => b.Bytes > desde && b.Fecha > DateTime.MinValue && b.Fecha < ahora.AddDays(-90)).ToList();
  }

  public static Contestacion Sugerir(InformeDisco i) {
    var l = Olvidados(i, DateTime.Now, 20L << 20).OrderByDescending(b => b.Bytes).Take(8).ToList();
    if (l.Count == 0) return new Contestacion { Texto = "No veo ninguno que lleves más de tres meses sin abrir. Solo cuento los que Windows tiene apuntados." }.Con("Ver todos mis programas", "pagina:10");
    var r = new Contestacion { Texto = "Yo quitaría los que ya no uses. Quitarlos todos libera " + Tam(l.Sum(b => b.Bytes)) + ":\n" + String.Join("\n", l.Select(b => "• " + b.Nombre + ", " + Tam(b.Bytes) + ", sin abrir desde " + Hace(b.Fecha) + ".")) };
    foreach (var b in l) r.Con("Quitar " + Corto(b.Nombre, 22), "hacer:desinstalar|" + b.Nombre);
    return r;
  }

  // ---------- quitar ----------
  static bool EnUso(string carpeta) {
    // shortcut: mira los 40 archivos cambiados más recientemente; un programa abierto siempre tiene cogido alguno de esos.
    try {
      foreach (var f in new DirectoryInfo(carpeta).GetFiles("*", SearchOption.AllDirectories).OrderByDescending(f => f.LastWriteTime).Take(40))
        using (new FileStream(f.FullName, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
      return false;
    } catch (IOException) { return true; } catch (UnauthorizedAccessException) { return true; }
  }
  // Vacía lo que los programas vuelven a crear. Lo de un programa abierto se deja: podría estropearle algo.
  public static long VaciarCaches(InformeDisco i, List<string> abiertos, string datos = null) {
    long libre = 0;
    datos = datos ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData");
    foreach (var c in i.Caches.ToList()) {
      if (!Dentro(c.Ruta, datos) || !Rehace.IsMatch(Path.GetFileName(c.Ruta)) || !Directory.Exists(c.Ruta)) continue;
      if (EnUso(c.Ruta)) { if (!abiertos.Contains(c.Nombre)) abiertos.Add(c.Nombre); continue; }
      libre += Vaciar(new DirectoryInfo(c.Ruta));
      i.Caches.Remove(c);
    }
    Registro.Anotar("Cachés: " + libre + " bytes; abiertos: " + String.Join(", ", abiertos));
    return libre;
  }
  static long Vaciar(DirectoryInfo d) {
    long n = 0;
    try {
      if ((d.Attributes & FileAttributes.ReparsePoint) != 0) return 0;
      foreach (var f in d.GetFiles()) try { var t = f.Length; f.Delete(); n += t; } catch (IOException) { } catch (UnauthorizedAccessException) { }
      foreach (var s in d.GetDirectories()) { n += Vaciar(s); try { s.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
    return n;
  }
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct Operacion { public IntPtr Ventana; public uint Que; public string De, A; public ushort Modo; public bool Cancelada; public IntPtr Nombres; public string Titulo; }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref Operacion o);
  // Sin preguntas ni sonidos, pero si no cabe en la papelera Windows avisa antes de borrarlo del todo (0x4000).
  public static bool Tirar(string ruta) {
    var o = new Operacion { Que = 3, De = ruta + "\0", Modo = 0x40 | 0x10 | 0x4000 };
    return SHFileOperation(ref o) == 0 && !o.Cancelada && !File.Exists(ruta) && !Directory.Exists(ruta);
  }
  // Solo lo que el propio análisis ha enseñado, y siempre a la papelera: se puede recuperar.
  public static string APapelera(string ruta) {
    var i = Ultimo;
    var b = i == null ? null : i.Grandes.Concat(i.Instaladores).FirstOrDefault(x => x.Ruta == ruta);
    if (b == null) return "Ese archivo no está en el último análisis. Pídeme otra vez que libere espacio.";
    if (!File.Exists(ruta)) return "Ese archivo ya no está.";
    if (!Tirar(ruta)) return "No lo he quitado: está en uso o lo has cancelado.";
    i.Grandes.Remove(b); i.Instaladores.Remove(b);
    return "«" + b.Nombre + "» está en la papelera. El espacio (" + Tam(b.Bytes) + ") se libera al vaciarla.";
  }
  [StructLayout(LayoutKind.Sequential)] struct Papelera_ { public int Tam; public long Bytes, Cuantos; }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string raiz, ref Papelera_ p);
  public static long EnPapelera() {
    var p = new Papelera_ { Tam = Marshal.SizeOf(typeof(Papelera_)) };
    return SHQueryRecycleBin(null, ref p) == 0 ? p.Bytes : 0;
  }

  // ---------- contarlo ----------
  public static string Tam(long b) { return b >= 1L << 30 ? (b / 1073741824.0).ToString("0.0") + " GB" : (b >> 20) + " MB"; }
  static string Hace(DateTime f) { var d = (DateTime.Now - f).TotalDays; return d > 700 ? "hace " + (int)(d / 365) + " años" : d > 60 ? "hace " + (int)(d / 30) + " meses" : "hace " + (int)d + " días"; }
  static string Corto(string s, int n) { return s.Length <= n ? s : s.Substring(0, n - 1) + "…"; }
  static string Sitio(string ruta) {
    var c = Path.GetFileName(Path.GetDirectoryName(ruta));
    var n = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "Downloads", "Descargas" }, { "Documents", "Documentos" }, { "Desktop", "Escritorio" }, { "Videos", "Vídeos" }, { "Pictures", "Imágenes" }, { "Music", "Música" } };
    return n.ContainsKey(c) ? n[c] : c;
  }
  // «Descargas», «Google Chrome», «Steam» o, si no se conoce, «Horizonte › paquete».
  static string Lugar(string ruta) {
    var datos = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData");
    var perfil = Path.GetDirectoryName(datos);
    if (Dentro(ruta, datos)) return DeQuien(ruta, datos);
    var l = (Dentro(ruta, perfil) ? ruta.Substring(perfil.Length + 1) : ruta.Substring(Path.GetPathRoot(ruta).Length)).Split('\\').SkipWhile(x => x.StartsWith("Program Files") || x == "ProgramData").ToArray();
    if (l.Length == 0) return "programas";
    var primero = Sitio(Path.Combine("C:\\", l[0], "x"));
    return l.Length == 1 ? primero : primero + " › " + l.Last();
  }
  public static Contestacion Contar(InformeDisco i) {
    var r = new Contestacion();
    var t = new StringBuilder("Te quedan " + Tam(i.Libre) + " de " + Tam(i.Total) + (i.Libre < i.Total * 0.1 ? ", muy justo." : i.Libre < i.Total * 0.2 ? ", algo justo." : ", vas bien.") + " He mirado " + i.Archivos.ToString("N0", new System.Globalization.CultureInfo("es-ES")) + " archivos.");
    if (i.Carpetas.Count > 0) t.Append("\nLo que más ocupa: " + String.Join(", ", i.Carpetas.Take(4).Select(c => Lugar(c.Ruta) + " (" + Tam(c.Bytes) + ")")) + ".");
    if (i.Seguro > 50L << 20) {
      var de = i.Caches.GroupBy(c => c.Nombre).Select(g => Tuple.Create(g.Key, g.Sum(c => c.Bytes))).OrderByDescending(g => g.Item2).Take(3).Select(g => g.Item1 + " " + Tam(g.Item2)).ToList();
      if (i.Temporales > 20L << 20) de.Insert(0, "temporales viejos " + Tam(i.Temporales));
      t.Append("\n\nPuedo quitar " + Tam(i.Seguro) + " sin que pierdas nada tuyo: " + String.Join(", ", de) + ". Los programas lo vuelven a crear si lo necesitan.");
      r.Con("Liberar " + Tam(i.Seguro), "hacer:liberar");
    }
    var tuyo = new List<string>();
    foreach (var b in i.Grandes.Take(3)) {
      tuyo.Add("• «" + Corto(b.Nombre, 40) + "», " + Tam(b.Bytes) + ", en " + Sitio(b.Ruta) + ", sin cambios desde " + Hace(b.Fecha) + ".");
      r.Con("Tirar «" + Corto(b.Nombre, 22) + "»", "hacer:tirar|" + b.Ruta);
    }
    if (i.Instaladores.Sum(b => b.Bytes) > 100L << 20) {
      var b = i.Instaladores[0];
      tuyo.Add("• " + i.Instaladores.Count + " instaladores viejos en Descargas, " + Tam(i.Instaladores.Sum(x => x.Bytes)) + ". Una vez instalado el programa ya no hacen falta.");
      r.Con("Tirar «" + Corto(b.Nombre, 22) + "»", "hacer:tirar|" + b.Ruta);
    }
    foreach (var b in Olvidados(i, DateTime.Now).Take(2)) {
      tuyo.Add("• " + b.Nombre + ", " + Tam(b.Bytes) + ". Windows no tiene apuntado que lo abras desde " + Hace(b.Fecha) + ".");
      r.Con("Quitar " + Corto(b.Nombre, 22), "hacer:desinstalar|" + b.Nombre);
    }
    if (i.Papelera > 50L << 20) { tuyo.Add("• La papelera guarda " + Tam(i.Papelera) + "."); r.Con("Vaciar la papelera", "hacer:papelera"); }
    if (i.WindowsViejo > 1L << 30) { tuyo.Add("• Queda la versión anterior de Windows, " + Tam(i.WindowsViejo) + ". Sirve para volver atrás."); r.Con("Quitar el Windows anterior", "ms-settings:storagesense"); }
    if (tuyo.Count > 0) t.Append("\n\nEsto lo decides tú:\n" + String.Join("\n", tuyo));
    else if (i.Programas.Count > 0) t.Append("\n\nTus programas más grandes: " + String.Join(", ", i.Programas.Take(3).Select(b => b.Nombre + " (" + Tam(b.Bytes) + ")")) + ".");
    r.Texto = t.ToString();
    return r;
  }
  // Para la IA de este equipo: los totales, sin los archivos sueltos.
  public static string Resumen(InformeDisco i) {
    return "Disco: libres " + Tam(i.Libre) + " de " + Tam(i.Total) + "\nCarpetas mayores: " + String.Join(", ", i.Carpetas.Take(5).Select(c => Lugar(c.Ruta) + " " + Tam(c.Bytes))) +
      "\nSe puede quitar sin perder nada: " + Tam(i.Seguro) + "\nPapelera: " + Tam(i.Papelera) + "\nProgramas mayores: " + String.Join(", ", i.Programas.Take(5).Select(b => b.Nombre + " " + Tam(b.Bytes)));
  }
}
