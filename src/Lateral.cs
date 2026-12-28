// La islita lateral: una pestaña en el borde que se abre con utilidades o con un «móvil» para vídeos y música.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

// Una web que añade la persona. Solo páginas web: nada de archivos ni programas.
sealed class SitioPropio {
  public string Nombre = "", Url = "";
  public static string Limpia(string escrito) {
    var s = (escrito ?? "").Trim();
    if (s.Length > 0 && s.IndexOf("://", StringComparison.Ordinal) < 0) s = "https://" + s;
    Uri u;
    return Uri.TryCreate(s, UriKind.Absolute, out u) && (u.Scheme == "https" || u.Scheme == "http") && u.Host.Contains(".") ? u.AbsoluteUri : null;
  }
}
sealed class SitioMovil {
  public string Id, Nombre, Url;
  public bool VersionMovil;
  public double Zoom = 1;      // las páginas de ordenador se encogen para que quepan
}

// Sin transparencia: el visor web no se puede pintar dentro de una ventana transparente.
class VentanaLateral : Window {
  public static IEnumerable<Utilidad> Utilidades { get { return Caja.Todas.Where(u => !u.Ancha); } }
  public static readonly SitioMovil[] Sitios = {
    new SitioMovil { Id = "tiktok", Nombre = "TikTok", Url = "https://www.tiktok.com/" },
    new SitioMovil { Id = "youtube", Nombre = "YouTube", Url = "https://m.youtube.com/", VersionMovil = true },
    new SitioMovil { Id = "instagram", Nombre = "Instagram", Url = "https://www.instagram.com/", VersionMovil = true },
    new SitioMovil { Id = "spotify", Nombre = "Spotify", Url = "https://open.spotify.com/" },
    new SitioMovil { Id = "whatsapp", Nombre = "WhatsApp", Url = "https://web.whatsapp.com/", Zoom = 0.6 },
    new SitioMovil { Id = "telegram", Nombre = "Telegram", Url = "https://web.telegram.org/k/" },
    new SitioMovil { Id = "discord", Nombre = "Discord", Url = "https://discord.com/app", Zoom = 0.6 },
    new SitioMovil { Id = "messenger", Nombre = "Messenger", Url = "https://www.messenger.com/", Zoom = 0.6 },
    new SitioMovil { Id = "x", Nombre = "X", Url = "https://x.com/", VersionMovil = true },
    new SitioMovil { Id = "twitch", Nombre = "Twitch", Url = "https://m.twitch.tv/", VersionMovil = true },
    new SitioMovil { Id = "reddit", Nombre = "Reddit", Url = "https://www.reddit.com/", VersionMovil = true },
    new SitioMovil { Id = "traductor-web", Nombre = "Traductor de Google", Url = "https://translate.google.com/?sl=auto&tl=es", VersionMovil = true } };

