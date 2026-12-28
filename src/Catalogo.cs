// Limpieza (ajustes, inicio, temporales, aplicaciones) y Personalización.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using Microsoft.Win32;

sealed class Ajuste {
  public int Nivel;             // 1 Suave, 2 Equilibrado, 3 Agresivo (cada nivel incluye los anteriores)
  public string Id, Titulo, Detalle;
  public Cambio[] Cambios;
}

static class Catalogo {
  const string CDM = @"HKCU\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
  const string AV = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
  const string SRV = @"HKLM\SYSTEM\CurrentControlSet\Services\";
  public static readonly string[] Niveles = { "Suave", "Equilibrado", "Agresivo" };

  static Ajuste A(int nivel, string id, string titulo, string detalle, params Cambio[] c) {
    return new Ajuste { Nivel = nivel, Id = id, Titulo = titulo, Detalle = detalle, Cambios = c };
  }
  public static readonly Ajuste[] Limpieza = {
    A(1, "consejos", "Consejos y sugerencias de Windows", "Quita avisos con trucos y promociones.",
      Cambio.Dword(CDM, "SubscribedContent-338389Enabled", 0), Cambio.Dword(CDM, "SoftLandingEnabled", 0)),
    A(1, "anuncios-inicio", "Sugerencias en Inicio y apps promocionadas", "Impide que Windows instale o sugiera apps.",
      Cambio.Dword(CDM, "SystemPaneSuggestionsEnabled", 0), Cambio.Dword(CDM, "SilentInstalledAppsEnabled", 0),
      Cambio.Dword(CDM, "SubscribedContent-338388Enabled", 0), Cambio.Dword(AV, "Start_IrisRecommendations", 0)),
    A(1, "anuncios-ajustes", "Sugerencias en Configuración y al iniciar sesión", "Quita las recomendaciones, la bienvenida tras actualizar y «terminar de configurar el equipo».",
      Cambio.Dword(CDM, "SubscribedContent-338393Enabled", 0), Cambio.Dword(CDM, "SubscribedContent-353694Enabled", 0), Cambio.Dword(CDM, "SubscribedContent-353696Enabled", 0), Cambio.Dword(CDM, "SubscribedContent-310093Enabled", 0),
      Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)),
    A(1, "anuncios-bloqueo", "Consejos en la pantalla de bloqueo", "La foto se queda; los textos y sugerencias, no.",
      Cambio.Dword(CDM, "RotatingLockScreenOverlayEnabled", 0), Cambio.Dword(CDM, "SubscribedContent-338387Enabled", 0)),
    A(1, "anuncios-cuenta", "Avisos de cuenta de Microsoft en Inicio", "Quita los recordatorios para iniciar sesión o contratar servicios.",
      Cambio.Dword(AV, "Start_AccountNotifications", 0)),
    A(2, "idioma-web", "Idiomas a la vista de las páginas web", "Las páginas dejan de leer tu lista de idiomas.",
      Cambio.Dword(@"HKCU\Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1)),
    A(1, "anuncios-explorador", "Anuncios en el Explorador", "Oculta avisos del proveedor de sincronización.",
      Cambio.Dword(AV, "ShowSyncProviderNotifications", 0)),
    A(2, "id-publicidad", "Identificador de publicidad", "Las apps dejan de usar tu id para anuncios personalizados.",
      Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0)),
    A(2, "experiencias", "Experiencias personalizadas con diagnóstico", "Microsoft deja de usar datos de diagnóstico para sugerencias.",
      Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)),
    A(2, "busqueda-web", "Resultados de Bing en Inicio", "La búsqueda de Inicio muestra solo lo de tu equipo.",
      Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0)),
    A(2, "escritura", "Datos de escritura y entrada", "No se envían mejoras de teclado y lápiz.",
      Cambio.Dword(@"HKCU\Software\Microsoft\Input\TIPC", "Enabled", 0)),
    A(3, "telemetria", "Diagnóstico al mínimo (administrador)", "Directiva oficial: solo datos de diagnóstico obligatorios.",
      Cambio.Dword(@"HKLM\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1)),
    A(3, "diagtrack", "Servicio de telemetría (administrador)", "DiagTrack deja de iniciarse. Efecto tras reiniciar.",
      Cambio.Dword(SRV + "DiagTrack", "Start", 4)),
    A(3, "mapas", "Servicio de mapas sin conexión (administrador)", "MapsBroker a manual; solo afecta a mapas descargados.",
      Cambio.Dword(SRV + "MapsBroker", "Start", 3)),
    A(3, "ceip", "Tarea del programa de mejora (administrador)", "Desactiva la tarea Consolidator (envío de uso).",
      new Cambio { Tipo = "tarea", Destino = @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator", Valor = "0" }),
  };

  public static IEnumerable<Ajuste> Nivel(int n) { return Limpieza.Where(a => a.Nivel <= n); }

  // Lista blanca para las operaciones con permisos elevados.
  public static bool Permitido(Cambio c) {
    if (Limpieza.SelectMany(a => a.Cambios).Any(x => x.Tipo == c.Tipo && x.Destino == c.Destino && x.Nombre == c.Nombre)) return true;
    return c.Tipo == "reg" && c.Destino.StartsWith(Arranque.DeTodos, StringComparison.Ordinal);
  }

  // Aplica un nivel; los ajustes que no existan en este Windows se informan sin abortar el resto.
  public static string AplicarNivel(int n, bool conAdmin) {
    int hechos = 0;
    var avisos = new List<string>();
    foreach (var a in Nivel(n).Where(a => conAdmin || !a.Cambios.Any(c => c.Admin))) {
      try { hechos += Nucleo.Aplicar("limpieza", a.Titulo, a.Cambios); }
      catch (InvalidOperationException ex) { avisos.Add(ex.Message); }
    }
    return hechos + " cambios aplicados." + (avisos.Count > 0 ? "\n" + String.Join("\n", avisos) : "");
  }
}

// ---------- Programas de inicio ----------
sealed class ProgramaInicio {
  public string Nombre, Orden, Aprobado;   // Aprobado = clave StartupApproved
  public bool Activo;
  // El nombre del proceso que abre la orden de inicio: «"C:\x\Chat.exe" --fondo» es Chat.
  public static string Proceso(string orden) {
    var m = System.Text.RegularExpressions.Regex.Match(orden ?? "", "^\\s*\"?(.*?\\.exe)(?=\"|\\s|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    return m.Success ? m.Groups[1].Value.Split('\\', '/').Last().Replace(".exe", "").Replace(".EXE", "") : null;
  }
  // Memoria que ocupa ahora, contando las copias que abre de sí mismo; 0 si no está en marcha.
  public long Memoria() {
    var n = Proceso(Orden);
    long suma = 0;
    if (n != null) foreach (var p in System.Diagnostics.Process.GetProcessesByName(n)) using (p) suma += p.PrivateMemorySize64;   // sin la memoria compartida, que se contaría una vez por copia
    return suma;
  }
  // Lo que se enseña: sin extensiones ni los códigos que añade cada programa.
  public string Visible {
    get {
      if (Nombre == "SecurityHealth") return "Icono de Seguridad de Windows";
      if (Nombre.StartsWith("MicrosoftEdgeAutoLaunch")) return "Microsoft Edge (arranque automático)";
      return Nombre.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? Nombre.Substring(0, Nombre.Length - 4) : Nombre;
    }
  }
}
static class Arranque {
  const string Base = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
  public const string DeTodos = "HKLM\\" + Base;
  public static List<ProgramaInicio> Listar() {
    var l = new List<ProgramaInicio>();
    // Los sitios que mira Windows: del usuario, de todos y, aparte, los programas de 32 bits.
    foreach (var s in new[] { Tuple.Create(Registry.CurrentUser, @"Software\", "HKCU\\" + Base + "Run"), Tuple.Create(Registry.LocalMachine, @"Software\", DeTodos + "Run"),
        Tuple.Create(Registry.LocalMachine, @"Software\WOW6432Node\", DeTodos + "Run32") })
      using (var k = s.Item1.OpenSubKey(s.Item2 + @"Microsoft\Windows\CurrentVersion\Run"))
        if (k != null) foreach (var n in k.GetValueNames().Where(x => x.Length > 0))
          l.Add(new ProgramaInicio { Nombre = n, Orden = Convert.ToString(k.GetValue(n)), Aprobado = s.Item3 });
    foreach (var c in new[] { Tuple.Create(Environment.SpecialFolder.Startup, "HKCU\\" + Base), Tuple.Create(Environment.SpecialFolder.CommonStartup, DeTodos) }) {
      var carpeta = Environment.GetFolderPath(c.Item1);
      if (Directory.Exists(carpeta))
        foreach (var f in Directory.GetFiles(carpeta).Where(f => !f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)))
          l.Add(new ProgramaInicio { Nombre = Path.GetFileName(f), Orden = f, Aprobado = c.Item2 + "StartupFolder" });
    }
    foreach (var p in l) {
      string clase;
      var v = Nucleo.Leer(new Cambio { Destino = p.Aprobado, Nombre = p.Nombre, Clase = "Binary" }, out clase);
      p.Activo = v == null || (Convert.FromBase64String(v)[0] & 1) == 0;
    }
    return l;
  }
  // Windows espera antes de abrir cada programa de inicio; así arrancan uno detrás de otro sin pausas.
  public static Cambio[] SinEspera() {
    const string k = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize";
    return new[] { Cambio.Dword(k, "StartupDelayInMSec", 0), Cambio.Dword(k, "WaitForIdleState", 0) };
  }
  // Tiendas de juegos, navegadores y actualizadores: se abren igual cuando se usan. Nada de copias en la nube, mensajes, antivirus ni controladores.
  static readonly System.Text.RegularExpressions.Regex Prescindible = new System.Text.RegularExpressions.Regex(@"^(msedge|chrome|brave|vivaldi|opera\w*|launcher_opera|browser_assistant|steam|epicgameslauncher|galaxyclient|eadesktop|ealauncher|origin|upc|ubisoftconnect|battle\.net|riotclient\w*|googleupdate\w*|adobearm|ccxprocess|adobecollabsync|jusched|skype|utorrent\w*|bittorrent|ccleaner\w*)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
  public static bool Sobra(ProgramaInicio p) { return p.Activo && p.Aprobado.StartsWith("HKCU", StringComparison.Ordinal) && Prescindible.IsMatch(ProgramaInicio.Proceso(p.Orden) ?? ""); }
  // Quita la espera y los prescindibles. Lo que la persona haya vuelto a poner se respeta. Devuelve qué ha quitado; vacío si nada.
  public static string Aligerar() {
    Nucleo.Aplicar("limpieza", "Programas de inicio sin espera", SinEspera());
    const string no = "No abrir al encender: ";
    var ya = new HashSet<string>(Nucleo.Historial().Select(e => e.Texto));
    var l = Listar().Where(p => Sobra(p) && !ya.Contains(no + p.Nombre)).ToList();
    foreach (var p in l) Nucleo.Aplicar("limpieza", no + p.Nombre, new[] { Estado(p, false) });
    return l.Count == 0 ? "" : "Ya no se abre" + (l.Count > 1 ? "n" : "") + " al encender: " + String.Join(", ", l.Select(p => p.Visible.Replace(" (arranque automático)", ""))) + ". No he desinstalado nada.";
  }
  // Los de todos los usuarios piden permiso de administrador; los propios, no.
  public static void Poner(ProgramaInicio p, bool activo) {
    var cambio = Estado(p, activo);
    if (cambio.Admin && !Entorno.EsAdmin()) Nucleo.Elevar("--elevado inicio \"" + p.Nombre.Replace("\"", "") + "\" " + (activo ? "1 " : "0 ") + p.Aprobado.Split('\\').Last());
    else Nucleo.Aplicar("inicio", p.Nombre + (activo ? ": activar" : ": desactivar"), new[] { cambio });
  }
  public static Cambio Estado(ProgramaInicio p, bool activo) {
    var b = new byte[12];
    b[0] = (byte)(activo ? 2 : 3);
    return new Cambio { Destino = p.Aprobado, Nombre = p.Nombre, Clase = "Binary", Valor = Convert.ToBase64String(b) };
  }
}

// ---------- Archivos temporales ----------
static class Temporales {
  public static string Carpeta { get { return Path.GetFullPath(Path.GetTempPath()); } }
  // Solo ficheros de más de un día, sin seguir enlaces ni carpetas redirigidas.
  public static List<FileInfo> Buscar(string raiz) {
    var l = new List<FileInfo>();
    var limite = DateTime.Now.AddDays(-1);
    var pendientes = new Stack<DirectoryInfo>();
    pendientes.Push(new DirectoryInfo(raiz));
    while (pendientes.Count > 0) {
      var d = pendientes.Pop();
      try {
        if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
        foreach (var f in d.GetFiles())
          if ((f.Attributes & FileAttributes.ReparsePoint) == 0 && f.LastWriteTime < limite && f.CreationTime < limite) l.Add(f);
        foreach (var s in d.GetDirectories()) pendientes.Push(s);
      } catch (UnauthorizedAccessException) { } catch (IOException) { }
    }
    return l;
  }
  public static long Borrado;   // bytes de la última vez
  public static string Borrar(string raiz) {
    var completa = Path.GetFullPath(raiz).TrimEnd('\\') + "\\";
    if (!completa.StartsWith(Carpeta, StringComparison.OrdinalIgnoreCase))
      throw new InvalidOperationException("Solo se borran temporales.");
    int n = 0, saltados = 0;
    long bytes = 0;
    foreach (var f in Buscar(raiz)) {
      try { long t = f.Length; f.Delete(); n++; bytes += t; }
      catch (IOException) { saltados++; } catch (UnauthorizedAccessException) { saltados++; }
    }
    Borrado = bytes;
    Registro.Anotar("Temporales: " + n + " borrados, " + bytes + " bytes, " + saltados + " en uso");
    return n + " archivos borrados (" + (bytes / 1048576.0).ToString("0.0") + " MB). " + saltados + " en uso o protegidos.";
  }
}

// ---------- Aplicaciones preinstaladas ----------
sealed class AppPrevia {
  public string Paquete, Nombre, Detalle, Riesgo;
}
static class Aplicaciones {
  static AppPrevia P(string p, string n, string d, string r) { return new AppPrevia { Paquete = p, Nombre = n, Detalle = d, Riesgo = r }; }
  // Lista cerrada: nunca Store, seguridad, componentes del sistema ni códecs.
  public static readonly AppPrevia[] Conocidas = {
    P("Microsoft.BingNews", "Noticias", "Portal de noticias.", "Bajo"),
    P("Microsoft.BingWeather", "El Tiempo", "Previsión del tiempo.", "Bajo"),
    P("Microsoft.BingSearch", "Búsqueda de Bing", "Búsqueda web integrada.", "Bajo"),
    P("Microsoft.MicrosoftSolitaireCollection", "Solitario", "Juegos de cartas con anuncios.", "Bajo"),
    P("Microsoft.MicrosoftOfficeHub", "Microsoft 365", "Acceso promocional a Office.", "Bajo"),
    P("Microsoft.Todos", "To Do", "Lista de tareas.", "Medio: tus listas se ven en la web"),
    P("Microsoft.PowerAutomateDesktop", "Power Automate", "Automatización de escritorio.", "Bajo"),
    P("Microsoft.WindowsFeedbackHub", "Centro de opiniones", "Enviar comentarios a Microsoft.", "Bajo"),
    P("Microsoft.GetHelp", "Obtener ayuda", "Asistente de soporte.", "Medio: algunos solucionadores la usan"),
    P("Microsoft.WindowsMaps", "Mapas", "Mapas sin conexión.", "Bajo"),
    P("Microsoft.ZuneVideo", "Películas y TV", "Reproductor de vídeo antiguo.", "Bajo"),
    P("Microsoft.ZuneMusic", "Reproductor multimedia", "Reproduce música y vídeo.", "Medio: es el reproductor por defecto"),
    P("Microsoft.People", "Contactos", "Agenda.", "Bajo"),
    P("Microsoft.YourPhone", "Enlace Móvil", "Conecta tu teléfono.", "Medio si usas el móvil con el PC"),
    P("Clipchamp.Clipchamp", "Clipchamp", "Editor de vídeo.", "Bajo"),
    P("MicrosoftCorporationII.QuickAssist", "Asistencia rápida", "Ayuda remota.", "Medio: útil para soporte"),
  };
  public static List<AppPrevia> Instaladas() {
    var nombres = new HashSet<string>(Proc.PowerShell("(Get-AppxPackage).Name").Split(new[] { '\r', '\n' },
      StringSplitOptions.RemoveEmptyEntries), StringComparer.OrdinalIgnoreCase);
    return Conocidas.Where(a => nombres.Contains(a.Paquete)).ToList();
  }
  public static int Quitar(AppPrevia a) {
    return Nucleo.Aplicar("aplicaciones", "Quitar " + a.Nombre, new[] { new Cambio { Tipo = "appx", Destino = a.Paquete, Valor = null } });
  }
}

// ---------- Personalización ----------
sealed class Opcion {
  public string Id, Titulo, Nota;
  public string[] Valores;
  public Func<int, Cambio[]> Cambios;
  public int Fabrica = -1;   // la que vale en Windows mientras nadie la ha tocado
  public int Actual() {
    string clase;
    if (Fabrica >= 0 && Cambios(0).All(c => Nucleo.Leer(c, out clase) == null)) return Fabrica;
    for (int i = 0; i < Valores.Length; i++) if (Cambios(i).All(Nucleo.Verificar)) return i;
    return -1;
  }
}
static class Personalizacion {
  const string AV = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
  const string TEMA = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
  const string MENU = @"HKCU\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";
  public static readonly string[] Acentos = { "#0078D4", "#E81123", "#10893E", "#FF8C00", "#8764B8" };

  static Opcion O(string id, string titulo, string nota, string[] valores, Func<int, Cambio[]> cambios, int fabrica = -1) {
    return new Opcion { Fabrica = fabrica, Id = id, Titulo = titulo, Nota = nota, Valores = valores, Cambios = cambios };
  }
  public static uint Abgr(string hex) {
    uint rgb = Convert.ToUInt32(hex.Substring(1), 16);
    return 0xFF000000u | ((rgb & 0xFF) << 16) | (rgb & 0xFF00) | (rgb >> 16);
  }
  public static readonly Opcion[] Opciones = {
    O("modo", "Modo de Windows", "Algunas apps cambian al abrirlas de nuevo.", new[] { "Claro", "Oscuro" },
      i => new[] { Cambio.Dword(TEMA, "AppsUseLightTheme", i == 0 ? 1 : 0), Cambio.Dword(TEMA, "SystemUsesLightTheme", i == 0 ? 1 : 0) }, 0),
    O("acento", "Color de acento de Windows", "Se ve del todo al volver a iniciar sesión.", new[] { "Azul", "Rojo", "Verde", "Naranja", "Violeta" },
      i => new[] { Cambio.Dword(@"HKCU\Software\Microsoft\Windows\DWM", "AccentColor", unchecked((int)Abgr(Acentos[i]))),
        Cambio.Dword(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentColorMenu", unchecked((int)Abgr(Acentos[i]))) }),
    O("iconos", "Tamaño de iconos del escritorio", "", new[] { "Pequeños", "Medianos", "Grandes" },
      i => new[] { Cambio.Dword(@"HKCU\Software\Microsoft\Windows\Shell\Bags\1\Desktop", "IconSize", new[] { 32, 48, 96 }[i]) }, 1),
    O("barra", "Alineación de la barra de tareas", "", new[] { "Izquierda", "Centro" },
      i => new[] { Cambio.Dword(AV, "TaskbarAl", i) }, 1),
    O("menu", "Menú contextual", "Se ve al volver a iniciar sesión.", new[] { "Moderno", "Clásico" },
      i => new[] { new Cambio { Destino = MENU, Nombre = "", Clase = "String", Valor = i == 0 ? null : "" } }),
    O("extensiones", "Extensiones de archivo", "", new[] { "Ocultas", "Visibles" },
      i => new[] { Cambio.Dword(AV, "HideFileExt", i == 0 ? 1 : 0) }, 0),
    O("ocultos", "Archivos ocultos", "", new[] { "Ocultos", "Visibles" },
      i => new[] { Cambio.Dword(AV, "Hidden", i == 0 ? 2 : 1) }, 0),
  };

  public static void Elegir(Opcion o, int i) { Nucleo.Aplicar("personalizacion", o.Titulo + ": " + o.Valores[i], o.Cambios(i)); }
  public static void PonerFondo(string ruta) {
    Nucleo.Aplicar("personalizacion", "Fondo de pantalla", new[] { new Cambio { Tipo = "fondo", Valor = ruta } });
  }

  // Perfil = id de opción -> índice. Al importar solo se admiten opciones conocidas.
  public static void Exportar(string fichero) {
    var d = new Dictionary<string, object> { { "fondo", Fondo.Actual() } };
    foreach (var o in Opciones) { int i = o.Actual(); if (i >= 0) d[o.Id] = i; }
    File.WriteAllText(fichero, new JavaScriptSerializer().Serialize(d));
  }
  public static int Importar(string fichero) {
    if (new FileInfo(fichero).Length > 65536) throw new InvalidDataException("No es un perfil de Horizon PC.");
    var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(fichero));
    var elegidos = new List<Tuple<Opcion, int>>();
    foreach (var o in Opciones) {
      object v;
      if (!d.TryGetValue(o.Id, out v)) continue;
      if (!(v is int) || (int)v < 0 || (int)v >= o.Valores.Length) throw new InvalidDataException("Valor no válido en " + o.Id);
      elegidos.Add(Tuple.Create(o, (int)v));
    }
    if (elegidos.Count == 0) throw new InvalidDataException("No es un perfil de Horizon PC.");
    foreach (var e in elegidos) Elegir(e.Item1, e.Item2);
    object fondo;
    if (d.TryGetValue("fondo", out fondo) && Entorno.EsLocal(Convert.ToString(fondo)) && File.Exists(Convert.ToString(fondo))) PonerFondo(Convert.ToString(fondo));
    return elegidos.Count;
  }
}
