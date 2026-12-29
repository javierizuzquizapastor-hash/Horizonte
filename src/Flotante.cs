// La conversación con el asistente, en la islita o en su ventana.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

// La conversación. La misma en la ventana del asistente y en la islita.
class Charla : DockPanel {
  readonly Ventana v;
  readonly StackPanel lista = new StackPanel();
  readonly ScrollViewer visor;
  readonly StackPanel aviso = new StackPanel();
  readonly WrapPanel chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
  readonly bool pequena;
  Turno antes;       // en la islita, una conversación de hace rato no ocupa sitio al abrirla
  FrameworkElement principio;  // donde empieza lo último: una respuesta larga se lee desde ahí
  Button micro;
  TextBlock pensando;
  readonly RadioButton delPc = new RadioButton { Content = "Mi PC" }, general = new RadioButton { Content = "Chat" };
  Turno creciendo;
  TextBlock textoCreciendo;
  public readonly TextBox Caja = new TextBox { MaxLength = 600 };
  public Action AlIrse = () => { };   // un botón que abre otra cosa

  public Charla(Ventana ventana, double alto = double.PositiveInfinity) {
    v = ventana;
    pequena = !double.IsInfinity(alto);
    if (pequena && (DateTime.Now - Cerebro.Ultima).TotalMinutes > 5) antes = Cerebro.Turnos.LastOrDefault();
    LastChildFill = true;
    var cuales = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
    SetDock(cuales, Dock.Top);
    Children.Add(cuales);
    foreach (var x in new[] { delPc, general }) {
      x.GroupName = "chat" + GetHashCode(); x.FontSize = 12.5; x.MinHeight = 30; x.Padding = new Thickness(12, 4, 12, 5); x.Margin = new Thickness(0, 0, 6, 0);
      cuales.Children.Add(x);
    }
    delPc.ToolTip = "Órdenes y preguntas sobre este equipo, y también de cualquier tema";
    general.ToolTip = "Dudas de cualquier tema, el tiempo y lo que haya en internet";
    delPc.Checked += (s, e) => { if (Cerebro.General) { antes = null; Cerebro.Cambiar(false); } };
    general.Checked += (s, e) => { if (!Cerebro.General) { antes = null; Cerebro.Cambiar(true); } };
    SetDock(aviso, Dock.Top);
    Children.Add(aviso);

    var abajo = new DockPanel();
    var enviar = Ui.Icono(abajo, "\uE724", "Enviar", Enviar);
    enviar.Margin = new Thickness(6, 0, 0, 0);
    SetDock(enviar, Dock.Right);
    micro = Ui.Icono(abajo, "\uE720", "Hablar en vez de escribir", Dictar);
    micro.Margin = new Thickness(6, 0, 0, 0);
    SetDock(micro, Dock.Right);
    AutomationProperties.SetName(Caja, "Escribe al asistente");
    Caja.Margin = new Thickness(0);
    Caja.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Enviar(); e.Handled = true; } };
    Caja.TextChanged += (s, e) => { if (Caja.Text.Length == 1 && !Cerebro.Pensando) IA.Preparar(Cerebro.General); };
    Ui.Pista(abajo, Caja, "Pregunta o pide algo…");
    SetDock(abajo, Dock.Bottom);
    Children.Add(abajo);
    SetDock(chips, Dock.Bottom);
    Children.Add(chips);

    visor = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = alto };
    Children.Add(visor);
    // Solo escucha mientras está a la vista: así no se acumulan copias.
    Loaded += (s, e) => { Cerebro.Cambio -= Pintar; Cerebro.Creciendo -= Crecer; Cerebro.Cambio += Pintar; Cerebro.Creciendo += Crecer; Pintar(); };
    Unloaded += (s, e) => { Cerebro.Cambio -= Pintar; Cerebro.Creciendo -= Crecer; };
    AllowDrop = true;
    Background = Brushes.Transparent;
    Drop += (s, e) => Soltado(e, v);
    Caja.PreviewDragOver += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } };
    Caja.PreviewDrop += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { Soltado(e, v); e.Handled = true; } };
  }
  public static void Soltado(DragEventArgs e, Ventana v) {
    var f = e.Data.GetData(DataFormats.FileDrop) as string[];
    if (f == null || f.Length == 0) return;
    foreach (var x in f.Take(3)) Cerebro.Cumplir("hacer:archivo|" + x, v);
  }
  void Enviar() {
    var t = Caja.Text.Trim();
    if (t.Length == 0) return;
    Caja.Text = "";
    Cerebro.Decir(t, v);
  }
  void Dictar() {
    Voz.Escuchar(t => Cerebro.Decir(t, v), () => { micro.ClearValue(Control.BackgroundProperty); micro.ToolTip = "Hablar en vez de escribir"; });
    if (!Voz.Escuchando) return;
    micro.SetResourceReference(Control.BackgroundProperty, "Acento");
    micro.ToolTip = "Te escucho. Pulsa para parar.";
  }

  void Crecer(Turno t) {
    if (t != creciendo || textoCreciendo == null) { Pintar(); return; }
    textoCreciendo.Text = t.Texto;
    visor.ScrollToEnd();
  }
  public void Pintar() {
    aviso.Children.Clear();
    (Cerebro.General ? general : delPc).IsChecked = true;
    var consejo = Cerebro.General ? null : Consejero.Actual;
    if (consejo != null) aviso.Children.Add(Tarjeta(consejo, v, () => { if (EsSitio(consejo.Orden)) AlIrse(); }));
    lista.Children.Clear();
    creciendo = null;
    var turnos = Cerebro.Turnos.Skip(antes == null ? 0 : Cerebro.Turnos.IndexOf(antes) + 1).ToList();
    principio = null;
    if (turnos.Count == 0) Ui.Texto(lista, "Hola" + (Sol.Actual.Persona.Length > 0 ? ", " + Sol.Actual.Persona : "") + (Cerebro.General ? ". Pregúntame lo que quieras: el tiempo, una duda o algo que haya en internet." : ". Pídeme algo con tus palabras, pregúntame lo que quieras o arrastra aquí un archivo para comprobarlo."));
    foreach (var t in turnos.Skip(Math.Max(0, turnos.Count - (pequena ? 8 : 40)))) Uno(t);
    if (Cerebro.Pensando) { pensando = Ui.Texto(lista, turnos.Count > 0 && Consumiendo(turnos.Last()) ? "Pensando…" : "Trabajando…"); }
    chips.Children.Clear();
    if (!Cerebro.Pensando && (turnos.Count == 0 || turnos.Last().Botones.Count == 0)) {
      if (Cerebro.General) foreach (var f in new[] { "Qué tiempo hace hoy", "Cuéntame una curiosidad", "Recomiéndame una película" }.Take(pequena ? 2 : 3)) { var x = f; Chip(x, () => Cerebro.Decir(x, v)); }
      else foreach (var id in Sol.Actual.Chips.Take(pequena ? 2 : 6)) { var a = Acciones.De(id); if (a != null) Chip(a.Nombre, () => Cerebro.Cumplir("hacer:" + a.Id, v)); }
      if (!pequena && !Cerebro.General) foreach (var r in Sol.Actual.Rutinas) { var f = r.Frase; Chip(Sol.Mayuscula(f), () => Cerebro.Decir(f, v)); }
    }
    Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => {
      if (principio == null || Cerebro.Pensando || !principio.IsDescendantOf(lista)) visor.ScrollToEnd();
      else visor.ScrollToVerticalOffset(principio.TranslatePoint(new Point(0, 0), lista).Y);
    }));
  }
  static bool Consumiendo(Turno t) { return !t.Mio && t.Texto.Length == 0; }
  void Chip(string texto, Action a) { var b = Ui.Boton(chips, texto, a); b.FontSize = 12; b.Padding = new Thickness(10, 4, 10, 5); b.MinHeight = 28; }

  void Uno(Turno t) {
    var texto = new TextBlock { Text = t.Texto, TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
    if (t.Mio) {
      var caja = new Border { Child = texto, CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 7), Margin = new Thickness(48, 4, 0, 10), HorizontalAlignment = HorizontalAlignment.Right };
      caja.SetResourceReference(Border.BackgroundProperty, "Elevado");
      lista.Children.Add(caja);
      if (Cerebro.Turnos.Skip(Cerebro.Turnos.Count - 2).Contains(t)) principio = caja;
      return;
    }
    texto.Margin = new Thickness(0, 0, 12, 8);
    lista.Children.Add(texto);
    if (principio == null && t == Cerebro.Turnos.Last()) principio = texto;
    if (t == Cerebro.Turnos.Last() && Cerebro.Pensando) { creciendo = t; textoCreciendo = texto; }
    if (t.Botones.Count > 0) {
      var fila = Botones(t, v, orden => { if (EsSitio(orden)) AlIrse(); }, pequena ? 3 : int.MaxValue);
      fila.Margin = new Thickness(0, 0, 0, 6);
      lista.Children.Add(fila);
    }
    if (t.Datos.Length > 0) {
      var ver = new Expander { Header = "Respuesta de la IA, puede equivocarse. Ver qué datos ha usado", FontSize = 11.5, Margin = new Thickness(0, -4, 0, 10) };
      ver.SetResourceReference(Control.ForegroundProperty, "Suave");
      ver.Content = new TextBlock { Text = t.Datos, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
      lista.Children.Add(ver);
    }
  }

  // Solo lo que abre otra cosa quita la conversación de en medio; lo demás se hace y se cuenta aquí mismo.
  static bool EsSitio(string orden) { return orden != null && !orden.StartsWith("hacer:") && !orden.StartsWith("varias:") && !orden.StartsWith("deshacer:") && !orden.StartsWith("ia:") && !orden.StartsWith("pc:") && orden != "si" && orden != "no"; }
  public static WrapPanel Botones(Turno t, Ventana v, Action<string> alPulsar, int max = int.MaxValue) {
    var fila = new WrapPanel();
    int van = 0;
    foreach (var b in t.Botones) {
      var orden = b[1];
      var boton = Ui.Boton(fila, "", () => { alPulsar(orden); Cerebro.Cumplir(orden, v); });
      boton.Content = new TextBlock { Text = b[0], TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 260 };
      AutomationProperties.SetName(boton, b[0]);
      if (orden == "si") boton.Style = Estilo.De("Principal");
      if (++van > max) boton.Visibility = Visibility.Collapsed;
    }
    if (van > max) {
      Button mas = null;
      mas = Ui.Boton(fila, "Más…", () => { mas.Visibility = Visibility.Collapsed; foreach (UIElement b in fila.Children) if (b != mas) b.Visibility = Visibility.Visible; });
    }
    return fila;
  }
  public static Border Tarjeta(Consejo c, Ventana v, Action alIrse, Action alNo = null) {
    var caja = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 10, 6, 4), Margin = new Thickness(0, 0, 0, 10) };
    caja.SetResourceReference(Border.BackgroundProperty, "Elevado");
    var dentro = new StackPanel();
    dentro.Children.Add(new TextBlock { Text = c.Texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 6, 8) });
    var fila = new WrapPanel();
    if (c.Boton != null) Ui.Boton(fila, c.Boton, () => { Consejero.AhoraNo(); alIrse(); Cerebro.Cumplir(c.Orden, v); }).Style = Estilo.De("Principal");
    Ui.Boton(fila, c.No, () => { Consejero.AhoraNo(); if (alNo != null) alNo(); if (c.OrdenNo != null) Cerebro.Cumplir(c.OrdenNo, v); else Cerebro.Avisar(); });
    dentro.Children.Add(fila);
    if (alNo != null) caja.Child = dentro;   // en el bocadillo, que ya lleva la suya
    else caja.Child = Ui.ConCruz(dentro, () => { Consejero.AhoraNo(); Cerebro.Avisar(); });
    return caja;
  }
}

