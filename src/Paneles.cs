// Los paneles propios de la barra: red, sonido, calendario y energía. Sustituyen a los de Windows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Security;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// Texto que se ve pero que los lectores de pantalla no cuentan aparte (la caja ya lo dice).
sealed class SoloVista : TextBlock {
  protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() { return null; }
}

// Piezas comunes: todo control nace con su nombre accesible y con los errores a la vista.
static class Ui {
  public static void Intentar(Action a) {
    try { a(); } catch (Exception ex) { Fallo(ex); }
  }
  // Un aviso a la vez: con uno abierto, los demás solo se apuntan.
  static bool avisando;
  public static void Fallo(Exception ex) {
    Registro.Anotar(ex.ToString());
    if (avisando) return;
    avisando = true;
    try { MessageBox.Show(ex.Message, "Horizon PC"); } finally { avisando = false; }
  }
  // Lo que falla solo (temporizadores) puede repetirse cada segundo: el mismo fallo se cuenta una vez por minuto.
  static string ultimo;
  static DateTime cuando;
  public static bool Repetido(string mensaje, DateTime ahora) {
    if (mensaje == ultimo && (ahora - cuando).TotalMinutes < 1) return true;
    ultimo = mensaje; cuando = ahora;
    return false;
  }
  public static TextBlock Rotulo(Panel en, string texto) {
    var t = new TextBlock { Text = texto, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 6), TextWrapping = TextWrapping.Wrap };
    en.Children.Add(t);
    return t;
  }
  public static TextBlock Texto(Panel en, string texto) {
    var t = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    t.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    en.Children.Add(t);
    return t;
  }
  public static Button Boton(Panel en, string texto, Action a) {
    var b = new Button { Content = texto, Margin = new Thickness(0, 0, 6, 6) };
    b.Click += (s, e) => Intentar(a);
    en.Children.Add(b);
    return b;
  }
  // Lo mismo, con una crucecita arriba a la derecha para quitarlo sin elegir nada.
  public static Grid ConCruz(UIElement dentro, Action cerrar) {
    var g = new Grid();
    g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
    g.Children.Add(dentro);
    var x = Icono(g, "\uE711", "Cerrar", cerrar);
    x.Style = Estilo.De("Plano");
    x.MinWidth = x.MinHeight = 28; x.Padding = new Thickness(6); x.Margin = new Thickness(4, -4, 0, 0); x.VerticalAlignment = VerticalAlignment.Top;
    ((TextBlock)x.Content).FontSize = 11;
    Grid.SetColumn(x, 1);
    return g;
  }
  public static Button Icono(Panel en, string glifo, string nombre, Action a) {
    var b = Boton(en, "", a);
    b.Content = Estilo.Glifo(glifo);
    b.MinWidth = 40; b.Padding = new Thickness(8, 4, 8, 4); b.ToolTip = nombre;
    AutomationProperties.SetName(b, nombre);
    return b;
  }
  public static CheckBox Interruptor(Panel en, string texto, bool valor, Action<bool> alCambiar) {
    var c = new CheckBox { Content = texto, IsChecked = valor };
    RoutedEventHandler h = (s, e) => Intentar(() => alCambiar(c.IsChecked == true));
    c.Checked += h; c.Unchecked += h;
    en.Children.Add(c);
    return c;
  }
  public static Slider Deslizador(Panel en, string nombre, int valor, Action<int> poner) {
    Rotulo(en, nombre);
    var s = new Slider { Maximum = 100, Value = valor };
    s.ValueChanged += (o, e) => Intentar(() => poner((int)s.Value));
    AutomationProperties.SetName(s, nombre);
    en.Children.Add(s);
    return s;
  }
  // Una caja de texto con la pista de qué escribir, que desaparece al empezar.
  public static void Pista(Panel en, TextBox caja, string pista) {
    var hueco = new Grid();
    var t = new SoloVista { Text = pista, IsHitTestVisible = false, Margin = new Thickness(10, 8, 10, 0), TextTrimming = TextTrimming.CharacterEllipsis };
    t.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    t.Visibility = caja.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    caja.TextChanged += (s, e) => t.Visibility = caja.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    AutomationProperties.SetHelpText(caja, pista);
    hueco.Children.Add(caja);
    hueco.Children.Add(t);
    en.Children.Add(hueco);
  }
  // Mide dos segundos y dice qué programa está quitando procesador al juego, con un botón para cerrarlo.
  public static void Estorbo(Panel en) {
    var texto = Texto(en, "Mirando qué gasta el procesador…");
    var monitor = new Monitor();
    monitor.Leer(true);
    var espera = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    espera.Tick += (s, e) => {
      espera.Stop();
      Intentar(() => {
        var mayor = Freno.Estorbo(monitor.Leer(true).Procesos, Gaming.EnMarcha(), BarraWindows.ProcesoDelante());
        monitor.Dispose();
        if (mayor == null) { texto.Text = "Ningún programa está estorbando ahora."; return; }
        texto.Text = mayor.Item1 + " está usando el " + mayor.Item2.ToString("0") + " % del procesador.";
        if (!Freno.ConVentana().Contains(mayor.Item1)) return;
        Button cerrar = null;
        cerrar = Boton(en, "Cerrar " + mayor.Item1, () => {
          Freno.Cerrar(new[] { mayor.Item1 });
          cerrar.IsEnabled = false;
          texto.Text = "Le he pedido a " + mayor.Item1 + " que se cierre. Si tiene algo sin guardar, te preguntará.";
        });
      });
    };
    espera.Start();
  }
  public static void Musica(Panel en) {
    var fila = new WrapPanel();
    Icono(fila, "\uE892", "Canción anterior", Utiles.Anterior);
    Icono(fila, "\uE768", "Reproducir o pausar", Utiles.Reproducir);
    Icono(fila, "\uE893", "Canción siguiente", Utiles.Siguiente);
    en.Children.Add(fila);
  }
  public static void Energia_(Panel en, Ventana v) {
    var brillo = Controles.Brillo();
    if (brillo != null) Deslizador(en, "Brillo", brillo.Value, Controles.PonerBrillo);
    Rotulo(en, "Energía");
    var fila = new WrapPanel();
    var nombres = new[] { "Ahorrar", "Normal", "Máxima" };
    var planes = new[] { 2, 0, 1 };
    var actual = Array.IndexOf(new[] { "Ahorro", "Equilibrado", "Rendimiento máximo" }, v.Pref.Perfil);
    var grupo = "energia" + Guid.NewGuid().ToString("N");
    for (int i = 0; i < 3; i++) {
      int n = i;
      var r = new RadioButton { Content = nombres[i], GroupName = grupo, IsChecked = i == actual };
      r.Checked += (s, e) => Intentar(() => v.Perfil(planes[n]));
      fila.Children.Add(r);
    }
    en.Children.Add(fila);
  }
}

