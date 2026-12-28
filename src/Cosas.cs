// Utilidades de cada día: portapapeles, estante de archivos, tareas, notas, medidas, volumen de cada programa y descansos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

// ---------- lo que se ha copiado ----------
sealed class Copiado {
  public string Texto;
  public BitmapSource Imagen;
  public bool Fijo;
}

static class Portapapeles {
  [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr w);
  [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr w);
  // Vive solo en memoria: al apagar se olvida todo menos lo que se haya fijado.
  public static readonly List<Copiado> Lista = new List<Copiado>();
  public static event Action Cambio;
  static DateTime callado;
  static IntPtr oyente;
  static string Fichero { get { return Entorno.Ruta("fijados.json"); } }
  public static void Callar(int ms) { callado = DateTime.Now.AddMilliseconds(ms); }
  public static void Poner(Ventana v) {
    var w = new WindowInteropHelper(v).Handle;
    if (v.Pref.Portapapeles && oyente == IntPtr.Zero) {
      if (Lista.Count == 0) Lista.AddRange(Guardado.Leer<List<string>>(Fichero).Select(t => new Copiado { Texto = t, Fijo = true }));
      if (AddClipboardFormatListener(w)) oyente = w;
    } else if (!v.Pref.Portapapeles && oyente != IntPtr.Zero) {
      RemoveClipboardFormatListener(oyente);
      oyente = IntPtr.Zero;
      Lista.RemoveAll(c => !c.Fijo);
    }
  }
  // Los gestores de contraseñas marcan lo que copian para que nadie lo guarde: se respeta.
  public static bool Secreto(IDataObject d) {
    if (d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") || d.GetDataPresent("Clipboard Viewer Ignore")) return true;
    var m = d.GetDataPresent("CanIncludeInClipboardHistory") ? d.GetData("CanIncludeInClipboardHistory") as MemoryStream : null;
    return m != null && m.Length >= 4 && BitConverter.ToInt32(m.ToArray(), 0) == 0;
  }
  public static void Mirar() {
    if (DateTime.Now < callado) return;
    try {
      var d = Clipboard.GetDataObject();
      if (d == null || Secreto(d)) return;
      if (d.GetDataPresent(DataFormats.UnicodeText)) Anadir(new Copiado { Texto = d.GetData(DataFormats.UnicodeText) as string });
      else if (d.GetDataPresent(DataFormats.Bitmap)) { var i = Clipboard.GetImage(); if (i != null) { i.Freeze(); Anadir(new Copiado { Imagen = i }); } }
    } catch (COMException) { }   // otro programa lo tiene cogido: ya habrá otra
  }
  public static void Anadir(Copiado c) {
    if (c.Imagen == null && String.IsNullOrWhiteSpace(c.Texto) || c.Texto != null && c.Texto.Length > 200000) return;
    var ya = c.Texto == null ? null : Lista.FirstOrDefault(x => x.Texto == c.Texto);
    if (ya != null) { Lista.Remove(ya); c = ya; }
    Lista.Insert(0, c);
    foreach (var sobra in Lista.Where(x => !x.Fijo).Skip(30).Concat(Lista.Where(x => x.Imagen != null).Skip(6)).ToList()) Lista.Remove(sobra);
    if (Cambio != null) Cambio();
  }
  public static void Fijar(Copiado c) { c.Fijo = !c.Fijo; Guardado.Escribir(Fichero, Lista.Where(x => x.Fijo && x.Texto != null).Select(x => x.Texto).ToList()); }

  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Lo que has copiado");
    if (!v.Pref.Portapapeles) {
      Ui.Texto(en, "Guarda lo último que copias para volver a pegarlo. Se queda en la memoria de este PC y se olvida al apagar. No guarda lo que copian los gestores de contraseñas.");
      Ui.Boton(en, "Activarlo", () => { v.Pref.Portapapeles = true; v.Pref.Guardar(); Poner(v); Mirar(); en.Children.Clear(); Vista(en, v); }).HorizontalAlignment = HorizontalAlignment.Left;
      return;
    }
    var buscar = new TextBox { MaxLength = 80 };
    AutomationProperties.SetName(buscar, "Buscar en lo copiado");
    Ui.Pista(en, buscar, "Buscar");
    var lista = new StackPanel();
    en.Children.Add(new ScrollViewer { Content = lista, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 6, 0, 0) });
    Action pintar = null;
    pintar = () => {
      lista.Children.Clear();
      var hay = Lista.Where(c => buscar.Text.Length == 0 || c.Texto != null && Lanzador.Coincide(c.Texto, buscar.Text)).OrderBy(c => c.Fijo ? 0 : 1).ToList();
      if (hay.Count == 0) Ui.Texto(lista, "Aún no hay nada. Copia algo y aparecerá aquí.");
      foreach (var uno in hay) {
        var c = uno;
        var d = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var hueco = new StackPanel();
        var fijar = Ui.Icono(hueco, c.Fijo ? "\uE77A" : "\uE718", c.Fijo ? "Dejar de fijar" : "Fijar", () => { Fijar(c); pintar(); });
        fijar.Style = Estilo.De("Plano"); fijar.Margin = new Thickness(0); fijar.MinWidth = 34;
        hueco.Children.Clear();
        if (c.Texto != null) { DockPanel.SetDock(fijar, Dock.Right); d.Children.Add(fijar); }
        object dentro = c.Imagen != null ? (object)new Image { Source = c.Imagen, MaxHeight = 80, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly }
          : new TextBlock { Text = c.Texto.Trim().Length > 160 ? c.Texto.Trim().Substring(0, 160) + "…" : c.Texto.Trim(), TextWrapping = TextWrapping.Wrap, MaxHeight = 54, FontSize = 12.5 };
        var b = new Button { Content = dentro, HorizontalContentAlignment = HorizontalAlignment.Left, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0) };
        AutomationProperties.SetName(b, c.Texto == null ? "Imagen copiada" : "Pegar: " + (c.Texto.Length > 60 ? c.Texto.Substring(0, 60) : c.Texto));
        b.Click += (s, e) => Ui.Intentar(() => Usar(c));
        d.Children.Add(b);
        lista.Children.Add(d);
      }
    };
    pintar();
    buscar.TextChanged += (s, e) => pintar();
    lista.Loaded += (s, e) => { Cambio -= pintar; Cambio += pintar; };
    lista.Unloaded += (s, e) => Cambio -= pintar;
    var fila = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
    Ui.Boton(fila, "Vaciar", () => { Lista.RemoveAll(c => !c.Fijo); pintar(); });
    Ui.Boton(fila, "Desactivar", () => { v.Pref.Portapapeles = false; v.Pref.Guardar(); Poner(v); en.Children.Clear(); Vista(en, v); });
    en.Children.Add(fila);
  }
  // Abierto con el atajo, lo pega donde se estaba escribiendo; desde el panel lateral solo lo deja copiado.
  static async void Usar(Copiado c) {
    if (c.Imagen != null) Clipboard.SetImage(c.Imagen); else Piezas.Copiar(c.Texto);
    var antes = Caja.Antes;
    if (antes == IntPtr.Zero || !Caja.Cerrar("portapapeles")) { Notita.Decir("Copiado. Pégalo con Ctrl+V."); return; }
    BarraWindows.SetForegroundWindow(antes);
    await System.Threading.Tasks.Task.Delay(120);
    if (BarraWindows.GetForegroundWindow() != antes) return;
    TeclaWindows.keybd_event(0x11, 0, 0, UIntPtr.Zero); TeclaWindows.keybd_event(0x56, 0, 0, UIntPtr.Zero);
    TeclaWindows.keybd_event(0x56, 0, 2, UIntPtr.Zero); TeclaWindows.keybd_event(0x11, 0, 2, UIntPtr.Zero);
  }
}

