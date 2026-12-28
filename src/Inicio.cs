// El menú de Horizonte: buscar, lo anclado, todas las aplicaciones y apagar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

class VentanaLanzador : Window {
  readonly Ventana dueno;
  readonly TextBox buscar = new TextBox { FontSize = 15, Margin = new Thickness(0) };
  readonly ListBox lista = new ListBox { Margin = new Thickness(0) };
  readonly WrapPanel anclado = new WrapPanel();
  readonly StackPanel zonaAnclado = new StackPanel();
  readonly TextBlock rotulo = new TextBlock { FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 10, 0, 6) };
  static readonly Dictionary<string, ImageSource> iconos = new Dictionary<string, ImageSource>();
  bool cerrando, ocupado;
  static volatile List<string> archivos = new List<string>();   // valen un minuto: abrir el menú varias veces no recorre el disco otra vez
  static DateTime leidos;

  // Sitios de Windows y de Horizonte que también salen al buscar.
  static readonly string[][] Sitios = {
    new[] { "Configuración", "horizonte:configuracion", "ajustes pantalla energia raton fondo color" },
    new[] { "Configuración de Windows", "ms-settings:", "ajustes de windows" },
    new[] { "Wi-Fi e Internet", "ms-availablenetworks:", "wifi red internet" },
    new[] { "Bluetooth", "ms-settings:bluetooth", "auriculares" },
    new[] { "Sonido", "ms-settings:sound", "altavoz microfono volumen" },
    new[] { "Impresoras", "ms-settings:printers", "imprimir" },
    new[] { "Actualizaciones de Windows", "ms-settings:windowsupdate", "actualizar" },
    new[] { "Cuenta y contraseña", "ms-settings:yourinfo", "usuario clave" },
  };

  public VentanaLanzador(Ventana v) {
    dueno = v;
    Title = "Lanzador de Horizon PC";
    var area = Lugar.Area(Lugar.Actual);
    Width = 600; Height = Math.Min(660, area.Height - 16);
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false;
    AllowsTransparency = true; Background = Brushes.Transparent;
    Left = v.Pref.BarraPropia && VentanaBarra.AIzquierda ? area.Left + 8 : area.Left + (area.Width - Width) / 2;   // encima de su botón
    Top = area.Bottom - Height - 8;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13.5; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    Closing += (s, e) => cerrando = true;
    Deactivated += (s, e) => { if (!cerrando && !ocupado) Dispatcher.BeginInvoke(new Action(() => { if (!cerrando) Close(); })); };   // como Inicio: se va al pulsar fuera

    var todo = new DockPanel { Margin = new Thickness(22, 22, 22, 12) };
    var fondo = new Border { Child = todo, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1) };
    fondo.SetResourceReference(Border.BackgroundProperty, "Fondo");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = fondo;

    var arriba = new Grid();
    arriba.Children.Add(buscar);
    var pista = new TextBlock { Text = "Busca aplicaciones, archivos o ajustes", IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0) };
    pista.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    arriba.Children.Add(pista);
    AutomationProperties.SetName(buscar, "Buscar");
    DockPanel.SetDock(arriba, Dock.Top);
    todo.Children.Add(arriba);

    var pie = Pie();
    DockPanel.SetDock(pie, Dock.Bottom);
    todo.Children.Add(pie);

    zonaAnclado.Children.Add(new TextBlock { Text = "Anclado", FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 16, 0, 6) });
    zonaAnclado.Children.Add(anclado);
    DockPanel.SetDock(zonaAnclado, Dock.Top);
    todo.Children.Add(zonaAnclado);
    DockPanel.SetDock(rotulo, Dock.Top);
    todo.Children.Add(rotulo);
    todo.Children.Add(lista);

    buscar.TextChanged += (s, e) => { pista.Visibility = buscar.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Llenar(); };
    lista.MouseLeftButtonUp += (s, e) => {   // en el hueco vacío no se abre nada
      var i = e.OriginalSource is DependencyObject ? ItemsControl.ContainerFromElement(lista, (DependencyObject)e.OriginalSource) as ListBoxItem : null;
      if (i != null) Abrir((string)i.Tag);
    };
    PreviewKeyDown += (s, e) => {
      if (e.Key == Key.Escape) Close();
      else if (e.Key == Key.Enter && !(Keyboard.FocusedElement is Button)) { AbrirElegido(); e.Handled = true; }
      else if (e.Key == Key.Down && buscar.IsKeyboardFocused && lista.Items.Count > 0) { ((ListBoxItem)lista.Items[Math.Max(0, lista.SelectedIndex)]).Focus(); e.Handled = true; }
    };
    PonerAnclado();
    Llenar();
    // Los nombres se leen aparte para que escribir no se atasque; al terminar se repite la búsqueda.
    if ((DateTime.Now - leidos).TotalMinutes >= 1) System.Threading.Tasks.Task.Run(() => {
      var carpetas = new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) };
      archivos = Archivos(carpetas, 4000);
      leidos = DateTime.Now;
      Dispatcher.BeginInvoke(new Action(() => { if (!cerrando && buscar.Text.Length > 0) Llenar(); }));
    });
    Loaded += (s, e) => { Activate(); buscar.Focus(); Estilo.Aparecer(fondo, 0, 24); };
  }

  void Abrir(string id) {
    try {
      if (id == "horizonte:configuracion") { Close(); dueno.AbrirConfiguracion(); return; }
      if (id.StartsWith("hallazgo:", StringComparison.Ordinal)) { Close(); Buscador.Abrir(Buscador.Todo[int.Parse(id.Substring(9))], dueno); return; }
      if (id.StartsWith("ayuda:", StringComparison.Ordinal)) { Close(); dueno.AbrirAsistente(id.Substring(6)); return; }
      // Igual que un doble clic en el Explorador, con sus avisos de Windows.
      if (id.StartsWith("archivo:", StringComparison.Ordinal)) { Lanzador.Uri(id.Substring(8)); Close(); return; }
      if (id.StartsWith("copiar:", StringComparison.Ordinal)) { Clipboard.SetText(id.Substring(7)); Close(); return; }
      if (id.StartsWith("ms-", StringComparison.Ordinal)) Lanzador.Uri(id); else Lanzador.Abrir(id);
      Close();
    } catch (Exception ex) { Ui.Fallo(ex); }
  }
  void AbrirElegido() {
    var i = lista.SelectedItem as ListBoxItem;
    if (i != null) Abrir((string)i.Tag);
  }

  // El menú del botón derecho se hace al pedirlo: hacerlos todos leía del disco una vez por programa.
  void ConMenu(FrameworkElement en, string id) {
    en.ContextMenuOpening += (s, e) => {
      e.Handled = true;
      var m = Menu_(id);
      m.PlacementTarget = en;
      if (e.CursorLeft < 0) m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;   // pedido con el teclado
      m.IsOpen = true;
    };
  }
  ContextMenu Menu_(string id) {
    var m = new ContextMenu();
    var anclar = new MenuItem { Header = Lanzador.Anclados().Contains(id) ? "Quitar del menú" : "Anclar al menú" };
    anclar.Click += (s, e) => { Lanzador.Anclar(id); PonerAnclado(); Llenar(); };
    m.Items.Add(anclar);
    var barra = new MenuItem { Header = Lanzador.EnBarra().Contains(id) ? "Quitar de la barra" : "Anclar a la barra" };
    barra.Click += (s, e) => Ui.Intentar(() => { Lanzador.AnclarBarra(id); dueno.Repintar(); Llenar(); });
    m.Items.Add(barra);
    if (Lanzador.Anclados().Contains(id)) Orden.Entradas(m, "antes", "después", d => { Lanzador.Mover(id, d); PonerAnclado(); });
    m.Opened += (s, e) => ocupado = true;
    m.Closed += (s, e) => ocupado = false;
    return m;
  }

  // Los iconos se sacan después de pintar, para que el menú abra al instante.
  Image Icono(string id, double lado) {
    var img = new Image { Width = lado, Height = lado };
    ImageSource hecho;
    if (iconos.TryGetValue(id, out hecho)) img.Source = hecho;
    else img.IsVisibleChanged += (s, e) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => {   // solo los que se ven: con muchos programas, sacarlos todos tardaba segundos
      if (!img.IsVisible || img.Source != null || cerrando) return;
      if (!iconos.TryGetValue(id, out hecho)) iconos[id] = hecho = Lanzador.Imagen(id);
      img.Source = hecho;
    }));
    return img;
  }

  void PonerAnclado() {
    anclado.Children.Clear();
    foreach (var id in Lanzador.Anclados().Take(12)) {
      var app = Lanzador.Apps().FirstOrDefault(a => a.Id == id);
      if (app == null) continue;
      var dentro = new StackPanel();
      dentro.Children.Add(Icono(id, 32));
      dentro.Children.Add(new TextBlock { Text = app.Nombre, FontSize = 12, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis, Height = 32, Margin = new Thickness(0, 6, 0, 0) });
      var b = new Button { Content = dentro, Width = 92, Height = 90, Padding = new Thickness(4, 10, 4, 4), Style = Estilo.De("Plano"),
        VerticalContentAlignment = VerticalAlignment.Top, ToolTip = app.Nombre };
      ConMenu(b, id);
      AutomationProperties.SetName(b, app.Nombre);
      var destino = id;
      b.Click += (s, e) => Abrir(destino);
      anclado.Children.Add(b);
    }
  }

  void Llenar() {
    var texto = buscar.Text.Trim();
    var buscando = texto.Length > 0;
    zonaAnclado.Visibility = buscando ? Visibility.Collapsed : Visibility.Visible;
    rotulo.Text = buscando ? "Resultados" : "Todas las aplicaciones";
    lista.Items.Clear();
    Func<string, bool> coincide = n => Lanzador.Coincide(n, texto);
    var entradas = Lanzador.Apps().Where(a => coincide(a.Nombre)).Select(a => Tuple.Create(a.Nombre, a.Id));
    if (buscando) entradas = Sitios.Where(s => coincide(s[0]) || coincide(s[2])).Select(s => Tuple.Create(s[0], s[1])).Concat(entradas);
    foreach (var a in entradas) {
      var fila = new StackPanel { Orientation = Orientation.Horizontal };
      if (a.Item2.StartsWith("ms-") || a.Item2.StartsWith("horizonte:")) {
        var g = Estilo.Glifo("\uE713", 18); g.Width = 24; fila.Children.Add(g);
      } else fila.Children.Add(Icono(a.Item2, 24));
      fila.Children.Add(new TextBlock { Text = a.Item1, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
      var item = new ListBoxItem { Content = fila, Tag = a.Item2 };
      AutomationProperties.SetName(item, a.Item1);
      if (!a.Item2.StartsWith("ms-") && !a.Item2.StartsWith("horizonte:")) ConMenu(item, a.Item2);
      lista.Items.Add(item);
    }
    if (buscando) {
      if (texto.Length > 1)
        foreach (var f in archivos.Where(f => coincide(System.IO.Path.GetFileName(f))).Take(6))
          lista.Items.Add(Extra("\uE8A5", System.IO.Path.GetFileName(f), "archivo:" + f, System.IO.Path.GetDirectoryName(f)));
      // Ajustes, utilidades y acciones de Horizonte: pocos y después de los programas.
      if (texto.Length > 2) foreach (var h in Buscador.Buscar(texto, 5)) lista.Items.Add(Extra(h.Glifo, h.Titulo + "   ·   " + h.Donde, "hallazgo:" + Buscador.Todo.IndexOf(h)));
      if (texto.Length > 3) Dentro(texto);
      var cuenta = Calcular(texto);
      if (cuenta != null) lista.Items.Insert(0, Extra("\uE8EF", texto + " = " + cuenta + "  (Enter para copiar)", "copiar:" + cuenta));
      lista.Items.Add(Extra("\uE897", "Preguntar al asistente: «" + texto + "»", "ayuda:" + texto));
      lista.SelectedIndex = 0;
    }
  }

  // Lo que encuentra Windows por dentro de los documentos llega un poco después, sin frenar lo que se escribe.
  async void Dentro(string texto) {
    try {
      await System.Threading.Tasks.Task.Delay(350);
      if (cerrando || buscar.Text.Trim() != texto) return;
      var l = await System.Threading.Tasks.Task.Run(() => Semana.Indice(texto, 8));
      if (cerrando || buscar.Text.Trim() != texto) return;
      var ya = lista.Items.Cast<ListBoxItem>().Select(i => (string)i.Tag).ToList();
      foreach (var f in l.Where(f => !ya.Contains("archivo:" + f)).GroupBy(f => System.IO.Path.GetFileName(f)).Select(g => g.First()).Take(4)) lista.Items.Insert(lista.Items.Count - 1, Extra("\uE8A5", System.IO.Path.GetFileName(f), "archivo:" + f, System.IO.Path.GetDirectoryName(f)));
    } catch (Exception ex) { Registro.Anotar("Buscar dentro: " + ex.Message); }
  }

  // Escritorio, Documentos, Descargas e Imágenes, tres niveles y con tope: es para encontrar lo tuyo, no un índice.
  public static List<string> Archivos(string[] carpetas, int tope) {
    var l = new List<string>();
    var pendientes = new Queue<Tuple<string, int>>(carpetas.Select(c => Tuple.Create(c, 0)));
    while (pendientes.Count > 0 && l.Count < tope) {
      var sitio = pendientes.Dequeue();
      try {
        foreach (var e in new System.IO.DirectoryInfo(sitio.Item1).EnumerateFileSystemInfos()) {
          if ((e.Attributes & (System.IO.FileAttributes.Hidden | System.IO.FileAttributes.System)) != 0 || e.Name.StartsWith(".")) continue;
          if ((e.Attributes & System.IO.FileAttributes.Directory) == 0) l.Add(e.FullName);
          else if (sitio.Item2 < 2 && e.Name != "node_modules" && (e.Attributes & System.IO.FileAttributes.ReparsePoint) == 0) pendientes.Enqueue(Tuple.Create(e.FullName, sitio.Item2 + 1));
          if (l.Count >= tope) break;
        }
      } catch (UnauthorizedAccessException) { } catch (System.IO.IOException) { }
    }
    return l;
  }

  static ListBoxItem Extra(string glifo, string texto, string id, string ayuda = null) {
    var fila = new StackPanel { Orientation = Orientation.Horizontal };
    var g = Estilo.Glifo(glifo, 18); g.Width = 24; fila.Children.Add(g);
    fila.Children.Add(new TextBlock { Text = texto, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
    var item = new ListBoxItem { Content = fila, Tag = id, ToolTip = ayuda };
    AutomationProperties.SetName(item, texto);
    return item;
  }

  // La búsqueda también hace cuentas. Solo números y signos: nada más llega a evaluarse.
  public static string Calcular(string texto) {
    var t = Medidas.SinMiles(texto).Replace(',', '.').Replace('x', '*').Replace('×', '*').Replace('÷', '/');
    if (!System.Text.RegularExpressions.Regex.IsMatch(t, @"^[\d\s.+\-*/()]+$") || !System.Text.RegularExpressions.Regex.IsMatch(t, @"\d\s*[+\-*/]")) return null;
    // Con decimales en todos, 7/2 da 3,5 y no se desbordan los enteros.
    t = System.Text.RegularExpressions.Regex.Replace(t, @"(?<![\d.])(\d+)(?![\d.])", "$1.0");
    try {
      var v = Convert.ToDouble(new System.Data.DataTable().Compute(t, ""), System.Globalization.CultureInfo.InvariantCulture);
      return double.IsNaN(v) || double.IsInfinity(v) ? null : Math.Round(v, 6).ToString(System.Globalization.CultureInfo.CurrentCulture);
    } catch (Exception ex) {
      if (ex is System.Data.DataException || ex is DivideByZeroException || ex is OverflowException) return null;
      throw;
    }
  }

  Button Redondo(string glifo, string nombre, Action accion) {
    var b = new Button { Content = Estilo.Glifo(glifo, 17), Width = 40, Height = 38, Padding = new Thickness(0), ToolTip = nombre, Style = Estilo.De("Plano") };
    AutomationProperties.SetName(b, nombre);
    b.Click += (s, e) => {
      try { accion(); } catch (Exception ex) { Ui.Fallo(ex); }
    };
    return b;
  }

  FrameworkElement Pie() {
    var pie = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
    var apagar = Redondo("\uE7E8", "Apagar", () => { });
    var menu = new ContextMenu();
    for (int i = 0; i < Lanzador.Apagado.Length; i++) {
      int n = i;
      var m = new MenuItem { Header = Lanzador.Apagado[n] };
      m.Click += (s, e) => {
        ocupado = true;
        var si = n == 0 || MessageBox.Show("¿" + Lanzador.Apagado[n] + "?", "Horizon PC", MessageBoxButton.YesNo) == MessageBoxResult.Yes;
        ocupado = false;
        if (si) Lanzador.Energia(n);
      };
      menu.Items.Add(m);
    }
    menu.Opened += (s, e) => ocupado = true;
    menu.Closed += (s, e) => ocupado = false;
    apagar.Click += (s, e) => { menu.PlacementTarget = apagar; menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Top; menu.IsOpen = true; };
    DockPanel.SetDock(apagar, Dock.Right);
    pie.Children.Add(apagar);
    Action<string, string, string> sitio = (glifo, nombre, destino) => {
      var b = Redondo(glifo, nombre, () => { Lanzador.Uri(destino); Close(); });
      DockPanel.SetDock(b, Dock.Right);
      pie.Children.Add(b);
    };
    var ayuda = Redondo("\uE897", "Ayuda", () => { Close(); dueno.AbrirAsistente(); });
    DockPanel.SetDock(ayuda, Dock.Right);
    pie.Children.Add(ayuda);
    var ajustes = Redondo("\uE713", "Configuración", () => Abrir("horizonte:configuracion"));
    DockPanel.SetDock(ajustes, Dock.Right);
    pie.Children.Add(ajustes);
    sitio("\uE896", "Descargas", "shell:Downloads");
    sitio("\uE8A5", "Documentos", "shell:Personal");
    sitio("\uEC50", "Explorador de archivos", Entorno.Sistema("explorer.exe"));
    var yo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0) };
    yo.Children.Add(Estilo.Glifo("\uE77B", 17));
    yo.Children.Add(new TextBlock { Text = Environment.UserName, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
    pie.Children.Add(yo);
    return pie;
  }
}