sealed class Wifi {
  public string Nombre, Seguridad = "";
  public int Senal;
}

// Redes con las herramientas de Windows (netsh); Horizonte no instala controladores ni toca la configuración.
static class Red {
  public static List<Wifi> Entender(string salida) {
    var l = new List<Wifi>();
    Wifi actual = null;
    foreach (var linea in (salida ?? "").Split('\n')) {
      var r = linea.TrimEnd('\r');
      var ssid = Regex.Match(r, @"^SSID \d+ : (.*)$");
      if (ssid.Success) { actual = new Wifi { Nombre = ssid.Groups[1].Value.Trim() }; l.Add(actual); continue; }
      if (actual == null) continue;
      var auth = Regex.Match(r, @"^\s*(?:Autenticaci\S*n|Authentication)\s*:\s*(.+)$");
      if (auth.Success) actual.Seguridad = auth.Groups[1].Value.Trim();
      var senal = Regex.Match(r, @":\s*(\d{1,3})\s*%");
      if (senal.Success) actual.Senal = Math.Max(actual.Senal, int.Parse(senal.Groups[1].Value));
    }
    return l.Where(w => w.Nombre.Length > 0).OrderByDescending(w => w.Senal).ToList();
  }
  public static bool Abierta(Wifi w) { return Regex.IsMatch(w.Seguridad, "^(Abierta|Open)", RegexOptions.IgnoreCase); }
  public static bool HayWifi() {
    return NetworkInterface.GetAllNetworkInterfaces().Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211);
  }
  public static string Estado() {
    var activas = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up &&
      n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel &&
      n.GetIPProperties().GatewayAddresses.Count > 0).ToList();
    if (activas.Count == 0) return "Sin conexión.";
    return String.Join("\n", activas.Select(n => "Conectado por " +
      (n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "cable") + " (" + n.Name + ")"));
  }
  public static List<Wifi> Buscar() { return Entender(Proc.Salida("netsh.exe", "wlan show networks mode=bssid", 20000)); }
  // Perfiles ya guardados en el equipo: a esos se conecta sin pedir contraseña.
  public static List<string> Guardadas() {
    return Regex.Matches(Proc.Salida("netsh.exe", "wlan show profiles", 20000), @"^\s+[^:\r\n]+:\s(.+?)\r?$", RegexOptions.Multiline)
      .Cast<Match>().Select(m => m.Groups[1].Value).ToList();
  }
  public static string Perfil(Wifi w, string clave) {
    var nombre = SecurityElement.Escape(w.Nombre);
    var tipo = w.Seguridad.Contains("WPA3") ? "WPA3SAE" : "WPA2PSK";
    var seguridad = Abierta(w)
      ? "<authEncryption><authentication>open</authentication><encryption>none</encryption><useOneX>false</useOneX></authEncryption>"
      : "<authEncryption><authentication>" + tipo + "</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>" +
        "<sharedKey><keyType>passPhrase</keyType><protected>false</protected><keyMaterial>" + SecurityElement.Escape(clave) + "</keyMaterial></sharedKey>";
    return "<?xml version=\"1.0\"?><WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\"><name>" + nombre +
      "</name><SSIDConfig><SSID><name>" + nombre + "</name></SSID></SSIDConfig><connectionType>ESS</connectionType><connectionMode>auto</connectionMode>" +
      "<MSM><security>" + seguridad + "</security></MSM></WLANProfile>";
  }
  static string Comillas(string nombre) {
    if (nombre.Contains("\"")) throw new InvalidOperationException("Esa red tiene un nombre que Horizon PC no puede usar.");
    return "name=\"" + nombre + "\"";
  }
  public static void Conectar(Wifi w, string clave) {
    var nombre = Comillas(w.Nombre);
    if (clave != null) {
      var f = Entorno.Ruta("red-" + Guid.NewGuid().ToString("N") + ".xml");
      try {
        File.WriteAllText(f, Perfil(w, clave));
        Proc.Salida("netsh.exe", "wlan add profile filename=\"" + f + "\" user=current", 20000);
      } finally { File.Delete(f); }   // la contraseña no queda en un archivo
    }
    Proc.Salida("netsh.exe", "wlan connect " + nombre, 20000);
  }
  public static void Desconectar() { Proc.Salida("netsh.exe", "wlan disconnect", 20000); }
}