class VentanaCharla : Window {
  public readonly Charla Charla;
  readonly Border fondo;
  public VentanaCharla(Ventana v) {
    Title = Sol.Actual.Nombre + ", asistente de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
    AllowsTransparency = true; Background = Brushes.Transparent;
    Width = 400; Height = Math.Min(560, SystemParameters.WorkArea.Height - 40);
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13.5; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    var todo = new DockPanel { Margin = new Thickness(16, 12, 14, 14) };
    var cabeza = new DockPanel { Margin = new Thickness(0, 0, 0, 10), Background = Brushes.Transparent, LastChildFill = true };
    Action<string, string, Action> icono = (g, n, a) => {
      var b = Ui.Icono(cabeza, g, n, a);
      b.Margin = new Thickness(2, 0, 0, 0); b.Style = Estilo.De("Plano"); b.MinWidth = 34; b.Padding = new Thickness(6, 4, 6, 4);
      DockPanel.SetDock(b, Dock.Right);
    };
    icono("\uE711", "Cerrar", Close);
    icono("\uE713", "Personalizar el asistente", () => { v.Mostrar(); v.Ir(Ventana.PaginaDeSol); });
    icono("\uE74D", "Borrar esta conversación", () => Cerebro.Olvidar(true));
    cabeza.Children.Add(new TextBlock { Text = Sol.Actual.Nombre, FontSize = 16, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
    cabeza.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
    DockPanel.SetDock(cabeza, Dock.Top);
    todo.Children.Add(cabeza);
    Charla = new Charla(v);
    todo.Children.Add(Charla);
    fondo = new Border { Child = todo, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
    fondo.SetResourceReference(Border.BackgroundProperty, "Panel");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = fondo;
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    Loaded += (s, e) => { Activate(); Charla.Caja.Focus(); Estilo.Aparecer(fondo, 0, 16); };
    Closed += (s, e) => { Voz.Parar(); Voz.Callar(); IA.Cancelar(); };
  }
  // Al lado de la figura, sin salirse de la pantalla.
  public static Point Junto(Rect figura, Size mio, Rect zona) {
    double x = figura.Left + figura.Width / 2 > zona.Left + zona.Width / 2 ? figura.Left - mio.Width - 10 : figura.Right + 10;
    double y = figura.Bottom - mio.Height;
    return new Point(Math.Max(zona.Left + 6, Math.Min(zona.Right - mio.Width - 6, x)), Math.Max(zona.Top + 6, Math.Min(zona.Bottom - mio.Height - 6, y)));
  }
}
