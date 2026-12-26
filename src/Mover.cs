// Colocar ventanas: zonas al arrastrar con Mayús, conjuntos guardados, siempre encima y miniaturas sobre la barra.
// Y la vista previa de un archivo con la barra espaciadora.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

static class Mover {
  [StructLayout(LayoutKind.Sequential)] public struct Marco { public int Izq, Arr, Der, Aba; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Marco m);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int que, out Marco m, int tam);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr w, IntPtr tras, int x, int y, int ancho, int alto, uint banderas);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int n);
  [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);

  static bool Propia(IntPtr w) { uint id; BarraWindows.GetWindowThreadProcessId(w, out id); using (var yo = Process.GetCurrentProcess()) return id == yo.Id; }
  // Fracciones de la pantalla donde está la ventana. Windows deja un borde invisible alrededor: se descuenta para que encajen.
  public static void A(IntPtr w, double x, double y, double ancho, double alto) {
    if (w == IntPtr.Zero || w == BarraWindows.DeWindows_() || (GetWindowLong(w, -16) & 0x00C00000) == 0 && !Propia(w)) return;   // sin título no es una ventana normal
    Poner(w, Forms.Screen.FromHandle(w).WorkingArea, new Rect(x, y, ancho, alto));
  }
  public static System.Drawing.Rectangle Pixeles(System.Drawing.Rectangle z, Rect f) {
    int izq = z.X + (int)Math.Round(z.Width * f.X), arr = z.Y + (int)Math.Round(z.Height * f.Y);
    return System.Drawing.Rectangle.FromLTRB(izq, arr, z.X + (int)Math.Round(z.Width * f.Right), z.Y + (int)Math.Round(z.Height * f.Bottom));
  }
  public static void Poner(IntPtr w, System.Drawing.Rectangle zona, Rect f) {
    if (IsZoomed(w) || BarraWindows.IsIconic(w)) BarraWindows.ShowWindow(w, 9);
    var r = Pixeles(zona, f);
    Marco todo, visto;
    GetWindowRect(w, out todo);
    if (DwmGetWindowAttribute(w, 9, out visto, 16) != 0) visto = todo;
    SetWindowPos(w, IntPtr.Zero, r.X - (visto.Izq - todo.Izq), r.Y - (visto.Arr - todo.Arr), r.Width + (visto.Izq - todo.Izq) + (todo.Der - visto.Der), r.Height + (visto.Arr - todo.Arr) + (todo.Aba - visto.Aba), 0x4 | 0x10);
  }
  // Devuelve si se ha quedado encima.
  public static bool Encima(IntPtr w) {
    bool ya = (GetWindowLong(w, -20) & 8) != 0;
    SetWindowPos(w, (IntPtr)(ya ? -2 : -1), 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
    return (GetWindowLong(w, -20) & 8) != 0;
  }

  // ---------- zonas al arrastrar ----------
  public static readonly Dictionary<string, Rect[]> Repartos = new Dictionary<string, Rect[]> {
    { "Dos mitades", new[] { new Rect(0, 0, 0.5, 1), new Rect(0.5, 0, 0.5, 1) } },
    { "Cuatro esquinas", new[] { new Rect(0, 0, 0.5, 0.5), new Rect(0.5, 0, 0.5, 0.5), new Rect(0, 0.5, 0.5, 0.5), new Rect(0.5, 0.5, 0.5, 0.5) } },
    { "Tres columnas", new[] { new Rect(0, 0, 1 / 3.0, 1), new Rect(1 / 3.0, 0, 1 / 3.0, 1), new Rect(2 / 3.0, 0, 1 / 3.0, 1) } },
    { "Grande y dos", new[] { new Rect(0, 0, 0.65, 1), new Rect(0.65, 0, 0.35, 0.5), new Rect(0.65, 0.5, 0.35, 0.5) } },
    { "Centro ancho", new[] { new Rect(0, 0, 0.25, 1), new Rect(0.25, 0, 0.5, 1), new Rect(0.75, 0, 0.25, 1) } } };
  public static int Zona(Rect[] zonas, double x, double y) { for (int i = 0; i < zonas.Length; i++) if (zonas[i].Contains(new Point(x, y))) return i; return -1; }
  delegate void Suceso(IntPtr gancho, uint que, IntPtr w, int objeto, int hijo, uint hilo, uint cuando);
  [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint de, uint a, IntPtr dll, Suceso f, uint proceso, uint hilo, uint banderas);
  static Suceso oido;
  static VentanaZonas guia;
  static DispatcherTimer mira;
  public static void Vigilar(Ventana v) {
    if (oido != null) return;
    oido = (g, que, w, objeto, hijo, hilo, cuando) => {
      if (objeto != 0) return;
      if (que == 0xA && v.Pref.Zonas != "Ninguna") {
        if (mira != null) mira.Stop();   // si se perdió el final del arrastre anterior
        mira = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        mira.Tick += (s, e) => {
          bool mayus = (GetAsyncKeyState(0x10) & 0x8000) != 0;
          if (mayus) { if (guia == null) { guia = new VentanaZonas(Forms.Screen.FromPoint(Forms.Cursor.Position), Repartos.ContainsKey(v.Pref.Zonas) ? Repartos[v.Pref.Zonas] : Repartos["Dos mitades"]); guia.Show(); } guia.Mirar(); }
          else if (guia != null) { guia.Close(); guia = null; }
        };
        mira.Start();
      } else if (que == 0xB && mira != null) {
        mira.Stop(); mira = null;
        if (guia == null) return;
        var z = guia; guia = null;
        z.Close();
        if (z.Elegida >= 0) Ui.Intentar(() => Poner(w, z.Pantalla.WorkingArea, z.Zonas[z.Elegida]));
      }
    };
    SetWinEventHook(0xA, 0xB, IntPtr.Zero, oido, 0, 0, 2);
  }

  // ---------- conjuntos: qué ventanas y dónde ----------
  public sealed class Puesta { public string Programa = "", Titulo = ""; public double X, Y, Ancho, Alto; public bool Maxima; }
  public sealed class Conjunto { public string Nombre = ""; public List<Puesta> Ventanas = new List<Puesta>(); }
  static string Fichero { get { return Entorno.Ruta("conjuntos.json"); } }
  public static List<Conjunto> Conjuntos() { return Guardado.Leer<List<Conjunto>>(Fichero); }
  public static void Guardar(List<Conjunto> l) { Guardado.Escribir(Fichero, l); }
  static string Ruta(IntPtr w) {
    uint id;
    BarraWindows.GetWindowThreadProcessId(w, out id);
    try { using (var p = Process.GetProcessById((int)id)) return p.MainModule.FileName; } catch (ArgumentException) { return null; } catch (System.ComponentModel.Win32Exception) { return null; } catch (InvalidOperationException) { return null; }
  }
  // Donde viven los programas instalados; no Descargas, ni temporales, ni otro equipo.
  public static bool DeFiar(string programa) {
    if (!Entorno.EsLocal(programa) || !programa.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return false;
    string f;
    try { f = Path.GetFullPath(programa); } catch (ArgumentException) { return false; } catch (NotSupportedException) { return false; } catch (PathTooLongException) { return false; }
    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    return !f.StartsWith(local + "\\Temp\\", StringComparison.OrdinalIgnoreCase) && new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
      Environment.GetFolderPath(Environment.SpecialFolder.Windows), local }.Any(r => f.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase));
  }
  public static Conjunto Ahora(string nombre) {
    var c = new Conjunto { Nombre = nombre };
    foreach (var w in BarraWindows.Ventanas()) {
      var r = Ruta(w);
      if (r == null || Propia(w) || r.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) continue;   // las de la Tienda no se pueden volver a abrir por su archivo
      Marco m;
      if (BarraWindows.IsIconic(w) || DwmGetWindowAttribute(w, 9, out m, 16) != 0) continue;
      var z = Forms.SystemInformation.VirtualScreen;
      c.Ventanas.Add(new Puesta { Programa = r, Titulo = BarraWindows.Titulo(w), X = (double)(m.Izq - z.X) / z.Width, Y = (double)(m.Arr - z.Y) / z.Height, Ancho = (double)(m.Der - m.Izq) / z.Width, Alto = (double)(m.Aba - m.Arr) / z.Height, Maxima = IsZoomed(w) });
    }
    return c;
  }
  // Coloca las que ya están abiertas y abre las que falten.
  public static async Task Colocar(Conjunto c) {
    var usadas = new HashSet<IntPtr>();
    var faltan = c.Ventanas.ToList();
    for (int vuelta = 0; vuelta < 24 && faltan.Count > 0; vuelta++) {
      var hay = BarraWindows.Ventanas().Where(w => !usadas.Contains(w)).Select(w => Tuple.Create(w, Ruta(w), BarraWindows.Titulo(w))).ToList();
      foreach (var p in faltan.ToList()) {
        var w = hay.Where(h => !usadas.Contains(h.Item1) && String.Equals(h.Item2, p.Programa, StringComparison.OrdinalIgnoreCase)).OrderByDescending(h => h.Item3 == p.Titulo).FirstOrDefault();
        if (w == null) continue;
        usadas.Add(w.Item1);
        faltan.Remove(p);
        Poner(w.Item1, Forms.SystemInformation.VirtualScreen, new Rect(p.X, p.Y, p.Ancho, p.Alto));
        if (p.Maxima) BarraWindows.ShowWindow(w.Item1, 3);
      }
      if (vuelta == 0) foreach (var p in faltan.GroupBy(x => x.Programa).Select(g => g.First()).Where(x => File.Exists(x.Programa))) try { Process.Start(new ProcessStartInfo(p.Programa) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(p.Programa) }).Dispose(); } catch (System.ComponentModel.Win32Exception ex) { Registro.Anotar("Conjunto: " + ex.Message); }
      if (faltan.Count > 0) await Task.Delay(500);
    }
  }
  public static void Vista(Panel en, Ventana v) {
    en.Children.Clear();
    Ui.Rotulo(en, "Colocar ventanas");
    Ui.Texto(en, "Arrastra una ventana con Mayús pulsada para soltarla en una zona. Reparto:");
    var nombres = new[] { "Ninguna" }.Concat(Repartos.Keys).ToArray();
    Piezas.Lista(en, "Reparto de las zonas", nombres, Math.Max(0, Array.IndexOf(nombres, v.Pref.Zonas)), n => { v.Pref.Zonas = nombres[n]; v.Pref.Guardar(); });
    Ui.Rotulo(en, "Tus conjuntos");
    Ui.Texto(en, "Guarda qué ventanas tienes abiertas y dónde, y recupéralas de una vez.");
    var l = Conjuntos();
    foreach (var uno in l) {
      var c = uno;
      Piezas.Renglon(en, c.Nombre, String.Join(", ", c.Ventanas.Select(p => Path.GetFileNameWithoutExtension(p.Programa)).Distinct()), Piezas.Acc("\uE768", "Poner " + c.Nombre, async () => { try { await Colocar(c); } catch (Exception ex) { Ui.Fallo(ex); } }), Piezas.Acc("\uE74D", "Quitar " + c.Nombre, () => { l.Remove(c); Guardar(l); Vista(en, v); }));
    }
    var caja = new TextBox { MaxLength = 30 };
    AutomationProperties.SetName(caja, "Nombre del conjunto");
    Ui.Pista(en, caja, "Nombre: estudiar, trabajo…");
    Ui.Boton(en, "Guardar lo que tengo ahora", () => {
      var n = caja.Text.Trim().Length == 0 ? "Conjunto " + (l.Count + 1) : caja.Text.Trim();
      var c = Ahora(n);
      if (c.Ventanas.Count == 0) { Notita.Decir("No hay ventanas abiertas que guardar."); return; }
      l.RemoveAll(x => x.Nombre == n); l.Add(c); Guardar(l); Vista(en, v);
    }).HorizontalAlignment = HorizontalAlignment.Left;
  }
}

