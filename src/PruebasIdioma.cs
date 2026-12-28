// Pruebas en inglés: se pasan en otro proceso, porque el idioma se decide al arrancar.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

static partial class Pruebas {
  static void ProbarIdioma() {
    var datos = Path.Combine(Path.GetTempPath(), "horizonte-ingles-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(datos);
    try {
      File.WriteAllText(Path.Combine(datos, "preferencias.json"), "{\"Idioma\":\"en\",\"Tema\":\"Negro\",\"Perfil\":\"Ahorro\"}");
      var fichero = Path.Combine(datos, "r.txt");
      var orden = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, "--probar \"" + fichero + "\" en-ingles") { UseShellExecute = false };
      orden.EnvironmentVariables["HORIZONTE_DATOS"] = datos;
      using (var p = Process.Start(orden)) if (!p.WaitForExit(60000)) { p.Kill(); Comprobar(false, "Las pruebas en inglés no terminan"); return; }
      foreach (var l in File.ReadAllLines(fichero)) { var x = l.Split(new[] { '|' }, 2); if (x.Length == 2) Comprobar(x[0] == "OK", x[1]); }
    } finally { Directory.Delete(datos, true); }
    Comprobar(!Idioma.Ingles && Estilo.T("Grande") == "Grande" && Idioma.Orden("mute") == "mute", "En español nada cambia");
  }

  // Lo dicho en inglés|la acción|su dato. «!» es de las que se cumplen al momento.
  const string Dichos = @"what's using my memory|gasta
why is my pc so slow?|gasta
optimize my wifi|wifi-mejorar
why is my wifi so slow?|wifi-mejorar
can you please optimize my computer|optimizar
free up some space|temporales
check my pc|revisar
in-depth analysis|a-fondo
what would you improve?|opinion
game mode|jugar
turn off game mode|no-jugar
close discord while playing|juego-cierra|discord
don't close spotify when I play|juego-no-cierra|spotify
limit fps to 60|juego-fps|60
can my pc run elden ring|aguanta|elden ring
dark mode|oscuro
make it light|claro
change the color to blue|color|azul
change my wallpaper|fondo
bigger icons|iconos-grandes
show file extensions|extensiones
hide hidden files|no-ocultos
hide the island|no-isla
bring back the windows taskbar|no-barra
close chrome|cerrar|chrome
close everything|cerrar-todo
uninstall the program candy crush|desinstalar|candy crush
apps I never use|olvidados
what runs at startup|inicio
don't let steam open at startup|inicio-no|steam
battery saver|ahorro
maximum performance|potencia
what are my specs|equipo
how hot is my pc|temperatura
lock my pc|bloquear
restart the computer|reiniciar
shut down in 30 minutes|apagar-luego
shut down|apagar
undo that|deshacer
update windows|actualizar
am I protected|proteccion
scan for viruses|analizar
full scan|analizar-todo
what's lighter than discord|ligeros|discord
something lighter than discord|ligeros|discord
error 0x80070005|error|0x80070005
what is error 5|error|error 5
take a screenshot|captura
what time is it|fecha
search the internet for pancake recipes|web|pancake recipes
open downloads|carpeta|descargas
open spotify|abrir|spotify
find holiday photos|buscar|holiday photos
what can you do|ayuda
who are you|quien
hello|hola
thank you|gracias
weekly summary|semana
my name is Alex|llamame|alex
what's the weather like in Madrid tomorrow|tiempo|el tiempo en madrid manana
will it rain on Sunday|tiempo|que tiempo hace el domingo
can I climb Teide on Saturday?|tiempo|el tiempo en teide el sabado para subir
volume to 40|!
turn the volume up|!
mute|!
next song|!
set a timer for 10 minutes|!
wake me up at 7:30 am|!
remind me in half an hour to call mum|!
note down buy Milk|!
5 miles to km|!";

