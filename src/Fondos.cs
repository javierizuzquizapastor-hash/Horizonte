// El fondo de pantalla a juego con el claro u oscuro, y los dos dibujos que trae Horizonte.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Win32 = Microsoft.Win32;

static class FondoDoble {
  public static bool Quieto;   // al desinstalar: el fondo de antes ya está puesto y no se toca más
  public static string DeWindows(bool claro) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"Web\Wallpaper\Windows", claro ? "img0.jpg" : "img19.jpg"); }
  static string Dibujo(bool claro) { return Entorno.Ruta(claro ? @"fondos\horizonte-claro.png" : @"fondos\horizonte-oscuro.png"); }
  public static string DeHorizonte(bool claro) {
    var f = Dibujo(claro);
    if (!File.Exists(f)) Dibujar(claro, f);
    return f;
  }
  static bool Es(string a, string b) { return a.Equals(b, StringComparison.OrdinalIgnoreCase); }
  // El compañero de un fondo conocido; null si es una foto de la persona.
  static string Pareja(string actual, bool claro) {
    return Es(actual, DeWindows(!claro)) && File.Exists(DeWindows(claro)) ? DeWindows(claro) : Es(actual, Dibujo(!claro)) ? DeHorizonte(claro) : null;
  }
  static bool Conocido(string f) { return Es(f, DeWindows(true)) || Es(f, DeWindows(false)) || Es(f, Dibujo(true)) || Es(f, Dibujo(false)); }
  static string De(Preferencias p, bool claro) { var f = claro ? p.FotoClaro : p.FotoOscuro; return f.Length > 0 && File.Exists(f) ? f : null; }
  // Con qué cambia el fondo de ahora al pasar al otro modo; null = se queda. Una foto puesta en Windows no se toca nunca:
  // solo se alternan las dos que la persona haya elegido aquí o los fondos que ya vienen en pareja.
  static string Otro(Preferencias p, string actual, bool claro) { return (Es(actual, claro ? p.FotoOscuro : p.FotoClaro) ? De(p, claro) : null) ?? Pareja(actual, claro); }
  public static string Toca(Preferencias p, string actual, bool claro) {
    var modo = claro ? "claro" : "oscuro";
    if (!p.FondoConModo || p.FondoCarpeta.Length > 0 || actual.Length == 0 || p.FondoPuesto == modo) return null;
    p.FondoPuesto = modo;
    return Otro(p, actual, claro);
  }
  // La 1.0 cambiaba la foto de la persona por el paisaje de Horizonte y se guardaba la suya. Devuelve la que hay que reponer, o null.
  public static string Reponer(Preferencias p, string actual) {
    if (p.FondoRepuesto) return null;
    p.FondoRepuesto = true;
    var suya = new[] { p.FotoClaro, p.FotoOscuro }.Where(f => f.Length > 0 && !Conocido(f)).ToList();
    if (suya.Count != 1) return null;
    p.FotoClaro = p.FotoOscuro = "";
    return (Es(actual, Dibujo(true)) || Es(actual, Dibujo(false))) && File.Exists(suya[0]) ? suya[0] : null;
  }
  // Lo que se verá en cada modo, para enseñarlo.
  public static string Vista(Preferencias p, bool claro) {
    var actual = Fondo.Actual();
    if (!File.Exists(actual)) return De(p, claro) ?? DeHorizonte(claro);
    return Estilo.Claro(p) == claro ? actual : Otro(p, actual, claro) ?? actual;
  }
  const string Papeles = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";
  // Presentación o imágenes diarias de Windows: es una elección de la persona y ya cambia sola.
  static bool Dinamico() { return Convert.ToInt32(Win32.Registry.GetValue(Papeles.Replace("HKCU", "HKEY_CURRENT_USER"), "BackgroundType", 0) ?? 0) >= 2; }
  public static void Mirar(Preferencias p) {
    if (Quieto || !p.Instalado || Dinamico()) return;
    var antes = p.FondoPuesto;
    bool claro = Estilo.Claro(p);
    var actual = Fondo.Actual();
    bool revisado = p.FondoRepuesto;
    var suya = Reponer(p, actual);
    if (!revisado) p.Guardar();
    if (suya != null) { Fondo.Poner(suya); actual = suya; }
    var f = Toca(p, actual, claro);
    if (p.FondoPuesto != antes) p.Guardar();
    if (f == null || Es(f, Fondo.Actual())) return;
    // El primero se anota para poder volver al de antes; los siguientes solo se ponen.
    if (Nucleo.HayVivos("fondo-modo")) Fondo.Poner(f); else Nucleo.Aplicar("fondo-modo", "Fondo a juego con claro u oscuro", new[] { new Cambio { Tipo = "fondo", Valor = f } });
  }
  // Una elección hecha a mano: se guarda para ese modo y, si es el de ahora, se pone.
  public static void Elegir(Preferencias p, bool claro, string foto) {
    if (claro) p.FotoClaro = foto; else p.FotoOscuro = foto;
    // Para el otro modo: la que se ve ahora queda como la de este, y así hay dos que alternar.
    if (Estilo.Claro(p) != claro) {
      var ahora = Fondo.Actual();
      // Windows reescribe ese archivo con cada fondo: para recordarlo hace falta una copia.
      if (ahora.EndsWith("TranscodedWallpaper", StringComparison.OrdinalIgnoreCase) && File.Exists(ahora)) {
        var copia = Entorno.Ruta(claro ? @"fondos\tuyo-oscuro.jpg" : @"fondos\tuyo-claro.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(copia));
        File.Copy(ahora, copia, true);
        Fondo.Poner(ahora = copia);
      }
      if (File.Exists(ahora)) { if (claro) p.FotoOscuro = ahora; else p.FotoClaro = ahora; }
    } else {
      p.FondoPuesto = claro ? "claro" : "oscuro";
      Nucleo.Aplicar("personalizacion", "Fondo de pantalla", new[] { Cambio.Dword(Papeles, "BackgroundType", 0), new Cambio { Tipo = "fondo", Valor = foto } });
    }
    p.Guardar();
  }

  // El mismo paisaje de día y de noche: un sol que asoma sobre el horizonte, como el logo.
  static void Dibujar(bool claro, string fichero) {
    const double An = 2560, Al = 1440;
    Func<string, Color> c = s => (Color)ColorConverter.ConvertFromString(s);
    var d = new DrawingVisual();
    using (var g = d.RenderOpen()) {
      g.DrawRectangle(new LinearGradientBrush(c(claro ? "#CFE4F8" : "#0A101C"), c(claro ? "#FDF1DF" : "#2A3650"), 90), null, new Rect(0, 0, An, Al));
      var centro = new Point(An / 2, 1010);
      var luz = c(claro ? "#FFD98A" : "#E9A65A"); var nada = luz; nada.A = 0; luz.A = (byte)(claro ? 150 : 70);
      g.DrawEllipse(new RadialGradientBrush(luz, nada), null, centro, 900, 900);
      g.DrawEllipse(new SolidColorBrush(c(claro ? "#FFC857" : "#F0B469")), null, centro, 210, 210);
      // Tres lomas, de lejos a cerca.
      var lomas = claro ? new[] { "#A9CBEA", "#7FB0DE", "#4F90CC" } : new[] { "#1C2740", "#141D31", "#0C1322" };
      for (int i = 0; i < 3; i++) g.DrawEllipse(new SolidColorBrush(c(lomas[i])), null, new Point(An / 2 + new[] { 0, -700, 800 }[i], new[] { 3010, 3130, 3240 }[i]), new[] { 4200, 3300, 3500 }[i], 2000);
    }
    var mapa = new RenderTargetBitmap((int)An, (int)Al, 96, 96, PixelFormats.Pbgra32);
    mapa.Render(d);
    var png = new PngBitmapEncoder();
    png.Frames.Add(BitmapFrame.Create(mapa));
    Directory.CreateDirectory(Path.GetDirectoryName(fichero));
    using (var s = File.Create(fichero + ".parte")) png.Save(s);
    File.Move(fichero + ".parte", fichero);
  }
}

