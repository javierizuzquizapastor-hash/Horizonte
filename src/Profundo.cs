// Análisis a fondo: mide un rato, busca qué pieza llega antes a su límite, qué gasta de fondo y qué merecería la pena cambiar.
// Solo mira. Las conclusiones salen de las medidas con reglas fijas, no del modelo de IA.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Una medida de un segundo. null = Windows no lo da en este equipo.
sealed class Toma {
  public double? Cpu, Nucleo, Velocidad, Gpu, Paginas, DiscoMs, DiscoUso, Interrupciones, Vram;   // Velocidad: % de la de fábrica. Vram: bytes en uso
  public string Quien;     // el programa que más procesador gasta
  public double Libre;                                                                            // parte de la memoria sin usar, de 0 a 1
}
sealed class DeFondo { public string Nombre; public double Cpu; public long Memoria; }
sealed class Analisis_ {
  public DateTime Cuando;
  public string Cuello = "";
  public double Cpu, Memoria, Gpu, Fondo;   // medias, en %
}

sealed class Contadores : IDisposable {
  IntPtr consulta;
  readonly Dictionary<string, IntPtr> todos = new Dictionary<string, IntPtr>();
  public Contadores(params string[] rutas) {
    if (Monitor.PdhOpenQuery(null, IntPtr.Zero, out consulta) != 0) return;
    IntPtr c;
    foreach (var r in rutas) if (Monitor.PdhAddEnglishCounter(consulta, r, IntPtr.Zero, out c) == 0) todos[r] = c;
    Monitor.PdhCollectQueryData(consulta);
  }
  public void Leer() { Monitor.PdhCollectQueryData(consulta); }
  // Todas las copias de un contador (un valor por núcleo, por disco…); vacío si no hay.
  public List<KeyValuePair<string, double>> Valores(string ruta) {
    var l = new List<KeyValuePair<string, double>>();
    IntPtr c;
    uint tam = 0, n;
    if (!todos.TryGetValue(ruta, out c)) return l;
    Monitor.PdhGetFormattedCounterArray(c, 0x200, ref tam, out n, IntPtr.Zero);
    if (tam == 0) return l;
    var buf = Marshal.AllocHGlobal((int)tam);
    try {
      if (Monitor.PdhGetFormattedCounterArray(c, 0x200, ref tam, out n, buf) != 0) return l;
      for (int i = 0; i < n; i++) {
        var x = (Monitor.Item)Marshal.PtrToStructure(buf + i * Marshal.SizeOf(typeof(Monitor.Item)), typeof(Monitor.Item));
        if (x.Valor.Estado <= 1) l.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(x.Nombre), x.Valor.Numero));
      }
    } finally { Marshal.FreeHGlobal(buf); }
    return l;
  }
  public double? Valor(string ruta) { var l = Valores(ruta); return l.Count == 0 ? (double?)null : l[0].Value; }
  public void Dispose() { if (consulta != IntPtr.Zero) Monitor.PdhCloseQuery(consulta); consulta = IntPtr.Zero; }
}

static class Profundo {
  const string Nucleos = @"\Processor(*)\% Processor Time", Veloz = @"\Processor Information(_Total)\% Processor Performance", Pag = @"\Memory\Pages Input/sec",
    Tarda = @"\PhysicalDisk(_Total)\Avg. Disk sec/Transfer", Quieto = @"\PhysicalDisk(_Total)\% Idle Time", Dpc = @"\Processor(_Total)\% DPC Time", Inter = @"\Processor(_Total)\% Interrupt Time", MemGpu = @"\GPU Adapter Memory(*)\Dedicated Usage";
  static string Fichero { get { return Entorno.Ruta("analisis.json"); } }
  static int andando;
  static volatile bool parar;
  public static bool Andando { get { return andando != 0; } }
  public static void Parar() { parar = true; }
  public static Contestacion Ultimo;
  public static List<Punto> Limites = new List<Punto>();   // lo último encontrado, para las recomendaciones generales
  static DateTime medido;

