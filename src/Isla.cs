// La islita de arriba: una pastilla con la hora que se abre en un panel con los módulos que cada uno elija.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

class VentanaIsla : Window {
  public static readonly string[][] Modulos = {
    new[] { "ia", "Asistente (IA)" }, new[] { "equipo", "Datos y temperaturas del equipo" }, new[] { "sonido", "Volumen" },
    new[] { "musica", "Música y vídeo" }, new[] { "energia", "Brillo y energía" }, new[] { "juego", "Modo juego" },
    new[] { "avisos", "Alarmas y temporizadores" }, new[] { "nota", "Nota rápida" } };
  // Una cosa a la vez: cada pestaña enseña lo suyo, y solo si se ha elegido tenerlo.
  static readonly string[] Mandos = { "juego", "sonido", "musica", "energia" };
  static readonly string[][] Pestanas = { new[] { "ia", "Asistente", "\uE8BD" }, new[] { "mandos", "Controles", "\uE9E9" }, new[] { "equipo", "Tu equipo", "\uE950" },
    new[] { "avisos", "Alarmas y temporizadores", "\uEA8F" }, new[] { "nota", "Nota", "\uE70B" } };
  string elegida = "";

  readonly Ventana v;
  readonly Button pastilla = new Button { HorizontalAlignment = HorizontalAlignment.Center, MinWidth = 76, MinHeight = 28, Padding = new Thickness(14, 2, 14, 3), Margin = new Thickness(0) };
  readonly TextBlock textoPastilla = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
  readonly System.Windows.Shapes.Ellipse punto = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed };
  readonly StackPanel panel = new StackPanel { Width = 288, Margin = new Thickness(12, 2, 12, 10) };
  readonly ScrollViewer visor = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
  readonly Border fondo;
  Monitor monitor;
  Charla charla;
  DispatcherTimer medidor;
  DateTime ultimaMedida;
  string datosPastilla = "";
  volatile string cancion = "";
  volatile bool mirando;
  DateTime ultimaCancion;

  [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int indice);
  [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr w, int indice, int valor);

  public VentanaIsla(Ventana ventana) {
    v = ventana;
    Title = "Islita de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    AllowsTransparency = true; Background = Brushes.Transparent;
    Width = 320; SizeToContent = SizeToContent.Height;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    BarraWindows.SinFoco(this);

    fondo = new Border { CornerRadius = new CornerRadius(0, 0, 14, 14), HorizontalAlignment = HorizontalAlignment.Center, BorderThickness = new Thickness(1, 0, 1, 1) };
    fondo.SetResourceReference(Border.BackgroundProperty, "Panel");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    var todo = new DockPanel();
    pastilla.Style = Estilo.De("Plano");
    var dentro = new StackPanel { Orientation = Orientation.Horizontal };
    textoPastilla.Text = DateTime.Now.ToString("HH:mm");
    punto.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "Acento");
    dentro.Children.Add(textoPastilla);
    dentro.Children.Add(punto);
    pastilla.Content = dentro;
    AutomationProperties.SetName(pastilla, "Controles rápidos");
    DockPanel.SetDock(pastilla, Dock.Top);
    // Lo que se suelta en la hora se queda en «Archivos a mano».
    pastilla.AllowDrop = true; pastilla.ToolTip = "Suelta aquí archivos para tenerlos a mano";
    pastilla.Drop += (s, e) => Ui.Intentar(() => { var fs = e.Data.GetData(DataFormats.FileDrop) as string[]; if (fs != null) { Estante.Poner(fs); Caja.Reabrir("estante", v); } });
    todo.Children.Add(pastilla);
    visor.Content = panel;
    todo.Children.Add(visor);
    fondo.Child = todo;
    Content = fondo;
    Colocar();
    pastilla.Click += (s, e) => { if (Abierta) Plegar(); else Desplegar(); };
    Deactivated += (s, e) => Plegar();
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Plegar(); };
    Closed += (s, e) => { Parar(); if (monitor != null) lock (monitor) monitor.Dispose(); };
  }

  public void Colocar() {
    var sitio = v.Pref.IslaSitio;
    // A la derecha deja libres los botones de cerrar de las ventanas.
    Left = sitio == "Izquierda" ? 12 : (SystemParameters.PrimaryScreenWidth - Width) / (sitio == "Derecha" ? 1 : 2) - (sitio == "Derecha" ? 160 : 0);
    Top = 0;
    if (fondo != null) fondo.HorizontalAlignment = sitio == "Izquierda" ? HorizontalAlignment.Left : sitio == "Derecha" ? HorizontalAlignment.Right : HorizontalAlignment.Center;
    MaxHeight = SystemParameters.WorkArea.Height - 20;
  }
  // Hablar con la mascota por escrito: se abre con la caja lista.
  public bool ConCharla { get { return Visibility == Visibility.Visible && v.Pref.IslaModulos.Contains("ia"); } }
  public void Hablar(string pregunta) {
    elegida = "ia";
    if (Abierta) { if (charla == null) Llenar(); Foco(true); } else Desplegar();
    Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { if (charla != null) charla.Caja.Focus(); }));
    if (!String.IsNullOrEmpty(pregunta)) Cerebro.Decir(pregunta, v);
  }
  public bool Abierta { get { return visor.Visibility == Visibility.Visible; } }

  // Para poder escribir hace falta tener el foco; plegada vuelve a no quitarlo.
  void Foco(bool puede) {
    var w = new WindowInteropHelper(this).Handle;
    if (w == IntPtr.Zero) return;
    var estilo = GetWindowLong(w, -20);
    SetWindowLong(w, -20, puede ? estilo & ~0x08000000 : estilo | 0x08000000);
    if (puede) Activate();
  }
  public void Desplegar() {
    Ui.Intentar(Llenar);
    // Al saber su tamaño y antes de que la ventana se agrande: si no, se vería entera un instante.
    SizeChangedEventHandler crecer = null;
    crecer = (s, e) => { fondo.SizeChanged -= crecer; Estilo.Crecer(fondo, e.PreviousSize); };
    fondo.SizeChanged += crecer;
    visor.Visibility = Visibility.Visible;
    UpdateLayout();
    Foco(true);
  }
  public void Plegar() {
    if (!Abierta) return;
    visor.Visibility = Visibility.Collapsed;
    fondo.Clip = null;
    Parar();
    Foco(false);
  }
  void Parar() { if (medidor != null) medidor.Stop(); medidor = null; }

  // Lo que casi nunca se toca va en el botón de ajustes, no a la vista.
  void Menu(Button b) {
    var m = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
    Action<string, Action> entrada = (texto, accion) => { var x = new MenuItem { Header = texto }; x.Click += (s, e) => Ui.Intentar(accion); m.Items.Add(x); };
    for (int i = 0; i < IA.Modos.Length; i++) { int n = i; entrada((IA.Modo() == n ? "✓  " : "     ") + "Asistente: " + Char.ToLower(IA.Modos[n][0]) + IA.Modos[n].Substring(1), () => { v.PonerModo(n); Llenar(); }); }
    entrada("     Elegir qué sale aquí", () => { Plegar(); v.Mostrar(); v.Ir(Ventana.PaginaDeIslas); });
    entrada("     Configuración", () => { Plegar(); v.AbrirConfiguracion(); });
    entrada("     Cerrar Horizon PC por ahora", Application.Current.Shutdown);
    m.IsOpen = true;
  }

  public void Llenar() {
    Parar();
    charla = null;
    panel.Children.Clear();
    var puestos = v.Pref.IslaModulos;
    var hay = Pestanas.Where(p => p[0] == "mandos" ? Mandos.Any(puestos.Contains) : puestos.Contains(p[0])).ToList();
    if (!hay.Any(p => p[0] == elegida)) elegida = hay.Count == 0 ? "" : hay[0][0];
    var fila = new DockPanel { Margin = new Thickness(0, 0, 0, 8), LastChildFill = false };
    Button ajustes = null;
    ajustes = Ui.Icono(fila, "\uE713", "Ajustes de la islita", () => Menu(ajustes));
    ajustes.Style = Estilo.De("Plano"); ajustes.Margin = new Thickness(0);
    DockPanel.SetDock(ajustes, Dock.Right);
    if (hay.Count > 1) foreach (var p in hay) {
      var id = p[0];
      var r = new RadioButton { Content = Estilo.Glifo(p[2]), GroupName = "islita", IsChecked = id == elegida, ToolTip = p[1], MinWidth = 38, MinHeight = 30, Padding = new Thickness(7, 3, 7, 3), Margin = new Thickness(0, 0, 4, 0) };
      AutomationProperties.SetName(r, p[1]);
      r.Checked += (s, e) => { elegida = id; Ui.Intentar(Llenar); };
      fila.Children.Add(r);
    }
    panel.Children.Add(fila);
    var cuerpo = new StackPanel();
    panel.Children.Add(cuerpo);
    try {
      if (elegida == "ia") { charla = new Charla(v, 230) { AlIrse = Plegar }; cuerpo.Children.Add(charla); }
      else if (elegida == "equipo") Equipo(cuerpo);
      else if (elegida == "avisos") ListaDeAvisos.Poner(cuerpo);
      else if (elegida == "nota") Notas.Vista(cuerpo);
      else if (elegida == "mandos") foreach (var id in Mandos.Where(puestos.Contains)) Mando(cuerpo, id);
      else Ui.Texto(cuerpo, "Elige qué quieres tener aquí con el botón de ajustes.");
    } catch (Exception ex) { Registro.Anotar(ex.ToString()); Ui.Texto(cuerpo, ex.Message); }
    if (Abierta) Estilo.Aparecer(cuerpo, 0, 6);
  }
  void Mando(Panel en, string id) {
    if (id == "sonido") { var n = Audio.Nivel(); if (n != null) Ui.Deslizador(en, "Volumen", n.Value, x => Audio.Nivel(x)); }
    else if (id == "musica") Ui.Musica(en);
    else if (id == "energia") Ui.Energia_(en, v);
    else {
      var estorbo = new StackPanel();
      Action mirar = () => { estorbo.Children.Clear(); if (Gaming.Activo) Ui.Estorbo(estorbo); };
      Ui.Interruptor(en, "Modo juego", Gaming.Activo, si => { if (si) Gaming.Activar(null); else Gaming.Desactivar(); mirar(); });
      en.Children.Add(estorbo);
      mirar();
    }
  }

  void Equipo(Panel en) {
    var texto = Ui.Texto(en, "Midiendo…");
    texto.LineHeight = 21;
    if (monitor == null) monitor = new Monitor();
    bool midiendo = false;
    Action medir = async () => {
      if (midiendo) return;
      midiendo = true;
      try {
        var m = await Task.Run(() => { lock (monitor) return monitor.Leer(true); });
        var mayor = m.Procesos.OrderByDescending(p => p.Item3).FirstOrDefault();
        texto.Text = "Procesador al " + Monitor.Pct(m.Cpu) + (m.Gpu == null ? "" : ", gráfica al " + Monitor.Pct(m.Gpu)) +
          "\nMemoria al " + (m.RamTotal == 0 ? "?" : (100 - 100 * m.RamLibre / m.RamTotal).ToString()) + " %, quedan " + Espacio.Tam(m.RamLibre) +
          "\nDisco con " + IA.DiscoGB().ToString("0") + " GB libres" + (mayor == null ? "" : "\nLo que más usa: " + Diagnostico.Quien(mayor.Item1) + " (" + Espacio.Tam(mayor.Item3) + ")") +
          "\n" + (m.Sondas.Count == 0 ? "Temperatura: sin dato" : String.Join("\n", m.Sondas.Take(5).Select(s => s.Corto + ": " + s.Dice)));
      } catch (Exception ex) { if (!Ui.Repetido(ex.Message, DateTime.Now)) Registro.Anotar(ex.ToString()); texto.Text = ex.Message; }
      midiendo = false;
    };
    medidor = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
    medidor.Tick += (s, e) => medir();
    medidor.Start();
    Dispatcher.BeginInvoke(DispatcherPriority.Background, medir);
    var fila = new WrapPanel();
    en.Children.Add(fila);
    Ui.Boton(fila, "¿Por qué va así?", () => { Hablar(null); Cerebro.Cumplir("hacer:gasta", v); });
    Ui.Boton(fila, "Temperaturas", () => { Hablar(null); Cerebro.Cumplir("hacer:temperatura", v); });
  }

  public void Actualizar(bool pantallaCompleta) {
    Visibility = pantallaCompleta ? Visibility.Hidden : Visibility.Visible;
    if (pantallaCompleta) { Plegar(); return; }
    // La pastilla enseña la hora, la cuenta atrás más cercana y, si se quiere, procesador y memoria.
    var texto = DateTime.Now.ToString("HH:mm");
    var aviso = Utiles.Avisos().FirstOrDefault();
    if (aviso != null && (aviso.Cuando.ToUniversalTime() - DateTime.UtcNow).TotalHours < 1) texto += "  ·  " + Utiles.Falta(aviso);
    if (v.Pref.IslaDatos) {
      if ((DateTime.Now - ultimaMedida).TotalSeconds >= 3) {
        ultimaMedida = DateTime.Now;
        if (monitor == null) monitor = new Monitor();
        Muestra m;
        lock (monitor) m = monitor.Leer(false);
        var calor = Calor.Sondas().OrderByDescending(s => s.Nombre == "Tu procesador").FirstOrDefault();   // la del procesador o, si no la hay, la gráfica
        datosPastilla = "  ·  CPU " + Monitor.Pct(m.Cpu) + (calor == null ? "" : "  ·  " + (calor.Nombre == "Tu procesador" ? "" : calor.Nombre == "Tu tarjeta gráfica" ? "Gráfica " : "") + calor.Grados.ToString("0") + " °C") + "  ·  RAM " + (m.RamTotal == 0 ? "?" : (100 - 100 * m.RamLibre / m.RamTotal).ToString()) + " %";
      }
      texto += datosPastilla;
    }
    if (v.Pref.IslaMusica) {
      if (!mirando && (DateTime.Now - ultimaCancion).TotalSeconds >= 4) {
        mirando = true; ultimaCancion = DateTime.Now;
        System.Threading.Tasks.Task.Run(() => { try { cancion = Moderno.Sonando() ?? ""; } catch (Exception ex) { Registro.Anotar("Canción: " + ex.Message); cancion = ""; } mirando = false; });
      }
      if (cancion.Length > 0) texto += "  ·  ♪ " + (cancion.Length > 34 ? cancion.Substring(0, 33) + "…" : cancion);
    }
    if (textoPastilla.Text != texto) textoPastilla.Text = texto;
    punto.Visibility = Consejero.Actual != null ? Visibility.Visible : Visibility.Collapsed;
  }
}
