// Señalar algo de la pantalla: una zona para leerla, un color o una medida. Se trabaja sobre una foto fija de la pantalla,
// así nada se mueve mientras se elige. Esc lo cancela.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

static class Recorte {
  [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
  public static BitmapSource Foto(System.Drawing.Rectangle r) {
    using (var b = new System.Drawing.Bitmap(r.Width, r.Height)) {
      using (var g = System.Drawing.Graphics.FromImage(b)) g.CopyFromScreen(r.Location, System.Drawing.Point.Empty, r.Size);
      var h = b.GetHbitmap();
      try { var s = Imaging.CreateBitmapSourceFromHBitmap(h, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; }
      finally { DeleteObject(h); }
    }
  }
  static bool abierto;
  static void Abrir(int modo, Action<BitmapSource> zona, Action<string> dato) {
    if (abierto) return;
    var w = new VentanaRecorte(modo, zona, dato);
    abierto = true;
    w.Closed += (s, e) => abierto = false;
    w.Show();
    w.Activate();
  }
  public static void Elegir(Action<BitmapSource> hecho) { Abrir(0, hecho, null); }
  public static readonly List<string> Colores = new List<string>();   // los últimos, mientras Horizonte está abierto
  public static void Color(Ventana v) {
    Abrir(1, null, c => {
      Colores.Remove(c); Colores.Insert(0, c);
      if (Colores.Count > 8) Colores.RemoveAt(8);
      Piezas.Copiar(c);
      v.Bocadillo("Color " + c + " copiado.");
    });
  }
  public static void Medir(Ventana v) { Abrir(2, null, c => { Piezas.Copiar(c); v.Bocadillo(c + ", copiado."); }); }
}

class VentanaRecorte : Window {
  readonly Canvas lienzo = new Canvas();
  readonly Rectangle marco = new Rectangle { StrokeThickness = 2, Visibility = Visibility.Collapsed };
  readonly Path sombra = new Path { Fill = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)) };
  readonly Border letrero;
  readonly TextBlock dicho = new TextBlock { FontSize = 13 };
  readonly BitmapSource foto;
  readonly int modo;
  Point desde;
  bool cogido;

