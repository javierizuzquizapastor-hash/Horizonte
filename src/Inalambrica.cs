// Mejorar el Wi-Fi: lo que Windows deja cambiar con efecto real (ahorro de energía, búsquedas al jugar) y lo que conviene
// mirar en casa (banda, señal y canal). Sin trucos del registro ni de TCP: no se notan.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Controls;

sealed class Antena {
  public string Nombre = "", Seguridad = "";
  public int Senal, Canal;
  public double GHz, Mbps;
  public string Banda { get { return GHz > 5.5 ? "6 GHz" : GHz > 3 ? "5 GHz" : "2,4 GHz"; } }
}

static class Inalambrica {
  public const string Ahorro = "19cbb8fa-5279-450e-9fac-8a3d5fedd0c1|12bbebe6-58d6-4636-95bb-3217ef867c1a";

  // ---------- leer lo que dice netsh ----------
  // Vale para «show interfaces» y «show networks mode=bssid»: una antena por cada nombre o BSSID con señal.
  public static List<Antena> Entender(string salida) {
    var l = new List<Antena>();
    Antena a = null;
    string nombre = "", seguridad = "";
    foreach (var r in (salida ?? "").Split('\n').Select(x => x.TrimEnd('\r'))) {
      var m = Regex.Match(r, @"^\s*SSID(?: \d+)?\s*: ?(.*)$");
      if (m.Success) { nombre = m.Groups[1].Value.Trim(); seguridad = ""; a = null; if (!r.StartsWith("SSID")) l.Add(a = new Antena { Nombre = nombre }); continue; }
      m = Regex.Match(r, @"^\s*(?:Autenticaci\S*n|Authentication)\s*:\s*(.+)$");
      if (m.Success) { seguridad = m.Groups[1].Value.Trim(); if (a != null) a.Seguridad = seguridad; continue; }
      if (Regex.IsMatch(r, @"^\s*BSSID \d+\s*:")) { l.Add(a = new Antena { Nombre = nombre, Seguridad = seguridad }); continue; }
      if (a == null) continue;
      m = Regex.Match(r, @":\s*(\d{1,3})\s*%\s*$"); if (m.Success) a.Senal = int.Parse(m.Groups[1].Value);
      m = Regex.Match(r, @":\s*([\d.,]+) GHz"); if (m.Success) a.GHz = Numero(m.Groups[1].Value);
      m = Regex.Match(r, @"^\s*(?:Canal|Channel)\s*:\s*(\d+)\s*$"); if (m.Success) a.Canal = int.Parse(m.Groups[1].Value);
      m = Regex.Match(r, @"\(Mbps\)\s*:\s*([\d.,]+)"); if (m.Success) a.Mbps = Math.Max(a.Mbps, Numero(m.Groups[1].Value));
    }
    foreach (var x in l.Where(x => x.GHz == 0)) x.GHz = x.Canal > 14 ? 5 : 2.4;   // los Windows de antes no dicen la banda
    return l.Where(x => x.Senal > 0 && x.Canal > 0).ToList();
  }
  static double Numero(string s) { double d; return double.TryParse(s.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : 0; }

  // ---------- aconsejar ----------
  // Una red ya guardada, con contraseña y claramente mejor que la de ahora; null si no la hay.
  public static string Mejor(Antena yo, List<Antena> cerca, ICollection<string> guardadas) {
    var x = cerca.Where(a => a.Nombre != yo.Nombre && a.Seguridad.Length > 0 && guardadas.Contains(a.Nombre) && !Red.Abierta(new Wifi { Seguridad = a.Seguridad }) &&
      (a.GHz > 3 && yo.GHz < 3 && a.Senal >= 55 || yo.Senal < 40 && a.Senal >= yo.Senal + 25)).OrderByDescending(a => a.Senal).FirstOrDefault();
    return x == null ? null : x.Nombre;
  }
  static int Vecinos(IEnumerable<Antena> otras, int canal) { return otras.Count(a => a.GHz < 3 && Math.Abs(a.Canal - canal) < 5); }
  public static string Consejo(Antena yo, List<Antena> cerca) {
    var t = "Estás en «" + yo.Nombre + "»: señal del " + yo.Senal + " %, " + yo.Banda + ", canal " + yo.Canal + (yo.Mbps > 0 ? ", hasta " + yo.Mbps.ToString("0") + " Mbps" : "") + ".";
    var l = new List<string>();
    if (yo.Senal < 50) l.Add("La señal es floja: acerca el equipo al router, quita obstáculos o usa cable.");
    if (yo.GHz < 3 && cerca.Any(a => a.Nombre == yo.Nombre && a.GHz > 3 && a.Senal >= 55))
      l.Add("Tu router también da 5 GHz con el mismo nombre, que es más rápido. Si el equipo no salta solo, desconecta y vuelve a conectar, o pon en el router un nombre distinto a cada banda.");
    if (yo.GHz < 3) {
      var otras = cerca.Where(a => a.Nombre != yo.Nombre).ToList();
      var bueno = new[] { 1, 6, 11 }.OrderBy(c => Vecinos(otras, c)).First();
      if (Vecinos(otras, yo.Canal) >= Vecinos(otras, bueno) + 3) l.Add("Tu canal está lleno: " + Vecinos(otras, yo.Canal) + " redes vecinas lo pisan. En los ajustes del router, elige el canal " + bueno + ".");
    }
    if (l.Count == 0) l.Add("Por este lado no hay nada que mejorar.");
    return t + "\n" + String.Join("\n", l);
  }

  // ---------- hacerlo ----------
  static string Respuesta(Tuple<double, double, int> c) { return c.Item1.ToString("0.0") + " ms (varía " + c.Item2.ToString("0.0") + ")"; }
  // Mira, quita el ahorro de energía y dice si se ha notado. El segundo valor es la red a la que conviene cambiar.
  public static Tuple<string, string> Mejorar() {
    if (!Red.HayWifi()) return Tuple.Create("Este equipo no tiene Wi-Fi, así que no hay nada que mejorar ahí.", (string)null);
    var router = Conexion.Router();
    var antes = router == null ? null : Conexion.Cuentas(Conexion.Llamar(router, 20));
    bool cambia = Nucleo.Aplicar("wifi", "Wi-Fi sin ahorro de energía", Espera.Cambios(Ahorro, 0)) > 0;
    var t = cambia ? "He quitado el ahorro de energía del Wi-Fi: contesta antes, aunque con batería gasta un poco más." : "El ahorro de energía del Wi-Fi ya estaba quitado.";
    if (cambia) {
      var ahora = router == null ? null : Conexion.Cuentas(Conexion.Llamar(router, 20));
      if (antes != null && antes.Item3 < 20 && ahora.Item3 < 20) t += "\nRespuesta del router: antes " + Respuesta(antes) + ", ahora " + Respuesta(ahora) + ".";
    }
    try {
      var yo = Entender(Proc.Salida("netsh.exe", "wlan show interfaces", 20000)).FirstOrDefault();
      if (yo == null) return Tuple.Create(t + "\nAhora no estás conectado por Wi-Fi.", (string)null);
      var cerca = Entender(Proc.Salida("netsh.exe", "wlan show networks mode=bssid", 20000));
      var otra = Mejor(yo, cerca, Red.Guardadas());
      return Tuple.Create(t + "\n" + Consejo(yo, cerca) + (otra == null ? "" : "\n«" + otra + "» te iría mejor, y ya tienes su contraseña guardada."), otra);
    } catch (InvalidOperationException ex) {
      Registro.Anotar("Wi-Fi: " + ex.Message);
      return Tuple.Create(t + "\nWindows no deja ver las redes. Comprueba que la ubicación esté permitida para aplicaciones de escritorio.", (string)null);
    }
  }
  // El nombre de una red lo pone cualquiera: solo se cambia a las guardadas.
  public static string Cambiar(string nombre) {
    if (!Red.Guardadas().Contains(nombre)) return "Esa red no está guardada en este equipo. Elígela en la lista de redes.";
    Red.Conectar(new Wifi { Nombre = nombre }, null);
    return "Cambiando a «" + nombre + "».";
  }

  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Mejorar el Wi-Fi");
    var estado = Ui.Texto(en, "Quita el ahorro de energía del Wi-Fi y mira la señal, la banda y el canal. Al jugar con el modo juego, además, Windows deja de buscar redes, que puede dar tirones.");
    var f = new WrapPanel();
    Button volver = null;
    Piezas.Tarea(en, "Mejorar ahora", estado, d => Mejorar(), r => {
      estado.Text = r.Item1;
      f.Children.Clear();
      if (r.Item2 != null) Ui.Boton(f, "Cambiar a «" + r.Item2 + "»", () => estado.Text = Cambiar(r.Item2));
      if (Nucleo.HayVivos("wifi")) volver = Ui.Boton(f, "Deshacer", () => { Nucleo.Revertir(e => e.Grupo == "wifi"); f.Children.Remove(volver); estado.Text = "Hecho: el Wi-Fi vuelve a ahorrar energía como antes."; });
    }).Style = Estilo.De("Principal");
    en.Children.Add(f);
  }

