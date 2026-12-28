// Órdenes directas («pon una alarma», «baja el volumen») y avisos de la IA siempre activa.
// Todo son reglas fijas: el modelo de IA nunca decide qué se ejecuta.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

static class Ordenes {
  // «el volumen al 30», «sube el brillo»: devuelve el nuevo valor o null si no es eso.
  public static int? Cantidad(string t, string cosa, int actual) {
    if (!Regex.IsMatch(t, cosa)) return null;
    var n = Regex.Match(t, @"(\d{1,3})\s*(%|por ciento)?\s*$");
    if (n.Success) return Math.Min(100, int.Parse(n.Groups[1].Value));
    if (Regex.IsMatch(t, @"(a tope|al m[aá]ximo)$")) return 100;
    if (Regex.IsMatch(t, @"al m[ií]nimo$")) return 0;
    if (Regex.IsMatch(t, @"^(sube|subir|mas|más)\b")) return Math.Min(100, actual + 15);
    if (Regex.IsMatch(t, @"^(baja|bajar|menos)\b")) return Math.Max(0, actual - 15);
    return null;
  }
  static string Limpio(string texto) { return (texto ?? "").Trim().Trim('¿', '?', '.', '!', '¡', ' ').ToLowerInvariant(); }

  // ¿Es de las que se cumplen aquí? Sin hacer nada: para partir frases y comprobar rutinas.
  public static bool Rapida(string texto) {
    texto = Idioma.Orden(texto);
    var t = Limpio(texto);
    return Regex.IsMatch(t, @"^(?:sube|subir|baja|bajar|pon|más|mas|menos)?(?: el| la)? ?(?:volumen|brillo)(?: (?:al?|en) \d{1,3} ?(?:%|por ciento)?| a tope| al m[aá]ximo| al m[ií]nimo)?$|^(?:silencia|mute|quita el sonido|(?:activa|pon|devuelve) el sonido)$") ||
      Regex.IsMatch(t, @"^(?:apunta|anota) .+|^(?:siguiente|anterior|pausa)(?: canci[oó]n)?$|^(?:pausa|para|reanuda|reproduce)(?: la)? (?:m[uú]sica|canci[oó]n|v[ií]deo)$") || Utiles.Entender(t, DateTime.Now) != null || Medidas.Entender(texto) != null;
  }

  static DateTime espera;   // cuándo se ha preguntado «¿para cuándo?»
  // Hace lo pedido y dice qué ha hecho; null si no es una orden conocida.
  public static string Cumplir(string texto, Ventana v, string dicho = null) {
    var t = Limpio(texto);
    if (t.Length == 0) return null;
    var nota = Regex.Match(texto.Trim(), @"^(?:apunta|anota|nota:?)\s+(.+)$", RegexOptions.IgnoreCase);
    if (nota.Success) { Utiles.Apuntar(nota.Groups[1].Value); return "Apuntado en la nota."; }
    var cuando = Utiles.Entender(t, DateTime.Now) ?? ((DateTime.Now - espera).TotalMinutes < 2 ? Utiles.EnCasilla(t, DateTime.Now) : null);
    espera = DateTime.MinValue;
    if (cuando == null && Regex.IsMatch(t, @"^(?:(?:pon|ponme|crea|inicia|activa|quiero|haz)(?: un| una| el| la)? )?(?:temporizador|alarma|cuenta atr[aá]s)$")) {
      espera = DateTime.Now;
      return "¿Para cuándo? Dime por ejemplo «10 minutos» o «a las 7:30».";
    }
    if (cuando != null) {
      Utiles.Poner(cuando.Value, (dicho ?? texto).Trim());
      return "Hecho: sonará " + (cuando.Value - DateTime.Now < TimeSpan.FromHours(1) ?
        "en " + Math.Max(1, (int)Math.Round((cuando.Value - DateTime.Now).TotalMinutes)) + " min." : "a las " + cuando.Value.ToString("HH:mm") + ".");
    }
    var medida = Medidas.Entender(texto);
    if (medida != null) return medida + ".";
    if (Regex.IsMatch(t, @"^(silencia|quita el sonido|mute)")) return Audio.Silencio(true) == null ? "No hay altavoces." : "Silenciado.";
    if (Regex.IsMatch(t, @"^(activa|pon|devuelve) el sonido")) return Audio.Silencio(false) == null ? "No hay altavoces." : "Con sonido.";
    var volumen = Audio.Nivel();
    var nuevo = Cantidad(t, @"\bvolumen\b", volumen ?? 0);
    if (nuevo != null) return volumen == null ? "No hay altavoces." : "Volumen al " + Audio.Nivel(nuevo) + " %.";
    if (Regex.IsMatch(t, @"\bbrillo\b")) {
      var brillo = Controles.Brillo();
      var b = Cantidad(t, @"\bbrillo\b", brillo ?? 0);
      if (b != null) {
        if (brillo == null) return "Esta pantalla no deja cambiar el brillo desde el equipo.";
        Controles.PonerBrillo(b.Value);
        return "Brillo al " + b + " %.";
      }
    }
    if (Regex.IsMatch(t, @"^(siguiente|pasa)( la)? canci[oó]n|^siguiente$")) { Utiles.Siguiente(); return "Siguiente."; }
    if (Regex.IsMatch(t, @"^(canci[oó]n anterior|anterior)$")) { Utiles.Anterior(); return "Anterior."; }
    if (Regex.IsMatch(t, @"^(pausa|para|reanuda|reproduce|dale al play)( la)?( m[uú]sica| canci[oó]n| v[ií]deo)?$")) { Utiles.Reproducir(); return "Hecho."; }
    var ajuste = Regex.Match(t, @"^(activa|pon|desactiva|quita) (?:los |el |la )?(datos en pantalla|avisos al jugar|aceleraci[oó]n del rat[oó]n|frenado de fondo)$");
    if (ajuste.Success) return AjusteDeJuego(ajuste.Groups[2].Value, ajuste.Groups[1].Value == "activa" || ajuste.Groups[1].Value == "pon");
    return null;
  }