  // modo: 0 zona · 1 color · 2 medida
  public VentanaRecorte(int modo_, Action<BitmapSource> zona, Action<string> dato) {
    modo = modo_;
    var pantalla = Forms.Screen.FromPoint(Forms.Cursor.Position);
    foto = Recorte.Foto(pantalla.Bounds);
    Title = "Señalar en la pantalla";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Cursor = Cursors.Cross;
    var e0 = Lugar.Escala;
    Left = pantalla.Bounds.X / e0; Top = pantalla.Bounds.Y / e0; Width = pantalla.Bounds.Width / e0; Height = pantalla.Bounds.Height / e0;
    FontFamily = new FontFamily(Estilo.Letra);
    lienzo.Background = new ImageBrush(foto) { Stretch = Stretch.Fill };
    if (modo != 1) lienzo.Children.Add(sombra);
    marco.SetResourceReference(Shape.StrokeProperty, "Acento");
    lienzo.Children.Add(marco);
    letrero = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 5, 10, 6), BorderThickness = new Thickness(1), Child = dicho, IsHitTestVisible = false };
    letrero.SetResourceReference(Border.BackgroundProperty, "Panel");
    letrero.SetResourceReference(Border.BorderBrushProperty, "Borde");
    dicho.SetResourceReference(TextBlock.ForegroundProperty, "Tinta");
    lienzo.Children.Add(letrero);
    Content = lienzo;
    dicho.Text = modo == 0 ? "Arrastra para elegir la zona · Esc para salir" : modo == 1 ? "Pulsa el color que quieras" : "Arrastra para medir · Esc para salir";
    Loaded += (s, e) => { Focus(); Sombra(Rect.Empty); Junto(Mouse.GetPosition(lienzo)); };
    KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
    MouseRightButtonUp += (s, e) => Close();
    MouseMove += (s, e) => {
      var p = e.GetPosition(lienzo);
      if (modo == 1) Muestra(p);
      else if (cogido) {
        var r = new Rect(desde, p);
        Canvas.SetLeft(marco, r.X); Canvas.SetTop(marco, r.Y); marco.Width = r.Width; marco.Height = r.Height;
        marco.Visibility = Visibility.Visible;
        Sombra(r);
        var px = Pixeles(r);
        if (modo == 2) dicho.Text = px.Width + " × " + px.Height + " puntos";
      }
      Junto(p);
    };
    MouseLeftButtonDown += (s, e) => { desde = e.GetPosition(lienzo); cogido = true; CaptureMouse(); };
    MouseLeftButtonUp += (s, e) => {
      if (!cogido) return;
      cogido = false;
      ReleaseMouseCapture();
      var p = e.GetPosition(lienzo);
      var px = Pixeles(new Rect(desde, p));
      if (modo == 1) { var c = ColorEn(p); Close(); Ui.Intentar(() => dato(c)); return; }
      if (px.Width < 6 || px.Height < 6) return;   // un toque sin querer
      Close();
      if (modo == 2) Ui.Intentar(() => dato(px.Width + " × " + px.Height));
      else { var trozo = new CroppedBitmap(foto, px); trozo.Freeze(); Ui.Intentar(() => zona(trozo)); }
    };
  }
  Int32Rect Pixeles(Rect r) {
    double kx = foto.PixelWidth / lienzo.ActualWidth, ky = foto.PixelHeight / lienzo.ActualHeight;
    int x = Math.Max(0, (int)(r.X * kx)), y = Math.Max(0, (int)(r.Y * ky));
    return new Int32Rect(x, y, Math.Min(foto.PixelWidth - x, (int)Math.Round(r.Width * kx)), Math.Min(foto.PixelHeight - y, (int)Math.Round(r.Height * ky)));
  }
  void Sombra(Rect r) {
    var todo = new RectangleGeometry(new Rect(0, 0, Width, Height));
    sombra.Data = r.IsEmpty ? (Geometry)todo : new CombinedGeometry(GeometryCombineMode.Exclude, todo, new RectangleGeometry(r));
  }
  string ColorEn(Point p) {
    var px = Pixeles(new Rect(p, new Size(1, 1)));
    var b = new byte[4];
    new FormatConvertedBitmap(new CroppedBitmap(foto, new Int32Rect(Math.Min(px.X, foto.PixelWidth - 1), Math.Min(px.Y, foto.PixelHeight - 1), 1, 1)), PixelFormats.Bgra32, null, 0).CopyPixels(b, 4, 0);
    return "#" + b[2].ToString("X2") + b[1].ToString("X2") + b[0].ToString("X2");
  }
  // Los puntos de alrededor en grande, con el elegido en el centro.
  void Muestra(Point p) {
    const int n = 11;
    var px = Pixeles(new Rect(p, new Size(1, 1)));
    int x = Math.Max(0, Math.Min(foto.PixelWidth - n, px.X - n / 2)), y = Math.Max(0, Math.Min(foto.PixelHeight - n, px.Y - n / 2));
    var lupa = new Image { Source = new CroppedBitmap(foto, new Int32Rect(x, y, n, n)), Width = 88, Height = 88, Stretch = Stretch.Fill };
    RenderOptions.SetBitmapScalingMode(lupa, BitmapScalingMode.NearestNeighbor);
    var centro = new Rectangle { Width = 8, Height = 8, Stroke = Brushes.White, StrokeThickness = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    var g = new Grid { Width = 88, Height = 88 };
    g.Children.Add(lupa); g.Children.Add(centro);
    var c = ColorEn(p);
    var f = new StackPanel();
    f.Children.Add(g);
    var t = new TextBlock { Text = c, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
    t.SetResourceReference(TextBlock.ForegroundProperty, "Tinta");
    f.Children.Add(t);
    letrero.Child = f;
  }
  void Junto(Point p) {
    letrero.Measure(new Size(400, 400));
    var t = letrero.DesiredSize;
    Canvas.SetLeft(letrero, p.X + 18 + t.Width > Width ? p.X - 18 - t.Width : p.X + 18);
    Canvas.SetTop(letrero, p.Y + 18 + t.Height > Height ? p.Y - 18 - t.Height : p.Y + 18);
  }
}

// Una frase corta abajo en el centro que se va sola. Para lo que se hace con un atajo y no abre nada.
class Notita : Window {
  static Notita ultima;
  public static void Decir(string texto) {
    if (ultima != null) ultima.Close();
    ultima = new Notita(texto);
    ultima.Show();
  }
  Notita(string texto) {
    Title = "Aviso corto de Horizon PC";
    WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false;
    AllowsTransparency = true; Background = Brushes.Transparent; SizeToContent = SizeToContent.WidthAndHeight; MaxWidth = 460;
    FontFamily = new FontFamily(Estilo.Letra); FontSize = 14; IsHitTestVisible = false;
    SetResourceReference(ForegroundProperty, "Tinta");
    BarraWindows.SinFoco(this);
    var caja = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1), Padding = new Thickness(18, 8, 18, 9), Child = new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap } };
    caja.SetResourceReference(Border.BackgroundProperty, "Panel");
    caja.SetResourceReference(Border.BorderBrushProperty, "Borde");
    Content = caja;
    var fuera = new DispatcherTimer { Interval = TimeSpan.FromSeconds(Math.Max(2.2, texto.Length * 0.06)) };
    fuera.Tick += (s, e) => Close();
    Loaded += (s, e) => { fuera.Start(); Estilo.Aparecer(caja, 0, 12); };
    Closed += (s, e) => { fuera.Stop(); if (ultima == this) ultima = null; };
    SizeChanged += (s, e) => {
      var z = Lugar.Area(Lugar.Actual);
      Left = z.Left + (z.Width - e.NewSize.Width) / 2; Top = Math.Min(z.Bottom, Lugar.Zona(Lugar.Actual).Bottom - 48) - e.NewSize.Height - 26;
    };
  }
}
