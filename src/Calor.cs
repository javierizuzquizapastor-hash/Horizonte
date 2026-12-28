// Temperaturas y ventiladores, con lo que Windows deja leer sin permisos ni controladores extra.
// La gráfica, como el Administrador de tareas; los discos SSD, por su propia orden; el procesador solo si MSI Afterburner está abierto o el equipo lo cuenta.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

sealed class Sonda {
  public string Nombre, Mas = "";
  public double Grados, Limite;      // a partir de Limite es demasiado
  public string Corto { get { return Sol.Mayuscula(Nombre.Replace("Tu ", "")); } }
  public string Dice { get { return Grados.ToString("0") + " °C" + (Grados >= Limite ? ", demasiado" : "") + Mas; } }
}

static class Calor {
  static readonly object llave = new object();
  static DateTime leido, lento;
  static List<Sonda> ultimas = new List<Sonda>(), despacio = new List<Sonda>();

  // Qué es, grados y a partir de cuántos es demasiado.
  public static List<Tuple<string, double, double>> Leer() { return Sondas().Select(s => Tuple.Create(s.Nombre, s.Grados, s.Limite)).ToList(); }
  public static List<Sonda> DeMuestra;   // solo para las capturas de las pruebas
  // La piden varios sitios a la vez: se comparte la misma lectura.
  public static List<Sonda> Sondas() {
    if (DeMuestra != null) return DeMuestra;
    lock (llave) {
      if ((DateTime.UtcNow - leido).TotalSeconds < 1.5) return ultimas;
      var l = Afterburner();
      Intentar(() => { if (!l.Any(s => s.Nombre == "Tu tarjeta gráfica")) l.AddRange(Graficas()); });
      if ((DateTime.UtcNow - lento).TotalSeconds > 15) {   // cambian despacio y cuestan más
        var d = new List<Sonda>();
        Intentar(() => d.AddRange(Placa()));
        Intentar(() => d.AddRange(Discos()));
        despacio = d; lento = DateTime.UtcNow;
      }
      // La de la placa es aproximada: solo si no hay la del procesador.
      l.AddRange(despacio.Where(s => s.Nombre != "Tu equipo" || !l.Any(x => x.Nombre == "Tu procesador")));
      ultimas = l; leido = DateTime.UtcNow;
      return l;
    }
  }
  public static bool FaltaProcesador(List<Sonda> l) { return !l.Any(s => s.Nombre == "Tu procesador"); }
  static void Intentar(Action a) {
    try { a(); }
    catch (Exception ex) { if (!Ui.Repetido(ex.Message, DateTime.Now)) Registro.Anotar("Temperaturas: " + ex.Message); }
  }

  // ---------- MSI Afterburner ----------
  static List<Sonda> Afterburner() {
    try {
      using (var f = System.IO.MemoryMappedFiles.MemoryMappedFile.OpenExisting("MAHMSharedMemory", System.IO.MemoryMappedFiles.MemoryMappedFileRights.Read))
      using (var s = f.CreateViewStream(0, 0, System.IO.MemoryMappedFiles.MemoryMappedFileAccess.Read)) {
        var b = new byte[Math.Min(s.Length, 4 << 20)];
        s.Read(b, 0, b.Length);
        return DeAfterburner(b);
      }
    } catch (FileNotFoundException) { } catch (UnauthorizedAccessException) { } catch (IOException) { }
    return new List<Sonda>();
  }
  public static List<Sonda> DeAfterburner(byte[] b) {
    var l = new List<Sonda>();
    if (b.Length < 32 || BitConverter.ToUInt32(b, 0) != 0x4D41484D) return l;
    long inicio = BitConverter.ToUInt32(b, 8), n = BitConverter.ToUInt32(b, 12), tam = BitConverter.ToUInt32(b, 16);
    if (tam < 1324) return l;
    var datos = new Dictionary<uint, float>();
    for (long i = 0; i < n && inicio + (i + 1) * tam <= b.Length; i++) {
      int en = (int)(inicio + i * tam);
      var id = BitConverter.ToUInt32(b, en + 1320);
      var valor = BitConverter.ToSingle(b, en + 1300);
      if (valor > 0 && valor < 100000 && !datos.ContainsKey(id)) datos[id] = valor;   // sin dato pone un número enorme
    }
    Func<uint, string, string> mas = (id, unidad) => datos.ContainsKey(id) ? " · " + datos[id].ToString("0") + unidad : "";
    if (datos.ContainsKey(0x80) && datos[0x80] < 125) l.Add(new Sonda { Nombre = "Tu procesador", Grados = datos[0x80], Limite = 93, Mas = mas(0xA0, " MHz") + mas(0x100, " W") });
    if (datos.ContainsKey(0) && datos[0] < 125) l.Add(new Sonda { Nombre = "Tu tarjeta gráfica", Grados = datos[0], Limite = 90, Mas = mas(0x11, " rpm") + mas(0x20, " MHz") + mas(0x61, " W") });
    return l;
  }