class VentanaZonas : Window {
  public readonly Rect[] Zonas;
  public readonly Forms.Screen Pantalla;
  public int Elegida = -1;
  readonly Border[] cajas;
  public VentanaZonas(Forms.Screen pantalla, Rect[] zonas) {
    Zonas = zonas; Pantalla = pantalla;
    Title = "Zonas para ventanas";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; AllowsTransparency = true; Background = Brushes.Transparent; IsHitTestVisible = false;
    BarraWindows.SinFoco(this);
    double k = Lugar.Escala;
    var z = pantalla.WorkingArea;
    Left = z.X / k; Top = z.Y / k; Width = z.Width / k; Height = z.Height / k;
    var c = new Canvas();
    cajas = zonas.Select(r => { var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(2), Width = Math.Max(1, r.Width * Width - 12), Height = Math.Max(1, r.Height * Height - 12), Opacity = 0.55 }; b.SetResourceReference(Border.BorderBrushProperty, "Acento"); b.SetResourceReference(Border.BackgroundProperty, "Panel"); Canvas.SetLeft(b, r.X * Width + 6); Canvas.SetTop(b, r.Y * Height + 6); c.Children.Add(b); return b; }).ToArray();
    Content = c;
    Loaded += (s, e) => Estilo.Aparecer(c, 0, 0, 120);
  }
  public void Mirar() {
    var p = Forms.Cursor.Position; var z = Pantalla.WorkingArea;
    int n = Mover.Zona(Zonas, (double)(p.X - z.X) / z.Width, (double)(p.Y - z.Y) / z.Height);
    if (n == Elegida) return;
    Elegida = n;
    for (int i = 0; i < cajas.Length; i++) { cajas[i].SetResourceReference(Border.BackgroundProperty, i == n ? "Acento" : "Panel"); cajas[i].Opacity = i == n ? 0.7 : 0.55; }
  }
}

