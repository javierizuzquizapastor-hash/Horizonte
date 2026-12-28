// La caja de utilidades. Cada una se escribe una sola vez y se puede abrir en el panel lateral, en su ventana, con un
// atajo, desde el buscador o pidiéndosela al asistente. Cerrada no gasta nada.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

sealed class Utilidad {
  public string Id, Nombre, Glifo, Grupo, Para, Palabras = "";   // Para: qué hace, en una frase. Palabras: otras formas de buscarla.
  public bool Ancha;                   // no cabe en el panel lateral: solo en su ventana
  public Action<Panel, Ventana> Poner;
  public Action<Ventana> Hacer;        // las que no enseñan nada: se hacen y ya
}

static partial class Caja {
  static Utilidad U(string id, string nombre, string glifo, string grupo, string para, string palabras, Action<Panel, Ventana> poner, bool ancha = false) {
    return new Utilidad { Id = id, Nombre = nombre, Glifo = glifo, Grupo = grupo, Para = para, Palabras = palabras, Poner = poner, Ancha = ancha };
  }
  public static readonly string[] Grupos = { "Cada día", "Textos y voz", "Archivos", "Tu equipo", "Seguridad" };
  // Las que se enseñan en la versión básica.
  public static readonly string[] Basicas = { "calculadora", "avisos", "nota", "captura", "traductor", "mapa", "movil", "fallo" };
  static Utilidad[] todas;
  public static Utilidad[] Todas { get { return todas ?? (todas = Lista()); } }
  public static Utilidad De(string id) { return Todas.FirstOrDefault(u => u.Id == id); }
  public static Utilidad Buscar(string texto) {
    var t = Ayuda.Llano(texto).Trim();
    return Todas.FirstOrDefault(u => Ayuda.Llano(u.Nombre) == t) ?? (t.Length < 4 ? null : Todas.FirstOrDefault(u => Ayuda.Llano(u.Nombre + " " + u.Palabras).Contains(t)));
  }
  static Utilidad H(string id, string nombre, string glifo, string para, string palabras, Action<Ventana> hacer) {
    return new Utilidad { Id = id, Nombre = nombre, Glifo = glifo, Grupo = "Cada día", Para = para, Palabras = palabras, Hacer = hacer, Poner = (en, v) => Ui.Boton(en, nombre, () => hacer(v)) };
  }
  static Utilidad[] Lista() {
    return new[] {
      U("calculadora", "Calculadora", "\uE8EF", "Cada día", "Cuentas rápidas con el teclado o el ratón.", "sumar restar multiplicar cuenta", Calculadora),
      U("avisos", "Alarmas y temporizadores", "\uEA8F", "Cada día", "Que te avise a una hora o dentro de un rato.", "despertador recordatorio", (en, v) => { Ui.Rotulo(en, "Alarmas y temporizadores"); ListaDeAvisos.Poner(en); }),
      U("nota", "Notas", "\uE70B", "Cada día", "Apunta lo que quieras; se guarda solo.", "apuntar bloc escribir", (en, v) => Notas.Vista(en)),
      U("tareas", "Tareas", "\uE73A", "Cada día", "Lista de cosas por hacer, con fecha si quieres.", "pendientes deberes lista", Tareas.Vista),
      U("portapapeles", "Lo que has copiado", "\uE8C8", "Cada día", "Recupera textos e imágenes que copiaste antes.", "portapapeles historial copiar pegar", Portapapeles.Vista),
      U("estante", "Archivos a mano", "\uE8F4", "Cada día", "Deja aquí archivos un momento y arrástralos a donde quieras.", "estante soltar arrastrar bandeja", Estante.Vista),
      U("conversor", "Conversor de medidas", "\uE8AB", "Cada día", "Kilómetros, kilos, grados, gigas y más.", "convertir unidades millas libras pulgadas temperatura", Medidas.Vista),
      U("cronometro", "Cronómetro", "\uE916", "Cada día", "Mide un tiempo.", "contar tiempo", Cronometro),
      U("musica", "Música y vídeo", "\uE8D6", "Cada día", "Pausa y cambia de canción sin buscar la ventana.", "cancion spotify pausar", (en, v) => { Ui.Rotulo(en, "Música y vídeo"); Ui.Musica(en); }),
      U("volumen", "Volumen por programa", "\uE995", "Cada día", "Baja un programa sin bajar los demás.", "mezclador sonido altavoz", Audio.Mezclador),
      U("ventanas", "Colocar ventanas", "\uE8A0", "Cada día", "Zonas al arrastrar y conjuntos de ventanas guardados.", "zonas dividir pantalla conjuntos espacios", Mover.Vista),
      H("captura", "Captura de pantalla", "\uE722", "Recorta una zona de la pantalla.", "recorte foto pantallazo", v => Lanzador.Uri("ms-screenclip:")),
      H("color", "Coger un color", "\uEF3C", "Copia el color exacto de cualquier punto.", "cuentagotas hexadecimal", Recorte.Color),
      H("regla", "Regla", "\uED5E", "Mide en píxeles lo que ves.", "medir pixeles distancia", Recorte.Medir),
      H("lupa", "Lupa", "\uE8A3", "Amplía la pantalla entera.", "aumentar grande ver mejor", v => Lanzador.Uri(Entorno.Sistema("magnify.exe"))),

      U("traductor", "Traductor", "\uE774", "Textos y voz", "Traduce sin mandar nada a internet.", "traducir ingles idioma translate", Textos.Traductor),
      U("transcriptor", "Transcriptor", "\uE720", "Textos y voz", "Pasa a texto un audio o lo que dictes.", "transcribir audio dictar voz a texto grabacion", Textos.Transcriptor),
      U("textos", "Resumir y preguntar", "\uE8A5", "Textos y voz", "Resume un documento, pregunta sobre él o revisa si es un engaño.", "documento pdf resumen estafa corregir reescribir", Textos.Documento),
      U("leer-alto", "Leer en voz alta", "\uE767", "Textos y voz", "Escucha un texto o un documento.", "escuchar voz lector", Textos.LeerEnAlto),

      U("mapa", "Mapa del disco", "\uEDA2", "Archivos", "Ve de un vistazo qué carpetas ocupan más.", "espacio lleno ocupa grande", Archivos.Mapa, true),
      U("repetidos", "Archivos repetidos", "\uE8C8", "Archivos", "Encuentra copias iguales para quedarte con una.", "duplicados copias", Archivos.VistaRepetidos, true),
      U("ordenar", "Ordenar una carpeta", "\uE8CB", "Archivos", "Reparte Descargas por tipos. Se puede deshacer.", "organizar descargas limpiar", Archivos.Ordenar, true),
      U("renombrar", "Cambiar muchos nombres", "\uE8AC", "Archivos", "Renombra muchos archivos de una vez y ve antes cómo quedan.", "renombrar lote", Archivos.Renombrar, true),
      U("comprimir", "Encoger una carpeta", "\uE73F", "Archivos", "Ocupa menos y se abre igual que siempre.", "compactar comprimir juegos espacio", Archivos.VistaComprimir),
      U("destruir", "Borrar para siempre", "\uE74D", "Archivos", "Borra un archivo sin dejar que se recupere.", "borrado seguro triturar", Archivos.VistaDestruir),
      U("restos", "Restos de programas", "\uE74C", "Archivos", "Carpetas que dejaron programas ya quitados.", "desinstalar sobras basura", Archivos.VistaRestos, true),
      U("copias", "Copia de seguridad", "\uE896", "Archivos", "Guarda tus carpetas en un USB o disco externo.", "backup respaldo guardar usb", Vigia.VistaCopias),

      U("historial", "Cómo ha ido tu equipo", "\uE9D9", "Tu equipo", "Procesador, memoria y temperatura a lo largo del día.", "grafica temperatura rendimiento semana", Historial.Vista, true),
      U("prueba", "Prueba rápida", "\uEC4A", "Tu equipo", "Mide la velocidad y te compara contigo mismo.", "benchmark velocidad rendimiento test", Prueba.Vista),
      U("encendido", "Al encender", "\uE7E8", "Tu equipo", "Cuánto tarda en quedarse listo y qué lo retrasa.", "arranque inicio lento tarda", Encendido.Vista),
      U("controladores", "Controladores", "\uE964", "Tu equipo", "Qué versión tienes y dónde está la nueva.", "drivers grafica nvidia amd intel", Equipo_.Controladores, true),
      U("ampliar", "Qué se puede ampliar", "\uE950", "Tu equipo", "Memoria y disco: qué hay y qué cabe.", "ram ranuras ssd componentes comprar", Equipo_.Ampliacion, true),
      U("discos", "Salud de los discos", "\uEDA2", "Tu equipo", "Si algún disco avisa de avería o está gastado.", "smart ssd averia vida", Equipo_.Discos),
      U("bateria", "Salud de la batería", "\uE83F", "Tu equipo", "Cuánto conserva de lo que cargaba nueva.", "desgaste carga portatil", Equipo_.VistaBateria),
      U("guia", "Guía de tu equipo", "\uE82D", "Tu equipo", "Teclas de encendido y programas de tu marca.", "bios uefi usb arrancar fabricante", Equipo_.Guia),
      U("conexion", "Probar la conexión", "\uEC05", "Tu equipo", "Si internet va bien para jugar o hacer llamadas.", "ping lag internet red wifi lento", Conexion.Vista),
      U("wifi", "Mejorar el Wi-Fi", "\uE701", "Tu equipo", "Que responda antes y vaya por la mejor banda y canal.", "wifi lento optimizar inalambrica senal router tirones", Inalambrica.Vista),
      U("mando", "Mando", "\uE7FC", "Tu equipo", "Comprueba botones, palancas y batería.", "xbox joystick palanca deriva", Mando.Vista),
      U("partidas", "Horas jugadas", "\uE916", "Tu equipo", "Cuánto has jugado y cómo fue cada juego.", "tiempo juego estadisticas", Partidas.Vista),

      new Utilidad { Id = "sofa", Nombre = "Modo sofá", Glifo = "\uE7F4", Grupo = "Tu equipo", Para = "Tus juegos en grande, para el mando o la tele.", Palabras = "jugar mando tele grande biblioteca", Hacer = VentanaSofa.Abrir, Poner = (en, v) => Ui.Boton(en, "Abrir", () => VentanaSofa.Abrir(v)) },
      U("primeros", "Primeros pasos", "\uE82D", "Tu equipo", "Déjalo a tu gusto en un momento.", "empezar tutorial guia ayuda bienvenida", Primeros),
      U("recomendados", "Programas recomendados", "\uE896", "Tu equipo", "Buenos, gratis y de su fuente oficial.", "instalar aplicaciones descargar mejores", Recomendados.Vista, true),
      U("movil", "Pasar cosas al móvil", "\uE8EA", "Archivos", "Envía y recibe archivos por tu wifi, sin cables ni cuentas.", "telefono qr wifi enviar compartir android iphone scrcpy", Telefono.Vista),
      U("fallo", "Contar un fallo", "\uEBE8", "Tu equipo", "Prepara un informe sin datos personales para enviarlo.", "error problema informe bug ayuda", InformeFallo),

      U("permisos", "Cámara, micrófono y ubicación", "\uE722", "Seguridad", "Quién los usa ahora y quién los usó.", "privacidad espiar webcam", Vigia.VistaPermisos),
      U("conexiones", "Quién está usando internet", "\uE968", "Seguridad", "Los programas conectados en este momento.", "red conexiones trafico", Vigia.VistaConexiones, true),
      U("extensiones", "Extensiones del navegador", "\uEA86", "Seguridad", "Qué puede ver cada una.", "chrome edge complementos", Vigia.VistaExtensiones, true),
      U("proteger", "Protección extra", "\uE83D", "Seguridad", "Cifrar el disco y proteger tus documentos.", "bitlocker ransomware secuestro cifrado", Vigia.Proteger),
    };
  }
  static void Calculadora(Panel en, Ventana v) {
    Ui.Rotulo(en, "Calculadora");
    var caja = new TextBox { MaxLength = 60, FontSize = 18, HorizontalContentAlignment = HorizontalAlignment.Right };
    AutomationProperties.SetName(caja, "Cuenta");
    var total = new TextBlock { FontSize = 22, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 6), Text = " " };
    caja.TextChanged += (s, e) => total.Text = VentanaLanzador.Calcular(caja.Text) ?? " ";
    en.Children.Add(caja);
    en.Children.Add(total);
    var teclas = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 };
    foreach (var t in new[] { "7", "8", "9", "÷", "4", "5", "6", "x", "1", "2", "3", "-", "0", ",", "=", "+", "(", ")", "⌫", "C" }) {
      var tecla = t;
      var b = Ui.Boton(teclas, t, () => {
        if (tecla == "C") caja.Text = "";
        else if (tecla == "⌫") { if (caja.Text.Length > 0) caja.Text = caja.Text.Remove(caja.Text.Length - 1); }
        else if (tecla == "=") caja.Text = VentanaLanzador.Calcular(caja.Text) ?? caja.Text;
        else caja.Text += tecla == "÷" ? "/" : tecla;
        caja.CaretIndex = caja.Text.Length;
      });
      AutomationProperties.SetName(b, tecla == "⌫" ? "Borrar" : tecla == "C" ? "Borrar todo" : tecla);
    }
    en.Children.Add(teclas);
  }
  static readonly System.Diagnostics.Stopwatch crono = new System.Diagnostics.Stopwatch();   // sigue contando aunque se cierre
  static void Cronometro(Panel en, Ventana v) {
    Ui.Rotulo(en, "Cronómetro");
    var cifra = new TextBlock { FontSize = 26, Margin = new Thickness(0, 0, 0, 6) };
    Action pintar = () => cifra.Text = crono.Elapsed.ToString(crono.Elapsed.TotalHours >= 1 ? @"h\:mm\:ss" : @"mm\:ss\.f");
    pintar();
    en.Children.Add(cifra);
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
    reloj.Tick += (s, e) => pintar();
    cifra.Loaded += (s, e) => reloj.Start();
    cifra.Unloaded += (s, e) => reloj.Stop();
    var fila = new WrapPanel();
    Ui.Boton(fila, "Empezar o parar", () => { if (crono.IsRunning) crono.Stop(); else crono.Start(); });
    Ui.Boton(fila, "A cero", () => { crono.Reset(); pintar(); });
    en.Children.Add(fila);
  }

  static readonly Dictionary<string, VentanaUtil> abiertas = new Dictionary<string, VentanaUtil>();
  public static IntPtr Antes;   // la ventana que había delante al abrir con un atajo, para devolverle el sitio
  public static bool Cerrar(string id) { VentanaUtil w; if (!abiertas.TryGetValue(id, out w)) return false; w.Close(); return true; }
  public static void Reabrir(string id, Ventana v) { Cerrar(id); Abrir(id, v); }
  public static void Abrir(string id, Ventana v) {
    VentanaUtil w;
    if (abiertas.TryGetValue(id, out w)) { w.Activate(); return; }
    var u = De(id);
    if (u == null) throw new InvalidOperationException("No conozco esa utilidad.");
    if (u.Hacer != null) { u.Hacer(v); return; }
    w = new VentanaUtil(u, v);
    abiertas[id] = w;
    w.Closed += (s, e) => abiertas.Remove(id);
    w.Show();
    w.Activate();
  }
  // Otra pulsación del mismo atajo la cierra.
  public static void Alternar(string id, Ventana v) {
    VentanaUtil w;
    if (abiertas.TryGetValue(id, out w) && w.IsActive) { w.Close(); return; }
    Antes = BarraWindows.GetForegroundWindow();
    Abrir(id, v);
  }
}

