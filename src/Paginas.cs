// Las secciones avanzadas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Win32 = Microsoft.Win32;

partial class Ventana {
  ListBox Lista(double alto) {
    var l = new ListBox { MaxHeight = alto };
    pagina.Children.Add(l);
    return l;
  }
  // Un dibujo pequeño y su frase: ✓ lo que está bien, y resaltado lo que hay que mirar.
  static void Linea(Panel en, string glifo, string texto, bool bien, string nota = null) {
    var fila = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
    var g = Estilo.Glifo(glifo, 14);
    g.Width = 26; g.VerticalAlignment = VerticalAlignment.Top; g.Margin = new Thickness(0, 3, 0, 0);
    g.SetResourceReference(TextBlock.ForegroundProperty, bien ? "Acento" : "Tinta");
    fila.Children.Add(g);
    var t = new TextBlock { TextWrapping = TextWrapping.Wrap };
    t.Inlines.Add(new System.Windows.Documents.Run(texto));
    if (nota != null) {
      var n = new System.Windows.Documents.Run("\n" + nota) { FontSize = 12 };
      n.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Suave");
      t.Inlines.Add(n);
    }
    fila.Children.Add(t);
    en.Children.Add(fila);
  }
  static string Elegido(ListBox l) {
    var i = l.SelectedItem as ListBoxItem;
    if (i == null) throw new InvalidOperationException("Selecciona primero un elemento de la lista.");
    return (string)i.Tag;
  }
  // Las listas largas se llenan con la página ya a la vista: si no, tarda en abrirse.
  void Luego(Action a) { Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, (Action)(() => Ui.Intentar(a))); }
  static void Poner(ListBox l, string texto, string id) { l.Items.Add(new ListBoxItem { Content = texto, Tag = id }); }

  // Un nombre, su cifra y una raya que se llena.
  sealed class Medidor {
    readonly StackPanel todo = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
    readonly TextBlock nombre = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis }, cifra = new TextBlock { Margin = new Thickness(12, 0, 0, 0) };
    readonly ColumnDefinition lleno = new ColumnDefinition(), hueco = new ColumnDefinition();
    public Medidor(Panel en) {
      var arriba = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
      cifra.SetResourceReference(TextBlock.ForegroundProperty, "Suave");
      DockPanel.SetDock(cifra, Dock.Right);
      arriba.Children.Add(cifra); arriba.Children.Add(nombre);
      var raya = new Grid();
      raya.ColumnDefinitions.Add(lleno); raya.ColumnDefinitions.Add(hueco);
      var fondo = new Border { Height = 4, CornerRadius = new CornerRadius(2) };
      fondo.SetResourceReference(Border.BackgroundProperty, "Elevado");
      Grid.SetColumnSpan(fondo, 2);
      var tinta = new Border { Height = 4, CornerRadius = new CornerRadius(2) };
      tinta.SetResourceReference(Border.BackgroundProperty, "Acento");
      raya.Children.Add(fondo); raya.Children.Add(tinta);
      todo.Children.Add(arriba); todo.Children.Add(raya);
      en.Children.Add(todo);
    }
    // Sin dato no hay raya: este equipo no lo mide.
    public void Poner(string que, double? parte, string dice) {
      todo.Visibility = parte == null ? Visibility.Collapsed : Visibility.Visible;
      var p = Math.Max(0, Math.Min(1, parte ?? 0));
      nombre.Text = que; cifra.Text = dice;
      lleno.Width = new GridLength(p, GridUnitType.Star); hueco.Width = new GridLength(1 - p, GridUnitType.Star);
    }
  }
  static void PonerMemoria(Medidor en, Muestra m) { en.Poner("Memoria", m.RamTotal == 0 ? (double?)null : 1 - (double)m.RamLibre / m.RamTotal, Monitor.GB(m.RamTotal - m.RamLibre) + " de " + Monitor.GB(m.RamTotal)); }
  static void PonerCpu(Medidor en, Muestra m) { en.Poner("Procesador", m.Cpu / 100 ?? 0, m.Cpu == null ? "midiendo…" : Monitor.Pct(m.Cpu)); }

  // ---------- Inicio ----------
  void PaginaInicio() {
    Titulo("Estado del equipo");
    Texto(Environment.MachineName + " · " + Entorno.Windows);
    Medidor cpu = new Medidor(pagina), ram = new Medidor(pagina), disco = new Medidor(pagina);
    var estado = Texto("");
    Titulo("Temperaturas");
    var calores = Enumerable.Range(0, 6).Select(i => new Medidor(pagina)).ToList();
    foreach (var c in calores) c.Poner("", null, "");
    var sinCalor = Texto("Midiendo…");
    var medidor = Boton(Fila(), "Ver también la del procesador", () => { AbrirAsistente(); Cerebro.Cumplir("hacer:temperatura", this); });
    medidor.Visibility = Visibility.Collapsed;
    var total = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)).TotalSize / 1073741824.0;
    Action<Muestra> pintar = m => {
      var libre = IA.DiscoGB();
      PonerCpu(cpu, m); PonerMemoria(ram, m);
      disco.Poner("Disco", 1 - libre / total, "quedan " + libre.ToString("0.0") + " GB de " + total.ToString("0"));
      estado.Text = "Energía: " + T(Pref.Perfil).ToLowerInvariant() + " · Modo juego " + (Gaming.Activo ? "puesto" : "quitado") + " · IA " + (IA.Ajustes().Activa ? "encendida" : "apagada");
    };
    var inicial = new Muestra();
    Monitor.Memoria(out inicial.RamTotal, out inicial.RamLibre);
    pintar(inicial);
    alMedir = m => {
      pintar(m);
      for (int i = 0; i < calores.Count; i++) if (i < m.Sondas.Count) calores[i].Poner(m.Sondas[i].Corto, m.Sondas[i].Grados / 100, m.Sondas[i].Dice); else calores[i].Poner("", null, "");
      sinCalor.Text = T(m.Sondas.Count == 0 ? "Este equipo no deja leer ninguna temperatura." : "");
      sinCalor.Visibility = m.Sondas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
      medidor.Visibility = Calor.FaltaProcesador(m.Sondas) ? Visibility.Visible : Visibility.Collapsed;
    };

    Titulo("Accesos");
    var f = Fila();
    Boton(f, "Abrir el menú", AbrirLanzador);
    Boton(f, "Juegos", () => Ir(2));
    Boton(f, "Limpieza", () => Ir(3));
    Boton(f, "Seguridad", () => Ir(5));

    Titulo("Controles rápidos");
    Deslizador("Volumen", Audio.Nivel(), v => Audio.Nivel(v));
    Deslizador("Brillo", Controles.Brillo(), Controles.PonerBrillo);
    var radio = Texto("Wi-Fi: " + Controles.Wifi());
    var wifi = radio.Text;
    System.Threading.Tasks.Task.Run(() => {   // Windows tarda en contestar por el Bluetooth
      string b;
      try { b = Controles.Bluetooth(); } catch (Exception ex) { Registro.Anotar(ex.Message); return; }
      Dispatcher.BeginInvoke(new Action(() => radio.Text = wifi + " · Bluetooth: " + b));
    });
    var r = Fila();
    Boton(r, "Wi-Fi", () => Lanzador.Uri("ms-settings:network-wifi"));
    Boton(r, "Bluetooth", () => Lanzador.Uri("ms-settings:bluetooth"));
  }
  // Lo que este equipo no tiene (brillo, sonido) no se enseña.
  void Deslizador(string nombre, int? valor, Action<int> poner) {
    if (valor == null) return;
    var f = Fila();
    var etiqueta = new TextBlock { Width = 190, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 8),
      Text = T(nombre) + ": " + valor + " %" };
    f.Children.Add(etiqueta);
    var s = new Slider { Width = 220, Minimum = 0, Maximum = 100, Value = valor.Value, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) };
    s.ValueChanged += (o, e) => Intentar(() => { poner((int)s.Value); etiqueta.Text = T(nombre) + ": " + (int)s.Value + " %"; });
    System.Windows.Automation.AutomationProperties.SetName(s, T(nombre));
    f.Children.Add(s);
  }

  // ---------- Rendimiento ----------
  void PaginaRendimiento() {
    Tarjeta("Análisis a fondo", "\uE9D9", () => {
      Texto("Busca qué frena el equipo: mide todas las piezas a la vez, lo que gasta en segundo plano y qué merecería la pena cambiar. Solo mira.");
      var fila = Fila();
      var estado = Texto(Profundo.Andando ? "Midiendo de fondo…" : "");
      var sale = new StackPanel();
      Action<Contestacion> contar = r => {
        sale.Children.Clear();
        if (r == null) return;
        sale.Children.Add(new TextBlock { Text = r.Texto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) });
        var t = new Turno(); t.Botones.AddRange(r.Botones);
        sale.Children.Add(Charla.Botones(t, this, o => { }));
      };
      Button uno = null, parar = null;
      uno = Boton(fila, "Analizar ahora (1 minuto)", async () => {
        uno.IsEnabled = false; parar.Visibility = Visibility.Visible;
        try { contar(await System.Threading.Tasks.Task.Run(() => Profundo.Hacer(60, d => Dispatcher.BeginInvoke((Action)(() => estado.Text = d))))); }
        catch (Exception ex) { Registro.Anotar(ex.ToString()); Decir(ex.Message); }
        estado.Text = ""; uno.IsEnabled = true; parar.Visibility = Visibility.Collapsed;
      });
      uno.Style = Estilo.De("Principal");
      Boton(fila, "Medir 5 minutos mientras juego o trabajo", () => Decir(Profundo.Largo(r => { Cerebro.Contestar(r); contar(r); estado.Text = ""; })));
      parar = Boton(fila, "Parar", Profundo.Parar);
      parar.Visibility = Profundo.Andando ? Visibility.Visible : Visibility.Collapsed;
      pagina.Children.Add(sale);
      contar(Profundo.Ultimo);
    });
    Titulo("Ahora mismo");
    Medidor cpu = new Medidor(pagina), ram = new Medidor(pagina), gpu = new Medidor(pagina);
    var cifras = Texto("");
    Titulo("Procesos");
    var espera = Texto("Midiendo…");
    var filas = Enumerable.Range(0, 8).Select(i => new Medidor(pagina)).ToList();
    foreach (var f_ in filas) f_.Poner("", null, "");
    var inicial = new Muestra();
    Monitor.Memoria(out inicial.RamTotal, out inicial.RamLibre);
    Action<Muestra> pintar = m => {
      PonerCpu(cpu, m); PonerMemoria(ram, m);
      gpu.Poner("Gráfica", m.Gpu / 100, Monitor.Pct(m.Gpu));
      cifras.Text = "Disco: " + Monitor.Tasa(m.Disco) + " · Red: " + Monitor.Tasa(m.Red) + " · Horizon PC ocupa " + (m.Propio >> 20) + " MB";
    };
    pintar(inicial);
    alMedir = m => {
      pintar(m);
      espera.Text = "Lo que más memoria ocupa:";
      var l = m.Procesos.OrderByDescending(p => p.Item3).Take(filas.Count).ToList();
      for (int i = 0; i < filas.Count; i++)
        if (i < l.Count && m.RamTotal > 0) filas[i].Poner(Sol.Mayuscula(Diagnostico.Quien(l[i].Item1)), (double)l[i].Item3 / m.RamTotal, Espacio.Tam(l[i].Item3) + " · procesador " + l[i].Item2.ToString("0") + " %");
        else filas[i].Poner("", null, "");
    };

    Titulo("Perfil de rendimiento");
    var perfiles = new[] { "Equilibrado", "Rendimiento máximo", "Ahorro", "Personalizado" };
    var propio = new StackPanel { Visibility = Pref.Perfil == "Personalizado" ? Visibility.Visible : Visibility.Collapsed };
    Elegir("perfil", perfiles, Array.IndexOf(perfiles, Pref.Perfil), n => { Perfil(n); propio.Visibility = n == 3 ? Visibility.Visible : Visibility.Collapsed; });
    pagina.Children.Add(propio);
    var fuera = pagina;
    pagina = propio;
    Texto("Elige el plan de Windows y cada cuántos segundos mide el monitor.");
    Elegir("plan", Energia.Nombres, Pref.PlanPersonalizado, n => { Pref.PlanPersonalizado = n; Pref.Guardar(); if (Pref.Perfil == "Personalizado") Perfil(3); });
    var segundos = new[] { 1, 2, 5, 10 };
    Elegir("intervalo", segundos.Select(s => s + " s").ToArray(), Array.IndexOf(segundos, Pref.Intervalo), n => {
      Pref.Intervalo = segundos[n]; Pref.Guardar(); reloj.Interval = TimeSpan.FromSeconds(segundos[n]);
    });
    pagina = fuera;

    Titulo("Medición antes y después");
    var informe = Texto(Medicion.Leer());
    var f = Fila();
    Boton(f, "Medir ahora", () => {
      Medicion.Guardar(Pref.Perfil, Programa.ArranqueMs);
      informe.Text = Medicion.Leer();
    });
  }
  public void Perfil(int n) {
    int plan = n == 3 ? Pref.PlanPersonalizado : n;
    Nucleo.Aplicar("perfil", "Perfil de rendimiento", new[] { Energia.Plan(plan) });
    Pref.Perfil = new[] { "Equilibrado", "Rendimiento máximo", "Ahorro", "Personalizado" }[n];
    Pref.Guardar();
    Decir("Perfil " + T(Pref.Perfil) + " aplicado.");
  }

  // ---------- Gaming ----------
  void PaginaGaming() {
    Texto(Gaming.Activo ? "El modo juego está puesto" : "El modo juego está quitado");
    var f = Fila();
    if (Gaming.Activo) Boton(f, "Quitar el modo juego", () => { Gaming.Desactivar(); Ir(2); });
    else Boton(f, "Activar el modo juego", () => { var s = Gaming.Activar(null); Ir(2); Decir(s); }).Style = Estilo.De("Principal");
    Marca(f, T("Detectar juegos automáticamente"), Pref.GamingAutomatico, v => { Pref.GamingAutomatico = v; Pref.Guardar(); });
    if (Gaming.Activo) Ui.Estorbo(pagina);

    Titulo("Ajustado a tu PC");
    var plan = AjusteJuego.Para(Diagnostico.Leer());
    Texto(String.Join("\n", plan.Porque.Select(x => "• " + x)));
    var ajuste = Boton(Fila(), OpcionesJuego.Leer().Ajustado ? "Volver a ajustarlo" : "Ajustarlo a mi PC", () => { var c = AjusteJuego.Configurar(); Ir(2); Decir(c.Texto.Split('\n')[0].TrimEnd(':') + "."); });
    if (!OpcionesJuego.Leer().Ajustado) ajuste.Style = Estilo.De("Principal");

    Titulo("Al jugar");
    var o = OpcionesJuego.Leer();
    Action<string, bool, Action<bool>> casilla = (texto, valor, poner) => Marca(pagina, texto, valor, v => { poner(v); o.Guardar(); });
    casilla("Dar menos preferencia a todo lo que no sea el juego (no cierra nada)", o.Frenar, v => o.Frenar = v);
    casilla("Sin avisos que interrumpan", o.SinAvisos, v => o.SinAvisos = v);
    casilla("Jugar en silencio: menos ruido y calor, algo menos de potencia", o.Silencioso, v => o.Silencioso = v);
    casilla("Pantalla a su máxima velocidad mientras juegas", o.MaxHz, v => o.MaxHz = v);
    casilla("Sin transparencias de Windows", o.SinEfectos, v => o.SinEfectos = v);
    casilla("Ratón sin aceleración (apunta igual de preciso a cualquier velocidad)", o.SinAceleracion, v => o.SinAceleracion = v);
    casilla("Procesador, memoria y gráfica en una esquina (juegos en ventana o sin bordes)", o.DatosEnPantalla, v => o.DatosEnPantalla = v);
    Marca(pagina, "Guardar los últimos 30 segundos", Grabacion.Lista, si => Grabacion.Preparar(si));
    Texto("La grabadora de Windows va guardando lo último que pasa; con " + (Atajos.De(Pref, "grabar").Length > 0 ? Atajos.De(Pref, "grabar") : "su atajo") + " se queda en Vídeos. Gasta algo de gráfica.");
    Texto("Además: energía al máximo, grabación en segundo plano apagada y la IA en pausa. Todo vuelve a como estaba al terminar, aunque Horizon PC se cierre de golpe.");

    Titulo("Cerrar al empezar a jugar");
    var abiertos = Freno.ConVentana().Union(o.Cerrar).ToList();
    if (abiertos.Count == 0) Texto("Abre los programas que quieras cerrar al jugar y vuelve aquí.");
    var caja = new WrapPanel();
    pagina.Children.Add(caja);
    foreach (var n in abiertos) {
      var nombre = n;
      Marca(caja, nombre, o.Cerrar.Contains(nombre), v => { o.Cerrar.Remove(nombre); if (v) o.Cerrar.Add(nombre); o.Guardar(); }).Width = 200;
    }
    Texto("Se cierran como con la X: si hay algo sin guardar, el programa pregunta.");

    Titulo("Mis juegos");
    var juegos = Gaming.Juegos();
    var l = Lista(130);
    foreach (var j in juegos) Poner(l, (j.Excluido ? "[Excluido] " : "") + Path.GetFileName(j.Ruta) + " — " + j.Ruta, j.Ruta);
    var b = Fila();
    Lento(b, "Buscar mis juegos de Steam y Epic", () => {
      var n = Bibliotecas_.Anadir();
      return n == 0 ? "No he encontrado juegos nuevos." : "Añadidos " + n + " juegos.";
    }, () => Ir(2));
    Boton(b, "Añadir juego…", () => {
      var d = new Win32.OpenFileDialog { Filter = "Juego (*.exe)|*.exe" };
      if (d.ShowDialog(this) == true) { Gaming.Anadir(d.FileName); Ir(2); }
    });
    Action<Action<List<Juego>, Juego>> cambiar = a => {
      var ruta = Elegido(l);
      var todos = Gaming.Juegos();
      a(todos, todos.First(j => j.Ruta == ruta));
      Gaming.Guardar(todos);
      Ir(2);
    };
    Boton(b, "Excluir / incluir", () => cambiar((t, j) => j.Excluido = !j.Excluido));
    Boton(b, "Quitar", () => cambiar((t, j) => { j.GraficaPotente = false; Gaming.Grafica(j); t.Remove(j); }));

    var opciones = new StackPanel();
    pagina.Children.Add(opciones);
    l.SelectionChanged += (s, e) => Intentar(() => {
      opciones.Children.Clear();
      var item = l.SelectedItem as ListBoxItem;
      var juego = item == null ? null : Gaming.Juegos().FirstOrDefault(j => j.Ruta == (string)item.Tag);
      if (juego != null) OpcionesDe(opciones, juego);
    });
    if (juegos.Count > 0) Texto("Pulsa un juego para ajustar lo suyo.");

    Titulo("Programas para jugar mejor");
    if (Herramientas.Faltan().Count > 0)
      Boton(Fila(), "Instalar los que faltan", () => { Herramientas.InstalarFaltan(); Decir("Cuando termine la ventana que se ha abierto, vuelve aquí."); });
    foreach (var h in Herramientas.Todas) {
      var exe = h.Encontrada();
      Texto(h.Nombre + (exe == null ? " · no instalado" : " · instalado") + "\n" + h.Para);
      if (exe != null && h.Id != "presentmon") Boton(Fila(), "Abrir " + h.Nombre, () => Lanzador.Uri(exe));
    }
    if (Rtss.Perfil != null) {
      var limites = Rtss.Opciones();
      Texto("Límite de fotogramas (menos calor y ruido, imagen más regular):");
      Elegir("limite", limites.Select(n => n == 0 ? "Sin límite" : n.ToString()).ToArray(), Array.IndexOf(limites, Rtss.Limite()),
        n => Rtss.Limite(limites[n]));
      Marca(pagina, "Contador de fotogramas dentro del juego", Rtss.Contador(), Rtss.Contador);
    }
    if (Herramientas.De("rtss").Encontrada() != null) Marca(pagina, "Abrir RivaTuner al jugar", o.Rtss, v => { o.Rtss = v; o.Guardar(); });
    if (Herramientas.De("afterburner").Encontrada() != null) {
      Texto("Perfil de MSI Afterburner al jugar (salvo los juegos que tengan el suyo):");
      Elegir("jugar", new[] { "No tocar", "1", "2", "3", "4", "5" }, o.PerfilAlJugar, n => { o.PerfilAlJugar = n; o.Guardar(); });
      Texto("Perfil de MSI Afterburner al terminar de jugar (para volver a lo normal):");
      Elegir("salir", new[] { "No tocar", "1", "2", "3", "4", "5" }, o.PerfilAlSalir, n => { o.PerfilAlSalir = n; o.Guardar(); });
      Texto("Los perfiles se crean dentro de Afterburner. Como necesita permiso de administrador, Windows puede pedir que lo aceptes al cambiar de perfil.");
    }

    Titulo("Gráfica");
    Texto(Gaming.Gpu());
    Boton(Fila(), "Opciones oficiales de la GPU", () => Lanzador.Uri(Gaming.EnlaceGpu()));
  }

  void OpcionesDe(Panel en, Juego juego) {
    Action<Action<Juego>> guardar = a => {
      var todos = Gaming.Juegos();
      var j = todos.First(x => x.Ruta == juego.Ruta);
      a(j);
      Gaming.Guardar(todos);
    };
    Texto("Ajustes de " + Path.GetFileName(juego.Ruta), en);
    Lento(en, "Medir fotogramas", () => Fotogramas.Medir(juego.Ruta));
    Texto("Abre el juego, pulsa el botón, acepta el permiso y vuelve al juego: a los " + Fotogramas.Espera + " segundos mide durante " + Fotogramas.Segundos + ".", en);
    Marca(en, "Energía al máximo", juego.AltoRendimiento, v => guardar(j => j.AltoRendimiento = v));
    Marca(en, "Prioridad alta para el juego", juego.Prioridad, v => guardar(j => j.Prioridad = v));
    Marca(en, "Usar la gráfica potente (portátiles con dos gráficas)", juego.GraficaPotente, v => guardar(j => { j.GraficaPotente = v; Gaming.Grafica(j); }));
    Marca(en, "Apagar la grabación en segundo plano", juego.SinGrabacion, v => guardar(j => j.SinGrabacion = v));
    var vigila = Tramposos.De(juego.Ruta);
    if (vigila != null) Texto("Este juego usa " + vigila + ". Con él no se abre RivaTuner, para que no te expulse.", en);
    else if (Rtss.Perfil != null) {
      Texto("Límite de fotogramas solo para este juego:", en);
      var fps = new ComboBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
      var topes = Rtss.Opciones().Union(new[] { Rtss.LimiteDe(juego.Ruta) }).OrderBy(x => x).ToList();
      foreach (var n in topes) fps.Items.Add(n == 0 ? "El de todos" : n + " fotogramas");
      fps.SelectedIndex = topes.IndexOf(Rtss.LimiteDe(juego.Ruta));
      fps.SelectionChanged += (s, e) => Intentar(() => Rtss.LimiteDe(juego.Ruta, topes[fps.SelectedIndex]));
      en.Children.Add(fps);
    }
    if (Herramientas.De("afterburner").Encontrada() == null) return;
    Texto("Perfil de MSI Afterburner para este juego:", en);
    var perfiles = new ComboBox { Width = 160, HorizontalAlignment = HorizontalAlignment.Left };
    foreach (var n in new[] { "No tocar", "Perfil 1", "Perfil 2", "Perfil 3", "Perfil 4", "Perfil 5" }) perfiles.Items.Add(n);
    perfiles.SelectedIndex = juego.Perfil;
    perfiles.SelectionChanged += (s, e) => Intentar(() => guardar(j => j.Perfil = perfiles.SelectedIndex));
    en.Children.Add(perfiles);
  }

  // ---------- Limpieza ----------
  void PaginaLimpieza() {
    Titulo("Niveles de limpieza");
    Texto("Quita anuncios, sugerencias y seguimiento de Windows. Cada nivel incluye el anterior, y todo se puede deshacer.");
    var detalle = new StackPanel { Margin = new Thickness(0, 6, 0, 6) };
    int nivel = 1;
    Action mostrar = () => {
      detalle.Children.Clear();
      foreach (var a in Catalogo.Nivel(nivel)) {
        bool puesto = a.Cambios.All(Nucleo_Verifica);
        Linea(detalle, puesto ? "\uE73E" : "\uE738", a.Titulo + (puesto ? "" : " · sin aplicar"), puesto, a.Detalle);
      }
    };
    Elegir("nivel", Catalogo.Niveles, 0, n => { nivel = n + 1; mostrar(); });
    pagina.Children.Add(detalle);
    mostrar();
    var f = Fila();
    Boton(f, "Aplicar nivel", () => {
      if (!Confirmar("Se aplicarán los " + Catalogo.Nivel(nivel).Count() + " ajustes de la lista. Podrás deshacerlos.")) return;
      bool admin = Catalogo.Nivel(nivel).Any(a => a.Cambios.Any(c => c.Admin));
      int antes = Nucleo.Historial().Count(x => !x.Revertido);
      if (admin && !Entorno.EsAdmin()) Nucleo.Elevar("--elevado nivel " + nivel);
      Catalogo.AplicarNivel(nivel, Entorno.EsAdmin() || !admin);
      var faltan = Catalogo.Nivel(nivel).Where(x => !x.Cambios.All(Nucleo_Verifica)).Select(x => x.Titulo).ToList();
      Decir((Nucleo.Historial().Count(x => !x.Revertido) - antes) + " cambios aplicados." + (faltan.Count > 0 ? " Sin aplicar: " + String.Join(", ", faltan) : ""));
      mostrar();
    });
    Boton(f, "Deshacer limpieza", () => { Programa.Revertir(e => e.Grupo == "limpieza"); mostrar(); Decir(T("Listo.")); });

    Titulo("Archivos temporales");
    var cuanto = Texto("Carpeta: " + Temporales.Carpeta + " (solo archivos de más de un día; nunca documentos ni descargas).");
    var t = Fila();
    long bytes = 0;
    Button borrar = null;
    Lento(t, "Calcular espacio", () => {
      var l = Temporales.Buscar(Temporales.Carpeta);
      bytes = l.Sum(x => x.Length);
      return l.Count + " archivos, " + (bytes / 1048576.0).ToString("0.0") + " MB por liberar.";
    }, () => borrar.IsEnabled = true);
    borrar = Boton(t, "Borrar temporales", () => {
      if (!Confirmar("Se liberarán unos " + (bytes / 1048576.0).ToString("0.0") + " MB. No se puede deshacer.")) return;
      Decir(Temporales.Borrar(Temporales.Carpeta));
      borrar.IsEnabled = false;
    });
    borrar.IsEnabled = false;

    Titulo("Programas de inicio");
    var inicio = Arranque.Listar();
    if (inicio.Count == 0) Texto("No hay programas de inicio.");
    else Texto("Los que se abren solos al encender. Quitar los que no uses es lo que más aligera el equipo, y se puede volver a marcar cuando quieras.");
    foreach (var prog in inicio) {
      var p = prog;
      var ocupa = p.Memoria();
      Marca(pagina, p.Visible + (ocupa == 0 ? "" : " · ahora ocupa " + (ocupa >> 20) + " MB"), p.Activo, v => Arranque.Poner(p, v));
    }

    Titulo("Aplicaciones preinstaladas");
    var zona = new StackPanel();
    var casillas = new List<Tuple<CheckBox, AppPrevia>>();
    var botones = Fila();
    Button quitar = null;
    var buscar = Boton(botones, "Buscar aplicaciones", () => { });
    buscar.Click += async (s, e) => {
      buscar.IsEnabled = false;
      try {
        var apps = await System.Threading.Tasks.Task.Run(() => Aplicaciones.Instaladas());
        zona.Children.Clear();
        casillas.Clear();
        foreach (var a in apps)
          casillas.Add(Tuple.Create(Marca(zona, a.Nombre + " — " + a.Detalle + " Riesgo: " + a.Riesgo, false, v => { }), a));
        if (apps.Count == 0) Texto("No queda ninguna de la lista.", zona);
        quitar.IsEnabled = apps.Count > 0;
      } catch (Exception ex) { Decir(ex.Message); }
      buscar.IsEnabled = true;
    };
    quitar = Lento(botones, "Quitar seleccionadas", () => {
      List<AppPrevia> sel = null;
      Dispatcher.Invoke((Action)(() => {
        sel = casillas.Where(c => c.Item1.IsChecked == true).Select(c => c.Item2).ToList();
        if (sel.Count > 0 && !Confirmar("Se quitarán para tu usuario:\n" + String.Join(", ", sel.Select(a => a.Nombre)) +
          "\n\nPara reinstalarlas: Recuperación, o Microsoft Store.")) sel.Clear();
      }));
      foreach (var a in sel) Aplicaciones.Quitar(a);
      return sel.Count + " aplicaciones quitadas.";
    });
    quitar.IsEnabled = false;
    Boton(botones, "Microsoft Store", () => Lanzador.Uri("ms-windows-store://home"));
    pagina.Children.Add(zona);
  }
  static bool Nucleo_Verifica(Cambio c) {
    try { return Nucleo.Verificar(c); }
    catch (InvalidOperationException) { return false; }
  }

  // ---------- Personalización ----------
  // Color, claro u oscuro y mascota a juego. Son los mismos ajustes de abajo: se deshacen igual.
  public static readonly string[][] Conjuntos = { new[] { "Amanecer", "Claro", "3", "Miel", "Sol" }, new[] { "Mar", "Claro", "0", "Cielo", "Nube" }, new[] { "Bosque", "Oscuro", "2", "Bosque", "Sol" }, new[] { "Noche", "Oscuro", "4", "Lavanda", "Luna" } };
  void PaginaPersonalizacion() {
    Titulo("Temas completos");
    Texto("Color, claro u oscuro y mascota a juego, de una vez. Para llevarte los tuyos: Automático → «Guardar mis ajustes».");
    var temas = Fila();
    foreach (var c in Conjuntos) {
      var t = c;
      Boton(temas, t[0], () => {
        var modo = Personalizacion.Opciones.First(o => o.Id == "modo"); var acento = Personalizacion.Opciones.First(o => o.Id == "acento");
        Personalizacion.Elegir(modo, Array.IndexOf(modo.Valores, t[1]));
        Personalizacion.Elegir(acento, int.Parse(t[2]));
        Sol.Cambiar(a => { a.Color = t[3]; a.Forma = t[4]; });
        Pref.Tema = "Sistema"; Pref.Acento = "Sistema"; Pref.Guardar(); Estilo.Aplicar(Pref);
        Ir(4); Decir("Tema «" + t[0] + "» puesto.");
      });
    }
    foreach (var opcion in Personalizacion.Opciones) {
      var o = opcion;
      Titulo(o.Titulo);
      if (o.Nota.Length > 0) Texto(o.Nota);
      Elegir(o.Id, o.Valores, o.Actual(), i => { Personalizacion.Elegir(o, i); Decir(T("Listo.")); });
    }
    Titulo("Fondo de pantalla");
    FondoDePantalla();
    Titulo("Perfiles");
    var p = Fila();
    Boton(p, "Exportar perfil…", () => {
      var d = new Win32.SaveFileDialog { Filter = "Perfil Horizon PC|*.json", FileName = "mi-perfil.json" };
      if (d.ShowDialog(this) == true) { Personalizacion.Exportar(d.FileName); Decir("Perfil guardado."); }
    });
    Boton(p, "Importar perfil…", () => {
      var d = new Win32.OpenFileDialog { Filter = "Perfil Horizon PC|*.json" };
      if (d.ShowDialog(this) == true) { int n = Personalizacion.Importar(d.FileName); Ir(4); Decir(n + " opciones aplicadas."); }
    });
    Boton(p, "Deshacer todo", () => { Programa.Revertir(e => e.Grupo == "personalizacion"); Ir(4); });
  }

  // ---------- Seguridad ----------
  void PaginaSeguridad() {
    Titulo("Protección");
    var estado = Texto("Consultando…");
    var lineas = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
    pagina.Children.Add(lineas);
    var historial = new TextBlock { TextWrapping = TextWrapping.Wrap };
    Action cargar = async () => {
      try {
        var d = await System.Threading.Tasks.Task.Run(() => Tuple.Create(Seguridad.Estado(), Seguridad.Historial()));
        bool mal = d.Item1.Contains("INACTIV");
        estado.Text = mal ? "Hay algo apagado. Ábrelo en Seguridad de Windows y enciéndelo." : "Todo está en orden.";
        lineas.Children.Clear();
        foreach (var x in Seguridad.Resumir(d.Item1)) {
          var bien = !x.Contains("INACTIV");
          Linea(lineas, !bien ? "\uE7BA" : x.Contains(": Activ") ? "\uE73E" : "\uE81C", x, bien);
        }
        // Cada análisis deja dos apuntes; con el de «terminado» basta.
        historial.Text = String.Join("\n", d.Item2.Split('\n').Select(x => x.TrimEnd('\r')).Where(x => !x.EndsWith("Análisis iniciado", StringComparison.Ordinal)).Distinct().Take(12));
      } catch (Exception ex) { Registro.Anotar(ex.ToString()); estado.Text = "Ahora no se puede consultar: " + ex.Message; }
    };
    var f = Fila();
    Lento(f, "Análisis rápido", () => Seguridad.Analizar(1, null), cargar);
    Lento(f, "Análisis completo", () => Seguridad.Analizar(2, null), cargar);
    Button carpeta = null;
    string elegida = null;
    carpeta = Boton(f, "Analizar carpeta…", () => {
      using (var d = new System.Windows.Forms.FolderBrowserDialog()) {
        if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        elegida = d.SelectedPath;
      }
      carpeta.IsEnabled = false;
      Decir(T("Trabajando…"));
      System.Threading.Tasks.Task.Run(() => Seguridad.Analizar(3, elegida)).ContinueWith(t => Dispatcher.Invoke((Action)(() => {
        Decir(t.IsFaulted ? t.Exception.InnerException.Message : t.Result);
        carpeta.IsEnabled = true;
        cargar();
      })));
    });
    Boton(f, "Volver a mirar", cargar);
    Boton(f, "Abrir Seguridad de Windows", () => Lanzador.Uri("windowsdefender:"));
    Titulo("Historial de amenazas");
    pagina.Children.Add(historial);
    cargar();
  }

  // ---------- IA ----------
  void PaginaIA() {
    var a = IA.Ajustes();
    Titulo("Asistente");
    Texto(a.Activa ? "La IA está encendida. Ocupa memoria mientras habláis y la suelta sola a los pocos minutos." : "La IA está apagada y no ocupa memoria.");
    Texto("Se le pregunta en el asistente. Piensa en tu equipo, y debajo de cada respuesta se puede ver qué datos ha usado.");
    Marca(pagina, "Buscar en internet lo que no sepa", a.Internet, si => { a.Internet = si; IA.Guardar(a); });
    Texto("Solo sale tu pregunta, sin nombre ni datos del equipo: va al buscador DuckDuckGo (o a Wikipedia y Bing si no contesta). El tiempo lo mira en Open-Meteo y los sitios que no conoce, en Photon (OpenStreetMap).");
    var p = Fila();
    Boton(p, "Preguntar al asistente", () => AbrirAsistente()).Style = Estilo.De("Principal");
    Boton(p, "Personalizar el asistente", () => Ir(PaginaDeSol));
    var f = Fila();
    if (a.Activa) Boton(f, "Apagar IA", () => { a.Activa = false; IA.Guardar(a); Motor.Soltar(); Ir(6); });
    else Boton(f, "Activar IA", () => {
      if (IA.Instalados().Count == 0) throw new InvalidOperationException("Falta el motor o un modelo.");
      a.Activa = true; IA.Guardar(a); Ir(6);
    });
    Boton(f, "Pausar respuesta", () => IA.Cancelar());
    Boton(f, "Desinstalar IA", () => {
      if (!Confirmar("Se borrará la carpeta " + IA.Carpeta + " (motor y modelos descargados).")) return;
      Motor.Soltar();
      a.Activa = false; IA.Guardar(a);
      if (Directory.Exists(IA.Carpeta)) Directory.Delete(IA.Carpeta, true);
      Ir(6);
    });

    Titulo("Modelo");
    Texto(IA.Equipo());
    if (IA.Ritmo != null) Texto(IA.Ritmo);
    if (IA.VramGB() >= Motor.VramMinima) Marca(pagina, "Usar la gráfica", !a.SinGrafica, si => { a.SinGrafica = !si; IA.Guardar(a); Motor.Soltar(); });
    var instalados = IA.Instalados();
    if (instalados.Count > 0) Texto("El que usa ahora:");
    Elegir("instalado", instalados.Select(IA.Nombre).ToArray(), Math.Max(0, instalados.IndexOf(a.Modelo)), n => { a.Modelo = instalados[n]; IA.Guardar(a); Dispatcher.BeginInvoke(new Action(() => Ir(6))); });
    var sobran = IA.Sobrantes();
    if (sobran.Count > 0) {
      Texto("Los que no usas, por si quieres recuperar espacio:");
      var quitar = Fila();
      foreach (var x in sobran) {
        var cual = x;
        var pesa = " (" + (new FileInfo(x).Length / 1e9).ToString("0.0") + " GB)";
        Boton(quitar, "Borrar " + IA.Nombre(x) + pesa, () => {
          if (!Confirmar("Se borrará " + IA.Nombre(cual) + pesa + ". Si lo quieres otra vez, habrá que descargarlo de nuevo.")) return;
          IA.Borrar(cual);
          Ir(6);
        });
      }
    }
    Texto("Descargar otro:");
    var ofrecidos = IA.Ofrecidos;
    var catalogo = new ComboBox { Width = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
    foreach (var m in ofrecidos) catalogo.Items.Add(m.Nombre + " (" + m.GB + " GB): " + m.Para);
    catalogo.SelectedIndex = Array.IndexOf(ofrecidos, IA.Recomendado(IA.RamGB(), IA.DiscoGB(), a.SinGrafica ? 0 : IA.VramGB() ?? 0));
    pagina.Children.Add(catalogo);
    var c = Fila();
    int elegido = 0;
    catalogo.SelectionChanged += (s, e) => elegido = catalogo.SelectedIndex;
    elegido = catalogo.SelectedIndex;
    Lento(c, "Comprobar disponibilidad y licencia", () => ofrecidos[elegido].Nombre + ": " + IA.Disponibilidad(ofrecidos[elegido]));
    Lento(c, "Descargar modelo", () => {
      var m = ofrecidos[elegido];
      bool si = false;
      Dispatcher.Invoke((Action)(() => si = Confirmar("Se descargarán " + m.GB + " GB desde\n" + m.Url)));
      if (!si) return "Descarga cancelada.";
      Instalador.Descargar(m, n => Dispatcher.BeginInvoke(new Action(() => Decir("Descargando " + m.Nombre + ": " + n + " %"))));
      return "Modelo descargado.";
    }, () => Ir(6));
  }

  // ---------- Ajustes ----------
  void PaginaAjustes() {
    Titulo("Versión");
    Elegir("version", new[] { "Versión básica", "Versión normal" }, Pref.Basica ? 0 : 1, n => PonerVersion(n == 0));
    Texto("La básica deja a la vista solo lo imprescindible. La normal lo enseña todo. Se cambia al momento y no se pierde nada.");
    Titulo("Actualizaciones");
    Marca(pagina, "Avisar si hay una versión nueva", Pref.AvisarVersion, si => { Pref.AvisarVersion = si; Pref.Guardar(); });
    Marca(pagina, "Actualizar sola", Pref.ActualizarSola, si => { Pref.ActualizarSola = si; Pref.Guardar(); });
    Texto("Tienes la " + Entorno.Version + ". Una vez al día mira en GitHub si hay otra; no envía nada tuyo. Si se actualiza sola, lo hace cuando llevas cinco minutos sin tocar el equipo. Tus ajustes y la IA se quedan como están.");
    Lento(Fila(), "Buscar y actualizar ahora", Version_.Poner);
    Titulo("Tema");
    var temas = new[] { "Sistema", "Blanco", "Negro" };
    Elegir("tema", new[] { "Como Windows", "Blanco", "Negro" }, Array.IndexOf(temas, Pref.Tema), n => { Pref.Tema = temas[n]; Pref.Guardar(); Estilo.Aplicar(Pref); });
    Marca(pagina, T("Animaciones"), Pref.Animaciones, v => { Pref.Animaciones = v; Pref.Guardar(); Estilo.Aplicar(Pref); });
    Titulo("Idioma");
    var idiomas = new[] { "es", "en" };
    Elegir("idioma", new[] { "Español", "English" }, Array.IndexOf(idiomas, Pref.Idioma), n => {
      Pref.Idioma = idiomas[n]; Pref.Guardar(); Programa.Reiniciar();
    });
    Titulo("Instalación");
    var f = Fila();
    Boton(f, "Asistente de instalación", () => new Asistente(Pref).ShowDialog());
    Boton(f, "Desinstalar Horizon PC", Quitar);
    if (!Pref.Instalado) Texto("Al instalar, Horizon PC arranca con Windows y la tecla Windows abre su menú.");
    else Marca(pagina, "La tecla Windows abre Horizon PC", Pref.TeclaWindows, v => { Pref.TeclaWindows = TeclaWindows.Activa = v; Pref.Guardar(); });
    if (Pref.Instalado) {
      Boton(Fila(), "Barra e islitas", () => Ir(PaginaDeIslas));
    }
  }

  void Quitar() {
    if (!Confirmar("Se restaurarán los valores originales y se quitará Horizon PC.")) return;
    if (lado != null) lado.Close();   // suelta el visor web para poder borrar sus archivos
    FondoDoble.Quieto = true;
    Instalador.Desinstalar();
    var notas = new[] { "nota.txt", "notas.json", "tareas.json" }.Any(f => File.Exists(Entorno.Ruta(f)));
    MessageBox.Show("Horizon PC se ha quitado. Windows queda como estaba antes." + (notas ? "\n\nTus notas y tareas siguen en " + Entorno.Datos + ", por si vuelves." : ""), "Horizon PC");
    Application.Current.Shutdown();   // cerrar la ventana no basta: seguiría en segundo plano
  }

  // ---------- Recuperación ----------
  void PaginaRecuperacion() {
    Titulo("Historial de cambios");
    var vivas = Nucleo.Historial().Where(e => !e.Revertido).Reverse().ToList();
    if (vivas.Count == 0) Texto("No hay cambios pendientes de deshacer.");
    var l = Lista(280);
    foreach (var e in vivas) Poner(l, e.Fecha + "  " + e.Grupo + " · " + e.Texto + "  (" + e.Nuevo.Nombre + e.Nuevo.Tipo.Replace("reg", "") + ")", e.Id);
    var f = Fila();
    Boton(f, "Deshacer seleccionado", () => { var id = Elegido(l); Programa.Revertir(e => e.Id == id); Ir(8); }).IsEnabled = vivas.Count > 0;
    var todo = Boton(f, "Deshacer todo", () => {
      if (!Confirmar("Se restaurarán todos los valores originales.")) return;
      if (Gaming.Activo) Gaming.Desactivar();
      Programa.Revertir(e => true); Ir(8);
    });
    todo.IsEnabled = vivas.Count > 0;
    Boton(f, "Abrir carpeta de registros", () => {
      Directory.CreateDirectory(Path.Combine(Entorno.Datos, "logs"));
      Lanzador.Uri(Path.Combine(Entorno.Datos, "logs"));
    });
    Boton(f, "Restauración de Windows", () => Lanzador.Uri(Entorno.Sistema("rstrui.exe")));
  }
}
