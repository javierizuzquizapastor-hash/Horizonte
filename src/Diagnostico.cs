// Los componentes, el rendimiento y las aplicaciones de este equipo, medidos en el momento, y lo que se deduce de ellos.
// Leer no cambia nada y estos datos no salen del equipo.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;

sealed class Ficha {
  public string Cpu = "", Pantalla = "";
  public int Nucleos, Hilos, Hz, HzMax, RamModulos, RamMhz, RamMhzMax;
  public double RamGB, VramGB;
  public bool Portatil, Virtual;
  public List<string> Graficas = new List<string>();
  public DateTime? Controlador;                                            // fecha del controlador de la gráfica
  public List<Tuple<string, string>> Discos = new List<Tuple<string, string>>();   // nombre, tipo («SSD», «HDD», «»)
  public bool WindowsEnHdd;
  public List<string> Averias = new List<string>();                        // dispositivos que Windows da por estropeados
  public List<Tuple<string, int>> Caidas = new List<Tuple<string, int>>(); // programas que se han cerrado solos y veces
  public int Apagones;                                                     // apagados de golpe en dos semanas
}

static class Diagnostico {
  static Ficha guardada;
  static DateTime leida;
  static readonly object turno = new object();
  public static Ficha Leer() {
    lock (turno) {
      if (guardada != null && (DateTime.Now - leida).TotalMinutes < 30) return guardada;
      var f = new Ficha { RamGB = IA.RamGB(), VramGB = IA.VramGB() ?? 0, Pantalla = Pantalla.Actual(), Hz = Pantalla.Hercios(), HzMax = Pantalla.HerciosMax() };
      // Lo que un equipo no deje leer se queda en blanco: no se inventa.
      Action<string, string, Action<ManagementObject>> wmi = (espacio, consulta, usar) => {
        try {
          using (var q = new ManagementObjectSearcher(espacio, consulta))
          using (var r = q.Get()) foreach (ManagementObject o in r) using (o) usar(o);
        } catch (Exception ex) { Registro.Anotar("Diagnóstico, " + consulta + ": " + ex.Message); }
      };
      const string cim = @"root\cimv2";
      Func<object, int> n = x => x == null ? 0 : (int)Math.Min(int.MaxValue, Convert.ToInt64(x));
      wmi(cim, "SELECT Name,NumberOfCores,NumberOfLogicalProcessors FROM Win32_Processor", o => { f.Cpu = Convert.ToString(o["Name"]).Trim(); f.Nucleos += n(o["NumberOfCores"]); f.Hilos += n(o["NumberOfLogicalProcessors"]); });
      wmi(cim, "SELECT Speed,ConfiguredClockSpeed FROM Win32_PhysicalMemory", o => { f.RamModulos++; f.RamMhzMax = Math.Max(f.RamMhzMax, n(o["Speed"])); f.RamMhz = Math.Max(f.RamMhz, n(o["ConfiguredClockSpeed"])); });
      wmi(cim, "SELECT Name,DriverDate FROM Win32_VideoController", o => {
        var nombre = Convert.ToString(o["Name"]);
        f.Graficas.Add(nombre);
        // Los controladores propios de Windows llevan siempre fecha de 2006: no dice nada.
        if (o["DriverDate"] != null) { var d = ManagementDateTimeConverter.ToDateTime(o["DriverDate"].ToString()); if (d.Year > 2010 && (f.Controlador == null || d < f.Controlador)) f.Controlador = d; }
      });
      wmi(cim, "SELECT Manufacturer,Model FROM Win32_ComputerSystem", o => f.Virtual = Regex.IsMatch(o["Manufacturer"] + " " + o["Model"], "Virtual|VMware|QEMU|KVM", RegexOptions.IgnoreCase));
      wmi(cim, "SELECT Name FROM Win32_Battery", o => f.Portatil = true);
      wmi(cim, "SELECT Name,ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode<>0 AND ConfigManagerErrorCode<>22 AND ConfigManagerErrorCode<>45", o => f.Averias.Add(Convert.ToString(o["Name"] ?? "un dispositivo sin nombre")));
      var deWindows = "";
      wmi(@"root\Microsoft\Windows\Storage", "SELECT DiskNumber FROM MSFT_Partition WHERE DriveLetter='" + Environment.SystemDirectory[0] + "'", o => deWindows = Convert.ToString(o["DiskNumber"]));
      wmi(@"root\Microsoft\Windows\Storage", "SELECT DeviceId,FriendlyName,MediaType,BusType FROM MSFT_PhysicalDisk", o => {
        int tipo = n(o["MediaType"]);
        f.Discos.Add(Tuple.Create(Convert.ToString(o["FriendlyName"]).Trim(), tipo == 3 ? "HDD" : n(o["BusType"]) == 17 ? "SSD NVMe" : tipo == 4 ? "SSD" : ""));
        if (tipo == 3 && Convert.ToString(o["DeviceId"]) == deWindows) f.WindowsEnHdd = true;
      });
      const string rato = "TimeCreated[timediff(@SystemTime)<=1209600000]";   // dos semanas
      Action<string, string, Action<EventRecord>> sucesos = (registro, filtro, usar) => {
        try {
          using (var l = new EventLogReader(new EventLogQuery(registro, PathType.LogName, filtro)))
            for (int i = 0; i < 200; i++) using (var e = l.ReadEvent()) { if (e == null) break; usar(e); }
        } catch (Exception ex) { Registro.Anotar("Diagnóstico, sucesos: " + ex.Message); }
      };
      var caidas = new List<string>();
      sucesos("Application", "*[System[Provider[@Name='Application Error'] and " + rato + "]]", e => { if (e.Properties.Count > 0) caidas.Add(Path.GetFileNameWithoutExtension(Convert.ToString(e.Properties[0].Value))); });
      f.Caidas = caidas.Where(c => c != "Horizonte").GroupBy(c => c).Select(g => Tuple.Create(g.Key, g.Count())).OrderByDescending(c => c.Item2).ToList();
      sucesos("System", "*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and " + rato + "]]", e => f.Apagones++);
      guardada = f; leida = DateTime.Now;
      return f;
    }
  }
  public static void Olvidar() { lock (turno) guardada = null; }

