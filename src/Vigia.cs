// Seguridad y privacidad a la vista: quién usa la cámara, con quién hablan los programas, extensiones, copias y protección.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

static class Vigia {
  // ---------- cámara, micrófono y ubicación ----------
  public sealed class Uso { public string Que, Quien, Clave; public DateTime Ultima; public bool Ahora, Permitido, DeTienda; }
  const string Permisos = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
  public static readonly string[][] Sentidos = { new[] { "webcam", "Cámara", "\uE722" }, new[] { "microphone", "Micrófono", "\uE720" }, new[] { "location", "Ubicación", "\uE707" } };
  static DateTime Fecha(object o) { return o is long && (long)o > 0 ? DateTime.FromFileTime((long)o) : DateTime.MinValue; }
  public static List<Uso> Usos(string que) {
    var l = new List<Uso>();
    using (var k = Registry.CurrentUser.OpenSubKey(Permisos + que)) {
      if (k == null) return l;
      Action<RegistryKey, string, bool> leer = (donde, n, tienda) => {
        using (var a = donde.OpenSubKey(n)) {
          var u = new Uso { Que = que, DeTienda = tienda, Permitido = a.GetValue("Value") as string != "Deny", Ultima = Fecha(a.GetValue("LastUsedTimeStart")), Ahora = a.GetValue("LastUsedTimeStart") is long && (long)a.GetValue("LastUsedTimeStart") > 0 && a.GetValue("LastUsedTimeStop") is long && (long)a.GetValue("LastUsedTimeStop") == 0 };
          u.Quien = tienda ? Regex.Replace(n.Split('_')[0], @"^(Microsoft\.|MicrosoftWindows\.|[A-Z0-9]+\.)", "") : Path.GetFileNameWithoutExtension(n.Replace('#', '\\'));
          u.Clave = @"HKCU\" + Permisos + que + "\\" + (tienda ? "" : "NonPackaged\\") + n;
          l.Add(u);
        }
      };
      foreach (var n in k.GetSubKeyNames()) if (n != "NonPackaged") leer(k, n, true);
      using (var np = k.OpenSubKey("NonPackaged")) if (np != null) foreach (var n in np.GetSubKeyNames()) leer(np, n, false);
    }
    return l.OrderByDescending(u => u.Ahora).ThenByDescending(u => u.Ultima).ToList();
  }
  public static void VistaPermisos(Panel en, Ventana v) {
    en.Children.Clear();
    Ui.Rotulo(en, "Cámara, micrófono y ubicación");
    foreach (var s in Sentidos) {
      var usos = Usos(s[0]).Where(u => u.Ultima > DateTime.MinValue || u.Ahora).Take(6).ToList();
      Ui.Rotulo(en, s[1] + (usos.Any(u => u.Ahora) ? " · la están usando ahora" : ""));
      if (usos.Count == 0) Ui.Texto(en, "Nadie todavía.");
      foreach (var uno in usos) {
        var u = uno;
        var cuando = u.Ahora ? "en uso ahora mismo" : "última vez, " + u.Ultima.ToString("d/M/yyyy HH:mm");
        // Windows solo obedece este permiso, programa a programa, en las aplicaciones de la Tienda.
        if (u.DeTienda) Piezas.Renglon(en, u.Quien + (u.Permitido ? "" : " · bloqueada"), cuando, Piezas.Acc(u.Permitido ? "\uE711" : "\uE73E", (u.Permitido ? "No dejar a " : "Dejar a ") + u.Quien, () => { Nucleo.Aplicar("permisos", s[1] + " de " + u.Quien, new[] { Cambio.Texto(u.Clave, "Value", u.Permitido ? "Deny" : "Allow") }); VistaPermisos(en, v); }));
        else Piezas.Renglon(en, u.Quien, cuando);
      }
      var destino = "ms-settings:privacy-" + s[0];
      Ui.Boton(en, "Quién tiene permiso", () => Lanzador.Uri(destino)).HorizontalAlignment = HorizontalAlignment.Left;
    }
  }
  public static string EnUso() { return String.Join("; ", Sentidos.Take(2).Select(s => { var u = Usos(s[0]).Where(x => x.Ahora).Select(x => x.Quien).ToList(); return u.Count == 0 ? null : s[1] + ": " + String.Join(", ", u); }).Where(x => x != null)); }

