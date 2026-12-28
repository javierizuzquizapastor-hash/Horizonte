// Núcleo: todo cambio al sistema se aplica, verifica y revierte aquí.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class Entorno {
  public static readonly string Version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
  public static readonly string Datos = Environment.GetEnvironmentVariable("HORIZONTE_DATOS") ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Horizonte");
  public static string Ruta(string nombre) { Directory.CreateDirectory(Datos); return Path.Combine(Datos, nombre); }
  // Windows 11 sigue diciendo «10» en casi todas partes: lo distingue el número de compilación.
  public static readonly int Compilacion = LeerCompilacion();
  static int LeerCompilacion() { int n; return int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", null) as string, out n) ? n : Environment.OSVersion.Version.Build; }
  // Las herramientas de Windows, siempre por su ruta: por el nombre a secas se podría colar otra con el mismo nombre.
  public static string Sistema(string exe) {
    return exe == "explorer.exe" ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), exe)
      : Path.Combine(Environment.SystemDirectory, exe == "powershell.exe" ? @"WindowsPowerShell\v1.0" : "", exe);
  }
  // Solo con mirar si existe algo en otro equipo, Windows se identifica ante él: lo que viene de un archivo ajeno no puede apuntar fuera.
  public static bool EsLocal(string ruta) { return System.Text.RegularExpressions.Regex.IsMatch(ruta ?? "", @"^[A-Za-z]:[\\/]"); }
  public static bool Es11 { get { return Compilacion >= 22000; } }
  public static string Windows { get { return Es11 ? "Windows 11" : "Windows 10"; } }
  public static bool EsAdmin() {
    return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
  }
}

// Los datos de Horizonte en JSON. Un corte de luz a medio escribir no los pierde: se escribe aparte, se cambia de golpe
// y queda la copia anterior (.bak), que se usa si el archivo está dañado.
static class Guardado {
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool MoveFileEx(string de, string a, int banderas);
  static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; }
  // El antivirus, el indexador u otra copia de Horizonte pueden tener el archivo abierto un instante: se reintenta.
  static T Insistir<T>(Func<T> f) {
    for (int intento = 1; ; intento++)
      try { return f(); }
      catch (Exception ex) {
        if (intento == 40 || ex is FileNotFoundException || !(ex is IOException || ex is UnauthorizedAccessException)) throw;
        Thread.Sleep(25);
      }
  }
  public static T Leer<T>(string fichero) where T : class, new() {
    if (!File.Exists(fichero)) return new T();
    foreach (var f in new[] { fichero, fichero + ".bak" }) {
      if (!File.Exists(f)) continue;
      try {
        var v = Json().Deserialize<T>(Insistir(() => File.ReadAllText(f, Encoding.UTF8)));
        if (v != null) return v;
        Registro.Anotar("Archivo vacío: " + f);
      } catch (Exception ex) {
        if (!(ex is ArgumentException || ex is InvalidOperationException)) throw;
        Registro.Anotar("Archivo dañado: " + f + ": " + ex.Message);
      }
    }
    return new T();
  }
  public static void Escribir(string fichero, object datos) {
    var tmp = fichero + "." + Process.GetCurrentProcess().Id + ".tmp";
    File.WriteAllText(tmp, Json().Serialize(datos), Encoding.UTF8);
    Insistir(() => {
      if (File.Exists(fichero)) File.Copy(fichero, fichero + ".bak", true);
      if (!MoveFileEx(tmp, fichero, 1 | 8)) throw new IOException("No se pudo guardar " + fichero + ": " + new System.ComponentModel.Win32Exception().Message);
      return true;
    });
  }
}

