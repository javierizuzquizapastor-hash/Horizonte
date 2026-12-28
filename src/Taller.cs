// Saber cómo está el equipo: historial, prueba de velocidad, encendido, controladores, ampliaciones, batería y errores.
// Todo es mirar; lo único que escribe es su propio historial y el archivo de la prueba del disco, que se borra al acabar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;

// Una medida por minuto. Con ella se dibuja el día y se compara una semana con otra.
static class Historial {
  public sealed class Punto_ { public DateTime Cuando; public double Cpu, Ram, Grados; }   // Grados 0 = no se sabe
  static string Fichero { get { return Entorno.Ruta("historial.csv"); } }
  static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
  static Monitor monitor;
  static DateTime ultima = DateTime.MinValue;
  public static void Latir() {
    if ((DateTime.Now - ultima).TotalSeconds < 55) return;
    bool primera = monitor == null;
    ultima = DateTime.Now;
    if (primera) { Task.Run(() => monitor = new Monitor()); return; }   // prepararlo tarda casi medio segundo; la primera lectura no tiene con qué compararse
    var m = monitor.Leer(false);
    var g = Calor.Leer().Select(x => x.Item2).DefaultIfEmpty(0).Max();
    File.AppendAllText(Fichero, String.Join(";", DateTime.UtcNow.ToString("s", Inv), (m.Cpu ?? 0).ToString("0", Inv), (m.RamTotal == 0 ? 0 : 100 - 100.0 * m.RamLibre / m.RamTotal).ToString("0", Inv), g.ToString("0", Inv)) + "\r\n");
    // Dos semanas bastan; se recorta de vez en cuando para no reescribirlo cada minuto.
    if (new FileInfo(Fichero).Length > 1 << 20) { var l = File.ReadAllLines(Fichero); File.WriteAllLines(Fichero, l.Skip(Math.Max(0, l.Length - 20160)).ToArray()); }
  }
  public static List<Punto_> Leer(IEnumerable<string> lineas) {
    var r = new List<Punto_>();
    foreach (var x in lineas) {
      var c = x.Split(';');
      DateTime d; double a, b, g;
      if (c.Length == 4 && DateTime.TryParse(c[0], Inv, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d) && double.TryParse(c[1], NumberStyles.Float, Inv, out a) && double.TryParse(c[2], NumberStyles.Float, Inv, out b) && double.TryParse(c[3], NumberStyles.Float, Inv, out g))
        r.Add(new Punto_ { Cuando = d.ToLocalTime(), Cpu = a, Ram = b, Grados = g });
    }
    return r;
  }
  public static List<Punto_> Todo() { return File.Exists(Fichero) ? Leer(File.ReadAllLines(Fichero)) : new List<Punto_>(); }
  public static string Comparar(List<Punto_> l, DateTime ahora) {
    var esta = l.Where(p => p.Cuando > ahora.AddDays(-7)).ToList();
    var otra = l.Where(p => p.Cuando <= ahora.AddDays(-7)).ToList();
    if (esta.Count < 60 || otra.Count < 60) return null;
    Func<string, double, double, string> frase = (que, a, b) => que + (Math.Abs(a - b) < 4 ? " igual que antes (" + a.ToString("0") + " %)" : (a > b ? " más alta que antes (" : " más baja que antes (") + b.ToString("0") + " % → " + a.ToString("0") + " %)");
    return frase("Memoria", esta.Average(p => p.Ram), otra.Average(p => p.Ram)) + "; " + frase("carga del procesador", esta.Average(p => p.Cpu), otra.Average(p => p.Cpu)) + ".";
  }
  // Una línea y su relleno. Donde faltan medidas (equipo apagado) se corta: no se inventa nada.
  static void Grafica(Panel en, string titulo, List<Punto_> l, Func<Punto_, double> que, double tope, string unidad, DateTime desde, DateTime hasta) {
    Ui.Rotulo(en, titulo + " · ahora " + que(l[l.Count - 1]).ToString("0") + unidad + ", máximo " + l.Max(que).ToString("0") + unidad);
    var c = new Canvas { Height = 84, ClipToBounds = true };
    var caja = new Border { Child = c, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 2) };
    caja.SetResourceReference(Border.BackgroundProperty, "Elevado");
    c.SizeChanged += (s, e) => {
      c.Children.Clear();
      double w = c.ActualWidth, h = c.ActualHeight, largo = (hasta - desde).TotalSeconds;
      foreach (var y in new[] { 0.25, 0.5, 0.75 }) { var r = new Line { X1 = 0, X2 = w, Y1 = h * y, Y2 = h * y, StrokeThickness = 1, Opacity = 0.5 }; r.SetResourceReference(Shape.StrokeProperty, "Borde"); c.Children.Add(r); }
      List<Point> tramo = null;
      DateTime antes = DateTime.MinValue;
      Action soltar = () => {
        if (tramo == null || tramo.Count < 2) return;
        var linea = new Polyline { Points = new PointCollection(tramo), StrokeThickness = 1.8, StrokeLineJoin = PenLineJoin.Round };
        linea.SetResourceReference(Shape.StrokeProperty, "Acento");
        var relleno = new Polygon { Points = new PointCollection(tramo.Concat(new[] { new Point(tramo[tramo.Count - 1].X, h), new Point(tramo[0].X, h) })), Opacity = 0.16 };
        relleno.SetResourceReference(Shape.FillProperty, "Acento");
        c.Children.Add(relleno); c.Children.Add(linea);
      };
      // Con muchas medidas se junta cada pocos píxeles: se ve lo mismo y pesa menos.
      foreach (var g in l.GroupBy(p => (int)((p.Cuando - desde).TotalSeconds / largo * w / 2))) {
        var p0 = g.First();
        if (tramo == null || (p0.Cuando - antes).TotalSeconds > Math.Max(300, largo / w * 8)) { soltar(); tramo = new List<Point>(); }
        antes = g.Last().Cuando;
        tramo.Add(new Point(g.Key * 2, h - Math.Min(1, g.Average(que) / tope) * (h - 6) - 2));
      }
      soltar();
    };
    en.Children.Add(caja);
  }
  static int horas = 24;
  public static void Vista(Panel en, Ventana v) {
    en.Children.Clear();
    Ui.Rotulo(en, "Cómo ha ido tu equipo");
    var fila = new WrapPanel();
    en.Children.Add(fila);
    foreach (var x in new[] { Tuple.Create(1, "Última hora"), Tuple.Create(24, "Último día"), Tuple.Create(168, "Última semana") }) {
      int h = x.Item1;
      var r = new RadioButton { Content = x.Item2, GroupName = "historial", IsChecked = h == horas };
      r.Checked += (s, e) => Ui.Intentar(() => { horas = h; Vista(en, v); });
      fila.Children.Add(r);
    }
    DateTime hasta = DateTime.Now, desde = hasta.AddHours(-horas);
    var todo = Todo();
    var l = todo.Where(p => p.Cuando >= desde).ToList();
    if (l.Count < 3) { Ui.Texto(en, "Todavía hay pocas medidas. Horizon PC toma una por minuto; vuelve dentro de un rato."); return; }
    Grafica(en, "Procesador", l, p => p.Cpu, 100, " %", desde, hasta);
    Grafica(en, "Memoria", l, p => p.Ram, 100, " %", desde, hasta);
    if (l.Any(p => p.Grados > 0)) Grafica(en, "Temperatura", l.Where(p => p.Grados > 0).ToList(), p => p.Grados, 110, " °C", desde, hasta);
    var pie = new DockPanel();
    var fin = new TextBlock { Text = "ahora", FontSize = 11.5 }; fin.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    DockPanel.SetDock(fin, Dock.Right); pie.Children.Add(fin);
    var ini = new TextBlock { Text = horas == 168 ? desde.ToString("d/M") : desde.ToString("HH:mm"), FontSize = 11.5 }; ini.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    pie.Children.Add(ini);
    en.Children.Add(pie);
    Ui.Texto(en, Comparar(todo, hasta) ?? "Cuando haya más de una semana de medidas, aquí verás si va mejor o peor que antes.");
  }
}

