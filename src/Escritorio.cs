// Lanzador (apps reales, anclados, apagado) y controles rápidos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

sealed class App_ {
  public string Nombre, Id;
  public string Programa, Argumentos;   // a qué .exe lleva; vacío en las de la Store
}

// Cambiar de sitio algo en una lista elegida por la persona.
static class Orden {
  public static bool Correr(List<string> l, string id, int paso) {
    int i = l.IndexOf(id), j = i + paso;
    if (i < 0 || j < 0 || j >= l.Count) return false;
    l.RemoveAt(i); l.Insert(j, id);
    return true;
  }
  public static void Entradas(System.Windows.Controls.ContextMenu m, string antes, string despues, Action<int> mover) {
    foreach (var d in new[] { -1, 1 }) {
      int paso = d;
      var x = new System.Windows.Controls.MenuItem { Header = "Mover " + (d < 0 ? antes : despues) };
      x.Click += (s, e) => Ui.Intentar(() => mover(paso));
      m.Items.Add(x);
    }
  }
}

static class Lanzador {
  static List<App_> cache;
  static DateTime leida;
  // Lo recién instalado tiene que salir: se vuelve a leer en otro hilo, y mientras vale la lista de antes.
  static bool renovando;
  public static void Renovar() {
    if (renovando || cache != null && (DateTime.Now - leida).TotalSeconds < 60) return;
    renovando = true;
    var hilo = new System.Threading.Thread(() => {
      try { cache = LeerApps(); deSerie = null; } catch (Exception ex) { Registro.Anotar(ex.ToString()); } finally { renovando = false; }
    }) { IsBackground = true };
    hilo.SetApartmentState(System.Threading.ApartmentState.STA);
    hilo.Start();
  }
  // La carpeta AppsFolder es la misma lista que ve el menú Inicio. Llamar desde un hilo STA.
  static readonly object leyendo = new object();
  public static List<App_> Apps() {
    var hay = cache;
    if (hay != null) return hay;
    lock (leyendo) return cache ?? (cache = LeerApps());   // si otro hilo ya la está leyendo, se espera la suya
  }
  static List<App_> LeerApps() {
    var l = new List<App_>();
    dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
    foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items())
      l.Add(new App_ { Nombre = i.Name, Id = i.Path, Programa = i.ExtendedProperty("System.Link.TargetParsingPath") as string ?? "", Argumentos = i.ExtendedProperty("System.Link.Arguments") as string ?? "" });
    leida = DateTime.Now;
    return l.OrderBy(a => a.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
  }
  // La aplicación de un identificador. También vale la ruta de un programa que no está en Inicio (portátiles, juegos).
  public static App_ De(string id) {
    if (String.IsNullOrEmpty(id)) return null;
    var app = Apps().FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    if (app != null || !EsRuta(id)) return app;
    var nombre = FileVersionInfo.GetVersionInfo(id).FileDescription;
    return new App_ { Id = id, Programa = id, Nombre = String.IsNullOrWhiteSpace(nombre) ? Path.GetFileNameWithoutExtension(id) : nombre.Trim() };
  }
  static bool EsRuta(string id) { return id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Entorno.EsLocal(id) && File.Exists(id); }
  static readonly string[] Anfitriones = { "applicationframehost.exe", "explorer.exe", "rundll32.exe", "dllhost.exe", "msiexec.exe", "mmc.exe" };
  // Muchos programas no dicen qué aplicación son: se sabe por su .exe. Si varias entradas de Inicio llevan al mismo, manda la que lo abre sin más.
  public static string PorPrograma(List<App_> apps, string exe) {
    if (String.IsNullOrEmpty(exe) || Anfitriones.Contains(Path.GetFileName(exe).ToLowerInvariant())) return null;
    var suyas = apps.Where(a => exe.Equals(a.Programa, StringComparison.OrdinalIgnoreCase)).ToList();
    var app = suyas.FirstOrDefault(a => String.IsNullOrEmpty(a.Argumentos)) ?? (suyas.Count == 1 ? suyas[0] : null);
    if (suyas.Count == 0) {   // Discord o Steam se abren con un programa y enseñan la ventana con otro de su misma carpeta
      var vecinas = apps.Where(a => MismaCarpeta(a.Programa, exe)).ToList();
      app = vecinas.Count == 1 ? vecinas[0] : vecinas.FirstOrDefault(a => a.Nombre.Equals(Path.GetFileNameWithoutExtension(exe), StringComparison.OrdinalIgnoreCase));
    }
    return app == null ? exe : app.Id;
  }
  public static string DeVentana(IntPtr w) { return Resolver(BarraWindows.Aplicacion(w), BarraWindows.Programa(w)); }
  static string Resolver(string id, string exe) {
    var app = String.IsNullOrEmpty(id) ? null : Apps().FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    return app != null ? app.Id : PorPrograma(Apps(), exe);
  }
  // Sin mirar mayúsculas ni tildes: «camara» encuentra «Cámara».
  public static bool Coincide(string nombre, string texto) {
    return System.Globalization.CultureInfo.CurrentCulture.CompareInfo.IndexOf(nombre, texto,
      System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
  }
  public static App_ Buscar(string texto) {
    var hay = Apps().Where(a => Coincide(a.Nombre, texto)).ToList();
    return hay.FirstOrDefault(a => a.Nombre.Length == texto.Length) ?? hay.FirstOrDefault();
  }
  // La ventana que ya tiene abierta esa aplicación.
  public static IntPtr Abierta(string id, IEnumerable<IntPtr> ventanas) { return ventanas.FirstOrDefault(x => id.Equals(DeVentana(x), StringComparison.OrdinalIgnoreCase)); }
  public static bool MismaCarpeta(string programa, string deLaVentana) {
    if (String.IsNullOrEmpty(programa) || String.IsNullOrEmpty(deLaVentana)) return false;
    var carpeta = programa.Substring(0, programa.LastIndexOf('\\') + 1);   // sin Path: en Inicio hay accesos a webs y Path falla con ellos
    return carpeta.Count(c => c == '\\') > 2 && !carpeta.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase)
      && deLaVentana.StartsWith(carpeta, StringComparison.OrdinalIgnoreCase) && deLaVentana.IndexOf("\\steamapps\\", StringComparison.OrdinalIgnoreCase) < 0;
  }
  public static void Abrir(string id) { BarraWindows.AbrirDelante(id, () => Abrir_(id)); }
  public static void Abrir_(string id) {
    BarraWindows.Pulsado = DateTime.Now;
    if (EsRuta(id) && !Apps().Any(a => a.Id == id)) { Process.Start(new ProcessStartInfo(id) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(id) }); return; }
    Process.Start(new ProcessStartInfo(Entorno.Sistema("explorer.exe"), "\"shell:AppsFolder\\" + id + "\"") { UseShellExecute = false }).Dispose();
  }
  // El mismo icono que enseña Inicio para esa aplicación.
  [StructLayout(LayoutKind.Sequential)] struct Medida { public int Ancho, Alto; }
  [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IImagenes { [PreserveSig] int GetImage(Medida medida, int opciones, out IntPtr mapa); }
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
  static extern void SHCreateItemFromParsingName(string ruta, IntPtr contexto, ref Guid interfaz, [MarshalAs(UnmanagedType.Interface)] out IImagenes item);
  [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  public static System.Windows.Media.Imaging.BitmapSource Imagen(string id) { return ImagenDe(EsRuta(id) ? id : "shell:AppsFolder\\" + id, 48); }
  // El de un archivo o carpeta cualquiera.
  public static System.Windows.Media.Imaging.BitmapSource ImagenDe(string id, int lado = 96) {
    try {
      var interfaz = typeof(IImagenes).GUID;
      IImagenes item;
      SHCreateItemFromParsingName(id, IntPtr.Zero, ref interfaz, out item);
      IntPtr mapa;
      if (item.GetImage(new Medida { Ancho = lado, Alto = lado }, 0x4, out mapa) != 0) return null;
      try { return System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(mapa, IntPtr.Zero,
        System.Windows.Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); }
      finally { DeleteObject(mapa); }
    } catch (Exception ex) { Registro.Anotar("Icono de " + id + ": " + ex.Message); return null; }
  }
  public static void Uri(string s) { Process.Start(new ProcessStartInfo(s) { UseShellExecute = true }); }

  static string Fichero { get { return Entorno.Ruta("anclados.json"); } }
  // Recién instalado ya hay algo anclado: lo que casi todo el mundo usa.
  static readonly string[] DeSerie = { "Microsoft Edge", "Explorador de archivos", "Fotos", "Calculadora", "Bloc de notas", "Microsoft Store" };
  static List<string> deSerie;
  public static List<string> Anclados() {
    if (File.Exists(Fichero)) return Guardado.Leer<List<string>>(Fichero);
    if (deSerie == null) deSerie = DeSerie.Select(n => Apps().FirstOrDefault(a => a.Nombre == n)).Where(a => a != null).Select(a => a.Id).ToList();
    return new List<string>(deSerie);
  }
  public static void Anclar(string id) {
    var l = Anclados();
    if (!l.Remove(id)) l.Add(id);
    Guardado.Escribir(Fichero, l);
  }

  // La barra lleva su propia lista. Hasta que se cambie algo, es la que había en la barra de Windows, en su orden.
  static string FicheroBarra { get { return Entorno.Ruta("barra.json"); } }
  static List<string> deWindows;
  public static List<string> EnBarra() {
    if (File.Exists(FicheroBarra)) return Guardado.Leer<List<string>>(FicheroBarra).Select(i => i.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? PorPrograma(Apps(), i) ?? i : i).Distinct().ToList();   // lo anclado desde una ventana de Discord era su .exe, que cambia con cada versión
    if (deWindows == null) {
      try { deWindows = BarraWindows.Anclado().Select(p => Resolver(p.Key, p.Value)).Where(i => De(i) != null).Distinct().ToList(); }
      catch (Exception ex) { Registro.Anotar("Anclado en Windows: " + ex.Message); deWindows = new List<string>(); }
      if (deWindows.Count == 0) deWindows = Anclados();
    }
    return new List<string>(deWindows);
  }
  public static void AnclarBarra(string id) {
    var l = EnBarra();
    if (!l.Remove(id)) l.Add(id);
    Guardado.Escribir(FicheroBarra, l);
  }
  public static void MoverBarra(string id, int paso) {
    var l = EnBarra();
    if (Orden.Correr(l, id, paso)) Guardado.Escribir(FicheroBarra, l);
  }
  public static void BarraComoWindows() { deWindows = null; File.Delete(FicheroBarra); File.Delete(FicheroBarra + ".bak"); }

  public static void Mover(string id, int paso) {
    var l = Anclados();
    if (Orden.Correr(l, id, paso)) Guardado.Escribir(Fichero, l);
  }

  public static readonly string[] Apagado = { "Bloquear", "Suspender", "Cerrar sesión", "Reiniciar", "Apagar" };
  [DllImport("user32.dll")] static extern bool LockWorkStation();
  [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernar, bool forzar, bool sinEventos);
  // Solo desde un botón confirmado por la persona.
  public static void Energia(int n) {
    if (n == 0) LockWorkStation();
    else if (n == 1) SetSuspendState(false, false, false);
    else Process.Start(Entorno.Sistema("shutdown.exe"), new[] { "/l", "/r /t 0", "/s /t 0" }[n - 2]);
  }
}

// Core Audio: volumen del dispositivo de salida (interfaz heredada de Horizonte 64).
static partial class Audio {
  [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Lista {
    void Enumerar(int tipo, int estado, out IntPtr items);
    void Predeterminado(int tipo, int rol, out Dispositivo salida);
  }
  [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Coleccion { void Cuantos(out uint n); void Uno(uint i, out Dispositivo d); }
  [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Propiedades { void Cuantas(out uint n); void Cual(uint i, out Clave c); void Leer(ref Clave c, out Valor v); }
  [StructLayout(LayoutKind.Sequential)] struct Clave { public Guid Formato; public int Numero; }
  [StructLayout(LayoutKind.Sequential)] struct Valor { public ushort Tipo, A, B, C; public IntPtr Dato, Mas; }
  // Interfaz no documentada de Windows, la misma que usan los selectores de salida de siempre.
  [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Politica {
    void M1(); void M2(); void M3(); void M4(); void M5(); void M6(); void M7(); void M8(); void M9(); void M10();
    void Predeterminar([MarshalAs(UnmanagedType.LPWStr)] string id, int rol);
  }
  [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Dispositivo {
    void Activar(ref Guid interfaz, int contexto, IntPtr parametros, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    void Abrir(int modo, out Propiedades p);
    void Id([MarshalAs(UnmanagedType.LPWStr)] out string id);
  }
  [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Volumen {
    void Registrar(IntPtr c); void Retirar(IntPtr c); void Canales(out uint n);
    void Decibelios(float db, IntPtr ev); void Ajustar(float v, IntPtr ev);
    void ObtenerDb(out float db); void Leer(out float v);
    void CanalDb(uint c, float db, IntPtr ev); void CanalAjustar(uint c, float v, IntPtr ev); void CanalLeerDb(uint c, out float db); void CanalLeer(uint c, out float v);
    void Silenciar([MarshalAs(UnmanagedType.Bool)] bool si, IntPtr ev); void Silencio([MarshalAs(UnmanagedType.Bool)] out bool si);
  }
  // Devuelve el volumen 0-100, o null si no hay dispositivo de salida.
  static Lista Enumerador() { return (Lista)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); }
  static Volumen Principal() {
    Dispositivo salida;
    Enumerador().Predeterminado(0, 1, out salida);
    Guid id = typeof(Volumen).GUID;
    object obj;
    salida.Activar(ref id, 23, IntPtr.Zero, out obj);
    return (Volumen)obj;
  }
  // null si no hay dispositivo de salida.
  public static bool? Silencio(bool? nuevo = null) {
    try {
      var v = Principal();
      if (nuevo.HasValue) v.Silenciar(nuevo.Value, IntPtr.Zero);
      bool si;
      v.Silencio(out si);
      return si;
    } catch (COMException) { return null; }
  }
  [DllImport("ole32.dll")] static extern int PropVariantClear(ref Valor v);
  // Salidas de sonido conectadas: identificador y nombre; la primera marca cuál suena.
  public static List<Tuple<string, string, bool>> Salidas() {
    var l = new List<Tuple<string, string, bool>>();
    try {
      var lista = Enumerador();
      string actual = null;
      try { Dispositivo d; lista.Predeterminado(0, 1, out d); d.Id(out actual); } catch (COMException) { }
      IntPtr p;
      lista.Enumerar(0, 1, out p);
      var todas = (Coleccion)Marshal.GetObjectForIUnknown(p);
      Marshal.Release(p);
      uint n;
      todas.Cuantos(out n);
      for (uint i = 0; i < n; i++) {
        Dispositivo d;
        todas.Uno(i, out d);
        string id;
        d.Id(out id);
        Propiedades prop;
        d.Abrir(0, out prop);
        var clave = new Clave { Formato = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Numero = 14 };
        Valor v;
        prop.Leer(ref clave, out v);
        l.Add(Tuple.Create(id, v.Tipo == 31 ? Marshal.PtrToStringUni(v.Dato) : "Altavoz " + (i + 1), id == actual));
        PropVariantClear(ref v);
      }
    } catch (COMException) { }
    return l;
  }
  public static void Usar(string id) {
    var p = (Politica)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")));
    for (int rol = 0; rol < 3; rol++) p.Predeterminar(id, rol);
  }
  public static int? Nivel(int? nuevo = null) {
    try {
      var v = Principal();
      if (nuevo.HasValue) v.Ajustar(Math.Max(0, Math.Min(100, nuevo.Value)) / 100f, IntPtr.Zero);
      float nivel;
      v.Leer(out nivel);
      return (int)Math.Round(nivel * 100);
    } catch (COMException) { return null; }
  }
}

static class Controles {
  public static int? Brillo() {
    try {
      using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
      using (var r = q.Get())
        foreach (ManagementObject o in r) return Convert.ToInt32(o["CurrentBrightness"]);
    } catch (ManagementException) { }
    return Monitores.Brillo();
  }
  public static void PonerBrillo(int v) {
    if (Monitores.Brillo() != null) { Monitores.Poner(v); return; }
    using (var q = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBrightnessMethods"))
    using (var r = q.Get())
      foreach (ManagementObject o in r) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)v });
  }
  // Solo lectura: cambiar la red podría cortar una conexión remota.
  public static string Wifi() {
    var w = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211).ToList();
    return w.Count == 0 ? "no disponible" : w.Any(n => n.OperationalStatus == OperationalStatus.Up) ? "conectado" : "sin conexión";
  }
  public static string Bluetooth() {
    using (var q = new ManagementObjectSearcher("SELECT Name FROM Win32_PnPEntity WHERE PNPClass='Bluetooth' AND Present=True"))
    using (var r = q.Get()) return r.Count > 0 ? "presente" : "no disponible";
  }
}

// El Explorador solo lee el registro al arrancar: el tamaño se le pide además a la vista abierta del escritorio.
static class IconosEscritorio {
  [ComImport, Guid("6d5140c1-7436-11ce-8034-00aa006009fa"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IServicios { [return: MarshalAs(UnmanagedType.IUnknown)] object QueryService(ref Guid servicio, ref Guid interfaz); }
  // Los métodos _n solo ocupan su sitio en la tabla COM.
  [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IExplorador { void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); [return: MarshalAs(UnmanagedType.IUnknown)] object QueryActiveShellView(); }
  [ComImport, Guid("1af3a467-214f-4298-908e-06b03e0b39f9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface IVista { void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19(); void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29(); void _30(); void _31(); void SetViewModeAndIconSize(int modo, int tamano); void GetViewModeAndIconSize(out int modo, out int tamano); }

  static IVista Vista() {
    dynamic ventanas = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39")));
    object lugar = 0, vacio = null;
    int hwnd = 0;
    var escritorio = (IServicios)ventanas.FindWindowSW(ref lugar, ref vacio, 8, ref hwnd, 1);
    var servicio = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837");
    var interfaz = typeof(IExplorador).GUID;
    return (IVista)((IExplorador)escritorio.QueryService(ref servicio, ref interfaz)).QueryActiveShellView();
  }
  public static int? Tamano() {
    int modo, tamano;
    try { Vista().GetViewModeAndIconSize(out modo, out tamano); return tamano; }
    catch (Exception ex) { Registro.Anotar("Iconos: " + ex.Message); return null; }
  }
  // Si el Explorador no responde, el valor ya está en el registro y se verá al iniciar sesión.
  public static void Poner(int tamano) {
    try { Vista().SetViewModeAndIconSize(1, tamano); }
    catch (Exception ex) { Registro.Anotar("Iconos: " + ex.Message); }
  }
}
