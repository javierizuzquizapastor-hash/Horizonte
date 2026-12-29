// El motor de la IA (llama-server) en marcha mientras se conversa: cargar el modelo en cada pregunta era lo que más tardaba.
// Solo escucha dentro de este equipo y con una clave que cambia cada vez. Se cierra solo al rato, al jugar y si Horizon PC muere.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

static class Motor {
  // Lo que añadió la 1.2: el servidor y la gráfica (Vulkan). Mismo motor que ya trae el instalador, de su página oficial.
  const string Url = "https://github.com/ggml-org/llama.cpp/releases/download/b13526/llama-b13526-bin-win-vulkan-x64.zip";
  const string Huella = "c33bd0cfc352f926aed876feee6648c48e95ca96c06e4bf4a2d8024ff1ceeb61";
  static readonly string[] Nuevos = { "llama-server.exe", "llama-server-impl.dll", "ggml-vulkan.dll" };

  public static bool Hay(string carpeta) { return File.Exists(Path.Combine(carpeta, @"motor\llama.dll")); }
  static bool Completo(string carpeta) { return Nuevos.All(n => File.Exists(Path.Combine(carpeta, "motor", n))); }
  // Baja un archivo y comprueba que es el original.
  public static void Traer(string url, string fichero, string huella) {
    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    using (var web = new WebClient()) web.DownloadFile(url, fichero);
    using (var sha = System.Security.Cryptography.SHA256.Create()) using (var f = File.OpenRead(fichero))
      if (BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant() != huella) throw new InvalidOperationException("Lo descargado no es el original, así que no se usa. Prueba más tarde.");
  }
  static readonly object bajando = new object();
  // Quien viene de una versión anterior baja lo que falta (31 MB), una vez.
  public static void Completar() {
    lock (bajando) {
      var origen = IA.Origen();
      if (origen == null || Completo(origen)) return;
      var zip = Entorno.Ruta("motor.zip");
      try {
        try { Traer(Url, zip, Huella); }
        catch (WebException ex) { throw new InvalidOperationException("Falta una parte nueva de la IA (31 MB) y no he podido bajarla. Comprueba la conexión a internet y pregúntame otra vez.", ex); }
        using (var z = ZipFile.OpenRead(zip))
          foreach (var n in Nuevos) {
            var fin = Path.Combine(origen, "motor", n);
            z.GetEntry(n).ExtractToFile(fin + ".part", true);
            File.Delete(fin); File.Move(fin + ".part", fin);
          }
        Registro.Anotar("Motor de la IA completado.");
      } finally { File.Delete(zip); }
    }
  }

  // ---------- en marcha ----------
  static readonly object candado = new object();
  static Process servidor;
  static string modelo, clave;
  static int puerto, usos;
  static Timer reposo;
  public static bool ConGrafica { get; private set; }
  public static bool EnMemoria { get { var s = servidor; try { return s != null && !s.HasExited; } catch (InvalidOperationException) { return false; } } }   // sin esperar a que termine de cargar
  // Con poca memoria se suelta antes.
  static int Minutos { get { return IA.RamGB() <= 8 ? 2 : 5; } }