  // Los de siempre y los que haya añadido la persona.
  public static List<SitioMovil> SitiosDe(Preferencias p) {
    return Sitios.Concat(p.MisWebs.Where(w => SitioPropio.Limpia(w.Url) != null).Select(w => new SitioMovil { Id = w.Url, Nombre = w.Nombre, Url = SitioPropio.Limpia(w.Url) })).ToList();
  }
  // En el orden que haya puesto la persona.
  List<SitioMovil> Elegidos() { var todos = SitiosDe(v.Pref); return v.Pref.LateralWebs.Select(id => todos.FirstOrDefault(s => s.Id == id)).Where(s => s != null).ToList(); }
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr tras, int x, int y, int ancho, int alto, int banderas);
  const double Pestana = 14, Abierto = 400, Pequeno = 290;
  readonly Ventana v;
  readonly DockPanel todo = new DockPanel();
  readonly Button tirador = new Button { Width = Pestana, Padding = new Thickness(0), Margin = new Thickness(0), ToolTip = "Panel lateral" };
  readonly DockPanel dentro = new DockPanel { Visibility = Visibility.Collapsed };
  readonly ScrollViewer utiles = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
  readonly DockPanel movil = new DockPanel { Visibility = Visibility.Collapsed };
  readonly StackPanel carril = new StackPanel { Margin = new Thickness(4, 6, 4, 6) };
  readonly DockPanel barra = new DockPanel { Width = 46 };
  string elegido = "", sitioAbierto = "";
  // El visor web ocupa cientos de MB: plegado y callado un rato, se suelta. La sesión queda guardada en disco.
  readonly DispatcherTimer sobra = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
  Movil visor;

  public VentanaLateral(Ventana ventana) {
    v = ventana;
    Title = "Panel lateral de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(BackgroundProperty, "Panel");
    SetResourceReference(ForegroundProperty, "Tinta");

    tirador.Style = Estilo.De("Plano");
    tirador.MinHeight = 0;
    AutomationProperties.SetName(tirador, "Panel lateral");
    tirador.Click += (s, e) => { if (Desplegado) Plegar(); else Desplegar(); };
    var raya = new Border { Width = 4, Height = 36, CornerRadius = new CornerRadius(2) };
    raya.SetResourceReference(Border.BackgroundProperty, "Suave");
    tirador.Content = raya;
    todo.Children.Add(tirador);

    var abajo = new StackPanel { Margin = new Thickness(4, 0, 4, 6) };
    Ui.Icono(abajo, "\uE713", "Personalizar el panel", () => { Plegar(); v.Mostrar(); v.Ir(Ventana.PaginaDeIslas); });
    foreach (Button b in abajo.Children) { b.Style = Estilo.De("Plano"); b.Margin = new Thickness(0); b.MinWidth = 38; }
    DockPanel.SetDock(abajo, Dock.Bottom);
    barra.Children.Add(abajo);
    // Con muchas utilidades el carril se desplaza y el engranaje no se pierde.
    barra.Children.Add(new ScrollViewer { Content = carril, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden });
    dentro.Children.Add(barra);
    var cuerpo = new Grid();
    cuerpo.Children.Add(utiles);
    cuerpo.Children.Add(movil);
    dentro.Children.Add(cuerpo);
    todo.Children.Add(dentro);

    var linea = new Border { Child = todo, BorderThickness = new Thickness(1) };
    linea.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = linea;
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Plegar(); };
    Closed += (s, e) => { if (visor != null) visor.Dispose(); };
    sobra.Tick += (s, e) => Ui.Intentar(Soltar);
    Closed += (s, e) => sobra.Stop();
    Colocar();
  }

  // Si suena, no se toca y se vuelve a mirar más tarde.
  public void Soltar() {
    if (Desplegado || (visor != null && visor.Sonando)) return;
    sobra.Stop();
    VaciarMovil();
  }
  void VaciarMovil() {
    if (visor != null) visor.Dispose();
    visor = null;
    movil.Children.Clear();
  }

  public bool Desplegado { get { return dentro.Visibility == Visibility.Visible; } }
  bool Izquierda { get { return v.Pref.LateralLado == "Izquierda"; } }

  public void Colocar() {
    DockPanel.SetDock(tirador, Izquierda ? Dock.Right : Dock.Left);
    DockPanel.SetDock(barra, Izquierda ? Dock.Left : Dock.Right);
    var alto = SystemParameters.WorkArea.Height;
    double w = !Desplegado ? Pestana : elegido == "movil" ? Abierto : Pequeno;
    double h = !Desplegado ? 80 : elegido == "movil" ? alto - 40 : Math.Min(Justo(), alto - 40);   // el móvil es alto; las utilidades, lo que ocupen
    double x = Izquierda ? 0 : SystemParameters.PrimaryScreenWidth - w;
    double y = v.Pref.LateralAltura == "Arriba" ? 60 : v.Pref.LateralAltura == "Abajo" ? alto - h - 20 : Math.Round((alto - h) / 2);
    // Ya en pantalla se cambia todo de una vez: sitio y tamaño por separado se ven como saltos.
    var fuente = PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource;
    if (fuente != null) {
      var m = fuente.CompositionTarget.TransformToDevice;
      SetWindowPos(fuente.Handle, IntPtr.Zero, (int)Math.Round(x * m.M11), (int)Math.Round(y * m.M22), (int)Math.Round(w * m.M11), (int)Math.Round(h * m.M22), 0x4 | 0x10);
    }
    Width = w; Height = h; Left = x; Top = y;
  }
  double Justo() {
    var p = utiles.Content as FrameworkElement;
    var sitio = new Size(Pequeno - Pestana - barra.Width - 2, double.PositiveInfinity);
    if (p != null) p.Measure(sitio);
    barra.Measure(sitio);
    return Math.Max(p == null ? 0 : p.DesiredSize.Height, barra.DesiredSize.Height) + 4;
  }
  public void Desplegar() {
    sobra.Stop();
    Ui.Intentar(Llenar);
    dentro.Visibility = Visibility.Visible;
    Colocar();
    Estilo.Aparecer(carril, Izquierda ? -16 : 16, 0);
    Activate();
  }
  public void Plegar() {
    dentro.Visibility = Visibility.Collapsed;   // el visor sigue vivo: la música no se corta
    Colocar();
    if (visor != null) sobra.Start();
  }
  public void Actualizar(bool pantallaCompleta) { Visibility = pantallaCompleta ? Visibility.Hidden : Visibility.Visible; }

  public void Elegir(string id) {
    elegido = id;
    Llenar();
    Colocar();
  }

  // Una sola cosa a la vez: los iconos del carril cambian cuál.
  public void Llenar() {
    var puestas = v.Pref.LateralUtiles.Select(id => Utilidades.FirstOrDefault(u => u.Id == id)).Where(u => u != null).ToList();
    bool webs = Elegidos().Count > 0;
    var hay = puestas.Where(u => u.Hacer == null).Select(u => u.Id).ToList();
    if (webs) hay.Add("movil");
    if (!hay.Contains(elegido)) elegido = hay.FirstOrDefault() ?? "";

    carril.Children.Clear();
    foreach (var una in puestas) {
      var u = una;
      if (u.Hacer != null) Ui.Icono(carril, u.Glifo, u.Nombre, () => { Plegar(); u.Hacer(v); }).Margin = new Thickness(0, 0, 0, 3);
      else Pestaña(u.Id, u.Nombre, u.Glifo);
      ((Control)carril.Children[carril.Children.Count - 1]).ContextMenu = Colocacion(v.Pref.LateralUtiles, u.Id, "arriba", "abajo", Llenar);
    }
    if (webs) Pestaña("movil", "Móvil: mensajes, vídeos y música", "\uE8EA");

    utiles.Visibility = elegido == "movil" ? Visibility.Collapsed : Visibility.Visible;
    movil.Visibility = elegido == "movil" ? Visibility.Visible : Visibility.Collapsed;
    var p = new StackPanel { Margin = new Thickness(12, 4, 8, 8) };
    try {
      if (elegido == "movil") { if (movil.Children.Count == 0) PrepararMovil(); }
      else if (elegido.Length > 0) Caja.De(elegido).Poner(p, v);
      else Ui.Texto(p, "Elige en Personalizar qué quieres tener aquí.");
    } catch (Exception ex) { Registro.Anotar(ex.ToString()); Ui.Texto(p, ex.Message); }
    utiles.Content = p;
    p.SizeChanged += (s, e) => { if (Desplegado && utiles.Content == p) Colocar(); };   // un resultado largo hace crecer el panel
    Estilo.Aparecer(p, Izquierda ? -20 : 20, 0);   // el visor web no: se pinta aparte y no sigue el movimiento
  }

  ContextMenu Colocacion(List<string> lista, string id, string antes, string despues, Action rehacer) {
    var m = new ContextMenu();
    Orden.Entradas(m, antes, despues, d => { if (Orden.Correr(lista, id, d)) { v.Pref.Guardar(); rehacer(); } });
    var quitar = new MenuItem { Header = "Quitar del panel" };
    quitar.Click += (s, e) => Ui.Intentar(() => { lista.Remove(id); v.Pref.Guardar(); rehacer(); });
    m.Items.Add(quitar);
    return m;
  }
  void Pestaña(string id, string nombre, string glifo) {
    var r = new RadioButton { Content = Estilo.Glifo(glifo), GroupName = "lateral", IsChecked = id == elegido, ToolTip = nombre,
      MinWidth = 38, MinHeight = 32, Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 0, 3) };
    AutomationProperties.SetName(r, nombre);
    r.Checked += (s, e) => Ui.Intentar(() => Elegir(id));
    carril.Children.Add(r);
  }

  void PrepararMovil() {
    var fila = new WrapPanel { Margin = new Thickness(10, 0, 4, 2) };
    var hueco = new Grid();
    var sitios = Elegidos();
    foreach (var s in sitios) {
      var sitio = s;
      Ui.Boton(fila, s.Nombre, () => { sitioAbierto = sitio.Id; visor.Ir(sitio); }).ContextMenu = Colocacion(v.Pref.LateralWebs, s.Id, "antes", "después", Rehacer);
    }
    if (sitios.Count > 0) Ui.Icono(fila, "\uE72B", "Atrás", () => visor.Atras());
    DockPanel.SetDock(fila, Dock.Top);
    movil.Children.Add(fila);
    movil.Children.Add(hueco);
    if (sitios.Count == 0) return;
    visor = new Movil(hueco);
    visor.Ir(sitios.FirstOrDefault(s => s.Id == sitioAbierto) ?? sitios[0]);
  }
  // Al cambiar qué hay en el panel, se vuelve a montar.
  public void Rehacer() {
    VaciarMovil();
    if (Desplegado) Llenar();
    Colocar();
  }
}