// Ventanita sobre la barra; se cierra al pulsar fuera o con Esc.
class VentanaPanel : Window {
  static VentanaPanel abierta;
  static DateTime cerrada;
  static string cerradaCual;
  readonly StackPanel cuerpo = new StackPanel { Margin = new Thickness(16, 8, 10, 12) };
  readonly Ventana v;
  public readonly string Seccion;
  DateTime mes = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);

  public static void Alternar(Ventana v, string seccion) {
    if (abierta != null && abierta.Seccion == seccion) { abierta.Close(); return; }
    // Al pulsar el mismo botón, el panel ya se ha cerrado solo por perder el foco: no se reabre.
    if (cerradaCual == seccion && (DateTime.Now - cerrada).TotalMilliseconds < 300) return;
    if (abierta != null) abierta.Close();
    abierta = new VentanaPanel(v, seccion);
    abierta.Show();
    abierta.Activate();
  }

  public VentanaPanel(Ventana ventana, string seccion) {
    v = ventana; Seccion = seccion;
    Title = "Panel de " + seccion;
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
    AllowsTransparency = true; Background = Brushes.Transparent;
    Width = 340; SizeToContent = SizeToContent.Height;
    Rect zona = Lugar.Zona(Lugar.Actual), area = Lugar.Area(Lugar.Actual);
    MaxHeight = area.Height - 20;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    var fondo = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1),
      Child = new ScrollViewer { Content = cuerpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
    fondo.SetResourceReference(Border.BackgroundProperty, "Panel");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = fondo;
    Left = zona.Right - Width - 10;
    SizeChanged += (s, e) => Top = zona.Bottom - Math.Max(48, zona.Height - area.Height) - ActualHeight - 10;
    Deactivated += (s, e) => { if (!cerrando) Close(); };
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    Closing += (s, e) => cerrando = true;
    Loaded += (s, e) => Estilo.Aparecer(fondo, 0, 16);
    Closed += (s, e) => { if (abierta == this) abierta = null; cerrada = DateTime.Now; cerradaCual = Seccion; };
    Ui.Intentar(Llenar);
  }
  bool cerrando;

  void Llenar() {
    cuerpo.Children.Clear();
    if (Seccion == "red") PanelRed();
    else if (Seccion == "sonido") PanelSonido();
    else if (Seccion == "calendario") PanelCalendario();
    else Ui.Energia_(cuerpo, v);
  }

  void PanelRed() {
    Ui.Rotulo(cuerpo, "Red");
    Ui.Texto(cuerpo, Red.Estado());
    if (!Red.HayWifi()) { Ui.Texto(cuerpo, "Este equipo no tiene Wi-Fi."); return; }
    var lista = new StackPanel();
    var estado = Ui.Texto(cuerpo, "Buscando redes…");
    cuerpo.Children.Add(lista);
    var fila = new WrapPanel();
    Ui.Boton(fila, "Buscar otra vez", Llenar);
    Ui.Boton(fila, "Mejorar el Wi-Fi", () => Caja.Abrir("wifi", v));
    Ui.Boton(fila, "Desconectar Wi-Fi", () => { Red.Desconectar(); Llenar(); });
    cuerpo.Children.Add(fila);
    Listar(lista, estado);
  }
  async void Listar(StackPanel lista, TextBlock estado) {
    try {
      List<string> guardadas = null;
      var redes = await Task.Run(() => { guardadas = Red.Guardadas(); return Red.Buscar(); });
      estado.Text = redes.Count == 0 ? "No se ven redes Wi-Fi cerca." : "Pulsa una red para conectarte.";
      foreach (var w in redes.Take(12)) {
        var red = w;
        var saber = guardadas.Contains(red.Nombre);
        var dentro = new StackPanel();
        var b = Ui.Boton(lista, red.Nombre + "  ·  " + red.Senal + " %" + (saber ? "  ·  guardada" : ""), () => {
          dentro.Children.Clear();
          if (saber || Red.Abierta(red)) { Red.Conectar(red, saber ? null : ""); estado.Text = "Conectando a " + red.Nombre + "…"; return; }
          var clave = new PasswordBox { Margin = new Thickness(0, 0, 0, 6), MaxLength = 63 };
          AutomationProperties.SetName(clave, "Contraseña de " + red.Nombre);
          dentro.Children.Add(clave);
          Ui.Boton(dentro, "Conectar", () => {
            if (clave.Password.Length < 8) { estado.Text = "La contraseña de una Wi-Fi tiene al menos 8 caracteres."; return; }
            Red.Conectar(red, clave.Password);
            estado.Text = "Conectando a " + red.Nombre + "…";
            dentro.Children.Clear();
          });
          clave.Focus();
        });
        b.HorizontalAlignment = HorizontalAlignment.Stretch;
        b.HorizontalContentAlignment = HorizontalAlignment.Left;
        lista.Children.Add(dentro);
      }
    } catch (Exception ex) {
      Registro.Anotar(ex.ToString());
      estado.Text = "Windows no deja ver las redes. Comprueba que la ubicación esté permitida para aplicaciones de escritorio.";
    }
  }

  void PanelSonido() {
    var nivel = Audio.Nivel();
    if (nivel == null) { Ui.Rotulo(cuerpo, "Sonido"); Ui.Texto(cuerpo, "No hay ningún altavoz ni auriculares conectados."); return; }
    Ui.Deslizador(cuerpo, "Volumen", nivel.Value, x => Audio.Nivel(x));
    Ui.Interruptor(cuerpo, "Silenciar", Audio.Silencio() == true, si => Audio.Silencio(si));
    var salidas = Audio.Salidas();
    if (salidas.Count > 1) {
      Ui.Rotulo(cuerpo, "Sonar por");
      foreach (var s in salidas) {
        var id = s.Item1;
        var r = new RadioButton { Content = s.Item2, IsChecked = s.Item3, GroupName = "salida", HorizontalAlignment = HorizontalAlignment.Stretch };
        r.Checked += (o, e) => Ui.Intentar(() => Audio.Usar(id));
        cuerpo.Children.Add(r);
      }
    }
    Ui.Rotulo(cuerpo, "Música y vídeo");
    Ui.Musica(cuerpo);
  }

  void PanelCalendario() {
    var cultura = new System.Globalization.CultureInfo("es-ES");
    Ui.Rotulo(cuerpo, DateTime.Now.ToString("dddd, d 'de' MMMM", cultura));
    var cabeza = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
    var flechas = new StackPanel { Orientation = Orientation.Horizontal };
    DockPanel.SetDock(flechas, Dock.Right);
    Ui.Icono(flechas, "\uE76B", "Mes anterior", () => { mes = mes.AddMonths(-1); Llenar(); });
    Ui.Icono(flechas, "\uE76C", "Mes siguiente", () => { mes = mes.AddMonths(1); Llenar(); });
    cabeza.Children.Add(flechas);
    cabeza.Children.Add(new TextBlock { Text = mes.ToString("MMMM yyyy", cultura), VerticalAlignment = VerticalAlignment.Center });
    cuerpo.Children.Add(cabeza);
    var dias = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7 };
    foreach (var d in new[] { "L", "M", "X", "J", "V", "S", "D" }) dias.Children.Add(Dia(d, false, true));
    int hueco = ((int)mes.DayOfWeek + 6) % 7;
    for (int i = 0; i < hueco; i++) dias.Children.Add(Dia("", false, false));
    for (int i = 1; i <= DateTime.DaysInMonth(mes.Year, mes.Month); i++)
      dias.Children.Add(Dia(i.ToString(), new DateTime(mes.Year, mes.Month, i) == DateTime.Today, false));
    cuerpo.Children.Add(dias);
    Ui.Rotulo(cuerpo, "Alarmas y temporizadores");
    ListaDeAvisos.Poner(cuerpo);
  }
  static Border Dia(string texto, bool hoy, bool cabecera) {
    var t = new TextBlock { Text = texto, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    var b = new Border { Height = 28, Width = 28, CornerRadius = new CornerRadius(14), Child = t };
    if (hoy) { b.SetResourceReference(Border.BackgroundProperty, "Acento"); t.SetResourceReference(TextBlock.ForegroundProperty, "SobreAcento"); }
    else if (cabecera) t.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    return b;
  }
}

