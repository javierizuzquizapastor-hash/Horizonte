// El buscador de la configuración: encuentra cualquier ajuste con las palabras de cada uno y lleva hasta él.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

sealed class Hallazgo {
  public string Titulo, Donde, Glifo, Palabras = "";
  public int Pagina = -1;           // con página, se va a ella y se señala el título
  public Action<Ventana> Abrir;     // sin ella, se hace esto
}

static class Buscador {
  // página | lo que se lee en ella | otras formas de llamarlo. Una prueba comprueba que cada texto existe de verdad;
  // los que dependen del equipo o de estar instalado llevan «?» delante.
  static readonly string[] Ajustes = {
    "9|?Volumen|sonido altavoz ruido musica alto bajo", "9|?Brillo|luz pantalla oscura clara", "9|Apagar la pantalla si no se usa|minutos negro reposo", "9|Suspender el equipo si no se usa|dormir hibernar reposo",
    "9|Velocidad del puntero|raton cursor flecha rapido lento", "9|Fondo de pantalla|imagen foto escritorio wallpaper", "9|Elegir red Wi-Fi|internet conexion wifi red inalambrica",
    "9|Acelerar ahora|lento rapido optimizar mejorar rendimiento limpiar", "9|Desinstalar programas|quitar borrar eliminar aplicaciones", "9|Qué arranca con el equipo|inicio encender programas automaticos", "9|Antivirus|virus defender seguridad proteccion",
    "9|Revisar mi equipo|problemas diagnostico chequeo fallo", "9|Aspecto|color tema claro oscuro modo noche", "9|Energía|bateria ahorro potencia rendimiento",
    "10|Doble clic|raton velocidad", "10|Líneas que avanza la rueda|raton desplazar scroll", "10|Botón principal|raton zurdo izquierda derecha", "10|Espera antes de repetir una tecla|teclado repeticion", "10|Velocidad de repetición|teclado tecla",
    "10|Mostrar avisos de las aplicaciones|notificaciones avisos molestar", "10|Resolución|pantalla tamano pixeles nitidez", "10|Fecha y hora|reloj zona horaria", "10|Impresora predeterminada|imprimir", "10|Programas instalados|aplicaciones lista desinstalar", "10|Equipo|nombre version windows memoria procesador",
    "4|Modo de Windows|claro oscuro tema noche dia", "4|Color de acento de Windows|colores azul rojo verde", "4|Tamaño de iconos del escritorio|grandes pequenos", "4|Alineación de la barra de tareas|centro izquierda", "4|Menú contextual|clic derecho clasico", "4|Extensiones de archivo|pdf exe docx ver", "4|Archivos ocultos|ver mostrar", "4|Fondo de pantalla|imagen foto wallpaper", "4|Perfiles|exportar importar guardar aspecto",
    "2|Al jugar|juegos avisos transparencias gaming", "2|Mis juegos|steam epic anadir lista", "2|Cerrar al empezar a jugar|programas juegos", "2|Programas para jugar mejor|afterburner rivatuner fps fotogramas limite", "2|Gráfica|nvidia amd intel tarjeta", "2|Detectar juegos automáticamente|modo juego", "2|Guardar los últimos 30 segundos|grabar video clip partida captura",
    "3|Niveles de limpieza|anuncios sugerencias privacidad telemetria quitar", "3|Archivos temporales|espacio disco borrar basura", "3|Programas de inicio|arranque encender", "3|Aplicaciones preinstaladas|basura bloatware quitar",
    "5|Análisis rápido|virus analizar escanear", "5|Análisis completo|virus analizar escanear todo", "5|Historial de amenazas|virus encontrados",
    "1|Procesos|programas abiertos memoria procesador gasta", "1|Perfil de rendimiento|energia potencia ahorro", "1|Medición antes y después|comparar velocidad",
    "6|Modelo|inteligencia artificial descargar ia elegir", "6|Desinstalar IA|quitar inteligencia artificial", "6|?Apagar IA|desactivar inteligencia artificial",
    "4|Temas completos|aspecto colores conjunto estilo", "7|Tema|claro oscuro blanco negro", "7|Versión básica|normal completa menos cosas sencilla facil", "7|Animaciones|movimiento efectos", "7|Idioma|ingles espanol language english", "7|?La tecla Windows abre Horizon PC|inicio menu", "11|?Barra de Horizon PC en lugar de la barra de Windows|tareas abajo", "11|El reloj:|hora fecha segundos barra", "11|Botón de buscar|lupa barra", "11|También en las demás pantallas|barra monitor segunda", "11|Añadir esta web|pagina propia panel lateral movil", "9|Otro color…|acento personalizado propio elegir", "9|Cambiar el fondo al pasar de claro a oscuro|imagen noche dia", "15|Volver a los ajustes de serie|restablecer reiniciar fabrica",
    "8|Historial de cambios|deshacer volver atras restaurar", "8|Deshacer todo|restaurar original volver", "8|Restauración de Windows|punto restauracion",
    "11|Mostrar la islita|isla arriba hora controles", "11|Ver procesador, temperatura y memoria junto a la hora|datos cpu ram", "11|Panel lateral|islita derecha utilidades webs whatsapp tiktok", "11|Mostrar la pestaña en el borde|panel lateral quitar poner",
    "12|Figura|mascota sol luna nube", "12|Tamaño|mascota grande pequena", "12|Opacidad|mascota transparente", "12|Cómo se llama|mascota nombre asistente", "12|Tener la mascota en la pantalla|quitar poner asistente", "12|De qué te avisa|avisos consejos mascota molestar", "12|Contestar también en voz alta|voz hablar", "12|Tus rutinas|ordenes automaticas frases", "12|Botones rápidos|asistente", "12|Preguntarme siempre antes de cambiar algo|confirmar permiso",
    "12|No molestar|silencio horas presentacion callar noche", "15|Descansos|parar vista ojos pausa",
    "15|Luz cálida por la noche|noche azul ojos dormir filtro", "15|Claro de día y oscuro de noche|automatico horas tema", "15|Cambiar el fondo cada cierto rato|rotar carpeta fotos presentacion", "15|Pasar mis ajustes a otro equipo|exportar importar copia configuracion migrar", "15|Modo sencillo|facil grande mayores accesible letra",
    "15|La canción en la islita|musica sonando titulo", "7|Actualizaciones|actualizar horizonte version nueva avisar",
  };
  // Lo que sigue estando en Windows.
  static readonly string[] DeWindows = {
    "Configuración de Windows|ms-settings:|ajustes todo lo demas", "Bluetooth|ms-settings:bluetooth|auriculares conectar emparejar", "Actualizaciones de Windows|ms-settings:windowsupdate|actualizar update", "Impresoras y escáneres|ms-settings:printers|imprimir anadir", "Cuenta y contraseña|ms-settings:yourinfo|usuario clave pin perfil",
    "Varias pantallas|ms-settings:display|monitor segunda duplicar extender", "Letra más grande|ms-settings:easeofaccess-display|texto tamano vista ver", "Filtros de color|ms-settings:easeofaccess-colorfilter|daltonismo daltonico gris", "Contraste alto|ms-settings:easeofaccess-highcontrast|ver vista accesibilidad", "Subtítulos|ms-settings:easeofaccess-closedcaptioning|sordo oir",
    "Aplicaciones predeterminadas|ms-settings:defaultapps|navegador abrir con pdf", "Teclado e idiomas|ms-settings:regionlanguage|distribucion ingles espanol", "VPN|ms-settings:network-vpn|red privada", "Almacenamiento|ms-settings:storagesense|disco espacio", "Privacidad de Windows|ms-settings:privacy|permisos datos", "Activación de Windows|ms-settings:activation|licencia clave",
  };

