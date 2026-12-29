// La mascota: vive de pie sobre la barra, se asoma cuando tiene algo que decir, escucha y contesta con bocadillos.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// El dibujo y sus gestos. En reposo solo parpadea de vez en cuando.
class Figura : Viewbox {
  struct Raton { public int X, Y; }
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetCursorPos(out Raton p);
  readonly Canvas lienzo = new Canvas { Width = 64, Height = 64 };
  readonly TranslateTransform alto = new TranslateTransform(), brinco = new TranslateTransform();
  readonly ScaleTransform parpado = new ScaleTransform(1, 1, 0, 33.5);
  readonly RotateTransform brazo = new RotateTransform(0, 49, 41);
  readonly TranslateTransform mirada = new TranslateTransform();
  readonly DispatcherTimer reloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.7) };
  Canvas suenos = new Canvas();
  int vueltas;
  Vector mira;
  bool pensando, dormida;
  // Se duerme cuando nadie toca el equipo en tres minutos. La de la página de ajustes, no.
  public bool Viva;
  double altura;

  public static Color ColorDe(string nombre) {
    if (nombre == "El de Windows") return ((SolidColorBrush)Application.Current.Resources["Acento"]).Color;
    return (Color)ColorConverter.ConvertFromString(nombre == "Cielo" ? "#58B4F6" : nombre == "Coral" ? "#FF8468" : nombre == "Bosque" ? "#54C587" : nombre == "Lavanda" ? "#A995F5" : "#FFBE3D");
  }
  static Brush Mezcla(Color c, byte con, double cuanto) {
    Func<byte, byte> m = x => (byte)(x + (con - x) * cuanto);
    return new SolidColorBrush(Color.FromRgb(m(c.R), m(c.G), m(c.B)));
  }

  public Figura(double lado) {
    Width = lado; Height = lado; Child = lienzo; Pintar();
    reloj.Tick += (s, e) => { if (IsVisible && altura < 40) Vivir(); };
    Loaded += (s, e) => reloj.Start();
    Unloaded += (s, e) => reloj.Stop();
  }

  static void Linea(Canvas en, string datos, Brush b, double grosor) {
    en.Children.Add(new Path { Data = Geometry.Parse(datos), Stroke = b, StrokeThickness = grosor, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
  }
  static void Ovalo(Canvas en, double x, double y, double ancho, double alto, Brush b, double opacidad = 1) {
    var o = new Ellipse { Width = ancho, Height = alto, Fill = b, Opacity = opacidad };
    Canvas.SetLeft(o, x - ancho / 2); Canvas.SetTop(o, y - alto / 2);
    en.Children.Add(o);
  }
  public void Pintar() {
    var a = Sol.Actual;
    var c = ColorDe(a.Color);
    Brush piel = new SolidColorBrush(c), sombra = Mezcla(c, 0, 0.16), luz = Mezcla(c, 255, 0.45), tinta = new SolidColorBrush(Color.FromRgb(0x33, 0x27, 0x3D));
    lienzo.Children.Clear();
    var todo = new Canvas { RenderTransform = new TransformGroup { Children = { alto, brinco } } };
    lienzo.Children.Add(todo);
    // Pies y brazos, detrás del cuerpo
    Ovalo(todo, 25, 60, 11, 6, sombra);
    Ovalo(todo, 39, 60, 11, 6, sombra);
    Linea(todo, "M 14,42 L 9.5,47", sombra, 5);
    var derecho = new Canvas { RenderTransform = brazo };
    Linea(derecho, "M 50,42 L 54.5,47", sombra, 5);
    todo.Children.Add(derecho);
    if (a.Forma == "Sol") Linea(todo, "M 12.5,26.5 L 8.5,23.8 M 20.5,17.5 L 17.8,13 M 32,14.2 V 8.5 M 43.5,17.5 L 46.2,13 M 51.5,26.5 L 55.5,23.8", piel, 5);
    if (a.Forma == "Nube") foreach (var n in new[] { new[] { 20.0, 24, 18 }, new[] { 34.0, 20, 24 }, new[] { 46.0, 27, 17 } }) Ovalo(todo, n[0], n[1], n[2], n[2], piel);
    Ovalo(todo, 32, 39, 40, 39, piel);
    Ovalo(todo, 32, 49, 22, 13, luz, 0.55);
    if (a.Forma == "Luna") {   // gorro de dormir
      todo.Children.Add(new Path { Data = Geometry.Parse("M 14,29 C 15,15 27,8 38,10 C 48,12 55,19 56,29 C 52,25 49,24 47,24 C 49,26 50,27.5 50,29 C 38,22 26,22 14,29 Z"), Fill = sombra });
      Linea(todo, "M 15,28.5 C 26,21.5 38,21.5 49,28.5", luz, 5);
      Ovalo(todo, 56, 30, 7, 7, luz);
    }
    var ojos = new Canvas { RenderTransform = new TransformGroup { Children = { parpado, mirada } } };
    foreach (var x in new[] { 24.5, 39.5 }) { Ovalo(ojos, x, 33.5, 5.6, 7.6, tinta); Ovalo(ojos, x + 1, 31.6, 2, 2.4, Brushes.White); }
    todo.Children.Add(ojos);
    var rubor = new SolidColorBrush(Color.FromRgb(0xFF, 0x5C, 0x7A));
    Ovalo(todo, 18.5, 40, 6, 3.6, rubor, 0.38);
    Ovalo(todo, 45.5, 40, 6, 3.6, rubor, 0.38);
    Linea(todo, "M 28.6,40 Q 32,43.6 35.4,40", tinta, 1.8);
    suenos = new Canvas { Opacity = dormida ? 1 : 0 };
    Linea(suenos, "M 49,14 H 54 L 49,20 H 54", tinta, 2.6); Linea(suenos, "M 49,14 H 54 L 49,20 H 54", luz, 1.4);
    Linea(suenos, "M 57,5 H 61 L 57,10 H 61", tinta, 2.4); Linea(suenos, "M 57,5 H 61 L 57,10 H 61", luz, 1.2);
    todo.Children.Add(suenos);
  }

  static DoubleAnimation Va(double de, double a, int ms) { return new DoubleAnimation(de, a, TimeSpan.FromMilliseconds(ms)) { AutoReverse = true, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop }; }
  // Gestos de fondo: a 20 imágenes por segundo se ven igual y gastan mucho menos que a los hercios de la pantalla.
  static DoubleAnimation Suave(DoubleAnimation a) { Timeline.SetDesiredFrameRate(a, 20); return a; }
  void Parpadear() { if (Estilo.Movimiento) parpado.BeginAnimation(ScaleTransform.ScaleYProperty, Suave(Va(1, 0.1, 80))); }
  // Hacia dónde miran los ojos: lo justo para que se note, y nunca se salen de su sitio.
  public static Vector Mirada(Vector hacia) { double d = hacia.Length; return d < 30 ? new Vector() : hacia * (Math.Min(1, d / 400) * 2.4 / d); }
  void Vivir() {
    if (Viva && Descanso.Parado() > 180 && !pensando) { Dormir(true); return; }
    if (dormida) { Dormir(false); return; }
    if (vueltas++ % 3 == 0) Parpadear();
    if (!Viva || !Estilo.Movimiento) return;
    Raton p;
    if (!GetCursorPos(out p)) return;
    var m = PointFromScreen(new Point(p.X, p.Y)) - new Point(ActualWidth / 2, ActualHeight / 2);
    var v_ = Mirada(m);
    if ((v_ - mira).Length < 0.5) return;   // no se notaría
    mira = v_;
    foreach (var x in new[] { Tuple.Create(TranslateTransform.XProperty, v_.X), Tuple.Create(TranslateTransform.YProperty, v_.Y) })
      mirada.BeginAnimation(x.Item1, Suave(new DoubleAnimation(x.Item2, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase() }));
  }
  public void Dormir(bool si) {
    if (si == dormida) return;
    dormida = si;
    var ms = TimeSpan.FromMilliseconds(Estilo.Movimiento ? 500 : 0);
    parpado.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(si ? 0.12 : 1, ms));
    suenos.BeginAnimation(OpacityProperty, new DoubleAnimation(si ? 1 : 0, ms));
  }
  // Un salto de alegría cuando termina algo que se le ha pedido.
  public void Celebrar() {
    if (!Estilo.Movimiento) return;
    var salto = Va(0, -9, 150); salto.RepeatBehavior = new RepeatBehavior(2);
    brinco.BeginAnimation(TranslateTransform.YProperty, salto);
  }
  // 0 = entera, 64 = escondida tras la barra.
  public void Subir(double hasta) {
    if (hasta == altura) return;
    var antes = altura;
    altura = hasta;
    if (!Estilo.Movimiento) { alto.BeginAnimation(TranslateTransform.YProperty, null); alto.Y = hasta; return; }
    alto.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(hasta, TimeSpan.FromMilliseconds(hasta < antes ? 420 : 260)) {
      EasingFunction = hasta < antes ? (IEasingFunction)new BackEase { Amplitude = 0.35, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseIn } });
  }
  public void Saludar() {
    if (!Estilo.Movimiento) return;
    var mano = Va(-95, -150, 190); mano.RepeatBehavior = new RepeatBehavior(4);
    brazo.BeginAnimation(RotateTransform.AngleProperty, mano);
    var salto = Va(0, -5, 170); salto.RepeatBehavior = new RepeatBehavior(2);
    brinco.BeginAnimation(TranslateTransform.YProperty, salto);
  }
  public void Pensar(bool si) {
    if (si == pensando) return;
    pensando = si;
    if (!si || !Estilo.Movimiento) { brinco.BeginAnimation(TranslateTransform.YProperty, null); return; }
    var vaiven = Suave(Va(0, -4, 420)); vaiven.RepeatBehavior = RepeatBehavior.Forever;
    brinco.BeginAnimation(TranslateTransform.YProperty, vaiven);
  }
}

