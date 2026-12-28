// Ayuda al momento (sin IA) para las dudas de siempre.
using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

sealed class Guia {
  public string Palabras, Texto, Boton, Destino;   // Destino: una orden de Cerebro.Cumplir
  public Guia(string palabras, string texto, string boton = null, string destino = null) {
    Palabras = palabras; Texto = texto; Boton = boton; Destino = destino;
  }
}

static class Ayuda {
  public static readonly Guia[] Guias = {
    new Guia(@"(se )(apaga|reinicia|cuelga).*( sol[oa])|pantalla(zo)? azul", "Suele ser calor, un controlador viejo o una pieza que falla. Limpia las rejillas de polvo, pon al día Windows y revisa el equipo. Si sigue, copia lo importante en otro sitio y llévalo a mirar.", "Revisar el equipo", "hacer:revisar"),
    new Guia(@"(pantalla|imagen).*(parpade|tiembl|rara|rayas)", "Suele ser el cable o el controlador de la gráfica. Cambia o aprieta el cable, y pon al día Windows.", "Abrir Actualizaciones", "ms-settings:windowsupdate"),
    new Guia(@"(correo|mensaje|enlace|sms|llamada).*(fals|fiar|peligro|sospech|estafa|raro)|phishing|estafa", "Desconfía si mete prisa, pide contraseñas o dinero, o el remitente tiene una dirección rara. No pulses sus enlaces: entra tú en la página oficial. Si trae un archivo, no lo abras; arrástramelo y lo compruebo."),
    new Guia(@"(contrasena|clave).*(segura|buena|robad|filtrad)", "Una buena contraseña es larga (cuatro palabras sin relación valen), distinta en cada sitio y no se comparte. Activa la verificación en dos pasos donde puedas. A mí no me la escribas: no la necesito."),
    new Guia(@"(copia).*(seguridad)|backup|guardar mis (cosas|archivos)", "Ten siempre tus archivos importantes en dos sitios: un disco externo o la nube. Windows puede copiarlos solo.", "Copia de seguridad de Windows", "ms-settings:backup"),
    new Guia(@"(wifi|wi-fi|\bred\b).*(\bbar\b|hotel|public|aeropuerto|cafeter|segur)", "En una red pública evita bancos y compras, y no aceptes avisos raros de certificados. Mejor usa los datos del móvil para eso. Cuando Windows pregunte, elige «Red pública»: así tu equipo no se ve."),
    new Guia(@"(pagina|web|tienda|sitio).*(segur|fiar|fals|fiable|peligro)", "El candado (https) solo dice que la conexión va cifrada: las webs falsas también lo tienen. Mira la dirección letra a letra, desconfía de precios increíbles y de las prisas, y busca opiniones con el nombre de la web y «estafa». Ante la duda, no metas datos ni tarjeta."),
    new Guia(@"(borr|elimin|quit).*(system32|carpeta windows|registro|archivos del sistema)", "No lo hagas: Windows dejaría de funcionar. Para ir más rápido hay formas sin peligro, y se pueden deshacer.", "Acelerar el equipo", "hacer:acelerar"),
    new Guia(@"(historial|cookies|cache).*(navegador|chrome|edge|firefox|internet)|(borr|limpi).*(historial|cookies)", "En el navegador pulsa Ctrl + Mayús + Supr, elige qué borrar y desde cuándo, y confirma."),
    new Guia(@"wi-?fi|internet|\bred\b|conexion", "Abre la lista de redes, elige la tuya y escribe la clave. Si no sale ninguna, comprueba que el Wi-Fi esté encendido y reinicia el router.", "Elegir red", "panel:red"),
    new Guia(@"bluetooth|emparejar|auricular|cascos|mando", "Enciende el aparato en modo de emparejar, abre Bluetooth y pulsa «Agregar dispositivo».", "Abrir Bluetooth", "ms-settings:bluetooth"),
    new Guia(@"sonido|volumen|altavoz|no se (oye|escucha)|audio", "Comprueba que no esté en silencio y que el altavoz elegido sea el que usas.", "Abrir Sonido", "ms-settings:sound"),
    new Guia(@"microfono|\bmicro\b|no me oyen", "Las aplicaciones necesitan permiso para usar el micrófono. Comprueba que esté permitido y elegido.", "Permisos del micrófono", "ms-settings:privacy-microphone"),
    new Guia(@"camara|webcam", "Comprueba que las aplicaciones tengan permiso para usar la cámara.", "Permisos de la cámara", "ms-settings:privacy-webcam"),
    new Guia(@"impresora|imprimir|escaner", "Enciende la impresora, conéctala y pulsa «Agregar dispositivo».", "Abrir Impresoras", "ms-settings:printers"),
    new Guia(@"actualiza", "Windows busca y pone las actualizaciones desde aquí.", "Abrir Actualizaciones", "ms-settings:windowsupdate"),
    new Guia(@"contrasena|\bpin\b|\bcuenta\b|clave de (inicio|sesion)", "La contraseña, el PIN y la huella se cambian en las opciones de inicio de sesión.", "Abrir opciones", "ms-settings:signinoptions"),
    new Guia(@"captura|recorte|foto de la pantalla", "Pulsa Windows + Mayús + S y marca la zona. La imagen queda copiada para pegarla.", "Recortar ahora", "ms-screenclip:"),
    new Guia(@"expuls|(sacar|quit|desenchuf|desconect).*(usb|pendrive|disco externo)", "Antes de sacarlo, pulsa su icono junto al reloj y elige expulsar. Si lo quitas mientras se está copiando algo, puedes perder archivos."),
    new Guia(@"\bvpn\b", "Una VPN es un servicio que cifra tu conexión y la hace pasar por otro equipo. Se usa sobre todo para conectarte al trabajo o en redes Wi-Fi públicas.", "Ajustes de VPN", "ms-settings:network-vpn"),
    new Guia(@"portapapeles|copiar|pegar|copiado","Ctrl + C copia y Ctrl + V pega. Con Windows + V ves lo que has copiado antes.", "Activar historial", "ms-settings:clipboard"),
    new Guia(@"(desinstal|quit|borr|elimin).*(programa|aplicacion|app|juego)", "Elige el programa de la lista y pulsa desinstalar.", "Ver mis programas", "pagina:10"),
    new Guia(@"lent[oa]|rapid|aceler|tarda|optimiz|rendimiento", "Puedo quitar anuncios, borrar temporales antiguos y adelantar el arranque. Se puede deshacer, salvo los temporales.", "Acelerar ahora", "hacer:acelerar"),
    new Guia(@"espacio|disco( duro)? (lleno)?|almacenamiento|limpiar|temporales", "Miro cuánto ocupa lo que sobra y, si quieres, lo borro.", "Mirar qué sobra", "hacer:temporales"),
    new Guia(@"arranca|al encender|inicio automatico|se abren? sol[oa]", "Te digo qué programas se abren al encender y quito los que quieras.", "Ver el arranque", "hacer:inicio"),
    new Guia(@"fondo|oscur|claro|color|\btema\b", "El fondo, el modo claro u oscuro y el color están en Configuración, en «Aspecto».", "Abrir Configuración", "pagina:9"),
    new Guia(@"brillo|resolucion|tamano de (la )?pantalla", "Están en Configuración, en «Pantalla y sonido».", "Abrir Configuración", "pagina:9"),
    new Guia(@"letra|texto.*(grande|pequen)|se ve (pequen|mal)|zoom|ampliar", "Puedes agrandar el texto o todo lo de la pantalla.", "Cambiar tamaño", "ms-settings:easeofaccess-display"),
    new Guia(@"lupa|no veo|vision|accesib|narrador", "Windows + tecla «más» abre la lupa; Windows + Esc la cierra.", "Opciones de la lupa", "ms-settings:easeofaccess-magnifier"),
    new Guia(@"raton|puntero|cursor", "La velocidad del puntero está en Configuración, en «Ratón».", "Abrir Configuración", "pagina:9"),
    new Guia(@"bateria|enchuf|cargador", "El ahorro de batería alarga la carga bajando el consumo.", "Abrir Batería", "ms-settings:batterysaver"),
    new Guia(@"idioma|teclado|la ene|simbolos", "El idioma de Windows y la distribución del teclado se cambian aquí.", "Abrir Idioma", "ms-settings:regionlanguage"),
    new Guia(@"\bhora\b|fecha|reloj", "Activa la hora automática para que se ajuste sola.", "Abrir Fecha y hora", "ms-settings:dateandtime"),
    new Guia(@"virus|antivirus|amenaza|seguridad|hacke", "Puedo mirar si el antivirus y el cortafuegos están encendidos y, si quieres, buscar virus.", "Ver si estoy protegido", "hacer:proteccion"),
    new Guia(@"colgad|no responde|congelad|cerrar (un |el )?programa|bloquead", "Pulsa Ctrl + Mayús + Esc, elige el programa que no responde y «Finalizar tarea».", "Abrir Administrador de tareas", "taskmgr.exe"),
    new Guia(@"papelera|recuperar|borre|borrado sin querer", "Lo borrado suele estar en la Papelera: clic derecho y «Restaurar».", "Abrir la Papelera", "shell:RecycleBinFolder"),
    new Guia(@"apagar|reiniciar|suspender|cerrar sesion", "Abre el menú (tecla Windows) y pulsa el botón de apagado, abajo a la derecha."),
    new Guia(@"atajos?|combinaciones de teclas", "Windows: menú · Windows + I: Configuración · Windows + E: archivos · Windows + D: escritorio · Alt + Tab: cambiar de ventana · Windows + V: copiado antes · Windows + Mayús + S: recorte."),
    new Guia(@"(quit|desinstal|volver|vuelv).*(horizon|barra de windows|como antes)", "Clic derecho en la barra → «Usar la barra de Windows». Para quitar Horizon PC del todo, pulsa «Desinstalar Horizon PC» abajo en su ventana: Windows queda como estaba.", "Abrir Horizon PC", "pagina:9"),
    new Guia(@"(personaliz|cambi|mover|mueve|coloc|configur|pon).*(\bbarra\b|islita|panel lateral)", "Puedes elegir dónde va la barra, el reloj, los iconos, el sitio de la islita y qué sale en cada panel.", "Personalizar", "pagina:11"),
    new Guia(@"descarga|donde (esta|se guarda)|\barchivo|documentos|\bfotos?\b|no encuentro", "Lo que bajas de Internet va a Descargas. También puedes escribir el nombre del archivo en el Explorador, en la caja de buscar de arriba.", "Abrir Descargas", "shell:Downloads"),
    new Guia(@"instalar|bajar (un )?(programa|aplicacion|juego)", "Lo más seguro es instalar desde Microsoft Store o desde la página oficial del programa.", "Abrir la Store", "ms-windows-store:"),
    new Guia(@"notificacion|avisos|no molestar|concentra", "Con «No molestar» no salen avisos mientras trabajas.", "Abrir Notificaciones", "ms-settings:notifications"),
    new Guia(@"segunda pantalla|dos pantallas|monitor|proyector|duplicar pantalla", "Pulsa Windows + P y elige duplicar o ampliar la pantalla.", "Opciones de pantalla", "ms-settings:display"),
    new Guia(@"\bzip\b|comprimir|descomprimir|\brar\b", "Clic derecho en el archivo → «Extraer todo». Para comprimir: clic derecho → «Comprimir en archivo ZIP»."),
    new Guia(@"\bpdf\b", "Para crear un PDF, imprime y elige «Microsoft Print to PDF». Para leerlo, ábrelo con Edge."),
    new Guia(@"renombrar|cambiar (el )?nombre|mover|carpeta nueva|crear (una )?carpeta", "En el Explorador: F2 cambia el nombre, Ctrl + Mayús + N crea una carpeta, y para mover arrastra o usa Ctrl + X y Ctrl + V.", "Abrir el Explorador", "explorer.exe"),
    new Guia(@"ventanas? (al lado|a la vez|juntas)|dividir|partir la pantalla", "Windows + flecha izquierda o derecha pone la ventana en media pantalla."),
    new Guia(@"juego|jugar|gaming|\bfps\b", "El modo juego libera recursos mientras juegas y lo deja todo igual al salir.", "Poner el modo juego", "hacer:jugar"),
  };

  public static string Llano(string s) {
    var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
    return new string(d.Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray());
  }

  // La guía que más palabras de la pregunta reconoce, o null. Las de dos condiciones pesan más.
  public static Guia Buscar(string pregunta) {
    var t = Llano(pregunta);
    return Guias.Select((g, i) => new { g, n = Regex.Matches(t, Idioma.Ingles ? Idioma.Guias[i] : g.Palabras).Count * (g.Palabras.Contains(").*(") ? 3 : 1) })
      .Where(x => x.n > 0).OrderByDescending(x => x.n).Select(x => x.g).FirstOrDefault();
  }
}
