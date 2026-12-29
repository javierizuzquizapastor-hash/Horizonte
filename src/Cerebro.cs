// El asistente por dentro: sus ajustes, la conversación (una sola, se vea donde se vea) y la voz.
// Orden al contestar: confirmaciones, rutinas, órdenes, acciones de la lista, guías preparadas y, al final, la IA local.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

sealed class Rutina {
  public string Frase = "", Dato = "";   // Dato: la hora o el programa que la dispara
  public int Cuando;                     // ver Automatico.Momentos; 0 = solo al decirla
  public List<string> Pasos = new List<string>();
}

sealed class AjustesAsistente {
  public string Nombre = "Sol", Persona = "", Tono = "Cercano", Tamano = "Mediano", Forma = "Sol", Color = "Miel", Reposo = "Se queda asomada", Atajo = "Ctrl+Alt+S", Avisos = "Todo", Instrucciones = "", Ciudad = "";
  public string SilencioDe = "22:00", SilencioA = "08:00";
  public bool Visible = true, Silencio, Oir, Voz, Confirmar, Recordar = true, Presentado, General;   // General: el chat a la vista es el de preguntas, no el del equipo
  public int Opacidad = 100;
  public double X = -1;   // -1 = en su sitio de siempre
  public List<string> Temas = new List<string> { "seguridad", "rendimiento", "disco", "bateria", "inicio", "descargas" };
  public List<string> Chips = new List<string> { "revisar", "proteccion", "acelerar", "gasta", "jugar" };
  public List<Rutina> Rutinas = new List<Rutina> { new Rutina { Frase = "modo trabajo", Pasos = new List<string> { "quita el modo juego", "energía normal", "qué alarmas tengo" } } };
  public List<string> Cerrables = new List<string>();   // los que puede cerrar sola si falta memoria
  public List<string> Conocidos = new List<string>();   // programas de inicio que ya se han visto
}

static class Sol {
  public static readonly string[] Tonos = { "Cercano", "Breve", "Detallado" }, Tamanos = { "Pequeño", "Mediano", "Grande" }, Formas = { "Sol", "Luna", "Nube" },
    Colores = { "Miel", "Cielo", "Coral", "Bosque", "Lavanda", "El de Windows" }, Reposos = { "Se queda asomada", "Se queda entera", "Se esconde" }, Atajos = { "Ctrl+Alt+S", "Ctrl+Alt+H", "Alt+Espacio", "Ninguno" },
    Avisos = { "Todo", "Solo lo importante", "Ninguno" };
  public static readonly string[][] Temas = { new[] { "seguridad", "Seguridad" }, new[] { "rendimiento", "Memoria y procesador" }, new[] { "disco", "Espacio en el disco" },
    new[] { "bateria", "Batería" }, new[] { "inicio", "Programas nuevos al encender" }, new[] { "descargas", "Programas que descargo" } };
  static string Fichero { get { return Entorno.Ruta("asistente.json"); } }
  static AjustesAsistente actual;
  public static AjustesAsistente Actual {
    get {
      if (actual != null) return actual;
      actual = Guardado.Leer<AjustesAsistente>(Fichero);
      if (!Formas.Contains(actual.Forma)) actual.Forma = Formas[0];   // figuras y colores de la 1.0
      if (!Colores.Contains(actual.Color)) actual.Color = Colores[0];
      return actual;
    }
  }
  public static event Action Cambiado;
  public static void Cambiar(Action<AjustesAsistente> como) {
    como(Actual);
    Guardar();
    if (Cambiado != null) Cambiado();
  }
  public static void Guardar() { Guardado.Escribir(Fichero, Actual); }
  public static string Mayuscula(string s) { s = s.Trim(); return s.Length == 0 ? s : Char.ToUpper(s[0]) + s.Substring(1); }
}

sealed class Turno {
  public bool Mio;
  public string Texto = "", Datos = "";   // Datos: lo que ha visto la IA para contestar
  public List<string[]> Botones = new List<string[]>();
}

// Lo que se ha entendido, sin hacer nada todavía.
sealed class Idea {
  public Accion Accion;
  public string Dato = "";
  public bool Segura;      // lo ha dicho claramente; si no, se propone con un botón
  public Guia Guia;
  public List<Accion> Quizas = new List<Accion>();
}

