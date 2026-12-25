// El modo juego y sus programas (MSI Afterburner y RivaTuner), configurados según los componentes de este PC.
// No sube frecuencias ni voltajes: eso depende de cada tarjeta, puede colgar el equipo y no se decide a ciegas.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

sealed class PlanJuego {
  public int Limite;                 // fotogramas por segundo; 0 = sin límite
  public bool DosGraficas;
  public List<string> Porque = new List<string>();
}

static class AjusteJuego {
  // Qué le va bien a un equipo así, con su motivo. No cambia nada.
  public static PlanJuego Para(Ficha f) {
    var p = new PlanJuego();
    int hz = Math.Max(f.Hz, f.HzMax);
    if (hz < 50) hz = 60;                         // pantalla que no dice su frecuencia
    bool justo = f.RamGB > 0 && f.RamGB < 7 || f.VramGB > 0 && f.VramGB < 3;
    p.Limite = justo ? Math.Min(60, hz) : hz;
    p.Porque.Add(justo && hz > 60 ? "Límite de 60 fotogramas: con esta gráfica y esta memoria se juega mejor a 60 fijos que con subidas y bajadas."
      : "Límite de " + p.Limite + " fotogramas: los que tu pantalla puede enseñar. Pasar de ahí solo da calor y ruido.");
    p.DosGraficas = f.Graficas.Count(g => !g.Contains("Microsoft") && !g.Contains("Virtual")) > 1;
    if (p.DosGraficas) p.Porque.Add("Tus juegos usarán la gráfica potente, porque tienes dos.");
    p.Porque.Add("Al jugar: lo de fondo cede el paso, sin avisos ni transparencias" + (f.RamGB > 0 && f.RamGB < 15 ? ", y la IA suelta su memoria, que con " + f.RamGB.ToString("0") + " GB hace falta." : "."));
    if (f.HzMax > f.Hz + 5 && f.Hz > 1) p.Porque.Add("Falta algo que tienes que aceptar tú: tu pantalla está a " + f.Hz + " Hz y puede ir a " + f.HzMax + ".");
    return p;
  }

  // Lo de dentro de los dos programas. Sus archivos están en Archivos de programa, así que va en un solo permiso.
  public static void Programas(int limite) {
    if (Rtss.Perfil != null) Rtss.Limite(limite);
    var exe = Herramientas.De("afterburner").Encontrada();
    if (exe == null) return;
    // Abierto, Afterburner escribiría encima al cerrarse.
    if (Process.GetProcessesByName("MSIAfterburner").Length > 0) { Registro.Anotar("Afterburner está abierto: no se toca su configuración."); return; }
    // Lo que elige la persona está en Profiles; el .cfg de al lado del programa es suyo y no se toca.
    var f = Path.Combine(Path.GetDirectoryName(exe), @"Profiles\MSIAfterburner.cfg");
    Directory.CreateDirectory(Path.GetDirectoryName(f));
    var ini = File.Exists(f) ? File.ReadAllText(f) : "";
    File.WriteAllText(f, Rtss.Poner(ini, "Settings", "StartMinimized", 1));   // se abre junto al reloj, no encima del juego
  }
  public static bool HayProgramas { get { return Rtss.Perfil != null || Herramientas.De("afterburner").Encontrada() != null; } }

  public static Contestacion Configurar() {
    var p = Para(Diagnostico.Leer());
    var o = OpcionesJuego.Leer();
    o.Frenar = o.SinAvisos = o.SinEfectos = true;
    o.Rtss = Rtss.Perfil != null;
    o.Ajustado = true;
    o.Guardar();
    if (p.DosGraficas) {
      var l = Gaming.Juegos();
      foreach (var j in l.Where(j => !j.GraficaPotente)) { j.GraficaPotente = true; Gaming.Grafica(j); }
      Gaming.Guardar(l);
    }
    var r = new Contestacion { Texto = "Modo juego ajustado a tu PC:\n" + String.Join("\n", p.Porque.Select(x => "• " + x)) };
    if (HayProgramas)
      try { if (Entorno.EsAdmin()) Programas(p.Limite); else if (Rtss.Limite() != p.Limite || Rtss.Perfil == null) Nucleo.Elevar("--elevado juego " + p.Limite); }
      catch (Exception ex) { Registro.Anotar(ex.ToString()); r.Texto = r.Texto.Replace("• Límite", "• (sin poner, faltó el permiso) Límite"); r.Con("Volver a intentarlo", "hacer:juego-ajustar"); }
    else { r.Texto = r.Texto.Replace("• Límite", "• (cuando instales RivaTuner) Límite"); r.Con("Instalar los programas de juego", "hacer:juego-instalar"); }
    if (Rtss.Perfil != null && Process.GetProcessesByName("RTSS").Length > 0) r.Texto += "\nRivaTuner está abierto: ciérralo y ábrelo para que coja el límite.";
    if (p.Porque.Any(x => x.StartsWith("Falta algo"))) r.Con("Poner la pantalla al máximo", "hacer:hercios");
    return r.Con("Cómo ha quedado", "hacer:juego-estado");
  }

