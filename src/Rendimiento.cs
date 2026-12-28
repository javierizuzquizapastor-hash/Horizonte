// Monitor real (CPU, RAM, disco, red, GPU, procesos) y medición antes/después.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

sealed class Muestra {
  public double? Cpu, Disco, Red, Gpu;   // null = "no disponible"
  public long RamTotal, RamLibre, Propio;
  public List<Tuple<string, double, long>> Procesos;   // nombre, % CPU, bytes
  public List<Sonda> Sondas = new List<Sonda>();
}

sealed class Monitor : IDisposable {
  [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] ulong[] b);
  [DllImport("pdh.dll", CharSet = CharSet.Unicode)] internal static extern uint PdhOpenQuery(string src, IntPtr user, out IntPtr q);
  [DllImport("pdh.dll", CharSet = CharSet.Unicode)] internal static extern uint PdhAddEnglishCounter(IntPtr q, string path, IntPtr user, out IntPtr c);
  [DllImport("pdh.dll")] internal static extern uint PdhCollectQueryData(IntPtr q);
  [DllImport("pdh.dll")] internal static extern uint PdhCloseQuery(IntPtr q);
  [StructLayout(LayoutKind.Sequential)] internal struct Valor { public uint Estado; public double Numero; }
  [StructLayout(LayoutKind.Sequential)] internal struct Item { public IntPtr Nombre; public Valor Valor; }
  [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterValue(IntPtr c, uint fmt, IntPtr tipo, out Valor v);
  [DllImport("pdh.dll", CharSet = CharSet.Unicode)] internal static extern uint PdhGetFormattedCounterArray(IntPtr c, uint fmt, ref uint tam, out uint n, IntPtr buf);

  IntPtr consulta, disco, gpu;
  long idle0, total0, red0 = -1;
  readonly Stopwatch reloj = Stopwatch.StartNew();
  double tiempo0;
  Dictionary<int, double> cpu0 = new Dictionary<int, double>();

  public Monitor() {
    if (PdhOpenQuery(null, IntPtr.Zero, out consulta) != 0) return;
    if (PdhAddEnglishCounter(consulta, @"\PhysicalDisk(_Total)\Disk Bytes/sec", IntPtr.Zero, out disco) != 0) disco = IntPtr.Zero;
    if (PdhAddEnglishCounter(consulta, @"\GPU Engine(*engtype_3D)\Utilization Percentage", IntPtr.Zero, out gpu) != 0) gpu = IntPtr.Zero;
    PdhCollectQueryData(consulta);
    Leer(false);
  }
  public void Dispose() { if (consulta != IntPtr.Zero) PdhCloseQuery(consulta); consulta = IntPtr.Zero; }

  public static void Memoria(out long total, out long libre) {
    var b = new ulong[8];
    b[0] = 64;
    if (!GlobalMemoryStatusEx(b)) b[1] = b[2] = 0;
    total = (long)b[1];
    libre = (long)b[2];
  }
  double? Gpu() {
    if (gpu == IntPtr.Zero) return null;
    uint tam = 0, n;
    PdhGetFormattedCounterArray(gpu, 0x200, ref tam, out n, IntPtr.Zero);
    if (tam == 0) return null;
    var buf = Marshal.AllocHGlobal((int)tam);
    try {
      if (PdhGetFormattedCounterArray(gpu, 0x200, ref tam, out n, buf) != 0 || n == 0) return null;
      double suma = 0;
      for (int i = 0; i < n; i++) {
        var item = (Item)Marshal.PtrToStructure(buf + i * Marshal.SizeOf(typeof(Item)), typeof(Item));
        if (item.Valor.Estado <= 1) suma += item.Valor.Numero;
      }
      return Math.Min(100, suma);
    } finally { Marshal.FreeHGlobal(buf); }
  }

  // Solo el procesador y, si se pide, quién lo gasta. Para mirar a menudo: lo demás (red, disco, gráfica, sensores) cuesta más.
  public Muestra Rapida(bool conProcesos) {
    var m = new Muestra();
    Cpu(m);
    double ahora = reloj.Elapsed.TotalSeconds, delta = ahora - tiempo0;
    tiempo0 = ahora;
    if (conProcesos) m.Procesos = Procesos(delta);
    return m;
  }
  void Cpu(Muestra m) {
    long i, k, u;
    GetSystemTimes(out i, out k, out u);
    long d = k + u - total0;
    if (total0 != 0 && d > 0) m.Cpu = Math.Max(0, 100.0 * (d - (i - idle0)) / d);
    idle0 = i;
    total0 = k + u;
  }
  public Muestra Leer(bool conProcesos) {
    var m = new Muestra();
    Cpu(m);
    Memoria(out m.RamTotal, out m.RamLibre);
    double ahora = reloj.Elapsed.TotalSeconds, delta = ahora - tiempo0;
    tiempo0 = ahora;
    long red = 0;
    foreach (var n in NetworkInterface.GetAllNetworkInterfaces()
      .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)) {
      var s = n.GetIPStatistics();
      red += s.BytesReceived + s.BytesSent;
    }
    if (red0 >= 0 && delta > 0 && red >= red0) m.Red = (red - red0) / delta;
    red0 = red;
    if (consulta != IntPtr.Zero && PdhCollectQueryData(consulta) == 0) {
      Valor v;
      if (disco != IntPtr.Zero && PdhGetFormattedCounterValue(disco, 0x200, IntPtr.Zero, out v) == 0 && v.Estado <= 1) m.Disco = v.Numero;
      m.Gpu = Gpu();
    }
    using (var yo = Process.GetCurrentProcess()) m.Propio = yo.WorkingSet64;
    if (conProcesos) { m.Procesos = Procesos(delta); m.Sondas = Calor.Sondas(); }
    return m;
  }
  List<Tuple<string, double, long>> Procesos(double delta) {
    var ahora = new Dictionary<int, double>();
    var l = new List<Tuple<string, double, long>>();
    foreach (var p in Process.GetProcesses())
      using (p) {
        if (p.Id == 0) continue;
        double cpu = 0;
        try {
          ahora[p.Id] = p.TotalProcessorTime.TotalSeconds;
          double antes;
          if (delta > 0 && cpu0.TryGetValue(p.Id, out antes))
            cpu = Math.Max(0, ahora[p.Id] - antes) * 100 / delta / Environment.ProcessorCount;
        } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
        l.Add(Tuple.Create(p.ProcessName, cpu, p.WorkingSet64));
      }
    cpu0 = ahora;
    return l.GroupBy(x => x.Item1).Select(g => Tuple.Create(g.Key, g.Sum(x => x.Item2), g.Sum(x => x.Item3))).ToList();
  }

  public static string Tasa(double? b) {
    if (b == null) return "no disponible";
    return b >= 1048576 ? (b.Value / 1048576).ToString("0.0") + " MB/s" : (b.Value / 1024).ToString("0.0") + " KB/s";
  }
  public static string Pct(double? v) { return v == null ? "no disponible" : v.Value.ToString("0") + " %"; }
  public static string GB(long b) { return (b / 1073741824.0).ToString("0.00") + " GB"; }
}

