// Revisión del equipo: mira de verdad cada cosa y dice, en llano, qué está bien y qué conviene arreglar. No cambia nada.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using Microsoft.Win32;

sealed class Punto {
  public int Estado;        // 0 bien · 1 se puede mejorar · 2 importante
  public string Texto, Boton, Orden;
}

static class Chequeo {
  public static List<Punto> Hacer(bool soloSeguridad) {
    var l = new List<Punto>();
    Action<int, string, string, string> p = (estado, texto, boton, orden) => l.Add(new Punto { Estado = estado, Texto = texto, Boton = boton, Orden = orden });
    var pasos = new List<Action> { () => Antivirus(p), () => Cortafuegos(p), () => Redirigidas(p), () => Remoto(p), () => Actualizaciones(p) };
    if (!soloSeguridad) pasos.AddRange(new Action[] { () => Discos(p), () => l.AddRange(Diagnostico.Puntos(Diagnostico.Leer())), () => Rendimiento(l), () => Ocupado(p), () => AlEncender(p), () => Limpieza(p) });
    foreach (var paso in pasos)
      try { paso(); } catch (Exception ex) { Registro.Anotar("Revisión: " + ex); }   // lo que Windows no deje mirar no se inventa
    return l.OrderByDescending(x => x.Estado).ToList();
  }

