// Versiones nuevas: mirar, avisar, descargar, comprobar la firma y ponerla sin tocar los ajustes ni la IA.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Win32;

static class Version_ {
  public const string Sitio = "javierizuzquizapastor-hash/Horizonte";
  // La otra mitad de esta clave solo la tiene quien publica: aunque alguien cambiara el archivo en internet, no se instalaría.
  const string Publica = "<RSAKeyValue><Modulus>wQwX23v3c0d1Yg1zy4qTf201td7iXGHcsuxmtdSpADotBP9ItBFrnYOMdbdAjC7ue/AuXaVqvlU78fT6FAa9EBiCgy1Idcsd/MLa9pcbngcdrOEe/xTqZEdIAFiV/XJPnEyhCEPRuY5UQZiU965ws1FMPVQFQd+ROLy2MlEveuwDbcyHhsulcUeeqzbGqCuOKhqALCMXKkCKhnFNR5orVgBk8N4rAYWyLYkA/xZulh0RfCDnSgbQ+U1EG3+4Ggw5Tvau02uAXTezGBmR2Bsc3gNUHSp5QdqkGJm8QZYZ2tPLo/mB21nytUA1LMNEw7xzpc7WMKILZBEUmYwDsAMtmQ/TUo5ZHyTRP6b9uRff8+geAPkEJuLl7jk9h1pNmfIMjUIdcOvNfK8gB/Z/6agoto6QrRgWM2Xzhb7r0zhmpKj5Cq3H1BGhBO/Gt4uvZ9YoMioxF/dkdHC02bJXnx3QZ55PHYTgJkgfA5RCW5CF9qI0hXRWht3bbYqcWgh816rR</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
  public static string Pendiente;   // la que hay por instalar, si la hay
  static DateTime proxima = DateTime.Now.AddMinutes(3);
  static bool andando;

  static Version Mia { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
  // Lee el nombre de la última versión («v1.0.0») y dice si es posterior a la de aquí.
  public static string Nueva(string json, Version mia) {
    var m = Regex.Match(json ?? "", "\"tag_name\"\\s*:\\s*\"v?(\\d+\\.\\d+(?:\\.\\d+)?)\"");
    Version v;
    return m.Success && Version.TryParse(m.Groups[1].Value, out v) && v > new Version(mia.Major, mia.Minor, Math.Max(0, mia.Build)) ? m.Groups[1].Value : null;
  }
  static byte[] Traer(string url) {
    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    using (var c = new WebClient()) { c.Headers["User-Agent"] = "Horizonte"; return c.DownloadData(url); }
  }
  public static string Mirar() { return Pendiente = Nueva(System.Text.Encoding.UTF8.GetString(Traer("https://api.github.com/repos/" + Sitio + "/releases/latest")), Mia); }

  // Cada medio minuto. Pregunta una vez al día; si se le ha dejado, la pone sola cuando nadie está usando el equipo.
  public static void Latir(Ventana v) {
    if (!v.Pref.Instalado || andando || !(v.Pref.AvisarVersion || v.Pref.ActualizarSola)) return;
    if (Pendiente != null && v.Pref.ActualizarSola && !Gaming.Activo && !Cerebro.Pensando && Descanso.Parado() > 300) {
      andando = true;
      Task.Run(() => { try { Poner(); } catch (Exception ex) { Registro.Anotar("Actualizar sola: " + ex.Message); Pendiente = null; } finally { andando = false; } });
      return;
    }
    if (DateTime.Now < proxima) return;
    proxima = DateTime.Now.AddDays(1);
    andando = true;
    Task.Run(() => {
      try {
        // Con la mascota callada, al menos una frase corta.
        if (Mirar() != null && !v.Pref.ActualizarSola && (Sol.Actual.Avisos == "Ninguno" || IA.Modo() != 2))
          v.Dispatcher.BeginInvoke((Action)(() => Notita.Decir("Hay una versión nueva de Horizon PC. Ponla en Horizon PC, Opciones.")));
      } catch (WebException) { proxima = DateTime.Now.AddHours(1); }   // sin internet: más tarde
      catch (Exception ex) { Registro.Anotar("Mirar versión: " + ex.Message); }
      finally { andando = false; }
    });
  }
  public static IEnumerable<Consejo> Avisos() {
    if (Pendiente != null && !Preferencias.Leer().ActualizarSola) yield return new Consejo { Id = "version " + Pendiente, Tema = "seguridad", Texto = "Hay una versión nueva de Horizon PC, la " + Pendiente + ". Se pone en un momento y tus ajustes se quedan como están.", Boton = "Actualizar", Orden = "hacer:actualizar-horizonte" };
  }

  public static bool Firmado(byte[] datos, string firma, string publica) {
    try { using (var r = new RSACryptoServiceProvider { PersistKeyInCsp = false }) { r.FromXmlString(publica); return r.VerifyData(datos, "SHA256", Convert.FromBase64String(firma)); } }
    catch (FormatException) { return false; } catch (CryptographicException) { return false; }
  }
  // Deja en la carpeta lo descargado, si es auténtico, trae solo archivos de Horizonte y es la versión anunciada.
  public static void Abrir(byte[] zip, string firma, string publica, string version, string carpeta) {
    if (!Firmado(zip, firma, publica)) throw new InvalidDataException("Lo descargado no es auténtico, así que no lo he instalado.");
    if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
    Directory.CreateDirectory(carpeta);
    using (var z = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read))
      foreach (var e in z.Entries) {
        if (e.FullName != "Horizonte.exe" && !Instalador.Bibliotecas.Contains(e.FullName)) throw new InvalidDataException("La actualización trae algo que no toca, así que no la he instalado.");
        e.ExtractToFile(Path.Combine(carpeta, e.FullName));
      }
    // Una versión antigua también está firmada: no vale para volver atrás.
    if (AssemblyName.GetAssemblyName(Path.Combine(carpeta, "Horizonte.exe")).Version.ToString(3) != version) throw new InvalidDataException("La actualización no es la versión anunciada, así que no la he instalado.");
  }
  // Windows deja cambiar de sitio un programa abierto, aunque no sobrescribirlo. Si algo falla, vuelve todo como estaba.
  public static void Cambiar(string nuevos, string destino) {
    var vieja = Path.Combine(destino, "anterior");
    if (Directory.Exists(vieja)) Directory.Delete(vieja, true);
    Directory.CreateDirectory(vieja);
    var hechos = new Stack<string>();
    try {
      foreach (var f in Directory.GetFiles(nuevos)) {
        var n = Path.GetFileName(f);
        if (File.Exists(Path.Combine(destino, n))) File.Move(Path.Combine(destino, n), Path.Combine(vieja, n));
        hechos.Push(n);
        File.Move(f, Path.Combine(destino, n));
      }
    } catch (Exception) {
      foreach (var n in hechos) {
        File.Delete(Path.Combine(destino, n));
        if (File.Exists(Path.Combine(vieja, n))) File.Move(Path.Combine(vieja, n), Path.Combine(destino, n));
      }
      throw;
    }
  }