// Lo que dice. No quita el foco de lo que se esté haciendo y se va solo.
class Bocadillo : Window {
  readonly Path pico = new Path { Data = Geometry.Parse("M 0,0 H 18 L 9,9 Z"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, -1, 0, 0) };
  readonly StackPanel todo = new StackPanel { Margin = new Thickness(6, 6, 6, 0) };
  public Bocadillo(string titulo, UIElement dentro, double segundos, Action alCerrar) {
    Title = titulo;
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    AllowsTransparency = true; Background = Brushes.Transparent; MaxWidth = 340; SizeToContent = SizeToContent.WidthAndHeight;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    BarraWindows.SinFoco(this);
    var caja = new Border { Child = Ui.ConCruz(dentro, () => { Close(); alCerrar(); }), CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Padding = new Thickness(14, 10, 8, 10) };
    caja.SetResourceReference(Border.BackgroundProperty, "Panel");
    caja.SetResourceReference(Border.BorderBrushProperty, "Borde");
    pico.SetResourceReference(Shape.FillProperty, "Panel");
    todo.Children.Add(caja);
    todo.Children.Add(pico);
    Content = todo;
    var fuera = new DispatcherTimer { Interval = TimeSpan.FromSeconds(segundos) };
    fuera.Tick += (s, e) => { if (!IsMouseOver) Close(); };
    Loaded += (s, e) => { fuera.Start(); Estilo.Aparecer(todo, 0, 10); };
    Closed += (s, e) => fuera.Stop();
  }
  // Encima de la mascota, sin salirse, con el pico apuntándola.
  public static Point Encima(Rect figura, Size mio, Rect zona) {
    double x = figura.Left + figura.Width / 2 - mio.Width / 2;
    return new Point(Math.Max(zona.Left + 6, Math.Min(zona.Right - mio.Width - 6, x)), Math.Max(zona.Top + 6, figura.Top - mio.Height));
  }
  public void Colocar(Rect figura, Size mio, Rect zona) {
    var p = Encima(figura, mio, zona);
    Left = p.X; Top = p.Y;
    pico.Margin = new Thickness(Math.Max(14, Math.Min(mio.Width - 44, figura.Left + figura.Width / 2 - p.X - 15)), -1, 0, 0);
  }
}