// ---------- archivos a mano ----------
static class Estante {
  static string Fichero { get { return Entorno.Ruta("estante.json"); } }
  public static List<string> Todos() { return Guardado.Leer<List<string>>(Fichero).Where(f => File.Exists(f) || Directory.Exists(f)).ToList(); }
  public static void Poner(IEnumerable<string> nuevos) { Guardado.Escribir(Fichero, Todos().Union(nuevos, StringComparer.OrdinalIgnoreCase).Take(60).ToList()); }
  public static void Quitar(string f) { Guardado.Escribir(Fichero, Todos().Where(x => x != f).ToList()); }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Archivos a mano");
    var lista = new StackPanel { MinHeight = 90, Background = Brushes.Transparent, AllowDrop = true };
    Action pintar = null;
    pintar = () => {
      lista.Children.Clear();
      var hay = Todos();
      if (hay.Count == 0) Ui.Texto(lista, "Suelta aquí archivos o carpetas y arrástralos después a donde los necesites: un correo, otra carpeta, un chat. No se mueven de su sitio.");
      foreach (var uno in hay) {
        var f = uno;
        var r = Piezas.Renglon(lista, Path.GetFileName(f), Path.GetDirectoryName(f), Piezas.Acc("\uE8E5", "Abrir " + Path.GetFileName(f), () => Process.Start(new ProcessStartInfo(f) { UseShellExecute = true })), Piezas.Acc("\uE711", "Quitar de aquí " + Path.GetFileName(f), () => { Quitar(f); pintar(); }));
        r.Background = Brushes.Transparent; r.Cursor = Cursors.Hand;
        Arrastrable(r, () => new[] { f });
      }
    };
    lista.PreviewDragOver += (s, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link | DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
    lista.Drop += (s, e) => Ui.Intentar(() => { var fs = e.Data.GetData(DataFormats.FileDrop) as string[]; if (fs != null) { Poner(fs); pintar(); } });
    pintar();
    en.Children.Add(lista);
    var fila = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
    var todos = Ui.Boton(fila, "Arrastrar todos", () => Notita.Decir("Mantén pulsado este botón y llévalo a donde quieras soltarlos."));
    Arrastrable(todos, () => Todos().ToArray());
    Ui.Boton(fila, "Vaciar", () => { Guardado.Escribir(Fichero, new List<string>()); pintar(); });
    en.Children.Add(fila);
  }
  static void Arrastrable(FrameworkElement e, Func<string[]> que) {
    Point? desde = null;
    e.PreviewMouseLeftButtonDown += (s, a) => desde = a.GetPosition(null);
    e.PreviewMouseLeftButtonUp += (s, a) => desde = null;
    e.PreviewMouseMove += (s, a) => {
      if (desde == null || a.LeftButton != MouseButtonState.Pressed || (a.GetPosition(null) - desde.Value).Length < 6) return;
      desde = null;
      var fs = que();
      if (fs.Length > 0) DragDrop.DoDragDrop(e, new DataObject(DataFormats.FileDrop, fs), DragDropEffects.Copy | DragDropEffects.Link);
    };
  }
}

