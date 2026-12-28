// Preferencias, aspecto (claro, oscuro o como Windows), controles e idioma.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

sealed class Preferencias {
  public string Tema = "Sistema", Idioma = "es", Acento = "Sistema", Perfil = "Equilibrado";
  public bool Animaciones = true, GamingAutomatico = true, Instalado, TeclaWindows = true, BarraPropia = true, Isla = true;
  public int Intervalo = 2, PlanPersonalizado = 0;
  public List<string> IslaModulos = new List<string> { "ia", "equipo", "sonido", "musica", "energia", "juego" };
  public bool IslaDatos;
  public bool Lateral = true;
  public string LateralLado = "Derecha", LateralAltura = "Centro";
  static readonly string[] Antes = { "calculadora", "avisos", "nota", "cronometro", "musica", "captura" };
  public List<string> LateralUtiles = new List<string> { "calculadora", "nota", "captura", "traductor", "transcriptor" };
  public int Version;      // 2: panel lateral con menos cosas de salida. 3: traductor, transcriptor y WhatsApp
  public List<string> LateralWebs = new List<string> { "whatsapp", "tiktok", "youtube", "instagram", "spotify" };
  public Dictionary<string, string> Atajos = new Dictionary<string, string>();   // solo los cambiados
  public bool Portapapeles, AhorroSolo, LuzCalida, ModoPorHoras, Sencillo, IslaMusica, ActualizarSola;
  public string LuzDe = "21:00", LuzA = "07:00", ClaroDe = "08:00", OscuroDe = "20:00", ModoPuesto = "", FondoCarpeta = "";
  public int LuzFuerza = 50, FondoMinutos = 60, Descanso;
  public long FondoUltimo;   // cuándo se cambió el fondo, en UTC
  public string Zonas = "Dos mitades";
  public bool FondoConModo = true, FondoRepuesto, Optimizar = true, AvisarVersion = true;
  public string FondoPuesto = "", FotoClaro = "", FotoOscuro = "";   // para qué modo está puesto el de ahora, y el de cada uno
  public bool BarraBuscar = true, BarraTodas = true;
  public string BarraReloj = "Hora y fecha", BarraIconos = "Según el sitio", IslaSitio = "Centro";
  public List<SitioPropio> MisWebs = new List<SitioPropio>();

  // Versión básica: menos cosas a la vista. Lo que había en la islita y el panel se guarda para devolverlo al volver a la normal.
  public bool Basica, NormalLateral = true;
  public List<string> NormalIsla;
  public void PonerBasica(bool si) {
    if (si == Basica) return;
    Basica = si;
    if (si) { NormalLateral = Lateral; NormalIsla = IslaModulos; Lateral = false; IslaModulos = new List<string> { "ia", "sonido", "musica" }; }
    else { Lateral = NormalLateral; IslaModulos = NormalIsla ?? IslaModulos; NormalIsla = null; }
  }

  // La tecla Windows va con la barra: con la de Windows, abre el Inicio de Windows. Luego se puede cambiar aparte.
  public void PonerBarra(bool propia) { BarraPropia = TeclaWindows = propia; }

  static string Fichero { get { return Entorno.Ruta("preferencias.json"); } }
  public static Preferencias Leer() {
    var p = Guardado.Leer<Preferencias>(Fichero);
    // Quien nunca cambió el panel lateral recibe el sencillo, una sola vez; lo elegido a mano se respeta.
    if (p.Version < 2) { if (p.LateralUtiles.SequenceEqual(Antes)) p.LateralUtiles = new List<string> { "calculadora", "avisos", "nota", "captura" }; p.Version = 2; }
    if (p.Version < 3) {
      foreach (var u in new[] { "traductor", "transcriptor" }) if (!p.LateralUtiles.Contains(u)) p.LateralUtiles.Add(u);
      if (p.LateralWebs.Count > 0 && !p.LateralWebs.Contains("whatsapp")) p.LateralWebs.Insert(0, "whatsapp");
      p.Version = 3;
    }
    if (p.Version < 4) { if (!p.BarraPropia) p.TeclaWindows = false; p.Version = 4; }
    return p;
  }
  public void Guardar() { Guardado.Escribir(Fichero, this); }
}

static class Estilo {
  public static readonly string[] NombresAcento = { "Azul", "Rojo", "Verde", "Naranja", "Violeta" };
  public const string Iconos = "Segoe Fluent Icons, Segoe MDL2 Assets", Letra = "Segoe UI Variable Text, Segoe UI";

