// Ventanas sueltas: diálogo base y asistente de instalación.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

class Dialogo : Window {
  protected readonly StackPanel Cuerpo = new StackPanel { Margin = new Thickness(16) };
  protected Dialogo(string titulo, double ancho, double alto) {
    Title = titulo; Width = ancho; Height = alto;
    WindowStartupLocation = WindowStartupLocation.CenterScreen;
    FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
    SetResourceReference(BackgroundProperty, "Fondo");
    SetResourceReference(ForegroundProperty, "Tinta");
    Content = new ScrollViewer { Content = Cuerpo, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
  }
  protected Button Boton(Panel en, string texto, Action a) {
    var b = new Button { Content = Estilo.T(texto) };
    b.Click += (s, e) => {
      try { a(); }
      catch (Exception ex) { Ui.Fallo(ex); }
    };
    en.Children.Add(b);
    return b;
  }
  protected void Rotulo(string texto) {
    Cuerpo.Children.Add(new TextBlock { Text = Estilo.T(texto), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4), TextWrapping = TextWrapping.Wrap });
  }
}

// Instalar es pulsar un botón. Lo demás está en «Más opciones» y no hace falta tocarlo.
class Asistente : Dialogo {
  public static bool OtroIdioma;   // se ha cambiado: hay que volver a abrirlo
  public Asistente(Preferencias pref, bool elegirIdioma = false) : base("Instalar Horizon PC", 520, 700) {
    ResizeMode = ResizeMode.CanMinimize;
    FontFamily = new System.Windows.Media.FontFamily(Estilo.Letra); FontSize = 14;
    Cuerpo.Margin = new Thickness(36, 28, 36, 20);
    SourceInitialized += (s, e) => Ventana.BarraTitulo(this, pref);
    var requisitos = Instalador.Requisitos();

    if (elegirIdioma) {
      var idioma = new ComboBox { Width = 120, HorizontalAlignment = HorizontalAlignment.Right };
      idioma.Items.Add("Español"); idioma.Items.Add("English");
      idioma.SelectedIndex = Idioma.Ingles ? 1 : 0;
      System.Windows.Automation.AutomationProperties.SetName(idioma, "Idioma");
      idioma.SelectionChanged += (s, e) => { pref.Idioma = Idioma.Ingles ? "es" : "en"; pref.Guardar(); OtroIdioma = true; Close(); };
      Cuerpo.Children.Add(idioma);
    }
    var logo = Estilo.Logo(72);
    Cuerpo.Children.Add(logo);
    Centrado("Horizon PC", 26, true);
    Centrado("Windows, más limpio y más fácil.", 14, false);
    foreach (var linea in new[] { "Un menú, una barra y unos ajustes sencillos.", "Se activa solo al encender el equipo.",
        "Puedes quitarlo cuando quieras y todo vuelve a como estaba." }) {
      var fila = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
      var g = Estilo.Glifo("\uE73E");
      g.SetResourceReference(TextBlock.ForegroundProperty, "Acento");
      fila.Children.Add(g);
      fila.Children.Add(new TextBlock { Text = linea, Margin = new Thickness(12, 0, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 380 });
      Cuerpo.Children.Add(fila);
    }
    if (requisitos != null) Centrado(requisitos, 14, true);
    var versiones = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 18, 0, 0) };
    var basica = Version(versiones, "Versión básica", "Lo justo y fácil: la mascota, los ajustes principales y ocho utilidades.");
    var normal = Version(versiones, "Versión normal", "Todo a la vista: más de 40 utilidades, panel lateral, juegos, rutinas y atajos.");
    // Quien ya lo tiene conserva la suya.
    (pref.Instalado && !pref.Basica ? normal : basica).IsChecked = true;
    Cuerpo.Children.Add(versiones);
    var luego = new TextBlock { Text = "Se puede cambiar después, en Opciones, sin reinstalar.", FontSize = 12.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap };
    luego.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
    Cuerpo.Children.Add(luego);
    var rapido = new CheckBox { Content = "Hacer mi PC más rápido (recomendado)", IsChecked = true, Margin = new Thickness(0, 22, 0, 14) };
    Cuerpo.Children.Add(rapido);

    var juego = new CheckBox { Content = new TextBlock { Text = "Instalar MSI Afterburner y RivaTuner para jugar (aceptas sus condiciones; Windows pedirá permiso)", TextWrapping = TextWrapping.Wrap },
      IsChecked = true, Margin = new Thickness(0, 0, 0, 14) };
    System.Windows.Automation.AutomationProperties.SetName(juego, "Instalar programas de juego");
    if (Herramientas.Faltan().Count > 0) Cuerpo.Children.Add(juego);
    juego.IsChecked = normal.IsChecked;
    normal.Checked += (s, e) => juego.IsChecked = true;
    basica.Checked += (s, e) => juego.IsChecked = false;