  // Lo pedido por la persona o por el modo automático. Al acabar, sigue la versión nueva.
  static readonly object turno = new object();
  public static string Poner() {
    lock (turno) {
      var exe = Path.Combine(Instalador.Destino, "Horizonte.exe");
      var yo = Process.GetCurrentProcess();
      if (!String.Equals(yo.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return "Solo se puede actualizar el Horizon PC instalado.";
      if (Gaming.Activo) return "Estás jugando. Lo hago cuando termines.";
      string version;
      try { version = Mirar(); } catch (WebException) { return "No he podido mirar si hay una versión nueva. Comprueba la conexión a internet."; }
      if (version == null) return "Ya tienes la última versión, la " + Entorno.Version + ".";
      var carpeta = Entorno.Ruta("actualizar");
      try {
        byte[] zip; string firma;
        var de = "https://github.com/" + Sitio + "/releases/download/v" + version + "/";
        try { firma = System.Text.Encoding.ASCII.GetString(Traer(de + "Actualizacion.zip.firma")); zip = Traer(de + "Actualizacion.zip"); }
        catch (WebException) { return "Hay una versión nueva, la " + version + ", pero no se ha podido descargar. Prueba más tarde."; }
        Abrir(zip, firma.Trim(), Publica, version, carpeta);
        // Antes de cambiar nada, que la nueva demuestre que arranca en este equipo.
        using (var p = Process.Start(new ProcessStartInfo(Path.Combine(carpeta, "Horizonte.exe"), "--sirve") { UseShellExecute = false }))
          if (!p.WaitForExit(20000) || p.ExitCode != 0) { if (!p.HasExited) p.Kill(); throw new InvalidDataException("La versión nueva no funciona en este equipo. Sigues con la de antes."); }
        Cambiar(carpeta, Instalador.Destino);
      } finally { try { if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
      using (var k = Registry.CurrentUser.OpenSubKey(Instalador.Clave, true)) if (k != null) k.SetValue("DisplayVersion", version);
      Registro.Anotar("Actualizado de " + Entorno.Version + " a " + version);
      Pendiente = null;
      Process.Start(new ProcessStartInfo(exe, "--relevo " + yo.Id + " --fondo") { UseShellExecute = false }).Dispose();
      Application.Current.Dispatcher.BeginInvoke((Action)Application.Current.Shutdown);
      return "Listo. Vuelvo en unos segundos con la versión " + version + ".";
    }
  }
}