  public static Contestacion Estado() {
    var o = OpcionesJuego.Leer();
    Func<bool, string> si = x => x ? "sí" : "no";
    var t = "Modo juego " + (Gaming.Activo ? "puesto ahora" : "listo") + (Preferencias.Leer().GamingAutomatico ? "; se activa solo con tus " + Gaming.Juegos().Count(j => !j.Excluido) + " juegos." : "; se activa a mano.") +
      "\n• Frenar lo de fondo: " + si(o.Frenar) + ". Sin avisos: " + si(o.SinAvisos) + ". Datos en pantalla: " + si(o.DatosEnPantalla) + ".";
    if (o.Cerrar.Count > 0) t += "\n• Se cierran al empezar: " + String.Join(", ", o.Cerrar) + ".";
    if (Rtss.Perfil == null) t += "\n• RivaTuner no está instalado.";
    else t += "\n• RivaTuner: " + (Rtss.Limite() == 0 ? "sin límite de fotogramas" : "límite de " + Rtss.Limite() + " fotogramas") + ", contador " + (Rtss.Contador() ? "puesto" : "quitado") + (o.Rtss ? ", se abre al jugar." : ", no se abre solo.");
    t += Herramientas.De("afterburner").Encontrada() == null ? "\n• MSI Afterburner no está instalado." : "\n• MSI Afterburner: " + (o.PerfilAlJugar == 0 ? "sin perfil para jugar" : "perfil " + o.PerfilAlJugar + " al jugar") + (o.PerfilAlSalir == 0 ? "." : " y " + o.PerfilAlSalir + " al terminar.");
    var r = new Contestacion { Texto = t };
    if (!o.Ajustado) r.Con("Ajustarlo a mi PC", "hacer:juego-ajustar");
    if (Herramientas.Faltan().Count > 0) r.Con("Instalar los programas de juego", "hacer:juego-instalar");
    return r.Con("Cambiarlo a mano", "pagina:2");
  }
  public static Contestacion Cambiar(Action<OpcionesJuego> cambio, string dicho) {
    var o = OpcionesJuego.Leer();
    cambio(o);
    o.Guardar();
    return dicho;
  }
  public static Contestacion Cerrar(string programa, bool si) {
    var o = OpcionesJuego.Leer();
    var n = o.Cerrar.FirstOrDefault(c => Lanzador.Coincide(c, programa));
    if (!si) { if (n == null) return "No estaba en la lista de lo que se cierra al jugar."; o.Cerrar.Remove(n); o.Guardar(); return n + " ya no se cerrará al jugar."; }
    if (n != null) return n + " ya se cierra al empezar a jugar.";
    n = Acciones.ConVentana(programa);
    if (n == null) return "Abre primero " + programa + ", para que sepa cuál es, y vuelve a pedírmelo.";
    o.Cerrar.Add(n); o.Guardar();
    return n + " se cerrará al empezar a jugar. Si tiene algo sin guardar, preguntará.";
  }
  public static Contestacion ConRtss(Action cambio, string dicho) {
    if (Rtss.Perfil == null) return new Contestacion { Texto = "Para eso hace falta RivaTuner, que no está instalado." }.Con("Instalar los programas de juego", "hacer:juego-instalar");
    cambio();
    Cambiar(o => o.Rtss = true, "");
    return dicho + (Process.GetProcessesByName("RTSS").Length > 0 ? " RivaTuner está abierto: ciérralo y ábrelo para que lo coja." : " Vale desde la próxima vez que juegues.");
  }
}