  static void Antivirus(Action<int, string, string, string> p) {
    // Otro antivirus (Avast, Norton…) apaga Defender a propósito: eso no es estar sin protección.
    var otros = new List<string>();
    try {
      using (var q = new ManagementObjectSearcher(@"root\SecurityCenter2", "SELECT displayName FROM AntiVirusProduct"))
      using (var r = q.Get())
        foreach (ManagementObject o in r) using (o) { var n = Convert.ToString(o["displayName"]); if (!n.Contains("Defender")) otros.Add(n); }
    } catch (ManagementException) { }
    var d = Seguridad.Defender();
    if (!true.Equals(d["RealTimeProtectionEnabled"])) {
      if (otros.Count > 0) p(0, "Te protege " + otros[0] + ".", null, null);
      else p(2, "El antivirus de Windows está apagado: nada vigila lo que abres.", "Encenderlo", "windowsdefender://threatsettings");
      return;
    }
    p(0, "El antivirus está encendido.", null, null);
    var firmas = d["AntivirusSignatureLastUpdated"] == null ? (DateTime?)null : ManagementDateTimeConverter.ToDateTime(d["AntivirusSignatureLastUpdated"].ToString());
    if (firmas == null || (DateTime.Now - firmas.Value).TotalDays > 7) p(1, "El antivirus lleva más de una semana sin actualizarse.", "Actualizar el antivirus", "hacer:firmas");
    var ultimo = new[] { "QuickScanEndTime", "FullScanEndTime" }.Where(k => d[k] != null).Select(k => (DateTime?)ManagementDateTimeConverter.ToDateTime(d[k].ToString())).Max();
    if (ultimo == null || (DateTime.Now - ultimo.Value).TotalDays > 30) p(1, "Hace más de un mes que no se buscan virus.", "Buscar virus", "hacer:analizar");
    if (Seguridad.Historial().Contains("(ACTIVA)")) p(2, "Hay un virus sin resolver.", "Ver Seguridad", "pagina:5");
  }
  static void Cortafuegos(Action<int, string, string, string> p) {
    if (Seguridad.Estado().Contains(": INACTIVO")) p(2, "El cortafuegos está apagado en alguna red.", "Encenderlo", "windowsdefender://network");
    else p(0, "El cortafuegos está encendido.", null, null);
  }
  // El archivo hosts puede desviar una web a otro sitio sin que se note.
  public static List<string> Hosts(string texto) {
    return Regex.Matches(texto, @"^[ \t]*(\S+)[ \t]+([^\s#]+)", RegexOptions.Multiline).Cast<Match>().Where(m => !m.Groups[1].Value.StartsWith("#"))
      .Where(m => m.Groups[1].Value != "127.0.0.1" && m.Groups[1].Value != "::1" && m.Groups[1].Value != "0.0.0.0").Select(m => m.Groups[2].Value).ToList();
  }
  static void Redirigidas(Action<int, string, string, string> p) {
    var l = Hosts(File.ReadAllText(Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts")));
    if (l.Count > 0) p(1, "Hay webs desviadas a otra dirección (" + String.Join(", ", l.Take(3)) + "). Si no lo has puesto tú, busca virus.", "Buscar virus", "hacer:analizar");
  }
  static void Remoto(Action<int, string, string, string> p) {
    if (0.Equals(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 1)))
      p(1, "Este equipo admite que entren a distancia (escritorio remoto). Si no lo usas, es mejor apagarlo.", "Ver el escritorio remoto", "ms-settings:remotedesktop");
    if (0.Equals(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 1)))
      p(2, "Windows no pregunta antes de dar permisos de administrador. Cualquier programa puede cambiarlo todo.", "Cambiarlo", "useraccountcontrolsettings.exe");
  }
  public static bool PideReinicio() {
    using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) return k != null;
  }
  static void Actualizaciones(Action<int, string, string, string> p) {
    if (PideReinicio()) p(1, "Hay actualizaciones de Windows que esperan a que reinicies.", "Reiniciar", "hacer:reiniciar");
    var dias = TimeSpan.FromMilliseconds((uint)Environment.TickCount).TotalDays;
    if (dias > 7) p(1, "El equipo lleva " + (int)dias + " días sin reiniciarse.", "Reiniciar", "hacer:reiniciar");
  }
  static void Discos(Action<int, string, string, string> p) {
    foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) {
      double gb = d.AvailableFreeSpace / 1073741824.0, parte = (double)d.AvailableFreeSpace / d.TotalSize;
      var n = d.Name.TrimEnd('\\');
      if (gb < 5 || parte < 0.05) p(2, "Al disco " + n + " solo le quedan " + gb.ToString("0") + " GB. Windows puede fallar o no actualizarse.", "Liberar espacio", "hacer:temporales");
      else if (parte < 0.15) p(1, "El disco " + n + " está casi lleno: quedan " + gb.ToString("0") + " GB.", "Liberar espacio", "hacer:temporales");
      else p(0, "El disco " + n + " tiene sitio: " + gb.ToString("0") + " GB libres.", null, null);
    }
    using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT FriendlyName,HealthStatus FROM MSFT_PhysicalDisk"))
    using (var r = q.Get())
      foreach (ManagementObject o in r)
        using (o) {
          int salud = Convert.ToInt32(o["HealthStatus"]);
          if (salud == 1 || salud == 2) p(2, "Windows avisa de que el disco «" + o["FriendlyName"] + "» está fallando. Copia ya lo importante en otro sitio.", null, null);
        }
  }
  // El disco y el inicio se cuentan aparte, con más detalle.
  static void Rendimiento(List<Punto> l) {
    var m = Diagnostico.Medir(1500);
    var frenos = Diagnostico.Frenos(m).Where(x => x.Orden != "hacer:temporales" && x.Orden != "hacer:inicio").ToList();
    foreach (var x in frenos.Where(x => x.Boton == null)) { x.Boton = "Ver qué gasta"; x.Orden = "hacer:gasta"; }
    l.AddRange(frenos);
    if (frenos.Count == 0) l.Add(new Punto { Texto = "Ahora mismo nada lo frena: procesador al " + Monitor.Pct(m.Cpu) + " y memoria al " + (100 - 100 * m.RamLibre / Math.Max(1, m.RamTotal)) + " %." });
  }
  static void Ocupado(Action<int, string, string, string> p) {
    var i = Espacio.Ultimo ?? Espacio.Mirar();
    if (i.Seguro > 500L << 20) p(1, "Hay " + Espacio.Tam(i.Seguro) + " en el disco que se pueden quitar sin perder nada tuyo.", "Mirar qué ocupa", "hacer:temporales");
  }
  static void AlEncender(Action<int, string, string, string> p) {
    var l = Arranque.Listar().Where(x => x.Activo && x.Nombre != "Horizonte" && x.Nombre != "SecurityHealth").ToList();
    var mb = l.Sum(x => x.Memoria()) >> 20;
    if (l.Count >= 4 || mb > 300) p(1, l.Count + (l.Count == 1 ? " programa se abre solo" : " programas se abren solos") + " al encender" + (mb > 0 ? " y ocupan " + mb + " MB" : "") + ".", "Elegir cuáles", "hacer:inicio");
    else p(0, "Se abren pocos programas al encender.", null, null);
  }
  static void Limpieza(Action<int, string, string, string> p) {
    var faltan = Catalogo.Nivel(2).Count(a => !a.Cambios.All(c => { try { return Nucleo.Verificar(c); } catch (InvalidOperationException) { return true; } }));
    if (faltan > 0) p(1, "Windows todavía enseña anuncios o recoge datos que se pueden apagar.", "Acelerar el equipo", "hacer:acelerar");
    else p(0, "Los anuncios de Windows están apagados.", null, null);
  }

  public static Contestacion Contar(List<Punto> l) {
    var mal = l.Where(x => x.Estado > 0).ToList();
    var r = new Contestacion { Texto = (mal.Count == 0 ? "Todo está bien." : mal.Count == 1 ? "Hay una cosa que mirar:" : "Hay " + mal.Count + " cosas que mirar:") +
      String.Concat(mal.Select(x => "\n" + (x.Estado == 2 ? "‼ " : "• ") + x.Texto)) + (l.Any(x => x.Estado == 0) ? "\n\n✓ " + String.Join(" ", l.Where(x => x.Estado == 0).Select(x => x.Texto)) : "") };
    var solo = new[] { "firmas", "analizar", "acelerar" }.Where(i => mal.Any(x => x.Orden == "hacer:" + i)).ToList();
    if (solo.Count > 1) r.Con("Arreglar lo que se pueda", "varias:" + String.Join(",", solo));
    foreach (var b in mal.Where(x => x.Boton != null).GroupBy(x => x.Orden).Select(g => g.First()).Take(5)) r.Con(b.Boton, b.Orden);
    return r;
  }
}