  // Los ajustes del modo juego, pedidos por su nombre. Valen desde la próxima vez que se active.
  static string AjusteDeJuego(string cual, bool si) {
    var o = OpcionesJuego.Leer();
    if (cual == "datos en pantalla") o.DatosEnPantalla = si;
    else if (cual == "avisos al jugar") o.SinAvisos = !si;
    else if (cual == "frenado de fondo") o.Frenar = si;
    else o.SinAceleracion = !si;
    o.Guardar();
    return "Hecho: " + cual + (si ? " activado" : " desactivado") + " en el modo juego.";
  }
}

sealed class Consejo {
  public string Id, Texto, Boton, Orden;      // Orden: lo que hace el botón (ver Cerebro.Cumplir)
  public string Tema = "rendimiento", No = "Ahora no", OrdenNo;
  public bool Importante;
}

sealed class Lectura {
  public double RamLibre, DiscoGB, Dias;
  public Tuple<string, double> Caliente;     // qué está demasiado caliente y a cuántos grados
  public Tuple<string, long> Gloton;         // programa que ocupa demasiada memoria y cuánta
  public string Tragon;          // programa que lleva rato con mucho procesador
  public double? Bateria;        // 0-1; null sin batería o enchufado
}

static class Consejero {
  public static List<Consejo> Revisar(Lectura l) {
    var r = new List<Consejo>();
    if (l.Caliente != null) r.Add(new Consejo { Id = "calor", Importante = true, Texto = l.Caliente.Item1 + " se está calentando demasiado: " + l.Caliente.Item2.ToString("0") + " °C. Cierra lo que más gaste y comprueba que nada tape la ventilación.", Boton = "Ver qué gasta", Orden = "hacer:gasta" });
    if (l.Gloton != null) {
      var n = l.Gloton.Item1;
      r.Add(new Consejo { Id = "app " + n, Boton = "Qué puedo hacer", Orden = "hacer:aligerar|" + n, No = "No me avises más de esto", OrdenNo = "hacer:app-bien|" + n,
        Texto = n + " está ocupando " + (l.Gloton.Item2 / 1073741824.0).ToString("0.0") + " GB de memoria. " + (n.StartsWith("Discord") ? "Échale un vistazo a Discord Phoenix, su versión nueva y más ligera." : "Es más de la cuarta parte de la que tienes.") });
    }
    if (l.RamLibre < 0.10) r.Add(new Consejo { Id = "ram", Texto = "Queda poca memoria libre. Cerrar lo que no uses hará que todo vaya más suelto.", Boton = "Ver qué gasta", Orden = "hacer:gasta" });
    if (l.DiscoGB < 10) r.Add(new Consejo { Id = "disco", Tema = "disco", Importante = l.DiscoGB < 2, Texto = "Al disco le quedan " + l.DiscoGB.ToString("0") + " GB. ¿Miro qué lo está llenando?", Boton = "Mirar qué ocupa", Orden = "hacer:temporales" });
    if (l.Tragon != null) r.Add(new Consejo { Id = "cpu " + l.Tragon, Texto = l.Tragon + " lleva un rato usando mucho el procesador.", Boton = "Ver qué gasta", Orden = "hacer:gasta" });
    if (l.Bateria != null && l.Bateria < 0.2) r.Add(new Consejo { Id = "bateria", Tema = "bateria", Importante = l.Bateria < 0.08, Texto = "La batería está al " + Math.Round(l.Bateria.Value * 100) + " %. Enchufa o pon el ahorro de energía.", Boton = "Ahorrar energía", Orden = "hacer:ahorro" });
    if (l.Dias > 7) r.Add(new Consejo { Id = "reinicio", Texto = "El equipo lleva " + (int)l.Dias + " días sin reiniciarse. Un reinicio suele quitar lentitudes." });
    return r;
  }
  // Lo que la persona ha elegido que se le cuente. Lo importante va primero.
  public static List<Consejo> Elegir(IEnumerable<Consejo> todos, AjustesAsistente a) {
    return a.Avisos == "Ninguno" ? new List<Consejo>() : todos.Where(c => a.Temas.Contains(c.Tema) && (c.Importante || a.Avisos == "Todo")).OrderBy(c => c.Importante ? 0 : 1).ToList();
  }