  static Punto P(int estado, string texto, string boton = null, string orden = null) { return new Punto { Estado = estado, Texto = texto, Boton = boton, Orden = orden }; }
  static readonly Dictionary<string, string> Conocidos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { { "svchost", "servicios de Windows" }, { "Memory Compression", "memoria comprimida de Windows" }, { "MsMpEng", "antivirus de Windows" }, { "explorer", "Explorador de archivos" },
    { "WidgetBoard", "los widgets de Windows" }, { "Widgets", "los widgets de Windows" }, { "dwm", "ventanas de Windows" }, { "msedge", "Microsoft Edge" }, { "msedgewebview2", "páginas web dentro de programas" }, { "chrome", "Google Chrome" }, { "SearchHost", "búsqueda de Windows" }, { "SearchIndexer", "índice de búsqueda de Windows" }, { "powershell", "PowerShell" } };
  public static string Quien(string proceso) { string n; return Conocidos.TryGetValue(proceso, out n) ? n : proceso; }
  // Lo que se deduce de los componentes. Solo lo que se puede asegurar con lo leído.
  public static List<Punto> Puntos(Ficha f) {
    var l = new List<Punto>();
    if (f.WindowsEnHdd) l.Add(P(1, "Windows está en un disco duro de los antiguos. Pasarlo a un SSD es, con diferencia, lo que más se notaría en este equipo."));
    if (f.RamGB > 0 && f.RamGB < 7) l.Add(P(1, "Tienes " + f.RamGB.ToString("0") + " GB de memoria, que hoy se queda corta. Con 16 GB iría mucho más suelto."));
    if (!f.Virtual && f.RamModulos == 1 && f.RamGB >= 7) l.Add(P(1, "La memoria está en una sola pieza. Con dos iguales el procesador la usa por dos caminos a la vez, y en juegos se nota."));
    if (f.RamMhz > 0 && f.RamMhzMax > f.RamMhz * 1.1) l.Add(P(1, "Tu memoria puede ir a " + f.RamMhzMax + " MHz y va a " + f.RamMhz + ". Se activa en la BIOS, en la opción XMP, EXPO o DOCP. Mira antes el manual de la placa."));
    if (f.HzMax > f.Hz + 5 && f.Hz > 1) l.Add(P(1, "Tu pantalla puede ir a " + f.HzMax + " Hz y está a " + f.Hz + ". A más, todo se mueve más suave.", "Ponerla a " + f.HzMax + " Hz", "hacer:hercios"));
    if (f.Controlador != null && (DateTime.Now - f.Controlador.Value).TotalDays > 400) l.Add(P(1, "El controlador de la gráfica es de " + f.Controlador.Value.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("es-ES")) + ". Uno nuevo suele ir mejor en juegos.", "Buscar uno nuevo", "ms-settings:windowsupdate-optionalupdates"));
    if (f.Averias.Count > 0) l.Add(P(1, "Windows dice que " + (f.Averias.Count == 1 ? "esto no funciona bien: " : "estos dispositivos no funcionan bien: ") + String.Join(", ", f.Averias.Take(3)) + ".", "Ver los dispositivos", "devmgmt.msc"));
    foreach (var c in f.Caidas.Where(c => c.Item2 >= 3).Take(2)) l.Add(P(1, c.Item1 + " se ha cerrado solo " + c.Item2 + " veces en dos semanas. Actualizarlo o volver a instalarlo suele arreglarlo."));
    if (f.Apagones >= 2 && !f.Virtual) l.Add(P(2, "El equipo se ha apagado de golpe " + f.Apagones + " veces en dos semanas. Suele ser calor, la fuente de alimentación o la corriente."));
    if (l.Count == 0) l.Add(P(0, "No veo fallos en los componentes."));
    return l;
  }
  public static string Texto(Ficha f) {
    return "Procesador: " + f.Cpu + " (" + f.Nucleos + " núcleos)\nMemoria: " + f.RamGB.ToString("0") + " GB" + (f.RamMhz > 0 ? " a " + f.RamMhz + " MHz" : "") + (f.RamModulos > 0 && !f.Virtual ? ", en " + f.RamModulos + (f.RamModulos == 1 ? " pieza" : " piezas") : "") +
      "\nGráfica: " + String.Join(" y ", f.Graficas) + (f.VramGB >= 1 ? " (" + f.VramGB.ToString("0") + " GB)" : "") +
      "\nPantalla: " + f.Pantalla + (f.Hz > 1 ? " a " + f.Hz + " Hz" : "") + "\nDiscos: " + String.Join(", ", f.Discos.Select(d => d.Item1 + (d.Item2 == "" ? "" : " (" + d.Item2 + ")")));
  }

  // ---------- por qué va como va ----------
  // La causa principal primero. Cada una sale de una medida, no de una lista de consejos.
  public static List<Punto> Frenos(Muestra m, Ficha f, double discoLibre, int alInicio, bool ahorro) {
    var l = new List<Punto>();
    var uso = m.RamTotal == 0 ? 0 : 100.0 - 100.0 * m.RamLibre / m.RamTotal;
    var ram = m.Procesos.Where(p => p.Item1 != "Memory Compression").OrderByDescending(p => p.Item3).FirstOrDefault();
    var cpu = m.Procesos.Where(p => p.Item1 != "Horizonte").OrderByDescending(p => p.Item2).FirstOrDefault();
    if (uso > 85) l.Add(P(2, "Está casi sin memoria (" + uso.ToString("0") + " % en uso)" + (ram == null ? "." : "; lo que más ocupa es " + Quien(ram.Item1) + ", con " + Espacio.Tam(ram.Item3) + ".")));
    if (m.Cpu > 70) l.Add(P(2, "El procesador va al " + Monitor.Pct(m.Cpu) + (cpu != null && cpu.Item2 > 15 ? ", sobre todo por " + Quien(cpu.Item1) + " (" + cpu.Item2.ToString("0") + " %)." : ".")));
    if (m.Gpu > 85) l.Add(P(1, "La gráfica está al " + Monitor.Pct(m.Gpu) + "."));
    if (f.WindowsEnHdd && m.Disco > 20 << 20 || m.Disco > 300L << 20) l.Add(P(1, "El disco está trabajando mucho ahora mismo (" + Monitor.Tasa(m.Disco) + ")."));
    if (discoLibre < 0.08) l.Add(P(2, "El disco está casi lleno, y eso frena a Windows entero.", "Mirar qué ocupa", "hacer:temporales"));
    if (ahorro) l.Add(P(1, "Está puesto el ahorro de energía, que hace ir más despacio al procesador.", "Energía normal", "hacer:normal"));
    if (alInicio >= 5) l.Add(P(1, "Se abren " + alInicio + " programas solos al encender y se quedan de fondo.", "Elegir cuáles", "hacer:inicio"));
    if (uso > 65 && uso <= 85) l.Add(P(1, "La memoria va por el " + uso.ToString("0") + " %; todavía hay margen."));
    return l;
  }
  public static Muestra Medir(int ms) {
    using (var m = new Monitor()) { m.Leer(true); System.Threading.Thread.Sleep(ms); return m.Leer(true); }
  }
  public static List<Punto> Frenos(Muestra m) {
    var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory));
    return Frenos(m, Leer(), (double)d.AvailableFreeSpace / d.TotalSize, Arranque.Listar().Count(p => p.Activo && p.Nombre != "Horizonte" && p.Nombre != "SecurityHealth"), Energia.Actual() == Energia.Planes[2]);
  }
  public static Contestacion Rendimiento() {
    var m = Medir(2000);
    var frenos = Frenos(m);
    var ram = m.Procesos.Where(p => p.Item1 != "Memory Compression").OrderByDescending(p => p.Item3).Take(4).ToList();
    var cpu = m.Procesos.Where(p => p.Item2 >= 5 && p.Item1 != "Horizonte").OrderByDescending(p => p.Item2).Take(3).ToList();
    var uso = m.RamTotal == 0 ? 0 : 100 - 100 * m.RamLibre / m.RamTotal;
    var graves = frenos.Where(x => x.Estado == 2).ToList();
    var r = new Contestacion { Texto = (graves.Count > 0 ? "Esto es lo que lo frena:" : frenos.Count > 0 ? "Ahora mismo nada lo frena de verdad, pero he visto esto:" : "Ahora mismo nada lo está frenando.") +
      String.Concat(frenos.Select(x => "\n• " + x.Texto)) +
      "\n\nProcesador al " + Monitor.Pct(m.Cpu) + (cpu.Count == 0 ? "" : ": " + String.Join(", ", cpu.Select(p => Quien(p.Item1) + " (" + p.Item2.ToString("0") + " %)"))) + ". Memoria al " + uso + " %: " +
      String.Join(", ", ram.Select(p => Quien(p.Item1) + " (" + Espacio.Tam(p.Item3) + ")")) + "." };
    var con = Freno.ConVentana();
    foreach (var n in cpu.Select(p => p.Item1).Concat(ram.Select(p => p.Item1)).Distinct().Where(con.Contains).Take(2)) r.Con("Cerrar " + n, "hacer:cerrar|" + n);
    foreach (var x in frenos.Where(x => x.Boton != null)) r.Con(x.Boton, x.Orden);
    if (graves.Count > 0) r.Con("Acelerar el equipo", "hacer:acelerar");
    return Opinar(r);
  }
  static Contestacion Opinar(Contestacion r) { return r.Con("¿Tú qué harías?", "hacer:opinion"); }

  // Todo lo que se puede mejorar en este equipo, de lo que más se nota a lo que menos.
  public static List<Punto> Mejoras(Ficha f, List<Punto> frenos, InformeDisco d, int alInicio, long memoriaInicio) {
    var l = new List<Tuple<int, Punto>>();
    Action<int, Punto> mas = (peso, p) => l.Add(Tuple.Create(peso, p));
    foreach (var p in frenos.Where(x => x.Orden != "hacer:temporales" && x.Orden != "hacer:inicio" && !x.Texto.Contains("todavía hay margen"))) mas(p.Estado == 2 ? 90 : 50, p);
    foreach (var p in Puntos(f).Where(x => x.Estado > 0)) mas(p.Estado == 2 ? 95 : p.Texto.Contains("SSD") ? 85 : p.Texto.Contains("se queda corta") ? 80 : p.Orden == "hacer:hercios" ? 60 : 40, p);
    if (d != null && d.Total > 0) {
      var parte = (double)d.Libre / d.Total;
      if (parte < 0.15) mas(parte < 0.05 ? 92 : 70, P(1, "El disco está casi lleno: quedan " + Espacio.Tam(d.Libre) + ". " + (d.Seguro > 200L << 20 ? "Puedo quitar " + Espacio.Tam(d.Seguro) + " sin que pierdas nada tuyo" + (d.Grandes.Count > 0 ? ", y hay archivos grandes que quizá ya no quieras." : ".") : "Toca elegir qué quitar."), "Mirar qué ocupa", "hacer:temporales"));
      else if (d.Seguro > 1L << 30) mas(30, P(1, "Hay " + Espacio.Tam(d.Seguro) + " de restos de programas que se pueden quitar.", "Mirar qué ocupa", "hacer:temporales"));
    }
    if (alInicio >= 4 || memoriaInicio > 400L << 20) mas(55, P(1, (alInicio == 1 ? "Se abre un programa solo" : "Se abren " + alInicio + " programas solos") + " al encender" + (memoriaInicio > 50L << 20 ? " y ocupan " + Espacio.Tam(memoriaInicio) + " de memoria" : "") + ". Quita los que no uses a diario.", "Elegir cuáles", "hacer:inicio"));
    return l.OrderByDescending(x => x.Item1).Select(x => x.Item2).GroupBy(x => x.Texto).Select(g => g.First()).ToList();
  }
  static List<Punto> Mejoras() {
    var inicio = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte" && p.Nombre != "SecurityHealth").ToList();
    return Profundo.Recientes().Concat(Mejoras(Leer(), Frenos(Medir(1000)), Espacio.Rapido(), inicio.Count, inicio.Sum(p => p.Memoria()))).ToList();
  }
  public static Contestacion Opinion() { return Opinion(Mejoras()); }
  public static Contestacion Opinion(List<Punto> l) {
    if (l.Count == 0) return "He mirado los componentes, " + (Espacio.Ultimo == null ? "" : "el disco, ") + "la memoria y lo que se abre solo, y no cambiaría nada: tu equipo está bien como está.";
    var r = new Contestacion { Texto = (l.Count == 1 ? "Solo haría una cosa. " : "Yo empezaría por aquí: ") + l[0].Texto };
    if (l.Count > 1) r.Texto += "\n\nDespués: " + l[1].Texto;
    if (l.Count > 2) r.Texto += "\n\nCon menos prisa: " + String.Join(" ", l.Skip(2).Take(3).Select(x => x.Texto));
    foreach (var x in l.Take(5).Where(x => x.Boton != null)) r.Con(x.Boton, x.Orden);
    return r;
  }

  // Qué se puede esperar de este equipo jugando. No se inventa los requisitos de un juego concreto.
  public static string Potencia(Ficha f) {
    var propia = f.VramGB >= 1.5 && f.Graficas.Any(g => !g.Contains("Microsoft"));
    return (!propia ? "No veo una tarjeta gráfica con memoria propia, así que este equipo da para juegos ligeros o antiguos, con los gráficos bajos."
      : f.VramGB < 3 ? "Con " + f.VramGB.ToString("0") + " GB en la gráfica, los juegos de ahora van en bajo y a 1080p; los de hace unos años, bien."
      : f.VramGB < 6 ? "Con " + f.VramGB.ToString("0") + " GB en la gráfica, puedes jugar a casi todo a 1080p con los gráficos en medio."
      : f.VramGB < 11 ? "Con " + f.VramGB.ToString("0") + " GB en la gráfica, puedes jugar a 1080p con los gráficos altos, y a muchos también en 1440p."
      : "Con " + f.VramGB.ToString("0") + " GB en la gráfica, puedes jugar a 1440p con todo alto, y a bastantes en 4K.") +
      (f.RamGB > 0 && f.RamGB < 12 ? " La memoria (" + f.RamGB.ToString("0") + " GB) es lo justo: cierra el navegador antes de jugar." : "") + (f.WindowsEnHdd ? " Instálalos en un SSD si puedes: en el disco duro tardarán en cargar." : "");
  }

  public static Contestacion Componentes() {
    var f = Leer();
    var p = Puntos(f);
    var r = new Contestacion { Texto = Texto(f) + "\n" + String.Concat(p.Select(x => "\n" + (x.Estado == 0 ? "✓ " : "• ") + x.Texto)) };
    foreach (var x in p.Where(x => x.Boton != null)) r.Con(x.Boton, x.Orden);
    return Opinar(r);
  }

  // ---------- las aplicaciones, una por una ----------
  public static Contestacion Programas() {
    var i = Espacio.Rapido();
    var f = Leer();
    var inicio = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte" && p.Nombre != "SecurityHealth").Select(p => Tuple.Create(p, p.Memoria())).OrderByDescending(p => p.Item2).ToList();
    var ram = Medir(300).Procesos.Where(p => p.Item3 > 300L << 20 && !Consejero.Propio(p.Item1)).OrderByDescending(p => p.Item3).Take(3).ToList();
    var r = new Contestacion();
    var t = "He mirado tus " + Instalados.Listar().Count + " programas.";
    if (i.Programas.Count > 0) t += "\n• Los que más ocupan: " + String.Join(", ", i.Programas.Take(4).Select(b => b.Nombre + " (" + Espacio.Tam(b.Bytes) + ")")) + ".";
    if (ram.Count > 0) t += "\n• Los que más memoria usan ahora: " + String.Join(", ", ram.Select(p => Quien(p.Item1) + " (" + Espacio.Tam(p.Item3) + ")")) + ".";
    if (inicio.Count > 0) t += "\n• Se abren solos al encender: " + String.Join(", ", inicio.Take(5).Select(p => p.Item1.Visible + (p.Item2 > 0 ? " (" + Espacio.Tam(p.Item2) + ")" : ""))) + ".";
    foreach (var p in inicio.Take(2)) r.Con("Que no se abra " + p.Item1.Visible, "hacer:inicio-no|" + p.Item1.Nombre);
    var viejos = Espacio.Olvidados(i, DateTime.Now);
    if (viejos.Count > 0) t += "\n• Sin abrir desde hace meses, que Windows sepa: " + String.Join(", ", viejos.Take(4).Select(b => b.Nombre)) + ".";
    foreach (var b in viejos.Take(2)) r.Con("Quitar " + b.Nombre, "hacer:desinstalar|" + b.Nombre);
    var caen = f.Caidas.Where(c => c.Item2 >= 2).Take(3).ToList();
    if (caen.Count > 0) t += "\n• Se han cerrado solos últimamente: " + String.Join(", ", caen.Select(c => c.Item1 + " (" + c.Item2 + " veces)")) + ".";
    else t += "\n✓ Ninguno falla a menudo.";
    r.Texto = t;
    return Opinar(r.Con("Ver todos", "pagina:10"));
  }

  // De qué va una pregunta sobre este equipo: la acción que la contesta midiendo. null si no va de él.
  public static string Tema(string pregunta) {
    var t = Ayuda.Llano(Idioma.DeQue(pregunta));
    Func<string, bool> va = r => Regex.IsMatch(t, r);
    if (va(@"\b(?:consum\w*|gasta\w*)\b.*\b(?:memoria|ram|cpu|procesador|recursos)\b") && !va(@"^\W*(?:que es|que son|que significa|como funciona)\b")) return "gasta";
    if (!va(@"\b(mi|mis|me|tengo|aqui|equipo|pc|ordenador|portatil|el disco)\b") || va(@"^\W*(?:que es|que son|que significa|como funciona)\b")) return null;
    if (va(@"\b(disco|espacio|sitio|almacenamiento)\b")) return "temporales";
    if (va(@"\b(lent[oa]s?|tirones|trabad[oa]|rendimiento|consum\w*|gasta\w*|memoria|ram|cpu|ventilador|calienta)\b")) return "gasta";
    if (va(@"\b(temperaturas?|sobrecalient\w*)\b")) return "temperatura";
    if (va(@"\b(programas|aplicaciones|apps)\b")) return "programas-analizar";
    if (va(@"\b(componentes?|grafica|procesador|pantalla|hercios|piezas?)\b")) return "equipo";
    return va(@"\b(equipo|pc|ordenador|portatil)\b") && va("mejor|recomiend|aconsej|harias|cambi|ampli|optimiz|merece|compr|renov") ? "opinion" : null;
  }

  // ---------- los datos para la IA: solo los del tema de la pregunta ----------
  public static string ParaIA(string pregunta) {
    var t = Ayuda.Llano(Idioma.DeQue(pregunta));
    Func<string, bool> va = r => Regex.IsMatch(t, r);
    bool grande = IA.ModeloGrande();
    // «¿Qué es Windows?» no va de este equipo, y a un modelo pequeño los datos de más lo despistan.
    bool propio = grande || va(@"\b(mi|mis|me|tengo|este|esta|aqui)\b") || va("harias|mejorarias");
    bool general = propio && (va(@"\b(equipo|pc|ordenador|portatil|windows)\b") || va("recomiend|mejorar|harias|optimiz"));
    var l = new List<string>();
    var ligeros = va("liger|alternativ|gast|consum|ram|memoria|en (?:vez|lugar) de") ? Alternativas.EnFrase(pregunta) : new List<Ligero>();
    if (ligeros.Count > 0) return "Programas más ligeros comprobados. Recomienda solo estos y repite sus avisos:\n" + String.Join("\n", ligeros.Take(4).Select(Alternativas.Linea));
    // Un modelo pequeño se lía con los números sueltos: se le dan las conclusiones ya sacadas y solo tiene que contarlas.
    if (!grande && propio && (general || va("lent|rendimiento|tiron|disco|espacio|sitio"))) {
      var m = Mejoras().Take(3).ToList();
      return m.Count == 0 ? "Conclusión comprobada: el equipo está bien y no hay nada que mejorar." : "Conclusiones comprobadas, de más a menos importante. Contesta solo con ellas:\n" + String.Join("\n", m.Select((x, i) => (i + 1) + ". " + x.Texto));
    }
    if (!grande && va("consum|gasta|memoria|ram|cpu|procesador|calient|ventilador")) {
      if (!propio && !va("consum|gasta")) return "";
      var m = Medir(1000);
      var top = m.Procesos.Where(p => !Consejero.Propio(p.Item1)).OrderByDescending(p => p.Item3).Take(3).ToList();
      return "Medido ahora. Repite esta conclusión con tus palabras, sin cambiar nombres ni números:\nLos programas que más memoria usan son " + String.Join(", ", top.Select(p => Quien(p.Item1) + " (" + Espacio.Tam(p.Item3) + ")")) + ". Quedan libres " + Monitor.GB(m.RamLibre) + ". Cerrar " + (top.Count == 0 ? "lo que no uses" : Quien(top[0].Item1)) + " si no lo usas es lo que más ayuda.";
    }
    if (propio && (general || va("componente|grafica|procesador|cpu|ram|memoria|pantalla|hercios|juego|jugar|fps|ampliar|comprar|potente"))) { var f = Leer(); l.Add(Texto(f)); l.AddRange(Puntos(f).Where(x => x.Estado > 0).Select(x => "Detectado: " + x.Texto)); }
    if (general || va("lent|rendimiento|consum|gasta|memoria|ram|cpu|procesador|calient|temperatura|ventilador|tiron|fps")) {
      var calor = Calor.Sondas();
      if (calor.Count > 0) l.Add("Temperaturas: " + String.Join("; ", calor.Select(s => s.Corto + " " + s.Dice)));
      var m = Medir(1000);
      l.Add("Ahora: procesador " + Monitor.Pct(m.Cpu) + ", gráfica " + Monitor.Pct(m.Gpu) + ", memoria libre " + Monitor.GB(m.RamLibre) + " de " + Monitor.GB(m.RamTotal) + "\nMás memoria: " + String.Join(", ", m.Procesos.OrderByDescending(p => p.Item3).Take(5).Select(p => p.Item1 + " " + (p.Item3 >> 20) + " MB")) +
        "\nMás procesador: " + String.Join(", ", m.Procesos.OrderByDescending(p => p.Item2).Take(3).Select(p => p.Item1 + " " + p.Item2.ToString("0") + " %")));
      l.AddRange(Frenos(m).Select(x => "Detectado: " + x.Texto));
    }
    if (Espacio.Ultimo != null && (general || va("disco|espacio|sitio|ocupa|almacenamiento|programa|aplicacion|limpi"))) l.Add(Espacio.Resumen(Espacio.Ultimo));
    if (va("programa|aplicacion|inicio|arranque|encender")) l.Add("Se abren solos: " + String.Join(", ", Arranque.Listar().Where(p => p.Activo).Select(p => p.Visible)));
    if (va("alerta|seguridad|defender|virus|amenaza|cortafuegos|hack|protegid")) l.Add(Seguridad.Estado() + "\n" + Seguridad.Historial());
    var todo = String.Join("\n", l.Distinct());
    return todo.Length > 2600 ? todo.Substring(0, 2600) : todo;
  }
}