class VentanaSol : Window {
  readonly Ventana v;
  readonly Button boton = new Button { Cursor = Cursors.Hand, Focusable = false, Margin = new Thickness(0), MinHeight = 0, MinWidth = 0 };
  Figura figura;
  VentanaCharla charla;
  Bocadillo bocadillo;
  Turno visto;          // lo último que ya ha dicho
  string avisado;
  Point agarre, sitio;
  bool cogido, movido, oculto = true, porVoz, delConsejo;
  DateTime sinOido;     // hasta cuándo no se vuelve a probar el micrófono

  public VentanaSol(Ventana ventana) {
    v = ventana;
    Title = "Asistente de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    AllowsTransparency = true; Background = Brushes.Transparent;
    BarraWindows.SinFoco(this);
    // Solo el dibujo: ni marco ni fondo, y por lo transparente se puede pulsar lo de detrás.
    boton.Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
    Content = boton;
    visto = Cerebro.Turnos.LastOrDefault();
    Rehacer();

    // Se arrastra a mano: DragMove no funciona bien en ventanas que no cogen el foco.
    boton.PreviewMouseLeftButtonDown += (s, e) => { cogido = true; movido = false; agarre = PointToScreen(e.GetPosition(this)); sitio = new Point(Left, Top); };
    boton.PreviewMouseMove += (s, e) => {
      if (!cogido || e.LeftButton != MouseButtonState.Pressed) return;
      var ahora = PointToScreen(e.GetPosition(this));
      var m = PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice;
      double x = (ahora.X - agarre.X) * m.M11, y = (ahora.Y - agarre.Y) * m.M22;
      if (!movido && Math.Abs(x) + Math.Abs(y) < 5) return;
      movido = true;
      Callar();
      Left = sitio.X + x; Top = sitio.Y + y;
    };
    boton.PreviewMouseLeftButtonUp += (s, e) => { cogido = false; if (movido) Caer(); };
    boton.Click += (s, e) => { if (movido) { movido = false; return; } Ui.Intentar(Tocar); };
    boton.MouseEnter += (s, e) => { Opacity = 1; Postura(); };
    boton.MouseLeave += (s, e) => Opacity = Sol.Actual.Opacidad / 100.0;
    AllowDrop = true;
    DragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
    Drop += (s, e) => Charla.Soltado(e, v);

    var menu = new ContextMenu();
    Action<string, Action> entrada = (texto, accion) => { var m = new MenuItem { Header = texto }; m.Click += (s, e) => Ui.Intentar(accion); menu.Items.Add(m); };
    entrada("Escribirle", () => v.AbrirAsistente());
    entrada("Revisar mi equipo", () => Cerebro.Cumplir("hacer:revisar", v));
    entrada("Personalizar", () => { v.Mostrar(); v.Ir(Ventana.PaginaDeSol); });
    entrada("Quitar la mascota", () => { Sol.Cambiar(a => a.Visible = false); v.Escritorio(); });
    boton.ContextMenu = menu;

    Sol.Cambiado += Rehacer;
    Cerebro.Cambio += Mirar;
    Cerebro.Creciendo += Crecer;
    Closed += (s, e) => { Sol.Cambiado -= Rehacer; Cerebro.Cambio -= Mirar; Cerebro.Creciendo -= Crecer; Voz.DejarDeEsperar(); Callar(); if (charla != null) charla.Close(); };
  }
  void Rehacer() {
    var a = Sol.Actual;
    double lado = a.Tamano == "Pequeño" ? 60 : a.Tamano == "Grande" ? 108 : 80;
    Width = Height = lado;
    if (figura == null) { figura = new Figura(lado) { Viva = true }; figura.Subir(64); boton.Content = figura; }
    figura.Width = figura.Height = lado;
    figura.Pintar();
    AutomationProperties.SetName(boton, a.Nombre + ", asistente");
    Opacity = a.Opacidad / 100.0;
    Voz.DejarDeEsperar();   // puede haber cambiado de nombre
    Colocar();
    Postura();
    figura.Pensar(Cerebro.Pensando);
  }