// Una prueba corta que siempre hace lo mismo: sirve para compararse con uno mismo, no con otros equipos.
static class Prueba {
  public sealed class Nota_ { public DateTime Cuando; public double Uno, Todos, Memoria, Leer, Escribir; }
  static string Fichero { get { return Entorno.Ruta("pruebas.json"); } }
  public static List<Nota_> Hechas() { return Guardado.Leer<List<Nota_>>(Fichero); }
  static volatile int sumidero;
  static double Contar(int ms) {
    var r = Stopwatch.StartNew();
    long vueltas = 0; uint x = 2463534242;
    while (r.ElapsedMilliseconds < ms) { for (int i = 0; i < 200000; i++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; x += (uint)(x % 7); } vueltas += 200000; }
    sumidero = (int)x;
    return vueltas / r.Elapsed.TotalSeconds / 1e6;
  }
  const FileOptions SinCache = (FileOptions)0x20000000;
  public static Nota_ Hacer(Action<string> decir, int ms, int mb) {
    var n = new Nota_ { Cuando = DateTime.UtcNow };
    decir("Probando el procesador…");
    n.Uno = Contar(ms);
    var partes = new double[Environment.ProcessorCount];
    Task.WaitAll(Enumerable.Range(0, partes.Length).Select(i => Task.Factory.StartNew(() => partes[i] = Contar(ms), TaskCreationOptions.LongRunning)).ToArray());
    n.Todos = partes.Sum();
    decir("Probando la memoria…");
    byte[] a = new byte[64 << 20], b = new byte[64 << 20];
    Buffer.BlockCopy(a, 0, b, 0, a.Length);
    var r = Stopwatch.StartNew();
    int c = 0;
    for (; r.ElapsedMilliseconds < ms; c++) Buffer.BlockCopy(a, 0, b, 0, a.Length);
    n.Memoria = c * 64 / 1024.0 / r.Elapsed.TotalSeconds;
    decir("Probando el disco…");
    var f = Entorno.Ruta("prueba-disco.tmp");
    try {
      // Datos al azar: algunos discos comprimen los ceros y saldría una cifra falsa.
      new Random(7).NextBytes(a);
      r.Restart();
      using (var s = new FileStream(f, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) for (int i = 0; i < mb; i += 4) s.Write(a, (i % 60) << 20, 4 << 20);
      n.Escribir = mb / r.Elapsed.TotalSeconds;
      r.Restart();
      using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.None, 4 << 20, SinCache | FileOptions.SequentialScan)) while (s.Read(b, 0, 4 << 20) > 0) { }
      n.Leer = mb / r.Elapsed.TotalSeconds;
    } finally { File.Delete(f); }
    return n;
  }
  public static string Comparar(Nota_ hoy, IEnumerable<Nota_> antes) {
    var l = antes.ToList();
    if (l.Count == 0) return "Es tu primera prueba. Repítela dentro de un tiempo o después de un cambio para ver si has ganado.";
    Func<Func<Nota_, double>, double> frente = que => (que(hoy) / Math.Max(0.001, l.Select(que).OrderBy(x => x).ElementAt(l.Count / 2)) - 1) * 100;
    var d = new[] { Tuple.Create("el procesador", frente(x => x.Todos)), Tuple.Create("la memoria", frente(x => x.Memoria)), Tuple.Create("el disco", frente(x => x.Leer)) };
    var peor = d.OrderBy(x => x.Item2).First();
    var mejor = d.OrderByDescending(x => x.Item2).First();
    return peor.Item2 < -20 ? "Hoy " + peor.Item1 + " va un " + (-peor.Item2).ToString("0") + " % más lento que de costumbre. Puede ser calor, algo abierto detrás o el ahorro de energía."
      : mejor.Item2 > 20 ? "Hoy " + mejor.Item1 + " va un " + mejor.Item2.ToString("0") + " % más rápido que de costumbre." : "Va como siempre.";
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Prueba rápida");
    var estado = Ui.Texto(en, "Dura unos segundos y te compara contigo mismo. Cierra lo que tengas abierto para que salga fiel.");
    var sale = new StackPanel();
    Action<Nota_, string> pintar = (n, frase) => {
      sale.Children.Clear();
      if (frase != null) Ui.Rotulo(sale, frase);
      Piezas.Renglon(sale, "Procesador, un núcleo", n.Uno.ToString("0") + " millones de vueltas por segundo");
      Piezas.Renglon(sale, "Procesador, todos los núcleos", n.Todos.ToString("0") + " millones de vueltas por segundo");
      Piezas.Renglon(sale, "Memoria", n.Memoria.ToString("0.0") + " GB por segundo");
      Piezas.Renglon(sale, "Disco", "lee a " + n.Leer.ToString("0") + " MB/s y escribe a " + n.Escribir.ToString("0") + " MB/s" + (n.Leer < 160 ? ". Es de los lentos: un SSD lo cambia todo." : ""));
      Ui.Texto(sale, "Del " + n.Cuando.ToLocalTime().ToString("d 'de' MMMM, HH:mm", new CultureInfo("es-ES")) + ".");
    };
    Piezas.Tarea(en, "Empezar", estado, d => { var n = Hacer(d, 1500, 256); var l = Hechas(); var frase = Comparar(n, l); l.Add(n); Guardado.Escribir(Fichero, l.Skip(Math.Max(0, l.Count - 30)).ToList()); return Tuple.Create(n, frase); }, r => pintar(r.Item1, r.Item2)).Style = Estilo.De("Principal");
    en.Children.Add(sale);
    var ya = Hechas();
    if (ya.Count > 0) pintar(ya[ya.Count - 1], null);
  }
}

