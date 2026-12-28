// Lo de jugar que se ve: el panel sobre el juego, el resumen al acabar, las horas, las carátulas, el mando y la conexión.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Win32 = Microsoft.Win32;

// Cada partida con un juego de la lista: cuánto duró y cómo fue.
static class Partidas {
  public sealed class Una { public string Juego = ""; public DateTime Inicio; public double Minutos, Media, Peor, Grados; }
  static string Fichero { get { return Entorno.Ruta("partidas.json"); } }
  public static List<Una> Todas() { return Guardado.Leer<List<Una>>(Fichero); }
  static Una actual;
  static readonly List<double> fps = new List<double>();
  // Fotogramas de ahora mismo según RivaTuner: por proceso.
  public static Dictionary<int, double> DeRtss(byte[] b) {
    var r = new Dictionary<int, double>();
    if (b.Length < 32 || BitConverter.ToUInt32(b, 0) != 0x52545353) return r;
    long tam = BitConverter.ToUInt32(b, 8), donde = BitConverter.ToUInt32(b, 12), n = BitConverter.ToUInt32(b, 16);
    if (tam < 284) return r;
    for (long i = 0; i < n && donde + (i + 1) * tam <= b.Length; i++) {
      int e = (int)(donde + i * tam);
      int pid = BitConverter.ToInt32(b, e);
      uint t0 = BitConverter.ToUInt32(b, e + 268), t1 = BitConverter.ToUInt32(b, e + 272), f = BitConverter.ToUInt32(b, e + 276);
      if (pid != 0 && t1 > t0 && f > 0) r[pid] = 1000.0 * f / (t1 - t0);
    }
    return r;
  }
  public static double? Fps(string juego) {
    try {
      byte[] b;
      using (var m = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting("RTSSSharedMemoryV2", System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read))
      using (var s = m.CreateViewStream(0, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read)) { b = new byte[Math.Min(s.Length, 16 << 20)]; s.Read(b, 0, b.Length); }
      var hay = DeRtss(b);
      foreach (var p in Process.GetProcessesByName(juego)) using (p) if (hay.ContainsKey(p.Id)) return hay[p.Id];
    } catch (FileNotFoundException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
    return null;
  }
  // Cada cinco segundos, junto con el repaso del modo juego. Devuelve el resumen cuando una partida acaba.
  public static string Latir() {
    var juego = Gaming.Activo ? Gaming.EnMarcha() : null;
    if (actual != null && actual.Juego != juego) { var fin = Cerrar(actual, fps); actual = null; fps.Clear(); return fin; }
    if (juego == null) return null;
    if (actual == null) { actual = new Una { Juego = juego, Inicio = DateTime.UtcNow }; fps.Clear(); }
    actual.Minutos = (DateTime.UtcNow - actual.Inicio).TotalMinutes;
    var f = Fps(juego);
    if (f != null) fps.Add(f.Value);
    actual.Grados = Math.Max(actual.Grados, Calor.Leer().Select(x => x.Item2).DefaultIfEmpty(0).Max());
    return null;
  }
  static string Cerrar(Una u, List<double> f) {
    if (u.Minutos < 1) return null;
    Medir(u, f);
    var l = Todas(); l.Add(u);
    Guardado.Escribir(Fichero, l.Skip(Math.Max(0, l.Count - 500)).ToList());
    return u.Minutos < 5 ? null : Resumen(u);
  }
  // Lo peor es la media del 5 % más bajo: un instante suelto al cargar no cuenta.
  public static void Medir(Una u, List<double> f) { if (f.Count < 6) return; u.Media = f.Average(); u.Peor = f.OrderBy(x => x).Take(Math.Max(1, f.Count / 20)).Average(); }
  public static string Tiempo(double min) { return min < 60 ? Math.Round(min) + " min" : (int)(min / 60) + " h " + ((int)min % 60).ToString("00") + " min"; }
  public static string Resumen(Una u) {
    var t = "Has jugado " + Tiempo(u.Minutos) + " a " + u.Juego + ".";
    if (u.Media > 0) t += " Media de " + u.Media.ToString("0") + " fotogramas" + (u.Peor < u.Media * 0.6 ? ", con bajones a " + u.Peor.ToString("0") : ", muy estable") + ".";
    if (u.Grados > 0) t += " Llegó a " + u.Grados.ToString("0") + " °C" + (u.Grados >= 90 ? ": es mucho, prueba a limitar los fotogramas." : ".");
    return t;
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Horas jugadas");
    var l = Todas();
    if (l.Count == 0) { Ui.Texto(en, "Aún no hay partidas. Horizon PC cuenta las de los juegos que estén en tu lista."); return; }
    var semana = l.Where(u => u.Inicio > DateTime.UtcNow.AddDays(-7)).Sum(u => u.Minutos);
    Ui.Texto(en, "Esta semana: " + Tiempo(semana) + ". En total: " + Tiempo(l.Sum(u => u.Minutos)) + ".");
    double tope = l.GroupBy(u => u.Juego).Max(g => g.Sum(u => u.Minutos));
    foreach (var g in l.GroupBy(u => u.Juego).OrderByDescending(g => g.Sum(u => u.Minutos)).Take(12)) {
      Piezas.Renglon(en, g.Key, Tiempo(g.Sum(u => u.Minutos)) + " · última vez el " + g.Max(u => u.Inicio).ToLocalTime().ToString("d/M") + (g.Any(u => u.Media > 0) ? " · " + g.Where(u => u.Media > 0).Average(u => u.Media).ToString("0") + " fotogramas" : ""));
      var raya = new Border { Height = 4, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(4, 260 * g.Sum(u => u.Minutos) / tope), Margin = new Thickness(0, -2, 0, 8) };
      raya.SetResourceReference(Border.BackgroundProperty, "Acento");
      en.Children.Add(raya);
    }
  }
}

static class Grabacion {
  const string Dvr = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\GameDVR";
  public static bool Lista { get { return 1.Equals(Win32.Registry.GetValue(Dvr, "HistoricalCaptureEnabled", 0)) && !0.Equals(Win32.Registry.GetValue(Dvr, "AppCaptureEnabled", 1)); } }
  public static void Preparar(bool si) {
    if (!si) { Nucleo.Revertir(e => e.Grupo == "grabacion"); return; }
    Nucleo.Aplicar("grabacion", "Guardar los últimos 30 segundos", new[] { Cambio.Dword(@"HKCU\System\GameConfigStore", "GameDVR_Enabled", 1),
      Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 1), Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", 1) });
  }
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);
  // Las teclas de la grabadora de Windows. Antes hay que soltar las del atajo que nos ha traído aquí.
  static async Task Pulsar(byte tecla) {
    for (int i = 0; i < 60 && new[] { 0x10, 0x11, 0x12 }.Any(k => GetAsyncKeyState(k) < 0); i++) await Task.Delay(25);
    foreach (var k in new byte[] { 0x5B, 0x12, tecla }) TeclaWindows.keybd_event(k, 0, 0, UIntPtr.Zero);
    foreach (var k in new byte[] { tecla, 0x12, 0x5B }) TeclaWindows.keybd_event(k, 0, 2, UIntPtr.Zero);
  }
  public static async void Ultimos() {
    if (!Lista) { Notita.Decir("Primero activa «Guardar los últimos 30 segundos» en la página de Juegos."); return; }
    try { await Pulsar(0x47); Notita.Decir("Guardado en Vídeos, Capturas."); } catch (Exception ex) { Ui.Fallo(ex); }
  }
  public static async void Grabar() { try { await Pulsar(0x52); } catch (Exception ex) { Ui.Fallo(ex); } }
  public static async void Foto() { try { await Pulsar(0x2C); } catch (Exception ex) { Ui.Fallo(ex); } }
  public static async void Hdr() { try { await Pulsar(0x42); } catch (Exception ex) { Ui.Fallo(ex); } }
}

// El panel que sale encima del juego con un atajo: lo que se necesita sin salir de la partida.
class VentanaJugar : Window {
  static VentanaJugar abierta;
  public static void Alternar(Ventana v) {
    if (abierta != null) { abierta.Close(); return; }
    abierta = new VentanaJugar(v);
    abierta.Closed += (s, e) => abierta = null;
    abierta.Show();
    abierta.Activate();
  }
  static StackPanel Tarjeta(Panel en, string titulo) {
    var p = new StackPanel { Width = 226 };
    var b = new Border { Child = p, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(16, 6, 16, 10), Margin = new Thickness(6) };
    b.SetResourceReference(Border.BackgroundProperty, "Panel");
    b.SetResourceReference(Border.BorderBrushProperty, "Borde");
    en.Children.Add(b);
    Ui.Rotulo(p, titulo);
    return p;
  }
  public VentanaJugar(Ventana v) {
    Title = "Panel de juego";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; AllowsTransparency = true;
    Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    var pantalla = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).Bounds;
    double k = Lugar.Escala;
    Left = pantalla.X / k; Top = pantalla.Y / k; Width = pantalla.Width / k; Height = pantalla.Height / k;
    var filas = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 46, 10, 10) };
    Content = new ScrollViewer { Content = filas, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    MouseLeftButtonDown += (s, e) => { if (e.OriginalSource is ScrollViewer || e.OriginalSource is Grid || e.OriginalSource == filas) Close(); };
    filas.Background = Brushes.Transparent;
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    bool cerrando = false;
    Closing += (s, e) => cerrando = true;
    Deactivated += (s, e) => { if (!cerrando) Close(); };
    Loaded += (s, e) => Estilo.Aparecer(filas, 0, -16);

    var juego = Gaming.EnMarcha();
    var datos = Tarjeta(filas, juego ?? "Ahora mismo");
    var cifras = new TextBlock { FontSize = 14, LineHeight = 24, Text = "Midiendo…" };
    datos.Children.Add(cifras);
    var monitor = new Monitor();
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    EventHandler medir = (s, e) => Ui.Intentar(() => {
      var m = monitor.Leer(false);
      var g = Calor.Leer();
      var f = juego == null ? null : Partidas.Fps(juego);
      cifras.Text = (f != null ? "Fotogramas  " + f.Value.ToString("0") + "\n" : "") + "Procesador  " + Monitor.Pct(m.Cpu) + (m.Gpu == null ? "" : "\nGráfica  " + Monitor.Pct(m.Gpu)) + "\nMemoria  " + (m.RamTotal == 0 ? "?" : (100 - 100 * m.RamLibre / m.RamTotal).ToString()) + " %" +
        (g.Count > 0 ? "\n" + String.Join("\n", g.Select(x => x.Item1.Replace("Tu ", "").Replace("tarjeta ", "") + "  " + x.Item2.ToString("0") + " °C")) : "") + "\n" + DateTime.Now.ToString("HH:mm");
    });
    reloj.Tick += medir;
    reloj.Start();
    Closed += (s, e) => { reloj.Stop(); monitor.Dispose(); };

    var modo = Tarjeta(filas, "Partida");
    var estorbo = new StackPanel();
    Ui.Interruptor(modo, "Modo juego", Gaming.Activo, si => { if (si) Gaming.Activar(null); else Gaming.Desactivar(); });
    Ui.Interruptor(modo, "Datos en una esquina", OpcionesJuego.Leer().DatosEnPantalla, si => { var o = OpcionesJuego.Leer(); o.DatosEnPantalla = si; o.Guardar(); });
    var mic = Audio.Micro(null);
    if (mic != null) Ui.Interruptor(modo, "Micrófono silenciado", mic.Value, si => Audio.Micro(si));
    Ui.Boton(modo, "Qué está estorbando", () => { estorbo.Children.Clear(); Ui.Estorbo(estorbo); }).HorizontalAlignment = HorizontalAlignment.Left;
    modo.Children.Add(estorbo);

    var grabar = Tarjeta(filas, "Capturar");
    // Primero se cierra: si no, saldría este panel en la imagen.
    Action<string, string, Action> tecla = (glifo, texto, a) => { var f = new StackPanel { Orientation = Orientation.Horizontal }; f.Children.Add(Estilo.Glifo(glifo)); f.Children.Add(new TextBlock { Text = texto, Margin = new Thickness(10, 0, 0, 0) }); var b = Ui.Boton(grabar, "", () => { Close(); a(); }); b.Content = f; b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left; AutomationProperties.SetName(b, texto); };
    tecla("\uE81C", "Guardar últimos 30 s", Grabacion.Ultimos);
    tecla("\uE714", "Grabar o parar", Grabacion.Grabar);
    tecla("\uE722", "Hacer una foto", Grabacion.Foto);
    tecla("\uE706", "Poner o quitar HDR", Grabacion.Hdr);

    var sonido = Tarjeta(filas, "Sonido");
    var nivel = Audio.Nivel();
    if (nivel == null) Ui.Texto(sonido, "No hay altavoces.");
    else { Ui.Deslizador(sonido, "Todo", nivel.Value, x => Audio.Nivel(x)); foreach (var p in Audio.Programas().Take(5)) Ui.Deslizador(sonido, p.Item1, p.Item2, p.Item3); }
    Ui.Musica(sonido);
  }
}