  static List<Hallazgo> todo;
  public static List<Hallazgo> Todo {
    get {
      if (todo != null) return todo;
      todo = Ajustes.Select(a => a.Split('|')).Select(a => new Hallazgo { Pagina = int.Parse(a[0]), Titulo = a[1].TrimStart('?'), Palabras = a[2], Donde = Ventana.Secciones[int.Parse(a[0])], Glifo = "\uE713" }).ToList();
      foreach (var u in Caja.Todas) { var x = u; todo.Add(new Hallazgo { Titulo = u.Nombre, Palabras = u.Palabras + " " + u.Para, Donde = "Utilidad", Glifo = u.Glifo, Abrir = v => Caja.Abrir(x.Id, v) }); }
      foreach (var a in Atajos.Todos) { var x = a; todo.Add(new Hallazgo { Titulo = a.Nombre, Palabras = "atajo teclado teclas", Donde = "Atajo de teclado", Glifo = "\uE765", Abrir = v => { v.Mostrar(); v.Ir(Ventana.PaginaDeAtajos); v.Senalar(x.Nombre); } }); }
      foreach (var w in DeWindows.Select(w => w.Split('|'))) { var x = w; todo.Add(new Hallazgo { Titulo = w[0], Palabras = w[2], Donde = "Windows", Glifo = "\uE774", Abrir = v => Lanzador.Uri(x[1]) }); }
      // Lo que sabe hacer el asistente también se encuentra aquí. Las que necesitan un dato se quedan fuera.
      foreach (var a in Acciones.Todas.Where(a => a.Grupo != "Día a día" && (a.Regla != null || a.Frases.Length > 0) && (a.Regla ?? "").IndexOf("?<x>", StringComparison.Ordinal) < 0 && !Mudas.Contains(a.Id))) {
        var x = a;
        todo.Add(new Hallazgo { Titulo = a.Nombre, Palabras = String.Join(" ", a.Frases), Donde = "Hacerlo ahora", Glifo = "\uE945", Abrir = v => { v.AbrirAsistente(); Cerebro.Cumplir("hacer:" + x.Id, v); } });
      }
      return todo;
    }
  }
  public static List<Hallazgo> Obligados() { return Todo.Where(h => h.Pagina >= 0 && Ajustes.Any(a => a.StartsWith(h.Pagina + "|" + h.Titulo + "|", StringComparison.Ordinal))).ToList(); }
  static readonly string[] Mudas = { "hola", "gracias", "quien", "ayuda", "privacidad", "olvida", "deshacer" };