static class Cerebro {
  // Dos chats, cada uno con su memoria: el del equipo y el de preguntas de todo tipo.
  static readonly string[] Ficheros = { "charla.json", "charla-general.json" };
  static readonly List<Turno>[] turnos = new List<Turno>[2];
  public static bool General { get { return Sol.Actual.General; } }
  static int Cual { get { return General ? 1 : 0; } }
  static string Fichero { get { return Entorno.Ruta(Ficheros[Cual]); } }
  public static List<Turno> Turnos { get { return turnos[Cual] ?? (turnos[Cual] = Sol.Actual.Recordar ? Guardado.Leer<List<Turno>>(Fichero) : new List<Turno>()); } }
  // Lo que estuviera a medias se queda en su chat: no puede acabar escrito en el otro.
  public static void Cambiar(bool general) {
    if (general == General) return;
    Voz.Callar(); IA.Cancelar(); vez++;
    Pensando = false; pendiente = null; cola.Clear();
    Turnos.RemoveAll(t => !t.Mio && t.Texto.Length == 0);
    Sol.Actual.General = general; Sol.Guardar();
    Avisar();
  }
  public static event Action Cambio;            // hay algo nuevo que pintar
  public static event Action<Turno> Creciendo;  // la IA va escribiendo ese turno
  public static bool Pensando;
  static Action pendiente;                      // lo que haría un «sí»
  static readonly Queue<string> cola = new Queue<string>();
  static int vez;                               // sube con cada cosa que se le dice: lo que quede de la anterior se descarta
  static DateTime anterior;                     // cuándo fue lo último antes de esta pregunta

  public static void Avisar() { if (Cambio != null) Cambio(); }
  public static DateTime Ultima;      // cuándo se dijo algo por última vez
  static Turno Anadir(Turno t) {
    Ultima = DateTime.Now;
    Turnos.Add(t);
    while (Turnos.Count > 60) Turnos.RemoveAt(0);
    Avisar();
    return t;
  }
  static void Guardar() {
    // Los botones no se guardan: fuera de su momento no deben poder pulsarse.
    if (Sol.Actual.Recordar) Guardado.Escribir(Fichero, Turnos.Where(t => t.Texto.Length > 0).Select(t => new Turno { Mio = t.Mio, Texto = t.Texto, Datos = t.Datos }).ToList());
  }
  // Los dos chats; con uno, solo ese.
  public static void Olvidar(bool soloEste = false) {
    pendiente = null; cola.Clear();
    for (int i = 0; i < 2; i++) if (!soloEste || i == Cual) {
      turnos[i] = new List<Turno>();
      foreach (var f in new[] { Entorno.Ruta(Ficheros[i]), Entorno.Ruta(Ficheros[i] + ".bak") }) File.Delete(f);
    }
    Avisar();
  }
  public static Turno Contestar(Contestacion c) {
    var t = Anadir(new Turno { Texto = c.Texto, Botones = c.Botones });
    Guardar();
    if (Sol.Actual.Voz) Voz.Hablar(c.Texto);
    return t;
  }

  // ---------- entender ----------
  static readonly Regex Duda = new Regex(@"^(como|que es|que son|para que|donde|por que|porque|cual es|se puede|how|what is|what are|what's|why|where|which is|can i)\b");
  // Preguntas de criterio: las contesta la IA con los datos del equipo; la acción parecida queda como botón.
  static readonly Regex Abierta = new Regex(@"^(por que|porque|que me (recomiendas|aconsejas)|que (harias|opinas|crees)|deberia|me conviene|merece la pena|puedo (jugar|editar|usar|poner)|como (puedo|hago para) (mejorar|que)|es (bueno|suficiente|normal)|why|what (do you (recommend|think|suggest)|would you)|should i|is it (worth|good|enough|normal)|can i (play|edit|use|put)|how can i (improve|make))\b");
  public static Idea Entender(string texto) {
    var exacta = Acciones.Exacta(texto);
    if (exacta != null && (!General || exacta.Accion.Riesgo > 0 || exacta.Accion.Grupo == "Día a día" || exacta.Accion.Grupo == "Horizon PC")) return new Idea { Accion = exacta.Accion, Dato = exacta.Dato, Segura = true };
    var idea = new Idea();
    if (General) return idea;   // aquí una orden clara se cumple, pero lo que solo se parece a algo del equipo es para la IA
    var guia = Ayuda.Buscar(texto);
    if (guia == null && Curiosidad(texto)) return idea;
    var parecidas = Acciones.Parecidas(texto);
    idea.Quizas = parecidas.Where(p => p.Parecido >= 0.4).Select(p => p.Accion).Take(2).ToList();
    if (guia != null && guia.Palabras.Contains(").*(") || guia != null && Duda.IsMatch(Ayuda.Llano(Acciones.Directo(texto)))) { idea.Guia = guia; return idea; }
    if (parecidas.Count > 0 && parecidas[0].Parecido >= 0.5) {
      idea.Accion = parecidas[0].Accion;
      idea.Segura = idea.Accion.Riesgo == 0;   // mirar no hace daño; cambiar algo por parecido, nunca sin preguntar
      idea.Quizas.Remove(idea.Accion);
      if (!idea.Segura && HayIA && Abierta.IsMatch(Ayuda.Llano(Acciones.Directo(texto)))) { idea.Quizas.Insert(0, idea.Accion); idea.Accion = null; }
      return idea;
    }
    idea.Guia = guia;
    return idea;
  }
  // «pon modo oscuro y quita la islita»: se parte si se entiende cada trozo, o si solo así se entiende alguno.
  public static List<string> Partes(string texto) {
    var l = Regex.Split(texto, Idioma.Ingles ? @",?\s+(?:and then|then|and)\s+" : @",?\s+(?:y luego|y despu[eé]s|luego|y)\s+", RegexOptions.IgnoreCase).Where(p => p.Trim().Length > 0).ToList();
    Func<string, bool> clara = p => Ordenes.Rapida(p) || Acciones.Exacta(p) != null;
    return l.Count > 1 && (l.All(clara) || (!clara(texto) && l.Any(clara))) ? l : new List<string> { texto };
  }
  public static Rutina RutinaDe(string texto) {
    var t = Ayuda.Llano(Acciones.Pelado(texto));
    return Sol.Actual.Rutinas.FirstOrDefault(r => r.Frase.Trim().Length > 0 && Ayuda.Llano(r.Frase.Trim()) == t);
  }