    var modelos = IA.Instalados();
    var recomendado = IA.Recomendado(IA.RamGB(), IA.DiscoGB(), IA.VramGB() ?? 0);
    Cuerpo.Children.Add(new TextBlock { FontSize = 12.5, Text = "Sol, tu asistente: cuida el equipo, te ayuda y hace lo que le pidas. Todo pasa en tu PC. " +
      (modelos.Count == 0 ? "Para que además converse puedes descargar la IA después, desde su página." : modelos.Any(m => String.Equals(Path.GetFileName(m), recomendado.Fichero, StringComparison.OrdinalIgnoreCase)) ? "Lleva incluida la IA recomendada para este equipo." :
      "Lleva una IA incluida; la recomendada para este equipo, " + recomendado.Nombre + ", se puede descargar después desde su página."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) });
    var elegir = new WrapPanel { Margin = new Thickness(0, 0, 0, 14) };
    var modo = new ComboBox { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
    foreach (var m in IA.Modos) modo.Items.Add(Estilo.T(m));
    modo.SelectedIndex = pref.Instalado && !(IA.Modo() == 1 && Sol.Actual.Visible) ? IA.Modo() : 2;   // quien tenía la figura de la 1.0 pasa a tener la mascota
    System.Windows.Automation.AutomationProperties.SetName(modo, "Cuándo trabaja el asistente");
    elegir.Children.Add(modo);
    var cual = new ComboBox { Width = 280, IsEnabled = modelos.Count > 0 };
    foreach (var m in modelos) cual.Items.Add(IA.Nombre(m));
    cual.SelectedIndex = Math.Max(0, modelos.FindIndex(m => String.Equals(Path.GetFileName(m), recomendado.Fichero, StringComparison.OrdinalIgnoreCase)));
    var elegido = modelos.FindIndex(m => m == IA.Ajustes().Modelo);
    if (elegido >= 0) cual.SelectedIndex = elegido;
    System.Windows.Automation.AutomationProperties.SetName(cual, "Modelo de IA");
    if (modelos.Count > 1) elegir.Children.Add(cual);
    Cuerpo.Children.Add(elegir);
    // Con un modelo ya instalado no se pregunta: quitarlo se hace desde la página de la IA.
    var conIA = new CheckBox { Content = "Incluir la IA para conversar (ocupa 1 GB)", IsChecked = true, Margin = new Thickness(0, 0, 0, 14) };
    if (modelos.Count > 0 && !File.Exists(IA.Ajustes().Modelo ?? "")) Cuerpo.Children.Add(conIA);

    var mas = new Expander { Header = "Más opciones", Margin = new Thickness(0, 12, 0, 0) };
    mas.SetResourceReference(ForegroundProperty, "Suave");
    var dentro = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
    mas.Content = dentro;
    var punto = new CheckBox { Content = "Crear un punto de restauración (pide permiso de administrador)" };
    dentro.Children.Add(punto);
    Button instalar = null;
    instalar = Boton(Cuerpo, "Instalar", () => {
      instalar.IsEnabled = false;
      var avisos = Instalador.Instalar(new Opciones {
        Idioma = Idioma.Codigo, Tema = pref.Tema, Nivel = rapido.IsChecked == true ? 2 : 0,
        Plan = 0, Modelo = modelos.Count > 0 && conIA.IsChecked == true ? modelos[cual.SelectedIndex] : null, ModoIA = modo.SelectedIndex,
        Basica = basica.IsChecked == true, Punto = punto.IsChecked == true, ProgramasJuego = juego.IsChecked == true });
      if (avisos.Contains("No se pudo")) MessageBox.Show(avisos, "Horizon PC");
      Close();
      Programa.Relevar();
    });
    instalar.Style = Estilo.De("Principal");
    instalar.MinHeight = 44;
    instalar.Margin = new Thickness(0);
    instalar.IsEnabled = requisitos == null;
    Cuerpo.Children.Add(mas);
  }
  static RadioButton Version(Panel en, string nombre, string para) {
    var dentro = new StackPanel();
    dentro.Children.Add(new TextBlock { Text = Estilo.T(nombre), FontWeight = FontWeights.SemiBold });
    dentro.Children.Add(new TextBlock { Text = para, FontSize = 12.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) });
    var r = new RadioButton { Content = dentro, GroupName = "version", Padding = new Thickness(12, 10, 12, 10), VerticalContentAlignment = VerticalAlignment.Top };
    System.Windows.Automation.AutomationProperties.SetName(r, Estilo.T(nombre));
    en.Children.Add(r);
    return r;
  }
  void Centrado(string texto, double tam, bool fuerte) {
    Cuerpo.Children.Add(new TextBlock { Text = texto, FontSize = tam, FontWeight = fuerte ? FontWeights.SemiBold : FontWeights.Normal,
      TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
  }
}
