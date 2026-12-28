// Los atajos de teclado: una lista única. De ella salen los atajos de verdad, la página para cambiarlos y la chuleta.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

sealed class Atajo_ {
  public string Id, Nombre, Grupo, Serie;
  public Action<Ventana> Hacer;
}

static class Atajos {
  [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr w, int id, int mod, int tecla);
  [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr w, int id);
  const int Base = 100;
  static Atajo_ A(string id, string grupo, string nombre, string serie, Action<Ventana> hacer) { return new Atajo_ { Id = id, Grupo = grupo, Nombre = nombre, Serie = serie, Hacer = hacer }; }

  // Ctrl+Alt es también AltGr: se evitan las teclas que en español escriben algo con AltGr (la E y los números).
  public static readonly Atajo_[] Todos = {
    A("chuleta", "Horizon PC", "Ver esta lista de atajos", "Ctrl+Alt+K", v => VentanaChuleta.Alternar(v)),
    A("isla", "Horizon PC", "Abrir o cerrar la islita de arriba", "Ctrl+Alt+I", v => v.AlternarIsla()),
    A("lateral", "Horizon PC", "Abrir o cerrar el panel lateral", "Ctrl+Alt+L", v => v.AlternarLateral()),
    A("utilidades", "Horizon PC", "Ver todas las utilidades", "Ctrl+Alt+U", v => { v.Mostrar(); v.Ir(Ventana.PaginaDeUtilidades); }),
    A("panel-juego", "Jugar", "Panel de juego: datos, sonido y grabar", "Ctrl+Alt+G", v => VentanaJugar.Alternar(v)),
    A("modo-juego", "Jugar", "Poner o quitar el modo juego", "Ctrl+Alt+J", v => v.AlternarJuego()),
    A("grabar", "Jugar", "Guardar los últimos 30 segundos", "Ctrl+Alt+D", v => Grabacion.Ultimos()),
    A("micro", "Jugar", "Silenciar o activar el micrófono", "Ctrl+Alt+M", v => { var s = Audio.Micro(null); v.Bocadillo(s == null ? "No hay micrófono." : Audio.Micro(!s) == true ? "Micrófono silenciado." : "Micrófono activado."); }),
    A("portapapeles", "Cada día", "Lo que has copiado", "Ctrl+Alt+V", v => Caja.Alternar("portapapeles", v)),
    A("nota", "Cada día", "Tus notas", "Ctrl+Alt+N", v => Caja.Alternar("nota", v)),
    A("estante", "Cada día", "Archivos a mano", "Ctrl+Alt+B", v => Caja.Alternar("estante", v)),
    A("leer", "Cada día", "Copiar el texto de una zona de la pantalla", "Ctrl+Alt+O", v => Recorte.Elegir(z => Textos.LeerZona(z, v))),
    A("pantalla", "Cada día", "Preguntar por algo que ves en la pantalla", "Ctrl+Alt+P", v => Recorte.Elegir(z => Textos.PreguntarZona(z, v))),
    A("traducir", "Cada día", "Traducir el texto seleccionado", "Ctrl+Alt+R", v => Textos.TraducirSeleccion(v)),
    A("color", "Cada día", "Coger un color de la pantalla", "Ctrl+Alt+C", v => Recorte.Color(v)),
    A("sofa", "Jugar", "Modo sofá: tus juegos en grande", "Ctrl+Alt+X", v => VentanaSofa.Abrir(v)),
    A("encima", "Ventanas", "Dejar la ventana siempre encima", "Ctrl+Alt+T", v => v.Bocadillo(Mover.Encima(BarraWindows.GetForegroundWindow()) ? "Esta ventana se queda encima." : "Esta ventana vuelve a lo normal.")),
    A("mover-izquierda", "Ventanas", "Ventana a la mitad izquierda", "Ctrl+Alt+Izquierda", v => Mover.A(BarraWindows.GetForegroundWindow(), 0, 0, 0.5, 1)),
    A("mover-derecha", "Ventanas", "Ventana a la mitad derecha", "Ctrl+Alt+Derecha", v => Mover.A(BarraWindows.GetForegroundWindow(), 0.5, 0, 0.5, 1)),
    A("mover-arriba", "Ventanas", "Ventana a pantalla entera", "Ctrl+Alt+Arriba", v => Mover.A(BarraWindows.GetForegroundWindow(), 0, 0, 1, 1)),
    A("mover-centro", "Ventanas", "Ventana centrada", "Ctrl+Alt+Abajo", v => Mover.A(BarraWindows.GetForegroundWindow(), 0.15, 0.08, 0.7, 0.84)),
    A("captura", "Cada día", "Recortar la pantalla", "", v => Lanzador.Uri("ms-screenclip:")),
    A("regla", "Cada día", "Medir en la pantalla", "", v => Recorte.Medir(v)),
    A("raton", "Cada día", "Encontrar el ratón", "Ctrl+Alt+F", v => VentanaRaton.Ver()),
    A("lupa", "Cada día", "Lupa", "", v => Lanzador.Uri(Entorno.Sistema("magnify.exe"))),
    A("pantalla-fuera", "Cada día", "Apagar solo la pantalla", "", v => Cerebro.Cumplir("hacer:pantalla-fuera", v)),
  };
  // Lo que funciona sin estar en la lista de arriba.
  public static List<string[]> Fijos(Ventana v) {
    var l = new List<string[]>();
    if (v != null && v.Pref.TeclaWindows) { l.Add(new[] { "Windows", "Abrir el menú de Horizon PC y buscar" }); l.Add(new[] { "Windows+I", "Configuración de Horizon PC" }); }
    if (v != null && v.Atajo != null) l.Add(new[] { v.Atajo, "Abrir el menú de Horizon PC" });
    if (Sol.Actual.Atajo != "Ninguno") l.Add(new[] { Sol.Actual.Atajo, "Escribir a " + Sol.Actual.Nombre });
    l.Add(new[] { "Mayús al arrastrar", "Colocar la ventana en una zona" });
    l.Add(new[] { "Barra espaciadora", "Ver un archivo sin abrirlo, en el Explorador" });
    l.Add(new[] { "Esc", "Cerrar cualquier panel" });
    return l;
  }