// Lista de alarmas con botones para añadir; la usan el calendario y el panel lateral.
static class ListaDeAvisos {
  public static void Poner(Panel en) {
    var lista = new StackPanel();
    var textos = new List<TextBlock>();
    string puestos = null;
    Action pintar = null;
    pintar = () => {
      var avisos = Utiles.Avisos();
      var clave = String.Join("|", avisos.Select(a => a.Cuando.Ticks + a.Texto));
      if (clave == puestos) {   // solo avanza la cuenta: rehacer los botones cada segundo se comía pulsaciones
        for (int i = 0; i < textos.Count; i++) textos[i].Text = avisos[i].Texto + " · " + Utiles.Falta(avisos[i]);
        return;
      }
      puestos = clave;
      textos.Clear();
      lista.Children.Clear();
      foreach (var a in avisos) {
        var aviso = a;
        var fila = new DockPanel();
        var quitar = Ui.Icono(fila, "\uE711", "Quitar " + aviso.Texto, () => { Utiles.Quitar(aviso); pintar(); });
        DockPanel.SetDock(quitar, Dock.Right);
        var t = new TextBlock { Text = aviso.Texto + " · " + Utiles.Falta(aviso), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        fila.Children.Add(t);
        textos.Add(t);
        lista.Children.Add(fila);
      }
    };
    pintar();
    en.Children.Add(lista);
    var rapidos = new WrapPanel();
    foreach (var m in new[] { 5, 10, 25 }) {
      var minutos = m;
      Ui.Boton(rapidos, minutos + " min", () => { Utiles.Poner(DateTime.Now.AddMinutes(minutos), "Temporizador de " + minutos + " min"); pintar(); });
    }
    en.Children.Add(rapidos);
    var caja = new TextBox { ToolTip = "Por ejemplo: 7:30, 20 minutos o 2 horas" };
    AutomationProperties.SetName(caja, "Nueva alarma");
    Ui.Pista(en, caja, "7:30  ·  20 minutos  ·  2 horas");
    var info = new TextBlock { TextWrapping = TextWrapping.Wrap };
    info.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    Action poner = () => {
      var texto = caja.Text.Trim();
      var cuando = Utiles.EnCasilla(texto, DateTime.Now);
      if (cuando == null) { info.Text = "Escribe una hora (7:30) o cuánto falta (20 minutos)."; return; }
      Utiles.Poner(cuando.Value, Regex.IsMatch(texto, @"\p{L}{4}") ? texto : (texto.IndexOfAny(new[] { ':', '.', 'h' }) > 0 ? "Alarma de las " : "Temporizador de ") + texto + (Regex.IsMatch(texto, @"^\d+$") ? " min" : ""));
      caja.Text = ""; info.Text = "";
      pintar();
    };
    caja.KeyDown += (s, e) => { if (e.Key == Key.Enter) Ui.Intentar(poner); };
    Ui.Boton(en, "Poner", poner);
    en.Children.Add(info);
    // Mientras se ve, la cuenta atrás avanza.
    var reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
    reloj.Tick += (s, e) => pintar();
    lista.Loaded += (s, e) => reloj.Start();
    lista.Unloaded += (s, e) => reloj.Stop();
  }
}

// Sale cuando toca una alarma o un temporizador.
class VentanaAviso : Window {
  public VentanaAviso(string texto) {
    Title = "Aviso de Horizon PC"; ShowInTaskbar = false;
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; Topmost = true; ShowActivated = false;
    Width = 320; SizeToContent = SizeToContent.Height; AllowsTransparency = true; Background = Brushes.Transparent;
    // Arriba y en el centro: abajo la tapaba el bocadillo de la mascota. Si suenan varias, una debajo de otra.
    Left = (SystemParameters.PrimaryScreenWidth - Width) / 2; Top = 48 + 140 * Application.Current.Windows.OfType<VentanaAviso>().Count(x => x != this && x.IsVisible);
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 14;
    SetResourceReference(ForegroundProperty, "Tinta");
    var p = new StackPanel { Margin = new Thickness(16) };
    Ui.Rotulo(p, texto);
    Ui.Texto(p, "Son las " + DateTime.Now.ToString("HH:mm") + ".");
    var fila = new WrapPanel();
    var ok = Ui.Boton(fila, "Vale", Close);
    ok.Style = Estilo.De("Principal");
    Ui.Boton(fila, "5 minutos más", () => { Utiles.Poner(DateTime.Now.AddMinutes(5), texto); Close(); });
    p.Children.Add(fila);
    var linea = new Border { Child = p, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12) };
    linea.SetResourceReference(Border.BackgroundProperty, "Panel");
    linea.SetResourceReference(Border.BorderBrushProperty, "Acento");
    Content = linea;
    // Suena hasta que se atiende, un minuto como mucho.
    var son = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Media\Alarm01.wav");
    var toca = File.Exists(son) ? new System.Media.SoundPlayer(son) : null;
    var calla = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
    calla.Tick += (s, e) => { calla.Stop(); if (toca != null) toca.Stop(); };
    Loaded += (s, e) => { Estilo.Aparecer(linea, 0, -24); calla.Start(); if (toca != null) toca.PlayLooping(); else System.Media.SystemSounds.Exclamation.Play(); };
    Closed += (s, e) => { calla.Stop(); if (toca != null) { toca.Stop(); toca.Dispose(); } };
  }
}