static class Registro {
  // Los registros de hace más de un mes no sirven a nadie.
  public static void Podar() {
    try {
      foreach (var f in new DirectoryInfo(Path.Combine(Entorno.Datos, "logs")).GetFiles("*.log").Where(f => f.LastWriteTime < DateTime.Now.AddDays(-30))) f.Delete();
      // Un corte de luz puede dejar a medias una pregunta a la IA o la contraseña de una Wi-Fi.
      foreach (var m in new[] { "consulta-*.tmp", "red-*.xml" }) foreach (var f in new DirectoryInfo(Entorno.Datos).GetFiles(m).Where(f => f.LastWriteTime < DateTime.Now.AddHours(-1))) f.Delete();
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
  public static void Anotar(string texto) {
    try {
      string dir = Path.Combine(Entorno.Datos, "logs");
      Directory.CreateDirectory(dir);
      File.AppendAllText(Path.Combine(dir, DateTime.Now.ToString("yyyy-MM-dd") + ".log"),
        DateTime.Now.ToString("HH:mm:ss") + "  " + texto + Environment.NewLine, Encoding.UTF8);
    } catch (IOException) { } catch (UnauthorizedAccessException) { }
  }
}

static class Proc {
  // Ejecuta una herramienta de Windows y devuelve su salida; error visible si falla.
  public static string Salida(string exe, string args, int ms = 120000) {
    if (!Path.IsPathRooted(exe)) exe = Entorno.Sistema(exe);
    var p = new Process { StartInfo = new ProcessStartInfo(exe, args) {
      UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true } };
    using (p) {
      p.Start();
      var salida = p.StandardOutput.ReadToEndAsync();
      var error = p.StandardError.ReadToEndAsync();
      if (!p.WaitForExit(ms)) { p.Kill(); throw new TimeoutException(exe + " no respondió."); }
      if (p.ExitCode != 0) throw new InvalidOperationException((error.Result + salida.Result).Trim());
      return salida.Result;
    }
  }
  public static string PowerShell(string orden) {
    return Salida("powershell.exe", "-NoProfile -NonInteractive -EncodedCommand " +
      Convert.ToBase64String(Encoding.Unicode.GetBytes("$ProgressPreference='SilentlyContinue';$ErrorActionPreference='Stop';" +
      "[Console]::OutputEncoding=[Text.Encoding]::UTF8;" + orden)), 300000);
  }
}

// Un cambio deseado. Tipos: reg, plan, tarea, appx, fondo, pantalla, espera, impresora, zona.
sealed class Cambio {
  public string Tipo = "reg";
  public string Destino = "";   // clave del registro, tarea o paquete
  public string Nombre = "";    // valor del registro
  public string Clase = "DWord";
  public string Valor;          // null = no debe existir
  public static Cambio Dword(string clave, string nombre, int valor) {
    return new Cambio { Destino = clave, Nombre = nombre, Valor = valor.ToString() };
  }
  public static Cambio Texto(string clave, string nombre, string valor) {
    return new Cambio { Destino = clave, Nombre = nombre, Clase = "String", Valor = valor };
  }
  public bool Admin {
    get { return Tipo == "tarea" || (Tipo == "reg" && Destino.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase)); }
  }
}

sealed class Entrada {
  public string Id, Grupo, Texto, Fecha;
  public Cambio Nuevo;
  public string Antes;      // valor original; null = no existía
  public string ClaseAntes;
  public string Creada;     // primera clave que no existía y hubo que crear
  public bool Revertido;
}

static class Nucleo {
  static string Fichero { get { return Entorno.Ruta("manifiesto.json"); } }

  public static List<Entrada> Historial() { return Guardado.Leer<List<Entrada>>(Fichero); }
  public const int Recordados = 200;   // de lo ya deshecho se guarda solo lo último: cada partida añade varias entradas
  static void Guardar(List<Entrada> lista) {
    int sobran = lista.Count(e => e.Revertido) - Recordados;
    if (sobran > 0) lista.RemoveAll(e => e.Revertido && sobran-- > 0);
    Guardado.Escribir(Fichero, lista);
  }
  // Se pregunta cada segundo: solo se vuelve a leer el historial si el archivo ha cambiado.
  static string vista;
  static HashSet<string> vivos = new HashSet<string>();
  public static bool HayVivos(string grupo) {
    var f = new FileInfo(Fichero);
    var ahora = f.Exists ? f.LastWriteTimeUtc.Ticks + " " + f.Length : "";
    lock (Fichero_) {
      if (vista != ahora) { vivos = new HashSet<string>(Historial().Where(e => !e.Revertido).Select(e => e.Grupo)); vista = ahora; }
      return vivos.Contains(grupo);
    }
  }
  static readonly object Fichero_ = new object();
  static T Exclusivo<T>(Func<T> accion) {
    using (var m = new Mutex(false, "Local\\HorizonteManifiesto")) {
      try { m.WaitOne(); } catch (AbandonedMutexException) { }
      try { return accion(); } finally { m.ReleaseMutex(); }
    }
  }

