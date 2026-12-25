// Ventana principal: barra lateral, ayudas de interfaz y temporizador. No toca el sistema: llama a los módulos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

partial class Ventana : Window {
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w, int id, int mod, int tecla);

  public static readonly string[] Secciones = { "Estado", "Rendimiento", "Juegos", "Limpieza", "Personalización", "Seguridad", "IA", "Opciones", "Recuperación", "Configuración", "Dispositivos y sistema", "Barra e islitas", "Asistente", "Utilidades", "Atajos de teclado", "Automático" };
  static readonly string[] Iconos = { "\uE80F", "\uE9D9", "\uE7FC", "\uEA99", "\uE771", "\uEA18", "\uE99A", "\uE713", "\uE777", "\uE713", "\uE772", "\uE90C", "\uE8BD", "\uE8F1", "\uE765", "\uE9F5" };

  public readonly Preferencias Pref;
  readonly StackPanel lateral = new StackPanel();
  StackPanel pagina;
  readonly ScrollViewer visor = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
  readonly TextBlock barra = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20, 6, 20, 8), MaxHeight = 70 };
  readonly DispatcherTimer reloj = new DispatcherTimer();
  Monitor monitor;
  VentanaLanzador lanzador;
  bool saliendo;
  public int Actual;
  public string Atajo = "Ctrl+Alt+Espacio";
  Action<Muestra> alMedir;
  bool ocupadoJuego;

  public Ventana(Preferencias pref) {
    Pref = pref;
    Estilo.Ingles = pref.Idioma == "en";
    Title = "Horizonte";
    Width = 940; Height = 660; MinWidth = 660; MinHeight = 440;
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
    FontFamily = new System.Windows.Media.FontFamily(Estilo.Letra);
    FontSize = 14;
    UseLayoutRounding = true;
    SetResourceReference(BackgroundProperty, "Fondo");
    SetResourceReference(ForegroundProperty, "Tinta");

    var rejilla = new Grid();
    rejilla.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
    rejilla.ColumnDefinitions.Add(new ColumnDefinition());
    var izquierda = new Border { Child = new ScrollViewer { Content = lateral, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Padding = new Thickness(10, 14, 2, 10) };
    izquierda.SetResourceReference(Border.BackgroundProperty, "Fondo");
    rejilla.Children.Add(izquierda);
    var derecha = new DockPanel();
    DockPanel.SetDock(barra, Dock.Bottom);
    barra.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    derecha.Children.Add(barra);
    derecha.Children.Add(visor);
    Grid.SetColumn(derecha, 1);
    rejilla.Children.Add(derecha);
    Content = rejilla;
    Menu();
    IniciarBuscador();
    // La página se monta al enseñar la ventana: en segundo plano no se consulta nada.
    IsVisibleChanged += (s, e) => { if (IsVisible && pagina == null) Ir(PaginaDeConfiguracion); };

    reloj.Tick += (s, e) => Pulso();
    reloj.Interval = TimeSpan.FromSeconds(Math.Max(1, pref.Intervalo));
    Loaded += (s, e) => { reloj.Start(); Pulso(); };
    Closed += (s, e) => {
      reloj.Stop();
      IA.Cancelar();
      if (monitor != null) monitor.Dispose();
      if (Gaming.Activo) Intentar(Gaming.Desactivar);
      if (Luz.Puesta) Luz.Poner(0);
    };
    SourceInitialized += (s, e) => {
      var fuente = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);   // vale también sin ventana visible
      // Ctrl+Alt+Espacio; si otro programa lo tiene (la barra antigua lo usa), Ctrl+Mayús+Espacio.
      if (RegisterHotKey(fuente.Handle, 1, 3, 0x20)) Atajo = "Ctrl+Alt+Espacio";
      else if (RegisterHotKey(fuente.Handle, 1, 6, 0x20)) Atajo = "Ctrl+Mayús+Espacio";
      else Atajo = null;
      PonerAtajo();
      BarraTitulo(this, Pref);
      fuente.AddHook(delegate(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool hecho) {
        if (msg == 0x31D) Intentar(Portapapeles.Mirar);
        else if (msg == 0x312 && Atajos.Cumplir(w.ToInt32(), this)) hecho = true;
        else if (msg == 0x312) { if (w.ToInt32() == 2) AbrirAsistente(); else AbrirLanzador(); hecho = true; }
        return IntPtr.Zero;
      });
    };
  }

  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr w, int id);
  // El atajo del asistente. false si lo tiene otro programa.
  public bool PonerAtajo() {
    var w = new WindowInteropHelper(this).Handle;
    UnregisterHotKey(w, 2);
    int n = Array.IndexOf(Sol.Atajos, Sol.Actual.Atajo);
    return n < 0 || n > 2 || RegisterHotKey(w, 2, n == 2 ? 1 : 3, new[] { 0x53, 0x48, 0x20 }[n]);
  }

  readonly System.Collections.Generic.List<Button> botonesMenu = new System.Collections.Generic.List<Button>();
  readonly StackPanel avanzado = new StackPanel { Visibility = Visibility.Collapsed };

  Button Entrada(Panel en, string glifo, string texto, int n) {
    var fila = new StackPanel { Orientation = Orientation.Horizontal };
    var icono = Estilo.Glifo(glifo);
    icono.Width = 28;
    fila.Children.Add(icono);
    fila.Children.Add(new TextBlock { Text = T(texto), TextTrimming = TextTrimming.CharacterEllipsis });
    var b = new Button { Content = fila, HorizontalContentAlignment = HorizontalAlignment.Left, Tag = n, Margin = new Thickness(0, 0, 8, 2) };
    b.SetResourceReference(Button.BackgroundProperty, "Fondo");
    System.Windows.Automation.AutomationProperties.SetName(b, T(texto));
    en.Children.Add(b);
    return b;
  }

  void Menu() {
    lateral.Children.Clear();
    avanzado.Children.Clear();
    botonesMenu.Clear();
    var marca = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 16) };
    marca.Children.Add(Estilo.Logo(26));
    marca.Children.Add(new TextBlock { Text = "Horizonte", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
    lateral.Children.Add(marca);
    PonerBuscador();

    Action<Panel, int> seccion = (en, n) => {
      var b = Entrada(en, Iconos[n], Secciones[n], n);
      b.Click += (s, e) => Ir(n);
      botonesMenu.Add(b);
    };
    seccion(lateral, PaginaDeConfiguracion);
    seccion(lateral, PaginaDeSol);
    seccion(lateral, PaginaDeUtilidades);
    FontSize = Pref.Sencillo ? 17 : 14;
    if (Pref.Basica) { seccion(lateral, 7); seccion(lateral, 8); }   // Opciones, donde se cambia de versión, y Recuperación
    else seccion(lateral, PaginaDeSolo);
    if (!Pref.Sencillo && !Pref.Basica) seccion(lateral, PaginaDeAtajos);
    var mas = Entrada(lateral, "\uE712", "Avanzado", -2);
    mas.Click += (s, e) => {
      avanzado.Visibility = avanzado.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
      if (avanzado.Visibility == Visibility.Visible) Estilo.Aparecer(avanzado, 0, -10);
    };
    if (!Pref.Basica) foreach (var n in new[] { PaginaDeSistema, PaginaDeIslas, 0, 1, 2, 3, 4, 5, 6, 7, 8 }) seccion(avanzado, n);
    lateral.Children.Add(avanzado);
    if (Pref.Sencillo || Pref.Basica) { mas.Visibility = Visibility.Collapsed; avanzado.Visibility = Visibility.Collapsed; }
    var quitar = Entrada(lateral, "\uE74D", Pref.Sencillo ? "Desinstalar" : "Desinstalar Horizonte", -1);
    quitar.Margin = new Thickness(0, 18, 8, 0);
    quitar.Click += (s, e) => Intentar(Quitar);
  }

  public void Rehacer() { Menu(); Ir(Actual); }
  void PonerVersion(bool basica) {
    Pref.PonerBasica(basica); Pref.Guardar();
    Escritorio(); Rehacer();
    Decir(basica ? "Versión básica puesta. Lo demás sigue ahí: se encuentra con el buscador." : "Versión normal puesta, con todo a la vista.");
  }
  public void Ir(int n) {
    Actual = n;
    alMedir = null;
    pagina = new StackPanel { Margin = new Thickness(24, 18, 18, 8) };
    foreach (var b in botonesMenu)
      b.SetResourceReference(Button.BackgroundProperty, (int)b.Tag == n ? "Elevado" : "Fondo");
    if (n != PaginaDeConfiguracion && n != PaginaDeSol && n != PaginaDeUtilidades && n != PaginaDeAtajos && n != PaginaDeSolo && !Pref.Sencillo) avanzado.Visibility = Visibility.Visible;
    // El menú es largo: el apartado abierto siempre a la vista; con los de arriba, también el buscador.
    FrameworkElement suyo = botonesMenu.FirstOrDefault(b => (int)b.Tag == n);
    if (suyo != null && lateral.Children.Contains(suyo)) suyo = (FrameworkElement)lateral.Children[0];
    if (suyo != null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(suyo.BringIntoView));
    Titulo(Secciones[n], 26);
    Intentar(new Action[] { PaginaInicio, PaginaRendimiento, PaginaGaming, PaginaLimpieza, PaginaPersonalizacion,
      PaginaSeguridad, PaginaIA, PaginaAjustes, PaginaRecuperacion, PaginaConfiguracion, PaginaSistema, PaginaIslas, PaginaAsistente, PaginaUtilidades, PaginaAtajos, PaginaSolo }[n]);
    if (n != PaginaDeUtilidades) EnTarjetas();
    visor.Content = pagina;
    visor.ScrollToTop();
    if (IsLoaded) Pulso();
    Estilo.Aparecer(pagina, 0, 14);
  }

  // ---------- ayudas ----------
  static string T(string s) { return Estilo.T(s); }
  public void Decir(string s) { barra.Text = s; }
  [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int atributo, ref int valor, int tamano);
  public static void BarraTitulo(Window v, Preferencias p) {
    int oscuro = Estilo.Claro(p) ? 0 : 1;
    DwmSetWindowAttribute(new WindowInteropHelper(v).Handle, 20, ref oscuro, 4);
  }
  void Intentar(Action a) {
    try { a(); }
    catch (Exception ex) { Registro.Anotar(ex.ToString()); Decir(ex.Message); }
  }
  // Cada apartado, un título y lo que le sigue, va en su recuadro sin que las páginas tengan que ocuparse.
  void EnTarjetas() {
    pagina.MaxWidth = 680;
    var todo = pagina.Children.Cast<UIElement>().ToList();
    pagina.Children.Clear();
    StackPanel dentro = null;
    foreach (var x in todo) {
      var t = x as TextBlock;
      if (t != null && "apartado".Equals(t.Tag)) { dentro = Recuadro(); t.Margin = new Thickness(0, 0, 0, 10); }
      (dentro ?? pagina).Children.Add(x);
    }
  }
  StackPanel Recuadro() {
    var dentro = new StackPanel();
    var caja = new Border { Child = dentro, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(18, 14, 18, 8), Margin = new Thickness(0, 0, 0, 10) };
    caja.SetResourceReference(Border.BackgroundProperty, "Panel");
    caja.SetResourceReference(Border.BorderBrushProperty, "Borde");
    pagina.Children.Add(caja);
    return dentro;
  }
  TextBlock Titulo(string s, double tam = 15) {
    var t = new TextBlock { Text = T(s), Tag = tam > 20 ? null : "apartado", FontSize = tam, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, tam > 20 ? 0 : 14, 0, 8), TextWrapping = TextWrapping.Wrap };
    pagina.Children.Add(t);
    return t;
  }
  TextBlock Texto(string s, Panel en = null) {
    var t = new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
    t.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    (en ?? pagina).Children.Add(t);
    return t;
  }
  WrapPanel Fila() {
    var w = new WrapPanel();
    pagina.Children.Add(w);
    return w;
  }
  // Todo botón nace con su acción y con los errores a la vista.
  Button Boton(Panel en, string texto, Action accion) {
    var b = new Button { Content = T(texto) };
    b.Click += (s, e) => Intentar(accion);
    en.Children.Add(b);
    return b;
  }
  // Igual, para trabajos largos: fuera del hilo de la interfaz.
  Button Lento(Panel en, string texto, Func<string> trabajo, Action despues = null) {
    var b = new Button { Content = T(texto) };
    b.Click += async (s, e) => {
      b.IsEnabled = false;
      Decir(T("Trabajando…"));
      try {
        var r = await Task.Run(trabajo);
        if (despues != null) despues();
        Decir(r ?? T("Listo."));
      } catch (Exception ex) { Registro.Anotar(ex.ToString()); Decir(ex.Message); }
      b.IsEnabled = true;
    };
    en.Children.Add(b);
    return b;
  }
  CheckBox Marca(Panel en, string texto, bool valor, Action<bool> alCambiar) {
    var c = new CheckBox { Content = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap }, IsChecked = valor };
    // Checked/Unchecked y no Click: así responde también a lectores de pantalla.
    bool deshaciendo = false;
    RoutedEventHandler cambiar = (s, e) => {
      if (deshaciendo) return;
      try { alCambiar(c.IsChecked == true); }
      catch (Exception ex) {
        deshaciendo = true; c.IsChecked = !c.IsChecked; deshaciendo = false;
        Registro.Anotar(ex.ToString()); Decir(ex.Message);
      }
    };
    c.Checked += cambiar;
    c.Unchecked += cambiar;
    en.Children.Add(c);
    return c;
  }
  void Elegir(string grupo, string[] opciones, int actual, Action<int> alElegir) {
    var f = Fila();
    var clave = Guid.NewGuid().ToString();
    for (int i = 0; i < opciones.Length; i++) {
      int n = i;
      var r = new RadioButton { Content = T(opciones[i]), GroupName = clave, IsChecked = i == actual };
      r.Checked += (s, e) => Intentar(() => alElegir(n));
      f.Children.Add(r);
    }
  }
  static bool Confirmar(string texto) {
    return MessageBox.Show(texto, "Horizonte", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
  }

  // ---------- temporizador: monitor y detección de juegos ----------
  async void Pulso() {
    if (Pref.GamingAutomatico && !ocupadoJuego) {
      ocupadoJuego = true;
      try {
        var cambio = await Task.Run(() => Gaming.Automatico());
        if (cambio != null) { Decir(cambio); if (Actual == 2) Ir(2); }
      } catch (Exception ex) { Registro.Anotar(ex.ToString()); Decir(ex.Message); }
      ocupadoJuego = false;
    }
    // Jugando no se muestrea: Horizonte no compite con el juego.
    if (alMedir == null || !IsVisible || WindowState == WindowState.Minimized || Gaming.Activo) return;
    var destino = alMedir;
    if (monitor == null) monitor = new Monitor();
    var m = await Task.Run(() => { lock (monitor) return monitor.Leer(true); });
    if (destino == alMedir) destino(m);
  }

  // Otra pulsación lo cierra.
  void AbrirLanzador() {
    if (lanzador != null) { lanzador.Close(); return; }
    lanzador = new VentanaLanzador(this) { Topmost = true };
    lanzador.Closed += (s, e) => {
      lanzador = null;
      Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => Intentar(Lanzador.Renovar)));
    };
    lanzador.Show();
    lanzador.Activate();
  }
}