  static SolidColorBrush Color_(string hex) {
    return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
  }
  const string Personalizar = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
  public static bool Claro(Preferencias p) {
    if (p.Tema != "Sistema") return p.Tema == "Blanco";
    return !0.Equals(Microsoft.Win32.Registry.GetValue(Personalizar, "AppsUseLightTheme", 1));
  }
  // Un color casi igual que el fondo no se distinguiría: se aparta lo justo.
  public static string Visible(string hex, bool claro) {
    var c = (Color)ColorConverter.ConvertFromString(hex);
    double luz = c.R * 0.299 + c.G * 0.587 + c.B * 0.114;
    Func<byte, int> f = x => claro && luz > 190 ? (int)(x * 190 / luz) : !claro && luz < 75 ? (int)Math.Min(255, x + 75 - luz) : x;
    return "#" + f(c.R).ToString("X2") + f(c.G).ToString("X2") + f(c.B).ToString("X2");
  }
  // El color de Windows, uno de los cinco de Horizonte o el que elija la persona.
  static SolidColorBrush Acento_(Preferencias p) {
    int i = Array.IndexOf(NombresAcento, p.Acento);
    if (i >= 0) return Color_(Personalizacion.Acentos[i]);
    if (System.Text.RegularExpressions.Regex.IsMatch(p.Acento, "^#[0-9A-Fa-f]{6}$")) return Color_(Visible(p.Acento, Claro(p)));
    var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\DWM", "AccentColor", null);
    if (!(v is int)) return Color_(Personalizacion.Acentos[0]);
    uint abgr = unchecked((uint)(int)v);
    return new SolidColorBrush(System.Windows.Media.Color.FromRgb((byte)abgr, (byte)(abgr >> 8), (byte)(abgr >> 16)));
  }
  // ---------- movimiento: corto, una vez y solo si Horizonte y Windows lo tienen puesto ----------
  public static bool Movimiento;
  static DoubleAnimation Paso(double de, double a, int ms) {
    // Al terminar manda otra vez el valor de siempre: nada queda a medias si se interrumpe.
    return new DoubleAnimation(de, a, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop };
  }
  // Aparece deslizándose unos píxeles hasta su sitio.
  public static void Aparecer(FrameworkElement e, double x, double y, int ms = 180) {
    if (!Movimiento) return;
    var t = new TranslateTransform();
    e.RenderTransform = t;
    e.BeginAnimation(UIElement.OpacityProperty, Paso(0, 1, ms));
    if (x != 0) t.BeginAnimation(TranslateTransform.XProperty, Paso(x, 0, ms));
    if (y != 0) t.BeginAnimation(TranslateTransform.YProperty, Paso(y, 0, ms));
  }
  // Se abre desde un trozo de sí mismo; solo cambia lo que se pinta, no se recoloca nada.
  public static void Crecer(FrameworkElement e, Size desde, int ms = 200) {
    if (!Movimiento || e.ActualHeight <= desde.Height) return;
    const double curva = 14;
    var inicio = new Rect((e.ActualWidth - desde.Width) / 2, -curva, desde.Width, desde.Height + curva);
    var recorte = new RectangleGeometry(inicio, curva, curva);   // recortado desde ya: el primer fotograma no la enseña entera
    var a = new RectAnimation(inicio, new Rect(0, -curva, e.ActualWidth, e.ActualHeight + curva),
      TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
    a.Completed += (s, x) => { if (e.Clip == recorte) e.Clip = null; };
    e.Clip = recorte;
    recorte.BeginAnimation(RectangleGeometry.RectProperty, a);
  }
  public static void Ancho(FrameworkElement e, double nuevo) {
    var antes = e.Width;
    if (antes == nuevo) return;
    e.Width = nuevo;
    if (Movimiento && !double.IsNaN(antes)) e.BeginAnimation(FrameworkElement.WidthProperty, Paso(antes, nuevo, 150));
  }
  // La bola del interruptor se desliza, y los botones se iluminan poco a poco.
  static void PrepararMovimiento() {
    RoutedEventHandler deslizar = (s, x) => {
      var c = (CheckBox)s;
      if (!Movimiento || !c.IsLoaded || c.Template == null) return;
      var bola = c.Template.FindName("bola", c) as FrameworkElement;
      if (bola == null) return;
      var t = new TranslateTransform();
      bola.RenderTransform = t;
      t.BeginAnimation(TranslateTransform.XProperty, Paso(c.IsChecked == true ? -20 : 20, 0, 140));
    };
    EventManager.RegisterClassHandler(typeof(CheckBox), System.Windows.Controls.Primitives.ToggleButton.CheckedEvent, deslizar);
    EventManager.RegisterClassHandler(typeof(CheckBox), System.Windows.Controls.Primitives.ToggleButton.UncheckedEvent, deslizar);
    Action<object, double, double> luz = (s, de, a) => {
      var b = (Button)s;
      var e = !Movimiento || b.Template == null ? null : b.Template.FindName("e", b) as FrameworkElement;
      if (e != null) e.BeginAnimation(UIElement.OpacityProperty, Paso(de, a, 110));
    };
    EventManager.RegisterClassHandler(typeof(Button), Button.ClickEvent, new RoutedEventHandler((s, x) => BarraWindows.Pulsado = DateTime.Now));
    EventManager.RegisterClassHandler(typeof(Button), UIElement.MouseEnterEvent, new System.Windows.Input.MouseEventHandler((s, x) => luz(s, 0, 0.08)));
    EventManager.RegisterClassHandler(typeof(Button), UIElement.MouseLeaveEvent, new System.Windows.Input.MouseEventHandler((s, x) => luz(s, 0.08, 0)));
  }

  // Lo que se ve de fuera: si Windows no ha cambiado de colores ni de animaciones, no hay nada que repintar.
  public static string Aspecto(Preferencias p) { return Claro(p) + " " + Acento_(p).Color + " " + SystemParameters.ClientAreaAnimation; }
  public static Action AlCambiar;   // el fondo de pantalla va a juego
  public static void Aplicar(Preferencias p) {
    var r = Application.Current.Resources;
    Movimiento = p.Animaciones && SystemParameters.ClientAreaAnimation;
    bool claro = Claro(p);
    r["Fondo"] = Color_(claro ? "#F3F3F3" : "#1C1C1C");
    r["Panel"] = Color_(claro ? "#FBFBFB" : "#272727");
    r["Elevado"] = Color_(claro ? "#EAEAEA" : "#353535");
    r["Encima"] = Color_(claro ? "#DEDEDE" : "#404040");
    r["Borde"] = Color_(claro ? "#DCDCDC" : "#3A3A3A");
    r["Tinta"] = Color_(claro ? "#1B1B1B" : "#FFFFFF");
    r["Suave"] = Color_(claro ? "#5C5C5C" : "#C5C5C5");
    var acento = Acento_(p);
    r["Acento"] = acento;
    var c = acento.Color;
    r["SobreAcento"] = Color_(c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 150 ? "#000000" : "#FFFFFF");
    foreach (Window w in Application.Current.Windows) Ventana.BarraTitulo(w, p);
    if (AlCambiar != null) AlCambiar();
  }

  // El logo: un sol que asoma sobre el horizonte. El mismo dibujo que el icono del programa.
  public static FrameworkElement Logo(double lado) {
    var lienzo = new Canvas { Width = 32, Height = 32 };
    var fondo = new System.Windows.Shapes.Rectangle { Width = 32, Height = 32, RadiusX = 7, RadiusY = 7 };
    fondo.Fill = Color_("#0067C0");   // el mismo azul que el icono del programa
    lienzo.Children.Add(fondo);
    var sol = new System.Windows.Shapes.Path { Data = Geometry.Parse("M 8,19 A 8,8 0 0 1 24,19 Z M 5,21.5 H 27 V 24 H 5 Z") };
    sol.Fill = Brushes.White;
    lienzo.Children.Add(sol);
    return new Viewbox { Width = lado, Height = lado, Child = lienzo };
  }
  public static TextBlock Glifo(string c, double tam = 16) {
    return new TextBlock { Text = c, FontFamily = new FontFamily(Iconos), FontSize = tam,
      VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
  }

  const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns:s='clr-namespace:System;assembly=mscorlib'>
 <Style x:Key='Foco'><Setter Property='Control.Template'><Setter.Value><ControlTemplate>
   <Rectangle Margin='-2' Stroke='{DynamicResource Tinta}' StrokeThickness='2' RadiusX='7' RadiusY='7'/>
 </ControlTemplate></Setter.Value></Setter></Style>

 <Style TargetType='Button'>
  <Setter Property='Background' Value='{DynamicResource Elevado}'/>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='Padding' Value='14,7'/>
  <Setter Property='MinHeight' Value='34'/>
  <Setter Property='Margin' Value='0,0,8,8'/>
  <Setter Property='FocusVisualStyle' Value='{StaticResource Foco}'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='Button'>
    <Grid>
     <Border x:Name='b' Background='{TemplateBinding Background}' CornerRadius='6'/>
     <Border x:Name='e' Background='{DynamicResource Tinta}' CornerRadius='6' Opacity='0'/>
     <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
    </Grid>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='e' Property='Opacity' Value='0.08'/></Trigger>
     <Trigger Property='IsPressed' Value='True'><Setter TargetName='e' Property='Opacity' Value='0.14'/></Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>
 <Style x:Key='Principal' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
  <Setter Property='Background' Value='{DynamicResource Acento}'/><Setter Property='Foreground' Value='{DynamicResource SobreAcento}'/>
  <Setter Property='FontWeight' Value='SemiBold'/>
 </Style>
 <Style x:Key='Plano' TargetType='Button' BasedOn='{StaticResource {x:Type Button}}'>
  <Setter Property='Background' Value='Transparent'/><Setter Property='Margin' Value='0'/>
 </Style>

 <Style TargetType='CheckBox'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/><Setter Property='Margin' Value='0,5,0,5'/>
  <Setter Property='Background' Value='Transparent'/><Setter Property='FocusVisualStyle' Value='{StaticResource Foco}'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='CheckBox'>
    <DockPanel Background='{TemplateBinding Background}'>
     <Border x:Name='pista' DockPanel.Dock='Left' Width='40' Height='20' CornerRadius='10' BorderThickness='1' BorderBrush='{DynamicResource Suave}' Background='Transparent' VerticalAlignment='Center' Margin='0,0,10,0'>
      <Ellipse x:Name='bola' Width='12' Height='12' Fill='{DynamicResource Suave}' HorizontalAlignment='Left' Margin='3,0,3,0'/>
     </Border>
     <ContentPresenter VerticalAlignment='Center' RecognizesAccessKey='True'/>
    </DockPanel>
    <ControlTemplate.Triggers>
     <Trigger Property='IsChecked' Value='True'>
      <Setter TargetName='pista' Property='Background' Value='{DynamicResource Acento}'/>
      <Setter TargetName='pista' Property='BorderBrush' Value='{DynamicResource Acento}'/>
      <Setter TargetName='bola' Property='Fill' Value='{DynamicResource SobreAcento}'/>
      <Setter TargetName='bola' Property='HorizontalAlignment' Value='Right'/>
     </Trigger>
     <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>

 <Style TargetType='RadioButton'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/><Setter Property='Margin' Value='0,0,6,6'/>
  <Setter Property='Padding' Value='14,7'/><Setter Property='MinHeight' Value='34'/>
  <Setter Property='FocusVisualStyle' Value='{StaticResource Foco}'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='RadioButton'>
    <Border x:Name='b' CornerRadius='6' Background='{DynamicResource Elevado}' Padding='{TemplateBinding Padding}'>
     <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Encima}'/></Trigger>
     <Trigger Property='IsChecked' Value='True'>
      <Setter TargetName='b' Property='Background' Value='{DynamicResource Acento}'/>
      <Setter Property='Foreground' Value='{DynamicResource SobreAcento}'/>
     </Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate>
  </Setter.Value></Setter>
 </Style>

 <Style x:Key='Tramo' TargetType='RepeatButton'>
  <Setter Property='Focusable' Value='False'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'>
   <Border Background='Transparent'><Border Height='4' CornerRadius='2' Background='{TemplateBinding Background}' VerticalAlignment='Center'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='Slider'>
  <Setter Property='FocusVisualStyle' Value='{StaticResource Foco}'/><Setter Property='IsMoveToPointEnabled' Value='True'/>
  <Setter Property='SmallChange' Value='2'/><Setter Property='LargeChange' Value='10'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Slider'>
   <Track x:Name='PART_Track' Height='24'>
    <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource Tramo}' Background='{DynamicResource Acento}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource Tramo}' Background='{DynamicResource Suave}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
      <Grid><Ellipse Width='18' Height='18' Fill='{DynamicResource Encima}'/><Ellipse Width='10' Height='10' Fill='{DynamicResource Acento}'/></Grid>
    </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track>
  </ControlTemplate></Setter.Value></Setter>
 </Style>

 <Style TargetType='TextBox'>
  <Setter Property='Background' Value='{DynamicResource Panel}'/><Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='CaretBrush' Value='{DynamicResource Tinta}'/><Setter Property='BorderBrush' Value='{DynamicResource Borde}'/>
  <Setter Property='Padding' Value='8,7'/><Setter Property='Margin' Value='0,0,0,8'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
   <Border x:Name='b' CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1,1,1,2'>
    <ScrollViewer x:Name='PART_ContentHost'/>
   </Border>
   <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Acento}'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>

 <Style TargetType='ComboBoxItem'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'>
   <Border x:Name='b' CornerRadius='4' Padding='10,6' Margin='4,1' Background='Transparent'><ContentPresenter/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Encima}'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ComboBox'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/><Setter Property='MinHeight' Value='34'/>
  <Setter Property='Margin' Value='0,0,8,8'/><Setter Property='FocusVisualStyle' Value='{StaticResource Foco}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
   <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
     <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
      <Border CornerRadius='6' Background='{DynamicResource Elevado}'>
       <TextBlock Text='&#xE70D;' FontFamily='Segoe Fluent Icons, Segoe MDL2 Assets' FontSize='10' Foreground='{DynamicResource Suave}' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,12,0'/>
      </Border>
     </ControlTemplate></ToggleButton.Template>
    </ToggleButton>
    <ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='12,0,32,0' VerticalAlignment='Center'/>
    <Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True' Focusable='False'>
     <Border MinWidth='{TemplateBinding ActualWidth}' MaxHeight='280' CornerRadius='8' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' Padding='0,4'>
      <ScrollViewer><ItemsPresenter/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
  </ControlTemplate></Setter.Value></Setter>
 </Style>

 <Style TargetType='ListBoxItem'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
   <Border x:Name='b' CornerRadius='6' Padding='10,6' Margin='2,1' Background='Transparent'><ContentPresenter/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Elevado}'/></Trigger>
    <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Encima}'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ListBox'>
  <Setter Property='Background' Value='Transparent'/><Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='BorderThickness' Value='0'/><Setter Property='Margin' Value='0,0,0,8'/>
  <Setter Property='ScrollViewer.HorizontalScrollBarVisibility' Value='Disabled'/>
 </Style>

 <Style x:Key='Pagina' TargetType='RepeatButton'>
  <Setter Property='Focusable' Value='False'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ScrollBar'>
  <Setter Property='Width' Value='10'/><Setter Property='MinWidth' Value='10'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
   <Track x:Name='PART_Track' IsDirectionReversed='True' Opacity='0.45'>
    <Track.Resources><s:Double x:Key='{x:Static SystemParameters.VerticalScrollBarButtonHeightKey}'>56</s:Double></Track.Resources>
    <Track.DecreaseRepeatButton><RepeatButton Style='{StaticResource Pagina}' Command='ScrollBar.PageUpCommand'/></Track.DecreaseRepeatButton>
    <Track.IncreaseRepeatButton><RepeatButton Style='{StaticResource Pagina}' Command='ScrollBar.PageDownCommand'/></Track.IncreaseRepeatButton>
    <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>
      <Border Margin='2' CornerRadius='3' Background='{DynamicResource Suave}' Opacity='0.5'/>
    </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
   </Track>
   <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='PART_Track' Property='Opacity' Value='1'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
  <Style.Triggers><Trigger Property='Orientation' Value='Horizontal'><Setter Property='Height' Value='0'/><Setter Property='MinHeight' Value='0'/></Trigger></Style.Triggers>
 </Style>

 <Style TargetType='ContextMenu'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/><Setter Property='HasDropShadow' Value='False'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ContextMenu'>
   <Border CornerRadius='8' Background='{DynamicResource Panel}' BorderBrush='{DynamicResource Borde}' BorderThickness='1' Padding='4'><StackPanel IsItemsHost='True'/></Border>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='MenuItem'>
  <Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='MenuItem'>
   <Border x:Name='b' CornerRadius='4' Padding='14,7' Background='Transparent'><ContentPresenter ContentSource='Header'/></Border>
   <ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Elevado}'/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
 </Style>
 <Style TargetType='ToolTip'>
  <Setter Property='Background' Value='{DynamicResource Panel}'/><Setter Property='Foreground' Value='{DynamicResource Tinta}'/>
  <Setter Property='BorderBrush' Value='{DynamicResource Borde}'/><Setter Property='Padding' Value='10,6'/>
 </Style>