  // ---------- conversar ----------
  public static async void Decir(string texto, Ventana v) {
    texto = (texto ?? "").Trim();
    if (texto.Length == 0) return;
    if (texto.Length > 600) texto = texto.Substring(0, 600);
    Voz.Callar();
    IA.Cancelar();
    vez++;
    Pensando = false;
    Turnos.RemoveAll(t => !t.Mio && t.Texto.Length == 0);
    anterior = Ultima;
    cola.Clear();
    var ultima = Turnos.LastOrDefault();
    var ofrecido = ultima == null || ultima.Mio || (DateTime.Now - Ultima).TotalMinutes > 30 ? new List<string>() : ultima.Botones.Select(b => b[1]).ToList();
    foreach (var t in Turnos) t.Botones.Clear();
    Anadir(new Turno { Mio = true, Texto = texto });
    try {
      if (!General && ArreglaEso.IsMatch(Llana(texto)) && !(pendiente != null && Generica.IsMatch(Llana(texto)))) {
        var consejo = Consejero.Actual;
        if (consejo != null && consejo.Orden != null) ofrecido.Add(consejo.Orden);
        var orden = Arreglo(ofrecido, texto);
        if (orden != null) { pendiente = null; if (consejo != null && orden == Hace(consejo.Orden)) Consejero.AhoraNo(); Cumplir(orden, v); return; }
        if (Generica.IsMatch(Llana(texto)) && !Regex.IsMatch(Llana(texto), "^(?:si|vale|venga|dale)$")) { Contestar(new Contestacion { Texto = "¿Qué quieres que arregle?" }.Con("Optimizar el equipo", "hacer:optimizar").Con("Liberar espacio", "hacer:liberar").Con("Revisarlo todo", "hacer:revisar")); return; }
      }
      await Atender(texto, v);
    }
    catch (Exception ex) { Registro.Anotar(ex.ToString()); Contestar("No he podido: " + ex.Message); }
  }
  static string Llana(string texto) { return Regex.Replace(Regex.Replace(Ayuda.Llano(Idioma.Orden(texto)), @"[^\w\s]", " ").Trim(), @"\s+", " "); }
  // «Arréglalo», «libéralo», «quítalos»: lo que acaba de ofrecer. Vale para la última respuesta y para el aviso a la vista.
  static readonly Regex Generica = new Regex(@"^(?:(?:si|vale|venga|pues|ok|dale) )*(?:arregla(?:lo|los|me)?|soluciona(?:lo|los)?|haz(?:lo|los)|hacedlo|mejoralo|optimizalo|encargate|adelante)(?: (?:eso|esto|todo|tu|ya|por mi|por favor|sol[oa]|entonces|de eso|de todo))*$");
  static readonly Regex ArreglaEso = new Regex(Generica + @"|^(?:(?:si|vale|venga|pues|ok) )*(?:libera|borra|limpia|quita|desinstala|elimina|cierra)(?:lo|los|la|las)(?: (?:todo|todos|tu|ya|por favor))*$");
  // Mirar otra vez no arregla nada: se cambia por lo que lo hace.
  static string Hace(string orden) { return orden == "hacer:temporales" ? "hacer:liberar" : orden == "hacer:gasta" ? "hacer:optimizar" : orden; }
  public static string Arreglo(List<string> ofrecido, string texto) {
    var t = Llana(texto);
    var l = ofrecido.Select(Hace).Where(o => o.StartsWith("varias:") || o.StartsWith("hacer:") && Acciones.De(o.Substring(6).Split('|')[0]) != null && Acciones.De(o.Substring(6).Split('|')[0]).Riesgo > 0).ToList();
    var de = Regex.IsMatch(t, "libera|limpia|borra") ? "liberar|borrar-temporales|papelera|tirar" : Regex.IsMatch(t, "cierra") ? "cerrar|optimizar" : Regex.IsMatch(t, "desinstala|quita|elimina") ? "desinstalar|inicio-no|liberar" : null;
    if (de != null) return de.Split('|').Select(id => l.FirstOrDefault(o => o.Substring(6).Split('|')[0] == id)).FirstOrDefault(o => o != null) ?? (ofrecido.Contains("hacer:olvidados") ? "hacer:olvidados" : null);
    return l.FirstOrDefault(o => o.StartsWith("varias:")) ?? l.FirstOrDefault() ?? (ofrecido.Contains("hacer:olvidados") ? "hacer:olvidados" : null);
  }
  static async Task Atender(string texto, Ventana v) {
    var corto = Ayuda.Llano(texto).Trim('.', '!', '¡', ' ');
    bool si = Regex.IsMatch(corto, @"^(si|vale|ok|claro|hazlo|adelante|dale|venga|por favor|yes|yeah|yep|sure|okay|do it|go ahead|please)$") || pendiente != null && Generica.IsMatch(Llana(texto)), no = Regex.IsMatch(corto, @"^(no|ahora no|mejor no|dejalo|cancela|nope|not now|no thanks|never mind|leave it|cancel)$");
    var consejo = General ? null : Consejero.Actual;
    if (si && pendiente != null) { var hacer = pendiente; pendiente = null; hacer(); return; }
    if (no && pendiente != null) { pendiente = null; Contestar("Vale, no hago nada."); return; }
    pendiente = null;
    if (si && consejo != null && consejo.Orden != null) { Consejero.AhoraNo(); Cumplir(consejo.Orden, v); return; }
    if (no && consejo != null) { Consejero.AhoraNo(); Contestar("Vale, no insisto."); return; }

    // Un «sí» o un «no» suelto no es una pregunta para la IA.
    if (no) { Contestar("Vale."); return; }
    if (si) { Contestar("Dime qué quieres que haga."); return; }

    var rutina = RutinaDe(texto);
    foreach (var p in rutina != null ? rutina.Pasos : Partes(texto)) cola.Enqueue(p);
    await Seguir(v, rutina == null);
  }
  // Hace los pasos uno detrás de otro; el que necesita permiso se para y sigue cuando llega el sí.
  static async Task Seguir(Ventana v, bool conversar) {
    int mia = vez;
    while (mia == vez && cola.Count > 0) {
      var texto = cola.Dequeue();
      texto = Clima.Sigue(texto) ?? texto;
      var hecho = Ordenes.Cumplir(Acciones.Directo(texto), v, texto);
      if (hecho != null) { Contestar(hecho); continue; }
      var idea = Entender(texto);
      if (idea.Accion != null && idea.Segura) { if (await Pedir(idea.Accion, idea.Dato, v)) continue; return; }
      if (!conversar) { Contestar("No entiendo este paso de la rutina: «" + texto + "»."); continue; }
      if (idea.Accion != null) {
        var c = new Contestacion { Texto = "¿Quieres que haga esto? " + idea.Accion.Nombre + "." }.Con(idea.Accion.Nombre, "hacer:" + idea.Accion.Id);
        foreach (var q in idea.Quizas) c.Con(q.Nombre, "hacer:" + q.Id);
        var accion = idea.Accion;
        pendiente = () => Cumplir("hacer:" + accion.Id, v);
        Contestar(c);
      } else if (idea.Guia != null) {
        Contestacion c = idea.Guia.Texto;
        if (idea.Guia.Boton != null) c.Con(idea.Guia.Boton, idea.Guia.Destino);
        foreach (var q in idea.Quizas) c.Con(q.Nombre, "hacer:" + q.Id);
        if (HayIA) c.Con("Preguntar también a la IA", "ia:" + texto);
        Contestar(c);
      } else await Conversar(texto, v, idea.Quizas);
    }
  }
  public static bool HayIA { get { return IA.Modo() > 0 && IA.Instalados().Count > 0; } }