  static readonly Dictionary<string, DateTime> callados = new Dictionary<string, DateTime>();
  public static Consejo Actual;
  public static void AhoraNo() {
    if (Actual != null) callados[Actual.Id] = DateTime.Now.AddHours(4);
    Actual = null;
  }

  // ---------- lo que cambia en el equipo sin que se note ----------
  public static void Conocer(string programa) { if (!Sol.Actual.Conocidos.Contains(programa)) Sol.Cambiar(a => a.Conocidos.Add(programa)); }
  // La primera vez se da por bueno lo que ya hay; después se avisa de cada recién llegado.
  public static List<string> Nuevos(List<string> hay, List<string> conocidos) { return conocidos.Count == 0 ? new List<string>() : hay.Except(conocidos).ToList(); }
  // Quién firma lo que se ha colado en el inicio. Comprobarlo tarda, así que se mira aparte y sale en cuanto está.
  static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> firmas = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
  static string Firma(string orden) {
    var m = Regex.Match(Environment.ExpandEnvironmentVariables(orden ?? ""), "^\\s*\"?(.*?\\.exe)(?=\"|\\s|$)", RegexOptions.IgnoreCase);
    if (!m.Success || !System.IO.File.Exists(m.Groups[1].Value)) return "";
    var ruta = m.Groups[1].Value;
    if (firmas.TryAdd(ruta, "")) System.Threading.Tasks.Task.Run(() => {
      try {
        var l = Archivo.Ficha(ruta).Split('\n');
        firmas[ruta] = l.Length < 2 ? "" : l[1][0] == '✓' ? " " + l[1].Substring(2) : l[1][0] == '‼' ? " Cuidado: su firma no coincide, alguien lo ha cambiado." : " No está firmado: no se sabe quién lo ha hecho.";
      } catch (Exception ex) { Registro.Anotar("Firma: " + ex.Message); }
    });
    return firmas[ruta];
  }
  static IEnumerable<Consejo> DeInicio() {
    var hay = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte").ToList();
    if (Sol.Actual.Conocidos.Count == 0) Sol.Cambiar(a => a.Conocidos = new[] { "Horizonte" }.Concat(hay.Select(p => p.Nombre)).ToList());
    var nuevos = Nuevos(hay.Select(p => p.Nombre).ToList(), Sol.Actual.Conocidos);
    return hay.Where(p => nuevos.Contains(p.Nombre)).Select(p => new Consejo { Id = "inicio " + p.Nombre, Tema = "inicio",
      Texto = "«" + p.Visible + "» se ha puesto para abrirse solo al encender." + Firma(p.Orden) + " ¿Lo quieres así?", Boton = "Quitarlo del inicio", Orden = "hacer:inicio-no|" + p.Nombre, No = "Está bien", OrdenNo = "hacer:inicio-bien|" + p.Nombre }).ToList();
  }
  static DateTime desde = DateTime.Now;
  public static List<string> Descargados(string carpeta, DateTime desde) {
    if (!System.IO.Directory.Exists(carpeta)) return new List<string>();
    return new System.IO.DirectoryInfo(carpeta).GetFiles().Where(f => f.CreationTime > desde && Regex.IsMatch(f.Extension, @"^\.(exe|msi|bat|cmd|ps1|vbs|js|scr|jar|hta)$", RegexOptions.IgnoreCase)).Select(f => f.FullName).ToList();
  }
  static IEnumerable<Consejo> DeDescargas() {
    var carpeta = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    return Descargados(carpeta, desde).Select(f => new Consejo { Id = "descarga " + f, Tema = "descargas", Texto = "Has descargado «" + System.IO.Path.GetFileName(f) + "», que es un programa. ¿Compruebo si es de fiar antes de abrirlo?",
      Boton = "Comprobarlo", Orden = "hacer:archivo|" + f });
  }
  static DateTime proximaSeguridad = DateTime.Now.AddMinutes(2);
  static List<Consejo> seguridad = new List<Consejo>();
  // Cada hora, y cada pocos minutos mientras haya algo mal, para que el aviso se vaya al arreglarlo.
  static void MirarSeguridad() {
    if (DateTime.Now < proximaSeguridad) return;
    proximaSeguridad = DateTime.Now.AddHours(1);
    System.Threading.Tasks.Task.Run(() => {
      try {
        seguridad = Chequeo.Hacer(true).Where(p => p.Estado == 2).Select(p => new Consejo { Id = "seguridad " + p.Texto, Tema = "seguridad", Importante = true, Texto = p.Texto, Boton = p.Boton, Orden = p.Orden }).ToList();
        if (seguridad.Count > 0) proximaSeguridad = DateTime.Now.AddMinutes(3);
      } catch (Exception ex) { Registro.Anotar("Vigilar seguridad: " + ex.Message); }
    });
  }