// ---------- tareas y notas ----------
sealed class Tarea_ { public string Texto = ""; public bool Hecha; }

static class Tareas {
  static string Fichero { get { return Entorno.Ruta("tareas.json"); } }
  public static List<Tarea_> Todas() { return Guardado.Leer<List<Tarea_>>(Fichero); }
  public static void Guardar(List<Tarea_> l) { Guardado.Escribir(Fichero, l); }
  public static void Anadir(string t) { var l = Todas(); l.Insert(0, new Tarea_ { Texto = t }); Guardar(l); }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Tareas");
    var caja = new TextBox { MaxLength = 200 };
    AutomationProperties.SetName(caja, "Tarea nueva");
    Ui.Pista(en, caja, "Añade una y pulsa Intro");
    var lista = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
    en.Children.Add(lista);
    Action pintar = null;
    pintar = () => {
      lista.Children.Clear();
      var l = Todas();
      foreach (var una in l.OrderBy(t => t.Hecha ? 1 : 0)) {
        var t = una;
        var d = new DockPanel();
        var hueco = new StackPanel();
        var quitar = Ui.Icono(hueco, "\uE711", "Quitar " + t.Texto, () => { l.Remove(t); Guardar(l); pintar(); });
        quitar.Style = Estilo.De("Plano"); quitar.Margin = new Thickness(0); quitar.MinWidth = 34;
        hueco.Children.Clear();
        DockPanel.SetDock(quitar, Dock.Right);
        d.Children.Add(quitar);
        var c = Ui.Interruptor(d, "", t.Hecha, si => { t.Hecha = si; Guardar(l); pintar(); });
        var texto = new TextBlock { Text = t.Texto, TextWrapping = TextWrapping.Wrap };
        if (t.Hecha) { texto.TextDecorations = TextDecorations.Strikethrough; texto.SetResourceReference(TextBlock.ForegroundProperty, "Suave"); }
        c.Content = texto;
        AutomationProperties.SetName(c, t.Texto);
        lista.Children.Add(d);
      }
      if (l.Any(t => t.Hecha)) Ui.Boton(lista, "Quitar las hechas", () => { Guardar(l.Where(t => !t.Hecha).ToList()); pintar(); }).HorizontalAlignment = HorizontalAlignment.Left;
      if (l.Count == 0) Ui.Texto(lista, "Nada pendiente.");
    };
    caja.KeyDown += (s, e) => { if (e.Key == Key.Enter && caja.Text.Trim().Length > 0) Ui.Intentar(() => { Anadir(caja.Text.Trim()); caja.Text = ""; pintar(); }); };
    pintar();
  }
}