  // ---------- medir ----------
  // Windows va cambiando un hilo de núcleo, así que mirar los núcleos no basta: se mira el hilo que más trabaja del programa que más gasta.
  static Dictionary<int, double> hilos = new Dictionary<int, double>();
  static double? Hilo(string programa, double segundos) {
    var ahora = new Dictionary<int, double>();
    if (programa != null)
      foreach (var p in System.Diagnostics.Process.GetProcessesByName(programa))
        using (p)
          try { foreach (System.Diagnostics.ProcessThread h in p.Threads) try { ahora[h.Id] = h.TotalProcessorTime.TotalSeconds; } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
          catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }   // algunos juegos no se dejan mirar
    var comunes = ahora.Where(h => hilos.ContainsKey(h.Key)).Select(h => (h.Value - hilos[h.Key]) * 100 / segundos).ToList();
    hilos = ahora;
    return comunes.Count == 0 ? (double?)null : Math.Min(100, comunes.Max());
  }
  static List<Toma> Medir(int segundos, Action<string> decir, List<DeFondo> fondo) {
    var tomas = new List<Toma>();
    var suma = new Dictionary<string, DeFondo>();
    int fotos = 0;
    using (var m = new Monitor())
    using (var procesos = new Monitor())
    using (var c = new Contadores(Nucleos, Veloz, Pag, Tarda, Quieto, Dpc, Inter, MemGpu)) {
      procesos.Leer(true);
      string fuerte = null;
      var reloj = System.Diagnostics.Stopwatch.StartNew();
      double antes = 0;
      for (int i = 1; i <= segundos && !parar; i++) {
        Thread.Sleep(1000);
        c.Leer();
        var x = m.Leer(false);
        var nucleos = c.Valores(Nucleos).Where(n => n.Key != "_Total").ToList();
        var quieto = c.Valor(Quieto); var tarda = c.Valor(Tarda); var dpc = c.Valor(Dpc); var vram = c.Valores(MemGpu);
        var hilo = Hilo(fuerte, Math.Max(0.1, reloj.Elapsed.TotalSeconds - antes));
        antes = reloj.Elapsed.TotalSeconds;
        tomas.Add(new Toma { Quien = fuerte, Cpu = x.Cpu, Gpu = x.Gpu, Libre = x.RamTotal == 0 ? 1 : (double)x.RamLibre / x.RamTotal, Nucleo = nucleos.Count == 0 ? hilo : Math.Max(hilo ?? 0, nucleos.Max(n => n.Value)), Velocidad = c.Valor(Veloz), Paginas = c.Valor(Pag),
          DiscoMs = tarda * 1000, DiscoUso = quieto == null ? (double?)null : Math.Max(0, 100 - quieto.Value), Interrupciones = dpc + (c.Valor(Inter) ?? 0), Vram = vram.Count == 0 ? (double?)null : vram.Max(v => v.Value) });
        // Mirar todos los programas cuesta: cada cinco segundos basta para la media.
        if (i == 2 || i % 5 == 0 || i == segundos) {
          fotos++;
          var hay = procesos.Leer(true).Procesos;
          var mas = hay.Where(p => p.Item1 != "Horizonte").OrderByDescending(p => p.Item2).First();
          fuerte = mas.Item2 * Environment.ProcessorCount > 50 ? mas.Item1 : null;   // medio núcleo por lo menos
          foreach (var p in hay) {
            DeFondo f;
            if (!suma.TryGetValue(p.Item1, out f)) suma[p.Item1] = f = new DeFondo { Nombre = p.Item1 };
            f.Cpu += p.Item2; f.Memoria = Math.Max(f.Memoria, p.Item3);
          }
        }
        if (decir != null) decir("Midiendo… quedan " + (segundos - i) + " segundos.");
      }
    }
    foreach (var f in suma.Values) f.Cpu /= Math.Max(1, fotos);
    fondo.AddRange(suma.Values);
    return tomas;
  }