  // ---------- la gráfica, por el controlador de pantalla ----------
  [StructLayout(LayoutKind.Sequential)] struct Lista { public uint N; public IntPtr Datos; }
  [StructLayout(LayoutKind.Sequential)] struct Consulta { public uint Asa; public int Tipo; public IntPtr Datos; public uint Tam; }
  [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref Lista l);
  [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Consulta c);
  [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref uint asa);
  static byte[] Preguntar(uint asa, int tipo, int tam) {
    var m = Marshal.AllocHGlobal(tam);
    try {
      var b = new byte[tam];
      Marshal.Copy(b, 0, m, tam);
      var c = new Consulta { Asa = asa, Tipo = tipo, Datos = m, Tam = (uint)tam };
      if (D3DKMTQueryAdapterInfo(ref c) != 0) return null;
      Marshal.Copy(m, b, 0, tam);
      return b;
    } finally { Marshal.FreeHGlobal(m); }
  }
  static List<Sonda> Graficas() {
    var r = new List<Sonda>();
    // D3DKMT_ADAPTERINFO: asa (4), LUID (8, alineado a 4), fuentes (4), mover (4)
    const int uno = 20, max = 16;
    var m = Marshal.AllocHGlobal(uno * max);
    try {
      var l = new Lista { N = max, Datos = m };
      if (D3DKMTEnumAdapters2(ref l) != 0) return r;
      for (int i = 0; i < l.N; i++) {
        var asa = (uint)Marshal.ReadInt32(m, i * uno);
        try { var s = DeGrafica(Preguntar(asa, 62, 64)); if (s != null) r.Add(s); }   // KMTQAITYPE_ADAPTERPERFDATA
        finally { D3DKMTCloseAdapter(ref asa); }
      }
    } finally { Marshal.FreeHGlobal(m); }
    // La misma gráfica puede salir dos veces.
    r = r.GroupBy(s => s.Dice).Select(g => g.First()).ToList();
    for (int i = 1; i < r.Count; i++) r[i].Nombre += " " + (i + 1);
    return r;
  }
  // D3DKMT_ADAPTER_PERFDATA: rpm en 48, consumo en 52 (décimas de % de su máximo) y temperatura en 56 (décimas de grado).
  public static Sonda DeGrafica(byte[] b) {
    if (b == null || b.Length < 60) return null;
    uint rpm = BitConverter.ToUInt32(b, 48), gasto = BitConverter.ToUInt32(b, 52);
    var grados = BitConverter.ToUInt32(b, 56) / 10.0;
    if (grados <= 0 || grados >= 125) return null;   // muchos equipos virtuales y gráficas viejas dan cero
    return new Sonda { Nombre = "Tu tarjeta gráfica", Grados = grados, Limite = 90, Mas = (rpm > 0 && rpm < 20000 ? " · " + rpm + " rpm" : "") + (gasto > 0 && gasto <= 2000 ? " · consumo al " + (gasto / 10) + " %" : "") };
  }

  // ---------- los discos ----------
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFile(string f, uint acceso, uint compartir, IntPtr s, uint modo, uint que, IntPtr p);
  [DllImport("kernel32.dll", SetLastError = true)] static extern bool DeviceIoControl(Microsoft.Win32.SafeHandles.SafeFileHandle h, uint orden, byte[] entra, int ne, byte[] sale, int ns, out int n, IntPtr o);
  static byte[] Propiedad(Microsoft.Win32.SafeHandles.SafeFileHandle h, int id) {
    var entra = new byte[12]; BitConverter.GetBytes(id).CopyTo(entra, 0);
    var sale = new byte[1024]; int n;
    return DeviceIoControl(h, 0x2D1400, entra, entra.Length, sale, sale.Length, out n, IntPtr.Zero) ? sale.Take(n).ToArray() : null;
  }
  static List<Sonda> Discos() {
    var r = new List<Sonda>();
    for (int i = 0; i < 16; i++)
      using (var h = CreateFile(@"\\.\PhysicalDrive" + i, 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero)) {   // acceso 0: ni lee ni escribe el disco
        if (h.IsInvalid) continue;
        var gira = Propiedad(h, 7);
        if (gira == null || gira.Length < 9 || gira[8] != 0) continue;   // a uno de plato, preguntarle podría despertarlo
        var s = DeDisco(Propiedad(h, 52), Modelo(Propiedad(h, 0)));
        if (s != null) r.Add(s);
      }
    return r;
  }
  public static string Modelo(byte[] b) {
    if (b == null || b.Length < 20) return "";
    int en = BitConverter.ToInt32(b, 16), fin = en;
    if (en <= 0 || en >= b.Length) return "";
    while (fin < b.Length && b[fin] != 0) fin++;
    return Encoding.ASCII.GetString(b, en, fin - en).Trim();
  }
  // STORAGE_TEMPERATURE_DATA_DESCRIPTOR: aviso en 10, cuántas en 12 y, desde 24, una de 16 octetos por sensor con los grados en 2.
  public static Sonda DeDisco(byte[] b, string modelo) {
    if (b == null || b.Length < 28 || BitConverter.ToUInt16(b, 12) == 0) return null;
    int grados = BitConverter.ToInt16(b, 26), aviso = BitConverter.ToInt16(b, 10);
    if (grados <= 0 || grados >= 125) return null;
    return new Sonda { Nombre = "Tu disco" + (modelo.Length > 0 ? " " + modelo : ""), Grados = grados, Limite = aviso >= 50 && aviso < 110 ? aviso : 70 };
  }

  // ---------- lo que cuente la placa ----------
  static List<Sonda> Placa() {
    var l = new List<Sonda>();
    try {
      using (var q = new ManagementObjectSearcher("SELECT Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
      using (var r = q.Get()) {
        double mas = 0;
        foreach (ManagementObject o in r) using (o) mas = Math.Max(mas, Convert.ToDouble(o["Temperature"]) - 273.15);
        if (mas > 0 && mas < 125) l.Add(new Sonda { Nombre = "Tu equipo", Grados = mas, Limite = 92 });
      }
    } catch (ManagementException) { }
    return l;
  }
}