  static readonly Dictionary<string, int> Nombres = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) {
    { "Espacio", 0x20 }, { "Izquierda", 0x25 }, { "Arriba", 0x26 }, { "Derecha", 0x27 }, { "Abajo", 0x28 }, { "Inicio", 0x24 }, { "Fin", 0x23 }, { "Insertar", 0x2D }, { "Supr", 0x2E }, { "RePág", 0x21 }, { "AvPág", 0x22 } };
  // «Ctrl+Alt+K» → modificadores y tecla; null si no vale. Una tecla suelta no se admite: dejaría de escribir.
  public static int[] Leer(string s) {
    var p = (s ?? "").Split('+').Select(x => x.Trim()).ToArray();
    int mod = 0, tecla;
    foreach (var m in p.Take(p.Length - 1)) {
      if (m == "Alt") mod |= 1; else if (m == "Ctrl") mod |= 2; else if (m == "Mayús") mod |= 4; else if (m == "Win") mod |= 8; else return null;
    }
    var t = p[p.Length - 1];
    if (t.Length == 1 && Char.IsLetterOrDigit(t[0]) && t[0] < 128) tecla = Char.ToUpper(t[0]);
    else if (t.Length > 1 && t[0] == 'F' && int.TryParse(t.Substring(1), out tecla) && tecla >= 1 && tecla <= 24) { tecla += 0x6F; return new[] { mod, tecla }; }
    else if (!Nombres.TryGetValue(t, out tecla)) return null;
    return mod == 0 || mod == 4 ? null : new[] { mod, tecla };
  }
  public static string Escribir(ModifierKeys m, Key k) {
    int v = KeyInterop.VirtualKeyFromKey(k);
    string t = v >= 'A' && v <= 'Z' || v >= '0' && v <= '9' ? ((char)v).ToString() : v >= 0x70 && v <= 0x87 ? "F" + (v - 0x6F) : Nombres.FirstOrDefault(x => x.Value == v).Key;
    if (t == null) return null;
    var s = ((m & ModifierKeys.Control) != 0 ? "Ctrl+" : "") + ((m & ModifierKeys.Alt) != 0 ? "Alt+" : "") + ((m & ModifierKeys.Shift) != 0 ? "Mayús+" : "") + ((m & ModifierKeys.Windows) != 0 ? "Win+" : "") + t;
    return Leer(s) == null ? null : s;
  }

  public static string De(Preferencias p, string id) { string s; return p.Atajos.TryGetValue(id, out s) ? s : Todos.First(a => a.Id == id).Serie; }
  public static readonly HashSet<string> Ocupados = new HashSet<string>();   // los que tiene cogidos otro programa
  public static void Poner(Ventana v) {
    var w = new WindowInteropHelper(v).Handle;
    if (w == IntPtr.Zero) return;
    Ocupados.Clear();
    for (int i = 0; i < Todos.Length; i++) {
      UnregisterHotKey(w, Base + i);
      var k = Leer(De(v.Pref, Todos[i].Id));
      if (k != null && !RegisterHotKey(w, Base + i, k[0] | 0x4000, k[1])) Ocupados.Add(Todos[i].Id);
    }
  }
  public static bool Cumplir(int id, Ventana v) {
    if (id < Base || id >= Base + Todos.Length) return false;
    Ui.Intentar(() => Todos[id - Base].Hacer(v));
    return true;
  }
  // El mismo atajo no puede hacer dos cosas: quien lo tenía se queda sin él.
  public static void Cambiar(Ventana v, string id, string nuevo) {
    if (nuevo.Length > 0) foreach (var a in Todos.Where(a => a.Id != id && De(v.Pref, a.Id) == nuevo)) v.Pref.Atajos[a.Id] = "";
    v.Pref.Atajos[id] = nuevo;
    v.Pref.Guardar();
    Poner(v);
  }
}

