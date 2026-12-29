// Horizonte instalado vive en segundo plano: icono junto al reloj, tecla Windows y avisos entre procesos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

static class Senal {
  public static EventWaitHandle De(string nombre) { return new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\Horizonte" + nombre); }
  public static void Enviar(string nombre) { using (var e = De(nombre)) e.Set(); }
  public static void AlRecibir(string nombre, Action accion) {
    var destino = Dispatcher.CurrentDispatcher;
    ThreadPool.RegisterWaitForSingleObject(De(nombre), (s, t) => destino.BeginInvoke(accion), null, -1, false);
  }
}

// La tecla Windows sola abre el lanzador y Windows+I la configuración de Horizonte; los demás atajos siguen igual.
// Solo mira si se pulsa otra tecla a la vez: no guarda ni envía nada de lo que se escribe.
static class TeclaWindows {
  delegate IntPtr Gancho(int codigo, IntPtr mensaje, IntPtr datos);
  [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int tipo, Gancho f, IntPtr modulo, uint hilo);
  [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int codigo, IntPtr mensaje, IntPtr datos);
  [DllImport("user32.dll")] public static extern void keybd_event(byte tecla, byte scan, uint banderas, UIntPtr extra);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string nombre);

  const byte Mascara = 0xE8;   // tecla sin uso: con ella en medio, Windows no abre su menú Inicio
  static Gancho gancho;
  static Action alPulsar, alConfigurar;
  static bool abajo, sola, comida;
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);
  public static bool Activa = true;

  public static void Iniciar(Action accion, Action configurar) {
    var interfaz = Dispatcher.CurrentDispatcher;
    alPulsar = () => interfaz.BeginInvoke(accion);
    alConfigurar = () => interfaz.BeginInvoke(configurar);
    // Hilo propio: si la ventana está ocupada, el teclado no se atasca.
    var hilo = new Thread(() => {
      gancho = Ver;
      if (SetWindowsHookEx(13, gancho, GetModuleHandle(null), 0) == IntPtr.Zero) Registro.Anotar("No se pudo usar la tecla Windows.");
      Dispatcher.Run();
    }) { IsBackground = true };
    hilo.Start();
  }

  // La barra espaciadora enseña el archivo elegido en el Explorador. Se pregunta solo al pulsarla.
  static Func<bool> enLista;
  static Action alEspacio;
  static bool espacio;
  public static void AlEspacio(Func<bool> donde, Action accion) { var interfaz = Dispatcher.CurrentDispatcher; alEspacio = () => interfaz.BeginInvoke(accion); enLista = donde; }

  static IntPtr Ver(int codigo, IntPtr mensaje, IntPtr datos) {
    if (codigo >= 0) {
      int tecla = Marshal.ReadInt32(datos), m = mensaje.ToInt32();
      bool baja = m == 0x100 || m == 0x104, windows = tecla == 0x5B || tecla == 0x5C;
      // Windows+I: se la queda Horizonte. La máscara evita que al soltar Windows salga el menú Inicio.
      if (tecla == 0x49 && (baja ? Activa && ((GetAsyncKeyState(0x5B) | GetAsyncKeyState(0x5C)) & 0x8000) != 0 : comida)) {
        if (baja && !comida) {
          keybd_event(Mascara, 0, 0, UIntPtr.Zero);
          keybd_event(Mascara, 0, 2, UIntPtr.Zero);
          alConfigurar();
        }
        comida = baja;
        sola = false;
        return (IntPtr)1;
      }
      if (tecla == 0x20 && enLista != null) {
        if (!baja && espacio) { espacio = false; return (IntPtr)1; }
        if (baja && espacio) return (IntPtr)1;
        if (baja && ((GetAsyncKeyState(0x10) | GetAsyncKeyState(0x11) | GetAsyncKeyState(0x12)) & 0x8000) == 0 && enLista()) { espacio = true; sola = false; alEspacio(); return (IntPtr)1; }
      }
      // Al bloquear con Windows+L no llega que la tecla se suelta: si Windows no la da por pulsada, es una pulsación nueva.
      if (windows && baja) { if (!abajo || (GetAsyncKeyState(tecla) & 0x8000) == 0) { abajo = true; sola = true; } }
      else if (windows) {
        if (abajo && sola && Activa) {
          keybd_event(Mascara, 0, 0, UIntPtr.Zero);
          keybd_event(Mascara, 0, 2, UIntPtr.Zero);
          alPulsar();
        }
        abajo = false;
      } else if (tecla != Mascara && baja) sola = false;
    }
    return CallNextHookEx(IntPtr.Zero, codigo, mensaje, datos);
  }
}