// El visor web (WebView2 de Microsoft). Solo se crea si se abre «Móvil»; las sesiones quedan en la carpeta de Horizonte.
class Movil : IDisposable {
  const string AgenteMovil = "Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Mobile Safari/537.36";
  readonly WebView2 web;
  readonly TextBlock error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14) };
  string agente;
  SitioMovil pendiente;

  public Movil(Panel en) {
    web = new WebView2 { CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = Entorno.Ruta("web") } };
    web.CoreWebView2InitializationCompleted += (s, e) => {
      if (!e.IsSuccess) { Fallo(e.InitializationException); return; }
      var ajustes = web.CoreWebView2.Settings;
      ajustes.AreHostObjectsAllowed = false;
      ajustes.IsWebMessageEnabled = false;
      agente = ajustes.UserAgent;
      if (pendiente != null) Ir(pendiente);
    };
    en.Children.Add(web);
    en.Children.Add(error);
    Iniciar();
  }
  async void Iniciar() {
    try { await web.EnsureCoreWebView2Async(); } catch (Exception ex) { Fallo(ex); }
  }
  void Fallo(Exception ex) {
    Registro.Anotar(ex.ToString());
    web.Visibility = Visibility.Collapsed;
    error.Text = "No se pudo abrir el visor web de Windows (WebView2): " + ex.Message;
  }
  public void Ir(SitioMovil s) {
    if (web.CoreWebView2 == null) { pendiente = s; return; }
    pendiente = null;
    web.CoreWebView2.Settings.UserAgent = s.VersionMovil ? AgenteMovil : agente;
    web.ZoomFactor = s.Zoom;
    web.CoreWebView2.Navigate(s.Url);
  }
  public void Atras() { if (web.CoreWebView2 != null && web.CoreWebView2.CanGoBack) web.CoreWebView2.GoBack(); }
  public bool Sonando { get { return web.CoreWebView2 != null && web.CoreWebView2.IsDocumentPlayingAudio; } }
  public string Titulo { get { return web.CoreWebView2 == null ? null : web.CoreWebView2.DocumentTitle; } }
  public void Dispose() { web.Dispose(); }
}