// Cuánto tarda en quedarse listo al encender: desde que se entra en la sesión hasta que el procesador se calma.
static class Encendido {
  public sealed class Vez { public DateTime Cuando; public int Segundos; }
  static string Fichero { get { return Entorno.Ruta("encendidos.json"); } }
  public static List<Vez> Todas() { return Guardado.Leer<List<Vez>>(Fichero); }
  public static DateTime Entrada_() {
    DateTime d = DateTime.MinValue;
    int mia;
    using (var yo = Process.GetCurrentProcess()) mia = yo.SessionId;
    foreach (var p in Process.GetProcessesByName("explorer")) using (p) try { if (p.SessionId == mia && (d == DateTime.MinValue || p.StartTime < d)) d = p.StartTime; } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
    return d;
  }
  // Se llama una vez al arrancar Horizonte. Si la sesión lleva rato abierta no hay nada que medir.
  public static void Medir() {
    var entrada = Entrada_();
    if (entrada == DateTime.MinValue || (DateTime.Now - entrada).TotalMinutes > 3) return;
    Task.Run(async () => {
      try {
        using (var m = new Monitor()) {
          int calma = 0;
          var fin = DateTime.Now;
          while ((DateTime.Now - entrada).TotalMinutes < 6 && calma < 3) { await Task.Delay(2000); if ((m.Leer(false).Cpu ?? 0) < 25) { if (calma++ == 0) fin = DateTime.Now; } else calma = 0; }
          var l = Todas();
          l.Add(new Vez { Cuando = DateTime.UtcNow, Segundos = (int)(fin - entrada).TotalSeconds });
          Guardado.Escribir(Fichero, l.Skip(Math.Max(0, l.Count - 40)).ToList());
        }
      } catch (Exception ex) { Registro.Anotar("Medir el encendido: " + ex.Message); }
    });
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Al encender");
    var l = Todas();
    if (l.Count == 0) Ui.Texto(en, "Horizon PC mide cuánto tarda tu equipo en quedarse listo cada vez que entras. La primera medida saldrá la próxima vez que lo enciendas.");
    else {
      var ult = l[l.Count - 1];
      var otras = l.Take(l.Count - 1).ToList();
      Ui.Rotulo(en, "La última vez tardó " + ult.Segundos + " segundos" + (otras.Count == 0 ? "." : "; lo normal son " + (int)otras.Average(x => x.Segundos) + "."));
      var barras = new StackPanel { Orientation = Orientation.Horizontal, Height = 70, Margin = new Thickness(0, 4, 0, 8) };
      double tope = Math.Max(20, l.Max(x => x.Segundos));
      foreach (var x in l.Skip(Math.Max(0, l.Count - 14))) {
        var b = new Border { Width = 16, Height = Math.Max(3, 66 * x.Segundos / tope), CornerRadius = new CornerRadius(3), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Bottom, ToolTip = x.Cuando.ToLocalTime().ToString("d/M HH:mm") + ": " + x.Segundos + " s" };
        b.SetResourceReference(Border.BackgroundProperty, "Acento");
        barras.Children.Add(b);
      }
      en.Children.Add(barras);
    }
    Ui.Rotulo(en, "Lo que se abre solo");
    var lista = new StackPanel();
    en.Children.Add(lista);
    var hay = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte").ToList();
    if (hay.Count == 0) Ui.Texto(lista, "Nada: arranca limpio.");
    foreach (var uno in hay) {
      var p = uno;
      DockPanel r = null;
      r = Piezas.Renglon(lista, p.Visible, null, Piezas.Acc("\uE711", "Quitar del inicio " + p.Visible, () => { Arranque.Poner(p, false); lista.Children.Remove(r); Notita.Decir(p.Visible + " ya no se abrirá solo. Se puede deshacer en Recuperación."); }));
    }
  }
}