  static void ProbarIngles() {
    Comprobar(Idioma.Ingles && Preferencias.Leer().Tema == "Negro" && Preferencias.Leer().Perfil == "Ahorro", "En inglés se conservan los ajustes que había en español");
    foreach (var l in Dichos.Replace("\r", "").Split('\n')) {
      var x = l.Split('|');
      var d = Acciones.Directo(x[0]);
      if (x[1] == "!") { Comprobar(Ordenes.Rapida(d), "«" + x[0] + "» se cumple al momento (" + d + ")"); continue; }
      var e = Acciones.Exacta(x[0]);
      Comprobar(e != null && e.Accion.Id == x[1] && (x.Length < 3 || e.Dato == x[2]), "«" + x[0] + "» → " + (e == null ? "nada (" + d + ")" : e.Accion.Id + " " + e.Dato));
    }
    var a = new DateTime(2026, 5, 4, 10, 0, 0);
    Comprobar(Utiles.EnCasilla("20 minutes", a) == a.AddMinutes(20) && Utiles.EnCasilla("20", a) == a.AddMinutes(20) && Utiles.EnCasilla("7 pm", a) == a.Date.AddHours(19) && Utiles.EnCasilla("7:30", a) == a.Date.AddDays(1).AddHours(7.5), "La casilla de alarmas entiende «20 minutes», «7 pm» y «7:30»");
    Comprobar(Acciones.Directo("note down buy Milk") == "apunta buy Milk", "La nota se guarda como se escribió");
    Comprobar(Medidas.Entender(Idioma.Orden("5 miles to km")) == "5 miles = 8.0467 kilometres" && Medidas.SinMiles("1,500.5") == "1500.5", "Las medidas, con nombres y números en inglés: " + Medidas.Entender(Idioma.Orden("5 miles to km")));
    Comprobar(Idioma.Orden("in Madrid tomorrow") == "en madrid manana" && Idioma.Orden("and tomorrow?") == "y manana", "«In Madrid» y «and tomorrow?» siguen la conversación");
    Comprobar(Idioma.Guias.Length == Ayuda.Guias.Length && Ayuda.Buscar("my printer won't print") == Ayuda.Guias.First(g => g.Palabras.Contains("impresora")) && Ayuda.Buscar("my screen is flickering") == Ayuda.Guias[1], "Cada guía se encuentra en inglés");
    Comprobar(Cerebro.Partes("turn on dark mode and hide the island").Count == 2 && Cerebro.Partes("salt and pepper").Count == 1, "Dos órdenes en una frase");
    foreach (var t in new[] { "my computer takes ages to do anything", "is there malware on my pc" }) { var p = Acciones.Parecidas(t); Comprobar(p.Count > 0, "Se parece a algo: " + t + " → " + String.Join(", ", p.Take(3).Select(q => q.Accion.Id + " " + q.Parecido.ToString("0.00")))); }
    Comprobar(Diagnostico.Tema("is my graphics card any good?") == "equipo" && Diagnostico.Tema("what is a graphics card") == null, "Se sabe si la pregunta va de este equipo");
    Comprobar(Cerebro.Entender("why is the sky blue").Accion == null, "Una pregunta cualquiera no se toma por una orden");
    Comprobar(Textos.Parecido("The house is on the hill and it is big") == "en" && Textos.Parecido("La casa está en la colina") == "es" && Textos.Estafa("URGENT: your account will be suspended, send your password").Count == 2, "Se reconoce el idioma de un texto y las estafas en inglés: " + Textos.Parecido("The house is on the hill and it is big") + " " + Textos.Parecido("La casa está en la colina") + " " + String.Join(", ", Textos.Estafa("URGENT: your account will be suspended, send your password")));
    Comprobar(Estilo.T("Grande") == "Large" && Estilo.T("Ctrl+Alt+Espacio") == "Ctrl+Alt+Space", "Lo guardado en español se enseña en inglés");
    // Todo lo que se construye al arrancar una clase (listas, tablas) existe también con los textos en inglés.
    var fallan = new List<string>();
    foreach (var c in System.Reflection.Assembly.GetExecutingAssembly().GetTypes().Where(c => !c.ContainsGenericParameters))
      try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(c.TypeHandle); } catch (TypeInitializationException ex) { fallan.Add(c.Name + ": " + ex.InnerException.Message); }
    Comprobar(fallan.Count == 0, "Todas las tablas valen en inglés " + String.Join("; ", fallan));
    var es = Acciones.Todas.Select(q => q.Nombre + " " + q.Grupo).Concat(Caja.Todas.Select(u => u.Nombre + " " + u.Para + " " + u.Grupo)).Concat(Ayuda.Guias.Select(g => g.Texto + " " + g.Boton)).Concat(Atajos.Todos.Select(q => q.Nombre)).Concat(Catalogo.Limpieza.Select(q => q.Titulo)).Where(EnEspanol).ToList();
    Comprobar(es.Count == 0, "Acciones, utilidades, guías y atajos, en inglés " + String.Join(" / ", es.Take(10)));
  }

  static bool EnEspanol(string t) { return Regex.IsMatch(t, @"[áéíóúñ¿¡]|\b(?:el|la|los|las|del|que|una|con|para|por|tu|al|está|sin|más|de)\b"); }
  // Los textos a la vista, para encontrar los que se quedan en español. Se llama con cada captura.
  static readonly HashSet<string> vistos = new HashSet<string>();
  static void Fugas(Window w, string fichero) {
    if (!Idioma.Ingles) return;
    var l = new List<string>();
    foreach (var o in Arbol(w)) {
      var t = o as TextBlock; if (t != null) l.Add(t.Text);
      var x = o as TextBox; if (x != null) l.Add(x.Text);
      var c = o as ItemsControl; if (c != null) l.AddRange(c.Items.OfType<string>());
      var f = o as FrameworkElement; if (f != null) { l.Add(f.ToolTip as string); l.Add(AutomationProperties.GetName(f)); }
    }
    foreach (var t in l.Where(t => !String.IsNullOrWhiteSpace(t) && vistos.Add(t))) File.AppendAllText(Path.Combine(Path.GetDirectoryName(fichero), "textos.txt"), Path.GetFileNameWithoutExtension(fichero) + "\t" + t.Replace("\r", "").Replace("\n", "¶") + "\n", Encoding.UTF8);
  }
}