  static DateTime proximoEquipo = DateTime.Now.AddMinutes(10);
  static List<Consejo> equipo = new List<Consejo>();
  // Una vez al día, sin prisa y nunca jugando: recorre el disco y los componentes y saca sus propias conclusiones.
  static void MirarEquipo() {
    if (DateTime.Now < proximoEquipo || Gaming.Activo || Cerebro.Pensando) return;
    proximoEquipo = DateTime.Now.AddDays(1);
    var hilo = new System.Threading.Thread(() => {
      try { var i = Espacio.Mirar(); Crecimiento.Apuntar(i); equipo = Conclusiones(i, Diagnostico.Leer()); if (Semana.Toca(DateTime.Now)) equipo.Add(new Consejo { Id = "app la semana " + DateTime.Now.ToString("yyyyMMdd"), Tema = "rendimiento", Texto = "Ya tengo el resumen de tu semana.", Boton = "Verlo", Orden = "hacer:semana" }); }
      catch (Exception ex) { Registro.Anotar("Vigilar equipo: " + ex.Message); }
    }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest };
    hilo.Start();
  }
  public static List<Consejo> Conclusiones(InformeDisco i, Ficha f) {
    var r = new List<Consejo>();
    Action<string, string, string, string, string> c = (id, tema, texto, boton, orden) => r.Add(new Consejo { Id = "app " + id, Tema = tema, Texto = texto, Boton = boton, Orden = orden, No = "No me avises más de esto", OrdenNo = "hacer:app-bien|" + id });
    var mayor = i.Caches.OrderByDescending(x => x.Bytes).FirstOrDefault();
    if (i.Seguro > 2L << 30 || i.Seguro > 300L << 20 && i.Libre < i.Total * 0.15) c("el espacio", "disco", "He repasado el disco: puedo liberar " + Espacio.Tam(i.Seguro) + " sin que pierdas nada tuyo" + (mayor != null && mayor.Bytes > i.Seguro / 3 ? ". Lo que más, restos de " + mayor.Nombre : "") + ". ¿Lo hago?", "Liberarlo", "hacer:liberar");
    var viejos = Espacio.Olvidados(i, DateTime.Now).OrderByDescending(b => b.Bytes).ToList();
    if (viejos.Count > 0) c("los programas olvidados", "disco", "Llevas más de tres meses sin abrir " + viejos[0].Nombre + (viejos.Count > 1 ? " y " + (viejos.Count - 1) + " más" : "") + ". Quitándolo" + (viejos.Count > 1 ? "s" : "") + " ganas " + Espacio.Tam(viejos.Sum(b => b.Bytes)) + ".", viejos.Count == 1 ? "Quitarlo" : "Elegir cuáles", viejos.Count == 1 ? "hacer:desinstalar|" + viejos[0].Nombre : "hacer:olvidados");
    if (f.HzMax > f.Hz + 5 && f.Hz > 1) c("la pantalla", "rendimiento", "Tu pantalla puede ir a " + f.HzMax + " Hz y está a " + f.Hz + ". ¿La pongo al máximo? Todo se moverá más suave.", "Ponerla a " + f.HzMax + " Hz", "hacer:hercios");
    if (AjusteJuego.HayProgramas && !OpcionesJuego.Leer().Ajustado) c("el modo juego", "rendimiento", "Tienes programas para jugar sin ajustar. ¿Los configuro según tu PC? Windows te pedirá permiso.", "Ajustarlos a mi PC", "hacer:juego-ajustar");
    foreach (var x in f.Caidas.Where(x => x.Item2 >= 3).Take(1)) c(x.Item1, "rendimiento", x.Item1 + " se ha cerrado solo " + x.Item2 + " veces en dos semanas. Actualizarlo suele arreglarlo.", "Mirar mis programas", "hacer:programas-analizar");
    if (f.Apagones >= 2 && !f.Virtual) c("los apagones", "rendimiento", "El equipo se ha apagado de golpe " + f.Apagones + " veces en dos semanas. Suele ser calor o la corriente.", "Ver la temperatura", "hacer:temperatura");
    return r;
  }