  public static string PreguntaDe(Accion a, string dato) { return a.Pregunta != null ? a.Pregunta(dato) : "¿" + a.Nombre + "?"; }
  public static bool NecesitaPermiso(Accion a) { return a.Riesgo == 2 || (a.Riesgo == 1 && Sol.Actual.Confirmar); }
  // true si ya está hecho; false si espera un sí.
  static async Task<bool> Pedir(Accion a, string dato, Ventana v) {
    if (!NecesitaPermiso(a)) { await Hacer(a, dato, v); return true; }
    pendiente = async () => {
      try { await Hacer(a, dato, v); await Seguir(v, true); }
      catch (Exception ex) { Registro.Anotar(ex.ToString()); Contestar("No he podido: " + ex.Message); }
    };
    Contestar(new Contestacion { Texto = PreguntaDe(a, dato) }.Con("Sí", "si").Con("No", "no"));
    return false;
  }
  static async Task Hacer(Accion a, string dato, Ventana v) {
    var antes = a.Riesgo > 0 ? new HashSet<string>(Nucleo.Historial().Select(e => e.Id)) : null;
    Contestacion r;
    int mia = vez;
    Pensando = true;
    Avisar();
    try { r = a.Lenta ? await Task.Run(() => a.Hacer(dato, v)) : a.Hacer(dato, v); }
    catch (Exception ex) { Registro.Anotar(ex.ToString()); r = "No he podido: " + ex.Message; }
    finally { if (mia == vez) Pensando = false; }
    if (mia != vez && a.Riesgo == 0) return;   // ya se ha preguntado otra cosa; lo que cambia algo sí se cuenta
    if (r == null) { await Conversar(a.Nombre + ": " + dato, v, new List<Accion>()); return; }
    if (antes != null) {
      var nuevas = Nucleo.Historial().Where(e => !e.Revertido && !antes.Contains(e.Id) && e.Grupo != "gaming").Select(e => e.Id).ToList();
      if (nuevas.Count > 0) r.Con("Deshacer", "deshacer:" + String.Join(",", nuevas));
    }
    if (a.Id == "olvida") return;
    Contestar(r);
  }

