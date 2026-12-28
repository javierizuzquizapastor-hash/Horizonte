// Todo lo que el asistente sabe hacer: una lista cerrada. Cada acción se reconoce por una regla exacta o por parecido
// con sus frases de ejemplo. El modelo de IA solo conversa: nunca elige ni ejecuta nada de esta lista.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// Lo que se contesta y los botones que salen debajo: rótulo y orden (ver Cerebro.Cumplir).
sealed class Contestacion {
  public string Texto = "";
  public readonly List<string[]> Botones = new List<string[]>();
  public Contestacion Con(string rotulo, string orden) { Botones.Add(new[] { rotulo, orden }); return this; }
  public static implicit operator Contestacion(string s) { return new Contestacion { Texto = s }; }
}

sealed class Accion {
  public string Id, Grupo, Nombre;
  public int Riesgo;        // 0 mira o abre · 1 cambia algo que se puede volver a poner · 2 pregunta siempre
  public bool Lenta;        // fuera del hilo de la interfaz
  public string Regla;      // con (?<x>…) si lleva un dato
  public string[] Frases = new string[0];
  public Func<string, Ventana, Contestacion> Hacer;
  public Func<string, string> Pregunta;   // el texto de la confirmación, si «¿Nombre?» no basta
}

sealed class Entendido {
  public Accion Accion;
  public string Dato = "";
  public double Parecido;   // 1 = regla exacta
}

