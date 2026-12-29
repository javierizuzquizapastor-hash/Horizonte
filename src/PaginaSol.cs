// Personalizar el asistente: cómo es, cuándo aparece, de qué avisa y qué rutinas sabe.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Ventana {
  TextBox Campo(string titulo, string valor, int largo, Action<string> guardar) {
    Texto(titulo);
    var c = new TextBox { Text = valor, MaxLength = largo, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 260 };
    AutomationProperties.SetName(c, titulo);
    c.LostFocus += (s, e) => Intentar(() => guardar(c.Text.Trim()));
    pagina.Children.Add(c);
    return c;
  }
  void Uno(string titulo, string[] opciones, string actual, Action<AjustesAsistente, string> poner) {
    Texto(titulo);
    Elegir(titulo, opciones, Array.IndexOf(opciones, actual), n => Sol.Cambiar(a => poner(a, opciones[n])));
  }

  void PaginaAsistente() {
    pagina.MaxWidth = 680;
    var a = Sol.Actual;
    Texto("Tu mascota vive sobre la barra: tócala para hablarle, y si le pasa algo al equipo sale a decírtelo. Para escribirle, usa la islita. Todo ocurre en este PC.");
    var arriba = Fila();
    Boton(arriba, "Hablar con el asistente", () => AbrirAsistente()).Style = Estilo.De("Principal");
    Boton(arriba, "¿Qué sabe hacer?", () => { AbrirAsistente(); Cerebro.Cumplir("hacer:ayuda", this); });

    Tarjeta("Cómo es", "\uE790", () => {
      var figura = new Figura(96) { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 12) };
      Action pintar = figura.Pintar;
      figura.Loaded += (s, e) => { Sol.Cambiado -= pintar; Sol.Cambiado += pintar; };
      figura.Unloaded += (s, e) => Sol.Cambiado -= pintar;
      pagina.Children.Add(figura);
      Uno("Figura", Sol.Formas, a.Forma, (x, o) => x.Forma = o);
      Uno("Color", Sol.Colores, a.Color, (x, o) => x.Color = o);
      Uno("Tamaño", Sol.Tamanos, a.Tamano, (x, o) => x.Tamano = o);
      Deslizador("Opacidad", a.Opacidad, n => Sol.Cambiar(x => x.Opacidad = Math.Max(30, n)));
      Campo("Cómo se llama", a.Nombre, 20, t => { if (t.Length > 0 && t != Sol.Actual.Nombre) Sol.Cambiar(x => x.Nombre = t); });
      Campo("Cómo quieres que te llame (puedes dejarlo vacío)", a.Persona, 20, t => { if (t != Sol.Actual.Persona) Sol.Cambiar(x => x.Persona = t); });
    });

    Tarjeta("Dónde y cuándo", "\uE8A7", () => {
      Marca(pagina, "Tener la mascota en la pantalla", ConMascota, si => { if (si) PonerModo(2); else { Sol.Cambiar(x => x.Visible = false); Escritorio(); } });
      Texto("Arrástrala a lo largo de la barra. Con juegos y vídeos a pantalla completa se quita sola.");
      Uno("Cuando no tiene nada que decir", Sol.Reposos, a.Reposo, (x, o) => x.Reposo = o);
      Boton(Fila(), "Devolverla a su esquina", () => Sol.Cambiar(x => x.X = -1));
      Marca(pagina, "Que me oiga cuando diga «oye " + a.Nombre + "»", a.Oir, si => {
        Sol.Cambiar(x => x.Oir = si);
        if (si && !ConMascota) PonerModo(2);   // quien escucha es la mascota
        if (si) Decir(Voz.Falta ?? "Listo. Di «oye " + Sol.Actual.Nombre + "», espera a «Te escucho…» y pídele lo que quieras.");
      });
      if (a.Oir && Voz.Falta != null) Texto("Ahora mismo no puede oírte. " + Voz.Falta);
      Texto("Si lo activas, el micrófono se queda abierto esperando su nombre y Windows enseñará el icono del micrófono. No se graba ni se envía nada. Si no, solo escucha cuando la tocas.");
      Texto(Oreja.Lista ? "Te entiende con Whisper, que funciona dentro de tu PC: tu voz no sale de aquí." : "La primera vez que uses la voz se descarga un reconocimiento mejor (200 MB). Mientras tanto usa el de Windows, que se equivoca más.");
      if (!Oreja.Lista) Lento(Fila(), "Descargarlo ahora", () => { Oreja.Bajar(); return "Listo. Ya te entiende mejor."; }, () => Ir(PaginaDeSol));
      Texto("Atajo de teclado para llamarlo");
      Elegir("atajo", Sol.Atajos, Array.IndexOf(Sol.Atajos, a.Atajo), n => {
        Sol.Cambiar(x => x.Atajo = Sol.Atajos[n]);
        Decir(PonerAtajo() ? T("Listo.") : "Ese atajo ya lo usa otro programa. Elige otro.");
      });
    });

    Tarjeta("Qué vigila", "\uE83D", () => {
      Texto("Cuándo trabaja");
      Elegir("modoia", IA.Modos, IA.Modo(), n => { PonerModo(n); });
      Texto("«Cuando la pida»: solo contesta. «Siempre activa»: tienes la mascota, que vigila el equipo y te avisa. Vigilar son comprobaciones sencillas: la IA solo ocupa memoria mientras habláis y unos minutos después.");
      Uno("De qué te avisa", Sol.Avisos, a.Avisos, (x, o) => x.Avisos = o);
      Casillas(Sol.Temas, a.Temas.ToList(), l => Sol.Cambiar(x => x.Temas = l));
      Marca(pagina, "No molestar", a.Silencio, si => Sol.Cambiar(x => x.Silencio = si));
      Franja("No molestar", a.SilencioDe, a.SilencioA, (x, y) => Sol.Cambiar(z => { z.SilencioDe = x; z.SilencioA = y; }));
      Texto("Mientras presentas algo o ves un vídeo a pantalla completa tampoco dice nada.");
    });

    Tarjeta("Cómo contesta", "\uE8BD", () => {
      Uno("Forma de hablar de la IA", Sol.Tonos, a.Tono, (x, o) => x.Tono = o);
      Campo("Algo que deba tener en cuenta (por ejemplo: «explícame todo paso a paso»)", a.Instrucciones, 200, t => { if (t != Sol.Actual.Instrucciones) Sol.Cambiar(x => x.Instrucciones = t); });
      Marca(pagina, "Contestar también en voz alta", a.Voz, si => { Sol.Cambiar(x => x.Voz = si); if (!si) Voz.Callar(); });
      Marca(pagina, "Preguntarme siempre antes de cambiar algo", a.Confirmar, si => Sol.Cambiar(x => x.Confirmar = si));
      Texto("Lo que no tiene vuelta atrás se pregunta siempre, lo marques o no.");
      Marca(pagina, "Recordar la conversación al reiniciar", a.Recordar, si => { Sol.Cambiar(x => x.Recordar = si); if (!si) Cerebro.Olvidar(); });
      Boton(Fila(), "Borrar la conversación", () => { Cerebro.Olvidar(); Decir(T("Listo.")); });
      Boton(Fila(), "Elegir o descargar modelo de IA", () => Ir(6));
    });

    Tarjeta("Botones rápidos", "\uE8FD", () => {
      Texto("Los que aparecen debajo de la conversación (caben seis):");
      var ids = new[] { "revisar", "proteccion", "acelerar", "gasta", "jugar", "temporales", "inicio", "analizar", "captura", "ver-nota", "alarmas", "oscuro", "claro", "bloquear", "wifi" };
      Casillas(ids.Select(i => new[] { i, Acciones.De(i).Nombre }), a.Chips.ToList(), l => Sol.Cambiar(x => x.Chips = l));
    });

    Tarjeta("Tus rutinas", "\uE8EE", Rutinas);
  }

  // Una frase tuya que hace varias cosas seguidas.
  void Rutinas() {
    Texto("Di una frase y hará varias cosas seguidas. Cada paso es algo que ya sabe hacer.");
    foreach (var r in Sol.Actual.Rutinas) {
      var esta = r;
      Texto("«" + r.Frase + "»" + (r.Cuando > 0 ? " (" + Automatico.Momentos[r.Cuando].ToLower() + (r.Dato.Length > 0 ? ": " + r.Dato : "") + ")" : "") + ": " + String.Join(" · ", r.Pasos));
      var f = Fila();
      Boton(f, "Probar", () => { AbrirAsistente(esta.Frase); });
      Boton(f, "Quitar", () => { Sol.Cambiar(x => x.Rutinas.Remove(esta)); Ir(PaginaDeSol); });
    }
    var frase = new TextBox { MaxLength = 40, Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
    AutomationProperties.SetName(frase, "Frase de la rutina");
    Ui.Pista(pagina, frase, "Frase: por ejemplo, «modo cine»");
    var pasos = new TextBox { MaxLength = 400, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 74, Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
    AutomationProperties.SetName(pasos, "Pasos de la rutina");
    Ui.Pista(pagina, pasos, "Un paso por línea: «modo oscuro», «volumen al 60»…");
    Texto("Cuándo");
    var cuando = new ComboBox { ItemsSource = Automatico.Momentos, SelectedIndex = 0, MaxWidth = 420, MinWidth = 260, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
    AutomationProperties.SetName(cuando, "Cuándo se hace la rutina");
    pagina.Children.Add(cuando);
    var dato = new TextBox { MaxLength = 40, Width = 360, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed };
    AutomationProperties.SetName(dato, "Hora o programa de la rutina");
    var pista = Texto("");
    pagina.Children.Add(dato);
    cuando.SelectionChanged += (s, e) => { var n = cuando.SelectedIndex; dato.Visibility = n == 1 || n == 7 ? Visibility.Visible : Visibility.Collapsed; pista.Text = n == 1 ? "La hora, por ejemplo 21:30" : n == 7 ? "El nombre del programa, por ejemplo Spotify" : ""; };
    Boton(Fila(), "Añadir rutina", () => {
      var lineas = pasos.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
      var falla = PasoMalo(frase.Text, lineas);
      TimeSpan hora;
      var suyo = dato.Text.Trim();
      if (falla == null && cuando.SelectedIndex == 1 && (!TimeSpan.TryParse(suyo, out hora) || hora.TotalHours >= 24 || !suyo.Contains(":"))) falla = "Escribe la hora así: 21:30.";
      if (falla == null && cuando.SelectedIndex == 7 && suyo.Length == 0) falla = "Escribe el nombre del programa.";
      if (falla != null) { Decir(falla); return; }
      Sol.Cambiar(x => x.Rutinas.Add(new Rutina { Frase = frase.Text.Trim(), Pasos = lineas, Cuando = cuando.SelectedIndex, Dato = cuando.SelectedIndex == 1 || cuando.SelectedIndex == 7 ? System.Text.RegularExpressions.Regex.Replace(suyo, @"\.exe$", "") : "" }));
      Ir(PaginaDeSol);
      Decir("Rutina añadida.");
    });
  }
  // null si la rutina vale; si no, qué le pasa.
  public static string PasoMalo(string frase, List<string> pasos) {
    if (frase.Trim().Length < 3) return "Escribe la frase con la que quieres llamarla.";
    if (Cerebro.RutinaDe(frase) != null) return "Ya tienes una rutina con esa frase.";
    if (pasos.Count == 0) return "Escribe al menos un paso.";
    var malo = pasos.FirstOrDefault(p => !Ordenes.Rapida(p) && Acciones.Exacta(p) == null);
    return malo == null ? null : "No entiendo este paso: «" + malo + "». Prueba a decirlo de otra forma.";
  }
}
