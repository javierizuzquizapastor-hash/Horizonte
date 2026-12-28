// Ajustes del equipo que no son un valor del registro: resolución, esperas, impresora y zona horaria.
using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

static class Pantalla {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct Modo {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Dispositivo;
    public ushort Version, VersionControlador, Tamano, Extra;
    public uint Campos;
    public int X, Y, Orientacion, Salida;
    public short Color, Duplex, ResolucionY, TrueType, Intercalado;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Formulario;
    public ushort Puntos;
    public uint Bits, Ancho, Alto, Banderas, Frecuencia, IcmMetodo, IcmIntento, Medio, Trama, Reservado1, Reservado2, PanAncho, PanAlto;
  }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string d, int n, ref Modo m);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettings(ref Modo m, int banderas);

  static Modo Leer(int n) {
    var m = new Modo { Tamano = (ushort)Marshal.SizeOf(typeof(Modo)) };
    if (!EnumDisplaySettings(null, n, ref m)) m.Ancho = 0;
    return m;
  }
  public static string Actual() { var m = Leer(-1); return m.Ancho + "x" + m.Alto; }
  // Windows dice 0 o 1 cuando la pantalla no tiene una frecuencia propia (máquinas virtuales).
  public static int Hercios() { return (int)Leer(-1).Frecuencia; }
  public static int HerciosMax() {
    var a = Leer(-1);
    int max = (int)a.Frecuencia;
    for (int i = 0; ; i++) { var m = Leer(i); if (m.Ancho == 0) return max; if (m.Ancho == a.Ancho && m.Alto == a.Alto && m.Bits == a.Bits) max = Math.Max(max, (int)m.Frecuencia); }
  }
  public static List<string> Disponibles() {
    var l = new List<Modo>();
    for (int i = 0; ; i++) { var m = Leer(i); if (m.Ancho == 0) break; if (m.Ancho >= 800) l.Add(m); }
    return l.OrderByDescending(m => m.Ancho).ThenByDescending(m => m.Alto).Select(m => m.Ancho + "x" + m.Alto).Distinct().ToList();
  }
  public static void Poner(string resolucion) {
    var p = resolucion.Split('x', '@');   // «1920x1080» o «1920x1080@144»
    var m = Leer(-1);
    m.Ancho = uint.Parse(p[0]); m.Alto = uint.Parse(p[1]);
    m.Campos = 0x80000 | 0x100000;   // solo ancho y alto
    if (p.Length > 2) { m.Frecuencia = uint.Parse(p[2]); m.Campos |= 0x400000; }
    if (ChangeDisplaySettings(ref m, 1) != 0) throw new InvalidOperationException("La pantalla no admite " + resolucion + " ahora.");
  }
}

// Minutos sin usar el equipo antes de apagar la pantalla o suspender, en el plan de energía activo.
static class Espera {
  [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr r, ref Guid plan, ref Guid grupo, ref Guid ajuste, out uint v);
  [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr r, ref Guid plan, ref Guid grupo, ref Guid ajuste, out uint v);
  [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr r, ref Guid plan, ref Guid grupo, ref Guid ajuste, uint v);
  [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr r, ref Guid plan, ref Guid grupo, ref Guid ajuste, uint v);

  public const string Pantalla = "7516b95f-f776-4464-8c53-06167f40cc99|3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e";
  public const string Suspension = "238c9fa8-0aad-41ed-83f4-97be242c8f20|29f6c1db-86da-48c5-9fdb-f2b67b1f44da";

  // El destino guarda el plan: deshacer toca el mismo aunque luego se cambie de perfil.
  public static Cambio[] Cambios(string ajuste, int segundos) {
    var destino = Energia.Actual() + "|" + ajuste;
    return new[] { "AC", "DC" }.Select(c => new Cambio { Tipo = "espera", Destino = destino, Nombre = c, Valor = segundos.ToString() }).ToArray();
  }
  public static string Leer(string destino, string corriente) {
    var g = destino.Split('|').Select(x => new Guid(x)).ToArray();
    uint v;
    uint err = corriente == "AC" ? PowerReadACValueIndex(IntPtr.Zero, ref g[0], ref g[1], ref g[2], out v)
      : PowerReadDCValueIndex(IntPtr.Zero, ref g[0], ref g[1], ref g[2], out v);
    if (err != 0) throw new System.ComponentModel.Win32Exception((int)err);
    return v.ToString();
  }
  public static void Poner(string destino, string corriente, string segundos) {
    var g = destino.Split('|').Select(x => new Guid(x)).ToArray();
    uint v = uint.Parse(segundos);
    uint err = corriente == "AC" ? PowerWriteACValueIndex(IntPtr.Zero, ref g[0], ref g[1], ref g[2], v)
      : PowerWriteDCValueIndex(IntPtr.Zero, ref g[0], ref g[1], ref g[2], v);
    if (err != 0) throw new System.ComponentModel.Win32Exception((int)err);
    if (g[0] == Energia.Actual()) Energia.Activar(g[0]);   // para que valga ya
  }
}