// La chuleta: todos los atajos de un vistazo. Se cierra con Esc, con el mismo atajo o al pulsar fuera.
class VentanaChuleta : Window {
  static VentanaChuleta abierta;
  public static void Alternar(Ventana v) {
    if (abierta != null) { abierta.Close(); return; }
    abierta = new VentanaChuleta(v);
    abierta.Closed += (s, e) => abierta = null;
    abierta.Show();
    abierta.Activate();
  }
  public static FrameworkElement Tecla(string s) {
    var f = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    foreach (var x in s.Split('+')) {
      var b = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 2, 7, 3), Margin = new Thickness(0, 0, 4, 0), BorderThickness = new Thickness(1, 1, 1, 2), Child = new TextBlock { Text = x, FontSize = 12 } };
      b.SetResourceReference(Border.BackgroundProperty, "Elevado");
      b.SetResourceReference(Border.BorderBrushProperty, "Borde");
      f.Children.Add(b);
    }
    return f;
  }
  public VentanaChuleta(Ventana v) {
    Title = "Atajos de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true;
    AllowsTransparency = true; Background = Brushes.Transparent;
    var area = SystemParameters.WorkArea;
    Width = Math.Min(860, area.Width - 40); SizeToContent = SizeToContent.Height; MaxHeight = area.Height - 40;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 13; UseLayoutRounding = true;
    SetResourceReference(ForegroundProperty, "Tinta");
    var columnas = new System.Windows.Controls.Primitives.UniformGrid { Columns = Width < 700 ? 1 : 2 };
    var lados = Enumerable.Range(0, columnas.Columns).Select(i => new StackPanel { Margin = new Thickness(12, 0, 12, 0) }).ToArray();
    foreach (var l in lados) columnas.Children.Add(l);
    int n = 0;
    Action<string, IEnumerable<string[]>> grupo = (nombre, filas) => {
      var en = lados[n++ % lados.Length];
      Ui.Rotulo(en, nombre);
      foreach (var f in filas) {
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var t = Tecla(Estilo.T(f[0]));
        DockPanel.SetDock(t, Dock.Left);
        t.MinWidth = 150;
        d.Children.Add(t);
        d.Children.Add(new TextBlock { Text = f[1], TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
        en.Children.Add(d);
      }
    };
    grupo("Siempre", Atajos.Fijos(v));
    foreach (var g in Atajos.Todos.GroupBy(a => a.Grupo)) {
      var filas = g.Select(a => new[] { Atajos.De(v.Pref, a.Id), a.Nombre, a.Id }).Where(f => f[0].Length > 0 && !Atajos.Ocupados.Contains(f[2])).ToList();
      if (filas.Count > 0) grupo(g.Key, filas);
    }
    var todo = new StackPanel { Margin = new Thickness(12, 14, 12, 12) };
    todo.Children.Add(new TextBlock { Text = "Atajos de teclado", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(12, 0, 0, 2) });
    todo.Children.Add(columnas);
    var pie = new StackPanel { Margin = new Thickness(12, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
    Ui.Boton(pie, "Cambiarlos", () => { v.Mostrar(); v.Ir(Ventana.PaginaDeAtajos); });
    todo.Children.Add(pie);
    var fondo = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = new ScrollViewer { Content = todo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
    fondo.SetResourceReference(Border.BackgroundProperty, "Panel");
    fondo.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = fondo;
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
    bool cerrando = false;
    Closing += (s, e) => cerrando = true;
    Deactivated += (s, e) => { if (!cerrando) Close(); };
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    Loaded += (s, e) => Estilo.Aparecer(fondo, 0, 14);
  }
}

partial class Ventana {
  public const int PaginaDeUtilidades = 13, PaginaDeAtajos = 14;

  void PaginaAtajos() {
    Texto("Pulsa un atajo y después las teclas nuevas. Con Supr se queda sin ninguno y con Esc no cambia.");
    var f = Fila();
    Boton(f, "Ver la lista en grande", () => VentanaChuleta.Alternar(this)).Style = Estilo.De("Principal");
    Boton(f, "Dejarlos como venían", () => { Pref.Atajos.Clear(); Pref.Guardar(); Atajos.Poner(this); Ir(PaginaDeAtajos); });
    foreach (var g in Atajos.Todos.GroupBy(a => a.Grupo)) {
      Titulo(g.Key);
      foreach (var atajo in g) {
        var a = atajo;
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 4), MaxWidth = 620, HorizontalAlignment = HorizontalAlignment.Left, Width = 560 };
        var b = new Button { MinWidth = 190, Margin = new Thickness(0) };
        Action pintar = () => {
          var s = Atajos.De(Pref, a.Id);
          b.Content = s.Length == 0 ? "Sin atajo" : Estilo.T(s) + (Atajos.Ocupados.Contains(a.Id) ? " (ocupado)" : "");
          b.ToolTip = Atajos.Ocupados.Contains(a.Id) ? "Lo está usando otro programa. Elige otro." : null;
          AutomationProperties.SetName(b, a.Nombre + ": " + b.Content);
        };
        pintar();
        bool esperando = false;
        b.Click += (s, e) => { esperando = true; b.Content = "Pulsa las teclas…"; b.Focus(); };
        b.LostKeyboardFocus += (s, e) => { if (esperando) { esperando = false; pintar(); } };
        b.PreviewKeyDown += (s, e) => {
          if (!esperando) return;
          e.Handled = true;
          var k = e.Key == Key.System ? e.SystemKey : e.Key;
          if (k == Key.Escape) { esperando = false; pintar(); return; }
          var nuevo = k == Key.Delete && Keyboard.Modifiers == ModifierKeys.None ? "" : Atajos.Escribir(Keyboard.Modifiers, k);
          if (nuevo == null) return;   // aún falta la tecla, o no vale sola
          esperando = false;
          Intentar(() => Atajos.Cambiar(this, a.Id, nuevo));
          Ir(PaginaDeAtajos);
        };
        DockPanel.SetDock(b, Dock.Right);
        d.Children.Add(b);
        d.Children.Add(new TextBlock { Text = a.Nombre, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
        pagina.Children.Add(d);
      }
    }
    Titulo("Siempre");
    foreach (var x in Atajos.Fijos(this)) Texto(x[0] + ": " + x[1] + ".");
  }

  void PaginaUtilidades() {
    Texto(Pref.Basica ? "Pulsa una para abrirla." : "Pulsa una para abrirla. Las marcadas con ● están en el panel lateral; con el botón derecho se ponen o se quitan de ahí.");
    foreach (var g in Pref.Basica ? new[] { "" } : Caja.Grupos) {
      if (g.Length > 0) Titulo(g);
      var f = new WrapPanel();
      pagina.Children.Add(f);
      foreach (var utilidad in Pref.Basica ? Caja.Basicas.Select(Caja.De) : Caja.Todas.Where(u => u.Grupo == g)) {
        var u = utilidad;
        var dentro = new StackPanel();
        var cabeza = new StackPanel { Orientation = Orientation.Horizontal };
        cabeza.Children.Add(Estilo.Glifo(u.Glifo));
        cabeza.Children.Add(new TextBlock { Text = u.Nombre + (!Pref.Basica && Pref.LateralUtiles.Contains(u.Id) ? "  ●" : ""), FontWeight = FontWeights.SemiBold, Margin = new Thickness(9, 0, 0, 0), FontSize = 13 });
        dentro.Children.Add(cabeza);
        var para = new TextBlock { Text = u.Para, TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 5, 0, 0) };
        para.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
        dentro.Children.Add(para);
        var b = new Button { Content = dentro, Width = 202, MinHeight = 84, HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(12, 10, 10, 10) };
        AutomationProperties.SetName(b, u.Nombre);
        b.Click += (s, e) => Intentar(() => Caja.Abrir(u.Id, this));
        if (!u.Ancha && !Pref.Basica) {
          var m = new ContextMenu();
          var x = new MenuItem { Header = Pref.LateralUtiles.Contains(u.Id) ? "Quitar del panel lateral" : "Poner en el panel lateral" };
          x.Click += (s, e) => { if (!Pref.LateralUtiles.Remove(u.Id)) Pref.LateralUtiles.Add(u.Id); Pref.Guardar(); RehacerLateral(); Ir(PaginaDeUtilidades); };
          m.Items.Add(x);
          b.ContextMenu = m;
        }
        f.Children.Add(b);
      }
    }
    if (!Pref.Basica) return;
    Texto("Hay " + (Caja.Todas.Length - Caja.Basicas.Length) + " más. Puedes buscarlas arriba por su nombre o tenerlas todas a la vista:");
    Boton(Fila(), "Pasar a la versión normal", () => PonerVersion(false));
  }
}
