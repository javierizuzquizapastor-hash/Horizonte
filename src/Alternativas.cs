// Programas que hacen lo mismo gastando menos. Lista revisada a mano el 26-12-2026: solo páginas y paquetes oficiales.
// La IA contesta con esto en vez de inventarse nombres: de los más conocidos hay copias con virus.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

sealed class Ligero {
  public string Regla, Nombre, Destino, Por, Ojo;   // Destino: paquete de winget, página web o null si es solo un consejo
}

static class Alternativas {
  static Ligero L(string regla, string nombre, string destino, string por, string ojo = null) { return new Ligero { Regla = "^(?:" + regla + ")$", Nombre = nombre, Destino = destino, Por = por, Ojo = ojo }; }
  // La regla se compara con el nombre del proceso y con el que dice la persona, en minúsculas y sin tildes.
  public static readonly Ligero[] Todas = {
    L("discord.*", "Discord Phoenix", "https://support.discord.com/hc/en-us/articles/45653406599575", "La versión ligera de la propia Discord. Se activa en sus ajustes.", "De momento, solo con Nitro."),
    L("discord.*", "RustCord", "https://rustcord.app", "Hecho desde cero, sin un navegador dentro. Su autor mide entre 50 y 250 MB de memoria.", "No es de Discord: sus normas no permiten programas ajenos y podrían cerrarte la cuenta. Descárgalo solo de rustcord.app: rustcord.net es una copia con virus."),
    L("spotify.*", "Spotifast", "crmne.Spotifast", "Tu Spotify en un programa pequeño. Su autor habla de 100 a 250 MB de memoria.", "Necesita Spotify Premium y no es de Spotify."),
    L("whatsapp.*", "WhatsApp en el navegador", "https://web.whatsapp.com", "Si ya tienes el navegador abierto, una pestaña gasta menos que otro programa."),
    L("(?:ms-?)?teams.*", "Teams en el navegador", "https://teams.microsoft.com", "Si ya tienes el navegador abierto, una pestaña gasta menos que otro programa."),
    L("slack.*", "Slack en el navegador", "https://app.slack.com", "Si ya tienes el navegador abierto, una pestaña gasta menos que otro programa."),
    L("code|vs ?code|visual studio code", "Zed", "ZedIndustries.Zed", "Editor de código rápido, sin un navegador dentro.", "No tiene todas las extensiones de VS Code."),
    L("chrome|google chrome|msedge|(?:microsoft )?edge|brave|opera.*|vivaldi|navegador", "El ahorro de memoria de tu navegador", null, "Está en su configuración, en Rendimiento: duerme las pestañas que no miras. Se nota más que cambiar de navegador."),
    L("(?:microsoft\\.)?photos|fotos", "IrfanView", "IrfanSkiljan.IrfanView", "Abre fotos al instante. Una comparativa de enero de 2026 midió 18 MB frente a 429."),
    L("acrobat.*|acrord32|adobe reader|adobe acrobat|lector de pdf|pdf", "SumatraPDF", "SumatraPDF.SumatraPDF", "Abre PDF con muy poca memoria.", "Es para leer, no para editar."),
    L("microsoft\\.media\\.player|wmplayer|reproductor.*|video\\.ui", "MPC-HC", "clsid2.mpc-hc", "Reproductor de vídeo pequeño y sin adornos."),
    L("itunes.*|musica", "foobar2000", "PeterPawlowski.foobar2000", "Para tu música guardada, muy ligero.", "No sirve para copias del iPhone."),
    L("notepad|bloc de notas", "Notepad++", "Notepad++.Notepad++", "Más opciones y menos memoria."),
    L("photoshop.*|gimp.*", "paint.net", "dotPDN.PaintDotNet", "Para retoques normales arranca antes y ocupa mucho menos.", "No llega a todo lo que hace Photoshop."),
    L("utorrent.*|bittorrent.*", "qBittorrent", "qBittorrent.qBittorrent", "Lo mismo, sin anuncios."),
    L("streamlabs.*", "OBS Studio", "OBSProject.OBSStudio", "Es la base de Streamlabs, sin lo que lleva encima."),
    L("icue|razer.*|armourycrate.*|armoury crate|lghub.*|luces", "OpenRGB", "OpenRGB.OpenRGB", "Maneja las luces de casi todas las marcas con un solo programa.", "Comprueba antes que tu modelo esté en su lista."),
    L("searchhost|buscador", "Everything", "voidtools.Everything", "Encuentra archivos por su nombre al instante."),
    L("avast.*|avg.*|mcafee.*|norton.*", "El antivirus de Windows", null, "Ya viene puesto y se activa solo al quitar el otro."),
    L("ccleaner.*", "Horizon PC", null, "La limpieza ya la hago yo. Dime «libera espacio»."),
    L("epicgameslauncher|epic.*", "Cerrarlo al jugar", null, "Muchos juegos siguen funcionando con la tienda cerrada. Dime «cierra Epic al jugar»."),
    L("steam.*", "El modo de bajo rendimiento de Steam", null, "Está en sus parámetros, en Biblioteca. Quita animaciones y gasta menos."),
  };
  static string Limpio(string x) { return Regex.Replace(Ayuda.Llano(x ?? "").Trim(), @"\.exe$|^(?:el|la|los|las|mi) ", ""); }
  public static List<Ligero> Para(string programa) { var n = Limpio(programa); return Todas.Where(a => Regex.IsMatch(n, a.Regla)).ToList(); }
  public static Ligero De(string programa) { return Para(programa).FirstOrDefault(); }
  // Las que tocan los programas que nombra una frase, para dárselas a la IA.
  public static List<Ligero> EnFrase(string frase) {
    var p = Regex.Split(Ayuda.Llano(frase ?? ""), @"[^\w+.-]+").Where(x => x.Length > 3).ToList();
    return p.Concat(p.Zip(p.Skip(1), (a, b) => a + " " + b)).SelectMany(Para).Distinct().ToList();
  }
  public static string Linea(Ligero a) { return a.Nombre + ": " + a.Por + (a.Ojo == null ? "" : " " + a.Ojo); }
  static void Boton(Contestacion r, Ligero a) {
    if (a.Destino == null) return;
    if (a.Destino.StartsWith("https://")) r.Con("Ver " + a.Nombre, a.Destino); else r.Con("Instalar " + a.Nombre, "hacer:ligero-instalar|" + a.Destino);
  }
  public static Contestacion Contar(string x) {
    if (x.Length == 0) return DeEsteEquipo();
    var l = Para(x);
    if (l.Count == 0) return new Contestacion { Texto = "De «" + x + "» no tengo comprobado ninguno más ligero, y no me lo voy a inventar." }.Con("Buscarlo en internet", "hacer:web|alternativa ligera a " + x + " para windows").Con("Cerrar " + x, "hacer:cerrar|" + x);
    var r = new Contestacion { Texto = String.Join("\n", l.Select(a => "• " + Linea(a))) };
    foreach (var a in l) Boton(r, a);
    return r;
  }
  // Lo abierto ahora mismo, con lo que ocupa de verdad, y su recambio.
  static Contestacion DeEsteEquipo() {
    var m = Diagnostico.Medir(300);
    var l = m.Procesos.Where(p => p.Item3 > 150L << 20).OrderByDescending(p => p.Item3).Select(p => new { p, a = De(p.Item1) }).Where(x => x.a != null).GroupBy(x => x.a).Select(g => g.First()).Take(5).ToList();
    if (l.Count == 0) return new Contestacion { Texto = "De lo que tienes abierto, nada pesado tiene un recambio más ligero que conozca. Pregúntame por uno: «algo más ligero que Discord»." }.Con("Optimizar ahora", "hacer:optimizar");
    var r = new Contestacion { Texto = "Esto es lo que tienes abierto y por qué lo cambiaría:\n" + String.Join("\n", l.Select(x => "• " + Diagnostico.Quien(x.p.Item1) + " (" + Espacio.Tam(x.p.Item3) + ") → " + Linea(x.a))) };
    foreach (var x in l) Boton(r, x.a);
    return r;
  }
}