  // Lo que hace un botón. Las órdenes las escribe Horizonte, nunca el modelo.
  public static async void Cumplir(string orden, Ventana v) {
    foreach (var t in Turnos) if (t.Botones.Any(b => b[1] == orden)) t.Botones = t.Botones.Where(b => b[1] != orden && orden != "si" && orden != "no").ToList();
    try {
      var partes = orden.Split(new[] { ':' }, 2);
      if (orden == "si" || orden == "no") {
        var hacer = pendiente;
        pendiente = null;
        if (orden == "no") { cola.Clear(); Contestar("Vale, no hago nada."); } else if (hacer != null) hacer();
      } else if (partes[0] == "hacer") {
        var p = partes[1].Split(new[] { '|' }, 2);
        var a = Acciones.De(p[0]);
        if (a == null) throw new InvalidOperationException("No conozco esa acción.");
        if (a.Grupo != "Día a día") Cambiar(false);   // lo del equipo se contesta en su chat
        // Pulsar el botón ya es pedirlo; lo que no tiene vuelta atrás se pregunta igual.
        if (a.Riesgo == 2) await Pedir(a, p.Length > 1 ? p[1] : "", v); else await Hacer(a, p.Length > 1 ? p[1] : "", v);
      } else if (partes[0] == "varias") {
        await Encadenar(partes[1].Split(','), v);
      } else if (partes[0] == "deshacer") {
        var ids = partes[1].Split(',');
        await Task.Run(() => Programa.Revertir(e => ids.Contains(e.Id)));
        if (v != null) { v.Pref.Tema = Preferencias.Leer().Tema; Estilo.Aplicar(v.Pref); }
        Contestar("Deshecho. Está como antes.");
      } else if (partes[0] == "pc") { Cambiar(false); Decir(partes[1], v); return; }
      else if (partes[0] == "ia") { IA.Cancelar(); vez++; await Conversar(partes[1], v, new List<Accion>()); }
      else Llevar(orden, v);
    } catch (Exception ex) { Registro.Anotar(ex.ToString()); Contestar("No he podido: " + ex.Message); }
    Avisar();
  }
  public static void Llevar(string destino, Ventana v) {
    if (destino.StartsWith("pagina:", StringComparison.Ordinal)) { v.Mostrar(); v.Ir(int.Parse(destino.Substring(7))); }
    else if (destino.StartsWith("util:", StringComparison.Ordinal)) Caja.Abrir(destino.Substring(5), v);
    else if (destino.StartsWith("panel:", StringComparison.Ordinal)) VentanaPanel.Alternar(v, destino.Substring(6));
    else Lanzador.Uri(destino);
  }