partial class Ventana {
  // Dos vistas pequeñas, claro y oscuro; se pulsa la que se quiera cambiar.
  void FondoDePantalla() {
    var f = Fila();
    foreach (var c in new[] { true, false }) {
      bool claro = c;
      var nombre = claro ? "Con colores claros" : "Con colores oscuros";
      var foto = new Border { Width = 176, Height = 99, CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 0, 0, 6) };
      try {
        var b = new BitmapImage();
        b.BeginInit(); b.UriSource = new Uri(FondoDoble.Vista(Pref, claro)); b.DecodePixelWidth = 352; b.CacheOption = BitmapCacheOption.OnLoad; b.CreateOptions = BitmapCreateOptions.IgnoreImageCache; b.EndInit();
        foto.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill };
      } catch (Exception ex) { Registro.Anotar("Vista del fondo: " + ex.Message); foto.SetResourceReference(Border.BackgroundProperty, "Elevado"); }   // un formato que no se sabe enseñar
      var dentro = new StackPanel();
      dentro.Children.Add(foto);
      dentro.Children.Add(new TextBlock { Text = nombre, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center });
      var boton = Boton(f, "", () => {
        var d = new Win32.OpenFileDialog { Filter = "Imágenes|*.jpg;*.jpeg;*.png;*.bmp" };
        if (d.ShowDialog(this) == true) { FondoDoble.Elegir(Pref, claro, d.FileName); Ir(Actual); Decir(T("Listo.")); }
      });
      boton.Content = dentro; boton.Padding = new Thickness(6); boton.ToolTip = "Elegir una foto";
      AutomationProperties.SetName(boton, "Elegir una foto. " + nombre);
    }
    var g = Fila();
    Action<string, Func<bool, string>> juego = (texto, cual) => Boton(g, texto, () => {
      FondoDoble.Elegir(Pref, true, cual(true)); FondoDoble.Elegir(Pref, false, cual(false));
      Ir(Actual); Decir(T("Listo."));
    });
    juego("Los de Horizon PC", FondoDoble.DeHorizonte);
    if (File.Exists(FondoDoble.DeWindows(true)) && File.Exists(FondoDoble.DeWindows(false))) juego("Los de Windows", FondoDoble.DeWindows);
    Marca(pagina, "Cambiar el fondo al pasar de claro a oscuro", Pref.FondoConModo, si => { Pref.FondoConModo = si; Pref.FondoPuesto = ""; Pref.Guardar(); if (si) FondoDoble.Mirar(Pref); });
  }
}
