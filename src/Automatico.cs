// Lo que Horizonte hace solo a ciertas horas o cuando pasa algo: luz cálida, claro y oscuro, fondos, descansos, ahorro y rutinas.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Win32 = Microsoft.Win32;

// La pantalla se vuelve más cálida cambiando la curva de color. Nada queda escrito: al salir, todo vuelve a su color.
static class Luz {
  [DllImport("gdi32.dll")] static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] rampa);
  [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
  [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
  public static bool Puesta { get; private set; }
  // 0 = normal, 100 = lo más cálido que admite Windows sin pedir permisos (el azul no puede bajar de la mitad).
  public static ushort[] Rampa(int fuerza) {
    double f = Math.Max(0, Math.Min(100, fuerza)) / 100.0;
    var r = new ushort[768];
    for (int i = 0; i < 256; i++) { r[i] = (ushort)(i * 257); r[256 + i] = (ushort)(i * 257 * (1 - 0.2 * f)); r[512 + i] = (ushort)(i * 257 * (1 - 0.48 * f)); }
    return r;
  }
  public static bool Poner(int fuerza) {
    var dc = GetDC(IntPtr.Zero);
    try { var ok = SetDeviceGammaRamp(dc, Rampa(fuerza)); if (ok) Puesta = fuerza > 0; return ok; } finally { ReleaseDC(IntPtr.Zero, dc); }
  }
}

static class Automatico {
  // «21:00» a «07:00» pasa por la medianoche. Con horas mal escritas, no.
  public static bool Dentro(DateTime ahora, string de, string a) {
    TimeSpan x, y;
    if (!TimeSpan.TryParse(de, out x) || !TimeSpan.TryParse(a, out y) || x == y) return false;
    var h = ahora.TimeOfDay;
    return x < y ? h >= x && h < y : h >= x || h < y;
  }
  [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int estado);
  // Presentando, a pantalla completa o en las horas de silencio: ni consejos ni descansos.
  public static bool Silencio(DateTime ahora, AjustesAsistente a) {
    int e;
    return a.Silencio && Dentro(ahora, a.SilencioDe, a.SilencioA) || SHQueryUserNotificationState(out e) == 0 && (e == 2 || e == 3 || e == 4);
  }

  // Cada medio minuto, haya mascota o no.
  public static void Latir(Ventana v) {
    var ahora = DateTime.Now;
    foreach (var paso in new Action[] { Historial.Latir, () => Noche(v.Pref, ahora), () => Modo(v, ahora), () => FondoDoble.Mirar(v.Pref), () => Fondos(v.Pref), () => Ahorro(v), () => Optimizador.Latir(v), () => Rutinas(v, ahora), () => Parar(v, ahora) })
      try { paso(); } catch (Exception ex) { Registro.Anotar("Automático: " + ex.Message); }
  }

  static bool noche;
  static int fuerza;
  public static void Noche(Preferencias p, DateTime ahora) {
    var toca = p.LuzCalida && Dentro(ahora, p.LuzDe, p.LuzA);
    if (!toca && !noche) return;
    if (toca && noche && fuerza == p.LuzFuerza && ahora.Second >= 30) return;   // una vez por minuto se repone: al cambiar de pantalla o despertar se pierde
    noche = toca; fuerza = p.LuzFuerza;
    Luz.Poner(toca ? p.LuzFuerza : 0);
  }

  // Solo en el momento del cambio: si la persona lo cambia a mano a media tarde, se respeta hasta la hora siguiente.
  static void Modo(Ventana v, DateTime ahora) {
    var p = v.Pref;
    if (!p.ModoPorHoras) return;
    var quiere = Dentro(ahora, p.ClaroDe, p.OscuroDe) ? "claro" : "oscuro";
    if (p.ModoPuesto == quiere) return;
    var o = Personalizacion.Opciones.First(x => x.Id == "modo");
    int n = quiere == "claro" ? 0 : 1;
    Nucleo.Revertir(e => e.Grupo == "modo-horas");   // así nunca hay más de un cambio pendiente de deshacer
    if (o.Actual() != n) Nucleo.Aplicar("modo-horas", "Claro de día y oscuro de noche", o.Cambios(n));
    p.ModoPuesto = quiere; p.Tema = "Sistema"; p.Guardar();
    Estilo.Aplicar(p);
  }

  static readonly string[] Fotos = { ".jpg", ".jpeg", ".png", ".bmp" };
  public static string Siguiente(IEnumerable<string> fotos, string actual) {
    var l = fotos.Where(f => Fotos.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();
    if (l.Count == 0) return null;
    return l[(l.FindIndex(f => f.Equals(actual, StringComparison.OrdinalIgnoreCase)) + 1) % l.Count];
  }
  // La última vez queda guardada: si no, «1 día» no llegaría nunca en un equipo que se apaga cada noche.
  public static bool TocaFondo(Preferencias p, DateTime utc) { return p.FondoCarpeta.Length > 0 && Math.Abs((utc - new DateTime(p.FondoUltimo, DateTimeKind.Utc)).TotalMinutes) >= p.FondoMinutos; }
  static void Fondos(Preferencias p) {
    if (Gaming.Activo || !TocaFondo(p, DateTime.UtcNow)) return;
    try { CambiarFondo(p); } finally { p.Guardar(); }
  }
  public static void CambiarFondo(Preferencias p) {
    p.FondoUltimo = DateTime.UtcNow.Ticks;
    var f = Directory.Exists(p.FondoCarpeta) ? Siguiente(Directory.GetFiles(p.FondoCarpeta), Fondo.Actual()) : null;
    if (f == null) throw new FileNotFoundException("No hay imágenes en esa carpeta.");
    // El primero se anota para poder volver al fondo de antes; los siguientes solo se ponen.
    if (Nucleo.HayVivos("fondos")) Fondo.Poner(f); else Nucleo.Aplicar("fondos", "Cambiar el fondo cada cierto rato", new[] { new Cambio { Tipo = "fondo", Valor = f } });
  }

  static bool ahorrando;   // dicho ya en esta descarga
  static void Ahorro(Ventana v) {
    var e = System.Windows.Forms.SystemInformation.PowerStatus;
    bool sin = e.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline;
    bool puesto = Nucleo.HayVivos("ahorro");   // también si lo puso Horizonte antes de reiniciar
    if (!sin) ahorrando = false;
    if (puesto && (!sin || !v.Pref.AhorroSolo)) Nucleo.Revertir(x => x.Grupo == "ahorro");
    else if (v.Pref.AhorroSolo && sin && e.BatteryLifePercent < 0.2 && !ahorrando && !puesto) { ahorrando = true; if (Nucleo.Aplicar("ahorro", "Ahorro con poca batería", new[] { Energia.Plan(2) }) > 0) Notita.Decir("Queda poca batería: ahorro de energía puesto."); }
  }

  static void Parar(Ventana v, DateTime ahora) {
    if (!Descanso.Toca(v.Pref.Descanso, ahora, Descanso.Parado()) || Gaming.Activo || Silencio(ahora, Sol.Actual)) return;
    Notita.Decir("Llevas " + v.Pref.Descanso + " minutos seguidos. Levanta la vista un momento y estira las piernas.");
  }

  // ---------- rutinas que se hacen solas ----------
  public static readonly string[] Momentos = { "Solo cuando lo diga", "A una hora", "Al empezar a jugar", "Al terminar de jugar", "Al enchufar el portátil", "Al desenchufarlo", "Al encender el equipo", "Al abrir un programa" };
  public sealed class Foto_ { public DateTime Hora; public bool Jugando, Enchufado, Recien; public HashSet<string> Abiertos = new HashSet<string>(StringComparer.OrdinalIgnoreCase); }
  // ¿Ha pasado lo que espera la rutina entre las dos fotos?
  public static bool Toca(Rutina r, Foto_ antes, Foto_ ahora) {
    switch (r.Cuando) {
      case 1: TimeSpan h; return TimeSpan.TryParse(r.Dato, out h) && antes.Hora < ahora.Hora.Date + h && ahora.Hora >= ahora.Hora.Date + h && (ahora.Hora - antes.Hora).TotalMinutes < 10;
      case 2: return !antes.Jugando && ahora.Jugando;
      case 3: return antes.Jugando && !ahora.Jugando;
      case 4: return !antes.Enchufado && ahora.Enchufado;
      case 5: return antes.Enchufado && !ahora.Enchufado;
      case 6: return ahora.Recien;
      case 7: return r.Dato.Length > 0 && !antes.Abiertos.Contains(r.Dato) && ahora.Abiertos.Contains(r.Dato);
      default: return false;
    }
  }
  static Foto_ foto;
  static void Rutinas(Ventana v, DateTime ahora) {
    var solas = Sol.Actual.Rutinas.Where(r => r.Cuando > 0).ToList();
    var hoy = new Foto_ { Hora = ahora, Jugando = Gaming.Activo, Enchufado = System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus != System.Windows.Forms.PowerLineStatus.Offline };
    if (solas.Any(r => r.Cuando == 7)) foreach (var p in System.Diagnostics.Process.GetProcesses()) using (p) hoy.Abiertos.Add(p.ProcessName);
    hoy.Recien = foto == null && (DateTime.Now - Encendido.Entrada_()).TotalMinutes < 5;   // por la sesión: con el inicio rápido de Windows, el reloj del equipo no vuelve a cero
    var antes = foto ?? new Foto_ { Hora = ahora, Jugando = hoy.Jugando, Enchufado = hoy.Enchufado, Abiertos = hoy.Abiertos };
    foto = hoy;
    // Se piden como si las dijera la persona: lo que necesita permiso lo sigue pidiendo.
    foreach (var r in solas.Where(r => Toca(r, antes, hoy))) Cerebro.Decir(r.Frase, v);
  }

  // ---------- mudanza de ajustes ----------
  // Solo los gustos: nada de conversaciones, copias del portapapeles, juegos con sus rutas ni el registro de cambios.
  static readonly string[] Mudables = { "preferencias.json", "asistente.json", "juego-opciones.json", "conjuntos.json", "notas.json", "tareas.json" };
  public static void Guardar(string zip) {
    File.Delete(zip);
    using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) foreach (var f in Mudables.Where(f => File.Exists(Entorno.Ruta(f)))) z.CreateEntryFromFile(Entorno.Ruta(f), f);
  }
  // Lo que traiga de más se ignora, y lo que no se entienda no se copia. Devuelve cuántos ha puesto.
  public static int Traer(string zip) {
    var l = new Dictionary<string, string>();
    try {
      using (var z = ZipFile.OpenRead(zip))
        foreach (var f in Mudables) {
          var e = z.GetEntry(f);
          if (e == null || e.Length > 2 << 20) continue;
          using (var s = new StreamReader(e.Open())) l[f] = s.ReadToEnd();
        }
    } catch (InvalidDataException) { throw new InvalidDataException("Ese archivo no son ajustes de Horizonte."); }
    if (l.Count == 0) throw new InvalidDataException("Ese archivo no son ajustes de Horizonte.");
    var json = new System.Web.Script.Serialization.JavaScriptSerializer();
    var esta = Preferencias.Leer();
    foreach (var f in l) try { if (f.Key == "preferencias.json") json.Deserialize<Preferencias>(f.Value); else if (f.Key == "asistente.json") json.Deserialize<AjustesAsistente>(f.Value); else json.DeserializeObject(f.Value); }
      catch (Exception ex) { if (ex is ArgumentException || ex is InvalidOperationException) throw new InvalidDataException("Ese archivo está dañado."); throw; }
    foreach (var f in l) File.WriteAllText(Entorno.Ruta(f.Key), f.Value, System.Text.Encoding.UTF8);
    // El archivo puede ser de otra persona: que no traiga programas de sitios raros ni fotos de otro equipo.
    if (l.ContainsKey("conjuntos.json")) { var c = Mover.Conjuntos(); foreach (var x in c) x.Ventanas.RemoveAll(w => !Mover.DeFiar(w.Programa)); Mover.Guardar(c); }
    // Estar instalado o no es cosa de cada equipo.
    var p = Preferencias.Leer();
    p.Instalado = esta.Instalado; p.ModoPuesto = ""; if (!Entorno.EsLocal(p.FondoCarpeta) || !Directory.Exists(p.FondoCarpeta)) p.FondoCarpeta = "";
    if (!Entorno.EsLocal(p.FotoClaro)) p.FotoClaro = "";
    if (!Entorno.EsLocal(p.FotoOscuro)) p.FotoOscuro = "";
    p.Guardar();
    return l.Count;
  }
}

// Un aro que se cierra sobre el ratón, para encontrarlo.
class VentanaRaton : Window {
  public static void Ver() { new VentanaRaton().Show(); }
  VentanaRaton() {
    Title = "Aquí está el ratón";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; IsHitTestVisible = false;
    AllowsTransparency = true; Background = Brushes.Transparent; Width = Height = 320;
    BarraWindows.SinFoco(this);
    var p = System.Windows.Forms.Cursor.Position;
    Left = p.X / Lugar.Escala - 160; Top = p.Y / Lugar.Escala - 160;
    var aro = new Ellipse { StrokeThickness = 10, RenderTransformOrigin = new Point(0.5, 0.5), Margin = new Thickness(6) };
    aro.SetResourceReference(Shape.StrokeProperty, "Acento");
    var escala = new ScaleTransform(1, 1);
    aro.RenderTransform = escala;
    Content = aro;
    Loaded += (s, e) => {
      var a = new DoubleAnimation(1, 0.16, TimeSpan.FromMilliseconds(Estilo.Movimiento ? 750 : 1)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
      var fin = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300)) { BeginTime = TimeSpan.FromMilliseconds(1100) };
      fin.Completed += (x, y) => Close();
      escala.BeginAnimation(ScaleTransform.ScaleXProperty, a); escala.BeginAnimation(ScaleTransform.ScaleYProperty, a);
      aro.BeginAnimation(OpacityProperty, fin);
    };
  }
}