  // ---------- al jugar ----------
  // Pide a Windows que no busque otras redes: cada búsqueda corta la conexión un instante. Se apaga solo si se pierde la red.
  [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int version, IntPtr r, out int negociada, out IntPtr h);
  [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr h, IntPtr r);
  [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr h, IntPtr r, out IntPtr lista);
  [DllImport("wlanapi.dll")] static extern int WlanSetInterface(IntPtr h, ref Guid cual, int que, int largo, ref int dato, IntPtr r);
  [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
  static IntPtr abierto;
  public static void SinBuscar(bool si) {
    if (!si) {
      if (abierto == IntPtr.Zero) return;
      Pedir(0);
      WlanCloseHandle(abierto, IntPtr.Zero); abierto = IntPtr.Zero;
      return;
    }
    int v;
    if (abierto != IntPtr.Zero || !Red.HayWifi() || WlanOpenHandle(2, IntPtr.Zero, out v, out abierto) != 0) return;
    Pedir(1);
  }
  static void Pedir(int valor) {
    IntPtr lista;
    if (WlanEnumInterfaces(abierto, IntPtr.Zero, out lista) != 0) return;
    try {
      // Cabecera de 8 bytes; cada adaptador: identificador (16), nombre (512) y estado (4; 1 = conectado).
      for (int i = 0; i < Marshal.ReadInt32(lista); i++) {
        var p = lista + 8 + i * 532;
        if (Marshal.ReadInt32(p, 528) != 1) continue;
        var cual = (Guid)Marshal.PtrToStructure(p, typeof(Guid));
        int err = WlanSetInterface(abierto, ref cual, 3, 4, ref valor, IntPtr.Zero);   // 3 = media_streaming_mode
        Registro.Anotar("Wi-Fi " + (valor == 1 ? "sin búsquedas al jugar" : "como antes") + (err == 0 ? "." : ": el adaptador no lo admite (" + err + ")."));
      }
    } finally { WlanFreeMemory(lista); }
  }
}
