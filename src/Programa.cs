// Punto de entrada y modos de línea de órdenes.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Horizon PC")]
[assembly: AssemblyProduct("Horizon PC")]
[assembly: AssemblyDescription("Windows, más limpio y más fácil")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

static class Programa {
  public static double ArranqueMs;

  // Deshace lo que se pueda como usuario; lo que exige administrador pide elevación.
  public static void Revertir(Func<Entrada, bool> filtro) {
    if (!Entorno.EsAdmin() && Nucleo.NecesitaAdmin(filtro))
      Nucleo.Elevar("--elevado revertir " + String.Join(",", Nucleo.Historial().Where(e => !e.Revertido && filtro(e)).Select(e => e.Id)));
    Nucleo.Revertir(filtro);
  }

  // Pide salir a la copia que esté en segundo plano y espera a que lo haga.
  public static void Cerrar() {
    Senal.Enviar("Salir");
    using (var m = new Mutex(false, "Local\\HorizonteUnico"))
      try { if (m.WaitOne(10000)) m.ReleaseMutex(); } catch (AbandonedMutexException) { m.ReleaseMutex(); }
    // El archivo instalado no queda libre hasta que sus procesos (también el vigilante) terminan del todo.
    var exe = Path.Combine(Instalador.Destino, "Horizonte.exe");
    var yo = System.Diagnostics.Process.GetCurrentProcess().Id;
    foreach (var p in System.Diagnostics.Process.GetProcessesByName("Horizonte"))
      using (p)
        try {
          if (p.Id != yo && String.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase) && !p.WaitForExit(8000)) {
            Registro.Anotar("La copia anterior no se cerraba; se termina.");
            p.Kill();
            p.WaitForExit(5000);
          }
        } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }   // ya había terminado
  }

  // Tras instalar desde otra copia, sigue la instalada (con su icono y la tecla Windows).
  public static void Relevar() {
    var exe = Path.Combine(Instalador.Destino, "Horizonte.exe");
    var yo = Process.GetCurrentProcess();
    if (!File.Exists(exe) || String.Equals(yo.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return;
    Environment.SetEnvironmentVariable("HORIZONTE_PAQUETE", null);   // lo descomprimido se borra ahora
    Process.Start(exe, "--relevo " + yo.Id);
    Application.Current.Shutdown();
  }

  // Con otro idioma hay que volver a crear todo: se abre otra copia, que espera a que termine esta.
  public static void Reiniciar(string modo = "") {
    Process.Start(Process.GetCurrentProcess().MainModule.FileName, "--relevo " + Process.GetCurrentProcess().Id + " " + modo);
    Application.Current.Shutdown();
  }

  static int Elevado(string[] a) {
    if (a[1] == "punto") Instalador.PuntoRestauracion();
    else if (a[1] == "juego") AjusteJuego.Programas(int.Parse(a[2]));
    else if (a[1] == "movil") Paso.Poner(a[2] == "1");
    else if (a[1] == "nivel") Catalogo.AplicarNivel(int.Parse(a[2]), true);
    else if (a[1] == "revertir") { var ids = a[2].Split(','); Nucleo.Revertir(e => ids.Contains(e.Id) && e.Nuevo.Admin); }   // lo demás lo deshace el proceso sin elevar
    else if (a[1] == "inicio") {
      var p = Arranque.Listar().First(x => x.Nombre == a[2] && x.Aprobado == Arranque.DeTodos + a[4]);
      Nucleo.Aplicar("inicio", p.Nombre, new[] { Arranque.Estado(p, a[3] == "1") });
    } else return 2;
    return 0;
  }

  [STAThread]
  static int Main(string[] args) {
    var reloj = Stopwatch.StartNew();
    var modo = args.Length > 0 ? args[0] : "";
    // .NET apunta qué compila al arrancar y la próxima vez lo adelanta en otro núcleo.
    try {
      System.Runtime.ProfileOptimization.SetProfileRoot(Entorno.Datos);
      System.Runtime.ProfileOptimization.StartProfile("arranque" + modo + ".jit");
    } catch (Exception) { }   // solo es una mejora: sin ella arranca igual
    try {
      if (modo == "--barra") {   // si Horizonte muere, la barra de Windows vuelve
        BarraWindows.Esperar(int.Parse(args[1]), args.Length > 2);
        return 0;
      }
      if (modo == "--vigilar") { Gaming.EsperarYRestaurar(int.Parse(args[1])); return 0; }
      if (modo == "--sirve") { Preferencias.Leer(); Estilo.Glifo("\uE73E"); return 0; }   // la versión nueva, antes de ponerla: ¿arranca aquí?
      if (modo == "--elevado") return Elevado(args);
      if (modo == "--probar") return Pruebas.Ejecutar(args[1], args.Length > 2 ? args[2] : null);

      // En pantallas de 144 o 240 Hz, dibujar cada paso de una animación solo gasta.
      System.Windows.Media.Animation.Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(System.Windows.Media.Animation.Timeline), new FrameworkPropertyMetadata(60));
      var app = new Application();
      var pref = Preferencias.Leer();
      Estilo.Cargar(pref);
      app.DispatcherUnhandledException += (s, e) => {
        if (!Ui.Repetido(e.Exception.Message, DateTime.Now)) Ui.Fallo(e.Exception);
        e.Handled = true;
      };
      if (modo == "--desinstalar") {
        if (MessageBox.Show("Se restaurarán los valores originales y se quitará Horizon PC.", "Horizon PC", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
        {
          Cerrar();
          Instalador.Desinstalar();
          MessageBox.Show("Horizon PC se ha quitado. Windows queda como estaba antes.", "Horizon PC");
        }
        return 0;
      }
      if (modo == "--capturas") return Pruebas.Capturas(app, args[1], args.Length > 2 ? args[2] : null);
      if (modo == "--relevo") {   // la copia recién instalada espera a que termine la que instaló
        try { Process.GetProcessById(int.Parse(args[1])).WaitForExit(15000); } catch (ArgumentException) { }
        modo = args.Length > 2 ? args[2] : "";
      }
      bool fondo = modo == "--fondo";   // arranque con Windows: sin ventana
      if (modo == "--instalar") Cerrar();   // para actualizar encima de la copia en marcha
      bool primero;
      using (new Mutex(true, "Local\\HorizonteUnico", out primero)) {
        if (!primero) { if (!fondo) Senal.Enviar("Abrir"); return 0; }
        // Restos de una sesión de juego que no se cerró bien (corte de luz, reinicio).
        if (Gaming.Activo)
          try { Gaming.Desactivar(); } catch (Exception ex) { Registro.Anotar(ex.Message); }
        // Doble clic sin instalar: directo al instalador.
        if (modo == "--instalar" || modo == "--asistente" || (modo == "" && !pref.Instalado)) new Asistente(pref, true).ShowDialog();
        else {
        Instalador.Renombrar();
        app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var v = new Ventana(pref);
        v.ContentRendered += (s, e) => {
          ArranqueMs = reloj.Elapsed.TotalMilliseconds;
          Registro.Anotar("Arranque en " + ArranqueMs.ToString("0") + " ms");
        };
        v.Closed += (s, e) => app.Shutdown();
        v.Residir();
        if (!fondo) v.Show();
        else v.Dispatcher.BeginInvoke((Action)(() => Registro.Anotar("Arranque sin ventana en " + reloj.ElapsedMilliseconds + " ms")), System.Windows.Threading.DispatcherPriority.Loaded);   // ya pintado
        if (fondo && args[0] == "--relevo") v.Dispatcher.BeginInvoke((Action)(() => Notita.Decir("Horizon PC está actualizado: versión " + Entorno.Version + ".")), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        app.Run();
        }
      }
      // En el otro idioma. Se espera a que acabe: el instalador borra lo descomprimido cuando termina esta copia.
      if (Asistente.OtroIdioma) using (var p = Process.Start(Process.GetCurrentProcess().MainModule.FileName, "--asistente")) p.WaitForExit();
      return 0;
    } catch (Exception ex) {
      Registro.Anotar(ex.ToString());
      if (modo == "" || modo == "--instalar" || modo == "--asistente" || modo == "--desinstalar") MessageBox.Show(ex.Message, "Horizon PC");
      return 1;
    }
  }
}
