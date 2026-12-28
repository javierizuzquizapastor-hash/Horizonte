// Utilidades para archivos: qué ocupa cada carpeta, repetidos, ordenar, renombrar, comprimir y borrar del todo.
// Lo que quita algo va a la papelera y lo que mueve o cambia nombres se puede deshacer. El borrado seguro es la única excepción, y lo avisa.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

static class Archivos {
  static readonly string Perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
  const int NoAqui = 0x1000 | 0x400000 | 0x400;     // en la nube o enlaces: abrirlos los descargaría o se contarían dos veces
  static bool Aqui(FileSystemInfo f) { return ((int)f.Attributes & NoAqui) == 0; }
  static string Tam(long b) { return b >= 1 << 20 ? Espacio.Tam(b) : (b >> 10) + " KB"; }

  // ---------- mapa ----------
  public sealed class Trozo { public string Ruta, Nombre; public long Bytes; public bool Carpeta; public Rect Sitio; }
  static Dictionary<string, long> pesos;
  static long Pesar(DirectoryInfo d, int nivel, Dictionary<string, long> en) {
    long n = 0;
    try {
      foreach (var f in d.GetFiles()) if (((int)f.Attributes & NoAqui) == 0) n += f.Length;
      var hijas = d.GetDirectories().Where(Aqui).ToList();
      if (nivel < 2) { var partes = new long[hijas.Count]; Parallel.For(0, hijas.Count, new ParallelOptions { MaxDegreeOfParallelism = 3 }, i => partes[i] = Pesar(hijas[i], nivel + 1, en)); n += partes.Sum(); }
      else foreach (var s in hijas) n += Pesar(s, nivel + 1, en);
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
    if (nivel < 9) lock (en) en[d.FullName] = n;
    return n;
  }
  public static List<Trozo> Dentro(string carpeta) {
    var d = new DirectoryInfo(carpeta);
    var l = new List<Trozo>();
    foreach (var s in d.GetDirectories().Where(Aqui)) { long n; if (!pesos.TryGetValue(s.FullName, out n)) n = Pesar(s, 9, pesos); l.Add(new Trozo { Ruta = s.FullName, Nombre = s.Name, Bytes = n, Carpeta = true }); }
    foreach (var f in d.GetFiles().Where(Aqui)) l.Add(new Trozo { Ruta = f.FullName, Nombre = f.Name, Bytes = f.Length });
    return l.Where(t => t.Bytes > 0).OrderByDescending(t => t.Bytes).ToList();
  }
  // Reparte el rectángulo en trozos proporcionales, lo más cuadrados posible.
  public static void Repartir(List<Trozo> l, Rect r) {
    double total = l.Sum(t => (double)t.Bytes);
    if (total <= 0) return;
    double k = r.Width * r.Height / total;
    int i = 0;
    while (i < l.Count) {
      double lado = Math.Max(1e-6, Math.Min(r.Width, r.Height)), suma = 0, peor = double.MaxValue;
      int j = i;
      while (j < l.Count) {
        double s = suma + l[j].Bytes * k, mayor = l[i].Bytes * k, menor = l[j].Bytes * k;
        double p = Math.Max(lado * lado * mayor / (s * s), s * s / (lado * lado * Math.Max(1e-9, menor)));
        if (j > i && p > peor) break;
        peor = p; suma = s; j++;
      }
      double ancho = suma / lado, en = 0;
      bool alto = r.Width >= r.Height;
      for (int n = i; n < j; n++) {
        double largo = l[n].Bytes * k / Math.Max(1e-9, ancho);
        l[n].Sitio = alto ? new Rect(r.X, r.Y + en, ancho, largo) : new Rect(r.X + en, r.Y, largo, ancho);
        en += largo;
      }
      r = alto ? new Rect(r.X + ancho, r.Y, Math.Max(0, r.Width - ancho), r.Height) : new Rect(r.X, r.Y + ancho, r.Width, Math.Max(0, r.Height - ancho));
      i = j;
    }
  }
  public static void Mapa(Panel en, Ventana v) {
    Ui.Rotulo(en, "Mapa del disco");
    var estado = Ui.Texto(en, "Mirando todas las carpetas. Tarda más o menos un minuto…");
    var arriba = new WrapPanel();
    en.Children.Add(arriba);
    var lienzo = new Canvas { Height = 380, ClipToBounds = true };
    en.Children.Add(lienzo);
    var raiz = Path.GetPathRoot(Environment.SystemDirectory);
    Action<string> ver = null;
    ver = carpeta => {
      var l = Dentro(carpeta);
      long todo = l.Sum(t => t.Bytes);
      arriba.Children.Clear();
      if (carpeta != raiz) Ui.Icono(arriba, "\uE72B", "Volver", () => ver(Path.GetDirectoryName(carpeta)));
      Ui.Icono(arriba, "\uE838", "Abrir esta carpeta", () => Process.Start(Entorno.Sistema("explorer.exe"), "\"" + carpeta + "\""));
      Ui.Texto(arriba, carpeta + " · " + Tam(todo)).VerticalAlignment = VerticalAlignment.Center;
      estado.Text = "Pulsa una carpeta para entrar. Cuanto más grande, más ocupa.";
      lienzo.Children.Clear();
      var visibles = l.Where(t => t.Bytes > todo * 0.004).Take(60).ToList();
      Repartir(visibles, new Rect(0, 0, Math.Max(200, lienzo.ActualWidth), lienzo.Height));
      foreach (var uno in visibles) {
        var t = uno;
        var texto = new TextBlock { Text = t.Nombre + "\n" + Tam(t.Bytes), FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 4, 4, 2), Visibility = t.Sitio.Width > 54 && t.Sitio.Height > 34 ? Visibility.Visible : Visibility.Collapsed };
        var b = new Button { Content = texto, Width = Math.Max(1, t.Sitio.Width - 3), Height = Math.Max(1, t.Sitio.Height - 3), MinHeight = 0, MinWidth = 0, Margin = new Thickness(0), Padding = new Thickness(0),
          HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top, ToolTip = t.Nombre + " · " + Tam(t.Bytes) };
        AutomationProperties.SetName(b, t.Nombre + ", " + Tam(t.Bytes));
        if (t.Carpeta) b.SetResourceReference(Control.BorderBrushProperty, "Acento"); else b.Opacity = 0.75;
        b.Click += (s, e) => Ui.Intentar(() => { if (t.Carpeta) ver(t.Ruta); else Process.Start(Entorno.Sistema("explorer.exe"), "/select,\"" + t.Ruta + "\""); });
        Canvas.SetLeft(b, t.Sitio.X); Canvas.SetTop(b, t.Sitio.Y);
        lienzo.Children.Add(b);
      }
      Estilo.Aparecer(lienzo, 0, 8);
    };
    Piezas.Correr(null, estado, d => { d("Mirando todas las carpetas. Tarda más o menos un minuto…"); if (pesos == null) { var p = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); Pesar(new DirectoryInfo(raiz), 0, p); pesos = p; } return true; }, x => { if (lienzo.IsLoaded) ver(raiz); else pesos = null; });
    lienzo.Unloaded += (s, e) => pesos = null;   // son muchos datos: cerrado no se guardan
  }

  // ---------- repetidos ----------
  static string Huella(string f, bool entera) {
    using (var h = SHA256.Create())
    using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) {
      if (entera) return Convert.ToBase64String(h.ComputeHash(s));
      var b = new byte[65536];
      int n = s.Read(b, 0, b.Length);
      return Convert.ToBase64String(h.ComputeHash(b, 0, n));
    }
  }
  static void Reunir(DirectoryInfo d, long minimo, List<FileInfo> l) {
    try {
      l.AddRange(d.GetFiles().Where(f => f.Length >= minimo && Aqui(f)));
      foreach (var s in d.GetDirectories()) if (Aqui(s) && !s.Name.StartsWith(".") && s.Name != "AppData" && s.Name != "node_modules") Reunir(s, minimo, l);
    } catch (UnauthorizedAccessException) { } catch (IOException) { }
  }
  static List<List<FileInfo>> Partir(IEnumerable<List<FileInfo>> grupos, bool entera) {
    return grupos.SelectMany(g => g.GroupBy(f => { try { return Huella(f.FullName, entera); } catch (IOException) { return Guid.NewGuid().ToString(); } catch (UnauthorizedAccessException) { return Guid.NewGuid().ToString(); } }).Where(x => x.Count() > 1).Select(x => x.ToList())).ToList();
  }
  // Iguales byte a byte: primero por tamaño, luego por el principio y al final enteros. El más antiguo va primero.
  public static List<List<FileInfo>> Repetidos(string carpeta, long minimo = 1 << 20) {
    var l = new List<FileInfo>();
    Reunir(new DirectoryInfo(carpeta), minimo, l);
    var g = l.GroupBy(f => f.Length).Where(x => x.Count() > 1).Select(x => x.ToList());
    return Partir(Partir(g, false), true).Select(x => x.OrderBy(f => f.CreationTimeUtc).ThenBy(f => f.FullName.Length).ToList()).OrderByDescending(x => x[0].Length * (x.Count - 1)).ToList();
  }
  // Tira una copia solo si queda otra igual en su sitio.
  public static bool TirarCopia(FileInfo f, IEnumerable<FileInfo> grupo) {
    return grupo.Any(x => x.FullName != f.FullName && File.Exists(x.FullName) && new FileInfo(x.FullName).Length == f.Length) && Espacio.Tirar(f.FullName);
  }
  public static void VistaRepetidos(Panel en, Ventana v) {
    Ui.Rotulo(en, "Archivos repetidos");
    var estado = Ui.Texto(en, "Busca archivos idénticos de más de 1 MB. Las copias que quites van a la papelera.");
    var fila = new WrapPanel();
    en.Children.Add(fila);
    var lista = new StackPanel();
    en.Children.Add(lista);
    Action<List<List<FileInfo>>> pintar = grupos => {
      lista.Children.Clear();
      long sobra = grupos.Sum(g => g[0].Length * (g.Count - 1));
      estado.Text = grupos.Count == 0 ? "No hay archivos repetidos." : "Hay " + grupos.Count + " repetidos: " + Tam(sobra) + " de más. Se queda siempre el más antiguo.";
      foreach (var uno in grupos.Take(40)) {
        var g = uno;
        var caja = new StackPanel();
        Ui.Rotulo(caja, g[0].Name + " · " + Tam(g[0].Length));
        for (int i = 0; i < g.Count; i++) {
          var f = g[i];
          var abrir = Piezas.Acc("\uE838", "Ver en su carpeta", () => Process.Start(Entorno.Sistema("explorer.exe"), "/select,\"" + f.FullName + "\""));
          DockPanel r = null;
          r = i == 0 ? Piezas.Renglon(caja, "Se queda", f.DirectoryName, abrir) : Piezas.Renglon(caja, "Copia", f.DirectoryName, abrir, Piezas.Acc("\uE74D", "Tirar esta copia a la papelera", () => {
            if (TirarCopia(f, g)) { caja.Children.Remove(r); Notita.Decir("En la papelera."); } else Notita.Decir("No lo he quitado: está en uso o ya no hay otra igual.");
          }));
        }
        lista.Children.Add(caja);
      }
    };
    Action<string> mirar = c => Piezas.Correr(null, estado, d => { d("Comparando archivos…"); return Repetidos(c); }, pintar);
    Ui.Boton(fila, "Buscar en mis carpetas", () => mirar(Perfil)).Style = Estilo.De("Principal");
    Ui.Boton(fila, "Elegir carpeta", () => { var c = Piezas.Carpeta(Perfil); if (c != null) mirar(c); });
  }

  // ---------- mover y renombrar, con vuelta atrás ----------
  public sealed class Mudanza { public string Que = ""; public List<string[]> Pasos = new List<string[]>(); }   // de dónde, a dónde
  static string Fichero { get { return Entorno.Ruta("mudanzas.json"); } }
  public static List<Mudanza> Hechas() { return Guardado.Leer<List<Mudanza>>(Fichero); }
  static readonly Dictionary<string, string> Tipos = new Dictionary<string, string> { { "Fotos", "jpg jpeg png gif bmp webp heic tif tiff svg raw" }, { "Vídeos", "mp4 mkv mov avi webm wmv m4v" }, { "Música", "mp3 wav flac m4a ogg opus aac wma" },
    { "Documentos", "pdf doc docx xls xlsx ppt pptx txt odt ods odp rtf csv md epub" }, { "Comprimidos", "zip rar 7z tar gz iso" }, { "Programas", "exe msi msix appx apk" } };
  public static string Tipo(string f) { var e = Path.GetExtension(f).TrimStart('.').ToLowerInvariant(); return e.Length == 0 ? null : Tipos.Where(t => t.Value.Split(' ').Contains(e)).Select(t => t.Key).FirstOrDefault(); }
  public static string Libre(string destino) {
    if (!File.Exists(destino)) return destino;
    for (int i = 2; ; i++) { var n = Path.Combine(Path.GetDirectoryName(destino), Path.GetFileNameWithoutExtension(destino) + " (" + i + ")" + Path.GetExtension(destino)); if (!File.Exists(n)) return n; }
  }
  static bool Llevar(string de, string a) {
    if (!File.Exists(de)) return false;
    try { Directory.CreateDirectory(Path.GetDirectoryName(a)); File.Move(de, a); return true; }
    catch (IOException ex) { Registro.Anotar("Mover: " + ex.Message); } catch (UnauthorizedAccessException ex) { Registro.Anotar("Mover: " + ex.Message); }
    return false;
  }
  static void Apuntar(string que, List<string[]> pasos) {
    if (pasos.Count == 0) return;
    var l = Hechas(); l.Add(new Mudanza { Que = que, Pasos = pasos }); if (l.Count > 20) l.RemoveAt(0); Guardado.Escribir(Fichero, l);
  }
  public static int Mover(string que, IEnumerable<string[]> pasos) {
    var hechos = new List<string[]>();
    // Aunque algo falle a medias, lo movido hasta ahí queda apuntado y se puede deshacer.
    try { foreach (var p in pasos) { var a = Libre(p[1]); if (Llevar(p[0], a)) hechos.Add(new[] { p[0], a }); } } finally { Apuntar(que, hechos); }
    return hechos.Count;
  }
  // Todos a la vez, pasando por un nombre provisional: así «1» puede llamarse «2» aunque «2» también cambie.
  // Al que no pueda se le devuelve su nombre. Da de dónde y a dónde ha ido cada uno.
  static List<string[]> Trasladar(IEnumerable<string[]> pasos) {
    var medio = new List<string[]>();
    var hechos = new List<string[]>();
    foreach (var p in pasos) { var t = p[0] + ".hz" + Guid.NewGuid().ToString("N").Substring(0, 6); if (Llevar(p[0], t)) medio.Add(new[] { p[0], p[1], t }); }
    foreach (var p in medio.Where(p => !Llevar(p[2], p[1])).ToList()) {
      medio.Remove(p);
      var a = Libre(p[0]);
      if (Llevar(p[2], a) && a != p[0]) hechos.Add(new[] { p[0], a });   // su nombre ya lo tiene otro
    }
    hechos.AddRange(medio.Select(p => new[] { p[0], p[1] }));
    return hechos;
  }
  public static int CambiarNombres(List<string[]> plan) { var hechos = Trasladar(plan); Apuntar("Cambiar nombres", hechos); return hechos.Count; }
  public static string Deshacer() {
    var l = Hechas();
    if (l.Count == 0) return "No hay nada que deshacer.";
    var m = l[l.Count - 1];
    var estan = m.Pasos.Where(p => File.Exists(p[1])).ToList();
    var hechos = Trasladar(estan.Select(p => new[] { p[1], p[0] })).ToDictionary(h => h[0], h => h[1]);
    var quedan = estan.Select(p => { string a; return new[] { p[0], hechos.TryGetValue(p[1], out a) ? a : p[1] }; }).Where(p => p[0] != p[1]).ToList();
    int n = estan.Count - quedan.Count;
    foreach (var d in m.Pasos.Select(p => Path.GetDirectoryName(p[1])).Distinct()) try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    l.RemoveAt(l.Count - 1);
    // Lo que no ha podido volver sigue apuntado. Si no se ha podido con ninguno, deja pasar a los cambios de antes.
    m.Pasos = quedan;
    if (quedan.Count > 0) l.Insert(n > 0 ? l.Count : 0, m);
    Guardado.Escribir(Fichero, l);
    return (n == 1 ? "1 archivo ha vuelto" : n + " archivos han vuelto") + " a su sitio." + (quedan.Count == 0 ? "" : " Con " + quedan.Count + " no se ha podido: están abiertos o su sitio lo ocupa otro. Ciérralos y pulsa Deshacer otra vez.");
  }
  public static List<string[]> Plan(string carpeta) {
    return new DirectoryInfo(carpeta).GetFiles().Where(f => Aqui(f) && (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 && Tipo(f.Name) != null && f.LastWriteTime < DateTime.Now.AddMinutes(-10))
      .Select(f => new[] { f.FullName, Path.Combine(carpeta, Tipo(f.Name), f.Name) }).ToList();
  }
  public static void Ordenar(Panel en, Ventana v) {
    Ui.Rotulo(en, "Ordenar una carpeta");
    var estado = Ui.Texto(en, "Reparte los archivos sueltos en carpetas: Fotos, Vídeos, Música, Documentos, Comprimidos y Programas. Se puede deshacer.");
    var fila = new WrapPanel();
    en.Children.Add(fila);
    Action<string> hacer = c => {
      var plan = Plan(c);
      if (plan.Count == 0) { estado.Text = "Ahí no hay nada que ordenar."; return; }
      var cuenta = String.Join(", ", plan.GroupBy(p => Path.GetFileName(Path.GetDirectoryName(p[1]))).Select(g => g.Key + " " + g.Count()));
      if (!Piezas.Seguro("Se van a ordenar " + plan.Count + " archivos de «" + Path.GetFileName(c) + "»:\n" + cuenta + "\n\n¿Adelante?")) return;
      estado.Text = "Ordenados " + Mover("Ordenar " + Path.GetFileName(c), plan) + " archivos. Si no te gusta, pulsa Deshacer.";
    };
    Ui.Boton(fila, "Ordenar Descargas", () => hacer(Path.Combine(Perfil, "Downloads"))).Style = Estilo.De("Principal");
    Ui.Boton(fila, "Otra carpeta", () => { var c = Piezas.Carpeta(Perfil); if (c != null) hacer(c); });
    Ui.Boton(fila, "Deshacer", () => estado.Text = Deshacer());
  }
  // Los nombres nuevos. {n} es el número y {nombre} el de antes; sin {n} ni {nombre} se numera al final para que no choquen.
  public static List<string[]> Nombres(List<string> archivos, string buscar, string poner, string plantilla) {
    var malos = Path.GetInvalidFileNameChars();
    var ya = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var l = new List<string[]>();
    int cifras = Math.Max(2, archivos.Count.ToString().Length);
    for (int i = 0; i < archivos.Count; i++) {
      string f = archivos[i], n = Path.GetFileNameWithoutExtension(f);
      if (!String.IsNullOrEmpty(buscar)) n = Regex.Replace(n, Regex.Escape(buscar), (poner ?? "").Replace("$", "$$"), RegexOptions.IgnoreCase);
      if (!String.IsNullOrWhiteSpace(plantilla)) {
        var p = plantilla.Contains("{n}") || plantilla.Contains("{nombre}") ? plantilla : plantilla + " {n}";
        n = p.Replace("{n}", (i + 1).ToString("D" + cifras)).Replace("{nombre}", n);
      }
      n = new string(n.Where(c => !malos.Contains(c)).ToArray()).Trim().TrimEnd('.');
      var a = Path.Combine(Path.GetDirectoryName(f), n + Path.GetExtension(f));
      if (n.Length == 0 || !ya.Add(a)) throw new InvalidOperationException("Con eso saldrían nombres vacíos o repetidos. Añade {n} para numerarlos.");
      if (!String.Equals(a, f, StringComparison.Ordinal)) l.Add(new[] { f, a });
    }
    var estos = new HashSet<string>(archivos, StringComparer.OrdinalIgnoreCase);
    var choca = l.FirstOrDefault(p => !estos.Contains(p[1]) && File.Exists(p[1]));
    if (choca != null) throw new InvalidOperationException("Ya hay un archivo llamado «" + Path.GetFileName(choca[1]) + "».");
    return l;
  }
  public static void Renombrar(Panel en, Ventana v) {
    Ui.Rotulo(en, "Cambiar muchos nombres");
    var archivos = new List<string>();
    var estado = Ui.Texto(en, "Elige varios archivos. Verás cómo quedan antes de cambiar nada.");
    var fila = new WrapPanel();
    en.Children.Add(fila);
    TextBox buscar = new TextBox(), poner = new TextBox(), plantilla = new TextBox();
    AutomationProperties.SetName(buscar, "Buscar en el nombre"); AutomationProperties.SetName(poner, "Cambiar por"); AutomationProperties.SetName(plantilla, "Nombre nuevo para todos");
    Ui.Pista(en, buscar, "Quitar o cambiar esto…");
    Ui.Pista(en, poner, "…por esto (vacío lo quita)");
    Ui.Pista(en, plantilla, "O un nombre para todos: Playa {n}");
    var muestra = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
    en.Children.Add(muestra);
    List<string[]> plan = null;
    Action ver = () => {
      muestra.Children.Clear();
      plan = null;
      if (archivos.Count == 0) return;
      try {
        plan = Nombres(archivos, buscar.Text, poner.Text, plantilla.Text);
        estado.Text = archivos.Count + " archivos elegidos, cambian " + plan.Count + ".";
        foreach (var p in plan.Take(6)) Piezas.Renglon(muestra, Path.GetFileName(p[1]), "antes: " + Path.GetFileName(p[0]));
      } catch (InvalidOperationException ex) { estado.Text = ex.Message; }
    };
    foreach (var c in new[] { buscar, poner, plantilla }) c.TextChanged += (s, e) => ver();
    Ui.Boton(fila, "Elegir archivos", () => {
      var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true };
      if (d.ShowDialog() == true) { archivos.Clear(); archivos.AddRange(d.FileNames.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase)); ver(); }
    });
    var abajo = new WrapPanel();
    en.Children.Add(abajo);
    Ui.Boton(abajo, "Cambiar nombres", () => {
      if (plan == null || plan.Count == 0) { estado.Text = "Elige archivos y escribe qué cambiar."; return; }
      int quiere = plan.Count, n = CambiarNombres(plan);
      archivos.Clear();
      plan = null;
      muestra.Children.Clear();
      estado.Text = "Cambiados " + n + " nombres." + (n == quiere ? "" : " Los demás están abiertos en algún programa y siguen como estaban.");
    }).Style = Estilo.De("Principal");
    Ui.Boton(abajo, "Deshacer", () => estado.Text = Deshacer());
  }

  // ---------- comprimir sin que se note ----------
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetCompressedFileSize(string f, out uint alto);
  public static long EnDisco(string carpeta) {
    long n = 0;
    try { foreach (var f in Directory.EnumerateFiles(carpeta, "*", SearchOption.AllDirectories)) { uint a, b = GetCompressedFileSize(f, out a); if (b != 0xFFFFFFFF || Marshal.GetLastWin32Error() == 0) n += ((long)a << 32) + b; } }
    catch (UnauthorizedAccessException) { } catch (IOException) { }
    return n;
  }
  public static string Comprimir(string carpeta, bool si) {
    if (carpeta.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase) || Path.GetPathRoot(carpeta) == carpeta) throw new InvalidOperationException("Esa carpeta es de Windows: no se toca.");
    long antes = EnDisco(carpeta);
    // La barra final escaparía las comillas de cierre.
    Proc.Salida("compact.exe", (si ? "/c" : "/u") + " /s:\"" + carpeta.TrimEnd('\\') + "\" /i /q /f /exe" + (si ? ":xpress8k" : "") + " *", 7200000);
    long ahora = EnDisco(carpeta);
    return si ? "Listo: ocupaba " + Tam(antes) + " y ahora " + Tam(ahora) + "." : "Está como antes: ocupa " + Tam(ahora) + ".";
  }
  public static void VistaComprimir(Panel en, Ventana v) {
    Ui.Rotulo(en, "Encoger una carpeta");
    var estado = Ui.Texto(en, "Windows puede guardar una carpeta ocupando menos y todo se abre igual. Va bien con juegos grandes. Al actualizarse el juego, esa parte vuelve a su tamaño. Ciérralo antes.");
    var fila = new WrapPanel();
    en.Children.Add(fila);
    Action<bool> hacer = si => { var c = Piezas.Carpeta(); if (c != null) Piezas.Correr(null, estado, d => { d("Trabajando. Con un juego grande puede tardar bastante…"); return Comprimir(c, si); }, r => estado.Text = r); };
    Ui.Boton(fila, "Encoger una carpeta", () => hacer(true)).Style = Estilo.De("Principal");
    Ui.Boton(fila, "Dejarla como antes", () => hacer(false));
  }

  // ---------- borrar sin que se pueda recuperar ----------
  public static void Destruir(string f) {
    var i = new FileInfo(f);
    i.Attributes = FileAttributes.Normal;
    using (var s = new FileStream(f, FileMode.Open, FileAccess.Write, FileShare.None))
    using (var r = new RNGCryptoServiceProvider()) {
      var b = new byte[1 << 20];
      for (long n = i.Length; n > 0; n -= b.Length) { r.GetBytes(b); s.Write(b, 0, (int)Math.Min(n, b.Length)); }
      s.Flush(true);
    }
    var otro = Path.Combine(i.DirectoryName, Guid.NewGuid().ToString("N"));
    File.Move(f, otro);
    File.Delete(otro);
  }
  public static void VistaDestruir(Panel en, Ventana v) {
    Ui.Rotulo(en, "Borrar para siempre");
    var estado = Ui.Texto(en, "Escribe encima de los archivos antes de borrarlos, para que no se puedan recuperar. No pasan por la papelera. En un disco SSD puede quedar algún resto: si vas a vender el equipo, usa «Restablecer este PC» de Windows.");
    Ui.Boton(en, "Elegir archivos y borrarlos", () => {
      var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true };
      if (d.ShowDialog() != true) return;
      if (MessageBox.Show("Se van a borrar para siempre " + d.FileNames.Length + " archivos:\n" + String.Join("\n", d.FileNames.Take(8).Select(Path.GetFileName)) + "\n\nNo se podrán recuperar de ninguna forma. ¿Seguro?", "Horizon PC", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes) return;
      Piezas.Correr(null, estado, x => { int n = 0; foreach (var f in d.FileNames) { Destruir(f); n++; } return n; }, n => estado.Text = "Borrados " + n + " archivos.");
    }).HorizontalAlignment = HorizontalAlignment.Left;
  }

  // ---------- restos de programas quitados ----------
  // Carpetas de datos grandes, sin tocar en medio año y que no se parecen a nada instalado ni abierto.
  public static List<Bulto> Restos(string datos, IEnumerable<string> conocidos, DateTime ahora) {
    var saben = conocidos.Select(c => Regex.Replace(Ayuda.Llano(c ?? ""), "[^a-z0-9]", "")).Where(c => c.Length > 2).Distinct().ToList();
    var l = new List<Bulto>();
    foreach (var zona in new[] { "Local", "Roaming" }) {
      var z = new DirectoryInfo(Path.Combine(datos, zona));
      if (!z.Exists) continue;
      foreach (var d in z.GetDirectories().Where(Aqui)) {
        var n = Regex.Replace(Ayuda.Llano(d.Name), "[^a-z0-9]", "");
        if (n.Length < 3 || Regex.IsMatch(n, "^(microsoft|windows|packages|temp|programs|horizonte|connecteddevicesplatform|comms|d3dscache|publishers|virtualstore|nvidia|amd|intel|google|mozilla|adobe|apple|identity|crashdumps|elevateddiagnostics)")) continue;
        if (saben.Any(c => c.Contains(n) || n.Contains(c))) continue;
        try {
          var fs = d.GetFiles("*", SearchOption.AllDirectories);
          long b = fs.Sum(f => f.Length);
          var ultima = fs.Length == 0 ? d.LastWriteTime : fs.Max(f => f.LastWriteTime);
          if (b > 20L << 20 && ultima < ahora.AddDays(-180)) l.Add(new Bulto { Ruta = d.FullName, Nombre = d.Name, Bytes = b, Fecha = ultima });
        } catch (UnauthorizedAccessException) { } catch (IOException) { }
      }
    }
    return l.OrderByDescending(b => b.Bytes).ToList();
  }
  public static void VistaRestos(Panel en, Ventana v) {
    Ui.Rotulo(en, "Restos de programas");
    var estado = Ui.Texto(en, "");
    var lista = new StackPanel();
    en.Children.Add(lista);
    Piezas.Correr(null, estado, d => {
      var saben = Instalados.Listar().SelectMany(p => new[] { p.Nombre, Path.GetFileName((p.Carpeta ?? "").Trim('"').TrimEnd('\\')) }).ToList();
      foreach (var p in Process.GetProcesses()) using (p) saben.Add(p.ProcessName);
      foreach (var r in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Path.Combine(Perfil, @"AppData\Local\Programs") })
        if (Directory.Exists(r)) saben.AddRange(Directory.GetDirectories(r).Select(Path.GetFileName));
      return Restos(Path.Combine(Perfil, "AppData"), saben, DateTime.Now);
    }, l => {
      estado.Text = l.Count == 0 ? "No veo restos de programas que ya no tengas." : "Parecen de programas que ya no están y no se tocan desde hace más de medio año. Si reconoces alguno, déjalo. Van a la papelera.";
      foreach (var uno in l.Take(20)) {
        var b = uno;
        DockPanel r = null;
        r = Piezas.Renglon(lista, b.Nombre + " · " + Tam(b.Bytes), "sin tocar desde " + b.Fecha.ToString("MMMM yyyy"), Piezas.Acc("\uE838", "Abrir la carpeta", () => Process.Start(Entorno.Sistema("explorer.exe"), "\"" + b.Ruta + "\"")),
          Piezas.Acc("\uE74D", "Tirar a la papelera", () => { if (Piezas.Seguro("¿Tirar «" + b.Nombre + "» a la papelera?") && Espacio.Tirar(b.Ruta)) lista.Children.Remove(r); }));
      }
    });
  }
}