  // ---------- lectura y escritura por tipo ----------
  static RegistryKey Raiz(string clave, out string resto) {
    int i = clave.IndexOf('\\');
    resto = clave.Substring(i + 1);
    var colmena = clave.Substring(0, i) == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
    return RegistryKey.OpenBaseKey(colmena, RegistryView.Registry64);
  }
  public static string Leer(Cambio c, out string clase) {
    clase = c.Clase;
    if (c.Tipo == "plan") return Energia.Actual().ToString();
    if (c.Tipo == "fondo") return Fondo.Actual();
    if (c.Tipo == "pantalla") return Pantalla.Actual() + ((c.Valor ?? "").Contains("@") ? "@" + Pantalla.Hercios() : "");
    if (c.Tipo == "espera") return Espera.Leer(c.Destino, c.Nombre);
    if (c.Tipo == "impresora") return Impresora.Actual();
    if (c.Tipo == "zona") return Zona.Actual();
    if (c.Tipo == "tarea") {
      string xml = Proc.Salida("schtasks.exe", "/query /tn \"" + c.Destino + "\" /xml");
      int ini = xml.IndexOf("<Settings>");
      return ini >= 0 && xml.IndexOf("<Enabled>false</Enabled>", ini) >= 0 ? "0" : "1";
    }
    if (c.Tipo == "appx") {
      return Proc.PowerShell("$p=Get-AppxPackage -Name '" + Seguro(c.Destino) + "';if($p){$p[0].InstallLocation}").Trim().Length > 0 ?
        Proc.PowerShell("(Get-AppxPackage -Name '" + Seguro(c.Destino) + "')[0].InstallLocation").Trim() : null;
    }
    string resto;
    using (var raiz = Raiz(c.Destino, out resto))
    using (var k = raiz.OpenSubKey(resto)) {
      if (k == null) return null;
      var v = k.GetValue(c.Nombre, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
      if (v == null) return null;
      clase = k.GetValueKind(c.Nombre).ToString();
      if (v is byte[]) return Convert.ToBase64String((byte[])v);
      if (v is string[]) return String.Join("\n", (string[])v);
      return Convert.ToString(v);
    }
  }
  public static string Seguro(string paquete) {
    if (!System.Text.RegularExpressions.Regex.IsMatch(paquete, @"^[A-Za-z0-9._-]+$"))
      throw new ArgumentException("Nombre de paquete no válido.");
    return paquete;
  }
  // Devuelve la primera clave creada, para poder quitarla al revertir.
  static string Escribir(Cambio c, string valor, string clase, string origen) {
    if (c.Tipo == "plan") { Energia.Activar(new Guid(valor)); return null; }
    if (c.Tipo == "fondo") { Fondo.Poner(valor ?? ""); return null; }
    if (c.Tipo == "pantalla") { Pantalla.Poner(valor); return null; }
    if (c.Tipo == "espera") { Espera.Poner(c.Destino, c.Nombre, valor); return null; }
    if (c.Tipo == "impresora") { if (valor != null) Impresora.Poner(valor); return null; }
    if (c.Tipo == "zona") { Zona.Poner(valor); return null; }
    if (c.Tipo == "tarea") {
      Proc.Salida("schtasks.exe", "/change /tn \"" + c.Destino + "\" " + (valor == "0" ? "/disable" : "/enable"));
      return null;
    }
    if (c.Tipo == "appx") {
      if (valor == null) Proc.PowerShell("Get-AppxPackage -Name '" + Seguro(c.Destino) + "' | Remove-AppxPackage");
      else Proc.PowerShell("Add-AppxPackage -DisableDevelopmentMode -Register '" +
        Path.Combine(origen, "AppxManifest.xml").Replace("'", "''") + "'");
      return null;
    }
    string resto, creada = null;
    using (var raiz = Raiz(c.Destino, out resto)) {
      if (valor == null) {
        using (var k = raiz.OpenSubKey(resto, true)) if (k != null) k.DeleteValue(c.Nombre, false);
        AlMomento.Aplicar(c.Nombre, null);
        return null;
      }
      string parcial = "";
      foreach (var parte in resto.Split('\\')) {
        parcial = parcial.Length == 0 ? parte : parcial + "\\" + parte;
        using (var k = raiz.OpenSubKey(parcial)) if (k == null) { creada = parcial; break; }
      }
      using (var k = raiz.CreateSubKey(resto)) {
        var tipo = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), clase);
        object dato = valor;
        if (tipo == RegistryValueKind.DWord) dato = unchecked((int)Int64.Parse(valor));
        else if (tipo == RegistryValueKind.QWord) dato = Int64.Parse(valor);
        else if (tipo == RegistryValueKind.Binary) dato = Convert.FromBase64String(valor);
        else if (tipo == RegistryValueKind.MultiString) dato = valor.Split('\n');
        k.SetValue(c.Nombre, dato, tipo);
      }
    }
    AlMomento.Aplicar(c.Nombre, valor);
    return creada;
  }
  static void BorrarCreada(Cambio c, string creada) {
    if (creada == null) return;
    string resto;
    using (var raiz = Raiz(c.Destino, out resto)) {
      // Solo se quitan las claves que creamos y que siguen vacías.
      for (string p = resto; p.Length >= creada.Length; p = p.Substring(0, Math.Max(0, p.LastIndexOf('\\')))) {
        using (var k = raiz.OpenSubKey(p)) if (k == null || k.ValueCount > 0 || k.SubKeyCount > 0) return;
        raiz.DeleteSubKey(p, false);
      }
    }
  }