static class Equipo_ {
  static List<ManagementBaseObject> Wmi(string q, string donde = @"root\cimv2") {
    try { using (var b = new ManagementObjectSearcher(donde, q)) using (var r = b.Get()) return r.Cast<ManagementBaseObject>().ToList(); }
    catch (ManagementException) { return new List<ManagementBaseObject>(); } catch (UnauthorizedAccessException) { return new List<ManagementBaseObject>(); }
  }
  static string S(ManagementBaseObject o, string p) { return Convert.ToString(o[p]).Trim(); }

  // ---------- controladores ----------
  static readonly string[][] Webs = { new[] { "nvidia", "https://www.nvidia.com/es-es/geforce/drivers/" }, new[] { "advanced micro|amd|ati ", "https://www.amd.com/es/support/download/drivers.html" }, new[] { "intel", "https://www.intel.es/content/www/es/es/support/detect.html" },
    new[] { "realtek", "https://www.realtek.com/Download/Index" }, new[] { "qualcomm", "https://www.qualcomm.com/support" } };
  public static string Web(string fabricante) { var f = (fabricante ?? "").ToLowerInvariant() + " "; return Webs.Where(w => Regex.IsMatch(f, w[0])).Select(w => w[1]).FirstOrDefault(); }
  public static void Controladores(Panel en, Ventana v) {
    Ui.Rotulo(en, "Controladores");
    var estado = Ui.Texto(en, "");
    Piezas.Correr(null, estado, d => Wmi("SELECT DeviceName,DriverVersion,DriverDate,DriverProviderName,DeviceClass FROM Win32_PnPSignedDriver WHERE DeviceClass='DISPLAY' OR DeviceClass='NET' OR DeviceClass='MEDIA' OR DeviceClass='BLUETOOTH'")
      .Where(o => S(o, "DeviceName").Length > 0 && !Regex.IsMatch(S(o, "DeviceName"), "WAN Miniport|Kernel Debug|Teredo|Virtual Adapter|Wi-Fi Direct|Enumerator|RFCOMM|Personal Area")).Select(o => {
        DateTime f = DateTime.MinValue;
        try { if (S(o, "DriverDate").Length > 7) f = ManagementDateTimeConverter.ToDateTime(S(o, "DriverDate")); } catch (ArgumentOutOfRangeException) { }
        return Tuple.Create(S(o, "DeviceName"), S(o, "DriverProviderName"), S(o, "DriverVersion"), f, S(o, "DeviceClass"));
      }).GroupBy(x => x.Item1).Select(g => g.First()).OrderBy(x => x.Item5 == "DISPLAY" ? 0 : 1).ToList(), l => {
        estado.Text = "Son los programas que manejan cada pieza. El de la gráfica conviene tenerlo al día; los demás, si algo falla. Los de Microsoft llegan solos con Windows.";
        foreach (var x in l) {
          var web = x.Item2 == "Microsoft" ? null : Web(x.Item2);
          bool viejo = x.Item5 == "DISPLAY" && x.Item2 != "Microsoft" && x.Item4 > DateTime.MinValue && x.Item4 < DateTime.Now.AddDays(-270);
          var detalle = x.Item2 + (x.Item4 > DateTime.MinValue ? " · " + x.Item4.ToString("MMMM yyyy", new CultureInfo("es-ES")) : "") + (viejo ? " · conviene mirar si hay uno nuevo" : "");
          if (web == null) Piezas.Renglon(en, x.Item1, detalle); else Piezas.Renglon(en, x.Item1, detalle, Piezas.Acc("\uE774", "Abrir la web oficial", () => Lanzador.Uri(web)));
        }
        Ui.Boton(en, "Buscar actualizaciones en Windows", () => Lanzador.Uri("ms-settings:windowsupdate")).HorizontalAlignment = HorizontalAlignment.Left;
      });
  }