static class Mando {
  [StructLayout(LayoutKind.Sequential)] public struct Estado { public uint Paquete; public ushort Botones; public byte GatilloIzq, GatilloDer; public short X1, Y1, X2, Y2; }
  [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint n, out Estado e);
  [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(uint n, byte tipo, byte[] b);
  public static Estado? Leer() { for (uint i = 0; i < 4; i++) { Estado e; if (XInputGetState(i, out e) == 0) return e; } return null; }
  static readonly string[] Nombres = { "Arriba", "Abajo", "Izquierda", "Derecha", "Menú", "Ver", "Palanca izquierda", "Palanca derecha", "LB", "RB", null, null, "A", "B", "X", "Y" };
  public static string Pulsado(ushort b) { return String.Join(", ", Enumerable.Range(0, 16).Where(i => (b & 1 << i) != 0 && Nombres[i] != null).Select(i => Nombres[i])); }
  public static string Bateria() {
    for (uint i = 0; i < 4; i++) { Estado e; if (XInputGetState(i, out e) != 0) continue; var b = new byte[2]; if (XInputGetBatteryInformation(i, 0, b) != 0) return ""; return b[0] == 1 ? "Conectado por cable" : b[0] == 2 || b[0] == 3 ? "Batería " + new[] { "vacía", "baja", "media", "llena" }[Math.Min((int)b[1], 3)] : ""; }
    return null;
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Mando");
    var t = new TextBlock { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
    en.Children.Add(t);
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
    int n = 0; string bat = null;
    reloj.Tick += (s, e) => {
      var m = Leer();
      if (m == null) { t.Text = "No veo ningún mando. Conéctalo por cable o Bluetooth y pulsa un botón. Los de PlayStation hay que abrirlos con Steam para que los juegos los entiendan."; return; }
      if (n++ % 50 == 0) bat = Bateria();
      var x = m.Value;
      // Más de un 24 % sin tocarla es que la palanca se va sola.
      Func<short, short, string> palanca = (a, b) => (a / 327.67).ToString("0") + " %, " + (b / 327.67).ToString("0") + " %";
      t.Text = "Funciona. " + bat + "\nBotones: " + (x.Botones == 0 ? "ninguno pulsado" : Pulsado(x.Botones)) + "\nPalanca izquierda: " + palanca(x.X1, x.Y1) + "\nPalanca derecha: " + palanca(x.X2, x.Y2) + "\nGatillos: " + x.GatilloIzq * 100 / 255 + " % y " + x.GatilloDer * 100 / 255 + " %\n\nSin tocar las palancas deberían quedarse cerca del 0 %; si pasan del 20 %, están gastadas.";
    };
    t.Loaded += (s, e) => reloj.Start();
    t.Unloaded += (s, e) => reloj.Stop();
  }
}

// La biblioteca en grande, para el sofá: se maneja con el mando o con las flechas.
class VentanaSofa : Window {
  // appid de Steam de un juego, mirando a qué manifiesto pertenece su carpeta.
  public static string AppId(string exe) {
    var m = Regex.Match(exe, @"^(.*\\steamapps)\\common\\([^\\]+)\\", RegexOptions.IgnoreCase);
    if (!m.Success || !Directory.Exists(m.Groups[1].Value)) return null;
    foreach (var f in Directory.GetFiles(m.Groups[1].Value, "appmanifest_*.acf"))
      if (Regex.IsMatch(File.ReadAllText(f), "\"installdir\"\\s+\"" + Regex.Escape(m.Groups[2].Value) + "\"", RegexOptions.IgnoreCase)) return Regex.Match(f, @"_(\d+)\.acf$").Groups[1].Value;
    return null;
  }
  // La carátula que Steam ya tiene guardada en el equipo. No se descarga nada.
  public static string Caratula(string appid, string steam) {
    if (appid == null || steam == null) return null;
    var c = Path.Combine(steam, @"appcache\librarycache");
    if (!Directory.Exists(c)) return null;
    var suelta = Path.Combine(c, appid + "_library_600x900.jpg");
    if (File.Exists(suelta)) return suelta;
    var d = Path.Combine(c, appid);
    return Directory.Exists(d) ? Directory.GetFiles(d, "library_600x900*.jpg", SearchOption.AllDirectories).FirstOrDefault() : null;
  }
  public static void Abrir(Ventana v) { var w = new VentanaSofa(v); w.Show(); w.Activate(); }
  public VentanaSofa(Ventana v) {
    Title = "Horizon PC en grande";
    WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; ShowInTaskbar = true;
    SetResourceReference(BackgroundProperty, "Fondo"); SetResourceReference(ForegroundProperty, "Tinta");
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 18;
    var todo = new DockPanel { Margin = new Thickness(48, 32, 48, 24) };
    var pie = new TextBlock { Text = "Flechas o mando para moverte · Intro o A para jugar · Esc o B para salir", FontSize = 15, Margin = new Thickness(0, 14, 0, 0) };
    pie.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    DockPanel.SetDock(pie, Dock.Bottom); todo.Children.Add(pie);
    var titulo = new TextBlock { Text = "Tus juegos", FontSize = 34, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 18) };
    DockPanel.SetDock(titulo, Dock.Top); todo.Children.Add(titulo);
    var rejilla = new WrapPanel();
    todo.Children.Add(new ScrollViewer { Content = rejilla, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
    Content = todo;
    var steam = Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
    if (steam != null) steam = steam.Replace('/', '\\');
    var juegos = Gaming.Juegos().Where(j => !j.Excluido && File.Exists(j.Ruta)).ToList();
    if (juegos.Count == 0) rejilla.Children.Add(new TextBlock { Text = "Todavía no hay juegos en tu lista. Añádelos en la página de Juegos.", TextWrapping = TextWrapping.Wrap });
    foreach (var uno in juegos) {
      var j = uno;
      var id = AppId(j.Ruta);
      var cara = Caratula(id, steam);
      var dentro = new Grid { Width = 168, Height = 252 };
      ImageSource foto = null;
      if (cara != null) try { using (var s = File.OpenRead(cara)) foto = Previa.Foto(s, 336); } catch (Exception ex) { Registro.Anotar("Carátula: " + ex.Message); }
      if (foto != null) dentro.Children.Add(new Image { Source = foto, Stretch = Stretch.UniformToFill });
      else { var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var ic = Lanzador.ImagenDe(j.Ruta); if (ic != null) p.Children.Add(new Image { Source = ic, Width = 72, Height = 72, Margin = new Thickness(0, 0, 0, 14) }); p.Children.Add(new TextBlock { Text = Path.GetFileNameWithoutExtension(j.Ruta), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center }); dentro.Children.Add(p); }
      var b = new Button { Content = dentro, Padding = new Thickness(6), Margin = new Thickness(0, 0, 16, 16), FocusVisualStyle = null, BorderThickness = new Thickness(3) };
      AutomationProperties.SetName(b, Path.GetFileNameWithoutExtension(j.Ruta));
      b.GotKeyboardFocus += (s, e) => { b.SetResourceReference(Control.BorderBrushProperty, "Acento"); b.BringIntoView(); };
      b.LostKeyboardFocus += (s, e) => b.BorderBrush = Brushes.Transparent;
      b.BorderBrush = Brushes.Transparent;
      b.Click += (s, e) => Ui.Intentar(() => { if (id != null) Lanzador.Uri("steam://rungameid/" + id); else Process.Start(new ProcessStartInfo(j.Ruta) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(j.Ruta) }); });
      rejilla.Children.Add(b);
    }
    Loaded += (s, e) => { if (juegos.Count > 0) ((Button)rejilla.Children[0]).Focus(); };
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    ushort antes = 0xFFFF;
    var mando = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
    mando.Tick += (s, e) => {
      if (!IsActive) return;
      Mando.Estado? leido;
      try { leido = Mando.Leer(); } catch (DllNotFoundException) { mando.Stop(); return; }
      if (leido == null) return;
      var x = leido.Value;
      ushort b = (ushort)(x.Botones | (x.Y1 > 18000 ? 1 : 0) | (x.Y1 < -18000 ? 2 : 0) | (x.X1 < -18000 ? 4 : 0) | (x.X1 > 18000 ? 8 : 0));
      int nuevo = b & ~antes;
      antes = b;
      var foco = Keyboard.FocusedElement as UIElement;
      if (foco == null) return;
      foreach (var d in new[] { Tuple.Create(1, FocusNavigationDirection.Up), Tuple.Create(2, FocusNavigationDirection.Down), Tuple.Create(4, FocusNavigationDirection.Left), Tuple.Create(8, FocusNavigationDirection.Right) }) if ((nuevo & d.Item1) != 0) foco.MoveFocus(new TraversalRequest(d.Item2));
      if ((nuevo & 0x1000) != 0 && foco is Button) foco.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
      if ((nuevo & 0x2000) != 0) Close();
    };
    mando.Start();
    Closed += (s, e) => mando.Stop();
  }
}

static class Conexion {
  // Media, variación (cuánto baila) y perdidos.
  public static Tuple<double, double, int> Cuentas(List<long?> l) {
    var ok = l.Where(x => x != null).Select(x => (double)x.Value).ToList();
    double baile = ok.Count < 2 ? 0 : ok.Zip(ok.Skip(1), (a, b) => Math.Abs(a - b)).Average();
    return Tuple.Create(ok.Count == 0 ? 0 : ok.Average(), baile, l.Count - ok.Count);
  }
  public static List<long?> Llamar(string a, int n) {
    var l = new List<long?>();
    using (var p = new Ping()) for (int i = 0; i < n; i++) { try { var r = p.Send(a, 1000); l.Add(r.Status == IPStatus.Success ? r.RoundtripTime : (long?)null); } catch (PingException) { l.Add(null); } System.Threading.Thread.Sleep(80); }
    return l;
  }
  public static string Router() {
    return NetworkInterface.GetAllNetworkInterfaces().Where(x => x.OperationalStatus == OperationalStatus.Up).SelectMany(x => x.GetIPProperties().GatewayAddresses).Select(x => x.Address.ToString()).FirstOrDefault(x => x.Contains(".") && x != "0.0.0.0");
  }
  public static string Dictamen(Tuple<double, double, int> router, Tuple<double, double, int> fuera, int n) {
    if (fuera.Item3 == n) return router == null || router.Item3 == n ? "No hay respuesta de tu router ni de internet. Puede que la red no deje hacer esta prueba o que estés sin conexión." : "Tu router contesta pero internet no.";
    var t = "Respuesta de internet: " + fuera.Item1.ToString("0") + " ms, con una variación de " + fuera.Item2.ToString("0") + " ms" + (fuera.Item3 > 0 ? " y " + fuera.Item3 + " de " + n + " mensajes perdidos" : " y sin pérdidas") + ".\n";
    if (router != null && router.Item3 < n && (router.Item1 > 15 || router.Item2 > 10 || router.Item3 > 0)) return t + "El problema está en casa, entre tu equipo y el router: usa cable o acércate a la Wi-Fi.";
    return t + (fuera.Item3 > n / 20 || fuera.Item2 > 25 ? "Inestable: en los juegos en línea notarás saltos. Mira si alguien está descargando o viendo vídeo." : fuera.Item1 < 40 ? "Muy buena para jugar en línea." : fuera.Item1 < 90 ? "Buena para casi todo." : "Lenta para juegos de disparos o lucha; para lo demás, bien.");
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Probar la conexión");
    var estado = Ui.Texto(en, "Manda 25 mensajes cortos a tu router y a un servidor público (1.1.1.1) y mide cuánto tardan en volver. No envía datos tuyos.");
    Piezas.Tarea(en, "Probar", estado, d => {
      var puerta = Router();
      d("Probando…");
      return Dictamen(puerta == null ? null : Cuentas(Llamar(puerta, 25)), Cuentas(Llamar("1.1.1.1", 25)), 25);
    }, r => estado.Text = r).Style = Estilo.De("Principal");
  }
}

static class Tramposos {
  // Los sistemas antitrampas pueden expulsar por tener algo pintando dentro del juego: con ellos no se abre RivaTuner.
  public static string De(string exe) {
    var d = Path.GetDirectoryName(exe);
    for (int i = 0; i < 2 && d != null && !Regex.IsMatch(Path.GetFileName(Path.GetDirectoryName(d) ?? ""), "^(common|games|program files.*|)$", RegexOptions.IgnoreCase); i++) d = Path.GetDirectoryName(d);
    try { return Mirar(d ?? "", 3); } catch (UnauthorizedAccessException) { return null; } catch (IOException) { return null; }
  }
  static string Mirar(string d, int nivel) {
    if (!Directory.Exists(d)) return null;
    foreach (var x in Directory.EnumerateFileSystemEntries(d)) {
      var n = Path.GetFileName(x).ToLowerInvariant();
      if (n.StartsWith("easyanticheat") || n == "start_protected_game.exe") return "Easy Anti-Cheat";
      if (n == "battleye" || n.StartsWith("beservice")) return "BattlEye";
      if (n.StartsWith("vgk") || n == "vanguard") return "Vanguard";
    }
    if (nivel > 0) foreach (var s in Directory.GetDirectories(d)) { var r = Mirar(s, nivel - 1); if (r != null) return r; }
    return null;
  }
}
