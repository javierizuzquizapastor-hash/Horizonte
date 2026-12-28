// Iconos de otros programas junto al reloj, y las pantallas donde va la barra.
// Los programas mandan sus iconos a la ventana «Shell_TrayWnd» que encuentran primero. Aquí se pone una delante de la
// de Windows, se apunta lo que llega y se le pasa todo igual: si Horizonte se cierra, Windows sigue teniéndolos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

class IconoAjeno {
  public IntPtr Ventana;
  public uint Id, Mensaje, Version;
  public Guid Guia;
  public string Texto = "";
  public ImageSource Imagen;
  public bool Oculto;
}

static class Bandeja {
  public static readonly string Titulo = "Avisos de Horizon PC";
  delegate IntPtr Proceso(IntPtr w, uint msg, IntPtr a, IntPtr b);
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct Clase { public uint Estilo; public Proceso Atiende; public int A, B; public IntPtr Modulo, Icono, Cursor, Fondo; public string Menu, Nombre; }
  [StructLayout(LayoutKind.Sequential)] struct Copia { public IntPtr Que; public int Largo; public IntPtr Datos; }
  [StructLayout(LayoutKind.Sequential)] struct Punto { public int X, Y; }
  [StructLayout(LayoutKind.Sequential)] struct Franja { public int Largo; public IntPtr Ventana; public uint Mensaje, Borde; public BarraWindows.Caja Caja; public IntPtr Dato; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern ushort RegisterClass(ref Clase c);
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowEx(int ex, string clase, string titulo, uint estilo, int x, int y, int an, int al, IntPtr padre, IntPtr menu, IntPtr modulo, IntPtr dato);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr w, uint msg, IntPtr a, IntPtr b);
  [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr w);
  [DllImport("user32.dll")] static extern bool IsWindow(IntPtr w);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out Punto p);
  [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint id);
  [DllImport("user32.dll")] static extern bool SendNotifyMessage(IntPtr w, uint msg, IntPtr a, IntPtr b);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr tras, int x, int y, int an, int al, uint modo);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string titulo);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string nombre);
  [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr w, uint msg, IntPtr a, IntPtr b, uint modo, uint espera, out IntPtr r);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nombre);
  [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint orden, ref Franja f);

  static readonly List<IconoAjeno> lista = new List<IconoAjeno>();
  static readonly Proceso atiende = Atender;   // referencia viva mientras Windows pueda llamar
  static readonly uint yo = (uint)Process.GetCurrentProcess().Id;
  static bool registrada;
  static IntPtr propia;

  public static void Iniciar() {
    if (propia != IntPtr.Zero) return;
    var modulo = GetModuleHandle(null);
    if (!registrada) {
      var c = new Clase { Atiende = atiende, Modulo = modulo, Nombre = "Shell_TrayWnd" };
      registrada = RegisterClass(ref c) != 0;
    }
    propia = CreateWindowEx(0x08000088, "Shell_TrayWnd", Titulo, 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, modulo, IntPtr.Zero);
    if (propia == IntPtr.Zero) { Registro.Anotar("Sin iconos de otros programas: error " + Marshal.GetLastWin32Error()); return; }
    Repasar();
    // El aviso oficial de que hay barra nueva: cada programa vuelve a mandar su icono.
    SendNotifyMessage((IntPtr)0xFFFF, RegisterWindowMessage("TaskbarCreated"), IntPtr.Zero, IntPtr.Zero);
  }
  public static void Parar() {
    if (propia == IntPtr.Zero) return;
    DestroyWindow(propia);
    propia = IntPtr.Zero;
    lista.Clear();
  }
  // La primera que encuentran los programas tiene que ser la de aquí; el Explorador a veces sube la suya.
  static void Repasar() {
    if (propia != IntPtr.Zero && FindWindow("Shell_TrayWnd", null) != propia) SetWindowPos(propia, (IntPtr)(-1), 0, 0, 0, 0, 0x13);
  }
  // Sin los escondidos ni los de programas que se cerraron sin despedirse.
  public static List<IconoAjeno> Visibles() {
    Repasar();
    lista.RemoveAll(i => !IsWindow(i.Ventana));
    return lista.Where(i => !i.Oculto && i.Imagen != null).ToList();
  }

  static IntPtr Atender(IntPtr w, uint msg, IntPtr a, IntPtr b) {
    try {
      if (msg == 0x4A) {
        IntPtr r = IntPtr.Zero;
        var windows = BarraWindows.DeWindows_();
        if (windows != IntPtr.Zero) SendMessageTimeout(windows, msg, a, b, 2, 2000, out r);
        var c = (Copia)Marshal.PtrToStructure(b, typeof(Copia));
        if (c.Que == (IntPtr)1 && c.Largo > 0 && c.Largo < 4096) {
          var d = new byte[c.Largo];
          Marshal.Copy(c.Datos, d, 0, d.Length);
          if (Recibir(d, r != IntPtr.Zero)) return (IntPtr)1;
        }
        return r;
      }
      // Lo demás que se le pide a la barra (no los avisos generales, que ya le llegan a cada ventana).
      if (msg == 0x111 || msg >= 0x400 && msg < 0xC000) {
        IntPtr r;
        SendMessageTimeout(BarraWindows.DeWindows_(), msg, a, b, 2, 2000, out r);
        return r;
      }
    } catch (Exception ex) { Registro.Anotar(ex.ToString()); }   // un fallo aquí no puede llegar a Windows
    return DefWindowProc(w, msg, a, b);
  }

  static uint N(byte[] d, int en) { return en + 4 <= d.Length ? BitConverter.ToUInt32(d, en) : 0; }
  // Red, sonido y batería de Windows: la barra ya tiene los suyos.
  static readonly string[] Repetidos = { "7820ae73-23e3-4229-82c1-e41cb67d5b9c", "7820ae74-23e3-4229-82c1-e41cb67d5b9c", "7820ae75-23e3-4229-82c1-e41cb67d5b9c" };

  // Un mensaje de Shell_NotifyIcon: firma, orden y NOTIFYICONDATA con identificadores de 32 bits. Lo manda cualquiera: se mira el tamaño.
  // «conocido»: Windows lo ha aceptado, así que existe aunque aquí no se viera nacer.
  public static bool Recibir(byte[] d, bool conocido) {
    if (d.Length < 296 || N(d, 0) != 0x34753423) return false;
    uint orden = N(d, 4), id = N(d, 16), trae = N(d, 20);
    var w = new IntPtr((int)N(d, 12));
    var guia = Guid.Empty;
    if ((trae & 0x20) != 0 && d.Length >= 960) { var g = new byte[16]; Array.Copy(d, 944, g, 0, 16); guia = new Guid(g); }
    if (Repetidos.Contains(guia.ToString())) return false;
    var i = lista.FirstOrDefault(x => guia != Guid.Empty ? x.Guia == guia : x.Ventana == w && x.Id == id);
    if (orden == 2) return i != null && lista.Remove(i);
    if (orden == 4) { if (i != null) i.Version = N(d, 808); return i != null; }
    if (orden > 1) return false;
    if (i == null) {
      uint dueno;
      BarraWindows.GetWindowThreadProcessId(w, out dueno);
      if (dueno == 0 || dueno == yo || orden == 1 && (!conocido || (trae & 3) != 3)) return false;
      lista.Add(i = new IconoAjeno { Id = id, Guia = guia });
    }
    if (w != IntPtr.Zero) { i.Ventana = w; i.Id = id; }
    if ((trae & 1) != 0) i.Mensaje = N(d, 24);
    if ((trae & 2) != 0) i.Imagen = Dibujo(new IntPtr((int)N(d, 28)));
    if ((trae & 4) != 0) i.Texto = Encoding.Unicode.GetString(d, 32, 256).Split('\0')[0];
    if ((trae & 8) != 0 && (N(d, 292) & 1) != 0) i.Oculto = (N(d, 288) & 1) != 0;
    return true;
  }
  static ImageSource Dibujo(IntPtr icono) {
    if (icono == IntPtr.Zero) return null;
    try {
      var s = Imaging.CreateBitmapSourceFromHIcon(icono, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
      s.Freeze();
      return s;
    } catch (Exception) { return null; }   // el programa ya lo ha soltado
  }

  // Los avisos que recibe un programa al pulsar su icono, en el orden de Windows.
  public static uint[] Avisos(uint version, bool derecho, bool doble) {
    var l = derecho ? new List<uint> { 0x204, 0x205 } : doble ? new List<uint> { 0x203, 0x202 } : new List<uint> { 0x201, 0x202 };
    if (version >= 3 && (derecho || !doble)) l.Add(derecho ? 0x7Bu : 0x400u);
    return l.ToArray();
  }
  public static void Pulsar(IconoAjeno i, bool derecho, bool doble) {
    uint dueno;
    Punto p;
    BarraWindows.GetWindowThreadProcessId(i.Ventana, out dueno);
    AllowSetForegroundWindow(dueno);   // para que su menú o su ventana salgan delante
    GetCursorPos(out p);
    foreach (var m in Avisos(i.Version, derecho, doble))
      if (i.Version >= 4) SendNotifyMessage(i.Ventana, i.Mensaje, (IntPtr)((p.Y << 16) | (p.X & 0xFFFF)), (IntPtr)(int)(m | i.Id << 16));
      else SendNotifyMessage(i.Ventana, i.Mensaje, (IntPtr)(int)i.Id, (IntPtr)(int)m);
  }

  // Pide a Windows que las ventanas maximizadas no se metan debajo; al cerrarse la ventana se devuelve el sitio.
  public static void Reservar(IntPtr w, System.Drawing.Rectangle sitio) {
    var f = new Franja { Ventana = w, Borde = 3, Caja = new BarraWindows.Caja { Izq = sitio.Left, Arr = sitio.Top, Der = sitio.Right, Aba = sitio.Bottom } };
    f.Largo = Marshal.SizeOf(f);
    SHAppBarMessage(0, ref f);
    SHAppBarMessage(3, ref f);
  }
  public static void Devolver(IntPtr w) {
    var f = new Franja { Ventana = w };
    f.Largo = Marshal.SizeOf(f);
    SHAppBarMessage(1, ref f);
  }
}

class Lugar {
  public string Nombre;
  public System.Drawing.Rectangle Todo, Libre;   // en píxeles
  public bool Principal;
  // Dónde se ha pulsado, mientras se abre lo que toque; null = la principal.
  public static Lugar Actual;
  public static List<Lugar> Todas() {
    return Forms.Screen.AllScreens.Select(s => new Lugar { Nombre = s.DeviceName, Todo = s.Bounds, Libre = s.WorkingArea, Principal = s.Primary }).ToList();
  }
  // shortcut: con escalas distintas en cada pantalla se usa la de la principal; cambiar si se ve grande o pequeña en la otra.
  public static double Escala { get { return Forms.Screen.PrimaryScreen.Bounds.Width / SystemParameters.PrimaryScreenWidth; } }
  static Rect Medida(System.Drawing.Rectangle r) { var e = Escala; return new Rect(r.X / e, r.Y / e, r.Width / e, r.Height / e); }
  public static Rect Zona(Lugar p) { return p == null || p.Principal ? new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight) : Medida(p.Todo); }
  public static Rect Area(Lugar p) { return p == null || p.Principal ? SystemParameters.WorkArea : Medida(p.Libre); }
}