  public static bool Verificar(Cambio c) {
    string clase;
    var actual = Leer(c, out clase);
    if (c.Tipo == "appx") return (actual == null) == (c.Valor == null);
    return String.Equals(actual, c.Valor, StringComparison.OrdinalIgnoreCase);
  }

  // Aplica y anota el valor original ANTES de tocar. Devuelve cuántos cambios hizo.
  public static int Aplicar(string grupo, string texto, IEnumerable<Cambio> cambios) {
    return Exclusivo(() => {
      int hechos = 0;
      var lista = Historial();
      foreach (var c in cambios) {
        if (Verificar(c)) continue;
        string clase;
        var e = new Entrada { Id = Guid.NewGuid().ToString("N"), Grupo = grupo, Texto = texto,
          Fecha = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Nuevo = c };
        e.Antes = Leer(c, out clase);
        e.ClaseAntes = clase;
        lista.Add(e);
        Guardar(lista);
        try {
          e.Creada = Escribir(c, c.Valor, c.Clase, e.Antes);
          if (!Verificar(c)) throw new IOException("Windows no confirmó el cambio.");
        } catch (Exception ex) {
          try { Deshacer(e); } catch (Exception) { }
          lista.Remove(e);
          Guardar(lista);
          Registro.Anotar("FALLO " + grupo + " " + c.Destino + " " + c.Nombre + ": " + ex.Message);
          throw new InvalidOperationException("No se pudo aplicar «" + texto + "»: " + ex.Message, ex);
        }
        Guardar(lista);
        Registro.Anotar("Aplicado " + grupo + " " + c.Destino + " " + c.Nombre + " = " + c.Valor);
        hechos++;
      }
      return hechos;
    });
  }

  static void Deshacer(Entrada e) {
    Escribir(e.Nuevo, e.Antes, e.ClaseAntes ?? e.Nuevo.Clase, e.Antes);
    if (e.Antes == null && e.Nuevo.Tipo == "reg") BorrarCreada(e.Nuevo, e.Creada);
  }

