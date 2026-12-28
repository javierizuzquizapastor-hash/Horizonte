// La configuración corta: lo que se usa a diario, sin palabras técnicas. Lo demás está en «Avanzado».
using System;
using System.Linq;
using System.Net.NetworkInformation;
using System.Windows;
using System.Windows.Controls;
using Win32 = Microsoft.Win32;

static class Acelerar {
  // Un solo botón: lo recomendado, todo de tu usuario y reversible (salvo los temporales antiguos).
  public static string Ahora() {
    var r = Catalogo.AplicarNivel(2, false);
    return r + " " + Arranque.Aligerar() + " " + Temporales.Borrar(Temporales.Carpeta);
  }
}

partial class Ventana {
  // Agrupa lo que añada «contenido» dentro de una tarjeta.
  void Tarjeta(string titulo, string glifo, Action contenido) {
    var dentro = Recuadro();
    var cabeza = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
    var icono = Estilo.Glifo(glifo, 18);
    icono.Margin = new Thickness(0, 0, 10, 0);
    cabeza.Children.Add(icono);
    cabeza.Children.Add(new TextBlock { Text = titulo, FontSize = 15, FontWeight = FontWeights.SemiBold });
    dentro.Children.Add(cabeza);
    var fuera = pagina;
    pagina = dentro;
    try { contenido(); }
    catch (Exception ex) { Registro.Anotar(ex.ToString()); Texto("No disponible en este equipo."); }
    finally { pagina = fuera; }
  }

  void PaginaConfiguracion() {
    pagina.MaxWidth = 680;
    pagina.HorizontalAlignment = HorizontalAlignment.Stretch;

    var ayuda = Fila();
    Boton(ayuda, "Revisar mi equipo", () => { AbrirAsistente(); Cerebro.Cumplir("hacer:revisar", this); }).Style = Estilo.De("Principal");
    Boton(ayuda, "¿Necesitas ayuda? Pregunta aquí", () => AbrirAsistente());
    Boton(ayuda, "Configuración de Windows", () => Lanzador.Uri("ms-settings:"));

    Tarjeta("Pantalla y sonido", "\uE7F4", () => {
      var volumen = Audio.Nivel();
      var brillo = Controles.Brillo();
      if (volumen != null) Deslizador("Volumen", volumen, v => Audio.Nivel(v));
      if (brillo != null) Deslizador("Brillo", brillo, Controles.PonerBrillo);
      Texto("Tamaño de la pantalla");
      var resoluciones = Pantalla.Disponibles();
      var lista = new ComboBox { Width = 220, HorizontalAlignment = HorizontalAlignment.Left };
      foreach (var r in resoluciones) lista.Items.Add(r);
      lista.SelectedIndex = resoluciones.IndexOf(Pantalla.Actual());
      lista.SelectionChanged += (s, e) => Intentar(() => CambiarResolucion((string)lista.SelectedItem));
      pagina.Children.Add(lista);
      Minutos("Apagar la pantalla si no se usa", Espera.Pantalla);
    });

    Tarjeta("Aspecto", "\uE790", () => {
      Texto("Claro u oscuro");
      Elegir("modo", new[] { "Claro", "Oscuro" }, Estilo.Claro(Pref) ? 0 : 1, n => {
        Personalizacion.Elegir(Personalizacion.Opciones[0], n);
        Pref.Tema = "Sistema"; Pref.Guardar(); Estilo.Aplicar(Pref);
        Ir(Actual);
      });
      Texto("Color");
      var colores = new[] { "Sistema" }.Concat(Estilo.NombresAcento).ToArray();
      Elegir("color", new[] { "El de Windows" }.Concat(Estilo.NombresAcento).ToArray(), Array.IndexOf(colores, Pref.Acento),
        n => { Pref.Acento = colores[n]; Pref.Guardar(); Estilo.Aplicar(Pref); Ir(Actual); });
      var otro = Boton(Fila(), "Otro color…", () => {
        using (var d = new System.Windows.Forms.ColorDialog { FullOpen = true })
          if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { Pref.Acento = System.Drawing.ColorTranslator.ToHtml(System.Drawing.Color.FromArgb(d.Color.ToArgb())); Pref.Guardar(); Estilo.Aplicar(Pref); Ir(Actual); }
      });
      if (Pref.Acento.StartsWith("#", StringComparison.Ordinal)) otro.Style = Estilo.De("Principal");
      Texto("Fondo de pantalla");
      FondoDePantalla();
    });

    Tarjeta("Energía", "\uE945", () => {
      Texto("Cómo quieres que trabaje el equipo");
      var planes = new[] { 2, 0, 1 };
      var actual = Array.IndexOf(new[] { "Ahorro", "Equilibrado", "Rendimiento máximo" }, Pref.Perfil);
      Elegir("energia", new[] { "Ahorrar", "Normal", "Máxima potencia" }, actual, n => Perfil(planes[n]));
      Minutos("Suspender el equipo si no se usa", Espera.Suspension);
    });

    Tarjeta("Ratón", "\uE962", () => Opcion("Velocidad del puntero", AlMomento.Raton, "MouseSensitivity", "10",
      new[] { "Lenta", "Normal", "Rápida", "Muy rápida" }, new[] { "6", "10", "14", "18" }));

    Tarjeta("Internet", "\uE774", () => {
      Texto(NetworkInterface.GetIsNetworkAvailable() ? "Conectado." : "Sin conexión.");
      var f = Fila();
      Boton(f, "Elegir red Wi-Fi", () => VentanaPanel.Alternar(this, "red"));
      Boton(f, "Bluetooth", () => Lanzador.Uri("ms-settings:bluetooth"));
    });

    Tarjeta("Hacer mi PC más rápido", "\uE9F5", () => {
      Texto("Quita anuncios y sugerencias de Windows, borra archivos temporales antiguos y aligera el encendido: las tiendas de juegos, los navegadores y los actualizadores dejan de abrirse solos.");
      var f = Fila();
      Lento(f, "Acelerar ahora", Acelerar.Ahora).Style = Estilo.De("Principal");
      Boton(f, "Deshacer", () => { Programa.Revertir(e => e.Grupo == "limpieza"); Decir(T("Listo.")); });
    });

    Tarjeta("Aplicaciones y protección", "\uE71D", () => {
      var f = Fila();
      Boton(f, "Desinstalar programas", () => Ir(PaginaDeSistema));
      Boton(f, "Qué arranca con el equipo", () => Ir(3));
      Boton(f, "Antivirus", () => Ir(5));
    });
  }
}