static class Impresora {
  [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetDefaultPrinter(string nombre);
  public static List<string> Todas() { return PrinterSettings.InstalledPrinters.Cast<string>().ToList(); }
  [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDefaultPrinter(System.Text.StringBuilder nombre, ref int largo);
  public static string Actual() {
    var s = new System.Text.StringBuilder(512);
    int largo = s.Capacity;
    return GetDefaultPrinter(s, ref largo) ? s.ToString() : null;
  }
  public static void Poner(string nombre) { if (!SetDefaultPrinter(nombre)) throw new System.ComponentModel.Win32Exception(); }
  // Windows cambia la predeterminada solo (la última usada) salvo que se le diga que no.
  public static Cambio[] Cambios(string nombre) {
    return new[] { Cambio.Dword(@"HKCU\Software\Microsoft\Windows NT\CurrentVersion\Windows", "LegacyDefaultPrinterMode", 1),
      new Cambio { Tipo = "impresora", Valor = nombre } };
  }
}

static class Zona {
  public static string Actual() { TimeZoneInfo.ClearCachedData(); return TimeZoneInfo.Local.Id; }
  public static void Poner(string id) { Proc.Salida("tzutil.exe", "/s \"" + TimeZoneInfo.FindSystemTimeZoneById(id).Id + "\""); }
}

// Si la pantalla se queda en negro, no hay que hacer nada: vuelve sola.
class VentanaConfirmarPantalla : Dialogo {
  public VentanaConfirmarPantalla() : base("Horizon PC", 420, 190) {
    int quedan = 15;
    var aviso = new TextBlock { TextWrapping = TextWrapping.Wrap };
    Action pintar = () => aviso.Text = "¿Se ve bien la pantalla? Si no contestas, se vuelve a la de antes en " + quedan + " s.";
    pintar();
    Cuerpo.Children.Add(aviso);
    var f = new WrapPanel();
    Cuerpo.Children.Add(f);
    Boton(f, "Dejarla así", () => DialogResult = true);
    Boton(f, "Volver", () => DialogResult = false).IsCancel = true;
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    reloj.Tick += (s, e) => { if (--quedan <= 0) Close(); else pintar(); };
    Loaded += (s, e) => reloj.Start();
    Closed += (s, e) => reloj.Stop();
  }
}

partial class Ventana {
  void Minutos(string titulo, string ajuste) {
    Texto(titulo);
    var valores = new[] { 0, 5, 15, 30, 60 };
    var actual = Array.IndexOf(valores, int.Parse(Espera.Leer(Energia.Actual() + "|" + ajuste, "AC")) / 60);
    Elegir(titulo, new[] { "Nunca", "5 min", "15 min", "30 min", "1 hora" }, actual, n => {
      Nucleo.Aplicar("configuracion", titulo, Espera.Cambios(ajuste, valores[n] * 60));
      Decir(titulo + ": " + (n == 0 ? "nunca." : valores[n] + " min."));
    });
  }

  void CambiarResolucion(string resolucion) {
    if (PonerPantalla("Resolución", resolucion) != null) Ir(PaginaDeConfiguracion);
  }
  // Si no se confirma a tiempo, vuelve sola: puede que no se vea nada. null si ya estaba así.
  public static bool? PonerPantalla(string texto, string valor) {
    if (Nucleo.Aplicar("configuracion", texto, new[] { new Cambio { Tipo = "pantalla", Valor = valor } }) == 0) return null;
    var id = Nucleo.Historial().Last().Id;
    if (new VentanaConfirmarPantalla().ShowDialog() == true) return true;
    Programa.Revertir(e => e.Id == id);
    return false;
  }

  // Lista con un botón: para lo que tiene demasiadas opciones para verlas todas.
  void ElegirDeLista(string titulo, IEnumerable<Tuple<string, string>> opciones, string actual, string boton, Action<string> alElegir) {
    Texto(titulo);
    var l = Lista(110);
    Luego(() => {
      foreach (var o in opciones) {
        Poner(l, o.Item1, o.Item2);
        if (o.Item2 == actual) l.SelectedIndex = l.Items.Count - 1;
      }
      if (l.SelectedItem != null) l.ScrollIntoView(l.SelectedItem);
    });
    Boton(Fila(), boton, () => { alElegir(Elegido(l)); Decir(T("Listo.")); });
  }

  void SeccionesDelEquipo() {
    Titulo("Pantalla apagada y suspensión");
    Minutos("Apagar la pantalla sin usar el equipo", Espera.Pantalla);
    Minutos("Suspender el equipo sin usarlo", Espera.Suspension);

    Titulo("Resolución");
    ElegirDeLista("Ahora: " + Pantalla.Actual(), Pantalla.Disponibles().Select(r => Tuple.Create(r, r)), Pantalla.Actual(),
      "Cambiar resolución", CambiarResolucion);

    Titulo("Impresora predeterminada");
    var impresoras = Impresora.Todas();
    if (impresoras.Count == 0) Texto("No hay impresoras.");
    else ElegirDeLista("Ahora: " + Impresora.Actual(), impresoras.Select(i => Tuple.Create(i, i)), Impresora.Actual(), "Usar esta impresora",
      i => { Nucleo.Aplicar("configuracion", "Impresora predeterminada", Impresora.Cambios(i)); Ir(PaginaDeConfiguracion); });

    Titulo("Fecha y hora");
    ElegirDeLista("Zona horaria. Ahora son las " + DateTime.Now.ToString("HH:mm, dd/MM/yyyy") + ".",
      TimeZoneInfo.GetSystemTimeZones().Select(z => Tuple.Create(z.DisplayName, z.Id)), Zona.Actual(), "Cambiar zona horaria",
      z => { Nucleo.Aplicar("configuracion", "Zona horaria", new[] { new Cambio { Tipo = "zona", Valor = z } }); Ir(PaginaDeConfiguracion); });
  }
}
