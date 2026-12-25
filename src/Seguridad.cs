// Solo Microsoft Defender y el cortafuegos de Windows: se consultan, nunca se desactivan.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

static class Seguridad {
  const string Ambito = @"root\Microsoft\Windows\Defender";

  public static Dictionary<string, object> Defender() {
    using (var q = new ManagementObjectSearcher(Ambito, "SELECT * FROM MSFT_MpComputerStatus"))
    using (var r = q.Get())
      foreach (ManagementObject o in r)
        using (o) return o.Properties.Cast<PropertyData>().ToDictionary(p => p.Name, p => p.Value);
    throw new InvalidOperationException("Defender no devolvió información.");
  }
  static string Fecha(object d) {
    return d == null ? "nunca" : ManagementDateTimeConverter.ToDateTime(d.ToString()).ToString("dd/MM/yyyy HH:mm");
  }
  static string Si(object b) { return b is bool ? ((bool)b ? "Activa" : "INACTIVA") : "no disponible"; }

  public static string Estado() {
    var t = new StringBuilder();
    try {
      var d = Defender();
      t.AppendLine("Antivirus: " + Si(d["AntivirusEnabled"]));
      t.AppendLine("Protección en tiempo real: " + Si(d["RealTimeProtectionEnabled"]));
      t.AppendLine("Protección contra alteraciones: " + Si(d["IsTamperProtected"]));
      t.AppendLine("Versión de firmas: " + d["AntivirusSignatureVersion"] + " (" + Fecha(d["AntivirusSignatureLastUpdated"]) + ")");
      t.AppendLine("Último análisis rápido: " + Fecha(d["QuickScanEndTime"]));
      t.AppendLine("Último análisis completo: " + Fecha(d["FullScanEndTime"]));
    } catch (ManagementException ex) { t.AppendLine("Defender: no disponible (" + ex.Message + ")"); }
    try {
      dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
      try {
        foreach (var p in new[] { Tuple.Create(1, "Dominio"), Tuple.Create(2, "Privado"), Tuple.Create(4, "Público") }) {
          bool activo = fw.FirewallEnabled[p.Item1];
          t.AppendLine("Cortafuegos " + p.Item2 + ": " + (activo ? "Activo" : "INACTIVO"));
        }
      } finally { Marshal.FinalReleaseComObject(fw); }
    } catch (COMException) { t.AppendLine("Cortafuegos: no disponible"); }
    return t.ToString().TrimEnd();
  }

  // Los tres cortafuegos en una línea si están iguales, y sin el número de versión.
  public static List<string> Resumir(string estado) {
    var l = estado.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"^Versión de firmas: \S+ \((.+)\)$", "Lista de virus del $1").Replace("Antivirus: Activa", "Antivirus: Activo")).ToList();
    var muros = l.Where(x => x.StartsWith("Cortafuegos ", StringComparison.Ordinal)).ToList();
    if (muros.Count > 1 && muros.All(x => x.EndsWith(": Activo", StringComparison.Ordinal))) { l = l.Except(muros).ToList(); l.Insert(Math.Min(3, l.Count), "Cortafuegos: Activo en todas las redes"); }
    return l;
  }

  // 1 rápido, 2 completo, 3 carpeta. La llamada espera a que Defender termine.
  public static string Analizar(int tipo, string ruta) {
    // Mientras hace otro análisis, Defender rechaza el nuevo con un error que no dice nada: se espera un poco.
    for (int i = 0; ; i++)
      try { return Pedir(tipo, ruta); }
      catch (ManagementException ex) {
        Registro.Anotar("Defender: " + ex.Message);
        if (i == 15) throw new InvalidOperationException("El antivirus está ocupado con otro análisis. Prueba dentro de un rato.");
        System.Threading.Thread.Sleep(3000);
      }
  }
  static string Pedir(int tipo, string ruta) {
    using (var clase = new ManagementClass(Ambito + ":MSFT_MpScan"))
    using (var entrada = clase.GetMethodParameters("Start")) {
      entrada["ScanType"] = (byte)tipo;
      if (tipo == 3) entrada["ScanPath"] = ruta;
      var opciones = new InvokeMethodOptions { Timeout = TimeSpan.FromHours(6) };
      using (var salida = clase.InvokeMethod("Start", entrada, opciones)) {
        // Defender puede no devolver objeto de salida cuando todo va bien.
        uint codigo = salida == null ? 0 : Convert.ToUInt32(salida["ReturnValue"] ?? 0);
        if (codigo != 0) throw new InvalidOperationException("Defender rechazó el análisis (código " + codigo + ").");
      }
    }
    Registro.Anotar("Análisis de Defender tipo " + tipo + " terminado");
    return "Análisis terminado. Revisa el historial de amenazas.";
  }

  public static void ActualizarFirmas() {
    using (var clase = new ManagementClass(Ambito + ":MSFT_MpSignature"))
    using (var entrada = clase.GetMethodParameters("Update"))
      clase.InvokeMethod("Update", entrada, new InvokeMethodOptions { Timeout = TimeSpan.FromMinutes(10) });
    Registro.Anotar("Firmas de Defender al día");
  }
  // Cuántas veces ha encontrado Defender algo en esa ruta desde una hora dada.
  public static int Detecciones(string ruta, DateTime desde) {
    int n = 0;
    using (var q = new ManagementObjectSearcher(Ambito, "SELECT * FROM MSFT_MpThreatDetection"))
    using (var r = q.Get())
      foreach (ManagementObject o in r)
        using (o) {
          var donde = o["Resources"] as string[];
          var cuando = o["InitialDetectionTime"];
          if (donde != null && cuando != null && ManagementDateTimeConverter.ToDateTime(cuando.ToString()) >= desde &&
              donde.Any(d => d.IndexOf(ruta, StringComparison.OrdinalIgnoreCase) >= 0)) n++;
        }
    return n;
  }

  public static string Historial() {
    var t = new StringBuilder();
    try {
      using (var q = new ManagementObjectSearcher(Ambito, "SELECT * FROM MSFT_MpThreat"))
      using (var r = q.Get()) {
        foreach (ManagementObject o in r)
          using (o) t.AppendLine("Amenaza: " + o["ThreatName"] + (Convert.ToBoolean(o["IsActive"]) ? " (ACTIVA)" : " (resuelta)"));
        if (t.Length == 0) t.AppendLine("Defender no registra amenazas.");
      }
    } catch (ManagementException) { t.AppendLine("Amenazas: no disponible."); }
    t.AppendLine();
    t.AppendLine("Actividad reciente:");
    var tipos = new Dictionary<int, string> { { 1000, "Análisis iniciado" }, { 1001, "Análisis terminado" },
      { 1002, "Análisis interrumpido" }, { 1116, "Amenaza detectada" }, { 1117, "Acción aplicada" }, { 1118, "Error al actuar" } };
    try {
      var consulta = new EventLogQuery("Microsoft-Windows-Windows Defender/Operational", PathType.LogName,
        "*[System[" + String.Join(" or ", tipos.Keys.Select(k => "EventID=" + k)) + "]]") { ReverseDirection = true };
      using (var lector = new EventLogReader(consulta))
        for (int i = 0; i < 15; i++)
          using (var e = lector.ReadEvent()) {
            if (e == null) break;
            t.AppendLine(String.Format("{0:dd/MM HH:mm}  {1}", e.TimeCreated, tipos[e.Id]));
          }
    } catch (EventLogException) { t.AppendLine("no disponible"); }
    catch (UnauthorizedAccessException) { t.AppendLine("no disponible sin permisos"); }
    return t.ToString().TrimEnd();
  }
}