partial class Ventana {
  public const int PaginaDeSolo = 15;

  static readonly string[] Horas = Enumerable.Range(0, 48).Select(i => (i / 2).ToString("00") + (i % 2 == 0 ? ":00" : ":30")).ToArray();
  // «De 21:00 a 07:00», con dos listas.
  void Franja(string nombre, string de, string a, Action<string, string> poner) {
    var f = Fila();
    ComboBox uno = null, otro = null;
    Action avisar = () => Intentar(() => poner((string)uno.SelectedItem, (string)otro.SelectedItem));
    Func<string, string, ComboBox> lista = (rotulo, valor) => {
      var t = new TextBlock { Text = rotulo, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 8) };
      f.Children.Add(t);
      var c = new ComboBox { Width = 90, Margin = new Thickness(0, 0, 12, 8), ItemsSource = Horas, SelectedItem = Horas.Contains(valor) ? valor : Horas[0] };
      AutomationProperties.SetName(c, nombre + ", " + rotulo);
      f.Children.Add(c);
      return c;
    };
    uno = lista("De", de); otro = lista("a", a);
    uno.SelectionChanged += (s, e) => avisar(); otro.SelectionChanged += (s, e) => avisar();
  }

  void PaginaSolo() {
    pagina.MaxWidth = 680;
    Action guardar = () => { Pref.Guardar(); Automatico.Latir(this); };
    Texto("Cosas que Horizonte hace sin que tengas que acordarte. Se quitan igual que se ponen.");
    Tarjeta("Memoria y programas", "\uE9F5", () => {
      Marca(pagina, "Optimizar sola", Pref.Optimizar, si => { Pref.Optimizar = si; guardar(); });
      Texto("Cuando falta memoria, cierra ayudantes de fondo que no se usan y recoge la que sobra. Si un programa de fondo acapara el procesador, lo pone a esperar. Al jugar manda el modo juego.");
      if (Sol.Actual.Cerrables.Count > 0) Texto("Puede cerrar también, si llevas diez minutos sin usarlos:");
      foreach (var n in Sol.Actual.Cerrables.ToList()) { var cual = n; Marca(pagina, n, true, si => Optimizador.Cerrable(cual, si)); }
      var f = Fila();
      Boton(f, "Elegir qué puede cerrar…", () => {
        var menu = new ContextMenu();
        foreach (var n in Freno.ConVentana().Where(n => !Consejero.Propio(n) && Freno.Candidato(n, 0, 0, null) && !Sol.Actual.Cerrables.Contains(n))) {
          var cual = n; var m = new MenuItem { Header = Diagnostico.Quien(n) };
          m.Click += (s, e) => { Optimizador.Cerrable(cual, true); Ir(PaginaDeSolo); };
          menu.Items.Add(m);
        }
        if (menu.Items.Count == 0) { Decir("Abre antes el programa que quieras elegir."); return; }
        menu.PlacementTarget = f; menu.IsOpen = true;
      });
      Boton(f, "Ver qué ha hecho", () => Decir(Optimizador.Contar().Texto));
    });
    Tarjeta("Pantalla", "\uE706", () => {
      Marca(pagina, "Luz cálida por la noche", Pref.LuzCalida, si => {
        if (si && !Luz.Poner(Pref.LuzFuerza)) throw new InvalidOperationException("Esta pantalla no deja cambiar el color desde aquí. Prueba con la luz nocturna de Windows.");
        Luz.Poner(0);
        Pref.LuzCalida = si; guardar();
      });
      Franja("Luz cálida", Pref.LuzDe, Pref.LuzA, (x, y) => { Pref.LuzDe = x; Pref.LuzA = y; guardar(); });
      Deslizador("Intensidad", Pref.LuzFuerza, n => { Pref.LuzFuerza = Math.Max(10, n); guardar(); });
      Marca(pagina, "Claro de día y oscuro de noche", Pref.ModoPorHoras, si => { Pref.ModoPorHoras = si; Pref.ModoPuesto = ""; if (!si) Nucleo.Revertir(e => e.Grupo == "modo-horas"); guardar(); });
      Texto("Claro entre estas horas:");
      Franja("Colores claros", Pref.ClaroDe, Pref.OscuroDe, (x, y) => { Pref.ClaroDe = x; Pref.OscuroDe = y; Pref.ModoPuesto = ""; guardar(); });
      Marca(pagina, "Cambiar el fondo cada cierto rato", Pref.FondoCarpeta.Length > 0, si => {
        if (!si) { Pref.FondoCarpeta = ""; Pref.Guardar(); Nucleo.Revertir(e => e.Grupo == "fondos"); return; }
        var c = Piezas.Carpeta(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        if (c == null) throw new InvalidOperationException("No has elegido ninguna carpeta.");
        Pref.FondoCarpeta = c;
        try { Automatico.CambiarFondo(Pref); } catch (FileNotFoundException) { Pref.FondoCarpeta = ""; throw; }
        Pref.Guardar();
      });
      var ratos = new[] { 15, 60, 240, 1440 };
      Elegir("ratos", new[] { "15 minutos", "1 hora", "4 horas", "1 día" }, Array.IndexOf(ratos, Pref.FondoMinutos), n => { Pref.FondoMinutos = ratos[n]; Pref.Guardar(); });
    });
    Tarjeta("Tú", "\uE77B", () => {
      Texto("Descansos: que te recuerde parar cada…");
      var min = new[] { 0, 30, 45, 60, 90 };
      Elegir("descansos", new[] { "Nunca", "30 min", "45 min", "1 hora", "1 h 30 min" }, Array.IndexOf(min, Pref.Descanso), n => { Pref.Descanso = min[n]; Pref.Guardar(); });
      Marca(pagina, "Modo sencillo", Pref.Sencillo, si => { Pref.Sencillo = si; Pref.Guardar(); Menu(); Ir(PaginaDeSolo); });
      Texto("Letra más grande en Horizonte y solo lo imprescindible en el menú. Pensado para quien no se lleva bien con los ordenadores.");
      Marca(pagina, "La canción en la islita", Pref.IslaMusica, si => { Pref.IslaMusica = si; Pref.Guardar(); });
    });
    Tarjeta("Energía", "\uE83F", () => {
      Marca(pagina, "Ahorrar energía cuando quede poca batería", Pref.AhorroSolo, si => { Pref.AhorroSolo = si; Pref.Guardar(); });
      Texto("Por debajo del 20 %. Al enchufar vuelve a como estaba.");
    });
    Tarjeta("Tus ajustes", "\uE8F7", () => {
      Texto("Pasar mis ajustes a otro equipo");
      var f = Fila();
      Boton(f, "Guardar mis ajustes…", () => {
        var d = new Win32.SaveFileDialog { Filter = "Ajustes de Horizonte|*.zip", FileName = "mis-ajustes-de-horizonte.zip" };
        if (d.ShowDialog(this) == true) { Automatico.Guardar(d.FileName); Decir("Guardados. Llevan tus gustos, notas, tareas y rutinas; no llevan conversaciones ni contraseñas."); }
      });
      Boton(f, "Traer unos ajustes…", () => {
        var d = new Win32.OpenFileDialog { Filter = "Ajustes de Horizonte|*.zip" };
        if (d.ShowDialog(this) != true || !Confirmar("Se cambiarán tus ajustes, notas y tareas de Horizonte por los de ese archivo. ¿Sigo?")) return;
        Automatico.Traer(d.FileName);
        Process_.Reabrir();
      });
      Boton(f, "Volver a los ajustes de serie", () => {
        if (!Confirmar("La barra, las islitas, los colores, los atajos y lo automático volverán a estar como recién instalado. La mascota, las notas y las tareas no se tocan. ¿Sigo?")) return;
        Nucleo.Revertir(e => e.Grupo == "fondos" || e.Grupo == "modo-horas" || e.Grupo == "ahorro");
        Luz.Poner(0);
        var nuevas = new Preferencias { Instalado = Pref.Instalado, Version = Pref.Version, Idioma = Pref.Idioma };
        nuevas.PonerBasica(Pref.Basica);
        nuevas.Guardar();
        Process_.Reabrir();
      });
    });
    Tarjeta("Versiones", "\uE895", () => {
      Marca(pagina, "Avisar si hay una versión nueva", Pref.MirarVersion, si => { Pref.MirarVersion = si; Pref.Guardar(); });
      Texto(Version_.Sitio.Length == 0 ? "Horizonte aún no tiene página de descargas, así que por ahora no mira nada." : "Una vez al día pregunta a " + Version_.Sitio + " cuál es la última. No envía nada tuyo.");
    });
  }
}