  // Sale entera cuando hace falta; el resto del tiempo, como haya elegido la persona.
  void Postura() {
    var r = Sol.Actual.Reposo;
    bool fuera = bocadillo != null || cogido || boton.IsMouseOver || Voz.Escuchando || Cerebro.Pensando || r == Sol.Reposos[1] || (Consejero.Actual != null && r != Sol.Reposos[2]);
    figura.Subir(fuera ? 0 : r == Sol.Reposos[2] ? 64 : 23);
  }

  // Siempre de pie en el borde de abajo, aunque cambie la pantalla. -1 = a la derecha.
  public static Point Sitio(double x, double lado, Rect zona) {
    return new Point(x < 0 ? zona.Right - lado - 24 : Math.Max(zona.Left + 4, Math.Min(zona.Right - lado - 4, x)), zona.Bottom - lado);
  }
  static Rect Zona() {
    var z = SystemParameters.WorkArea;
    var abajo = Math.Min(z.Bottom, SystemParameters.PrimaryScreenHeight - 48);   // la barra propia no siempre reserva su sitio
    return new Rect(z.Left, z.Top, z.Width, abajo - z.Top);
  }
  public void Colocar() {
    var p = Sitio(Sol.Actual.X, Width, Zona());
    Left = p.X; Top = p.Y;
  }
  // Al soltarla cae hasta la barra y se queda ahí.
  void Caer() {
    var desde = Top;
    var p = Sitio(Math.Max(0, Left), Width, Zona());
    Sol.Actual.X = p.X;
    Sol.Guardar();
    Left = p.X; Top = p.Y;
    if (Estilo.Movimiento && desde < p.Y) BeginAnimation(TopProperty, new DoubleAnimation(desde, p.Y, TimeSpan.FromMilliseconds(450)) { EasingFunction = new BounceEase { Bounces = 2, Bounciness = 3.5 }, FillBehavior = FillBehavior.Stop });
  }