  static bool MismoDestino(Cambio a, Cambio b) {
    return a.Tipo == b.Tipo && (a.Tipo != "reg" && a.Destino == "" ||
      (String.Equals(a.Destino, b.Destino, StringComparison.OrdinalIgnoreCase) && a.Nombre == b.Nombre));
  }
  // Entradas que hay que deshacer para quitar las elegidas: incluye las posteriores sobre el mismo destino.
  static List<Entrada> Afectadas(List<Entrada> lista, Func<Entrada, bool> filtro) {
    var vivas = lista.Where(e => !e.Revertido).ToList();
    var marcadas = new List<Entrada>();
    for (int i = 0; i < vivas.Count; i++)
      if (filtro(vivas[i]))
        marcadas.AddRange(vivas.Skip(i).Where(p => MismoDestino(p.Nuevo, vivas[i].Nuevo) && !marcadas.Contains(p)));
    return vivas.Where(marcadas.Contains).Reverse().ToList();
  }
  public static bool NecesitaAdmin(Func<Entrada, bool> filtro) {
    return Afectadas(Historial(), filtro).Any(e => e.Nuevo.Admin);
  }

  public static int Revertir(Func<Entrada, bool> filtro) {
    return Exclusivo(() => {
      var lista = Historial();
      int hechos = 0;
      var fallos = new List<string>();
      foreach (var e in Afectadas(lista, filtro)) {
        try {
          // El manifiesto lo puede editar el usuario: con permisos elevados solo valen destinos del catálogo.
          if (e.Nuevo.Admin && !Catalogo.Permitido(e.Nuevo)) throw new InvalidOperationException("Destino no permitido.");
          Deshacer(e);
          e.Revertido = true;
          hechos++;
          Guardar(lista);
          Registro.Anotar("Revertido " + e.Grupo + " " + e.Nuevo.Destino + " " + e.Nuevo.Nombre);
        } catch (Exception ex) {
          fallos.Add(e.Texto + ": " + ex.Message);
          Registro.Anotar("FALLO al revertir " + e.Nuevo.Destino + ": " + ex.Message);
        }
      }
      if (fallos.Count > 0) throw new InvalidOperationException("No se pudo deshacer:\n" + String.Join("\n", fallos));
      return hechos;
    });
  }

  // Lanza una copia elevada para lo que exige administrador (muestra UAC).
  public static void Elevar(string argumentos) {
    BarraWindows.Pulsado = DateTime.Now;
    var p = Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, argumentos) {
      UseShellExecute = true, Verb = "runas" });
    using (p) {
      p.WaitForExit();
      if (p.ExitCode != 0) throw new InvalidOperationException("La operación con permisos de administrador falló. Mira el registro.");
    }
  }
}

static class Energia {
  public static readonly string[] Nombres = { "Equilibrado", "Rendimiento máximo", "Ahorro" };
  public static readonly Guid[] Planes = { new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"),
    new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c"), new Guid("a1841308-3541-4fab-bc81-f71556f20b4a") };
  [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr p);
  [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid p);
  [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
  public static Guid Actual() {
    IntPtr p;
    uint err = PowerGetActiveScheme(IntPtr.Zero, out p);
    if (err != 0) throw new System.ComponentModel.Win32Exception((int)err);
    try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
  }
  public static void Activar(Guid id) {
    uint err = PowerSetActiveScheme(IntPtr.Zero, ref id);
    if (err != 0) throw new InvalidOperationException("Este equipo no tiene ese plan de energía.");
  }
  public static Cambio Plan(int n) { return new Cambio { Tipo = "plan", Valor = Planes[n].ToString() }; }
}

static class Fondo {
  [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
  static extern bool SystemParametersInfo(int accion, int n, string ruta, int flags);
  public static string Actual() {
    using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop")) return Convert.ToString(k.GetValue("WallPaper", ""));
  }
  public static void Poner(string ruta) {
    if (ruta.Length > 0 && !File.Exists(ruta)) throw new FileNotFoundException("No existe la imagen " + ruta);
    if (!SystemParametersInfo(20, 0, ruta, 3)) throw new System.ComponentModel.Win32Exception();
  }
}