// ¿Me puedo fiar de este archivo? Quién lo firma, de dónde vino y qué dice el antivirus.
static class Archivo {
  static string Entre(string s) { return "'" + s.Replace("'", "''") + "'"; }
  public static string Ficha(string ruta) {
    var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(ruta);
    var s = Proc.PowerShell("$s=Get-AuthenticodeSignature -LiteralPath " + Entre(ruta) + ";[string]$s.Status;if($s.SignerCertificate){$s.SignerCertificate.GetNameInfo('SimpleName',$false)}")
      .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    var t = Path.GetFileName(ruta) + (String.IsNullOrWhiteSpace(v.FileDescription) ? "" : " es «" + v.FileDescription.Trim() + "»") + ".";
    if (s.Length > 1 && s[0] == "Valid") return t + "\n✓ Lo firma " + s[1] + " y no se ha modificado.";
    if (s.Length > 0 && s[0] == "HashMismatch") return t + "\n‼ La firma no coincide: alguien ha cambiado el archivo. No lo abras.";
    return t + "\n• No está firmado: no se puede saber quién lo ha hecho. Ábrelo solo si te fías de dónde lo sacaste.";
  }
  static readonly string[] Ejecutables = { ".exe", ".msi", ".dll", ".ps1", ".vbs", ".js", ".bat", ".cmd", ".scr", ".com", ".sys", ".msix", ".appx", ".cat", ".hta", ".jar", ".lnk" };
  public static Contestacion Mirar(string ruta) {
    if (Directory.Exists(ruta)) return new Contestacion { Texto = "Es una carpeta: " + ruta }.Con("Buscar virus en ella", "hacer:archivo-virus|" + ruta);
    if (!File.Exists(ruta)) return "No encuentro ese archivo.";
    var ext = Path.GetExtension(ruta).ToLowerInvariant();
    string t;
    if (Ejecutables.Contains(ext)) t = ext == ".exe" || ext == ".msi" || ext == ".dll" || ext == ".sys" ? Ficha(ruta) : Path.GetFileName(ruta) + ".\n• Es un archivo que ejecuta cosas al abrirlo, no un documento.";
    else t = Path.GetFileName(ruta) + ", " + Tamano(new FileInfo(ruta).Length) + ".";
    // «factura.pdf.exe»: un truco clásico para que parezca un documento.
    if (Ejecutables.Contains(ext) && Regex.IsMatch(ruta, @"\.(pdf|docx?|xlsx?|jpe?g|png|txt|mp[34]|zip)\s*\.\w+$", RegexOptions.IgnoreCase)) t += "\n‼ Se hace pasar por otro tipo de archivo. Es un truco muy usado por los virus: no lo abras.";
    var origen = Proc.PowerShell("Get-Content -LiteralPath " + Entre(ruta) + " -Stream Zone.Identifier -ErrorAction SilentlyContinue;exit 0");
    var de = Regex.Match(origen, @"HostUrl=https?://([^/\s]+)");
    if (de.Success) t += "\nSe descargó de " + de.Groups[1].Value + "."; else if (origen.Contains("ZoneId=3")) t += "\nVino de internet.";
    return new Contestacion { Texto = t }.Con("Buscar virus en él", "hacer:archivo-virus|" + ruta);
  }
  static string Tamano(long b) { return b >= 1 << 20 ? (b >> 20) + " MB" : (b >> 10) + " KB"; }
  public static Contestacion Analizar(string ruta) {
    if (!File.Exists(ruta) && !Directory.Exists(ruta)) return "No encuentro ese archivo.";
    var desde = DateTime.Now.AddSeconds(-2);
    Seguridad.Analizar(3, ruta);
    if (!Directory.Exists(ruta) && !File.Exists(ruta)) return new Contestacion { Texto = "‼ El antivirus ha quitado " + Path.GetFileName(ruta) + ": era peligroso." }.Con("Ver Seguridad", "pagina:5");
    var malas = Seguridad.Detecciones(ruta, desde);
    return malas == 0 ? (Contestacion)("✓ El antivirus no ha encontrado nada malo en " + Path.GetFileName(ruta) + ".")
      : new Contestacion { Texto = "‼ El antivirus ha encontrado algo peligroso. No lo abras." }.Con("Ver Seguridad", "pagina:5");
  }
}