  // ---------- la IA local, para lo que no es una orden ----------
  // «¿y eso cómo se hace?» necesita lo de antes; una pregunta nueva, no: mezclarlas confunde al modelo y lo hace más lento.
  public static bool Sigue(string texto) {
    var t = Ayuda.Llano(texto).Trim(' ', '.', '!', '?');
    return Regex.IsMatch(t, @"^\W*(?:y|pero|entonces|por que|porque|sigue|continua|mas|otr[oa]s?|cual|seguro|explica\w*|resume\w*|repite\w*)\b(?:\W+\w+){0,3}\W*$|^\W*(?:y|pero|entonces)\b|\b(?:eso|esto|ese|esa|esos|esas|lo mismo|lo anterior|lo de antes|dijiste|has dicho|me dices|avis\w+)\b");
  }
  public static List<Tuple<bool, string>> Previos(List<Turno> l, string texto, TimeSpan hace) {
    if (!Sigue(texto) || hace.TotalMinutes > 10) return new List<Tuple<bool, string>>();
    return l.Where(t => t.Texto.Length > 0).Reverse().Skip(1).Take(2).Reverse().Select(t => Tuple.Create(t.Mio, t.Texto.Length > 400 ? t.Texto.Substring(0, 400) : t.Texto)).ToList();
  }
  // En «Chat» se recuerda siempre lo último que se ha hablado, con un tope para que no tarde más en contestar.
  public static List<Tuple<bool, string>> Memoria(List<Turno> l, TimeSpan hace) {
    var r = new List<Tuple<bool, string>>();
    if (hace.TotalMinutes > 60) return r;
    int queda = 1600;
    foreach (var t in l.Where(t => t.Texto.Length > 0).Reverse().Skip(1).Take(8)) {
      var x = t.Texto.Length > 400 ? t.Texto.Substring(0, 400) + "…" : t.Texto;
      if ((queda -= x.Length) < 0) break;
      r.Insert(0, Tuple.Create(t.Mio, x));
    }
    while (r.Count > 0 && !r[0].Item1) r.RemoveAt(0);   // que empiece por una pregunta
    return r;
  }
  static readonly Regex DelEquipo = new Regex(@"\b(?:mi|este|el) (?:pc|ordenador|equipo|portatil|grafica|procesador|disco)\b|\b(?:my|this) (?:pc|computer|laptop|graphics card|gpu|processor|cpu|disk|drive)\b");
  // Lo que suena a este equipo o a este programa. Lo demás es una pregunta cualquiera, aunque se haga en «Mi PC».
  static readonly Regex DePc = new Regex(@"\b(?:pc|ordenador|equipo|portatil|windows|horizon\w*|disco|memoria|ram|procesador|cpu|gpu|(?:tarjeta )?graficas?|drivers?|controlador(?:es)?|programas?|aplicacion(?:es)?|apps?|wi-?fi|red|virus|antivirus|defender|cortafuegos|pantallas?|monitor|raton|teclado|impresora|bluetooth|usb|fps|fotogramas|ventilador(?:es)?|temperaturas|jugar|juegos?|archivos?|carpetas?|papelera|descargas|actualiza\w*|arran\w+|inicio|lent[oa]s?|lag|tirones|rendimiento|optimi\w+|acelera\w*|ajustes?|configura\w*|barra|islita|menu|escritorio|fondo|iconos?|volumen|sonido|microfono|camara|brillo|modo|captura\w*|notificacion\w*|avisos?|atajos?|temporizador|alarmas?|recordatorios?|notas?|rutinas?|mascota|bateria|contrasena|vpn|navegador|instal\w+|desinstal\w+|consum\w+|gasta\w*|computer|laptop|disk|drive|processor|graphics|programs?|settings|taskbar|island|wallpaper|desktop|screen|mouse|keyboard|printer|games?|files?|folders?|slow|update\w*|startup|volume|sound|battery|password|browser|timer|reminders?)\b");
  static readonly Regex Pregunta = new Regex(@"^\W*(?:(?:oye|dime|sabes|y|hey|tell me)\W+)*(?:quien|quienes|que|cual|cuales|cuando|cuanto|cuanta|cuantos|cuantas|donde|de donde|a que|en que|por que|como|es verdad|existe|who|what|which|when|where|why|how|is|are|did|does)\b");
  public static bool DeTodo(string texto) { return !DePc.IsMatch(Ayuda.Llano(texto)); }
  static bool Curiosidad(string texto) { return DeTodo(texto) && Pregunta.IsMatch(Ayuda.Llano(texto)); }
  static async Task Conversar(string texto, Ventana v, List<Accion> quizas) {
    // Un modelo pequeño se equivoca con los datos del equipo: eso lo contesta quien lo ha medido.
    var tema = General || HayIA && IA.ModeloGrande() ? null : Diagnostico.Tema(texto);
    if (tema != null) { await Hacer(Acciones.De(tema), "", v); return; }
    if (!HayIA) {
      var c = new Contestacion { Texto = "Para eso no tengo una respuesta preparada." };
      foreach (var q in quizas) c.Con(q.Nombre, "hacer:" + q.Id);
      c.Con("Buscarlo en internet", "hacer:web|" + texto);
      if (IA.Instalados().Count == 0) c.Con("Instalar la IA local", "pagina:6"); else c.Con("Encender la IA", "pagina:" + Ventana.PaginaDeSol);
      Contestar(c);
      return;
    }
    var previos = General ? Memoria(Turnos, DateTime.Now - anterior) : Previos(Turnos, texto, DateTime.Now - anterior);
    bool general = General;
    var consejo = previos.Count > 0 && !general ? Consejero.Actual : null;
    int mia = vez, tanda = IA.Tanda;
    Pensando = true;
    var turno = Anadir(new Turno());
    try {
      Action<string> parcial = s => App(() => { if (mia != vez) return; turno.Texto = s; if (Creciendo != null) Creciendo(turno); });
      var r = await Task.Run(() => IA.Preguntar(texto, parcial, consejo == null ? null : "Aviso que Horizon PC acaba de mostrar: " + consejo.Texto, previos, tanda, general));
      // Detrás de los trozos que aún estén en cola, para que ninguno pise el final.
      App(() => {
        if (mia != vez) { Quitar(turno); return; }
        turno.Datos = r.Datos.Length > 0 ? r.Datos : previos.Count > 0 ? "Solo tu pregunta y lo último que hemos hablado." : "Solo tu pregunta.";
        foreach (var q in quizas) turno.Botones.Add(new[] { q.Nombre, "hacer:" + q.Id });
        if (general && DelEquipo.IsMatch(Ayuda.Llano(texto))) turno.Botones.Add(new[] { "Mirarlo en mi PC", "pc:" + texto });
        if (r.Datos.StartsWith(Internet.Marca)) turno.Botones.Add(new[] { "Ver la búsqueda", "hacer:web|" + texto });
        turno.Texto = r.Texto; Pensando = false; Guardar(); Avisar(); if (Sol.Actual.Voz) Voz.Hablar(r.Texto);
      });
    } catch (Exception ex) {
      App(() => {
        if (mia != vez) { Quitar(turno); return; }
        Registro.Anotar(ex.Message);
        turno.Texto = turno.Texto.Length > 0 ? turno.Texto + "…" : ex.Message; Pensando = false; Avisar();
      });
    }
  }
  // Una respuesta a medias de algo que ya no se quiere.
  static void Quitar(Turno t) { if (Turnos.Remove(t)) Avisar(); }
  static void App(Action a) { System.Windows.Application.Current.Dispatcher.BeginInvoke(a); }