  // Cada palabra escrita tiene que ser el comienzo de alguna suya. Primero lo que lo lleva en el título.
  public static List<Hallazgo> Buscar(string texto, int tope = 14) {
    var palabras = Partes(texto).Where(p => p.Length > 1 && !Relleno.Contains(p)).ToArray();
    if (palabras.Length == 0) return new List<Hallazgo>();
    return Todo.Select(h => {
      var t = Partes(h.Titulo); var otras = Partes(h.Palabras);
      int puntos = 0;
      foreach (var p in palabras) {
        if (t.Any(x => x == p)) puntos += 5;
        else if (t.Any(x => Cuadra(x, p))) puntos += 4;
        else if (otras.Any(x => Cuadra(x, p))) puntos += 2;
        else return Tuple.Create(0, h);
      }
      if (t.Length > 0 && Cuadra(t[0], palabras[0])) puntos++;
      return Tuple.Create(puntos * 2 + (h.Pagina >= 0 ? 1 : 0), h);
    }).Where(x => x.Item1 > 0).OrderByDescending(x => x.Item1).GroupBy(x => Ayuda.Llano(x.Item2.Titulo)).Select(g => g.First().Item2).Take(tope).ToList();
  }
  static readonly HashSet<string> Relleno = new HashSet<string>("de la el los las un una en con para por que mi mis se al del como quiero poner cambiar quitar".Split(' '));
  static string[] Partes(string s) { return System.Text.RegularExpressions.Regex.Split(Ayuda.Llano(s ?? ""), @"[^\w]+").Where(x => x.Length > 0).ToArray(); }
  // «ventanas» y «ventana» son lo mismo.
  static bool Cuadra(string suya, string mia) { return suya.StartsWith(mia, StringComparison.Ordinal) || mia.Length > 4 && mia.EndsWith("s", StringComparison.Ordinal) && suya.StartsWith(mia.TrimEnd('s'), StringComparison.Ordinal); }

  public static void Abrir(Hallazgo h, Ventana v) {
    if (h.Abrir != null) { h.Abrir(v); return; }
    v.Mostrar();
    v.Ir(h.Pagina);
    v.Senalar(h.Titulo);
  }
}

partial class Ventana {
  public readonly TextBox Buscar_ = new TextBox { Margin = new Thickness(0, 0, 8, 12) };