static class Notas {
  static string Fichero { get { return Entorno.Ruta("notas.json"); } }
  // La primera es la de siempre (nota.txt), donde apunta el asistente; las demás van aparte.
  public static List<string> Otras() { return Guardado.Leer<List<string>>(Fichero); }
  static int cual;
  public static string Nombre(string t, int n) {
    var l = (t ?? "").Trim().Split('\n')[0].Trim();
    return l.Length == 0 ? "Nota " + (n + 1) : l.Length > 14 ? l.Substring(0, 13) + "…" : l;
  }
  public static void Vista(Panel en) {
    en.Children.Clear();
    Ui.Rotulo(en, "Nota");
    var otras = Otras();
    if (cual > otras.Count) cual = 0;
    var fila = new WrapPanel();
    if (otras.Count > 0) for (int i = 0; i <= otras.Count; i++) {
      int n = i;
      var r = new RadioButton { Content = Nombre(n == 0 ? Utiles.Nota() : otras[n - 1], n), GroupName = "notas", IsChecked = n == cual, FontSize = 12, Padding = new Thickness(8, 2, 8, 3), MinHeight = 26, Margin = new Thickness(0, 0, 4, 4) };
      r.Checked += (s, e) => Ui.Intentar(() => { cual = n; Vista(en); });
      fila.Children.Add(r);
    }
    en.Children.Add(fila);
    var caja = new TextBox { Text = cual == 0 ? Utiles.Nota() : otras[cual - 1], AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = 5000 };
    AutomationProperties.SetName(caja, "Nota rápida");
    int esta = cual;
    caja.TextChanged += (s, e) => Ui.Intentar(() => {
      if (esta == 0) { Utiles.GuardarNota(caja.Text); return; }
      var l = Otras(); if (esta <= l.Count) { l[esta - 1] = caja.Text; Guardado.Escribir(Fichero, l); }
    });
    en.Children.Add(caja);
    var abajo = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
    en.Children.Add(abajo);
    Ui.Icono(abajo, "\uE710", "Otra nota", () => { var l = Otras(); l.Add(""); Guardado.Escribir(Fichero, l); cual = l.Count; Vista(en); });
    Ui.Icono(abajo, "\uEA8F", "Recordármela dentro de una hora", () => {
      if (caja.Text.Trim().Length == 0) return;
      Utiles.Poner(DateTime.Now.AddHours(1), Nombre(caja.Text, esta));
      Notita.Decir("Te la recordaré a las " + DateTime.Now.AddHours(1).ToString("HH:mm") + ".");
    });
    if (cual > 0) Ui.Icono(abajo, "\uE74D", "Borrar esta nota", () => {
      if (caja.Text.Trim().Length > 0 && !Piezas.Seguro("¿Borrar esta nota? No se puede recuperar.")) return;
      var l = Otras(); l.RemoveAt(esta - 1); Guardado.Escribir(Fichero, l); cual = 0; Vista(en);
    });
  }
}