  // Varias acciones de una vez («Arreglar lo recomendado»). Cada una sigue pidiendo su permiso si lo necesita.
  static async Task Encadenar(string[] ids, Ventana v) {
    cola.Clear();
    for (int i = 0; i < ids.Length; i++) {
      var a = Acciones.De(ids[i]);
      if (NecesitaPermiso(a)) {
        var resto = ids.Skip(i + 1).ToArray();
        pendiente = async () => {
          try { await Hacer(a, "", v); await Encadenar(resto, v); }
          catch (Exception ex) { Registro.Anotar(ex.ToString()); Contestar("No he podido: " + ex.Message); }
        };
        Contestar(new Contestacion { Texto = PreguntaDe(a, "") }.Con("Sí", "si").Con("No", "no"));
        return;
      }
      await Hacer(a, "", v);
    }
  }
}

// Voz de Windows, sin internet. Escucha una frase cuando se le pide y, solo si se ha activado, espera a oír «oye Sol».
static class Voz {
  static SpeechSynthesizer habla;
  static SpeechRecognitionEngine oido, portero;
  [System.Runtime.InteropServices.DllImport("winmm.dll")] static extern int waveInGetNumDevs();
  static RecognizerInfo Espanol { get { return SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == Idioma.Codigo); } }
  public static bool Puede { get { return waveInGetNumDevs() > 0 && Espanol != null; } }
  // Por qué no puede oír, dicho para la persona; null si puede.
  public static string Falta { get {
    return Espanol == null ? "Windows no tiene el reconocimiento de voz en español. Se añade en Configuración de Windows → Hora e idioma → Voz." :
      waveInGetNumDevs() == 0 ? "No encuentro ningún micrófono." :
      "Deny".Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged", "Value", null)) ||
      "Deny".Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone", "Value", null)) ?
        "Windows no deja usar el micrófono a los programas. Se cambia en Configuración de Windows → Privacidad → Micrófono." : null;
  } }
  public static bool Escuchando { get { return oido != null; } }
  public static string Legible(string s) { return Regex.Replace(s, @"[‼•✓·«»]", " ").Replace("\n", ". "); }
  public static void Hablar(string texto) {
    try {
      if (habla == null) {
        habla = new SpeechSynthesizer();
        var es = habla.GetInstalledVoices().FirstOrDefault(x => x.Enabled && x.VoiceInfo.Culture.TwoLetterISOLanguageName == Idioma.Codigo);
        if (es != null) habla.SelectVoice(es.VoiceInfo.Name);
        habla.SetOutputToDefaultAudioDevice();
      }
      habla.SpeakAsyncCancelAll();
      habla.SpeakAsync(Legible(texto.Length > 500 ? texto.Substring(0, 500) : texto));
    } catch (Exception ex) { Registro.Anotar("Voz: " + ex.Message); habla = null; }   // sin altavoces se queda en texto
  }
  public static void Callar() { if (habla != null) habla.SpeakAsyncCancelAll(); }

  // Las frases que Horizonte conoce pesan más que el dictado libre: así acierta mucho más.
  // Con Whisper, Windows solo tiene que separar las frases: basta el dictado.
  public static SpeechRecognitionEngine Oido(bool soloFrases = false) {
    var info = Espanol;
    if (info == null) throw new InvalidOperationException("Windows no tiene instalado el reconocimiento de voz en español.");
    var o = new SpeechRecognitionEngine(info);
    // De fábrica corta la frase a los 0,15 segundos de silencio: una pausa para respirar la partía por la mitad.
    o.EndSilenceTimeout = TimeSpan.FromSeconds(0.9); o.EndSilenceTimeoutAmbiguous = TimeSpan.FromSeconds(1.2);
    if (soloFrases) { o.LoadGrammar(new DictationGrammar()); return o; }
    var frases = Acciones.Todas.SelectMany(a => a.Frases).Concat(Sol.Actual.Rutinas.Select(r => r.Frase)).Concat(new[] { "sí", "no", "ayuda", "hola", "sube el volumen", "baja el volumen", "silencio", "deshacer" })
      .Where(f => f.Trim().Length > 0).Distinct().ToArray();
    o.LoadGrammar(new Grammar(new GrammarBuilder(new Choices(frases)) { Culture = info.Culture }) { Name = "ordenes", Weight = 1f, Priority = 10 });
    o.LoadGrammar(new DictationGrammar { Name = "dictado", Weight = 0.4f });
    return o;
  }
  // Las demás frases están para que lo parecido caiga en ellas y no se tome por una llamada. El listón es bajo a propósito:
  // con algo de ruido Windows acierta la frase pero le da un 0,45, y pidiendo 0,7 no contestaba casi nunca.
  public static bool Llama(RecognitionResult r, string nombre) { return r != null && r.Confidence >= 0.4 && (r.Text == "oye " + nombre || r.Text == "hola " + nombre); }
  // Solo conoce su nombre: gasta poco y nada de lo demás que se diga se convierte en texto.
  public static SpeechRecognitionEngine Portero(string nombre) {
    var info = Espanol;
    if (info == null) throw new InvalidOperationException("Windows no tiene instalado el reconocimiento de voz en español.");
    var o = new SpeechRecognitionEngine(info);
    o.LoadGrammar(new Grammar(new GrammarBuilder(new Choices("oye " + nombre, "hola " + nombre, "oye", "hola", "oye solo", "hola qué tal", nombre, "hoy hace sol", "hace sol", "el sol", "no hace sol", "al sol", "hoy", "hoy es", "hola a todos", "oye mira",
      "oye una cosa", "oye son las", "hola sonia", "solo", "los dos", "español", "control", "vale", "qué hora es", "pues sí", "pues no")) { Culture = info.Culture }));
    return o;
  }
  public static void Esperar(string nombre, Action alLlamar) {
    if (portero != null || oido != null) return;
    var o = Portero(nombre);
    try { o.SetInputToDefaultAudioDevice(); }
    catch (InvalidOperationException) { o.Dispose(); throw new InvalidOperationException("No encuentro ningún micrófono."); }
    o.SpeechRecognized += (s, e) => { if (Llama(e.Result, nombre)) System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() => { if (portero == o) alLlamar(); })); };
    // Al desenchufar o cambiar el micrófono se acaba solo: se suelta y al segundo siguiente se vuelve a poner.
    o.RecognizeCompleted += (s, e) => System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() => { if (portero == o) { portero = null; o.Dispose(); } }));
    portero = o;
    o.RecognizeAsync(RecognizeMode.Multiple);
  }
  public static void DejarDeEsperar() {
    if (portero == null) return;
    var o = portero;
    portero = null;
    o.RecognizeAsyncCancel();
    o.Dispose();
  }
  // Da el texto, null si no lo ha entendido o "" si se ha cancelado.
  public static void Escuchar(Action<string> alOir, Action alAcabar) {
    if (oido != null) { Parar(); return; }
    Callar();
    DejarDeEsperar();
    Oreja.Pedir();
    bool bueno = Oreja.Lista;
    var o = Oido(bueno);
    byte[] sonido = null; double dura = 0;
    Action<RecognitionResult> guarda = r => { if (bueno && r != null) sonido = Sonido(r, out dura); };
    o.SpeechRecognized += (s, e) => guarda(e.Result);
    o.SpeechRecognitionRejected += (s, e) => guarda(e.Result);   // Windows no lo ha entendido, pero Whisper puede que sí
    try { o.SetInputToDefaultAudioDevice(); }
    catch (InvalidOperationException) { o.Dispose(); throw new InvalidOperationException("No encuentro ningún micrófono."); }
    o.InitialSilenceTimeout = TimeSpan.FromSeconds(6);
    o.RecognizeCompleted += (s, e) => {
      if (oido == o) oido = null;
      var texto = e.Cancelled ? "" : e.Result == null || e.Result.Confidence < 0.3 ? null : e.Result.Text;
      System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(async () => {
        o.Dispose(); alAcabar();
        if (sonido != null && texto != "") try { texto = await Task.Run(() => Oreja.Escribir(sonido, dura)); } catch (Exception ex) { Registro.Anotar("Whisper: " + ex.Message); }
        alOir(texto);
      }));
    };
    oido = o;
    o.RecognizeAsync(RecognizeMode.Single);
  }
  public static byte[] Sonido(RecognitionResult r, out double dura) {
    dura = 0;
    if (r.Audio == null) return null;
    dura = r.Audio.Duration.TotalSeconds;
    using (var m = new System.IO.MemoryStream()) { r.Audio.WriteToWaveStream(m); return m.ToArray(); }
  }
  public static void Parar() { if (oido != null) oido.RecognizeAsyncCancel(); }
}