static class Acciones {
  static Accion A(string id, string grupo, string nombre, int riesgo, string regla, string frases, Func<string, Ventana, Contestacion> hacer, bool lenta = false, Func<string, string> pregunta = null) {
    return new Accion { Id = id, Grupo = grupo, Nombre = nombre, Riesgo = riesgo, Regla = regla, Hacer = hacer, Lenta = lenta, Pregunta = pregunta,
      Frases = frases.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries) };
  }
  static Contestacion Texto(string t) { return t; }
  const string Poner = "(?:activa|pon|ponme|enciende|muestra|ensena|usa|quiero|deja)", Quitar_ = "(?:desactiva|quita|quitame|apaga|esconde|oculta)";

  // Una opción de la sección Personalización, que ya sabe aplicarse y deshacerse.
  static Func<string, Ventana, Contestacion> Personal(string id, int valor, string dicho) {
    return (x, v) => {
      Personalizacion.Elegir(Personalizacion.Opciones.First(o => o.Id == id), valor);
      if (id == "modo" && v != null) { v.Pref.Tema = "Sistema"; v.Pref.Guardar(); Estilo.Aplicar(v.Pref); }
      return dicho;
    };
  }
  // Una pieza de Horizonte que se ve o no se ve.
  static Func<string, Ventana, Contestacion> Pieza(Action<Preferencias> cambio, string dicho) {
    return (x, v) => { cambio(v.Pref); v.Pref.Guardar(); v.Escritorio(); return dicho; };
  }
  static Func<string, Ventana, Contestacion> Ir(string orden, string dicho) {
    return (x, v) => { Cerebro.Llevar(orden, v); return dicho; };
  }

  public static readonly Accion[] Todas = {
    // ---------- el equipo ----------
    // Los del modo juego van antes: «cierra Discord al jugar» no es cerrar Discord ahora.
    A("juego-ajustar", "Jugar", "Ajustar el modo juego a mi PC", 1, @"^(?:ajusta|configura|adapta|prepara|optimiza)(?:me)?(?: el| los)? (?:modo juego|modo gaming|msi afterburner|afterburner|rivatuner|rtss|programas de juego|juegos).*", "configura el afterburner para mi pc|ajusta los juegos a mi ordenador",
      (x, v) => AjusteJuego.Configurar(), true),
    A("juego-estado", "Jugar", "Ver cómo está el modo juego", 0, @"^(?:como|que) (?:esta|tiene|tengo|hay)(?: puesto| configurado)?(?: en)? ?(?:el )?(?:modo juego|modo gaming|afterburner|rivatuner)(?: configurado| puesto)?$|^(?:ver|ensename|dime)(?: los)? ajustes (?:del modo juego|de juegos?)$", "cómo está configurado el modo juego",
      (x, v) => AjusteJuego.Estado(), true),
    A("juego-instalar", "Jugar", "Instalar los programas de juego", 1, @"^instala(?:me)?(?: el| los)? (?:msi afterburner|afterburner|rivatuner|programas (?:de|para) (?:juegos?|jugar))$", "",
      (x, v) => { if (Herramientas.Faltan().Count == 0) return Texto("Ya están instalados.").Con("Ajustarlos a mi PC", "hacer:juego-ajustar"); Herramientas.InstalarFaltan(); return "Se ha abierto una ventana que los instala y los deja ajustados a tu PC. Aceptas las condiciones de cada uno."; }),
    A("juego-sin-limite", "Jugar", "Quitar el límite de fotogramas", 1, "^" + Quitar_ + @"(?: el)? limite(?: de)?(?: los)? (?:fps|fotogramas)$", "", (x, v) => AjusteJuego.ConRtss(() => Rtss.Limite(0), "Sin límite de fotogramas."), true),
    A("juego-fps", "Jugar", "Limitar los fotogramas", 1, @"^(?:limita|pon|fija|deja)(?: los| el)?(?: limite)?(?: de)?(?: los)? ?(?:juegos|fps|fotogramas)(?: a| en| al)? (?<x>\d{2,3})(?: fps| fotogramas)?$|^limita(?:me)? a (?<x>\d{2,3}) (?:fps|fotogramas)$", "",
      (x, v) => { int n = int.Parse(x); if (n < 20 || n > 500) return "Dime un número entre 20 y 500."; return AjusteJuego.ConRtss(() => Rtss.Limite(n), "Límite de " + n + " fotogramas puesto."); }, true),
    A("juego-contador", "Jugar", "Ver los fotogramas al jugar", 1, "^" + Poner + @"(?: el)? (?:contador(?: de)?(?: los)? (?:fps|fotogramas)|contador de fps|los fps|fps)(?: al jugar| en los juegos)?$", "quiero ver los fps mientras juego", (x, v) => AjusteJuego.ConRtss(() => Rtss.Contador(true), "Contador de fotogramas puesto."), true),
    A("juego-no-contador", "Jugar", "Quitar el contador de fotogramas", 1, "^" + Quitar_ + @"(?: el| los)? (?:contador(?: de)?(?: los)? (?:fps|fotogramas)|fps)(?: al jugar| en los juegos)?$", "", (x, v) => AjusteJuego.ConRtss(() => Rtss.Contador(false), "Contador de fotogramas quitado."), true),
    A("juego-perfil", "Jugar", "Elegir el perfil de Afterburner al jugar", 1, @"^(?:pon|usa|activa)(?: el)? perfil (?<x>[1-5])(?: de(?: msi)? afterburner)?(?: al jugar| para jugar| en los juegos)?$", "", (x, v) => AjusteJuego.Cambiar(o => o.PerfilAlJugar = int.Parse(x), "Al jugar usaré el perfil " + x + " de MSI Afterburner. El perfil lo creas dentro de Afterburner.")),
    A("juego-perfil-fin", "Jugar", "Elegir el perfil de Afterburner al terminar", 1, @"^(?:pon|usa|vuelve al|activa)(?: el)? ?(?:perfil )?(?<x>[1-5])(?: de(?: msi)? afterburner)? (?:al (?:terminar|acabar)|cuando (?:termine|acabe))(?: de jugar)?$", "", (x, v) => AjusteJuego.Cambiar(o => o.PerfilAlSalir = int.Parse(x), "Al terminar de jugar volveré al perfil " + x + " de MSI Afterburner.")),
    A("juego-no-cierra", "Jugar", "No cerrar un programa al jugar", 1, @"^(?:no cierres|deja abierto|deja) (?:el |la )?(?<x>.+?) (?:al jugar|cuando juegue|mientras juego)$", "", (x, v) => AjusteJuego.Cerrar(x, false)),
    A("juego-cierra", "Jugar", "Cerrar un programa al jugar", 1, @"^(?:cierra|quita) (?:el |la )?(?<x>.+?) (?:al jugar|cuando juegue|mientras juego)$", "", (x, v) => AjusteJuego.Cerrar(x, true)),
    A("revisar", "Tu equipo", "Revisar el equipo", 0, @"^(?:revisa|revisame|chequea|comprueba|repasa|analiza)(?: todo)?(?: el| mi)?(?: equipo| pc| ordenador| portatil)?$|^(?:haz|hazme) (?:una |un )?(?:revision|chequeo|repaso).*",
      "revisa mi equipo|dale un repaso a todo|está todo bien en el pc|qué le pasa a mi ordenador|busca problemas|cómo está mi equipo|algo falla en el ordenador|hazme un chequeo completo|qué puedo mejorar del equipo|diagnostica el pc",
      (x, v) => Chequeo.Contar(Chequeo.Hacer(false)), true),
    A("a-fondo", "Tu equipo", "Analizar el rendimiento a fondo", 0, @"^(?:haz|hazme|haceme|quiero|empieza)?(?: ?un)? ?analisis (?:a fondo|profundo|completo de(?:l)? (?:equipo|pc|ordenador|rendimiento)|de(?:l)? rendimiento)(?: .*)?$|^(?:analiza|mide|revisa)(?:lo)?(?: el| mi)?(?: equipo| pc| ordenador| rendimiento)? (?:a fondo|en profundidad)(?: .*)?$|^(?:busca|hay|tengo|cual es|dime|donde esta|que)(?: algun| un| el| mi| los)?(?: es)?(?: el| mi)? cuellos? de botella.*$|^que (?:me )?(?:quita|roba|frena|limita)(?: el| mi| al)? (?:rendimiento|equipo|pc|ordenador).*$", "análisis profundo del rendimiento|busca cuellos de botella",
      (x, v) => Profundo.Hacer(30), true),
    A("a-fondo-largo", "Tu equipo", "Analizar 5 minutos mientras uso el equipo", 0, @"^(?:analiza|mide)(?: el rendimiento| el equipo| el pc)? (?:mientras|cuando) (?:juego|trabajo|lo uso|uso el .*)$", "", (x, v) => Profundo.Largo(r => Cerebro.Contestar(r))),
    A("opinion", "Tu equipo", "Decir qué mejoraría yo", 0, @"^(?:tu )?que (?:me )?(?:mejorarias|cambiarias|harias|recomiendas|aconsejas|puedo mejorar|deberia mejorar|le falta|le hace falta)(?: tu)?(?: (?:de|en|a|con|para) .*?(?:equipo|pc|ordenador|portatil|rendimiento).*)?$|^como (?:puedo )?mejor(?:o|ar) (?:el |mi )?(?:equipo|pc|ordenador|rendimiento).*", "qué mejorarías de mi ordenador|cómo hago que mi pc rinda más|merece la pena ampliar algo del pc|qué le falta a mi ordenador",
      (x, v) => Diagnostico.Opinion(), true),
    A("aguanta", "Jugar", "Decir si mi equipo vale para jugar", 0, @"^(?:puedo|podre|podria|puede|aguanta|sirve)(?: (?:mi|este|el) (?:pc|equipo|ordenador|portatil))?(?: para)? (?:jugar|mover|correr)(?: a| al| con)?(?: el| la)?(?: (?<x>.+?))??(?: (?:en|con) (?:mi|este) (?:pc|equipo|ordenador|portatil))?$", "mi pc sirve para jugar|qué juegos puede mover mi ordenador",
      (x, v) => { var r = Texto(Diagnostico.Potencia(Diagnostico.Leer())); if (x.Length > 0) { r.Texto += "\nNo me sé los requisitos de cada juego: compáralos con esto."; r.Con("Buscar los de ese juego", "hacer:web|requisitos " + x + " pc"); } return r.Con("Ajustar el modo juego a mi PC", "hacer:juego-ajustar"); }, true),
    A("wifi-mejorar", "Tu equipo", "Mejorar el Wi-Fi", 1, @"^(?:optimiza|optimizame|mejora|mejorame|acelera|arregla|arreglame)(?: el| la| mi)? (?:wifi|wi-fi|internet|red|conexion)(?: .*)?$|^(?:por que )?(?:(?:me |el |la |mi )*)?(?:va|esta)(?: tan| muy)? (?:lento|lenta|mal|fatal) (?:el |la |mi )?(?:wifi|wi-fi|internet|red|conexion)$|^(?:el |la |mi )?(?:wifi|wi-fi|internet|red|conexion)(?: me)? (?:va|esta)(?: tan| muy)? (?:lento|lenta|mal|fatal|a tirones)$", "el wifi va lento|optimiza la conexión|internet va a tirones|mejora la señal del wifi", (x, v) => {
        var r = Inalambrica.Mejorar();
        return r.Item2 == null ? Texto(r.Item1) : Texto(r.Item1).Con("Cambiar de red", "hacer:wifi-cambiar|" + r.Item2); }, true),
    A("gasta", "Tu equipo", "Ver qué gasta más", 0, @"^(?:que|cual|quien)(?: programa| proceso| aplicacion)?.*(?:gasta|consume|come|comiendo|usa|usando|ocupa|chupa)\b.*(?:memoria|ram|cpu|procesador|recursos|equipo|pc|ordenador)|^(?:por que|porque) (?:me )?(?:va|esta)(?: tan| muy)? (?:lento|lenta|mal).*",
      "qué consume memoria|quién se está comiendo la ram|qué programa gasta más|por qué se calienta el ordenador|por qué suena tanto el ventilador|qué está usando el procesador|va lento qué pasa|está al cien por cien|el ventilador no para",
      (x, v) => Diagnostico.Rendimiento(), true),
    A("no-cierra-solo", "Tu equipo", "Que no cierre un programa por su cuenta", 1, @"^(?:no cierres|deja de cerrar) (?:el |la )?(?<x>.+?) (?:por tu cuenta|tu sol[oa]|sol[oa]|cuando falte memoria|si falta memoria|nunca)$", "", (x, v) => Optimizador.Cerrable(x, false)),
    A("cierra-solo", "Tu equipo", "Cerrar un programa cuando falte memoria", 1, @"^(?:puedes cerrar|cierra|cierrame) (?:el |la )?(?<x>.+?) (?:por tu cuenta|tu sol[oa]|cuando (?:falte|quede poca) memoria|si (?:falta|queda poca) memoria|cuando no l[oa] use|si no l[oa] uso)$", "", (x, v) => Optimizador.Cerrable(x, true)),
    A("optimizar", "Tu equipo", "Optimizar el equipo", 1, @"^(?:optimiza|optimizar|optimizame)(?:lo|me)?(?: todo)?(?: el| mi| la)?(?: equipo| pc| ordenador| windows| rendimiento| ram| memoria)*$|^(?:libera|liberar|liberame|limpia|vacia|recoge)(?: la| mas| un poco de)? (?:ram|memoria)(?: ram)?$|^cierra (?:lo que|los (?:programas|procesos) que) (?:no (?:uso|use|haga falta|necesito)|sobran?)(?: .*)?$|^cierra (?:los )?procesos(?: .*)?$",
      "optimiza la memoria|cierra los procesos que sobran|me falta memoria ram", (x, v) => Optimizador.Ahora(), true),
    A("que-ha-hecho", "Tu equipo", "Ver qué ha optimizado sola", 0, @"^que has (?:hecho|optimizado|cerrado)(?: hoy| ayer| tu| por tu cuenta| sol[oa]| ultimamente)*$", "", (x, v) => Optimizador.Contar(), true),
    A("ligeros", "Tu equipo", "Programas más ligeros", 0, @"^(?:dime |recomiendame |hay |conoces |busca(?:me)? |quiero |dame )?(?:(?:algun|un|una|el|la|algo|alguna|que|otr[oa]) ?)?(?:programa |aplicacion |app |cosa |version )?(?:mas )?(?:liger[oa]|alternativa(?: mas)?(?: ligera)?)(?: que| al?| de| para)(?: el| la)? (?<x>.+)$|^(?:que |dime |recomiendame |hay |conoces )?(?:programas|aplicaciones|apps|alternativas)(?: hay)?(?: mas)? (?:ligeras|ligeros|que (?:gasten|consuman|ocupen) menos(?: ram| memoria)?)$|^(?:que uso|que pongo|que hay) en (?:vez|lugar) de (?<x>.+)$",
      "qué programas más ligeros me recomiendas|cambia mis programas por otros que gasten menos", (x, v) => Alternativas.Contar(x), true),
    A("ligero-instalar", "Tu equipo", "Instalar un programa ligero", 1, null, "", (x, v) => { Recomendados.Instalar(x); return "Se ha abierto una ventana que lo descarga de su sitio oficial. Cuando te guste, dime «desinstala» y el nombre del antiguo."; }),
    A("acelerar", "Tu equipo", "Acelerar el equipo", 2, @"^(?:acelera|optimiza|mejora|agiliza)(?:lo|me)?(?: el| mi)?(?: equipo| pc| ordenador| windows| rendimiento)*$|^haz que (?:vaya|funcione|corra) mas rapido$",
      "acelera el ordenador|haz que vaya más rápido|esto va a pedales|el pc va fatal|va lentísimo arréglalo|optimiza windows|quita lo que sobra de windows|quita los anuncios de windows|limpia el ordenador|el equipo se arrastra|va como una tortuga|quiero que vaya más rápido",
      (x, v) => Acelerar.Ahora() + " Se puede deshacer en Recuperación, salvo los temporales borrados.", true,
      x => "Puedo quitar anuncios y sugerencias de Windows, borrar temporales de más de un día y hacer que tus programas arranquen antes. ¿Lo hago?"),
    // Pedirlo con estas palabras o pulsar el botón que dice cuánto se borra ya es el permiso: no se pregunta otra vez.
    A("liberar", "Tu equipo", "Liberar espacio", 1, @"^(?:libera|liberar|liberame|despeja)(?:lo|los|me)?(?: ya| todo)*$|^(?:libera|liberar|liberame|despeja)(?: un poco de| algo de| mas| el| los| ese| esos| todo el)?(?: espacio| sitio| hueco| disco|(?: [\d.,]+)? ?(?:gb|gigas|mb|megas))(?: .*)?$|^(?:borra|elimina|limpia|quita)(?: los| el)?(?: archivos)? temporales$", "",
      (x, v) => { if (v != null && Espacio.Ultimo == null) Espacio.Mirar(); return Liberar(); }, true),
    A("temporales", "Tu equipo", "Mirar qué ocupa el disco", 0, @"^(?:mira |ver |ensename |dime )?(?:que|quien|cual)(?: es lo que)?(?: mas)? (?:me )?(?:ocupa|llena|esta llenando|esta ocupando)(?: mas)?(?: el| mi| en el)? (?:disco|espacio|sitio).*$|^analiza(?:me)?(?: el| mi)? (?:disco|disco duro|almacenamiento|espacio)$|^(?:limpia|borra|elimina|vacia)(?: los| el)?(?: archivos)?(?: temporales| disco| disco duro| basura)$|^(?:libera|haz)(?: un poco de| algo de| mas)? (?:espacio|sitio|hueco|disco)(?: en.*)?$",
      "borra los archivos temporales|libera espacio|me quedo sin sitio|no me queda espacio en el disco|el disco está lleno|no me cabe nada más|limpia la basura|necesito hueco para guardar fotos|no puedo guardar más archivos",
      (x, v) => Espacio.Contar(Espacio.Mirar()), true),
    A("tirar", "Tu equipo", "Tirar un archivo a la papelera", 2, null, "", (x, v) => Espacio.APapelera(x), true, x => "¿Mando «" + Path.GetFileName(x) + "» a la papelera? Se puede recuperar hasta que la vacíes."),
    A("temperatura", "Tu equipo", "Ver la temperatura", 0, @"^(?:que|cual|como|a que|mira|dime).*temperatura(?! (?:hace|hara|hay en (?!(?:mi|el|este)\b))).*$|^(?:se )?(?:esta|estas)(?: muy| demasiado)? (?:caliente|calentando|sobrecalentando).*", "", (x, v) => Temperatura(), true),
    A("afterburner", "Tu equipo", "Abrir MSI Afterburner", 0, null, "", (x, v) => { var h = Herramientas.De("afterburner"); var exe = h.Encontrada(); if (exe == null) h.Instalar(); else Herramientas.Abrir(exe, ""); return exe == null ? "Sigue los pasos de la ventana negra. Al terminar, abre MSI Afterburner y vuelve a pedirme la temperatura." : "Abriéndolo. En unos segundos verás la temperatura del procesador en Estado y en la islita. Si no sale, actívala en Afterburner: Configuración → Monitorización → CPU temperature."; }),
    A("aligerar", "Tu equipo", "Hacer que un programa gaste menos", 0, @"^(?!cuanta|cuanto|que |quien)(?<x>[\w.+-]{2,30}) (?:me )?(?:consume|gasta|ocupa|usa|come)(?: mucha| demasiada| mucho)(?: memoria| ram)?$", "", (x, v) => Aligerar(x)),
    A("app-bien", "Tu equipo", "No avisar más de un programa", 1, null, "", (x, v) => { Consejero.Conocer("app " + x); return "Vale, no te vuelvo a avisar por " + x + "."; }),
    A("borrar-temporales", "Tu equipo", "Borrar los temporales", 2, null, "", (x, v) => Temporales.Borrar(Temporales.Carpeta), true, x => "Se borrarán los archivos temporales de más de un día. No se puede deshacer. ¿Los borro?"),
    A("papelera", "Tu equipo", "Vaciar la papelera", 2, @"^(?:vacia|limpia|borra)(?:r)? (?:la )?papelera$", "", (x, v) => { SHEmptyRecycleBin(IntPtr.Zero, null, 7); return "Papelera vacía."; }, false, x => "Lo que hay en la papelera se borra del todo y no se puede recuperar. ¿La vacío?"),
    A("disco", "Tu equipo", "Ver el espacio libre", 0, @"^cuant[oa] (?:espacio|sitio|disco|almacenamiento).*", "cuánto espacio me queda|cuánto disco libre tengo",
      (x, v) => Texto(String.Join("\n", DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d =>
        "Disco " + d.Name.TrimEnd('\\') + " " + (d.AvailableFreeSpace >> 30) + " GB libres de " + (d.TotalSize >> 30) + ".")))
        .Con("Liberar espacio", "hacer:temporales")),
    A("inicio", "Tu equipo", "Ver qué arranca solo", 0, @"^(?:que|cuales|ver|ensename|dime)(?: programas| aplicaciones)?.*(?:arranca|abre|inicia|enciende)n?.*(?:solo|solos|solas|encender|inicio|arrancar|windows|principio)",
      "qué se abre al encender|tarda la vida en encenderse|tarda mucho en arrancar|programas de inicio|se abren cosas solas al encender el pc|quita programas del arranque|el arranque es muy lento",
      (x, v) => Inicio(), true),
    A("inicio-no", "Tu equipo", "Quitar un programa del inicio", 1, @"^(?:quita|desactiva|saca|elimina) (?:a |el |la )?(?!(?:los |mis )?(?:programas|aplicaciones|cosas))(?<x>.+?) (?:del|de el|al) (?:inicio|arranque|encender|arrancar)$|^(?:no quiero que|que no) (?:arranque|se abra|se inicie)(?: sol[oa])? (?<x>.+?)(?: (?:al|en el) (?:inicio|encender|arrancar|arranque))?$", "",
      (x, v) => CambiarInicio(x, false), true, x => "¿Hago que " + x + " no se abra solo al encender?"),
    A("inicio-si", "Tu equipo", "Volver a poner un programa en el inicio", 1, @"^(?:pon|activa|anade|mete) (?:a |el |la )?(?<x>.+?) (?:en el|al) (?:inicio|arranque|encender|arrancar)$", "",
      (x, v) => CambiarInicio(x, true), true, x => "¿Hago que " + x + " se abra solo al encender?"),
    A("cerrar-todo", "Tu equipo", "Cerrar todos los programas", 2, @"^cierra(?:lo)? todo(?:s)?(?: los programas| las ventanas| lo abierto)?$", "",
      (x, v) => { var l = Freno.ConVentana(); Freno.Cerrar(l); return l.Count == 0 ? "No hay nada abierto." : "Les he pedido que se cierren a: " + String.Join(", ", l) + "."; }, false, x => "¿Cierro todos los programas abiertos? Los que tengan algo sin guardar te preguntarán."),
    A("cerrar", "Tu equipo", "Cerrar un programa", 1, @"^(?:cierra|cerrar|cierrame) (?:el |la |los |las )?(?:programa |aplicacion )?(?!sesion)(?<x>.+)$", "",
      (x, v) => {
        var p = x == "navegador" ? Freno.ConVentana().FirstOrDefault(n => new[] { "msedge", "chrome", "firefox", "brave", "opera", "vivaldi" }.Contains(n.ToLowerInvariant())) : ConVentana(x);
        if (p == null) return Texto("No veo abierto nada que se llame «" + x + "».").Con("Ver qué hay abierto", "pagina:1");
        Freno.Cerrar(new[] { p });
        return "Le he pedido a " + p + " que se cierre. Si tienes algo sin guardar, te preguntará.";
      }, false, x => "¿Cierro " + x + "?"),
    A("proceso", "Seguridad", "Decir qué es un programa", 0, @"^(?:que es|es seguro|es de fiar|es peligroso|conoces|que hace)(?: el| la| eso de)?(?: programa| proceso| aplicacion)? (?!horizonte|un |una |este |esta |mi |lo )(?<x>[\w.+-]{2,30}(?: [\w.+-]{2,20}){0,2})$", "",
      (x, v) => QueEs(x), true),
    A("desinstalar", "Tu equipo", "Quitar un programa", 2, @"^(?:desinstala|desinstalar|elimina|borra|quita)(?: el| la)? (?:programa|aplicacion|app|juego) (?:de |del )?(?<x>.+)$|^desinstala(?:me|r)? (?:el |la )?(?!horizonte)(?<x>.+)$", "",
      (x, v) => {
        var p = Instalados.Listar().OrderBy(i => i.Nombre == x ? 0 : 1).FirstOrDefault(i => i.Nombre == x || Lanzador.Coincide(i.Nombre, x));
        if (p == null) return Texto("No encuentro «" + x + "» entre lo instalado.").Con("Ver mis programas", "pagina:10");
        Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c \"" + p.Quitar + "\"") { UseShellExecute = false, CreateNoWindow = true }).Dispose();
        return "He abierto el desinstalador de " + p.Nombre + ". Sigue sus pasos.";
      }, false, x => "Se abrirá el desinstalador de «" + x + "». No se puede deshacer. ¿Sigo?"),
    A("olvidados", "Tu equipo", "Ver programas que no uso", 0, @"^(?:que|cuales|dime|ver|busca|mira|hay)(?: que| los| mis)* (?:programas|aplicaciones|apps|juegos) .*(?:no (?:uso|abro|utilizo)|sin (?:abrir|usar)|puedo (?:quitar|desinstalar|borrar)|olvidad[oa]s).*$|^(?:que|cual) (?:puedo|deberia) (?:desinstalar|quitar)$", "programas que llevo mucho sin abrir|qué aplicaciones no uso",
      (x, v) => Espacio.Sugerir(Espacio.Ultimo ?? Espacio.Mirar()), true),
    A("programas", "Tu equipo", "Ver los programas instalados", 0, @"^(?!.*(?:sobran|no uso|puedo quitar|fallan))(?:que|ver|ensename)(?: mis| los)? programas(?: tengo| instalados)?.*", "quiero desinstalar un programa|ya no uso un programa y quiero quitarlo|qué tengo instalado",
      Ir("pagina:10", "Aquí tienes tus programas. Elige uno y pulsa «Desinstalar programa».")),
    A("ahorro", "Tu equipo", "Ahorrar energía", 1, "^" + Poner + @"(?: el)?(?: modo)?(?: de)? ahorro.*|^ahorra (?:bateria|energia)$", "gasta menos batería|se me acaba enseguida la batería|que dure más la batería|consume menos|modo ahorro",
      (x, v) => { v.Perfil(2); return "Ahorro de energía puesto."; }),
    A("normal", "Tu equipo", "Energía normal", 1, "^(?:" + Poner + @" )?(?:la )?(?:energia|potencia)(?: en)? normal$|^modo (?:normal|equilibrado)$", "pon la energía normal|modo equilibrado",
      (x, v) => { v.Perfil(0); return "Energía en normal."; }),
    A("potencia", "Tu equipo", "Máxima potencia", 1, "^" + Poner + @"(?: la| el| al)?(?: modo)?(?: de)? (?:maxim[ao] (?:potencia|rendimiento)|alto rendimiento).*|^a tope$", "máxima potencia|dale caña al equipo|rendimiento máximo|todo a tope",
      (x, v) => { v.Perfil(1); return "Máxima potencia puesta. Gasta más energía."; }),
    A("equipo", "Tu equipo", "Decir qué equipo es", 0, @"^(?:analiza|revisa|mira|dime|ver)(?:me)?(?: mis| los| el)? (?:componentes|hardware|piezas)(?: del? (?:pc|equipo|ordenador))?$|^que (?:componente|pieza) (?:cambio|cambiaria|mejoro|mejorarias|me conviene).*|^(?:que|cual)(?: es)?(?: mi| el)? (?:pc|ordenador|equipo|procesador|grafica|windows|version de windows|ram)(?: tengo| es| uso)?.*|^(?:cuanta|que) (?:ram|memoria)(?: tengo)?$", "qué ordenador tengo|dime las características del equipo|qué tarjeta gráfica tengo|especificaciones del pc|qué versión de windows uso|qué componente me conviene cambiar|analiza el hardware",
      (x, v) => Diagnostico.Componentes(), true),
    A("programas-analizar", "Tu equipo", "Analizar mis programas", 0, @"^(?:analiza|revisa|mira|repasa)(?:me)?(?: todos| todas)?(?: mis| los| las)? (?:programas|aplicaciones|apps).*|^(?:que|cuales) (?:programas|aplicaciones|apps) (?:me )?(?:sobran|no uso|puedo quitar|fallan).*", "qué programas me sobran|analiza todas mis aplicaciones|qué aplicaciones no uso|qué programa falla más",
      (x, v) => Diagnostico.Programas(), true),
    A("hercios", "Tu equipo", "Poner la pantalla a su máxima velocidad", 1, "^" + Poner + @"(?: la)? pantalla (?:a|al) (?:maxim[oa]s?(?: de)?(?: hercios| hz| velocidad)?|\d{2,3} ?(?:hz|hercios))$|^" + Poner + @"(?: los)? (?:maximos )?(?:hercios|hz)(?: de la pantalla)?(?: al maximo)?$", "",
      (x, v) => {
        int max = Pantalla.HerciosMax();
        if (max <= Pantalla.Hercios()) return "Tu pantalla ya va a su máximo con este tamaño" + (max > 1 ? ": " + max + " Hz." : ".");
        var ok = Ventana.PonerPantalla("Hercios de la pantalla", Pantalla.Actual() + "@" + max);
        Diagnostico.Olvidar();
        return ok == true ? "Pantalla a " + max + " Hz." : "La he dejado como estaba.";
      }),
    A("bateria", "Tu equipo", "Ver la batería", 0, @"^(?:cuanta|como va la|que) bateria.*", "cuánta batería queda",
      (x, v) => {
        var p = System.Windows.Forms.SystemInformation.PowerStatus;
        if (p.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) return "Este equipo no tiene batería: va siempre enchufado.";
        return Texto("Batería al " + Math.Round(p.BatteryLifePercent * 100) + " %" + (p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? ", enchufado." : ".")).Con("Ahorrar energía", "hacer:ahorro");
      }),
    A("pantalla-minutos", "Tu equipo", "Cambiar cuándo se apaga la pantalla", 1, @"^(?:apaga|que se apague) la pantalla (?:a los|tras|despues de|en) (?<x>\d{1,3}) min(?:utos?)?$", "",
      (x, v) => { Nucleo.Aplicar("configuracion", "Apagar la pantalla", Espera.Cambios(Espera.Pantalla, int.Parse(x) * 60)); return "La pantalla se apagará tras " + x + " min sin usar el equipo."; }),
    A("pantalla-fuera", "Tu equipo", "Apagar solo la pantalla", 0, @"^apaga(?: solo)? (?:la pantalla|el monitor)$", "", (x, v) => { ApagarPantalla(); return "Pantalla apagada. Mueve el ratón para encenderla."; }),
    A("encendido", "Tu equipo", "Decir cuánto lleva encendido", 0, @"^(?:cuanto(?: tiempo)?|desde cuando) (?:lleva|esta)(?: encendido)?(?: el| mi)?(?: equipo| pc| ordenador)?(?: encendido)?$", "", (x, v) => {
        var t = TimeSpan.FromMilliseconds((uint)Environment.TickCount);
        return Texto("Lleva encendido " + (t.TotalDays >= 1 ? (int)t.TotalDays + " días y " : "") + t.Hours + " h " + t.Minutes + " min." + (t.TotalDays > 7 ? " Un reinicio le vendría bien." : "")).Con("Reiniciar", "hacer:reiniciar"); }),
    A("bloquear", "Tu equipo", "Bloquear la pantalla", 0, @"^bloquea(?:r|lo)?(?: el| la)?(?: pantalla| equipo| pc| ordenador)?$", "bloquea la pantalla que me levanto", (x, v) => { Lanzador.Energia(0); return "Bloqueado."; }),
    A("suspender", "Tu equipo", "Suspender el equipo", 2, @"^(?:suspende|duerme|hiberna)(?:r|te|lo)?(?: el| la)?(?: equipo| pc| ordenador)?$|^pon(?:lo|te)?(?: el (?:equipo|pc|ordenador))? a dormir$", "", (x, v) => { Lanzador.Energia(1); return "Suspendido."; }),
    A("sesion", "Tu equipo", "Cerrar la sesión", 2, @"^cierra(?:r)?(?: la)? sesion$", "", (x, v) => { Lanzador.Energia(2); return "Cerrando la sesión."; }, false, x => "Se cerrarán todos tus programas. ¿Cierro la sesión?"),
    A("reiniciar", "Tu equipo", "Reiniciar el equipo", 2, @"^reinicia(?:r|lo|te)?(?: el| mi)?(?: equipo| pc| ordenador| windows)?$", "", (x, v) => { Lanzador.Energia(3); return "Reiniciando."; }, false, x => "Se cerrarán todos tus programas. ¿Reinicio el equipo?"),
    A("apagar", "Tu equipo", "Apagar el equipo", 2, @"^apaga(?:r|lo|te)?(?: el| mi)?(?: equipo| pc| ordenador| todo)$|^apaga(?:te|lo)$|^me voy a (?:dormir|la cama),? apaga.*", "", (x, v) => { Lanzador.Energia(4); return "Apagando."; }, false, x => "Se cerrarán todos tus programas. ¿Apago el equipo?"),
    A("apagar-luego", "Tu equipo", "Apagar dentro de un rato", 2, @"^apaga(?:r|te)?(?: el| mi)?(?: equipo| pc| ordenador)? (?:en|dentro de) (?<x>\d{1,3} (?:min\w*|horas?))$", "",
      (x, v) => {
        int s = Segundos(x);
        Process.Start(new ProcessStartInfo(Entorno.Sistema("shutdown.exe"), "/s /t " + s) { UseShellExecute = false, CreateNoWindow = true }).Dispose();
        return Texto("El equipo se apagará a las " + DateTime.Now.AddSeconds(s).ToString("HH:mm") + ".").Con("Cancelar el apagado", "hacer:no-apagar");
      }, false, x => "El equipo se apagará dentro de " + x + " y se cerrarán tus programas. ¿Lo programo?"),
    A("no-apagar", "Tu equipo", "Cancelar el apagado", 0, @"^(?:cancela|para|anula) (?:el )?apagado$|^no (?:te )?apagues.*", "", (x, v) => {
        try { Proc.Salida("shutdown.exe", "/a"); return "Apagado cancelado."; } catch (InvalidOperationException) { return "No había ningún apagado programado."; } }),
    A("deshacer", "Tu equipo", "Deshacer el último cambio", 0, @"^(?:deshaz|deshacer|revierte)(?:lo)?(?: lo ultimo| el ultimo cambio| eso)?$|^(?:vuelve atras|dejalo como estaba)$", "me arrepiento vuelve atrás|deshaz lo último que has hecho|devuélvelo como estaba|quita el último cambio",
      (x, v) => {
        var u = Ultimos();
        if (u.Count == 0) return "No hay ningún cambio pendiente de deshacer.";
        return Texto("Lo último que cambié fue «" + u[0].Texto + "» (" + u[0].Fecha.Substring(0, 16) + ").").Con("Deshacerlo", "deshacer:" + String.Join(",", u.Select(e => e.Id))).Con("Ver todos los cambios", "pagina:8");
      }),
    A("punto", "Tu equipo", "Crear un punto de restauración", 2, @"^(?:crea|haz)(?:me)?(?: un)? punto de restauracion.*", "guarda cómo está windows por si acaso",
      (x, v) => { if (Entorno.EsAdmin()) Instalador.PuntoRestauracion(); else Nucleo.Elevar("--elevado punto"); return "Punto de restauración creado."; }, true, x => "Windows pedirá permiso de administrador. ¿Creo un punto de restauración?"),
    A("actualizar-horizonte", "Tu equipo", "Actualizar Horizon PC", 1, @"^(?:actualizate|(?:actualiza|actualizar) horizonte|(?:busca|hay|mira si hay)(?: una| alguna)? (?:actualizacion(?:es)?|version(?:es)? nuevas?)(?: de)? horizonte|(?:pon|instala)(?:me)? la version nueva(?: de horizonte)?|hay(?: una| alguna)? version nueva)$", "", (x, v) => Version_.Poner(), true),
    A("actualizar", "Tu equipo", "Abrir las actualizaciones", 0, @"^(?:actualiza|busca actualizaciones)(?: de)?(?: windows| el equipo| el pc)?$", "busca actualizaciones de windows|pon windows al día", Ir("ms-settings:windowsupdate", "Aquí se buscan y se ponen las actualizaciones de Windows.")),

    // ---------- seguridad ----------
    A("proteccion", "Seguridad", "Ver si estoy protegido", 0, @"^(?:estoy|esta|es|como esta)(?: mi| el)?(?: equipo| pc| ordenador)?(?: bien)? (?:protegido|seguro|la seguridad|mi seguridad).*|^(?:ver |mira )?(?:la )?seguridad$", "estoy protegido|funciona el antivirus|cómo está mi seguridad|tengo el cortafuegos puesto|es seguro mi ordenador|alguien puede entrar en mi pc|me pueden hackear",
      (x, v) => Chequeo.Contar(Chequeo.Hacer(true)), true),
    A("analizar", "Seguridad", "Buscar virus (análisis rápido)", 1, @"^(?:busca|analiza|escanea|pasa)(?:r)?(?: el equipo| el pc| el ordenador| si hay)?(?: en busca de| por| el)? ?(?:virus|amenazas|malware|antivirus)$|^(?:haz )?(?:un )?analisis rapido$", "busca virus|creo que tengo un bicho en el ordenador|me habrá entrado algo malo|pasa el antivirus|me han hackeado|salen cosas raras en la pantalla|mi pc está infectado|he abierto un correo sospechoso|creo que tengo un virus",
      (x, v) => { Seguridad.Analizar(1, null); return Texto(Amenazas()).Con("Análisis completo", "hacer:analizar-todo").Con("Ver Seguridad", "pagina:5"); }, true, x => "¿Busco virus con el antivirus de Windows? Tarda unos minutos y puedes seguir usando el equipo."),
    A("analizar-todo", "Seguridad", "Análisis completo de virus", 2, @"^(?:haz )?(?:un )?analisis completo$|^analiza todo(?: el disco)?$", "", (x, v) => { Seguridad.Analizar(2, null); return Amenazas(); }, true, x => "El análisis completo mira todos los archivos y puede tardar horas. ¿Empiezo?"),
    A("amenazas", "Seguridad", "Ver los virus encontrados", 0, @"^(?:que|cuantos|ver|ensename)(?: los| las)? (?:virus|amenazas).*", "qué virus ha encontrado|historial de amenazas|explica esta alerta", (x, v) => Texto(Seguridad.Historial()).Con("Ver Seguridad", "pagina:5"), true),
    A("firmas", "Seguridad", "Actualizar el antivirus", 1, @"^actualiza(?:r)? el (?:antivirus|defender)$", "pon al día el antivirus", (x, v) => { Seguridad.ActualizarFirmas(); return "Antivirus al día."; }, true),
    A("archivo", "Seguridad", "Comprobar un archivo", 0, null, "", (x, v) => Archivo.Mirar(x), true),
    A("archivo-virus", "Seguridad", "Buscar virus en un archivo", 0, null, "", (x, v) => Archivo.Analizar(x), true),
    A("inicio-bien", "Seguridad", "Aceptar un programa de inicio", 0, null, "", (x, v) => { Consejero.Conocer(x); return "Apuntado: no volveré a avisarte de " + x + "."; }),

    // ---------- jugar ----------
    A("jugar", "Jugar", "Activar el modo juego", 1, "^" + Poner + @"(?: el)?(?: modo)? (?:gaming|juego)$|^(?:voy a|quiero|vamos a) jugar.*|^optimiza(?:lo)?(?: el (?:pc|equipo))? para jugar$|^modo juego$", "quiero echar una partida|voy a jugar|prepara el pc para jugar|más fps|los juegos van a tirones",
      (x, v) => Texto(Gaming.Activar(null)).Con("Quitar el modo juego", "hacer:no-jugar").Con("Ajustes de juegos", "pagina:2")),
    A("no-jugar", "Jugar", "Quitar el modo juego", 0, "^(?:" + Quitar_ + "|termina|sal del)(?: el)?(?: modo)? (?:gaming|juego)$|^(?:ya )?he terminado de jugar$", "ya no voy a jugar más",
      (x, v) => { if (!Gaming.Activo) return "El modo juego no estaba puesto."; Gaming.Desactivar(); return "Modo juego quitado. Todo vuelve a como estaba."; }),
    A("buscar-juegos", "Jugar", "Buscar mis juegos", 1, @"^busca(?:r)?(?: mis)? juegos.*", "añade mis juegos de steam", (x, v) => { int n = Bibliotecas_.Anadir(); return Texto(n == 0 ? "No he encontrado juegos nuevos de Steam ni de Epic." : "Añadidos " + n + " juegos.").Con("Ver mis juegos", "pagina:2"); }, true),

    // ---------- aspecto ----------
    A("oscuro", "Aspecto", "Poner los colores oscuros", 1, "^(?:" + Poner + @"|cambia)(?:lo)?(?: el| en| a| al)?(?: todo)?(?: mas)?(?: modo| tema)? (?:oscuro|negro|noche)$|^modo (?:oscuro|noche)$|^(?:quita|desactiva|deshaz)(?: el)?(?: modo| tema)? (?:claro|blanco)$", "me molesta tanta luz en los ojos|pon todo oscuro|demasiado blanco|modo oscuro|la pantalla deslumbra", Personal("modo", 1, "Colores oscuros en Windows y en Horizon PC.")),
    A("claro", "Aspecto", "Poner los colores claros", 1, "^(?:" + Poner + @"|cambia)(?:lo)?(?: el| en| a| al)?(?: todo)?(?: mas)?(?: modo| tema)? (?:claro|blanco|dia)$|^modo claro$|^(?:quita|desactiva|deshaz)(?: el)?(?: modo| tema)? (?:oscuro|negro|noche)$", "pon todo claro|no veo bien con lo oscuro|modo claro", Personal("modo", 0, "Colores claros en Windows y en Horizon PC.")),
    A("color", "Aspecto", "Cambiar el color", 1, "^(?:" + Poner + @"|cambia)(?: el| a)?(?: color)?(?: en| a| de)?(?: color)? (?<x>azul|rojo|verde|naranja|violeta|morado)$", "",
      (x, v) => { v.Pref.Acento = Estilo.NombresAcento.First(n => Ayuda.Llano(n) == (x == "morado" ? "violeta" : x)); v.Pref.Guardar(); Estilo.Aplicar(v.Pref); return "Color " + x + " puesto en Horizon PC."; }),
    A("fondo", "Aspecto", "Cambiar el fondo de pantalla", 1, @"^(?:cambia|pon|cambiar)(?:me)?(?: el| un| otro)? fondo.*", "quiero otra foto de fondo|cambia el fondo de pantalla",
      (x, v) => {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp", Title = "Elige la imagen" };
        if (d.ShowDialog() != true) return "Vale, lo dejo como está.";
        Personalizacion.PonerFondo(d.FileName);
        return "Fondo cambiado.";
      }),
    A("iconos-grandes", "Aspecto", "Iconos grandes", 1, @"^(?:pon|haz|quiero)(?: los)? iconos(?: mas)? grandes$", "los iconos del escritorio son muy pequeños", Personal("iconos", 2, "Iconos del escritorio grandes.")),
    A("iconos-medianos", "Aspecto", "Iconos medianos", 1, @"^(?:pon|haz|quiero)(?: los)? iconos (?:medianos|normales)$", "", Personal("iconos", 1, "Iconos del escritorio medianos.")),
    A("iconos-pequenos", "Aspecto", "Iconos pequeños", 1, @"^(?:pon|haz|quiero)(?: los)? iconos(?: mas)? pequenos$", "los iconos del escritorio son enormes", Personal("iconos", 0, "Iconos del escritorio pequeños.")),
    A("extensiones", "Aspecto", "Ver las extensiones", 1, "^" + Poner + @"(?: ver)?(?: las)? extensiones.*", "", Personal("extensiones", 1, "Ahora se ven las extensiones (.pdf, .exe…). Ayuda a reconocer archivos peligrosos.")),
    A("no-extensiones", "Aspecto", "Ocultar las extensiones", 1, "^" + Quitar_ + @"(?: las)? extensiones.*", "", Personal("extensiones", 0, "Extensiones ocultas.")),
    A("ocultos", "Aspecto", "Ver los archivos ocultos", 1, "^" + Poner + @"(?: ver)?(?: los)? archivos ocultos$", "", Personal("ocultos", 1, "Archivos ocultos a la vista.")),
    A("no-ocultos", "Aspecto", "Esconder los archivos ocultos", 1, "^" + Quitar_ + @"(?: los)? archivos ocultos$", "", Personal("ocultos", 0, "Archivos ocultos escondidos.")),
    A("letra", "Aspecto", "Agrandar la letra", 0, @"^(?:pon|haz|quiero)(?: la)? letra(?: mas)? grande$|^(?:pon|haz|hazlo|ponlo)(?: todo)? mas grande$", "la letra es muy pequeña|no veo bien las letras", Ir("ms-settings:easeofaccess-display", "Aquí puedes agrandar el texto.")),

    // ---------- Horizonte ----------
    A("isla", "Horizon PC", "Mostrar la islita", 1, "^" + Poner + @"(?: la)? (?:islita|isla)$", "", Pieza(p => p.Isla = true, "Islita puesta, arriba en el centro.")),
    A("no-isla", "Horizon PC", "Quitar la islita", 1, "^" + Quitar_ + @"(?: la)? (?:islita|isla)$", "", Pieza(p => p.Isla = false, "Islita quitada. Para volver a ponerla, dime «pon la islita».")),
    A("lateral", "Horizon PC", "Mostrar el panel lateral", 1, "^" + Poner + @"(?: el)? panel(?: lateral)?$", "", Pieza(p => p.Lateral = true, "Panel lateral puesto: es la pestaña del borde.")),
    A("no-lateral", "Horizon PC", "Quitar el panel lateral", 1, "^" + Quitar_ + @"(?: el)? panel(?: lateral)?$", "", Pieza(p => p.Lateral = false, "Panel lateral quitado.")),
    A("barra", "Horizon PC", "Usar la barra de Horizon PC", 1, "^" + Poner + @"(?: la)? barra(?: de horizonte)?$", "", Pieza(p => p.PonerBarra(true), "Barra de Horizon PC puesta.")),
    A("no-barra", "Horizon PC", "Volver a la barra de Windows", 1, "^(?:" + Poner + "|vuelve a|" + Quitar_ + @")(?: la)? barra de (?:windows|horizonte)$", "", Pieza(p => p.PonerBarra(false), "Vuelve la barra de Windows. Para recuperar la de Horizon PC, dime «pon la barra de Horizon PC».")),
    A("no-animaciones", "Horizon PC", "Quitar las animaciones", 1, "^" + Quitar_ + @"(?: las)? animaciones$", "", (x, v) => { v.Pref.Animaciones = false; v.Pref.Guardar(); Estilo.Aplicar(v.Pref); return "Sin animaciones."; }),
    A("animaciones", "Horizon PC", "Poner las animaciones", 1, "^" + Poner + @"(?: las)? animaciones$", "", (x, v) => { v.Pref.Animaciones = true; v.Pref.Guardar(); Estilo.Aplicar(v.Pref); return "Animaciones puestas."; }),
    A("esconderse", "Horizon PC", "Esconder al asistente", 1, @"^(?:escondete|vete|desaparece|ocultate)(?: un rato)?$", "no te quiero ver en la pantalla|quita la mascota", (x, v) => { Sol.Cambiar(a => a.Visible = false); v.Escritorio(); return "Me escondo. Me tienes en la islita, en el menú y con el atajo de teclado."; }),
    A("aparecer", "Horizon PC", "Poner la mascota en la pantalla", 1, @"^(?:aparece|muestrate|vuelve|ven|sal)(?: aqui)?$|^" + Poner + @"(?: la)? mascota$", "quiero ver la mascota", (x, v) => { v.PonerModo(2); return "Aquí estoy."; }),
    A("grande", "Horizon PC", "Asistente más grande", 1, @"^(?:hazte|ponte)(?: mas)? grande$", "", (x, v) => { Sol.Cambiar(a => a.Tamano = "Grande"); return "Así se me ve mejor."; }),
    A("pequeno", "Horizon PC", "Asistente más pequeño", 1, @"^(?:hazte|ponte)(?: mas)? pequen[oa]$", "", (x, v) => { Sol.Cambiar(a => a.Tamano = "Pequeño"); return "Ocupo menos."; }),
    A("llamate", "Horizon PC", "Cambiar el nombre del asistente", 1, @"^(?:llamate|tu nombre es|te llamas|te vas a llamar) (?<x>[\w ]{2,20})$", "", (x, v) => { Sol.Cambiar(a => a.Nombre = Sol.Mayuscula(x)); return "Desde ahora me llamo " + Sol.Mayuscula(x) + "."; }),
    A("llamame", "Horizon PC", "Decir cómo te llamas", 1, @"^(?:llamame|me llamo|mi nombre es) (?<x>[\w ]{2,20})$", "", (x, v) => { Sol.Cambiar(a => a.Persona = Sol.Mayuscula(x)); return "Encantado, " + Sol.Mayuscula(x) + "."; }),
    A("voz", "Horizon PC", "Contestar en voz alta", 1, @"^(?:habla|hablame|contesta en voz alta|lee en voz alta|activa la voz)$", "quiero oírte hablar", (x, v) => { Sol.Cambiar(a => a.Voz = true); return "Vale, desde ahora te contesto también en voz alta."; }),
    A("no-voz", "Horizon PC", "Dejar de hablar", 1, @"^(?:callate|calla|no hables|silencio|desactiva la voz)$", "", (x, v) => { Voz.Callar(); Sol.Cambiar(a => a.Voz = false); return "Me callo."; }),
    A("no-avisos", "Horizon PC", "No recibir consejos", 1, @"^(?:no me avises|deja de avisarme|no me molestes|sin avisos).*", "", (x, v) => { Sol.Cambiar(a => a.Avisos = "Solo lo importante"); Consejero.Actual = null; return "De acuerdo: solo te avisaré de algo importante de seguridad."; }),
    A("personalizar", "Horizon PC", "Personalizar el asistente", 0, @"^(?:personaliza|personalizar|personalizate|cambia de aspecto|cambiate).*", "quiero cambiar cómo eres|cambia tu aspecto|quiero cambiarte el nombre|quiero que te llames de otra manera", Ir("pagina:12", "Aquí puedes cambiar mi nombre, mi aspecto, de qué te aviso y tus rutinas.")),
    A("olvida", "Horizon PC", "Borrar la conversación", 0, @"^(?:olvida|borra)(?: todo| la conversacion| lo que hemos hablado| el chat)$", "", (x, v) => { Cerebro.Olvidar(); return "Conversación borrada."; }),
    A("ayuda", "Horizon PC", "Decir qué sé hacer", 0, @"^(?:que (?:puedes|sabes) hacer|ayuda|en que me ayudas|para que sirves|que haces|comandos|opciones)$", "qué cosas sabes hacer|para qué sirves", (x, v) => QuePuedo()),
    A("quien", "Horizon PC", "Presentarse", 0, @"^(?:quien eres|como te llamas|eres (?:una ia|un robot|chatgpt|copilot|cortana|alexa|siri|claude)|que eres|que es horizonte)$", "", (x, v) => Texto("Soy " + Sol.Actual.Nombre + ", el asistente de Horizon PC. Cuido tu equipo, te ayudo con él y hago lo que me pidas. Pienso aquí dentro; fuera solo sale una pregunta cuando tengo que buscarla.").Con("¿Qué sabes hacer?", "hacer:ayuda")),
    A("privacidad", "Horizon PC", "Decir qué hago con tus datos", 0, @"^(?:me (?:espias|vigilas|escuchas|grabas)|(?:que haces con|guardas|envias|compartes)(?: mis)? datos.*|tienes (?:acceso a )?(?:internet|conexion)|usas internet)$", "qué sabes de mí|mandas mis datos a alguien|es privado lo que te escribo",
      (x, v) => Texto("Pienso dentro de este equipo. Si me preguntas algo que no sé, busco tu pregunta en internet, sin tu nombre ni datos del equipo; se apaga en Configuración → IA. Guardo aquí mismo nuestra conversación, y puedes borrarla o pedirme que no la recuerde. El micrófono solo escucha cuando me tocas o pulsas su botón, salvo que actives que te oiga al decir «oye " + Sol.Actual.Nombre + "». Debajo de cada respuesta de la IA puedes ver qué datos ha usado.").Con("Borrar la conversación", "hacer:olvida").Con("Personalizar", "pagina:12")),
    A("hola", "Horizon PC", "Saludar", 0, @"^(?:hola|buenas|buenos dias|buenas tardes|buenas noches|hey|que tal|hola que tal)(?: \w+)?$", "", (x, v) => Texto("Hola" + (Sol.Actual.Persona.Length > 0 ? ", " + Sol.Actual.Persona : "") + ". ¿En qué te ayudo?").Con("Revisar mi equipo", "hacer:revisar").Con("¿Qué sabes hacer?", "hacer:ayuda")),
    A("gracias", "Horizon PC", "Despedirse", 0, @"^(?:muchas )?gracias.*|^(?:adios|hasta luego|chao)$", "", (x, v) => "A ti. Aquí estoy."),

    // ---------- lo que hay en la caja ----------
    A("semana", "Tu equipo", "Contar cómo ha ido la semana", 0, @"^(?:como ha ido|resumen de|resumeme|que tal)(?: la| mi)? semana$|^(?:informe|resumen) semanal$", "cómo ha ido el equipo esta semana|hazme un resumen de la semana|está el pc peor que la semana pasada", (x, v) => Semana.Contar(), true),
    A("hecho", "Horizon PC", "Ver lo que he cambiado", 0, @"^(?:que|dime que|ensename lo que) (?:has|he|se ha) (?:hecho|cambiado|tocado).*", "qué cambios has hecho|enséñame lo que has tocado", (x, v) => Semana.Hechos()),
    A("error", "Tu equipo", "Explicar un error de Windows", 0, @"^(?:.*\b)?(?<x>(?:error|codigo)(?: de)?(?: windows)?(?: numero)? (?:0x)?[0-9a-f]{1,8}|0x[0-9a-f]{8})(?:\b.*)?$|^(?:que (?:es|significa)|explicame)(?: el)?(?: error)? (?<x>[a-z]+_[a-z_]+)$", "", (x, v) => Semana.Error(x)),
    A("crecer", "Tu equipo", "Ver qué ha crecido en el disco", 0, @"^(?:que|cuanto) (?:ha crecido|se ha llenado)(?: en)?(?: el| mi)?(?: disco)?.*", "por qué tengo menos espacio que antes|qué ha llenado el disco esta semana|cada vez tengo menos espacio", (x, v) => Crecimiento.Contar(), true),
    A("camara", "Seguridad", "Ver quién usa la cámara y el micrófono", 0, @"^(?:quien|que programa|alguien)(?: me)?(?: esta)? (?:usa|usando|usan|ve|viendo|escucha|escuchando)(?: por)?(?: la| el| mi)? ?(?:camara|webcam|microfono)?.*$|^(?:esta|tengo)(?: la)? (?:camara|webcam)(?: encendida| activada).*", "alguien me está viendo por la cámara|qué programa usa el micrófono", (x, v) => { var u = Vigia.EnUso(); return Texto(u.Length == 0 ? "Ahora mismo nadie usa la cámara ni el micrófono." : u + ".").Con("Ver quién los ha usado", "util:permisos"); }),
    A("jugado", "Jugar", "Decir cuánto he jugado", 0, @"^cuant[oa]s?(?: tiempo| horas)? (?:he|llevo) (?:jugado|jugando).*", "cuántas horas he jugado esta semana", (x, v) => Texto(Semana.Jugado(DateTime.UtcNow.AddDays(-7)) ?? "Esta semana no he visto ninguna partida.").Con("Ver mis partidas", "util:partidas")),
    A("traducir", "Día a día", "Traducir un texto", 0, @"^(?:traduce|traducir|traduceme|traducelo)(?: (?<x>.+))?$", "quiero traducir un texto", (x, v) => {
        // El texto se coge de lo que se ha escrito: la regla trabaja sin tildes ni mayúsculas.
        var t = Cerebro.Turnos.LastOrDefault(y => y.Mio);
        Textos.Pendiente = x.Length == 0 || t == null ? null : Regex.Replace(t.Texto, @"^.*?tradu\w+[\s:,]*", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        Caja.Reabrir("traductor", v); return "Aquí tienes el traductor."; }),
    A("windows-viejo", "Tu equipo", "Quitar la versión anterior de Windows", 0, @"^(?:.*)(?:windows\.?old|windows viejo|version anterior de windows|instalacion anterior)(?:.*)$", "", (x, v) => Semana.WindowsViejo()),
    A("ventiladores", "Tu equipo", "Cambiar los ventiladores", 0, @"^(?:.*)ventilador(?:es)?(?:.*)$", "hace mucho ruido el ordenador|suena como un avión", (x, v) => Texto("Los ventiladores los manda la placa base. Con Fan Control, que es gratuito, decides cuándo giran y cuánto. Antes mira qué está haciendo trabajar al equipo: suele ser eso.").Con("Ver qué gasta", "hacer:gasta").Con("Programas recomendados", "util:recomendados")),
    A("primeros", "Horizon PC", "Volver a los primeros pasos", 0, @"^(?:ver |ensename |abre )?(?:los |las )?(?:primeros pasos|tutorial|bienvenida)$|^(?:como empiezo|por donde empiezo)$", "enséñame a usar esto|soy nuevo", (x, v) => { Caja.Abrir("primeros", v); return "Vamos paso a paso."; }),
    A("atajos", "Horizon PC", "Ver los atajos de teclado", 0, @"^(?:que |ver |ensename |lista de |cuales son )?(?:los |mis )?(?:atajos|combinaciones)(?: de teclado| hay| tengo)*$", "qué teclas puedo usar", (x, v) => { VentanaChuleta.Alternar(v); return "Aquí los tienes."; }),
    A("luz-calida", "Aspecto", "Poner la luz cálida", 1, "^" + Poner + @"(?: la)? luz (?:calida|nocturna|de noche)$", "me molesta la luz azul|la pantalla brilla mucho de noche", (x, v) => { if (!Luz.Poner(v.Pref.LuzFuerza)) return Texto("Esta pantalla no deja cambiar el color desde aquí.").Con("Luz nocturna de Windows", "ms-settings:nightlight"); v.Pref.LuzCalida = true; v.Pref.Guardar(); Automatico.Noche(v.Pref, DateTime.Now); return Texto("Luz cálida puesta de " + v.Pref.LuzDe + " a " + v.Pref.LuzA + ".").Con("Cambiar las horas", "pagina:15"); }),
    A("no-luz-calida", "Aspecto", "Quitar la luz cálida", 1, "^" + Quitar_ + @"(?: la)? luz (?:calida|nocturna|de noche)$", "", (x, v) => { v.Pref.LuzCalida = false; v.Pref.Guardar(); Luz.Poner(0); return "Colores normales."; }),
    A("raton-donde", "Día a día", "Encontrar el ratón", 0, @"^(?:donde esta|no (?:veo|encuentro)|encuentra)(?: el)? (?:raton|puntero|cursor)$", "he perdido el puntero", (x, v) => { VentanaRaton.Ver(); return "Ahí está."; }),
    A("silencio-jugar", "Jugar", "Jugar en silencio", 1, @"^(?:quiero )?(?:jugar|juega) en silencio$|^modo (?:silencioso|silencio)(?: al jugar)?$", "que haga menos ruido al jugar|que se caliente menos jugando", (x, v) => { var o = OpcionesJuego.Leer(); o.Silencioso = true; o.Guardar(); return Texto("Hecho: al jugar no subirá la energía al máximo. Limitar los fotogramas también ayuda mucho.").Con("Limitar a 60", "hacer:juego-fps|60"); }),

    // ---------- día a día ----------
    A("alarmas", "Día a día", "Ver las alarmas", 0, @"^(?:que|ver|mis)(?: mis| las)? (?:alarmas|temporizadores)(?: tengo| hay| puestas)?.*", "qué alarmas tengo puestas", (x, v) => {
        var l = Utiles.Avisos();
        return Texto(l.Count == 0 ? "No tienes alarmas puestas." : String.Join("\n", l.Select(a => a.Texto + " · " + Utiles.Falta(a)))).Con("Abrir el calendario", "panel:calendario"); }),
    A("ver-nota", "Día a día", "Leer la nota", 0, @"^(?:lee|leeme|ver|ensename|que dice)(?: la| mi)? (?:nota|lista).*|^que (?:tengo|he) apuntado$", "qué tenía apuntado", (x, v) => { var n = Utiles.Nota().Trim(); return n.Length == 0 ? "La nota está vacía. Dime «apunta…» y lo guardo." : n; }),
    A("captura", "Día a día", "Hacer una captura", 0, @"^(?:haz|hazme|saca|toma)(?: una)? (?:captura|foto|recorte)(?: de(?: la)? pantalla)?$|^captura(?: la)? pantalla$", "guarda lo que se ve en la pantalla|quiero recortar un trozo de la pantalla", Ir("ms-screenclip:", "Marca la zona. La imagen queda copiada para pegarla donde quieras.")),
    A("fecha", "Día a día", "Decir la fecha y la hora", 0, @"^(?:que|dime la|dime que) (?:hora|dia|fecha)(?: es| es hoy| tenemos| hoy)?$|^a que (?:dia|hora) estamos$", "", (x, v) => DateTime.Now.ToString("'Son las' H:mm 'del' dddd, d 'de' MMMM 'de' yyyy.", new System.Globalization.CultureInfo("es-ES"))),
    A("cuenta", "Día a día", "Hacer una cuenta", 0, @"^(?:cuanto (?:es|son)|calcula|calculame)? ?(?<x>[\d\s.,+\-*/x×÷()]*\d\s*[+\-*/x×÷]\s*[\d(][\d\s.,+\-*/x×÷()]*|(?:el )?[\d.,]+ ?% de [\d.,]+)$", "", (x, v) => { var r = VentanaLanzador.Calcular(Regex.Replace(x.Trim(), @"^(?:el )?([\d.,]+) ?% de ([\d.,]+)$", "$2*$1/100")); return r == null ? "Esa cuenta no la entiendo." : x.Trim() + " = " + r; }),
    A("web", "Día a día", "Buscar en internet", 0, @"^(?:busca|buscar|buscame|mira)(?: en)? (?:internet|google|la web)(?: sobre)? (?<x>.+)$|^(?:busca|buscame) (?<x>.+) en (?:internet|google|la web)$", "", (x, v) => { Lanzador.Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(x)); return "Abro el navegador con «" + x + "»."; }),
    A("tiempo", "Día a día", "Mirar el tiempo", 0, Clima.Regla, "", (x, v) => Clima.Decir(x), true),
    A("instalar", "Día a día", "Instalar un programa", 0, @"^(?:instala|instalame|descarga|descargame|bajame|baja) (?:el |la )?(?:programa |aplicacion |app |juego )?(?<x>.+)$", "", (x, v) => {
        Lanzador.Uri("ms-windows-store://search/?query=" + Uri.EscapeDataString(x));
        return Texto("Te abro la Microsoft Store con «" + x + "»: es el sitio más seguro para instalar. Si lo descargas de una web, arrástrame el archivo y lo compruebo.").Con("Buscarlo en internet", "hacer:web|" + x + " página oficial"); }),
    A("buscar", "Día a día", "Buscar un archivo", 0, @"^(?:busca|buscar|buscame|encuentra|donde esta)(?: el| la| mi| un| una)?(?: archivo| documento| foto| fichero)?(?: de| del| llamad[oa])? (?<x>.{3,60})$", "", (x, v) => Buscar(x), true),
    A("carpeta", "Día a día", "Abrir una carpeta", 0, @"^(?:abre|abreme|ensename|ve a|abrir)(?: la| las| los| mis| el)?(?: carpeta)?(?: de)?(?: las| los| mis)? (?<x>descargas|documentos|imagenes|fotos|musica|videos|escritorio|papelera)$", "", (x, v) => {
        var sitios = new Dictionary<string, string> { { "descargas", "shell:Downloads" }, { "documentos", "shell:Personal" }, { "imagenes", "shell:My Pictures" }, { "fotos", "shell:My Pictures" },
          { "musica", "shell:My Music" }, { "videos", "shell:My Video" }, { "escritorio", "shell:Desktop" }, { "papelera", "shell:RecycleBinFolder" } };
        Lanzador.Uri(sitios[x]); return "Abriendo " + x + "."; }),
    A("panel", "Día a día", "Abrir un panel rápido", 0, @"^(?:abre|abreme|ensename|ver)(?: el| la| los)?(?: panel(?: de(?:l)?)?)? (?<x>red|wifi|sonido|volumen|calendario)$", "", (x, v) => {
        Cerebro.Llevar("panel:" + (x == "wifi" ? "red" : x == "volumen" ? "sonido" : x), v); return "Aquí lo tienes."; }),
    A("wifi-cambiar", "Tu equipo", "Cambiar a una red guardada", 1, null, "", (x, v) => Inalambrica.Cambiar(x), true),
    A("wifi", "Día a día", "Ver la conexión", 0, @"^(?:estoy conectado|hay internet|tengo internet|como va (?:internet|la red|el wifi)).*", "no tengo internet|se ha caído la wifi|no me conecta|elegir red wifi|conéctame a internet", (x, v) => Texto(Red.Estado()).Con("Elegir red", "panel:red")),
    A("menu", "Día a día", "Abrir el menú", 0, @"^(?:abre|abreme)(?: el)? (?:menu|lanzador|inicio)$", "", (x, v) => { v.AlternarLanzador(); return "Aquí lo tienes."; }),
    A("pagina", "Horizon PC", "Abrir una sección", 0, @"^(?:abre|abreme|ve a|llevame a|ensename|ver)(?: la| el| los| las| tu| tus)?(?: seccion| pagina| ajustes)?(?: de(?:l| la)?)? ?(?<x>configuracion|ajustes|rendimiento|juegos|limpieza|personalizacion|seguridad|ia|opciones|recuperacion|islitas|dispositivos|asistente)$", "", (x, v) => {
        var n = x == "ajustes" ? Ventana.PaginaDeConfiguracion : x == "asistente" ? Ventana.PaginaDeSol : Array.FindIndex(Ventana.Secciones, s => Ayuda.Llano(s).StartsWith(x));
        Cerebro.Llevar("pagina:" + n, v); return "Aquí lo tienes."; }),
    A("config-windows", "Día a día", "Abrir la Configuración de Windows", 0, @"^(?:abre|abrir|abreme|ensename|ver|ir a|llevame a)(?: la| los)? (?:configuracion|ajustes) (?:de|del) windows$", "", (x, v) => { Lanzador.Uri("ms-settings:"); return "Abriendo la Configuración de Windows."; }),
    A("abrir", "Día a día", "Abrir un programa", 0, @"^(?:abre|abrir|abreme|inicia|ejecuta|lanza)(?: el| la)?(?: programa| aplicacion)? (?<x>.+)$", "", (x, v) => {
        if (x == "navegador" || x == "internet") { Lanzador.Uri("https://www.google.com"); return "Abriendo el navegador."; }
        var app = Lanzador.Buscar(x);
        var util = Caja.Buscar(x);
        if (util != null && (app == null || Ayuda.Llano(util.Nombre) == x)) { Caja.Abrir(util.Id, v); return "Aquí tienes: " + util.Nombre + "."; }
        if (app == null && Webs.ContainsKey(x)) { Lanzador.Uri(Webs[x]); return "Abriendo " + Sol.Mayuscula(x) + " en el navegador."; }
        if (app == null) return Texto("No encuentro «" + x + "» entre tus programas.").Con("Buscar un archivo con ese nombre", "hacer:buscar|" + x).Con("Buscar en la Store", "ms-windows-store://search/?query=" + Uri.EscapeDataString(x));
        Lanzador.Abrir(app.Id); return "Abriendo " + app.Nombre + "."; }),
  };

  static readonly Dictionary<string, string> Webs = new Dictionary<string, string> { { "youtube", "https://www.youtube.com" }, { "gmail", "https://mail.google.com" }, { "google", "https://www.google.com" }, { "netflix", "https://www.netflix.com" },
    { "whatsapp", "https://web.whatsapp.com" }, { "instagram", "https://www.instagram.com" }, { "tiktok", "https://www.tiktok.com" }, { "spotify", "https://open.spotify.com" }, { "facebook", "https://www.facebook.com" }, { "twitter", "https://x.com" },
    { "twitch", "https://www.twitch.tv" }, { "amazon", "https://www.amazon.es" }, { "wikipedia", "https://es.wikipedia.org" }, { "chatgpt", "https://chatgpt.com" }, { "outlook", "https://outlook.live.com" }, { "maps", "https://maps.google.com" } };
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int mensaje, IntPtr a, IntPtr b);
  [System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr w, string raiz, int modo);
  static void ApagarPantalla() { PostMessage((IntPtr)0xFFFF, 0x112, (IntPtr)0xF170, (IntPtr)2); }

  public static Accion De(string id) { return Todas.FirstOrDefault(a => a.Id == id); }

  // ---------- entender ----------
  // Fuera saludos y cortesías: «oye Sol, ¿puedes abrir Word, por favor?» es «abrir Word».
  public static string Directo(string texto) { return Idioma.Orden(Pelado(texto)); }
  public static string Pelado(string texto) {
    var t = (texto ?? "").Trim().Trim('¿', '?', '.', '!', '¡', ',', ' ');
    var nombre = Regex.Escape(Sol.Actual.Nombre);
    t = Regex.Replace(t, @"^(?:(?:oye|hola|ey|hey|eh)[ ,]+)?" + nombre + @"[ ,:]+", "", RegexOptions.IgnoreCase);
    t = Regex.Replace(t, @"^(?:oye|por favor|venga|anda|vale)[ ,]+", "", RegexOptions.IgnoreCase);
    var pide = Regex.Match(t, @"^(?:me )?(?:puedes|podr[ií]as|quieres|(?:quiero|necesito|me gustar[ií]a|quisiera)(?: que)?(?: me| te| lo)?) (\w+)(.*)$", RegexOptions.IgnoreCase);
    var verbo = pide.Success ? Imperativo(Ayuda.Llano(pide.Groups[1].Value)) : null;
    if (verbo != null) t = verbo + pide.Groups[2].Value;
    return Regex.Replace(t, @"[ ,]+(?:por favor|porfa|gracias)$", "", RegexOptions.IgnoreCase).Trim();
  }
  static readonly Dictionary<string, string> Raros = new Dictionary<string, string> { { "poner", "pon" }, { "pongas", "pon" }, { "ponerme", "ponme" }, { "hacer", "haz" }, { "hagas", "haz" }, { "hacerme", "hazme" }, { "ver", "ver" },
    { "busques", "busca" }, { "apagues", "apaga" }, { "abras", "abre" }, { "abrir", "abre" }, { "jugar", "voy a jugar" }, { "decirme", "dime" }, { "decir", "dime" }, { "digas", "dime" }, { "cerrar", "cierra" }, { "encender", "enciende" }, { "enciendas", "enciende" }, { "analices", "analiza" }, { "optimices", "optimiza" }, { "reinicies", "reinicia" } };
  // «¿puedes limpiar…?», «quiero que limpies…» → «limpia…». null si no parece un verbo.
  public static string Imperativo(string v) {
    string r;
    if (Raros.TryGetValue(v, out r)) return r;
    var m = Regex.Match(v, "^(.{2,})(arme|ar|es)$");
    return !m.Success ? null : m.Groups[1].Value + (m.Groups[2].Value == "arme" ? "ame" : "a");
  }
  public static Entendido Exacta(string texto) {
    var t = Regex.Replace(Regex.Replace(Ayuda.Llano(Directo(texto)), @"\s+", " "), @"\bhorizon(?: pc)?\b", "horizonte");
    foreach (var a in Todas.Where(a => a.Regla != null)) {
      var m = Regex.Match(t, a.Regla);
      if (m.Success && m.Length == t.Length) return new Entendido { Accion = a, Dato = m.Groups["x"].Value.Trim(), Parecido = 1 };
    }
    return null;
  }

  static readonly HashSet<string> Vacias = new HashSet<string>(("a al ante con de del el la lo los las un una unos unas y o u que se me mi mis te tu tus su sus le les en por para es esta este esto ese eso esa estoy soy ser hay ha he has han " +
    "muy mas tan tanto tanta ya no si como cuando donde quien cual hacer haz hazme hace quiero puedo puedes dame dime algo nada todo toda ahora aqui ahi porque pero sin tengo tiene va voy vas creo yo cosa cosas favor " +
    "funciona funcionas ver nunca siempre cada vez hoy bien mal otro otra").Split(' '));
  // Palabras distintas para lo mismo.
  static readonly string[] Iguales = { "equipo ordenador pc portatil maquina computadora sistema", "virus bicho bichos malware troyano infectado hackeado hackean hackear infeccion amenaza amenazas",
    "espacio sitio hueco cabe", "lento lenta lentisimo lentisima pedales tortuga arrastra fatal despacio petardea trabado", "internet wifi red conexion conecta", "rapido rapida acelera agiliza optimiza veloz",
    "encender encenderse arrancar arranque inicio arranca enciende", "ram memoria", "bateria carga", "jugar juego juegos partida partidita", "borra elimina vacia limpia limpiar limpieza", "programa programas aplicacion aplicaciones app",
    "gasta consume comiendo usando chupa", "oscuro negro", "claro blanco", "protegido seguridad seguro proteccion", "foto fotos imagen", "letra letras texto" };
  static readonly Dictionary<string, string> Raiz = Iguales.SelectMany(g => g.Split(' ').Select(p => new { p, r = g.Split(' ')[0] })).ToDictionary(x => x.p, x => x.r);
  public static HashSet<string> Palabras(string texto) {
    return new HashSet<string>(Regex.Matches(Ayuda.Llano(texto), "[a-z0-9ñ]+").Cast<Match>().Select(m => m.Value).Where(p => !Vacias.Contains(p)).Select(p => {
      string r;
      if (Raiz.TryGetValue(p, out r)) return r;
      return p.Length > 5 ? p.Substring(0, 5) : p.TrimEnd('s');
    }));
  }
  static List<Tuple<Accion, HashSet<string>>> ejemplos;
  static Dictionary<string, double> peso;
  static void Preparar() {
    if (ejemplos != null) return;
    var l = Todas.SelectMany(a => a.Frases.Select(f => Tuple.Create(a, Palabras(f)))).ToList();
    // Una palabra que sale en pocas acciones dice más que una que sale en muchas.
    peso = l.SelectMany(e => e.Item2.Select(p => new { p, e.Item1 })).GroupBy(x => x.p).ToDictionary(g => g.Key, g => Math.Log(1 + 20.0 / g.Select(x => x.Item1).Distinct().Count()));
    ejemplos = l;
  }
  // Las acciones que más se parecen a lo dicho, de más a menos.
  public static List<Entendido> Parecidas(string texto) {
    Preparar();
    var t = Palabras(texto);
    double raro = Math.Log(21);
    Func<string, double> p2 = p => { double x; var w = peso.TryGetValue(p, out x) ? x : raro; return w * w; };
    double mio = Math.Sqrt(t.Sum(p2));
    if (mio == 0) return new List<Entendido>();
    return ejemplos.Select(e => new Entendido { Accion = e.Item1, Parecido = e.Item2.Count == 0 ? 0 : e.Item2.Where(t.Contains).Sum(p2) / mio / Math.Sqrt(e.Item2.Sum(p2)) })
      .GroupBy(e => e.Accion).Select(g => g.OrderByDescending(e => e.Parecido).First()).Where(e => e.Parecido >= 0.3).OrderByDescending(e => e.Parecido).ToList();
  }

  // ---------- trabajos ----------
  static int Segundos(string x) { return int.Parse(Regex.Match(x, @"\d+").Value) * (x.Contains("hora") ? 3600 : 60); }

  // Las entradas del historial que se hicieron de una vez, lo último primero. El propio arranque de Horizonte no cuenta.
  public static List<Entrada> Ultimos() {
    var vivas = Nucleo.Historial().Where(e => !e.Revertido && e.Grupo != "sistema" && e.Grupo != "gaming").Reverse().ToList();
    return vivas.TakeWhile(e => e.Grupo == vivas[0].Grupo && e.Texto == vivas[0].Texto).ToList();
  }
  // El programa con ventana cuyo nombre, descripción o título contiene lo dicho.
  public static string ConVentana(string x) {
    var abiertos = Freno.ConVentana();
    var junto = x.Replace(" ", "");
    var directo = abiertos.FirstOrDefault(n => Lanzador.Coincide(n, junto));
    if (directo != null) return directo;
    foreach (var n in abiertos)
      foreach (var p in Process.GetProcessesByName(n))
        using (p)
          try { if (Lanzador.Coincide(p.MainWindowTitle, x) || Lanzador.Coincide(p.MainModule.FileVersionInfo.FileDescription ?? "", x)) return n; }
          catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
    return null;
  }
  static Contestacion Liberar() {
    var antes = IA.DiscoGB();
    Temporales.Borrar(Temporales.Carpeta);
    var abiertos = new List<string>();
    if (Espacio.Ultimo != null) { Temporales.Borrado += Espacio.VaciarCaches(Espacio.Ultimo, abiertos); Espacio.Ultimo.Temporales = 0; }
    var ahora = IA.DiscoGB();
    // Mientras se borra, otros programas escriben: lo borrado cuenta aunque el hueco no se note.
    var quitado = Math.Max((long)((ahora - antes) * 1073741824), Temporales.Borrado);
    var papelera = Espacio.EnPapelera();
    var r = Texto((quitado < 1 << 20 ? "No quedaba nada que quitar. Quedan " : "Hecho: he quitado " + Espacio.Tam(quitado) + ". Quedan ") + ahora.ToString("0.0") + " GB libres." +
      (abiertos.Count > 0 ? "\nNo he tocado lo de " + String.Join(", ", abiertos.Take(3)) + " porque está abierto. Ciérralo y vuelve a pedírmelo." : "") + (papelera > 1 << 20 ? "\nEn la papelera hay " + Espacio.Tam(papelera) + " más." : ""));
    return papelera > 1 << 20 ? r.Con("Vaciar la papelera", "hacer:papelera") : r;
  }
  static Contestacion Temperatura() {
    var c = Calor.Sondas();
    var r = Texto(c.Count == 0 ? "Este equipo no me deja leer ninguna temperatura." : String.Join("\n", c.Select(x => x.Corto + ": " + x.Dice + (x.Grados >= x.Limite ? "" : " · normal"))));
    if (Calor.FaltaProcesador(c)) {
      bool esta = Herramientas.De("afterburner").Encontrada() != null;
      r.Texto += "\nLa del procesador no la da Windows, pero sí MSI Afterburner, que es gratuito. Mientras esté abierto, sale también aquí, en Estado y en la islita.";
      r.Con(esta ? "Abrir MSI Afterburner" : "Instalar MSI Afterburner", "hacer:afterburner");
    }
    return r.Con("Ver qué gasta", "hacer:gasta");
  }
  static Contestacion Aligerar(string x) {
    var r = Alternativas.De(x) == null ? Texto("Si no lo estás usando, lo mejor es cerrarlo. Si tienes algo sin guardar, te preguntará.") : Alternativas.Contar(x);
    return r.Con("Cerrar " + x, "hacer:cerrar|" + (x.Equals("edge", StringComparison.OrdinalIgnoreCase) ? "msedge" : x)).Con("Ciérralo tú si falta memoria", "hacer:cierra-solo|" + x);
  }
  static Contestacion Inicio() {
    var l = Arranque.Listar().Where(p => p.Activo && p.Nombre != "Horizonte").Select(p => new { p, mb = p.Memoria() >> 20 }).OrderByDescending(x => x.mb).ToList();
    if (l.Count == 0) return "Aparte de Horizon PC, no se abre nada solo al encender.";
    var r = Texto("Al encender se abren solos:\n" + String.Join("\n", l.Select(x => "· " + x.p.Visible + (x.mb == 0 ? "" : " (ahora ocupa " + x.mb + " MB)"))) + "\nQuitar los que no uses es lo que más aligera el arranque. Los programas siguen instalados.");
    foreach (var x in l.Where(x => x.p.Nombre != "SecurityHealth").Take(4)) r.Con("Quitar " + x.p.Visible, "hacer:inicio-no|" + x.p.Nombre);
    return r.Con("Ver todos", "pagina:3");
  }
  static Contestacion CambiarInicio(string x, bool si) {
    var p = Arranque.Listar().OrderBy(i => i.Nombre == x ? 0 : 1).FirstOrDefault(i => i.Nombre == x || Lanzador.Coincide(i.Visible, x));
    if (p == null) return Texto("No encuentro «" + x + "» entre lo que arranca solo.").Con("Ver la lista", "pagina:3");
    if (p.Nombre == "Horizonte") return Texto("Ese soy yo: sin eso Horizon PC no aparece al encender. Si quieres quitarlo del todo, usa «Desinstalar Horizon PC».").Con("Abrir Horizon PC", "pagina:9");
    Arranque.Poner(p, si);
    Consejero.Conocer(p.Nombre);
    return p.Visible + (si ? " se abrirá solo al encender." : " ya no se abrirá solo al encender. Sigue instalado.");
  }
  static Contestacion QueEs(string x) {
    var nombre = Regex.Replace(x, @"\.exe$", "").Replace(" ", "");
    foreach (var p in Process.GetProcessesByName(nombre))
      using (p) {
        try {
          var f = p.MainModule.FileName;
          return Texto(Archivo.Ficha(f) + "\nAhora ocupa " + (p.WorkingSet64 >> 20) + " MB.").Con("Buscar virus en él", "hacer:archivo-virus|" + f);
        } catch (System.ComponentModel.Win32Exception) { return Texto(nombre + " es una parte protegida de Windows o un programa con permisos de administrador: no puedo ver su archivo."); }
        catch (InvalidOperationException) { }
      }
    return null;   // no es un programa en marcha: que conteste la ayuda o la IA
  }
  static Contestacion Buscar(string x) {
    var perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    var l = VentanaLanzador.Archivos(new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
      Path.Combine(perfil, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }, 8000).Where(f => Lanzador.Coincide(Path.GetFileName(f), x)).Take(5).ToList();
    if (l.Count == 0) return Texto("No encuentro ningún archivo con «" + x + "» en el Escritorio, Documentos, Descargas ni Imágenes.").Con("Buscarlo en internet", "hacer:web|" + x);
    var r = Texto("He encontrado " + (l.Count == 1 ? "este archivo:" : "estos archivos:"));
    foreach (var f in l) r.Con(Path.GetFileName(f), f);
    return r;
  }
  static Contestacion QuePuedo() {
    var r = Texto("Puedo hacer casi todo lo de Horizon PC. Pídemelo con tus palabras:\n" + String.Join("\n", Todas.Where(a => a.Regla != null && a.Frases.Length > 0).GroupBy(a => a.Grupo)
      .Select(g => "· " + g.Key + ": " + String.Join(", ", g.Take(6).Select(a => Char.ToLower(a.Nombre[0]) + a.Nombre.Substring(1))) + ".")) +
      "\nTambién pongo alarmas, apunto notas, cambio el volumen y compruebo archivos: arrástralos hasta mí.");
    return r.Con("Revisar mi equipo", "hacer:revisar").Con("Personalizarme", "pagina:12");
  }
  static string Amenazas() {
    var h = Seguridad.Historial();
    var activas = h.Split('\n').Where(l => l.Contains("(ACTIVA)")).ToList();
    return activas.Count == 0 ? "Análisis terminado. No hay ninguna amenaza activa." : "Análisis terminado. Hay amenazas activas:\n" + String.Join("\n", activas) + "\nAbre Seguridad para quitarlas.";
  }
}