// ---------- medidas ----------
static class Medidas {
  // Cuánto vale cada una en la primera de su grupo.
  public static readonly Dictionary<string, Dictionary<string, double>> Grupos = new Dictionary<string, Dictionary<string, double>> {
    { "Longitud", new Dictionary<string, double> { { "metros", 1 }, { "kilómetros", 1000 }, { "centímetros", 0.01 }, { "milímetros", 0.001 }, { "millas", 1609.344 }, { "yardas", 0.9144 }, { "pies", 0.3048 }, { "pulgadas", 0.0254 }, { "millas náuticas", 1852 } } },
    { "Peso", new Dictionary<string, double> { { "kilos", 1 }, { "gramos", 0.001 }, { "miligramos", 0.000001 }, { "toneladas", 1000 }, { "libras", 0.45359237 }, { "onzas", 0.028349523125 } } },
    { "Temperatura", new Dictionary<string, double> { { "grados Celsius", 0 }, { "grados Fahrenheit", 1 }, { "kelvin", 2 } } },
    { "Volumen", new Dictionary<string, double> { { "litros", 1 }, { "mililitros", 0.001 }, { "metros cúbicos", 1000 }, { "galones", 3.785411784 }, { "tazas", 0.2365882365 }, { "cucharadas", 0.01478676478125 }, { "cucharaditas", 0.00492892159375 } } },
    { "Superficie", new Dictionary<string, double> { { "metros cuadrados", 1 }, { "kilómetros cuadrados", 1e6 }, { "hectáreas", 10000 }, { "acres", 4046.8564224 }, { "pies cuadrados", 0.09290304 } } },
    { "Velocidad", new Dictionary<string, double> { { "kilómetros por hora", 1 }, { "metros por segundo", 3.6 }, { "millas por hora", 1.609344 }, { "nudos", 1.852 } } },
    { "Datos", new Dictionary<string, double> { { "GB", 1 }, { "MB", 1 / 1024.0 }, { "KB", 1 / 1048576.0 }, { "TB", 1024 }, { "gigabits", 0.125 }, { "megabits", 0.125 / 1024 } } },
    { "Tiempo", new Dictionary<string, double> { { "minutos", 1 }, { "segundos", 1 / 60.0 }, { "horas", 60 }, { "días", 1440 }, { "semanas", 10080 }, { "años", 525960 } } } };
  static readonly Dictionary<string, string> Otros = new Dictionary<string, string> { { "km", "kilómetros" }, { "m", "metros" }, { "cm", "centímetros" }, { "mm", "milímetros" }, { "mi", "millas" }, { "kg", "kilos" }, { "kilogramos", "kilos" }, { "g", "gramos" }, { "lb", "libras" }, { "oz", "onzas" },
    { "c", "grados Celsius" }, { "f", "grados Fahrenheit" }, { "centigrados", "grados Celsius" }, { "grados", "grados Celsius" }, { "celsius", "grados Celsius" }, { "fahrenheit", "grados Fahrenheit" }, { "l", "litros" }, { "ml", "mililitros" }, { "km/h", "kilómetros por hora" }, { "kmh", "kilómetros por hora" }, { "m/s", "metros por segundo" }, { "mph", "millas por hora" }, { "gigas", "GB" }, { "megas", "MB" }, { "teras", "TB" }, { "h", "horas" }, { "min", "minutos" }, { "s", "segundos" }, { "m2", "metros cuadrados" }, { "in", "pulgadas" }, { "ft", "pies" } };
  static string Unidad(string s) {
    var t = Ayuda.Llano(s.Trim());
    string o;
    if (Otros.TryGetValue(t, out o)) return o;
    return Grupos.Values.SelectMany(g => g.Keys).FirstOrDefault(k => { var n = Ayuda.Llano(k); return n == t || n == t + "s" || n == t + "es"; });
  }
  public static double? Pasar(double v, string de, string a) {
    var g = Grupos.FirstOrDefault(x => x.Value.ContainsKey(de) && x.Value.ContainsKey(a));
    if (g.Key == null) return null;
    if (g.Key != "Temperatura") return v * g.Value[de] / g.Value[a];
    double c = de == "kelvin" ? v - 273.15 : de.EndsWith("heit") ? (v - 32) / 1.8 : v;
    return a == "kelvin" ? c + 273.15 : a.EndsWith("heit") ? c * 1.8 + 32 : c;
  }
  public static string Numero(double d) { return (Math.Abs(d) >= 1e12 || d != 0 && Math.Abs(d) < 1e-4 ? d.ToString("0.###e+0", CultureInfo.GetCultureInfo("es-ES")) : Math.Round(d, Math.Abs(d) >= 100 ? 2 : 4).ToString("#,0.####", CultureInfo.GetCultureInfo("es-ES"))); }
  // «1.500» es mil quinientos: un punto cada tres cifras separa los miles. «0.500» no.
  public static string SinMiles(string s) { return Idioma.Ingles ? Regex.Replace(s, @"(?<=\d),(?=\d{3}(?!\d))", "") : Regex.Replace(s, @"(?<![\d.,])[1-9]\d{0,2}(?:\.\d{3})+(?![\d.])", m => m.Value.Replace(".", "")); }
  public static bool Leer(string s, out double v) { return double.TryParse(SinMiles(s.Trim()).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v); }
  // «5 millas a km», «cuánto son 30 grados en fahrenheit». null si no es una conversión.
  public static string Entender(string texto) {
    var m = Regex.Match(Ayuda.Llano(texto ?? "").Trim(' ', '?', '¿', '.'), @"^(?:cuanto(?:s)? (?:es|son) |pasa(?:r)? |convierte |convertir )?(-?\d[\d.]*(?:,\d+)?)\s*([a-z][a-z/ 2]*?|km/h|m/s|°c|°f)\s+(?:a|en|son cuant[oa]s)\s+([a-z][a-z/ 2]*)$");
    if (!m.Success) return null;
    string de = Unidad(m.Groups[2].Value), a = Unidad(m.Groups[3].Value);
    if (de == null || a == null) return null;
    double v;
    if (!Leer(m.Groups[1].Value, out v)) return null;
    var r = Pasar(v, de, a);
    return r == null ? null : Numero(v) + " " + de + " = " + Numero(r.Value) + " " + a;
  }
  static string grupo = "Longitud";
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Conversor de medidas");
    var cuerpo = new StackPanel();
    var nombres = Grupos.Keys.ToArray();
    Action montar = () => {
      cuerpo.Children.Clear();
      var u = Grupos[grupo].Keys.ToArray();
      string de = u[1], a = u[0];
      var caja = new TextBox { Text = "1", MaxLength = 20, FontSize = 18 };
      AutomationProperties.SetName(caja, "Cantidad");
      var sale = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 4) };
      Action contar = () => {
        double x;
        sale.Text = Leer(caja.Text, out x) ? Numero(Pasar(x, de, a).Value) + " " + a : " ";
      };
      caja.TextChanged += (s, e) => contar();
      cuerpo.Children.Add(caja);
      Piezas.Lista(cuerpo, "De", u, 1, n => { de = u[n]; contar(); });
      Piezas.Lista(cuerpo, "A", u, 0, n => { a = u[n]; contar(); });
      cuerpo.Children.Add(sale);
      contar();
    };
    Piezas.Lista(en, "Qué medir", nombres, Array.IndexOf(nombres, grupo), n => { grupo = nombres[n]; montar(); });
    montar();
    en.Children.Add(cuerpo);
  }
}