</ResourceDictionary>";

  public static void Cargar(Preferencias p) {
    var r = Application.Current.Resources;
    Aplicar(p);
    PrepararMovimiento();
    r.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(Xaml));
  }
  public static Style De(string nombre) { return (Style)Application.Current.FindResource(nombre); }

  // ---------- idioma ----------
  public static bool Ingles;
  public static string T(string es) {
    string en;
    return Ingles && en_.TryGetValue(es, out en) ? en : es;
  }
  static readonly Dictionary<string, string> en_ = new Dictionary<string, string> {
    { "Estado", "Status" }, { "Avanzado", "Advanced" }, { "Dispositivos y sistema", "Devices and system" }, { "Inicio", "Home" }, { "Rendimiento", "Performance" }, { "Limpieza", "Cleanup" },
    { "Personalización", "Personalization" }, { "Seguridad", "Security" }, { "IA", "AI" }, { "Opciones", "Options" }, { "Configuración", "Settings" }, { "Recuperación", "Recovery" },
    { "Estado del equipo", "PC status" }, { "Accesos", "Shortcuts" }, { "Abrir el menú", "Open menu" },
    { "Controles rápidos", "Quick controls" }, { "Volumen", "Volume" }, { "Brillo", "Brightness" }, { "no disponible", "not available" },
    { "Ahora mismo", "Right now" }, { "Protección", "Protection" }, { "Procesos", "Processes" }, { "Perfil de rendimiento", "Performance profile" }, { "Medir ahora", "Measure now" },
    { "Activar el modo juego", "Turn game mode on" }, { "Quitar el modo juego", "Turn game mode off" }, { "Juegos", "Games" },
    { "Añadir juego…", "Add game…" }, { "Detectar juegos automáticamente", "Detect games automatically" }, { "Quitar", "Remove" },
    { "Excluir / incluir", "Exclude / include" }, { "Opciones oficiales de la GPU", "Official GPU settings" },
    { "Niveles de limpieza", "Cleanup levels" }, { "Aplicar nivel", "Apply level" }, { "Deshacer limpieza", "Undo cleanup" },
    { "Archivos temporales", "Temporary files" }, { "Calcular espacio", "Calculate size" }, { "Borrar temporales", "Delete temporary files" },
    { "Programas de inicio", "Startup programs" }, { "Aplicaciones preinstaladas", "Preinstalled apps" }, { "Buscar aplicaciones", "Find apps" },
    { "Quitar seleccionadas", "Remove selected" }, { "Fondo de pantalla…", "Wallpaper…" }, { "Exportar perfil…", "Export profile…" },
    { "Importar perfil…", "Import profile…" }, { "Análisis rápido", "Quick scan" }, { "Análisis completo", "Full scan" },
    { "Analizar carpeta…", "Scan folder…" }, { "Volver a mirar", "Refresh" }, { "Abrir Seguridad de Windows", "Open Windows Security" },
    { "Activar IA", "Turn AI on" }, { "Apagar IA", "Turn AI off" }, { "Pausar respuesta", "Stop answer" }, { "Desinstalar IA", "Uninstall AI" },
    { "Preguntar", "Ask" }, { "Datos enviados al modelo", "Data sent to the model" }, { "Modelo", "Model" }, { "Comprobar disponibilidad y licencia", "Check availability and license" },
    { "Descargar modelo", "Download model" }, { "Tema", "Theme" }, { "Color de acento", "Accent color" }, { "Animaciones", "Animations" },
    { "Versión básica", "Basic version" }, { "Versión normal", "Standard version" }, { "Pasar a la versión normal", "Switch to the standard version" },
    { "Idioma", "Language" }, { "Asistente de instalación", "Setup assistant" }, { "Desinstalar Horizonte", "Uninstall Horizonte" },
    { "Historial de cambios", "Change history" }, { "Deshacer seleccionado", "Undo selected" }, { "Deshacer todo", "Undo all" },
    { "Instalar", "Install" }, { "Cancelar", "Cancel" }, { "Listo.", "Done." }, { "Trabajando…", "Working…" }, { "Buscar aplicación", "Search app" },
    { "Anclar / desanclar", "Pin / unpin" }, { "Abrir", "Open" }, { "Abrir carpeta de registros", "Open log folder" },
  };
}