  // ---------- hablar ----------
  void Tocar() {
    if (Voz.Escuchando) { Voz.Parar(); return; }
    if (Consejero.Actual != null && bocadillo == null) { Avisar(Consejero.Actual); return; }
    if (Voz.Puede) Oir(true); else v.AbrirAsistente();   // sin micrófono, por escrito
  }
  void Oir(bool conBocadillo) {
    try {
      Voz.Escuchar(t => {
        if (t == null) { if (conBocadillo) Decir(Frase("No te he entendido. Tócame y prueba otra vez, o escríbemelo."), 7, Botones(new Turno())); return; }
        if (t.Length == 0) { Callar(); return; }
        porVoz = true;
        Cerebro.Decir(t, v);
      }, () => { Postura(); if (conBocadillo && bocadillo != null && Oreja.Lista) Decir(Frase("Un momento…"), 30); });
    } catch (InvalidOperationException ex) { Decir(Frase(ex.Message), 7, Botones(new Turno())); return; }
    if (conBocadillo && Voz.Escuchando) Decir(Frase("Te escucho…"), 15);
  }
  static TextBlock Frase(string t) { return new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap, LineHeight = 19 }; }
  WrapPanel Botones(Turno t) {
    var fila = Charla.Botones(t, v, o => Callar());
    fila.Margin = new Thickness(0, 8, 0, -6);
    Ui.Boton(fila, "Escribir", () => { Callar(); v.AbrirAsistente(); });
    return fila;
  }
  // La crucecita: fuera, sin hacer nada. Si era un aviso no se repite en unas horas; si estaba contestando, la respuesta queda en la conversación.
  Turno ignorado;
  static Turno Pregunta { get { return Cerebro.Turnos.LastOrDefault(x => x.Mio); } }
  void Ignorar() {
    if (delConsejo) { delConsejo = false; Consejero.AhoraNo(); Cerebro.Avisar(); }
    else if (Cerebro.Pensando) ignorado = Pregunta;
  }
  void Callar() { if (bocadillo != null) bocadillo.Close(); }
  void Decir(UIElement que, double segundos, UIElement debajo = null) {
    var dentro = new StackPanel();
    dentro.Children.Add(que);
    if (debajo != null) dentro.Children.Add(debajo);
    Callar();
    delConsejo = false;
    var b = bocadillo = new Bocadillo("Aviso de " + Sol.Actual.Nombre, dentro, segundos, Ignorar);
    b.Closed += (s, e) => { if (bocadillo == b) bocadillo = null; };
    b.SizeChanged += (s, e) => b.Colocar(new Rect(Left, Top, Width, Height), e.NewSize, Zona());
    b.Show();
    Postura();
  }
  // El mismo aviso que en la conversación, sin su recuadro: ya tiene el del bocadillo.
  public static Border Dicho(Consejo c, Ventana v, Action callar) {
    var tarjeta = Charla.Tarjeta(c, v, callar, callar);
    tarjeta.Margin = tarjeta.Padding = new Thickness(0);
    tarjeta.Background = null;
    return tarjeta;
  }
  void Avisar(Consejo c) {
    Decir(Dicho(c, v, Callar), 30);
    delConsejo = true;
    figura.Saludar();
    if (Sol.Actual.Voz) Voz.Hablar(c.Texto);
  }
  // La IA va escribiendo: se enseña según llega, sin esperar al final.
  Turno creciendo;
  TextBlock alCrecer;
  void Crecer(Turno t) {
    if (oculto || v.CharlaALaVista || ignorado != null && ignorado == Pregunta) return;
    if (creciendo != t || bocadillo == null) {
      creciendo = t;
      alCrecer = new TextBlock { TextWrapping = TextWrapping.Wrap };
      Decir(new ScrollViewer { Content = alCrecer, MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, 200);
    }
    alCrecer.Text = t.Texto;
    ((ScrollViewer)alCrecer.Parent).ScrollToEnd();
  }
  // Lo que contesta sale aquí si la conversación no está a la vista en otro sitio.
  void Mirar() {
    figura.Pensar(Cerebro.Pensando);
    var t = Cerebro.Turnos.LastOrDefault();
    if (oculto || v.CharlaALaVista) { visto = t; Callar(); return; }
    if (delConsejo && Consejero.Actual == null) Callar();
    if (ignorado != null && ignorado == Pregunta) { if (!Cerebro.Pensando) { ignorado = null; visto = t; } Postura(); return; }
    if (t == null || t == visto) { Postura(); return; }
    if (Cerebro.Pensando) { if (bocadillo == null || creciendo != t) Decir(Frase("Un momento…"), 200); }
    else if (!t.Mio && t.Texto.Length > 0) {
      visto = t;
      var dentro = new StackPanel();
      dentro.Children.Add(new ScrollViewer { Content = Frase(t.Texto), MaxHeight = 280, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
      if (t.Datos.Length > 0) { var nota = new TextBlock { Text = "Respuesta de la IA, puede equivocarse.", FontSize = 11.5, Margin = new Thickness(0, 6, 0, 0) }; nota.SetResourceReference(TextBlock.ForegroundProperty, "Suave"); dentro.Children.Add(nota); }
      if (System.Text.RegularExpressions.Regex.IsMatch(t.Texto, @"^(Hecho|Listo|He liberado|Borrad|Quitad)")) figura.Celebrar();
      Decir(dentro, Math.Max(t.Botones.Count > 0 ? 25 : 8, t.Texto.Split(' ').Length * 0.45), Botones(t));
      // Si ha preguntado algo a quien le hablaba, espera la respuesta también de viva voz.
      if (porVoz && t.Botones.Any(b => b[1] == "si")) Oir(false);
      porVoz = false;
    }
  }

  // ---------- la conversación en su ventana, para quien no usa la islita ----------
  public bool Abierta { get { return charla != null; } }
  public VentanaCharla Abrir(string pregunta) {
    Callar();
    if (charla == null) {
      charla = new VentanaCharla(v);
      var p = VentanaCharla.Junto(new Rect(Left, Top, Width, Height), new Size(charla.Width, charla.Height), Zona());
      charla.Left = p.X; charla.Top = p.Y;
      charla.Closed += (s, e) => charla = null;
      charla.Show();
    }
    charla.Activate();
    if (!String.IsNullOrEmpty(pregunta)) Cerebro.Decir(pregunta, v);
    return charla;
  }

  // Cada segundo, junto con la barra y la islita.
  public void Actualizar(bool pantallaCompleta) {
    oculto = pantallaCompleta || !v.ConMascota;
    if (pantallaCompleta && charla != null) charla.Close();
    if (oculto || v.CharlaALaVista) Callar();
    Visibility = oculto ? Visibility.Hidden : Visibility.Visible;
    if (oculto || !Sol.Actual.Oir) Voz.DejarDeEsperar();
    else if (DateTime.Now > sinOido) {
      try { Voz.Esperar(Sol.Actual.Nombre, () => Ui.Intentar(() => Oir(true))); }
      catch (InvalidOperationException ex) { sinOido = DateTime.Now.AddMinutes(1); Registro.Anotar("Escuchar el nombre: " + ex.Message); }
    }
    if (oculto) return;
    Postura();
    var c = Consejero.Actual;
    if (c == null) avisado = null;
    if (v.CharlaALaVista || bocadillo != null || Voz.Escuchando || Cerebro.Pensando) return;
    if (!Sol.Actual.Presentado) { Sol.Actual.Presentado = true; Sol.Guardar(); Avisar(Saludo); delConsejo = false; return; }
    if (c == null || c.Id == avisado) return;
    avisado = c.Id;
    Avisar(c);
  }
  public static Consejo Saludo { get { return new Consejo { Id = "hola", Boton = "Primeros pasos", Orden = "util:primeros",
    Texto = "¡Hola! Soy " + Sol.Actual.Nombre + ". Tócame y háblame, o escríbeme en la islita de arriba. Si le pasa algo a tu equipo, saldré a avisarte. ¿Lo dejamos a tu gusto? Es un momento." }; } }
}