  // Lo propio y lo de Windows no se puede cerrar: no sirve de nada avisar.
  static readonly Regex Intocables = new Regex(@"^(Horizonte|llama-.*|svchost|System|Memory Compression|vmmem.*|explorer|dwm|MsMpEng)$", RegexOptions.IgnoreCase);
  public static bool Propio(string programa) { return Intocables.IsMatch(programa); }
  public static Tuple<string, long> Gloton(IEnumerable<Tuple<string, double, long>> procesos, long total, long libre, List<string> callados) {
    return procesos.Where(p => !Intocables.IsMatch(p.Item1) && !callados.Contains("app " + p.Item1) &&
      (p.Item3 > total / 4 && libre < total * 0.35 || p.Item1.StartsWith("Discord") && p.Item3 > 900L << 20)).OrderByDescending(p => p.Item3).Select(p => Tuple.Create(p.Item1, p.Item3)).FirstOrDefault();
  }

  static Monitor monitor;
  static string anterior, glotonAntes;
  static bool calorAntes;
  // Cada medio minuto en modo «siempre activa». Un programa tiene que repetir dos veces para avisar.
  public static void Mirar() {
    if (Sol.Actual.Avisos == "Ninguno") { Actual = null; return; }
    if (monitor == null) monitor = new Monitor();
    var m = monitor.Leer(true);
    var tragon = m.Procesos.Where(p => p.Item2 > 40 && p.Item1 != "Horizonte" && p.Item1 != "llama-completion")
      .OrderByDescending(p => p.Item2).Select(p => p.Item1).FirstOrDefault();
    var gloton = Gloton(m.Procesos, m.RamTotal, m.RamLibre, Sol.Actual.Conocidos);
    var caliente = Calor.Leer().Where(x => x.Item2 >= x.Item3).Select(x => Tuple.Create(x.Item1, x.Item2)).FirstOrDefault();
    var energia = System.Windows.Forms.SystemInformation.PowerStatus;
    var l = new Lectura {
      RamLibre = m.RamTotal == 0 ? 1 : (double)m.RamLibre / m.RamTotal, DiscoGB = IA.DiscoGB(),
      Dias = TimeSpan.FromMilliseconds((uint)Environment.TickCount).TotalDays,
      Tragon = tragon != null && tragon == anterior ? tragon : null,
      Gloton = gloton != null && gloton.Item1 == glotonAntes ? gloton : null, Caliente = calorAntes ? caliente : null,
      Bateria = energia.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Offline ? (double?)energia.BatteryLifePercent : null };
    anterior = tragon; glotonAntes = gloton == null ? null : gloton.Item1; calorAntes = caliente != null;
    MirarSeguridad();
    MirarEquipo();
    DateTime hasta;
    Actual = Elegir(seguridad.Concat(DeDescargas()).Concat(DeInicio()).Concat(Revisar(l)).Concat(Version_.Avisos()).Concat(equipo.Where(c => !Sol.Actual.Conocidos.Contains(c.Id))), Sol.Actual).FirstOrDefault(c => !callados.TryGetValue(c.Id, out hasta) || DateTime.Now > hasta);
  }
}