// Lo que hay en una ventana, en pequeño, al dejar el ratón sobre su botón. La pinta Windows en directo.
class Miniatura : Window {
  [StructLayout(LayoutKind.Sequential)] struct Propiedades { public int Banderas; public Mover.Marco Destino, Origen; public byte Opacidad; [MarshalAs(UnmanagedType.Bool)] public bool Visible, SoloDentro; }
  [StructLayout(LayoutKind.Sequential)] struct Medida { public int Ancho, Alto; }
  [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr destino, IntPtr origen, out IntPtr id);
  [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr id);
  [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr id, out Medida m);
  [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr id, ref Propiedades p);
  static Miniatura abierta;
  static DispatcherTimer espera;
  IntPtr id;
  // Sale tras un momento quieto encima; con una ya a la vista, la siguiente sale al instante.
  public static void Para(Button boton, IntPtr w) {
    boton.MouseEnter += (s, e) => Luego(abierta != null ? 60 : 450, () => { if (boton.IsMouseOver) Ui.Intentar(() => { Quitar(true); abierta = new Miniatura(boton, w); abierta.Show(); }); });
    boton.MouseLeave += (s, e) => Quitar(false);
    boton.PreviewMouseDown += (s, e) => Quitar(true);
    boton.Unloaded += (s, e) => Quitar(true);
  }
  // Solo hay una cosa pendiente a la vez: abrir la siguiente o cerrar esta. Una espera olvidada anulaba todas las demás.
  public static void Luego(int ms, Action accion) {
    if (espera != null) espera.Stop();
    var t = espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
    t.Tick += (s, e) => { t.Stop(); accion(); };
    t.Start();
  }
  static void Quitar(bool ya) {
    var m = abierta;
    if (ya || m == null) { if (espera != null) espera.Stop(); abierta = null; if (m != null) m.Close(); return; }
    Luego(300, () => { if (abierta == m && !m.IsMouseOver) { abierta = null; m.Close(); } });   // lo que se tarda en llevar el ratón hasta ella
  }
  Miniatura(Button boton, IntPtr w) {
    Title = "Miniatura";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; Width = 220; Height = 160;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 12;
    SetResourceReference(BackgroundProperty, "Panel"); SetResourceReference(ForegroundProperty, "Tinta");
    BarraWindows.SinFoco(this);
    var t = new TextBlock { Text = BarraWindows.Titulo(w), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(10, 6, 34, 4), VerticalAlignment = VerticalAlignment.Top };
    var cruz = new Button { Content = Estilo.Glifo("\uE711", 10), Style = Estilo.De("Plano"), Width = 28, Height = 24, Padding = new Thickness(0), Margin = new Thickness(0, 2, 2, 0),
      HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, HorizontalContentAlignment = HorizontalAlignment.Center, ToolTip = "Cerrar ventana" };
    System.Windows.Automation.AutomationProperties.SetName(cruz, "Cerrar ventana");
    cruz.Click += (s, e) => { Quitar(true); BarraWindows.Cerrar(w); };
    var dentro = new Grid();
    // Minimizada, Windows no guarda su imagen: se enseña el icono.
    bool guardada = BarraWindows.IsIconic(w);
    if (guardada) dentro.Children.Add(new Image { Source = ((Grid)boton.Content).Children.OfType<Image>().First().Source, Width = 48, Height = 48, Margin = new Thickness(0, 24, 0, 0) });
    dentro.Children.Add(t); dentro.Children.Add(cruz);
    var linea = new Border { Child = dentro, BorderThickness = new Thickness(1) };
    linea.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = linea;
    MouseLeftButtonUp += (s, e) => { Quitar(true); BarraWindows.Traer(w); };
    MouseLeave += (s, e) => Quitar(false);
    var barra = Window.GetWindow(boton);
    var x = boton.TranslatePoint(new Point(boton.ActualWidth / 2, 0), barra).X + barra.Left;
    SourceInitialized += (s, e) => {
      var yo = new WindowInteropHelper(this).Handle;
      Medida m;
      if (!guardada && DwmRegisterThumbnail(yo, w, out id) == 0 && DwmQueryThumbnailSourceSize(id, out m) == 0 && m.Ancho > 0 && m.Alto > 0) {
        double k = Lugar.Escala, f = Math.Min(240.0 / m.Ancho, 150.0 / m.Alto), an = Math.Max(110, m.Ancho * f), al = m.Alto * f;
        Width = an + 20; Height = al + 40;
        var p = new Propiedades { Banderas = 1 | 4 | 8 | 16, Opacidad = 255, Visible = true, SoloDentro = false, Destino = new Mover.Marco { Izq = (int)((10 + (an - m.Ancho * f) / 2) * k), Arr = (int)(30 * k), Der = (int)((10 + (an + m.Ancho * f) / 2) * k), Aba = (int)((30 + al) * k) } };
        DwmUpdateThumbnailProperties(id, ref p);
      }
      Left = Math.Max(barra.Left + 6, Math.Min(barra.Left + barra.Width - Width - 6, x - Width / 2)); Top = barra.Top - Height - 8;
    };
    Closed += (s, e) => { if (id != IntPtr.Zero) DwmUnregisterThumbnail(id); };
  }
}