// ---------- sonido de cada programa y micrófono ----------
static partial class Audio {
  [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Sesiones { void _1(); void _2(); void Todas(out ListaSesiones l); }
  [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface ListaSesiones { void Cuantas(out int n); void Una(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
  [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Sesion { void Estado(out int e); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9(); void _10(); void _11(); void Proceso(out uint id); [PreserveSig] int DelSistema(); }
  [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface Simple { void Poner(float v, ref Guid ev); void Leer(out float v); void Callar([MarshalAs(UnmanagedType.Bool)] bool si, ref Guid ev); void Callado([MarshalAs(UnmanagedType.Bool)] out bool si); }

  // Lo que está usando el sonido: nombre, volumen y cómo cambiarlo. Un programa con varias ventanas sale una vez.
  public static List<Tuple<string, int, Action<int>>> Programas(bool sonando = false) {
    var l = new Dictionary<string, List<Simple>>();
    try {
      Dispositivo d;
      Enumerador().Predeterminado(0, 1, out d);
      var id = typeof(Sesiones).GUID;
      object o;
      d.Activar(ref id, 23, IntPtr.Zero, out o);
      ListaSesiones todas;
      ((Sesiones)o).Todas(out todas);
      int n;
      todas.Cuantas(out n);
      for (int i = 0; i < n; i++) {
        object s;
        todas.Una(i, out s);
        var ses = (Sesion)s;
        int estado; uint pid;
        ses.Estado(out estado);
        if (estado == 2 || sonando && estado != 1) continue;   // ya terminada, o callada
        ses.Proceso(out pid);
        string nombre = "Sonidos de Windows";
        if (ses.DelSistema() != 0) try { using (var p = Process.GetProcessById((int)pid)) nombre = p.ProcessName; } catch (ArgumentException) { continue; }
        nombre = Sol.Mayuscula(nombre);
        if (!l.ContainsKey(nombre)) l[nombre] = new List<Simple>();
        l[nombre].Add((Simple)s);
      }
    } catch (COMException) { }
    return l.Select(x => { float f; x.Value[0].Leer(out f); var ss = x.Value; return Tuple.Create<string, int, Action<int>>(x.Key, (int)Math.Round(f * 100), v => { var g = Guid.Empty; foreach (var s in ss) s.Poner(v / 100f, ref g); }); }).OrderBy(x => x.Item1).ToList();
  }
  // Silencio del micrófono; null si no hay.
  public static bool? Micro(bool? nuevo) {
    try {
      Dispositivo d;
      Enumerador().Predeterminado(1, 2, out d);
      var id = typeof(Volumen).GUID;
      object o;
      d.Activar(ref id, 23, IntPtr.Zero, out o);
      var v = (Volumen)o;
      if (nuevo.HasValue) v.Silenciar(nuevo.Value, IntPtr.Zero);
      bool si;
      v.Silencio(out si);
      return si;
    } catch (COMException) { return null; }
  }
  public static void Mezclador(Panel en, Ventana v) {
    Ui.Rotulo(en, "Volumen por programa");
    var general = Nivel();
    if (general == null) { Ui.Texto(en, "No hay ningún altavoz ni auriculares conectados."); return; }
    Ui.Deslizador(en, "Todo", general.Value, x => Nivel(x));
    var hay = Programas();
    foreach (var p in hay) Ui.Deslizador(en, p.Item1, p.Item2, p.Item3);
    if (hay.Count == 0) Ui.Texto(en, "Ahora no suena nada.");
    var m = Micro(null);
    if (m != null) Ui.Interruptor(en, "Micrófono silenciado", m.Value, si => Micro(si));
  }
}

// ---------- descansos ----------
static class Descanso {
  static DateTime desde = DateTime.Now;
  [StructLayout(LayoutKind.Sequential)] struct Ultima { public uint Tam, Cuando; }
  [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref Ultima u);
  public static double Parado() { var u = new Ultima { Tam = 8 }; return GetLastInputInfo(ref u) ? unchecked((uint)Environment.TickCount - u.Cuando) / 1000.0 : 0; }
  // Cada cierto rato seguido usando el equipo propone parar. Levantarse cinco minutos ya cuenta como descanso.
  public static bool Toca(int minutos, DateTime ahora, double parado) {
    if (minutos <= 0 || parado > 300) { desde = ahora; return false; }
    if ((ahora - desde).TotalMinutes < minutos) return false;
    desde = ahora;
    return true;
  }
}