  // ---------- qué se puede ampliar ----------
  public static string Ampliar(int ranuras, int puestos, double gb, double maxGB, bool portatil, bool hdd, bool virtual_) {
    if (virtual_) return "Este equipo es una máquina virtual: la memoria y el disco se cambian en el programa que la hace funcionar.";
    var t = new StringBuilder();
    if (gb > 0) t.Append("Tienes " + gb.ToString("0") + " GB de memoria" + (ranuras > 0 ? " en " + puestos + " de " + ranuras + " ranuras" : "") + (maxGB > gb && maxGB < 5000 ? "; la placa admite hasta " + maxGB.ToString("0") + " GB" : "") + ". ");
    if (gb > 0 && gb < 15) t.Append(ranuras > puestos ? "Es lo primero que ampliaría: queda sitio libre, basta con añadir un módulo igual al que hay. " : "Es lo primero que ampliaría, pero no quedan ranuras: habría que cambiar los módulos por otros mayores. ");
    else if (gb >= 15) t.Append("De memoria vas bien. ");
    if (portatil) t.Append("En algunos portátiles la memoria va soldada y no se puede cambiar: míralo en la web del fabricante antes de comprar. ");
    if (hdd) t.Append("Windows está en un disco duro de los de antes: pasarlo a un SSD es la mejora que más se nota.");
    return t.ToString().Trim();
  }
  // Para cuando se ha medido que falta memoria: qué se le puede hacer a la de este equipo.
  public static string AmpliarEste(Ficha f) {
    if (f.RamGB >= 15) return "Con " + f.RamGB.ToString("0") + " GB suele bastar: mira primero qué programa la llena. Si la necesitas toda, toca ampliar.";
    var placa = Wmi("SELECT MemoryDevices,MaxCapacityEx FROM Win32_PhysicalMemoryArray");
    return Ampliar(placa.Sum(p => Convert.ToInt32(p["MemoryDevices"] ?? 0)), f.RamModulos, f.RamGB, placa.Sum(p => Convert.ToDouble(p["MaxCapacityEx"] ?? 0)) / 1048576, f.Portatil, false, f.Virtual);
  }
  public static void Ampliacion(Panel en, Ventana v) {
    Ui.Rotulo(en, "Qué se puede ampliar");
    var estado = Ui.Texto(en, "");
    Piezas.Correr(null, estado, d => {
      var f = Diagnostico.Leer();
      var placa = Wmi("SELECT MemoryDevices,MaxCapacityEx FROM Win32_PhysicalMemoryArray");
      var mods = Wmi("SELECT Capacity,Speed,Manufacturer,PartNumber,DeviceLocator FROM Win32_PhysicalMemory");
      var base_ = Wmi("SELECT Manufacturer,Product FROM Win32_BaseBoard").FirstOrDefault();
      return Tuple.Create(Ampliar(placa.Sum(p => Convert.ToInt32(p["MemoryDevices"] ?? 0)), mods.Count, f.RamGB, placa.Sum(p => Convert.ToDouble(p["MaxCapacityEx"] ?? 0)) / 1048576, f.Portatil, f.WindowsEnHdd, f.Virtual),
        mods.Select(m => new[] { (Convert.ToInt64(m["Capacity"]) >> 30) + " GB" + (Convert.ToInt32(m["Speed"] ?? 0) > 0 ? " a " + S(m, "Speed") + " MHz" : ""), S(m, "DeviceLocator") + " · " + S(m, "Manufacturer") + " " + S(m, "PartNumber") }).ToList(), base_ == null ? "" : S(base_, "Manufacturer") + " " + S(base_, "Product"));
    }, r => {
      Ui.Texto(en, r.Item1);
      if (r.Item2.Count > 0) Ui.Rotulo(en, "Módulos puestos");
      foreach (var m in r.Item2) Piezas.Renglon(en, m[0], m[1]);
      if (r.Item3.Trim().Length > 0) Piezas.Renglon(en, "Placa base", r.Item3, Piezas.Acc("\uE8C8", "Copiar el modelo", () => { Piezas.Copiar(r.Item3); Notita.Decir("Copiado. Búscalo en la web del fabricante para ver qué memoria admite."); }));
    });
  }