// Una utilidad en su propia ventana, con el mismo aspecto que las islitas. Se mueve por arriba y se cierra con Esc.
class VentanaUtil : Window {
  public readonly StackPanel Cuerpo = new StackPanel { Margin = new Thickness(18, 0, 18, 14) };
  public VentanaUtil(Utilidad u, Ventana v) {
    Title = u.Nombre;
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = true;
    AllowsTransparency = true; Background = Brushes.Transparent;
    var area = Lugar.Area(Lugar.Actual);
    Width = u.Ancha ? Math.Min(760, area.Width - 40) : 360; SizeToContent = SizeToContent.Height; MaxHeight = area.Height - 40;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    var cabeza = new DockPanel { Background = Brushes.Transparent, Margin = new Thickness(18, 10, 8, 4) };
    var cerrar = Ui.Icono(cabeza, "\uE711", "Cerrar", Close);
    cerrar.Style = Estilo.De("Plano"); cerrar.Margin = new Thickness(0);
    DockPanel.SetDock(cerrar, Dock.Right);
    var fila = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    fila.Children.Add(Estilo.Glifo(u.Glifo));
    fila.Children.Add(new TextBlock { Text = u.Nombre, FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
    cabeza.Children.Add(fila);
    cabeza.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    var todo = new DockPanel();
    DockPanel.SetDock(cabeza, Dock.Top);
    todo.Children.Add(cabeza);
    todo.Children.Add(new ScrollViewer { Content = Cuerpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    var fondo = new Border { Child = todo, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
    fondo.SetResourceReference(Border.BackgroundProperty, "Panel");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = fondo;
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    Ui.Intentar(() => u.Poner(Cuerpo, v));
    // El título ya está arriba: el rótulo que las utilidades ponen para el panel lateral sobra aquí.
    var primero = Cuerpo.Children.Count > 0 ? Cuerpo.Children[0] as TextBlock : null;
    if (primero != null && primero.Text == u.Nombre) Cuerpo.Children.RemoveAt(0);
    Loaded += (s, e) => {
      Left = area.Left + (area.Width - ActualWidth) / 2; Top = area.Top + Math.Max(10, (area.Height - ActualHeight) / 2.6);
      Estilo.Aparecer(fondo, 0, 12);
    };
    // Al crecer con resultados no se sale por abajo.
    SizeChanged += (s, e) => { if (IsLoaded && Top + ActualHeight > area.Bottom - 6) Top = Math.Max(area.Top + 6, area.Bottom - 6 - ActualHeight); };
  }
}

static partial class Piezas {
  // Un trabajo largo sin parar la ventana: el botón se apaga, se dice cómo va y el resultado se pinta al acabar.
  public static Button Tarea<T>(Panel en, string texto, TextBlock estado, Func<Action<string>, T> trabajo, Action<T> despues) {
    Button b = null;
    b = Ui.Boton(en, texto, () => Correr(b, estado, trabajo, despues));
    return b;
  }
  public static async void Correr<T>(Button b, TextBlock estado, Func<Action<string>, T> trabajo, Action<T> despues) {
    if (b != null) b.IsEnabled = false;
    estado.Text = "Un momento…";
    var hilo = estado.Dispatcher;
    Action<string> decir = s => hilo.BeginInvoke(new Action(() => estado.Text = s));
    try {
      var r = await Task.Run(() => trabajo(decir));
      await hilo.BeginInvoke(DispatcherPriority.Background, new Action(() => estado.Text = ""));
      despues(r);
    } catch (Exception ex) { Registro.Anotar(ex.ToString()); estado.Text = ex.Message; }
    if (b != null) b.IsEnabled = true;
  }
  public static TextBox Area(Panel en, string nombre, string pista, double alto = 90) {
    var caja = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = alto, MaxHeight = Math.Max(alto, 220), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = 20000 };
    AutomationProperties.SetName(caja, nombre);
    Ui.Pista(en, caja, pista);
    return caja;
  }
  public static ComboBox Lista(Panel en, string nombre, IEnumerable<string> cosas, int elegida, Action<int> alElegir) {
    var c = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
    foreach (var x in cosas) c.Items.Add(Estilo.T(x));
    c.SelectedIndex = elegida;
    c.SelectionChanged += (s, e) => Ui.Intentar(() => alElegir(c.SelectedIndex));
    AutomationProperties.SetName(c, nombre);
    en.Children.Add(c);
    return c;
  }
  // Una línea con texto y botones a la derecha: la base de casi todas las listas.
  public static DockPanel Renglon(Panel en, string titulo, string detalle, params Tuple<string, string, Action>[] botones) {
    var d = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
    foreach (var x in botones.Reverse()) {
      var hueco = new StackPanel();
      var b = Ui.Icono(hueco, x.Item1, x.Item2, x.Item3);
      b.Style = Estilo.De("Plano"); b.Margin = new Thickness(0); b.MinWidth = 34;
      hueco.Children.Remove(b);
      DockPanel.SetDock(b, Dock.Right);
      d.Children.Add(b);
    }
    var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
    t.Children.Add(new TextBlock { Text = titulo, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = titulo });
    if (!String.IsNullOrEmpty(detalle)) {
      var s = new TextBlock { Text = detalle, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, MaxHeight = 32, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = detalle };
      s.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
      t.Children.Add(s);
    }
    d.Children.Add(t);
    en.Children.Add(d);
    return d;
  }
  public static Tuple<string, string, Action> Acc(string glifo, string nombre, Action a) { return Tuple.Create(glifo, nombre, a); }
  public static bool Seguro(string pregunta) { return MessageBox.Show(pregunta, "Horizon PC", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes; }
  public static string Carpeta(string de = null) {
    using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = de ?? "" }) return d.ShowDialog() == System.Windows.Forms.DialogResult.OK ? d.SelectedPath : null;
  }
  public static void Copiar(object s) {
    // Otro programa puede tener el portapapeles cogido un instante.
    for (int i = 0; ; i++) try { Clipboard.SetDataObject(s, true); return; } catch (System.Runtime.InteropServices.COMException) { if (i > 8) throw; System.Threading.Thread.Sleep(40); }
  }
}