// Con un archivo elegido en el Explorador, la barra espaciadora lo enseña sin abrir ningún programa.
class Previa : Window {
  static Previa abierta;
  [StructLayout(LayoutKind.Sequential)] struct Hilo { public int Tam, Banderas; public IntPtr Activa, Foco, Captura, Menu, Mover, Cursor; public Mover.Marco Sitio; }
  [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint hilo, ref Hilo h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder s, int n);
  static string Clase(IntPtr w) { var s = new StringBuilder(64); GetClassName(w, s, 64); return s.ToString(); }
  // Solo con el foco en la lista de archivos: escribiendo un nombre o buscando, el espacio es un espacio.
  public static bool EnLista() {
    var w = BarraWindows.GetForegroundWindow();
    var c = Clase(w);
    if (c != "CabinetWClass" && c != "Progman" && c != "WorkerW") return false;
    uint id;
    var h = new Hilo { Tam = Marshal.SizeOf(typeof(Hilo)) };
    if (!GetGUIThreadInfo(BarraWindows.GetWindowThreadProcessId(w, out id), ref h)) return false;
    var f = Clase(h.Foco);
    return f == "DirectUIHWND" || f == "SysListView32";
  }
  static string Elegido() {
    var w = BarraWindows.GetForegroundWindow();
    dynamic ventanas = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
    if (Clase(w) != "CabinetWClass") {
      object lugar = 0, vacio = null; int hwnd = 0;
      dynamic e = ventanas.FindWindowSW(ref lugar, ref vacio, 8, ref hwnd, 1);
      foreach (dynamic i in e.Document.SelectedItems()) return i.Path;
      return null;
    }
    // En Windows 11 hay pestañas: la que se ve es la primera ShellTabWindowClass y solo una tiene algo elegido casi siempre.
    foreach (dynamic x in ventanas) if (x != null && (long)x.HWND == w.ToInt64()) foreach (dynamic i in x.Document.SelectedItems()) return i.Path;
    return null;
  }
  public static void Alternar() {
    if (abierta != null) { abierta.Close(); return; }
    var f = Elegido();
    if (f == null || !File.Exists(f) && !Directory.Exists(f)) return;
    abierta = new Previa(f);
    abierta.Closed += (s, e) => abierta = null;
    abierta.Show();
    abierta.Activate();
  }
  static readonly string[] Fotos = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".ico", ".webp", ".heic" }, Medios = { ".mp4", ".mov", ".wmv", ".avi", ".mkv", ".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac" };
  public static ImageSource Foto(Stream s, int ancho = 1400) {
    var cuadro = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0];
    int real = cuadro.PixelWidth, giro = 0;
    // El móvil guarda la foto tumbada y apunta cómo girarla.
    try { var m = cuadro.Metadata as BitmapMetadata; giro = Convert.ToInt32(m == null ? null : m.GetQuery("/app1/ifd/{ushort=274}")); }
    catch (Exception ex) { if (!(ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException || ex is IOException || ex is System.Runtime.InteropServices.COMException)) throw; }
    s.Position = 0;
    var b = new BitmapImage();
    b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s;
    if (real > ancho) b.DecodePixelWidth = ancho;
    b.Rotation = giro == 3 ? Rotation.Rotate180 : giro == 6 ? Rotation.Rotate90 : giro == 8 ? Rotation.Rotate270 : Rotation.Rotate0;
    b.EndInit(); b.Freeze();
    return b;
  }
  public Previa(string f) {
    Title = "Vista previa";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
    SetResourceReference(BackgroundProperty, "Panel"); SetResourceReference(ForegroundProperty, "Tinta");
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13;
    var area = SystemParameters.WorkArea;
    Width = Math.Min(860, area.Width * 0.7); Height = Math.Min(660, area.Height * 0.8);
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
    var cabeza = new DockPanel { Margin = new Thickness(14, 8, 8, 6) };
    var botones = new StackPanel { Orientation = Orientation.Horizontal };
    Ui.Boton(botones, "Abrir", () => { Close(); Process.Start(new ProcessStartInfo(f) { UseShellExecute = true }); });
    Ui.Icono(botones, "\uE711", "Cerrar", Close).Style = Estilo.De("Plano");
    DockPanel.SetDock(botones, Dock.Right);
    cabeza.Children.Add(botones);
    var nota = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    cabeza.Children.Add(nota);
    var hueco = new Grid { Margin = new Thickness(14, 0, 14, 14) };
    var todo = new DockPanel();
    DockPanel.SetDock(cabeza, Dock.Top);
    todo.Children.Add(cabeza); todo.Children.Add(hueco);
    var linea = new Border { Child = todo, BorderThickness = new Thickness(1) };
    linea.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = linea;
    PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape || e.Key == Key.Space) { e.Handled = true; Close(); } };
    bool cerrando = false;
    Closing += (s, e) => cerrando = true;
    Deactivated += (s, e) => { if (!cerrando) Close(); };
    Loaded += (s, e) => Estilo.Aparecer(todo, 0, 10);
    var ext = Path.GetExtension(f).ToLowerInvariant();
    if (Directory.Exists(f)) {
      nota.Text = Path.GetFileName(f);
      var d = new DirectoryInfo(f);
      var dentro = new StackPanel();
      try {
        var hijos = d.GetFileSystemInfos().Where(x => (x.Attributes & FileAttributes.Hidden) == 0).ToList();
        nota.Text += " · " + hijos.Count + " elementos";
        foreach (var h in hijos.Take(40)) dentro.Children.Add(new TextBlock { Text = (h is DirectoryInfo ? "📁  " : "     ") + h.Name, Margin = new Thickness(0, 2, 0, 2) });
      } catch (UnauthorizedAccessException) { Ui.Texto(dentro, "No tienes permiso para ver esta carpeta."); }
      hueco.Children.Add(new ScrollViewer { Content = dentro, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
      return;
    }
    var info = new FileInfo(f);
    nota.Text = info.Name + " · " + (info.Length >= 1 << 20 ? Espacio.Tam(info.Length) : (info.Length + 1023 >> 10) + " KB") + " · " + info.LastWriteTime.ToString("d/M/yyyy HH:mm");
    Action<string> texto = t => hueco.Children.Add(new TextBox { Text = t.Length > 200000 ? t.Substring(0, 200000) : t, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, AcceptsReturn = true, BorderThickness = new Thickness(0) });
    if (Fotos.Contains(ext)) {
      try { using (var s = File.OpenRead(f)) hueco.Children.Add(new Image { Source = Foto(s), Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }); return; }
      catch (NotSupportedException) { texto("Windows no tiene lo necesario para enseñar este tipo de foto."); return; }
      catch (Exception ex) { Registro.Anotar("Vista previa: " + ex.Message); texto("No se puede enseñar: la imagen está dañada o la usa otro programa."); return; }
    }
    if (Medios.Contains(ext)) {
      var m = new MediaElement { Source = new Uri(f), LoadedBehavior = MediaState.Play, UnloadedBehavior = MediaState.Close, Volume = 0.6 };
      m.MediaFailed += (s, e) => { hueco.Children.Clear(); texto("Windows no sabe reproducir este archivo."); };
      if (ext == ".mp3" || ext == ".wav" || ext == ".wma" || ext == ".m4a" || ext == ".aac" || ext == ".flac") { var g = Estilo.Glifo("\uE8D6", 72); g.HorizontalAlignment = HorizontalAlignment.Center; g.VerticalAlignment = VerticalAlignment.Center; hueco.Children.Add(g); }
      hueco.Children.Add(m);
      return;
    }
    var estado = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
    hueco.Children.Add(estado);
    if (ext == ".pdf") Piezas.Correr(null, estado, d => { int n; var b = Moderno.FotoDePdf(f, out n); return Tuple.Create(b, n); }, r => { using (var s = new MemoryStream(r.Item1)) hueco.Children.Add(new ScrollViewer { Content = new Image { Source = Foto(s), Stretch = Stretch.Uniform }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }); nota.Text += " · " + r.Item2 + (r.Item2 == 1 ? " página" : " páginas"); });
    else if (Textos.SeLee(f) || new[] { ".ini", ".cfg", ".cs", ".js", ".css", ".py", ".ps1", ".bat", ".cmd", ".yml", ".yaml", ".srt" }.Contains(ext)) Piezas.Correr(null, estado, d => Textos.DeArchivo(f), texto);
    else { var ic = Lanzador.ImagenDe(f); hueco.Children.Remove(estado); var p = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; if (ic != null) p.Children.Add(new Image { Source = ic, Width = 96, Height = 96 }); p.Children.Add(new TextBlock { Text = "Este tipo de archivo no se puede enseñar aquí.", Margin = new Thickness(0, 12, 0, 0) }); hueco.Children.Add(p); }
  }
}