  // ---------- batería ----------
  public static Tuple<double, double, int> Bateria(string xml) {   // de fábrica, ahora, ciclos
    var d = Regex.Match(xml, @"<DesignCapacity>(\d+)</DesignCapacity>"); var f = Regex.Match(xml, @"<FullChargeCapacity>(\d+)</FullChargeCapacity>"); var c = Regex.Match(xml, @"<CycleCount>(\d+)</CycleCount>");
    if (!d.Success || !f.Success || d.Groups[1].Value == "0") return null;
    return Tuple.Create(double.Parse(d.Groups[1].Value), double.Parse(f.Groups[1].Value), c.Success ? int.Parse(c.Groups[1].Value) : 0);
  }
  public static void VistaBateria(Panel en, Ventana v) {
    Ui.Rotulo(en, "Salud de la batería");
    var estado = Ui.Texto(en, "");
    if (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery)) { estado.Text = "Este equipo no tiene batería."; return; }
    Piezas.Correr(null, estado, d => {
      var f = Entorno.Ruta("bateria.xml");
      try { Proc.Salida("powercfg.exe", "/batteryreport /xml /output \"" + f + "\""); return Bateria(File.ReadAllText(f)); } finally { File.Delete(f); }
    }, b => {
      if (b == null) { estado.Text = "Tu batería no dice cuánto le queda."; return; }
      double p = Math.Min(100, 100 * b.Item2 / b.Item1);
      Ui.Rotulo(en, "Conserva el " + p.ToString("0") + " % de lo que cargaba nueva." );
      Ui.Texto(en, (p >= 80 ? "Está bien." : p >= 60 ? "Ha perdido una parte: es normal con los años." : "Está gastada: durará poco y convendría cambiarla.") + (b.Item3 > 0 ? " Lleva " + b.Item3 + " cargas completas." : "") +
        " Para que dure más, no la dejes siempre al 100 %: si tu marca tiene un programa con «límite de carga» al 80 %, actívalo.");
    });
    Ui.Interruptor(en, "Ahorrar energía sola cuando quede poca", v.Pref.AhorroSolo, si => { v.Pref.AhorroSolo = si; v.Pref.Guardar(); });
  }

  // ---------- guía según la marca ----------
  static readonly string[][] Marcas = { new[] { "asus", "F2 o Supr", "F8 o Esc", "MyASUS" }, new[] { "acer", "F2", "F12", "Acer Care Center" }, new[] { "dell|alienware", "F2", "F12", "SupportAssist" }, new[] { "hewlett|^hp", "F10 (o Esc)", "F9", "HP Support Assistant" }, new[] { "lenovo", "F1 o F2", "F12", "Lenovo Vantage" },
    new[] { "micro-star|msi", "Supr", "F11", "MSI Center" }, new[] { "gigabyte", "Supr", "F12", "Gigabyte Control Center" }, new[] { "asrock", "F2 o Supr", "F11", "" }, new[] { "samsung", "F2", "F10", "Samsung Update" }, new[] { "toshiba|dynabook", "F2", "F12", "" }, new[] { "huawei|honor", "F2", "F12", "PC Manager" }, new[] { "microsoft", "Subir volumen al encender", "Bajar volumen al encender", "Aplicación Surface" } };
  public static string[] Marca(string fabricante) { var f = (fabricante ?? "").Trim().ToLowerInvariant(); return Marcas.FirstOrDefault(m => Regex.IsMatch(f, m[0])); }
  public static void Guia(Panel en, Ventana v) {
    Ui.Rotulo(en, "Guía de tu equipo");
    var c = Wmi("SELECT Manufacturer,Model FROM Win32_ComputerSystem").FirstOrDefault();
    var p = Wmi("SELECT Manufacturer FROM Win32_BaseBoard").FirstOrDefault();
    string marca = c == null ? "" : S(c, "Manufacturer"), modelo = c == null ? "" : S(c, "Model");
    var m = Marca(marca) ?? Marca(p == null ? "" : S(p, "Manufacturer"));
    Ui.Texto(en, (marca + " " + modelo).Trim());
    if (m == null) { Ui.Texto(en, "No tengo una guía de esta marca. Casi siempre se entra en los ajustes de la placa pulsando Supr o F2 varias veces nada más encender."); return; }
    Piezas.Renglon(en, "Entrar en los ajustes de la placa (BIOS)", "Pulsa " + m[1] + " varias veces nada más encender");
    Piezas.Renglon(en, "Arrancar desde un USB", "Pulsa " + m[2] + " nada más encender");
    if (m[3].Length > 0) Piezas.Renglon(en, "Programa de la marca", m[3] + ": ventiladores, límite de carga y actualizaciones");
    Ui.Texto(en, "Lo que más se gana en la placa: que la memoria vaya a su velocidad (se llama XMP o EXPO). Si después algo falla, vuelve a los valores de fábrica desde el mismo sitio.");
    Ui.Boton(en, "Cambiarlo desde Windows", () => Lanzador.Uri("ms-settings:recovery")).HorizontalAlignment = HorizontalAlignment.Left;
  }

  // ---------- errores de Windows ----------
  static readonly Dictionary<uint, string[]> Errores = new Dictionary<uint, string[]> {
    { 0x80070002, new[] { "Falta un archivo que Windows necesita.", "Suele pasar al actualizar: abre las actualizaciones y vuelve a buscar. Si sigue, usa el solucionador de problemas." } },
    { 0x80070005, new[] { "No tienes permiso para hacer eso.", "Prueba con el botón derecho y «Ejecutar como administrador»." } },
    { 0x80070020, new[] { "El archivo lo está usando otro programa.", "Cierra el programa que lo tenga abierto o reinicia el equipo." } },
    { 0x80070035, new[] { "No se encuentra el equipo o la carpeta de red.", "Comprueba que el otro equipo esté encendido y en la misma red." } },
    { 0x80070057, new[] { "Un dato no es válido, casi siempre por falta de espacio o un disco con errores.", "Libera espacio y comprueba el disco." } },
    { 0x80070070, new[] { "No queda espacio en el disco.", "Pídeme que libere espacio." } },
    { 0x80070422, new[] { "Un servicio de Windows está desactivado.", "Suele ser Windows Update: vuelve a activarlo." } },
    { 0x80070643, new[] { "Una instalación no terminó bien.", "Reinicia y vuelve a intentarlo. Si es una actualización de Windows, casi siempre se arregla sola en la siguiente." } },
    { 0x8007000E, new[] { "No hay memoria suficiente.", "Cierra programas y vuelve a probar." } }, { 0x80070490, new[] { "Hay piezas de Windows dañadas.", "Se reparan con el comprobador de archivos de sistema (sfc)." } },
    { 0x800F081F, new[] { "Faltan archivos para instalar esa parte de Windows.", "Hace falta internet para que Windows los baje." } }, { 0x80073712, new[] { "Una actualización está dañada.", "Usa el solucionador de problemas de Windows Update." } },
    { 0x80240034, new[] { "La actualización no se pudo descargar.", "Comprueba internet y vuelve a buscar." } }, { 0x8024402C, new[] { "Windows Update no puede conectarse.", "Revisa internet, el proxy o una VPN." } }, { 0x80072EE7, new[] { "No se encuentra el servidor.", "Casi siempre es internet. Reinicia el router." } },
    { 0xC0000005, new[] { "Un programa intentó usar memoria que no era suya y se cerró.", "Actualiza ese programa. Si pasa con muchos, puede ser la memoria del equipo." } }, { 0xC000007B, new[] { "El programa mezcla piezas de 32 y 64 bits o le falta alguna.", "Reinstálalo e instala los «Visual C++» de Microsoft." } }, { 0xC0000135, new[] { "Falta .NET u otra pieza.", "Instala la versión de .NET que pida el programa." } }, { 0xC0000142, new[] { "El programa no pudo arrancar.", "Reinicia; si sigue, reinstálalo." } },
    { 0xC000021A, new[] { "Una parte esencial de Windows se cerró (pantalla azul).", "Usa la reparación de inicio." } }, { 0xC0000225, new[] { "Windows no encuentra cómo arrancar.", "Hace falta la reparación de inicio desde un USB de Windows." } }, { 0x0000007B, new[] { "Windows no puede leer el disco donde está instalado.", "Suele ser un cambio en la placa (modo del disco) o el propio disco." } }, { 0x0000000A, new[] { "Un controlador tocó memoria que no debía (pantalla azul).", "Actualiza los controladores, sobre todo el último que cambiaras." } },
    { 0x0000001A, new[] { "Fallo de memoria (pantalla azul).", "Pasa el Diagnóstico de memoria de Windows." } }, { 0x00000050, new[] { "Se pidió memoria que no estaba (pantalla azul).", "Suele ser un controlador o la memoria. Pasa el Diagnóstico de memoria." } }, { 0x000000D1, new[] { "Un controlador falló (pantalla azul), muchas veces el de la red.", "Actualiza los controladores." } }, { 0x00000116, new[] { "La tarjeta gráfica dejó de responder (pantalla azul).", "Actualiza su controlador, quita subidas de velocidad y mira la temperatura." } },
    { 0x00000124, new[] { "Una pieza del equipo ha fallado (pantalla azul).", "Quita subidas de velocidad y mira la temperatura. Si se repite, hay que revisar el equipo." } }, { 0x00000133, new[] { "Un controlador tardó demasiado (pantalla azul).", "Actualiza los del disco y la gráfica." } }, { 0x0000009F, new[] { "Un controlador falló al suspender o despertar.", "Actualiza los controladores de la gráfica y la red." } }, { 0x000000EF, new[] { "Un proceso esencial de Windows se cerró (pantalla azul).", "Repara los archivos de Windows (sfc)." } } };
  static readonly Dictionary<string, uint> Letras = new Dictionary<string, uint> { { "irql_not_less_or_equal", 0xA }, { "driver_irql_not_less_or_equal", 0xD1 }, { "page_fault_in_nonpaged_area", 0x50 }, { "memory_management", 0x1A }, { "video_tdr_failure", 0x116 }, { "whea_uncorrectable_error", 0x124 }, { "dpc_watchdog_violation", 0x133 }, { "critical_process_died", 0xEF }, { "driver_power_state_failure", 0x9F }, { "inaccessible_boot_device", 0x7B } };
  // null si en el texto no hay ningún código.
  public static string Error(string texto) {
    var t = (texto ?? "").ToLowerInvariant();
    uint n = 0;
    var nombre = Letras.Where(x => Regex.IsMatch(t, @"(?<![a-z_])" + x.Key.Replace("_", "[_ ]") + "(?![a-z_])")).Select(x => x.Value).FirstOrDefault();
    var m = Regex.Match(t, @"\b0x([0-9a-f]{1,8})\b");
    if (nombre != 0) n = nombre;
    else if (m.Success) n = Convert.ToUInt32(m.Groups[1].Value, 16);
    else { m = Regex.Match(t, @"\berror\s*(?:de windows\s*|numero\s*|número\s*|codigo\s*|código\s*)?(\d{1,5})\b"); if (!m.Success) return null; n = 0x80070000 | uint.Parse(m.Groups[1].Value); }   // en cifras normales nunca es una pantalla azul
    string[] e;
    if (Errores.TryGetValue(n, out e) || n < 0x10000 && Errores.TryGetValue(0x80070000 | n, out e)) return e[0] + " " + e[1];
    var dice = new System.ComponentModel.Win32Exception(unchecked((int)(n >> 16 == 0x8007 ? n & 0xFFFF : n))).Message;
    return Regex.IsMatch(dice, "desconocido|Unknown error", RegexOptions.IgnoreCase) ? "No conozco el código " + (m.Success ? m.Value : "") + ". Búscalo en la web de Microsoft con el nombre del programa que lo enseña." : "Windows dice: " + dice.Trim();
  }

  // ---------- estado de los discos ----------
  public static void Discos(Panel en, Ventana v) {
    Ui.Rotulo(en, "Salud de los discos");
    var estado = Ui.Texto(en, "");
    Piezas.Correr(null, estado, d => Proc.PowerShell("Get-PhysicalDisk | ForEach-Object { $c=$null; try{$c=$_ | Get-StorageReliabilityCounter -ErrorAction Stop}catch{}; '{0}|{1}|{2}|{3}|{4}|{5}|{6}' -f $_.FriendlyName,$_.MediaType,$_.HealthStatus,[math]::Round($_.Size/1GB),$c.Wear,$c.Temperature,$c.PowerOnHours }"), s => {
      var l = s.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split('|')).Where(x => x.Length == 7).ToList();
      if (l.Count == 0) estado.Text = "Windows no da datos de los discos.";
      foreach (var x in l) {
        var bien = x[2] == "Healthy";
        Piezas.Renglon(en, x[0] + " · " + x[3] + " GB" + (x[1] == "SSD" || x[1] == "HDD" ? " · " + x[1] : ""), (bien ? "Está bien" : "¡Atención! Windows avisa de un problema: haz copia de lo importante hoy") + (x[4].Length > 0 && x[4] != "0" ? " · gastado un " + x[4] + " %" : "") + (x[5].Length > 0 && x[5] != "0" ? " · " + x[5] + " °C" : "") + (x[6].Length > 0 && x[6] != "0" ? " · " + x[6] + " horas encendido" : ""));
      }
      if (l.All(x => x[4].Length == 0)) Ui.Texto(en, "El desgaste solo lo deja leer Windows como administrador; el aviso de avería sí sale siempre, y el asistente te lo dirá si cambia.");
    });
  }
}