partial class Ventana {
  Forms.NotifyIcon icono;

  // Prepara atajos y vigilancia aunque la ventana no llegue a mostrarse.
  public void Residir() {
    new WindowInteropHelper(this).EnsureHandle();
    reloj.Start();
    Senal.AlRecibir("Abrir", Mostrar);
    // Una señal de salir que quedó pendiente (de cerrar la copia anterior) no puede apagar a la nueva.
    using (var vieja = Senal.De("Salir")) vieja.Reset();
    Senal.AlRecibir("Salir", () => { Registro.Anotar("Cierre pedido por otra copia."); Application.Current.Shutdown(); });
    var vigia = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    vigia.Tick += (s, e) => Intentar(Sonar);
    vigia.Start();
    if (!Pref.Instalado) return;
    Registro.Podar();

    Closing += (s, e) => { if (!saliendo) { e.Cancel = true; Hide(); } };
    Application.Current.SessionEnding += (s, e) => saliendo = true;
    icono = new Forms.NotifyIcon { Text = "Horizon PC", Visible = true,
      Icon = System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName) };
    var menu = new Forms.ContextMenuStrip();
    menu.Items.Add("Abrir Horizon PC", null, (s, e) => Mostrar());
    menu.Items.Add("Configuración", null, (s, e) => AbrirConfiguracion());
    menu.Items.Add("Hablar con el asistente", null, (s, e) => AbrirAsistente());
    menu.Items.Add("Buscar aplicaciones", null, (s, e) => AbrirLanzador());
    menu.Items.Add("Cerrar Horizon PC por ahora", null, (s, e) => Application.Current.Shutdown());
    icono.ContextMenuStrip = menu;
    icono.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) Mostrar(); };
    Application.Current.Exit += (s, e) => icono.Dispose();
    TeclaWindows.Iniciar(AbrirLanzador, AbrirConfiguracion);
    Application.Current.Exit += (s, e) => { BarraWindows.Mostrar(true); if (Luz.Puesta) Luz.Poner(0); if (Pref.Instalado && !Gaming.Activo) Freno.Soltar(); };
    Escritorio();
    Atajos.Poner(this);
    Portapapeles.Poner(this);
    Mover.Vigilar(this);
    Encendido.Medir();
    TeclaWindows.AlEspacio(Previa.EnLista, () => Intentar(Previa.Alternar));
    Automatico.Latir(this);
    if (IA.Ajustes().Activa) System.Threading.Tasks.Task.Run(() => { try { Motor.Completar(); } catch (Exception ex) { Registro.Anotar("Motor de la IA: " + ex.Message); } });
    // La lista de aplicaciones se prepara en reposo para que el primer menú salga al instante.
    if (!Pref.BarraPropia) Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Intentar(() => Lanzador.Apps())));   // la barra ya la lee
    vigia.Tick += (s, e) => Refrescar();
    var atenta = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
    atenta.Tick += (s, e) => { if (barras.Count > 0) Intentar(BarraWindows.Vigilar); Automatico.Latir(this); };
    atenta.Tick += (s, e) => Intentar(() => {
      var antes = Consejero.Actual == null ? null : Consejero.Actual.Id;
      if (IA.Modo() != 2 || Gaming.Activo || Automatico.Silencio(DateTime.Now, Sol.Actual)) Consejero.Actual = null; else Consejero.Mirar();
      if ((Consejero.Actual == null ? null : Consejero.Actual.Id) != antes) Cerebro.Avisar();
      // Sin asistente a la vista ni islita, el consejo sale como aviso junto al reloj.
      if (isla == null && !Sol.Actual.Visible && Consejero.Actual != null && Consejero.Actual.Id != antes) icono.ShowBalloonTip(8000, "Horizon PC", Consejero.Actual.Texto, Forms.ToolTipIcon.Info);
    });
    var repaso = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
    repaso.Tick += (s, e) => { Gaming.Repasar(); Intentar(() => Optimizador.Vigilar(this)); Intentar(() => { var fin = Partidas.Latir(); if (fin != null) Cerebro.Contestar(new Contestacion { Texto = fin }.Con("Ver mis partidas", "util:partidas")); }); };
    repaso.Start();
    atenta.Start();
    // Al acabar lo pendiente: así Windows ya ha dado las medidas nuevas.
    Action adaptar = () => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => Intentar(Adaptar)));
    aspecto = Estilo.Aspecto(Pref);
    Estilo.AlCambiar = () => Intentar(() => FondoDoble.Mirar(Pref));
    Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => adaptar();
    Microsoft.Win32.SystemEvents.UserPreferenceChanged += (s, e) => adaptar();
    BarraWindows.AlCambiarDeVentana(() => { Refrescar(); Gaming.Repasar(); Optimizador.AlFrente(); });
  }

  // Otra resolución, otro tamaño de letra u otros colores en Windows: Horizonte se pone igual sin reiniciar.
  string aspecto;
  void Adaptar() {
    if (barras.Count > 0) PonerBarras();
    if (isla != null) isla.Colocar();
    if (lado != null) lado.Colocar();
    if (sol != null) sol.Colocar();
    var ahora = Estilo.Aspecto(Pref);
    if (ahora == aspecto) return;
    aspecto = ahora;
    Estilo.Aplicar(Pref);
  }

  public void Bocadillo(string s) { Notita.Decir(s); }
  public void AlternarIsla() { if (isla == null) { Pref.Isla = true; Pref.Guardar(); Escritorio(); } if (isla.Abierta) isla.Plegar(); else isla.Desplegar(); }
  public void AlternarLateral() { if (lado == null) { Pref.Lateral = true; Pref.Guardar(); Escritorio(); } if (lado.Desplegado) lado.Plegar(); else lado.Desplegar(); }
  public void AlternarJuego() {
    if (Gaming.Activo) { Gaming.Desactivar(); Bocadillo("Modo juego quitado."); }
    else { Gaming.Activar(null); Bocadillo("Modo juego puesto."); }
  }
  void RehacerLateral() { if (lado != null) lado.Rehacer(); }

  // Alarmas y temporizadores que ya tocan.
  void Sonar() {
    foreach (var a in Utiles.Vencidos(DateTime.Now)) new VentanaAviso(a.Texto).Show();
  }

  readonly List<VentanaBarra> barras = new List<VentanaBarra>();
  // Una barra por pantalla: quita las de pantallas desconectadas, pone las que faltan y recoloca el resto.
  void PonerBarras() {
    var pantallas = Lugar.Todas().Where(p => p.Principal || Pref.BarraTodas).ToList();
    foreach (var b in barras.Where(b => !pantallas.Any(p => p.Nombre == b.Sitio.Nombre && p.Principal == b.Sitio.Principal)).ToList()) { barras.Remove(b); b.Close(); }
    foreach (var p in pantallas) {
      var b = barras.FirstOrDefault(x => x.Sitio.Nombre == p.Nombre);
      if (b != null) { b.Sitio = p; b.Colocar(); continue; }
      b = new VentanaBarra(this, p);
      barras.Add(b);
      b.Show();
    }
  }
  VentanaIsla isla;
  VentanaLateral lado;
  VentanaDatos datos;
  VentanaSol sol;
  public bool ConMascota { get; private set; }
  public bool CharlaALaVista { get { return isla != null && isla.Abierta && isla.ConCharla || sol != null && sol.Abierta; } }
  // «Siempre activa» es tener la mascota.
  public void PonerModo(int n) {
    IA.PonerModo(n);
    Sol.Cambiar(a => a.Visible = n == 2);
    Consejero.Actual = null;
    Escritorio();
    Cerebro.Avisar();
  }
  // Se habla en la islita; quien no la tenga, en una ventana.
  public void AbrirAsistente(string pregunta = null) {
    if (isla != null && isla.ConCharla) { isla.Hablar(pregunta); return; }
    if (sol == null) { sol = new VentanaSol(this); sol.Closed += (s, e) => sol = null; sol.Show(); sol.Actualizar(false); }
    sol.Abrir(pregunta);
  }

  // Pone o quita la barra y la islita según las preferencias.
  public void Escritorio() {
    TeclaWindows.Activa = Pref.TeclaWindows;
    if (Pref.BarraPropia && barras.Count == 0) { PonerBarras(); BarraWindows.Vigilar(); Bandeja.Iniciar(); }
    if (!Pref.BarraPropia && barras.Count > 0) {
      foreach (var b in barras) b.Close();
      barras.Clear();
      Bandeja.Parar();
    }
    if (Pref.Isla && isla == null) { isla = new VentanaIsla(this); isla.Closed += (s, e) => isla = null; isla.Show(); }
    if (!Pref.Isla && isla != null) isla.Close();
    if (Pref.Lateral && lado == null) { lado = new VentanaLateral(this); lado.Closed += (s, e) => lado = null; lado.Show(); }
    else if (!Pref.Lateral && lado != null) lado.Close();
    ConMascota = IA.Modo() == 2 && Sol.Actual.Visible;
    if (ConMascota && sol == null) { sol = new VentanaSol(this); sol.Closed += (s, e) => sol = null; sol.Show(); }
    else if (!ConMascota && sol != null && !sol.Abierta) sol.Close();
    Refrescar();
  }

  bool refrescando, escondido;
  // Las llamadas a Windows dejan pasar mensajes: sin esta guarda se podría entrar dos veces y duplicar botones.
  void Refrescar() {
    if (refrescando) return;
    refrescando = true;
    try { Refrescar_(); } finally { refrescando = false; }
  }
  protected override void OnClosed(EventArgs e) { saliendo = true; base.OnClosed(e); }
  public void Repintar() { Refrescar(); }
  void Refrescar_() {
    if (saliendo) return;   // al cerrar, el foco cambia de ventana y la barra ya no existe
    // Con un juego o un vídeo a pantalla completa no se pone nada encima.
    bool completa = BarraWindows.PantallaCompleta();
    if (completa && !escondido) Registro.Anotar("Se esconde por pantalla completa: " + BarraWindows.Delante());
    escondido = completa;
    if (completa) BarraWindows.Visto();
    if (Pref.Instalado) BarraWindows.Mostrar(barras.Count == 0);   // el Explorador a veces la vuelve a enseñar, y la suya nunca puede quedarse escondida
    foreach (var b in barras.ToList()) b.Actualizar(b.Sitio.Principal ? completa : BarraWindows.PantallaCompleta(b.Sitio));
    if (isla != null) isla.Actualizar(completa);
    if (lado != null) lado.Actualizar(completa);
    if (sol != null) sol.Actualizar(completa);
    bool verDatos = Gaming.Activo && OpcionesJuego.Leer().DatosEnPantalla;
    if (verDatos && datos == null) { datos = new VentanaDatos(); datos.Closed += (s, e) => datos = null; datos.Show(); }
    else if (!verDatos && datos != null) datos.Close();
  }

  public void AlternarLanzador() { AbrirLanzador(); }
  public void Mostrar() {
    BarraTitulo(this, Pref);
    if (!IsVisible && pagina != null) Ir(Actual);   // los valores pueden haber cambiado fuera
    Show();
    if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
    Activate();
  }
}