  // La caja va arriba del menú y los resultados ocupan la página mientras haya algo escrito.
  void PonerBuscador() {
    var caja = new Grid();
    if (Buscar_.Parent != null) ((Grid)Buscar_.Parent).Children.Clear();
    caja.Children.Add(Buscar_);
    var pista = new TextBlock { Text = T("Buscar un ajuste"), IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(11, 7, 0, 0), Visibility = Buscar_.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed };
    pista.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    caja.Children.Add(pista);
    AutomationProperties.SetName(Buscar_, "Buscar un ajuste");
    Buscar_.TextChanged += (s, e) => { pista.Visibility = Buscar_.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; };
    lateral.Children.Add(caja);
  }
  void IniciarBuscador() {
    Buscar_.TextChanged += (s, e) => Intentar(() => { if (Buscar_.Text.Trim().Length == 0) Ir(Actual); else Resultados(); });
    PreviewKeyDown += (s, e) => {
      if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { Buscar_.Focus(); Buscar_.SelectAll(); e.Handled = true; }
      else if (e.Key == Key.Escape && Buscar_.Text.Length > 0) { Buscar_.Clear(); e.Handled = true; }
      else if (e.Key == Key.Enter && Buscar_.IsKeyboardFocused) { var l = Buscador.Buscar(Buscar_.Text); if (l.Count > 0) Elegir_(l[0]); e.Handled = true; }
      else if (e.Key == Key.Down && Buscar_.IsKeyboardFocused) { pagina.MoveFocus(new TraversalRequest(FocusNavigationDirection.First)); e.Handled = true; }
    };
  }
  void Elegir_(Hallazgo h) { Intentar(() => { Buscar_.Clear(); Buscador.Abrir(h, this); }); }
  void Resultados() {
    alMedir = null;
    pagina = new StackPanel { Margin = new Thickness(24, 18, 18, 8), MaxWidth = 680 };
    Titulo("Resultados", 26);
    var l = Buscador.Buscar(Buscar_.Text);
    foreach (var h in l) {
      var x = h;
      var fila = new DockPanel();
      var g = Estilo.Glifo(h.Glifo, 18); g.Width = 32; fila.Children.Add(g);
      var letras = new StackPanel();
      letras.Children.Add(new TextBlock { Text = h.Titulo, TextWrapping = TextWrapping.Wrap });
      var donde = new TextBlock { Text = h.Donde, FontSize = 12 };
      donde.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
      letras.Children.Add(donde);
      fila.Children.Add(letras);
      var b = new Button { Content = fila, HorizontalContentAlignment = HorizontalAlignment.Left, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(12, 8, 12, 8), Style = Estilo.De("Plano") };
      AutomationProperties.SetName(b, h.Titulo + ", " + h.Donde);
      b.Click += (s, e) => Elegir_(x);
      pagina.Children.Add(b);
    }
    if (l.Count == 0) Texto("No encuentro nada con «" + Buscar_.Text.Trim() + "». Prueba con otra palabra o pregúntaselo al asistente.");
    var pregunta = Buscar_.Text.Trim();
    Boton(Fila(), "Preguntar al asistente", () => { Buscar_.Clear(); AbrirAsistente(pregunta); });
    visor.Content = pagina;
    visor.ScrollToTop();
  }

  static IEnumerable<FrameworkElement> Trozos_(DependencyObject d) {
    foreach (var o in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>()) {
      var f = o as FrameworkElement;
      if (f != null) yield return f;
      foreach (var x in Trozos_(o)) yield return x;
    }
  }
  static bool Lleva(FrameworkElement f, string titulo) {
    var t = f as TextBlock; var c = f as ContentControl;
    var suyo = t != null ? t.Text : c != null ? c.Content as string : null;
    return suyo != null && (suyo == titulo || suyo == T(titulo) || suyo.StartsWith(titulo + " (", StringComparison.Ordinal) || suyo.StartsWith(titulo + ": ", StringComparison.Ordinal) || AutomationProperties.GetName(f) == titulo);
  }
  public FrameworkElement Encontrar(string titulo) { return Trozos_(pagina).FirstOrDefault(f => Lleva(f, titulo)); }
  // Lo deja a la vista y lo ilumina un momento.
  public void Senalar(string titulo) {
    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => Intentar(() => {
      var f = Encontrar(titulo);
      if (f == null) return;
      f.BringIntoView(new Rect(0, -60, Math.Max(1, f.ActualWidth), f.ActualHeight + 160));
      var t = f as TextBlock ?? (f as ContentControl == null ? null : ((ContentControl)f).Content as TextBlock);
      var color = ((SolidColorBrush)Application.Current.Resources["Acento"]).Color;
      var luz = new SolidColorBrush(Color.FromArgb(90, color.R, color.G, color.B));
      if (t != null) t.Background = luz; else ((Control)f).Background = luz;
      var fin = new ColorAnimation(Color.FromArgb(0, color.R, color.G, color.B), TimeSpan.FromMilliseconds(1200)) { BeginTime = TimeSpan.FromMilliseconds(1400) };
      fin.Completed += (s, e) => { if (t != null) t.ClearValue(TextBlock.BackgroundProperty); else f.ClearValue(Control.BackgroundProperty); };
      luz.BeginAnimation(SolidColorBrush.ColorProperty, fin);
    })));
  }
}
