// Modo gaming: biblioteca de juegos, detección, ajustes temporales y restauración.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;

sealed class Juego {
  public string Ruta;
  public bool Excluido;
  public bool AltoRendimiento = true, SinGrabacion = true, Prioridad = true, GraficaPotente;   // perfil propio del juego
  public int Perfil;   // perfil de MSI Afterburner (0 = no tocar)
}

static class Gaming {
  static string Fichero { get { return Entorno.Ruta("juegos.json"); } }
  public static List<Juego> Juegos() { return Guardado.Leer<List<Juego>>(Fichero); }
  public static void Guardar(List<Juego> l) { Guardado.Escribir(Fichero, l); }
  public static void Anadir(string ruta) {
    if (!ruta.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(ruta))
      throw new FileNotFoundException("Elige el ejecutable (.exe) de un juego.");
    var l = Juegos();
    if (l.Any(j => String.Equals(j.Ruta, ruta, StringComparison.OrdinalIgnoreCase))) return;
    l.Add(new Juego { Ruta = Path.GetFullPath(ruta) });
    Guardar(l);
  }

  // Primer juego de la lista (no excluido) que esté en ejecución.
  public static Juego Detectar() {
    var juegos = Juegos().Where(j => !j.Excluido).ToList();
    if (juegos.Count == 0) return null;
    // Una sola vuelta a los procesos: pedirlos por nombre los recorre todos por cada juego.
    var abiertos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var p in Process.GetProcesses()) using (p) try { abiertos.Add(p.ProcessName); } catch (InvalidOperationException) { }
    foreach (var j in juegos.Where(j => abiertos.Contains(Path.GetFileNameWithoutExtension(j.Ruta)))) {
      var lista = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(j.Ruta));
      bool esta = false;
      foreach (var p in lista)
        using (p) {
          try { esta |= String.Equals(p.MainModule.FileName, j.Ruta, StringComparison.OrdinalIgnoreCase); }
          catch (System.ComponentModel.Win32Exception) { esta = true; }   // protegido (antitrampas): vale el nombre
          catch (InvalidOperationException) { }
        }
      if (esta) return j;
    }
    return null;
  }

  public static bool Activo {
    get { return File.Exists(Entorno.Ruta("partida")) || Nucleo.HayVivos("gaming"); }
  }

  const string Graficas = @"HKCU\Software\Microsoft\DirectX\UserGpuPreferences";
  // Windows lee la gráfica preferida al abrir el juego, así que este ajuste queda puesto mientras la casilla esté marcada.
  public static void Grafica(Juego j) {
    var grupo = "grafica " + j.Ruta.ToLowerInvariant();
    Nucleo.Revertir(e => e.Grupo == grupo);
    if (j.GraficaPotente) Nucleo.Aplicar(grupo, "Gráfica de alto rendimiento para " + Path.GetFileName(j.Ruta),
      new[] { Cambio.Texto(Graficas, j.Ruta, "GpuPreference=2;") });
  }

  public static List<Cambio> Cambios(Juego j) {
    var o = OpcionesJuego.Leer();
    var l = new List<Cambio> { Cambio.Dword(@"HKCU\Software\Microsoft\GameBar", "AutoGameModeEnabled", 1) };
    if (o.Silencioso) l.Add(Energia.Plan(0)); else if (j == null || j.AltoRendimiento) l.Add(Energia.Plan(1));
    if ((j == null || j.SinGrabacion) && !Grabacion.Lista) {   // quien guarda los últimos 30 segundos la necesita
      l.Add(Cambio.Dword(@"HKCU\System\GameConfigStore", "GameDVR_Enabled", 0));
      l.Add(Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0));
    }
    if (o.SinAvisos) l.Add(Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\PushNotifications", "ToastEnabled", 0));
    if (o.SinEfectos) l.Add(Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0));
    if (o.SinAceleracion)
      foreach (var n in new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" }) l.Add(Cambio.Texto(AlMomento.Raton, n, "0"));
    return l;
  }

  public static string Activar(Juego j) {
    if (Activo) return "El modo juego ya estaba puesto.";
    File.WriteAllText(Entorno.Ruta("partida"), j == null ? "manual" : j.Ruta);
    Motor.Soltar();   // la IA libera memoria mientras se juega
    var avisos = new List<string>();
    foreach (var c in Cambios(j))
      try { Nucleo.Aplicar("gaming", "Modo juego", new[] { c }); }
      catch (InvalidOperationException ex) { avisos.Add(ex.Message); }
    Vigilar();
    avisos.AddRange(Extras(j));
    return "Modo juego activado." + (avisos.Count > 0 ? "\n" + String.Join("\n", avisos) : "");
  }
  // Lo que no es un valor del registro. Cada paso que falle se cuenta y no impide los demás.
  static List<string> Extras(Juego j) {
    var o = OpcionesJuego.Leer();
    var avisos = new List<string>();
    var juego = j == null ? null : Path.GetFileNameWithoutExtension(j.Ruta);
    Action<string, Action> paso = (que, accion) => {
      try { accion(); } catch (Exception ex) { Registro.Anotar(ex.ToString()); avisos.Add(que + ": " + ex.Message); }
    };
    paso("Cerrar programas", () => Freno.Cerrar(o.Cerrar));
    // Activado a mano no se sabe cuál es el juego: lo que está delante no se frena.
    if (o.Frenar) paso("Frenar lo de fondo", () => { lock (Freno.Candado) Freno.Frenar(juego ?? BarraWindows.ProcesoDelante(), NoEsJuego()); });
    if (j != null && j.Prioridad && !o.Silencioso) paso("Prioridad del juego", () => {
      foreach (var p in Process.GetProcessesByName(juego))
        using (p) p.PriorityClass = ProcessPriorityClass.High;
    });
    var perfil = j != null && j.Perfil > 0 ? j.Perfil : o.PerfilAlJugar;
    if (perfil > 0) paso("MSI Afterburner", () => Herramientas.Perfil(perfil));
    // Algunos antitrampas expulsan si ven algo pintado encima del juego.
    var vigila = j == null ? null : Tramposos.De(j.Ruta);
    if (o.Rtss && vigila != null) avisos.Add("Este juego usa " + vigila + ": no abro RivaTuner para que no te expulse.");
    else if (o.Rtss) paso("RivaTuner", Herramientas.AbrirRtss);
    paso("Wi-Fi", () => Inalambrica.SinBuscar(true));
    if (o.MaxHz) paso("Hercios", () => { int max = Pantalla.HerciosMax(); if (max > Pantalla.Hercios()) Nucleo.Aplicar("gaming", "Pantalla al máximo al jugar", new[] { new Cambio { Tipo = "pantalla", Valor = Pantalla.Actual() + "@" + max } }); });
    return avisos;
  }
  // Nombre del juego en marcha; null si se activó a mano.
  public static string EnMarcha() {
    var marca = Entorno.Ruta("partida");
    var ruta = File.Exists(marca) ? File.ReadAllText(marca) : "manual";
    return ruta == "manual" ? null : Path.GetFileNameWithoutExtension(ruta);
  }
  // Los juegos de la lista no se frenan nunca, ni recién abiertos ni mientras cargan.
  public static Func<Process, bool> NoEsJuego() {
    var nombres = new HashSet<string>(Juegos().Select(x => Path.GetFileNameWithoutExtension(x.Ruta)), StringComparer.OrdinalIgnoreCase);
    return p => !nombres.Contains(p.ProcessName);
  }
  // Cada pocos segundos y al cambiar de ventana.
  public static void Repasar() {
    if (!File.Exists(Entorno.Ruta("partida")) || !OpcionesJuego.Leer().Frenar) return;
    // Mira todos los procesos: en otro hilo, que se llama a cada cambio de ventana y frenaba la barra y el menú.
    if (System.Threading.Interlocked.Increment(ref repasos) > 1) return;   // el que está en marcha da otra vuelta
    System.Threading.Tasks.Task.Run(() => {
      int n;
      do {
        n = repasos;
        try { lock (Freno.Candado) if (File.Exists(Entorno.Ruta("partida"))) Freno.Repasar(EnMarcha(), BarraWindows.ProcesoDelante(), NoEsJuego()); }
        catch (Exception ex) { Registro.Anotar(ex.ToString()); }
      } while (System.Threading.Interlocked.CompareExchange(ref repasos, 0, n) != n);
    });
  }
  static int repasos;
  public static void Desactivar() {
    // Si algo no se puede deshacer se reintenta más tarde; Afterburner se llama solo la primera vez.
    var marca = Entorno.Ruta("partida");
    if (File.Exists(marca)) try { Herramientas.Perfil(OpcionesJuego.Leer().PerfilAlSalir); } catch (Exception ex) { Registro.Anotar(ex.Message); }
    lock (Freno.Candado) { Freno.Soltar(); File.Delete(marca); }   // juntos: un repaso en medio volvería a frenar lo recién soltado
    Inalambrica.SinBuscar(false);
    Nucleo.Revertir(e => e.Grupo == "gaming");
  }

  // Llamado por el temporizador. No toca el modo activado a mano. Devuelve un aviso si cambia algo.
  public static string Automatico() {
    var marca = Entorno.Ruta("partida");
    if (File.Exists(marca) && File.ReadAllText(marca) == "manual") return null;
    if (!File.Exists(marca) && !File.Exists(Fichero)) return null;   // sin juegos añadidos no hay nada que mirar
    var j = Detectar();
    if (j != null && !Activo) return Activar(j) + " " + Path.GetFileName(j.Ruta);
    if (j == null && Activo) { Desactivar(); return "Juego cerrado: ajustes restaurados."; }
    return null;
  }

  // Proceso aparte que restaura si Horizonte se cierra o se cae.
  static Process vigilante;   // con uno basta: espera a que Horizonte termine
  static void Vigilar() {
    if (vigilante != null && !vigilante.HasExited) return;
    var yo = Process.GetCurrentProcess();
    vigilante = Process.Start(new ProcessStartInfo(yo.MainModule.FileName, "--vigilar " + yo.Id) { UseShellExecute = false });
  }
  public static void EsperarYRestaurar(int pid) {
    try { using (var p = Process.GetProcessById(pid)) p.WaitForExit(); } catch (ArgumentException) { }
    if (Activo) Desactivar();
  }

  public static string Gpu() {
    using (var q = new ManagementObjectSearcher("SELECT Name,DriverVersion FROM Win32_VideoController"))
    using (var r = q.Get())
      return String.Join("\n", r.Cast<ManagementObject>().Select(x => x["Name"] + " · controlador " + x["DriverVersion"]));
  }
  // Abre las opciones oficiales del fabricante si están instaladas; si no, las de Windows.
  public static string EnlaceGpu() {
    var amd = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"AMD\CNext\CNext\RadeonSoftware.exe");
    return Gpu().Contains("AMD") && File.Exists(amd) ? amd : "ms-settings:display-advancedgraphics";
  }
}