static class Medicion {
  public static string Carpeta { get { return Entorno.Ruta("informes"); } }
  // Foto del equipo: procesos, RAM libre y tiempo de arranque de Horizonte.
  public static string Guardar(string etiqueta, double arranqueMs) {
    long total, libre;
    Monitor.Memoria(out total, out libre);
    var procesos = Process.GetProcesses();
    int n = procesos.Length;
    foreach (var p in procesos) p.Dispose();
    Directory.CreateDirectory(Carpeta);
    var csv = Path.Combine(Carpeta, "mediciones.csv");
    if (!File.Exists(csv)) File.WriteAllText(csv, "fecha;etiqueta;procesos;ram_en_uso_MB;arranque_horizonte_ms\r\n");
    var fila = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + ";" + etiqueta.Replace(';', ',') + ";" + n + ";" +
      ((total - libre) >> 20) + ";" + arranqueMs.ToString("0");
    File.AppendAllText(csv, fila + "\r\n");
    return fila;
  }
  // Las últimas, lo más nuevo arriba. El archivo entero queda en la carpeta de informes.
  public static string Leer() {
    var csv = Path.Combine(Carpeta, "mediciones.csv");
    var l = (File.Exists(csv) ? File.ReadAllLines(csv) : new string[0]).Skip(1).Select(x => x.Split(';')).Where(x => x.Length == 5).Reverse().Take(6).ToList();
    return l.Count == 0 ? "Todavía no hay mediciones." : String.Join("\n", l.Select(x => x[0].Substring(0, Math.Min(16, x[0].Length)) + " · " + x[1] + " · " + x[2] + " procesos, " + x[3] + " MB de memoria en uso"));
  }
}