  sealed class Uso : IDisposable {
    public void Dispose() { lock (candado) if (--usos == 0 && servidor != null) Reposar(Minutos * 60000); }
  }
  static void Reposar(int ms) {
    if (reposo == null) reposo = new Timer(x => { lock (candado) if (usos == 0) Parar(); });
    reposo.Change(ms, Timeout.Infinite);
  }
  // Deja el motor listo con ese modelo y no lo cierra hasta soltar lo devuelto.
  public static IDisposable Usar(string cual) {
    Completar();
    int tanda = IA.Tanda;
    lock (candado) {
      if (servidor == null || servidor.HasExited || modelo != cual) {
        Parar();
        var a = IA.Ajustes();
        bool grafica = !a.SinGrafica && IA.VramGB() >= VramMinima;
        try { Arrancar(cual, grafica); }
        catch (InvalidOperationException ex) {
          if (!grafica || tanda != IA.Tanda) throw;   // si se ha parado a propósito, la gráfica no tiene la culpa
          // Un controlador de vídeo que no puede con ello no deja sin IA: se sigue con el procesador.
          Registro.Anotar("IA con la gráfica: " + ex.Message);
          Arrancar(cual, false);
          a.SinGrafica = true; IA.Guardar(a);
        }
      }
      usos++;
      if (reposo != null) reposo.Change(Timeout.Infinite, Timeout.Infinite);
      return new Uso();
    }
  }
  public const double VramMinima = 3.5;   // las integradas dicen menos, y con ellas no se gana
  // Puede estar a medio cargar en otro hilo: se cierra sin esperarlo y él mismo se da cuenta.
  public static void Soltar() {
    IA.Cancelar();
    var s = servidor;
    if (s != null) try { s.Kill(); s.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
  }
  static void Parar() {
    if (servidor == null) return;
    try { servidor.Kill(); servidor.WaitForExit(3000); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
    servidor.Dispose(); servidor = null;
  }
  public static HttpWebRequest Peticion(string ruta) {
    var r = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + puerto + ruta);
    r.Proxy = null; r.KeepAlive = false; r.ServicePoint.Expect100Continue = false;
    r.Headers[HttpRequestHeader.Authorization] = "Bearer " + clave;
    return r;
  }
  static void Arrancar(string cual, bool grafica) {
    var l = new TcpListener(IPAddress.Loopback, 0);
    l.Start(); puerto = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop();
    var azar = new byte[24];
    using (var g = System.Security.Cryptography.RandomNumberGenerator.Create()) g.GetBytes(azar);
    clave = BitConverter.ToString(azar).Replace("-", "");
    var i = new ProcessStartInfo(Path.Combine(IA.Origen(), @"motor\llama-server.exe"),
      "-m \"" + cual + "\" --host 127.0.0.1 --port " + puerto + " --offline --no-ui --reasoning off -np 1 -c 4096 --cache-ram 0 -t " + IA.Hilos(Environment.ProcessorCount) + (grafica ? "" : " --device none")) {
      UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
    i.EnvironmentVariables["LLAMA_API_KEY"] = clave;   // por aquí no se ve en la lista de procesos
    var p = Process.Start(i);
    p.OutputDataReceived += (s, e) => { }; p.ErrorDataReceived += (s, e) => { };   // si nadie lo lee, se atasca
    p.BeginOutputReadLine(); p.BeginErrorReadLine();
    servidor = p; modelo = cual; ConGrafica = grafica;
    Trabajo.Atar(p);
    // Lo que se esté usando va primero: la IA se queda con lo que sobre y el equipo no da tirones.
    try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { }
    for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < 120000; Thread.Sleep(50)) {
      if (p.HasExited) { Parar(); throw new InvalidOperationException("La IA no ha podido arrancar con este modelo."); }
      try { var r = Peticion("/health"); r.Timeout = 2000; using (r.GetResponse()) return; } catch (WebException) { }   // aún cargando
    }
    Parar();
    throw new InvalidOperationException("La IA tardó demasiado en arrancar.");
  }
}

// Ata un proceso a este: si Horizon PC termina, aunque sea de golpe, Windows cierra también el otro.
static class Trabajo {
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
  [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int clase, IntPtr datos, int largo);
  [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
  static IntPtr grupo;
  public static void Atar(Process p) {
    if (grupo == IntPtr.Zero) {
      grupo = CreateJobObject(IntPtr.Zero, null);
      var m = Marshal.AllocHGlobal(144);   // JOBOBJECT_EXTENDED_LIMIT_INFORMATION en 64 bits
      try {
        for (int i = 0; i < 144; i += 4) Marshal.WriteInt32(m, i, 0);
        Marshal.WriteInt32(m, 16, 0x2000);   // LimitFlags: cerrar al soltar el grupo
        SetInformationJobObject(grupo, 9, m, 144);
      } finally { Marshal.FreeHGlobal(m); }
    }
    if (!AssignProcessToJobObject(grupo, p.Handle)) Registro.Anotar("El motor de la IA no queda atado a Horizon PC.");
  }
}