  // ---------- deducir ----------
  static double Parte(List<Toma> t, Func<Toma, bool> si) { return t.Count == 0 ? 0 : (double)t.Count(si) / t.Count; }
  static double Media(IEnumerable<double?> l) { return l.Average() ?? 0; }
  // Qué pieza llega a su límite, de lo que más frena a lo que menos. Vacío si ninguna ha llegado. En Orden va el nombre de la pieza.
  public static List<Punto> Cuellos(List<Toma> t, Ficha f) {
    var l = new List<Punto>();
    Action<string, int, string> hay = (pieza, estado, texto) => l.Add(new Punto { Orden = pieza, Estado = estado, Texto = texto });
    var sinMemoria = Parte(t, x => x.Libre < 0.10 || x.Libre < 0.20 && x.Paginas > 500);
    if (sinMemoria > 0.25) hay("memoria", 2, "La memoria. Ha estado casi llena el " + Cien(sinMemoria) + " del tiempo; Windows tira entonces del disco, que es muchísimo más lento, y se notan parones.");
    // Con trabajo de verdad y por debajo de su velocidad de fábrica: calor, batería o ahorro.
    var cargado = t.Where(x => x.Cpu >= 50 && x.Velocidad != null).Select(x => x.Velocidad.Value).OrderBy(x => x).ToList();
    if (!f.Virtual && cargado.Count >= 5 && cargado[cargado.Count / 2] < 75) hay("frenado", 2, "El procesador se frena solo: cuando hay trabajo va al " + cargado[cargado.Count / 2].ToString("0") + " % de su velocidad normal. Suele ser calor, la batería o el ahorro de energía.");
    var disco = Parte(t, x => x.DiscoUso > 60 && x.DiscoMs > (f.WindowsEnHdd ? 40 : 20));
    if (disco > 0.25) hay("disco", 2, "El disco. Ha hecho esperar a los programas el " + Cien(disco) + " del tiempo.");
    var quien = t.Where(x => x.Quien != null).GroupBy(x => x.Quien).OrderByDescending(g => g.Count()).Select(g => Diagnostico.Quien(g.Key)).FirstOrDefault();
    var cpu = Parte(t, x => x.Cpu >= 85);
    if (cpu > 0.3) hay("procesador", 2, "El procesador. Ha estado al límite, con todos sus núcleos, el " + Cien(cpu) + " del tiempo." + (quien == null ? "" : " Lo que más gasta es " + quien + "."));
    else {
      var uno = Parte(t, x => x.Nucleo >= 90 && x.Cpu < 70 && (x.Gpu ?? 0) < 85);
      if (uno > 0.5) hay("nucleo", 1, "Un solo núcleo del procesador. Va al máximo el " + Cien(uno) + " del tiempo mientras los demás esperan: " + (quien ?? "el programa que usas") + " no sabe repartir el trabajo.");
    }
    var vram = f.VramGB < 1 ? 0 : Parte(t, x => x.Vram > f.VramGB * 0.93 * (1L << 30));
    if (vram > 0.3) hay("vram", 2, "La memoria de la gráfica. Está llena, y eso da tirones en los juegos. Bajar la calidad de las texturas lo arregla.");
    var gpu = Parte(t, x => x.Gpu >= 92);
    if (gpu > 0.4) hay("grafica", 1, "La gráfica. Va a tope el " + Cien(gpu) + " del tiempo. En un juego es lo normal: quiere decir que nada la está frenando.");
    var inter = Parte(t, x => x.Interrupciones > 8);
    if (inter > 0.3) hay("controlador", 1, "Un controlador. Windows pierde demasiado tiempo atendiendo a algún dispositivo; suele dar chasquidos en el sonido y microparones.");
    return l;
  }
  static string Cien(double x) { return (x * 100).ToString("0") + " %"; }
  // Qué pieza cambiar (o no) según lo medido. Lo que se arregla sin comprar nada se dice primero.
  public static List<Punto> Consejos(List<Punto> cuellos, Ficha f, string ampliar) {
    var l = new List<Punto>();
    Action<string, string, string> di = (texto, boton, orden) => l.Add(new Punto { Estado = 1, Texto = texto, Boton = boton, Orden = orden });
    Func<string, bool> hay = p => cuellos.Any(c => c.Orden == p);
    if (hay("frenado")) di("Antes de comprar nada: limpia el polvo de los ventiladores, enchúfalo a la corriente y mira la temperatura.", "Ver la temperatura", "hacer:temperatura");
    if (hay("controlador")) di("Actualiza los controladores de red, sonido y gráfica. No hace falta cambiar ninguna pieza.", "Buscar controladores", "ms-settings:windowsupdate-optionalupdates");
    if (f.Virtual && cuellos.Count == 0) return l;
    if (f.Virtual) { di("Esto es una máquina virtual: sus piezas se cambian en el programa que la hace funcionar, dándole más memoria o más núcleos.", null, null); return l; }
    if (hay("memoria")) di("Memoria: es lo que más notarías. " + ampliar, null, null);
    if (hay("disco")) di(f.WindowsEnHdd ? "Disco: pasa Windows a un SSD. Es el cambio que más se nota." : "Disco: ya es rápido, así que mira antes qué programa lo usa tanto. Si pasa siempre, comprueba su salud.", null, null);
    if (hay("procesador")) di("Procesador: uno con más núcleos ayudaría. Mira primero qué modelos admite tu placa, para no cambiarla también.", null, null);
    if (hay("nucleo")) di("Procesador: más núcleos no te servirían aquí; haría falta uno más moderno, con núcleos más rápidos.", null, null);
    if (hay("grafica") || hay("vram")) di("Gráfica: para más fotogramas o más calidad, es la pieza que cambiar. Gratis: baja sombras, texturas o resolución.", null, null);
    return l;
  }
  // Lo que gasta sin que se esté usando: ni lo que hay delante ni lo que es de Windows.
  public static List<DeFondo> Fondo(IEnumerable<DeFondo> todos, ICollection<string> conVentana, Func<string, bool> propio) {
    return todos.Where(p => !conVentana.Contains(p.Nombre) && !propio(p.Nombre) && (p.Cpu >= 1 || p.Memoria > 150L << 20)).OrderByDescending(p => p.Cpu * 20 + p.Memoria / 1048576.0 / 50).ToList();
  }
  // Servicios de otros programas que Windows arranca siempre.
  static List<string> Servicios() {
    var l = new List<string>();
    try {
      using (var q = new ManagementObjectSearcher("SELECT DisplayName,PathName FROM Win32_Service WHERE StartMode='Auto' AND State='Running'"))
      using (var r = q.Get())
        foreach (ManagementObject o in r) using (o) if (!Regex.IsMatch(Convert.ToString(o["PathName"]), @"\\Windows\\|\\Windows Defender|\\Microsoft\\Edge", RegexOptions.IgnoreCase)) l.Add(Convert.ToString(o["DisplayName"]));
    } catch (ManagementException ex) { Registro.Anotar("Servicios: " + ex.Message); }
    return l;
  }
  public static string Comparar(Analisis_ antes, Analisis_ hoy) {
    if (antes == null) return "";
    Func<string, double, double, string> va = (que, a, h) => Math.Abs(a - h) < 3 ? null : que + " " + a.ToString("0") + " → " + h.ToString("0") + " %";
    var l = new[] { va("procesador", antes.Cpu, hoy.Cpu), va("memoria", antes.Memoria, hoy.Memoria), va("programas de fondo", antes.Fondo, hoy.Fondo) }.Where(x => x != null).ToList();
    return "\n\nDesde el análisis del " + antes.Cuando.ToString("d 'de' MMMM, H:mm", new System.Globalization.CultureInfo("es-ES")) + ": " + (l.Count == 0 ? "parecido." : String.Join(", ", l) + ". Depende también de lo que tuvieras abierto.");
  }