// Cuánto ha cambiado el disco de una semana a otra, con lo que ya se mira una vez al día.
static class Crecimiento {
  public sealed class Dia { public DateTime Fecha; public long Libre; public Dictionary<string, long> Carpetas = new Dictionary<string, long>(); }
  static string Fichero { get { return Entorno.Ruta("crecimiento.json"); } }
  public static List<Dia> Todos() { return Guardado.Leer<List<Dia>>(Fichero); }
  public static void Apuntar(InformeDisco i) {
    var l = Todos().Where(d => d.Fecha.ToLocalTime().Date != i.Cuando.Date).ToList();
    var hoy = new Dia { Fecha = i.Cuando.ToUniversalTime(), Libre = i.Libre };
    foreach (var c in i.Carpetas) hoy.Carpetas[c.Ruta] = c.Bytes;
    l.Add(hoy);
    Guardado.Escribir(Fichero, l.Skip(Math.Max(0, l.Count - 60)).ToList());
  }
  // Con la medida de hace una semana o, si no la hay, la más antigua. null si solo hay una.
  public static Tuple<int, long, string, long> Comparar(List<Dia> l) {
    if (l.Count < 2) return null;
    var hoy = l[l.Count - 1];
    var antes = l.LastOrDefault(d => (hoy.Fecha - d.Fecha).TotalDays >= 6.5) ?? l[0];
    var mas = hoy.Carpetas.Where(c => antes.Carpetas.ContainsKey(c.Key)).Select(c => Tuple.Create(c.Key, c.Value - antes.Carpetas[c.Key])).OrderByDescending(c => c.Item2).FirstOrDefault();
    return Tuple.Create(Math.Max(1, (int)Math.Round((hoy.Fecha - antes.Fecha).TotalDays)), antes.Libre - hoy.Libre, mas == null ? null : mas.Item1, mas == null ? 0 : mas.Item2);
  }
  public static Contestacion Contar() {
    if (Espacio.Ultimo == null || (DateTime.Now - Espacio.Ultimo.Cuando).TotalHours > 6) Apuntar(Espacio.Mirar());
    var c = Comparar(Todos());
    if (c == null) return "Acabo de tomar la primera medida del disco. Pregúntame dentro de unos días y te diré qué ha crecido.";
    return new Contestacion { Texto = Frase(c) }.Con("Mirar qué ocupa", "hacer:temporales").Con("Ver el mapa", "util:mapa");
  }
  public static string Frase(Tuple<int, long, string, long> c) {
    var t = c.Item2 > 100L << 20 ? "En " + c.Item1 + " días se han llenado " + Espacio.Tam(c.Item2) + "." : c.Item2 < -(100L << 20) ? "En " + c.Item1 + " días se han liberado " + Espacio.Tam(-c.Item2) + "." : "En " + c.Item1 + " días el disco casi no ha cambiado.";
    if (c.Item4 > 100L << 20) t += " Lo que más ha crecido es «" + Path.GetFileName(c.Item3) + "»: " + Espacio.Tam(c.Item4) + " más.";
    return t;
  }
}
