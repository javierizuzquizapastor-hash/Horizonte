// Instalación por usuario, punto de restauración, descarga de modelos y desinstalación.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using Microsoft.Win32;

sealed class Opciones {
  public string Idioma = global::Idioma.Codigo, Tema = "Sistema", Modelo;   // Modelo null = sin IA
  public int Nivel, Plan;
  public int ModoIA = 2;
  public bool Punto, ProgramasJuego, Basica;
}

static class Instalador {
  public const string Clave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Horizonte";
  public static string Destino {
    get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Horizonte"); }
  }
  static string Acceso { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Horizon PC.lnk"); } }
  static string AccesoAntes { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Horizonte.lnk"); } }
  // Hasta la 1.0.12 se llamaba Horizonte. Lo de dentro (carpetas, registro, el .exe) sigue igual: así no se pierde ningún ajuste.
  public static void Renombrar() {
    if (!File.Exists(AccesoAntes)) return;
    try {
      if (File.Exists(Acceso)) File.Delete(AccesoAntes); else File.Move(AccesoAntes, Acceso);
      using (var k = Registry.CurrentUser.OpenSubKey(Clave, true)) if (k != null) k.SetValue("DisplayName", "Horizon PC");
    } catch (IOException ex) { Registro.Anotar(ex.Message); } catch (UnauthorizedAccessException ex) { Registro.Anotar(ex.Message); }
  }

  public static string Requisitos() {
    if (Entorno.Compilacion < 19041) return "Hace falta Windows 11, o Windows 10 al día (versión 2004 o posterior).";
    if (IA.RamGB() < 4) return "Hacen falta 4 GB de RAM.";
    if (IA.DiscoGB() < 1) return "Hace falta 1 GB libre en disco.";
    return null;
  }

  static void Copiar(string origen, string destino) {
    Directory.CreateDirectory(Path.GetDirectoryName(destino));
    if (!String.Equals(Path.GetFullPath(origen), Path.GetFullPath(destino), StringComparison.OrdinalIgnoreCase)) File.Copy(origen, destino, true);
  }
  // Van junto al programa: WebView2 (vídeos y música de la islita lateral) y PresentMon (medir fotogramas).
  public static readonly string[] Bibliotecas = { "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll", "WebView2Loader.dll", "WebView2-LICENSE.txt",
    "PresentMon.exe", "PresentMon-LICENSE.txt", "Horizonte-LICENSE.txt" };
  static void CopiarMotor() {
    var origen = IA.Origen();
    if (origen == null) throw new InvalidOperationException("No encuentro el motor de IA.");
    foreach (var f in Directory.GetFiles(Path.Combine(origen, "motor"))) Copiar(f, Path.Combine(IA.Carpeta, "motor", Path.GetFileName(f)));
    foreach (var f in Directory.GetFiles(origen, "licencia*.txt")) Copiar(f, Path.Combine(IA.Carpeta, Path.GetFileName(f)));
  }
  // Baja un modelo contando cuánto lleva, y comprueba que ha llegado entero y que es un modelo.
  public static void Bajar(string url, string destino, Action<int> progreso, string huella = null) {
    using (var sha = System.Security.Cryptography.SHA256.Create())
    using (var r = WebRequest.Create(url).GetResponse())
    using (var de = r.GetResponseStream())
    using (var a = File.Create(destino)) {
      var trozo = new byte[1 << 17];
      long total = r.ContentLength, van = 0;
      int n, dicho = -1;
      while ((n = de.Read(trozo, 0, trozo.Length)) > 0) {
        if (van == 0 && (n < 4 || System.Text.Encoding.ASCII.GetString(trozo, 0, 4) != "GGUF")) throw new IOException("Lo descargado no es un modelo de IA. Prueba más tarde.");
        a.Write(trozo, 0, n);
        sha.TransformBlock(trozo, 0, n, null, 0);
        van += n;
        int ahora = total > 0 ? (int)(100 * van / total) : 0;
        if (progreso != null && ahora != dicho) progreso(dicho = ahora);
      }
      if (van == 0 || (total > 0 && van != total)) throw new IOException("La descarga se ha cortado. Vuelve a intentarlo.");
      sha.TransformFinalBlock(trozo, 0, 0);
      if (huella != null && BitConverter.ToString(sha.Hash).Replace("-", "").ToLowerInvariant() != huella) throw new IOException("Lo descargado no es el modelo original, así que no se usa. Prueba más tarde.");
    }
  }
  public static void Descargar(Modelo m, Action<int> progreso = null) {
    if (IA.DiscoGB() < m.GB + 1) throw new IOException("No hay espacio en disco suficiente.");
    CopiarMotor();
    var fin = Path.Combine(IA.Carpeta, m.Fichero);
    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
    try {
      Bajar(m.Url, fin + ".part", progreso, m.Huella);
      File.Delete(fin);
      File.Move(fin + ".part", fin);
      var a = IA.Ajustes();
      a.Modelo = fin;   // el recién descargado queda elegido
      IA.Guardar(a);
    } finally { File.Delete(fin + ".part"); }
  }

  public static string Instalar(Opciones o) {
    var falta = Requisitos();
    if (falta != null) throw new InvalidOperationException(falta);
    var avisos = new List<string>();
    if (o.Punto) {
      try {
        if (Entorno.EsAdmin()) PuntoRestauracion(); else Nucleo.Elevar("--elevado punto");
        avisos.Add("Punto de restauración creado.");
      } catch (Exception ex) { avisos.Add("No se pudo crear el punto de restauración: " + ex.Message); }
    }
    var exe = Path.Combine(Destino, "Horizonte.exe");
    Copiar(Process.GetCurrentProcess().MainModule.FileName, exe);
    var aqui = Path.GetDirectoryName(Process.GetCurrentProcess().MainModule.FileName);
    foreach (var f in Bibliotecas.Where(f => File.Exists(Path.Combine(aqui, f)))) Copiar(Path.Combine(aqui, f), Path.Combine(Destino, f));
    Atajo(exe);
    Nucleo.Aplicar("sistema", "Arrancar Horizon PC al iniciar sesión", new[] {
      Cambio.Texto(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", "Horizonte", "\"" + exe + "\" --fondo") }.Concat(Arranque.SinEspera()));
    using (var k = Registry.CurrentUser.CreateSubKey(Clave)) {
      k.SetValue("DisplayName", "Horizon PC");
      k.SetValue("DisplayVersion", Entorno.Version);
      k.SetValue("DisplayIcon", exe);
      k.SetValue("InstallLocation", Destino);
      k.SetValue("UninstallString", "\"" + exe + "\" --desinstalar");
      k.SetValue("NoModify", 1, RegistryValueKind.DWord);
      k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }
    var pref = Preferencias.Leer();
    bool nuevo = !pref.Instalado;
    pref.Idioma = o.Idioma; pref.Tema = o.Tema; pref.Instalado = true;
    pref.PonerBasica(o.Basica);
    if (nuevo) pref.BarraBuscar = !0.Equals(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", null));   // sin lupa si en Windows no la tenía
    pref.Perfil = o.Plan == 1 ? "Rendimiento máximo" : o.Plan == 2 ? "Ahorro" : "Equilibrado";
    pref.Guardar();
    try { Nucleo.Aplicar("perfil", "Perfil inicial", new[] { Energia.Plan(o.Plan) }); }
    catch (InvalidOperationException ex) { avisos.Add(ex.Message); }
    if (o.Nivel > 0) {
      bool admin = Catalogo.Nivel(o.Nivel).Any(a => a.Cambios.Any(c => c.Admin));
      if (admin && !Entorno.EsAdmin())
        try { Nucleo.Elevar("--elevado nivel " + o.Nivel); }
        catch (Exception ex) { avisos.Add("Ajustes de administrador sin aplicar: " + ex.Message); }
      avisos.Add(Catalogo.AplicarNivel(o.Nivel, Entorno.EsAdmin() || !admin));
    }
    if (IA.Origen() != null) CopiarMotor();   // también sin modelo: así se puede descargar uno después
    var ia = IA.Ajustes();   // reinstalar no olvida el modelo elegido
    if (o.Modelo != null) {
      ia.Modelo = Path.Combine(IA.Carpeta, Path.GetFileName(o.Modelo));
      // Lo que ha descomprimido el instalador es de usar y tirar: se mueve, para no ocupar el doble.
      if (IA.Paquete != null && o.Modelo.StartsWith(IA.Paquete, StringComparison.OrdinalIgnoreCase)) { File.Delete(ia.Modelo); File.Move(o.Modelo, ia.Modelo); }
      else Copiar(o.Modelo, ia.Modelo);
    }
    ia.Activa = o.ModoIA > 0; ia.Atenta = o.ModoIA == 2;
    IA.Guardar(ia);
    if (o.ProgramasJuego)
      try { Herramientas.InstalarFaltan(); }
      catch (Exception ex) { avisos.Add("No se pudo instalar los programas de juego: " + ex.Message); }
    avisos.Insert(0, "Horizon PC instalado en " + Destino + ".");
    Registro.Anotar(String.Join(" ", avisos));
    return String.Join("\n", avisos);
  }
  static void Atajo(string exe) {
    dynamic ws = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
    dynamic a = ws.CreateShortcut(Acceso);
    a.TargetPath = exe;
    a.WorkingDirectory = Path.GetDirectoryName(exe);
    a.Save();
    File.Delete(AccesoAntes);
  }
  public static void PuntoRestauracion() {
    Proc.PowerShell("Checkpoint-Computer -Description 'Horizonte' -RestorePointType MODIFY_SETTINGS -WarningAction Stop");
  }

  // Restaura primero; si algo no se puede deshacer, no se borra nada.
  public static void Desinstalar() {
    if (Gaming.Activo) Gaming.Desactivar();   // también devuelve su velocidad a lo que estuviera frenado
    Programa.Revertir(e => true);
    // El arranque se quita aunque no conste en el historial (reinstalación, historial perdido).
    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
      if (k != null && Convert.ToString(k.GetValue("Horizonte")).Contains(Destino)) k.DeleteValue("Horizonte");
    Motor.Soltar();
    File.Delete(Acceso);
    File.Delete(AccesoAntes);
    Registry.CurrentUser.DeleteSubKeyTree(Clave, false);
    foreach (var c in new[] { IA.Carpeta, Entorno.Ruta("paquete"), Entorno.Ruta("actualizar"), Path.Combine(Destino, "anterior") }) if (Directory.Exists(c)) Directory.Delete(c, true);
    // Las sesiones de la islita lateral (TikTok, Spotify…) también se van.
    try { if (Directory.Exists(Entorno.Ruta("web"))) Directory.Delete(Entorno.Ruta("web"), true); }
    catch (Exception ex) { Registro.Anotar("No se pudo borrar la carpeta web: " + ex.Message); }
    foreach (var f in new[] { "preferencias.json", "ia.json", "juegos.json", "anclados.json", "barra.json", "optimizado.json", "analisis.json", "juego-opciones.json", "avisos.json", "frenados.json", "asistente.json", "charla.json", "charla-general.json",
        "conjuntos.json", "copias.json", "crecimiento.json", "encendidos.json", "estante.json", "fijados.json", "partidas.json" })
      foreach (var x in new[] { f, f + ".bak" }) File.Delete(Entorno.Ruta(x));
    // Las notas, las tareas y lo que se movió de sitio son de la persona: se quedan.
    if (Directory.Exists(Entorno.Ruta("fondos"))) Directory.Delete(Entorno.Ruta("fondos"), true);
    foreach (var f in new[] { "fotogramas.csv", "rtss-global", "historial.csv", "semana.txt" }) File.Delete(Entorno.Ruta(f));
    var exe = Path.Combine(Destino, "Horizonte.exe");
    if (!File.Exists(exe)) return;
    var yo = Process.GetCurrentProcess().MainModule.FileName;
    var libs = Bibliotecas.Select(f => Path.Combine(Destino, f)).ToArray();
    if (!String.Equals(yo, exe, StringComparison.OrdinalIgnoreCase)) {
      foreach (var f in libs) File.Delete(f);
      File.Delete(exe); Directory.Delete(Destino); return;
    }
    // El propio ejecutable se borra cuando este proceso haya terminado.
    // Se insiste unos segundos (los vigilantes tardan en cerrarse) y se sale de la carpeta, que si no no se puede quitar.
    Func<string, string> entre = f => "'" + f.Replace("'", "''") + "'";
    Process.Start(new ProcessStartInfo(Entorno.Sistema("powershell.exe"), "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"$ErrorActionPreference='SilentlyContinue'; Wait-Process -Id " +
      Process.GetCurrentProcess().Id + "; foreach ($i in 1..30) { Remove-Item -LiteralPath " + String.Join(",", libs.Concat(new[] { exe }).Select(entre)) +
      "; if (-not (Test-Path -LiteralPath " + entre(exe) + ")) { break }; Start-Sleep -Milliseconds 500 }; Remove-Item -LiteralPath " + entre(Destino) +
      "; Remove-Item -Recurse -Force -LiteralPath " + entre(Entorno.Ruta("web")) + "; Remove-Item -Path " + entre(Entorno.Ruta("arranque*.jit")) + "\"") {
      CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }).Dispose();
  }
}
