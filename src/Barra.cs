// La barra y la islita de Horizonte. La barra de Windows solo se oculta: no se quita ni se modifica.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class BarraWindows {
  [StructLayout(LayoutKind.Sequential)] public struct Caja { public int Izq, Arr, Der, Aba; }
  delegate bool Cada(IntPtr w, IntPtr dato);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string titulo);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr padre, IntPtr tras, string clase, string titulo);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr w, int orden);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr w);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")] static extern bool EnumWindows(Cada f, IntPtr dato);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr w, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr w, int cual);
  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int indice);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr w, int indice, int valor);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w, out uint id);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w, out Caja c);
  [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr w, int msg, IntPtr a, IntPtr b, int banderas, int espera, out IntPtr r);
  [DllImport("user32.dll")] static extern IntPtr GetClassLongPtr(IntPtr w, int indice);
  // El icono que la ventana declara; si no, el de su programa.
  public static ImageSource Icono(IntPtr w) {
    try {
      if (EsPermiso(w)) return Imaging.CreateBitmapSourceFromHIcon(System.Drawing.SystemIcons.Shield.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
      IntPtr h;
      SendMessageTimeout(w, 0x7F, (IntPtr)1, IntPtr.Zero, 2, 100, out h);
      if (h == IntPtr.Zero) h = GetClassLongPtr(w, -14);
      if (h != IntPtr.Zero) return Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
      using (var i = System.Drawing.Icon.ExtractAssociatedIcon(Programa(w)))
        return Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
    } catch (Exception) { return null; }
  }
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr w, int atributo, out int valor, int tamano);

  // La barra de Windows de verdad: la de Bandeja tiene la misma clase y va delante.
  public static IntPtr DeWindows_() {
    var w = IntPtr.Zero;
    while ((w = FindWindowEx(IntPtr.Zero, w, "Shell_TrayWnd", null)) != IntPtr.Zero && Titulo(w) == Bandeja.Titulo) { }
    return w;
  }
  public static void Mostrar(bool visible) {
    Action<IntPtr> poner = w => { if (IsWindowVisible(w) != visible) ShowWindow(w, visible ? 5 : 0); };
    poner(DeWindows_());
    for (var w = IntPtr.Zero; (w = FindWindowEx(IntPtr.Zero, w, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero; ) poner(w);
  }
  static string Guardia(int id) { return "Local\\HorizonteBarra" + id; }
  // Un proceso aparte que espera a que Horizonte termine. Con uno basta; si alguien lo cierra, se pone otro.
  public static void Vigilar() {
    using (var yo = Process.GetCurrentProcess()) {
      System.Threading.Mutex hay;
      if (System.Threading.Mutex.TryOpenExisting(Guardia(yo.Id), out hay)) { hay.Dispose(); return; }
      Process.Start(new ProcessStartInfo(yo.MainModule.FileName, "--barra " + yo.Id) { UseShellExecute = false }).Dispose();
    }
  }
  // El Administrador de tareas cierra un programa con todos los que ha abierto. Por eso el que abre Horizonte abre a
  // otro y termina: el que queda ya no cuelga de nadie y puede devolver la barra.
  public static void Esperar(int id, bool suelto) {
    if (!suelto) {
      using (var yo = Process.GetCurrentProcess()) Process.Start(new ProcessStartInfo(yo.MainModule.FileName, "--barra " + id + " suelto") { UseShellExecute = false }).Dispose();
      return;
    }
    bool primero;
    using (new System.Threading.Mutex(true, Guardia(id), out primero)) {
      if (!primero) return;
      try { using (var p = Process.GetProcessById(id)) p.WaitForExit(); } catch (ArgumentException) { }
      Mostrar(true);
    }
  }
  // Qué aplicación es una ventana, con el mismo identificador que usa Inicio, para juntarla con su anclada.
  [StructLayout(LayoutKind.Sequential)] struct Clave { public Guid Formato; public int Numero; }
  [StructLayout(LayoutKind.Sequential)] struct Valor { public ushort Tipo, A, B, C; public IntPtr Dato, Mas; }
  [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Propiedades { void Cuantas(out uint n); void Cual(uint i, out Clave c); void Leer(ref Clave c, out Valor v); }
  [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr w, ref Guid interfaz, [MarshalAs(UnmanagedType.Interface)] out Propiedades p);
  [DllImport("ole32.dll")] static extern int PropVariantClear(ref Valor v);
  [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int acceso, bool heredar, uint id);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr proceso, ref int largo, StringBuilder id);
  [DllImport("shell32.dll")] static extern int SHGetPropertyStoreFromIDList(IntPtr lista, int opciones, ref Guid interfaz, [MarshalAs(UnmanagedType.Interface)] out Propiedades p);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr proceso, int opciones, StringBuilder ruta, ref int largo);
  static string Texto(Propiedades p, string formato, int numero) {
    var clave = new Clave { Formato = new Guid(formato), Numero = numero };
    Valor v;
    p.Leer(ref clave, out v);
    var s = v.Tipo == 31 ? Marshal.PtrToStringUni(v.Dato) : null;
    PropVariantClear(ref v);
    return s;
  }
  // Lo anclado en la barra de Windows, en orden: identificador y .exe. Windows lo guarda como una fila de trozos: un 0, su largo y su contenido.
  public static List<KeyValuePair<string, string>> Anclado() {
    var l = new List<KeyValuePair<string, string>>();
    foreach (var trozo in Trozos(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband", "Favorites", null) as byte[])) {
      var m = Marshal.AllocCoTaskMem(trozo.Length + 2);
      try {
        Marshal.Copy(trozo, 0, m, trozo.Length);
        Marshal.WriteInt16(m, trozo.Length, 0);
        var interfaz = typeof(Propiedades).GUID;
        Propiedades p;
        if (SHGetPropertyStoreFromIDList(m, 0, ref interfaz, out p) != 0) continue;   // un acceso que ya no existe
        l.Add(new KeyValuePair<string, string>(Texto(p, "9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5), Texto(p, "B9B4B3FC-2B51-4A42-B5D8-324146AFCF25", 2)));
        Marshal.ReleaseComObject(p);
      } finally { Marshal.FreeCoTaskMem(m); }
    }
    return l;
  }
  public static List<byte[]> Trozos(byte[] b) {
    var l = new List<byte[]>();
    for (int i = 0; b != null && i + 5 <= b.Length && b[i] == 0; ) {
      int n = BitConverter.ToInt32(b, i + 1);
      if (n <= 0 || n > b.Length - i - 5) break;
      l.Add(b.Skip(i + 5).Take(n).ToArray());
      i += 5 + n;
    }
    return l;
  }
  public static string Programa(IntPtr w) {
    uint proceso;
    GetWindowThreadProcessId(w, out proceso);
    var h = OpenProcess(0x1000, false, proceso);
    if (h == IntPtr.Zero) return null;
    try {
      int largo = 1024;
      var s = new StringBuilder(largo);
      return QueryFullProcessImageName(h, 0, s, ref largo) ? s.ToString() : null;
    } finally { CloseHandle(h); }
  }
  public static string Aplicacion(IntPtr w) {
    var interfaz = typeof(Propiedades).GUID;
    Propiedades p;
    if (SHGetPropertyStoreForWindow(w, ref interfaz, out p) == 0) {
      var id = Texto(p, "9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5);
      Marshal.ReleaseComObject(p);
      if (!String.IsNullOrEmpty(id)) return id;
    }
    if (Clase(w) == "CabinetWClass") return "Microsoft.Windows.Explorer";
    uint proceso;
    GetWindowThreadProcessId(w, out proceso);
    var h = OpenProcess(0x1000, false, proceso);
    if (h == IntPtr.Zero) return null;
    try {
      int largo = 256;
      var s = new StringBuilder(largo);
      return GetApplicationUserModelId(h, ref largo, s) == 0 ? s.ToString() : null;
    } finally { CloseHandle(h); }
  }
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int msg, IntPtr a, IntPtr b);
  // Lo mismo que pulsar la X: el programa puede preguntar si guardar antes.
  public static void Cerrar(IntPtr w) { if (!PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero)) PostMessage(w, 0x112, (IntPtr)0xF060, IntPtr.Zero); }
  // Minimizar o volver a abrir. A las ventanas de administrador y a los permisos Windows solo les deja llegar la orden de su propio menú.
  public static void Minimizar(IntPtr w, bool si) {
    ShowWindow(w, si ? 6 : 9);
    if (IsIconic(w) != si) PostMessage(w, 0x112, (IntPtr)(si ? 0xF020 : 0xF120), IntPtr.Zero);
  }
  // El «¿Quieres permitir…?» que Windows deja minimizado en la barra cuando quien lo pide no está delante.
  public static bool EsPermiso(IntPtr w) { return Clase(w).StartsWith("$$$Secure UAP", StringComparison.Ordinal); }
  public static DateTime Pulsado;   // última vez que se abrió o pulsó algo en Horizonte
  delegate void Aviso(IntPtr gancho, uint suceso, IntPtr w, int objeto, int hijo, uint hilo, uint hora);
  [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint desde, uint hasta, IntPtr modulo, Aviso f, uint proceso, uint hilo, uint banderas);
  static Aviso alCambiar;   // referencia viva mientras Windows pueda llamar
  // Avisa en el acto al cambiar de ventana, sin esperar al temporizador.
  public static void AlCambiarDeVentana(Action accion) {
    alCambiar = (g, s, w, o, h, t, ms) => {
      try { accion(); } catch (Exception ex) { Registro.Anotar(ex.ToString()); }
    };
    SetWinEventHook(3, 3, IntPtr.Zero, alCambiar, 0, 0, 0);
  }
  // Sin tener el foco, un menú no se entera de que se pulsa fuera y se queda abierto.
  public static void Tomar(Window v) { SetForegroundWindow(new WindowInteropHelper(v).Handle); }
  // Para que pulsar la barra o la islita no quite el foco a lo que se está usando.
  public static void SinFoco(Window v) {
    v.SourceInitialized += (s, e) => {
      var w = new WindowInteropHelper(v).Handle;
      SetWindowLong(w, -20, GetWindowLong(w, -20) | 0x08000000 | 0x80);
    };
    v.PreviewMouseRightButtonDown += (s, e) => Tomar(v);   // al bajar el botón: con el menú ya abierto, lo cerraría
  }
  public static string ProcesoDelante() {
    uint id;
    GetWindowThreadProcessId(GetForegroundWindow(), out id);
    try { using (var p = Process.GetProcessById((int)id)) return p.ProcessName; }
    catch (ArgumentException) { return null; }
  }
  static string Clase(IntPtr w) { var s = new StringBuilder(128); GetClassName(w, s, 128); return s.ToString(); }
  public static string Titulo(IntPtr w) { var s = new StringBuilder(256); GetWindowText(w, s, 256); return s.ToString(); }

  // Las mismas ventanas que enseñaría la barra de Windows.
  public static List<IntPtr> Ventanas() {
    var l = new List<IntPtr>();
    EnumWindows((w, d) => {
      int ex = GetWindowLong(w, -20), oculta = 0;
      if (IsWindowVisible(w) && Titulo(w).Length > 0 && (ex & 0x80) == 0 && (GetWindow(w, 4) == IntPtr.Zero || (ex & 0x40000) != 0) &&
          (DwmGetWindowAttribute(w, 14, out oculta, 4) != 0 || oculta == 0) && Clase(w) != "Progman") l.Add(w);
      return true;
    }, IntPtr.Zero);
    return l;
  }
  public static string Delante() {
    var w = GetForegroundWindow();
    int oculta;
    Caja c;
    GetWindowRect(w, out c);
    DwmGetWindowAttribute(w, 14, out oculta, 4);
    return Clase(w) + " «" + Titulo(w) + "» de " + ProcesoDelante() + ", " + c.Izq + "," + c.Arr + " a " + c.Der + "," + c.Aba + (IsWindowVisible(w) ? "" : ", invisible") + (oculta == 0 ? "" : ", oculta " + oculta) +
      ", estilo " + GetWindowLong(w, -16).ToString("X") + "/" + GetWindowLong(w, -20).ToString("X");
  }
  // ---------- abrir algo teniendo un juego delante ----------
  [DllImport("user32.dll")] static extern bool AttachThreadInput(uint de, uint a, bool unir);
  [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr w);
  [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  static uint De(IntPtr w) { uint id; GetWindowThreadProcessId(w, out id); return id; }
  // Windows no deja que un programa se ponga delante de otro que se está usando; unido a su entrada, sí.
  public static void PonerDelante(IntPtr w) {
    if (IsIconic(w)) Minimizar(w, false);
    if (SetForegroundWindow(w) && GetForegroundWindow() == w) return;
    uint nada, suyo = GetWindowThreadProcessId(GetForegroundWindow(), out nada), mio = GetCurrentThreadId();
    bool unido = suyo != 0 && suyo != mio && AttachThreadInput(mio, suyo, true);
    try { BringWindowToTop(w); SetForegroundWindow(w); } finally { if (unido) AttachThreadInput(mio, suyo, false); }
  }
  static bool Llena(IntPtr w) {
    Caja c;
    if (!GetWindowRect(w, out c)) return false;
    var z = System.Windows.Forms.Screen.FromHandle(w).Bounds;
    return c.Izq <= z.Left && c.Arr <= z.Top && c.Der >= z.Right && c.Aba >= z.Bottom;
  }
  static IntPtr visto; static DateTime vistoA;   // el último juego que estuvo delante: algunos se minimizan al salir el menú
  public static void Visto() { visto = GetForegroundWindow(); vistoA = DateTime.Now; }
  // El juego o vídeo a pantalla completa que hay detrás de Horizonte; cero si no hay. Las capas que dejan pasar el ratón (datos en pantalla) no cuentan.
  public static IntPtr Tapando() {
    var yo = (uint)Process.GetCurrentProcess().Id;
    foreach (var w in Ventanas().Where(x => !IsIconic(x) && De(x) != yo && (GetWindowLong(x, -20) & 0x20) == 0 && Llena(x)))
      try { using (var p = Process.GetProcessById((int)De(w))) if (!DeWindows.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase)) return w; }
      catch (ArgumentException) { }
    return visto != IntPtr.Zero && IsIconic(visto) && (DateTime.Now - vistoA).TotalSeconds < 60 ? visto : IntPtr.Zero;
  }
  // Trae una ventana y se asegura: al cerrarse el menú, Windows a veces le devuelve el sitio al juego.
  public static void Traer(IntPtr w) {
    var juego = Tapando();
    if (juego == w) juego = IntPtr.Zero;
    PonerDelante(w);
    // Un juego «siempre encima» la taparía: se minimiza, como con Alt+Tab. Después y sin activar nada (7): si no, Windows pone delante la que le parece.
    if (juego != IntPtr.Zero && (GetWindowLong(juego, -20) & 8) != 0 && !IsIconic(juego) && System.Windows.Forms.Screen.FromHandle(juego).DeviceName == System.Windows.Forms.Screen.FromHandle(w).DeviceName) ShowWindow(juego, 7);
    if (juego == IntPtr.Zero) return;
    var yo = (uint)Process.GetCurrentProcess().Id;
    int van = 0;
    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
    t.Tick += (s, e) => {
      var delante = GetForegroundWindow();
      if (++van >= 10) t.Stop();
      if (delante == IntPtr.Zero || delante == juego || De(delante) == yo) PonerDelante(w);
    };
    t.Start();
  }
  // Con un juego a pantalla completa, lo que se abre se quedaría detrás. Si ya estaba abierto, se trae; si no, se espera a que salga su ventana.
  public static void AbrirDelante(string id, Action abrir) {
    var juego = Tapando();
    var antes = new HashSet<IntPtr>(Ventanas());
    if (juego != IntPtr.Zero) {
      var abierta = Lanzador.Abierta(id, antes.Where(x => x != juego && De(x) != De(juego)));
      if (abierta != IntPtr.Zero) { Traer(abierta); return; }
    }
    abrir();
    if (juego == IntPtr.Zero) return;
    var yo = (uint)Process.GetCurrentProcess().Id;
    var traidas = new HashSet<IntPtr>();
    int van = 0;
    var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
    t.Tick += (s, e) => {
      try {
        var delante = GetForegroundWindow();
        // Quince segundos, o hasta que la persona se vaya a otra cosa.
        if (++van > 60 || traidas.Count > 0 && delante != juego && !traidas.Contains(delante) && antes.Contains(delante)) { t.Stop(); return; }
        var w = Ventanas().FirstOrDefault(x => De(x) != yo && De(x) != De(juego) && !antes.Contains(x) && !traidas.Contains(x));
        if (w == IntPtr.Zero) return;
        traidas.Add(w);
        Traer(w);
      } catch (Exception ex) { t.Stop(); Registro.Anotar("Poner delante: " + ex.Message); }
    };
    t.Start();
  }
  static bool En(IntPtr w, Lugar p) { return System.Windows.Forms.Screen.FromHandle(w).DeviceName == p.Nombre; }
  public static bool PantallaCompleta(Lugar p = null) {
    var w = GetForegroundWindow();
    // Con varias pantallas, un juego sigue a pantalla completa aunque se pulse en la otra.
    if (System.Windows.Forms.Screen.AllScreens.Length > 1) {
      p = p ?? Lugar.Todas().First(x => x.Principal);
      if (!En(w, p) || Clase(w) == "Progman" || Clase(w) == "WorkerW") w = Ventanas().FirstOrDefault(x => !IsIconic(x) && En(x, p));
    }
    var z = p != null ? p.Todo : new System.Drawing.Rectangle(0, 0, GetSystemMetrics(0), GetSystemMetrics(1));
    uint id;
    GetWindowThreadProcessId(w, out id);
    var clase = Clase(w);
    Caja c;
    if (w == IntPtr.Zero || id == Process.GetCurrentProcess().Id || clase == "Progman" || clase == "WorkerW" || !GetWindowRect(w, out c)) return false;
    // Una ventana maximizada sobresale unos píxeles pero no llega a tapar toda la altura.
    if (c.Izq > z.Left || c.Arr > z.Top || c.Der < z.Right || c.Aba < z.Bottom) return false;
    // Alt+Tab, la vista de tareas o Inicio también ocupan toda la pantalla, y algunas ventanas grandes están ocultas.
    int oculta;
    if (!IsWindowVisible(w) || (DwmGetWindowAttribute(w, 14, out oculta, 4) == 0 && oculta != 0)) return false;
    return !DeWindows.Contains(ProcesoDelante() ?? "", StringComparer.OrdinalIgnoreCase);
  }
  static readonly string[] DeWindows = { "explorer", "StartMenuExperienceHost", "SearchHost", "ShellExperienceHost", "ShellHost", "LockApp", "TextInputHost" };
}

// Una por pantalla. Los iconos de otros programas van solo en la principal, como en Windows.
class VentanaBarra : Window {
  readonly StackPanel abiertas = new StackPanel { Orientation = Orientation.Horizontal };
  readonly StackPanel ancladas = new StackPanel { Orientation = Orientation.Horizontal };
  readonly TextBlock reloj = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Right, FontSize = 12 };
  readonly Dictionary<IntPtr, Button> botones = new Dictionary<IntPtr, Button>();
  readonly Dictionary<string, StackPanel> huecos = new Dictionary<string, StackPanel>(StringComparer.OrdinalIgnoreCase);   // sitio de cada anclada
  readonly Button red, sonido, bateria;
  string anclados;
  readonly StackPanel centro;
  readonly Grid rejilla;
  readonly StackPanel avisos = new StackPanel { Orientation = Orientation.Horizontal };
  readonly WrapPanel guardados = new WrapPanel { MaxWidth = 4 * 36 };
  readonly Dictionary<IconoAjeno, Button> ajenos = new Dictionary<IconoAjeno, Button>();
  readonly Button mas;
  readonly StackPanel derecha;
  public Lugar Sitio;   // null = la principal
  bool reservado;
  static bool conectado; static DateTime redMirada;
  bool listas;   // la lista de aplicaciones se lee después de pintar la barra, para que salga antes

  readonly Ventana v;
  readonly Button lupa;
  public VentanaBarra(Ventana ventana, Lugar sitio = null) {
    v = ventana;
    Sitio = sitio;
    bool principal = sitio == null || sitio.Principal;
    Title = principal ? "Barra de Horizon PC" : "Barra de Horizon PC en otra pantalla";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    Colocar();
    FontFamily = new FontFamily(Estilo.Letra); UseLayoutRounding = true;
    SetResourceReference(BackgroundProperty, "Panel");
    SetResourceReference(ForegroundProperty, "Tinta");
    BarraWindows.SinFoco(this);

    var menu = new ContextMenu();
    Action<string, Action> entrada = (texto, accion) => {
      var m = new MenuItem { Header = texto };
      m.Click += (s, e) => accion();
      menu.Items.Add(m);
    };
    entrada("Configuración", v.AbrirConfiguracion);
    entrada("Pedir ayuda", () => v.AbrirAsistente());
    entrada("Qué está gastando el equipo", () => { v.AbrirConfiguracion(); v.Ir(1); });
    entrada("Administrador de tareas", () => Lanzador.Uri(Entorno.Sistema("taskmgr.exe")));
    entrada("Personalizar la barra", () => { v.Mostrar(); v.Ir(Ventana.PaginaDeIslas); });
    entrada("Usar la barra de Windows", () => { v.Pref.PonerBarra(false); v.Pref.Guardar(); v.Escritorio(); });
    entrada("Cerrar Horizon PC por ahora", Application.Current.Shutdown);
    ContextMenu = menu;

    centro = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
    // Lo que se abra desde aquí sale en esta pantalla.
    Func<Action, Action> aqui = a => () => { Lugar.Actual = Sitio; try { a(); } finally { Lugar.Actual = null; } };
    var inicio = Boton(Estilo.Logo(24), "Inicio", aqui(v.AlternarLanzador));
    centro.Children.Add(inicio);
    lupa = Boton(Estilo.Glifo("\uE721", 18), "Buscar", aqui(v.AlternarLanzador));
    centro.Children.Add(lupa);
    centro.Children.Add(ancladas);
    centro.Children.Add(abiertas);

    derecha = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 6, 0) };
    red = Boton(Estilo.Glifo("\uE839"), "Red", aqui(() => VentanaPanel.Alternar(v, "red")));
    sonido = Boton(Estilo.Glifo("\uE767"), "Sonido", aqui(() => VentanaPanel.Alternar(v, "sonido")));
    var hora = Boton(reloj, "Calendario y alarmas", aqui(() => VentanaPanel.Alternar(v, "calendario")));
    hora.Width = double.NaN;
    bateria = Boton(new TextBlock { FontSize = 12 }, "Batería y energía", aqui(() => VentanaPanel.Alternar(v, "energia")));
    bateria.Width = double.NaN;
    if (principal) {
      var caja = new Border { Child = guardados, Padding = new Thickness(6), CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
      caja.SetResourceReference(Border.BackgroundProperty, "Panel");
      caja.SetResourceReference(Border.BorderBrushProperty, "Borde");
      var hueco = new Popup { Child = caja, StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top, VerticalOffset = -6, PopupAnimation = PopupAnimation.Fade };
      mas = Boton(Estilo.Glifo("\uE70E", 12), "Más iconos", () => hueco.IsOpen = true);
      mas.PreviewMouseLeftButtonDown += (s, e) => BarraWindows.Tomar(this);
      mas.Width = 30;
      mas.Visibility = Visibility.Collapsed;
      hueco.PlacementTarget = mas;
      guardados.AddHandler(Button.ClickEvent, new RoutedEventHandler((s, e) => hueco.IsOpen = false));
      derecha.Children.Add(hueco);
      derecha.Children.Add(mas);
      derecha.Children.Add(avisos);
    }
    derecha.Children.Add(red);
    derecha.Children.Add(sonido);
    derecha.Children.Add(bateria);
    derecha.Children.Add(hora);

    rejilla = new Grid();
    rejilla.ColumnDefinitions.Add(new ColumnDefinition());
    rejilla.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
    rejilla.ColumnDefinitions.Add(new ColumnDefinition());
    Grid.SetColumn(centro, 1);
    Grid.SetColumn(derecha, 2);
    rejilla.Children.Add(centro);
    rejilla.Children.Add(derecha);
    var linea = new Border { Child = rejilla, BorderThickness = new Thickness(0, 1, 0, 0) };
    linea.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = linea;
    if (!principal) {
      Loaded += (s, e) => Reservar();
      Closing += (s, e) => { if (reservado) Bandeja.Devolver(new WindowInteropHelper(this).Handle); };
    }
    // Leerla tarda medio segundo: en otro hilo, y mientras la barra ya se ve y responde.
    var hilo = new System.Threading.Thread(() => {
      try { Lanzador.Apps(); } catch (Exception ex) { Registro.Anotar(ex.ToString()); }
      Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => {
        listas = true;
        Ui.Intentar(v.Repintar);
        if (principal) Registro.Anotar("Barra completa en " + (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds.ToString("0") + " ms");
      }));
    }) { IsBackground = true };
    hilo.SetApartmentState(System.Threading.ApartmentState.STA);
    hilo.Start();
  }

  public void Colocar() {
    var zona = Lugar.Zona(Sitio);
    Width = zona.Width;
    Height = Math.Max(48, zona.Height - Lugar.Area(Sitio).Height);
    Left = zona.Left; Top = zona.Bottom - Height;
    if (IsLoaded) Reservar();
  }
  // Windows solo guarda el sitio de su barra en las otras pantallas si allí también la tiene puesta.
  void Reservar() {
    if (Sitio == null || Sitio.Principal || reservado || Sitio.Libre.Height < Sitio.Todo.Height) return;
    int alto = (int)Math.Round(Height * Lugar.Escala);
    Bandeja.Reservar(new WindowInteropHelper(this).Handle, new System.Drawing.Rectangle(Sitio.Todo.Left, Sitio.Todo.Bottom - alto, Sitio.Todo.Width, alto));
    reservado = true;
  }

  // Con sitio de sobra, cuatro a la vista; el resto, tras la flecha.
  public static readonly string[] Iconos = { "Según el sitio", "Siempre a la vista", "Tras la flecha" }, Relojes = { "Hora y fecha", "Solo la hora", "Con segundos" };
  public static string Hora(string reloj, DateTime h) {
    return reloj == Relojes[1] ? h.ToString("HH:mm") : h.ToString(reloj == Relojes[2] ? "HH:mm:ss" : "HH:mm") + "\n" + h.ToString("dd/MM/yyyy");
  }
  public static int ALaVista(double ancho) { return ancho >= 1400 ? 4 : 0; }
  void PonerAjenos() {
    var hay = Bandeja.Visibles();
    foreach (var i in ajenos.Keys.Except(hay).ToList()) { ((Panel)ajenos[i].Parent).Children.Remove(ajenos[i]); ajenos.Remove(i); }
    int caben = v.Pref.BarraIconos == Iconos[1] ? hay.Count : v.Pref.BarraIconos == Iconos[2] ? 0 : ALaVista(Width);
    for (int n = 0; n < hay.Count; n++) {
      var i = hay[n];
      Button b;
      if (!ajenos.TryGetValue(i, out b)) {
        bool doble = false;
        b = Boton(new Image { Width = 16, Height = 16 }, "", () => { Bandeja.Pulsar(i, false, doble); doble = false; });
        b.Width = 30;
        b.PreviewMouseLeftButtonDown += (s, e) => doble = e.ClickCount == 2;
        b.MouseRightButtonUp += (s, e) => { e.Handled = true; Bandeja.Pulsar(i, true, false); };   // su menú, no el de la barra
        ajenos[i] = b;
      }
      var imagen = (Image)b.Content;
      if (imagen.Source != i.Imagen) imagen.Source = i.Imagen;
      var texto = i.Texto.Length > 0 ? i.Texto : "Icono de un programa";
      if (!texto.Equals(b.ToolTip)) { b.ToolTip = texto; AutomationProperties.SetName(b, texto); }
      Panel destino = n < caben ? (Panel)avisos : guardados;
      if (b.Parent == destino) continue;
      if (b.Parent != null) ((Panel)b.Parent).Children.Remove(b);
      destino.Children.Add(b);
    }
    mas.Visibility = guardados.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
  }
  static Button Boton(object contenido, string nombre, Action accion) {
    var b = new Button { Content = contenido, Width = 44, Height = 40, Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(1, 0, 1, 0),
      VerticalAlignment = VerticalAlignment.Center, HorizontalContentAlignment = HorizontalAlignment.Center, Style = Estilo.De("Plano"), ToolTip = nombre };
    AutomationProperties.SetName(b, nombre);
    b.Click += (s, e) => {
      try { accion(); } catch (Exception ex) { Ui.Fallo(ex); }
    };
    return b;
  }

  // Izquierda o centro: el mismo ajuste que Windows, así vale se cambie donde se cambie.
  public static bool AIzquierda { get { return 0.Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", Entorno.Compilacion >= 22000 ? 1 : 0)); } }   // Windows 10 siempre la tiene a la izquierda
  void Alinear() {
    var ancho = AIzquierda ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
    if (rejilla.ColumnDefinitions[0].Width != ancho) rejilla.ColumnDefinitions[0].Width = ancho;
  }

  void PonerAncladas() {
    var ids = Lanzador.EnBarra();
    var clave = String.Join("|", ids);
    if (clave == anclados) return;
    anclados = clave;
    ancladas.Children.Clear();
    abiertas.Children.Clear();   // las ventanas se vuelven a colocar, cada una con su anclada
    botones.Clear();
    huecos.Clear();
    foreach (var id in ids) {
      var app = Lanzador.De(id);
      if (app == null || huecos.ContainsKey(id)) continue;
      var imagen = Lanzador.Imagen(id);
      var destino = id;
      var b = Boton(imagen == null ? (object)app.Nombre.Substring(0, 1) : new Image { Source = imagen, Width = 24, Height = 24 },
        app.Nombre, () => Lanzador.Abrir(destino));
      var propio = new ContextMenu();
      var quitar = new MenuItem { Header = "Quitar de la barra" };
      quitar.Click += (s, e) => { Ui.Intentar(() => { Lanzador.AnclarBarra(destino); v.Repintar(); }); };
      Orden.Entradas(propio, "a la izquierda", "a la derecha", d => { Lanzador.MoverBarra(destino, d); v.Repintar(); });
      propio.Items.Add(quitar);
      b.ContextMenu = propio;
      var hueco = new StackPanel { Orientation = Orientation.Horizontal };
      hueco.Children.Add(b);
      huecos[destino] = hueco;
      ancladas.Children.Add(hueco);
    }
  }

  // Con muchas ventanas los botones se estrechan y, si ni así, se guardan las últimas ancladas: la hora no se sale.
  public static double AnchoBoton(double sitio, int botones) { return Math.Max(28, Math.Min(44, Math.Floor(sitio / Math.Max(1, botones)) - 2)); }
  // La anclada con ventanas abiertas cede su sitio a la ventana, como en Windows.
  void Ajustar() {
    double sitio = Width - 2 * Math.Max(230, derecha.ActualWidth + 12);
    var sueltas = huecos.Values.Where(h => h.Children.Count == 1).Select(h => (Button)h.Children[0]).ToList();
    foreach (var h in huecos.Values) h.Children[0].Visibility = h.Children.Count == 1 ? Visibility.Visible : Visibility.Collapsed;
    int caben = Math.Max(0, Math.Min(sueltas.Count, (int)(sitio / 30) - 2 - botones.Count));
    for (int i = caben; i < sueltas.Count; i++) sueltas[i].Visibility = Visibility.Collapsed;
    var ancho = AnchoBoton(sitio, 2 + caben + botones.Count);
    foreach (var b in botones.Values.Concat(sueltas)) {
      b.Width = ancho;
      b.Padding = new Thickness(Math.Max(0, (ancho - 32) / 2), 0, Math.Max(0, (ancho - 32) / 2), 0);
    }
  }

  public static string Pendientes(string titulo) {
    var m = System.Text.RegularExpressions.Regex.Match(titulo ?? "", @"^\((\d{1,3})\+?\) |[\w ]\((\d{1,3})\+?\)(?: - [\w.+-]+@[\w.-]+| - Gmail| - Outlook)");
    if (!m.Success) return null;
    int n = int.Parse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value);
    return n == 0 ? null : n > 99 ? "99" : n.ToString();
  }
  public List<string> Pulsables() { return ajenos.Values.Select(b => (string)b.ToolTip).ToList(); }
  public void Actualizar(bool pantallaCompleta) {
    Visibility = pantallaCompleta ? Visibility.Hidden : Visibility.Visible;
    if (pantallaCompleta) return;
    Alinear();
    if (listas) PonerAncladas();
    if (mas != null) PonerAjenos();
    if ((DateTime.Now - redMirada).TotalSeconds >= 5) { redMirada = DateTime.Now; conectado = NetworkInterface.GetIsNetworkAvailable(); }   // cuesta más que todo lo demás junto
    ((TextBlock)red.Content).Opacity = conectado ? 1 : 0.35;
    red.ToolTip = conectado ? "Red: conectada" : "Red: sin conexión";
    // Sin batería (sobremesa, máquina virtual) el hueco no existe.
    var energia = System.Windows.Forms.SystemInformation.PowerStatus;
    var carga = energia.BatteryLifePercent;
    bool hay = (energia.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && carga >= 0 && carga <= 1;
    bateria.Visibility = hay ? Visibility.Visible : Visibility.Collapsed;
    if (hay) {
      var texto = Math.Round(carga * 100) + " %";
      ((TextBlock)bateria.Content).Text = texto;
      bateria.ToolTip = "Batería: " + texto + (energia.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? ", enchufado" : "");
    }
    lupa.Visibility = v.Pref.BarraBuscar ? Visibility.Visible : Visibility.Collapsed;
    var ahora = Hora(v.Pref.BarraReloj, DateTime.Now);
    if (reloj.Text != ahora) reloj.Text = ahora;

    if (!listas) return;   // sin la lista no se sabe de qué aplicación es cada ventana
    var ventanas = BarraWindows.Ventanas();
    foreach (var w in botones.Keys.Except(ventanas).ToList()) { ((Panel)botones[w].Parent).Children.Remove(botones[w]); botones.Remove(w); }
    var delante = BarraWindows.GetForegroundWindow();
    foreach (var w in ventanas) {
      Button b;
      if (!botones.TryGetValue(w, out b)) {
        var h = w;
        var dentro = new Grid { Width = 32, Height = 40 };
        bool permiso = BarraWindows.EsPermiso(h);
        var app = permiso ? null : Lanzador.DeVentana(h);
        var conocida = app != null;
        // El icono de Inicio es mejor que el de la ventana (las de la Store solo traen uno genérico).
        dentro.Children.Add(new Image { Source = (conocida ? Lanzador.Imagen(app) : null) ?? BarraWindows.Icono(h), Width = 24, Height = 24 });
        // Si lo provoca algo abierto desde aquí, sale solo; si no, espera en naranja a que se pulse, como en Windows.
        if (permiso) {
          dentro.Background = new SolidColorBrush(Color.FromRgb(0xF7, 0x9A, 0x2E));
          if ((DateTime.Now - BarraWindows.Pulsado).TotalSeconds < 15) BarraWindows.Traer(h);
        }
        var marca = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 1) };
        dentro.Children.Add(marca);
        var numero = new Border { MinWidth = 15, Height = 15, CornerRadius = new CornerRadius(7.5), Padding = new Thickness(3, 0, 3, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 4, 0, 0),
          Child = new TextBlock { FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
        numero.Background = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
        dentro.Children.Add(numero);
        b = Boton(dentro, BarraWindows.Titulo(h), () => {
          if (BarraWindows.GetForegroundWindow() == h && !BarraWindows.IsIconic(h)) BarraWindows.Minimizar(h, true);
          else {
            BarraWindows.Traer(h);
          }
        });
        var propio = new ContextMenu();
        var cerrar = new MenuItem { Header = "Cerrar ventana" };
        cerrar.Click += (s, e) => BarraWindows.Cerrar(h);
        propio.Items.Add(cerrar);
        if (conocida) {
          var otra = new MenuItem { Header = "Abrir otra ventana" };
          otra.Click += (s, e) => Ui.Intentar(() => Lanzador.Abrir_(app));
          propio.Items.Insert(0, otra);
          var anclar = new MenuItem();
          anclar.Click += (s, e) => { Ui.Intentar(() => { Lanzador.AnclarBarra(app); v.Repintar(); }); };
          propio.Opened += (s, e) => anclar.Header = Lanzador.EnBarra().Contains(app) ? "Quitar de la barra" : "Anclar a la barra";
          propio.Items.Add(anclar);
        }
        b.ContextMenu = propio;
        Miniatura.Para(b, h);
        ToolTipService.SetIsEnabled(b, false);   // el título ya sale en la vista previa
        b.MouseDown += (s, e) => { if (e.ChangedButton == System.Windows.Input.MouseButton.Middle) BarraWindows.Cerrar(h); };
        botones[w] = b;
        StackPanel suyo;
        if (app != null && huecos.TryGetValue(app, out suyo)) suyo.Children.Add(b); else abiertas.Children.Add(b);
        Estilo.Aparecer(b, 0, 10);
      }
      // «(3) WhatsApp»: los avisos sin leer que el propio programa pone en su título.
      var globo = (Border)((Grid)b.Content).Children[2];
      var sin = Pendientes(BarraWindows.Titulo(w));
      globo.Visibility = sin == null ? Visibility.Collapsed : Visibility.Visible;
      ((TextBlock)globo.Child).Text = sin ?? "";
      // La rayita dice qué está abierto; larga y de color, lo que tienes delante.
      var raya = (Border)((Grid)b.Content).Children[1];
      Estilo.Ancho(raya, w == delante ? 18 : 7);
      raya.SetResourceReference(Border.BackgroundProperty, w == delante ? "Acento" : "Suave");
      var titulo = BarraWindows.Titulo(w);
      if (!titulo.Equals(b.ToolTip)) { b.ToolTip = titulo; AutomationProperties.SetName(b, titulo); }
    }
    Ajustar();
  }
}