  // ---------- conexiones ----------
  public static bool Casa(IPAddress ip) {
    if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) return true;
    var b = ip.GetAddressBytes();
    return b.Length == 4 ? b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] < 32 || b[0] == 169 && b[1] == 254 : (b[0] & 0xFE) == 0xFC;
  }
  // Programa y a cuántos sitios de fuera está conectado, según netstat -no.
  public static Dictionary<int, HashSet<string>> Conexiones(string netstat) {
    var r = new Dictionary<int, HashSet<string>>();
    foreach (Match m in Regex.Matches(netstat, @"^\s*TCP\s+\S+\s+(\S+):(\d+)\s+(?:ESTABLISHED|ESTABLECID[AO])\s+(\d+)\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)) {
      IPAddress ip;
      if (!IPAddress.TryParse(m.Groups[1].Value.Trim('[', ']'), out ip) || Casa(ip)) continue;
      int pid = int.Parse(m.Groups[3].Value);
      if (!r.ContainsKey(pid)) r[pid] = new HashSet<string>();
      r[pid].Add(ip.ToString());
    }
    return r;
  }
  public static void VistaConexiones(Panel en, Ventana v) {
    en.Children.Clear();
    Ui.Rotulo(en, "Quién está usando internet");
    var estado = Ui.Texto(en, "");
    Piezas.Correr(null, estado, d => Conexiones(Proc.Salida("netstat.exe", "-no")).Select(x => { string n = "sistema"; try { using (var p = Process.GetProcessById(x.Key)) n = p.ProcessName; } catch (ArgumentException) { } return Tuple.Create(n, x.Value); }).GroupBy(x => x.Item1).Select(g => Tuple.Create(g.Key, g.SelectMany(x => x.Item2).Distinct().ToList())).OrderByDescending(x => x.Item2.Count).ToList(), l => {
      estado.Text = l.Count == 0 ? "Ahora mismo ningún programa está conectado a internet." : "Programas conectados ahora a sitios de internet. Tener varios es normal, sobre todo en navegadores.";
      foreach (var uno in l) {
        var x = uno;
        Piezas.Renglon(en, Sol.Mayuscula(Diagnostico.Quien(x.Item1)), x.Item2.Count == 1 ? "1 sitio: " + x.Item2[0] : x.Item2.Count + " sitios: " + String.Join(", ", x.Item2.Take(3)), Piezas.Acc("\uE946", "Qué es " + x.Item1, () => { v.AbrirAsistente(); Cerebro.Cumplir("hacer:proceso|" + x.Item1, v); }));
      }
      Ui.Boton(en, "Mirar otra vez", () => VistaConexiones(en, v)).HorizontalAlignment = HorizontalAlignment.Left;
    });
  }

  // ---------- extensiones del navegador ----------
  public static List<string[]> Extensiones(string perfiles) {   // nombre, lo que puede hacer, atención
    var l = new List<string[]>();
    if (!Directory.Exists(perfiles)) return l;
    foreach (var perfil in Directory.GetDirectories(perfiles).Where(p => Directory.Exists(Path.Combine(p, "Extensions"))))
      foreach (var ext in Directory.GetDirectories(Path.Combine(perfil, "Extensions"))) {
        var man = Directory.GetDirectories(ext).OrderByDescending(x => x).Select(x => Path.Combine(x, "manifest.json")).FirstOrDefault(File.Exists);
        if (man == null) continue;
        try {
          var j = new JavaScriptSerializer { MaxJsonLength = 20 << 20 }.Deserialize<Dictionary<string, object>>(File.ReadAllText(man));
          var n = Convert.ToString(j.ContainsKey("name") ? j["name"] : "");
          var clave = Regex.Match(n, @"^__MSG_(\w+)__$");
          if (clave.Success) foreach (var idioma in new[] { Idioma.Codigo, Idioma.Ingles ? "en_US" : "es_419", Convert.ToString(j.ContainsKey("default_locale") ? j["default_locale"] : "en") }) {
            var f = Path.Combine(Path.GetDirectoryName(man), "_locales", idioma, "messages.json");
            if (!File.Exists(f)) continue;
            var m = new JavaScriptSerializer().Deserialize<Dictionary<string, Dictionary<string, object>>>(File.ReadAllText(f)).FirstOrDefault(x => x.Key.Equals(clave.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
            if (m.Value != null && m.Value.ContainsKey("message")) { n = Convert.ToString(m.Value["message"]); break; }
          }
          var todo = File.ReadAllText(man);
          bool todas = Regex.IsMatch(todo, "<all_urls>|\"(\\*|https?)://\\*/\\*?\"");
          var puede = new List<string>();
          if (todas) puede.Add("ver y cambiar todas las páginas");
          if (todo.Contains("\"history\"")) puede.Add("leer tu historial");
          if (todo.Contains("\"cookies\"")) puede.Add("usar tus sesiones");
          if (todo.Contains("\"clipboardRead\"")) puede.Add("leer lo que copias");
          if (todo.Contains("\"nativeMessaging\"")) puede.Add("hablar con programas del equipo");
          if (n.Length > 0 && !n.StartsWith("__") && !l.Any(x => x[0] == n)) l.Add(new[] { n, puede.Count == 0 ? "Permisos pequeños" : "Puede " + String.Join(", ", puede), puede.Count > 1 ? "si" : "" });
        } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
      }
    return l.OrderByDescending(x => x[2]).ThenBy(x => x[0]).ToList();
  }
  public static void VistaExtensiones(Panel en, Ventana v) {
    Ui.Rotulo(en, "Extensiones del navegador");
    Ui.Texto(en, "Una extensión puede ver lo que haces en las páginas. Quita las que no uses o no recuerdes haber puesto.");
    var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    bool alguna = false;
    foreach (var n in new[] { new[] { "Edge", @"Microsoft\Edge\User Data", "microsoft-edge:edge://extensions" }, new[] { "Chrome", @"Google\Chrome\User Data", null }, new[] { "Brave", @"BraveSoftware\Brave-Browser\User Data", null } }) {
      var l = Extensiones(Path.Combine(local, n[1]));
      if (l.Count == 0) continue;
      alguna = true;
      Ui.Rotulo(en, n[0]);
      foreach (var x in l) Piezas.Renglon(en, x[0], x[1]);
      Ui.Texto(en, "Se quitan en " + n[0] + ": menú, Extensiones.");
    }
    if (!alguna) Ui.Texto(en, "No hay extensiones en Edge, Chrome ni Brave.");
  }

  // ---------- copias ----------
  public sealed class Plan_ { public string Disco = ""; public List<string> Carpetas = new List<string>(); public DateTime Ultima; }
  static string FicheroCopia { get { return Entorno.Ruta("copias.json"); } }
  public static Plan_ Copia() { return Guardado.Leer<Plan_>(FicheroCopia); }
  // Solo añade y actualiza: nunca borra nada en el disco de copia, ni lo que ya no está en el equipo.
  // Cómo se llama una carpeta dentro de la copia. Sale de su ruta, para que dos «Fotos» de sitios distintos no se mezclen.
  public static string Nombre(string carpeta) {
    var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\";
    var c = carpeta.TrimEnd('\\');
    return (c.StartsWith(perfil, StringComparison.OrdinalIgnoreCase) ? c.Substring(perfil.Length) : c).Replace(":", "").Trim('\\').Replace("\\", " - ");
  }
  public static int Copiar(IEnumerable<string> carpetas, string destino, Action<string> decir) {
    int fallos = 0;
    foreach (var c in carpetas.Where(Directory.Exists)) {
      if ((destino.TrimEnd('\\') + "\\").StartsWith(c.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) { fallos++; continue; }   // se copiaría dentro de sí misma
      decir("Copiando " + Nombre(c) + "…");
      bool disco = c.TrimEnd('\\').EndsWith(":", StringComparison.Ordinal);   // un disco entero: «D:» a secas sería otra cosa, y su raíz está oculta
      using (var p = Process.Start(new ProcessStartInfo(Entorno.Sistema("robocopy.exe"), "\"" + c.TrimEnd('\\') + (disco ? "\\." : "") + "\" \"" + Path.Combine(destino, Nombre(c)) + "\" /E /XO /XJ /R:1 /W:1 /NP /NFL /NDL /NJH /NJS" + (disco ? " /A-:SH /XD \"System Volume Information\" $RECYCLE.BIN" : "")) { UseShellExecute = false, CreateNoWindow = true })) {
        p.WaitForExit();
        if (p.ExitCode >= 8) fallos++;   // por debajo de 8, robocopy ha ido bien
      }
    }
    return fallos;
  }
  public static void VistaCopias(Panel en, Ventana v) {
    en.Children.Clear();
    Ui.Rotulo(en, "Copia de seguridad");
    var p = Copia();
    var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if (p.Carpetas.Count == 0) p.Carpetas = new[] { Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyPictures }.Select(Environment.GetFolderPath).Where(Directory.Exists).ToList();
    Ui.Texto(en, "Guarda tus carpetas en un USB o disco externo. Solo copia lo nuevo y lo cambiado, y nunca borra nada de la copia.");
    var estado = Ui.Texto(en, p.Ultima > DateTime.MinValue ? "Última copia: " + p.Ultima.ToLocalTime().ToString("d/M/yyyy HH:mm") + "." : "Aún no has hecho ninguna.");
    foreach (var una in p.Carpetas.ToList()) { var c = una; Piezas.Renglon(en, Nombre(c), c, Piezas.Acc("\uE711", "Quitar " + Nombre(c), () => { p.Carpetas.Remove(c); Guardado.Escribir(FicheroCopia, p); VistaCopias(en, v); })); }
    var fila = new WrapPanel();
    en.Children.Add(fila);
    Button hacer = null;
    hacer = Ui.Boton(fila, "Hacer la copia", () => {
      var d = Directory.Exists(p.Disco) ? p.Disco : Piezas.Carpeta();
      if (d == null) return;
      if (String.Equals(Path.GetPathRoot(d), Path.GetPathRoot(perfil), StringComparison.OrdinalIgnoreCase)) { estado.Text = "Elige otro disco: una copia en el mismo no sirve si se estropea."; return; }
      var ahi = p.Carpetas.FirstOrDefault(c => String.Equals(Path.GetPathRoot(c), Path.GetPathRoot(d), StringComparison.OrdinalIgnoreCase));
      if (ahi != null) { estado.Text = "«" + ahi + "» ya está en ese disco. Elige otro o quítala de la lista."; p.Disco = ""; return; }
      p.Disco = d;
      var destino = Path.Combine(d, "Copia de Horizon PC");
      Directory.CreateDirectory(destino);
      Piezas.Correr(hacer, estado, x => Copiar(p.Carpetas, destino, x), fallos => { if (fallos == 0) { p.Ultima = DateTime.UtcNow; Guardado.Escribir(FicheroCopia, p); } estado.Text = fallos == 0 ? "Copia hecha en " + destino + "." : "Algunos archivos no se han podido copiar: puede faltar espacio o estar abiertos. Cierra programas y repite."; });
    });
    hacer.Style = Estilo.De("Principal");
    Ui.Boton(fila, "Añadir carpeta", () => { var c = Piezas.Carpeta(perfil); if (c != null && !p.Carpetas.Contains(c)) { p.Carpetas.Add(c); Guardado.Escribir(FicheroCopia, p); VistaCopias(en, v); } });
    Ui.Boton(fila, "Cambiar de disco", () => { p.Disco = ""; Guardado.Escribir(FicheroCopia, p); estado.Text = "Pulsa «Hacer la copia» y elige el disco nuevo."; });
  }

  // ---------- protección extra ----------
  public static string Cifrado() {
    try {
      dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
      object x = sh.NameSpace(Path.GetPathRoot(Environment.SystemDirectory)).Self.ExtendedProperty("System.Volume.BitLockerProtection");
      int n = x == null ? 0 : Convert.ToInt32(x);
      return n == 1 || n == 3 || n == 5 ? "si" : n == 2 || n == 4 || n == 6 ? "no" : "";
    } catch (Exception ex) { Registro.Anotar("Cifrado: " + ex.Message); return ""; }
  }
  public static void Proteger(Panel en, Ventana v) {
    Ui.Rotulo(en, "Protección extra");
    var c = Cifrado();
    Ui.Rotulo(en, "Disco cifrado: " + (c == "si" ? "sí" : c == "no" ? "no" : "no lo sé"));
    Ui.Texto(en, "Si te roban el equipo, con el disco cifrado no pueden leer tus archivos. Al activarlo, Windows da una clave de recuperación: guárdala fuera del equipo, sin ella no se puede volver a entrar.");
    Ui.Boton(en, "Abrir el cifrado de Windows", () => Lanzador.Uri(c == "" ? "ms-settings:about" : "ms-settings:deviceencryption")).HorizontalAlignment = HorizontalAlignment.Left;
    var estado = Ui.Rotulo(en, "Contra el secuestro de archivos");
    Ui.Texto(en, "Windows puede impedir que programas desconocidos cambien tus documentos y fotos. Es muy buena protección, aunque a veces frena a un juego o un programa legítimo y hay que darle permiso.");
    Ui.Boton(en, "Abrir esta protección", () => Lanzador.Uri("windowsdefender://ransomwareprotection")).HorizontalAlignment = HorizontalAlignment.Left;
    var hilo = new TextBlock();
    Piezas.Correr(null, hilo, d => { object x; return Seguridad.Defender().TryGetValue("AMServiceEnabled", out x) ? Proc.PowerShell("(Get-MpPreference).EnableControlledFolderAccess").Trim() : ""; }, r => { if (r.Length > 0) estado.Text += r == "1" ? ": activada" : ": sin activar"; });
  }
}