// Para que los ajustes recién traídos valgan hay que empezar de nuevo.
static class Process_ {
  public static void Reabrir() {
    var yo = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
    // Espera a que esta copia termine: si no, se encontraría con que ya hay una abierta.
    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c " + Entorno.Sistema("ping.exe") + " -n 3 127.0.0.1 >nul & start \"\" \"" + yo + "\"") { UseShellExecute = false, CreateNoWindow = true }).Dispose();
    Application.Current.Shutdown();
  }
}

// Aviso de versión nueva. Hasta que Horizonte se publique, Sitio está vacío y no se conecta a ninguna parte.
static class Version_ {
  public const string Sitio = "";   // «usuario/horizonte» en GitHub, al publicarlo
  // Lee el nombre de la última versión («v1.0.0») y dice si es posterior a la de aquí.
  public static string Nueva(string json, Version mia) {
    var m = Regex.Match(json ?? "", "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+(?:\\.\\d+)?)\"");
    Version v;
    return m.Success && Version.TryParse(m.Groups[1].Value, out v) && v > new Version(mia.Major, mia.Minor, Math.Max(0, mia.Build)) ? m.Groups[1].Value : null;
  }
  public static string Mirar() {
    if (Sitio.Length == 0) return null;
    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
    using (var c = new System.Net.WebClient()) { c.Headers["User-Agent"] = "Horizonte"; return Nueva(c.DownloadString("https://api.github.com/repos/" + Sitio + "/releases/latest"), System.Reflection.Assembly.GetExecutingAssembly().GetName().Version); }
  }
}