  // ---------- contarlo ----------
  public static Contestacion Hacer(int segundos, Action<string> decir = null) {
    if (Interlocked.Exchange(ref andando, 1) != 0) return "Ya estoy haciendo un análisis. Espera a que termine.";
    try {
      parar = false;
      var procesos = new List<DeFondo>();
      var tomas = Medir(segundos, decir, procesos);
      if (tomas.Count < 5) return "Lo has parado antes de que pudiera medir nada.";
      if (decir != null) decir("Sacando conclusiones…");
      var f = Diagnostico.Leer();
      var cuellos = Cuellos(tomas, f);
      var piezas = Consejos(cuellos, f, cuellos.Any(c => c.Orden == "memoria") ? Equipo_.AmpliarEste(f) : "");
      var fondo = Fondo(procesos, Freno.ConVentana(), n => Consejero.Propio(n) || n == "Horizonte" || n == "llama-completion" || Regex.IsMatch(n, "^(Idle|StartMenuExperienceHost|ShellExperienceHost|RuntimeBroker|WmiPrvSE|dllhost|conhost|backgroundTaskHost)$"));
      var inicio = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte" && p.Nombre != "SecurityHealth").ToList();
      var servicios = Servicios();
      var hoy = new Analisis_ { Cuando = DateTime.Now, Cuello = String.Join(",", cuellos.Select(c => c.Orden)), Cpu = Media(tomas.Select(x => x.Cpu)), Gpu = Media(tomas.Select(x => x.Gpu)), Memoria = 100 - 100 * tomas.Average(x => x.Libre), Fondo = fondo.Sum(p => p.Cpu) };

      var r = new Contestacion();
      var t = "He medido durante " + (tomas.Count >= 120 ? tomas.Count / 60 + " minutos" : tomas.Count + " segundos") + ". De media: procesador " + Monitor.Pct(hoy.Cpu) + ", memoria " + Monitor.Pct(hoy.Memoria) + (tomas.Any(x => x.Gpu != null) ? ", gráfica " + Monitor.Pct(hoy.Gpu) : "") + ".";
      t += "\n\nLO QUE FRENA\n" + (cuellos.Count == 0 ? "✓ Ninguna pieza ha llegado a su límite mientras medía. Si algo te va lento, repítelo mientras lo usas." : String.Join("\n", cuellos.Select(c => "• " + c.Texto)));
      t += "\n\nEN SEGUNDO PLANO\n" + (fondo.Count == 0 ? "✓ Nada de fondo gasta de más." : String.Join("\n", fondo.Take(5).Select(p => "• " + Diagnostico.Quien(p.Nombre) + ": " + (p.Cpu >= 0.5 ? p.Cpu.ToString("0.#") + " % del procesador y " : "") + Espacio.Tam(p.Memoria))));
      if (inicio.Count > 0) t += "\n• Se abren solos al encender: " + String.Join(", ", inicio.Take(5).Select(p => p.Visible)) + (inicio.Count > 5 ? " y " + (inicio.Count - 5) + " más" : "") + ".";
      if (servicios.Count > 0) t += "\n• " + (servicios.Count == 1 ? "Un servicio de otro programa está" : servicios.Count + " servicios de otros programas están") + " siempre en marcha: " + String.Join(", ", servicios.Take(4)) + (servicios.Count > 4 ? "…" : ".");
      t += "\n\nPIEZAS\n" + (piezas.Count == 0 ? "✓ Por lo que he medido, no cambiaría ninguna." : String.Join("\n", piezas.Select(p => "• " + p.Texto)));
      // Lo que ya se sabe del equipo sin medir (memoria por debajo de su velocidad, controlador viejo…), sin repetir la pieza de arriba.
      var fijos = Diagnostico.Puntos(f).Where(x => x.Estado > 0 && !(f.WindowsEnHdd && x.Texto.Contains("SSD") && piezas.Any(p => p.Texto.Contains("SSD")))).ToList();
      if (fijos.Count > 0) t += "\n\nPARA REVISAR\n" + String.Join("\n", fijos.Select(x => "• " + x.Texto));
      var hechos = Guardado.Leer<List<Analisis_>>(Fichero);
      r.Texto = t + Comparar(hechos.LastOrDefault(), hoy);
      hechos.Add(hoy);
      Guardado.Escribir(Fichero, hechos.Skip(Math.Max(0, hechos.Count - 30)).ToList());

      r.Con("Optimizar lo de fondo", "hacer:optimizar");
      foreach (var p in inicio.Where(p => fondo.Any(x => x.Nombre.Equals(ProgramaInicio.Proceso(p.Orden), StringComparison.OrdinalIgnoreCase))).Take(2)) r.Con("Que no se abra " + p.Visible, "hacer:inicio-no|" + p.Nombre);
      if (inicio.Count > 2) r.Con("Elegir qué se abre al encender", "hacer:inicio");
      foreach (var x in piezas.Concat(fijos).Where(x => x.Boton != null).GroupBy(x => x.Orden).Select(g => g.First())) r.Con(x.Boton, x.Orden);
      if (servicios.Count > 5) r.Con("Ver los servicios", "services.msc");
      if (segundos < 120) r.Con("Medir 5 minutos mientras lo uso", "hacer:a-fondo-largo");
      Limites = cuellos.Select(c => new Punto { Estado = c.Estado, Texto = "Cuello de botella medido: " + c.Texto }).ToList(); medido = DateTime.Now;
      return Ultimo = r;
    } finally { andando = 0; }
  }
  public static List<Punto> Recientes() { return (DateTime.Now - medido).TotalHours < 24 ? Limites : new List<Punto>(); }
  // Para medir jugando o trabajando: sigue de fondo y lo cuenta al acabar.
  public static string Largo(Action<Contestacion> alAcabar) {
    if (Andando) return "Ya estoy haciendo un análisis. Espera a que termine.";
    var hilo = System.Windows.Application.Current.Dispatcher;
    Task.Run(() => {
      Contestacion r;
      try { r = Hacer(300); } catch (Exception ex) { Registro.Anotar(ex.ToString()); r = "No he podido terminar el análisis: " + ex.Message; }
      hilo.BeginInvoke((Action)(() => alAcabar(r)));
    });
    return "Empiezo a medir. Usa ahora lo que te va lento, o ponte a jugar. En 5 minutos te cuento qué lo frena.";
  }
}
