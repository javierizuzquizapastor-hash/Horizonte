// Lo que Horizonte hace por su cuenta para que el equipo vaya suelto: memoria, procesos que sobran y programas que acaparan.
// Reglas fijas, no el modelo de IA. Nunca fuerza a cerrar algo que tenga una ventana abierta.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

static class Optimizador {
  public sealed class Hecho { public DateTime Cuando; public string Texto = ""; }
  public sealed class Paso { public char Que; public string Nombre; }   // C: cerrar un sobrante · P: pedir que se cierre · M: recoger memoria

  [DllImport("psapi.dll")] static extern bool EmptyWorkingSet(IntPtr proceso);

  static string Fichero { get { return Entorno.Ruta("optimizado.json"); } }
  // Ayudantes que se quedan de fondo sin hacer nada a la vista. Se abren solos otra vez cuando hacen falta.
  static readonly HashSet<string> Sobrantes = new HashSet<string>(new[] { "GoogleCrashHandler", "GoogleCrashHandler64", "GoogleUpdate", "AdobeARM", "AdobeNotificationClient", "AdobeCollabSync", "CCXProcess",
    "jusched", "jucheck", "GameBarFTServer", "Cortana", "SkypeBackgroundHost", "Widgets", "WidgetBoard", "msedge" }, StringComparer.OrdinalIgnoreCase);

  static readonly object turno = new object();
  static readonly Dictionary<string, DateTime> usado = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase), pedido = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
  static readonly DateTime desde = DateTime.Now;
  static DateTime recogida = DateTime.MinValue;
  static Monitor monitor;
  static bool andando;
  static volatile bool frenando, mirando;

  // Qué toca hacer con esta medida. «ocio» son los minutos que lleva un programa sin estar delante.
  public static List<Paso> Decidir(Muestra m, string delante, Func<string, double> ocio, ICollection<string> conVentana, ICollection<string> cerrables, bool pedido) {
    var r = new List<Paso>();
    var libre = m.RamTotal == 0 ? 1 : (double)m.RamLibre / m.RamTotal;
    var otros = m.Procesos.Where(p => !p.Item1.Equals(delante, StringComparison.OrdinalIgnoreCase) && !Consejero.Propio(p.Item1) && Freno.Candidato(p.Item1, 0, 0, null)).ToList();
    if (pedido || libre < 0.2) {
      r.AddRange(otros.Where(p => Sobrantes.Contains(p.Item1) && !conVentana.Contains(p.Item1)).Select(p => new Paso { Que = 'C', Nombre = p.Item1 }));
      r.AddRange(otros.Where(p => cerrables.Contains(p.Item1, StringComparer.OrdinalIgnoreCase) && ocio(p.Item1) >= 10).Select(p => new Paso { Que = conVentana.Contains(p.Item1) ? 'P' : 'C', Nombre = p.Item1 }));
      r.AddRange(otros.Where(p => p.Item3 > 100L << 20 && p.Item2 < 5 && (pedido || ocio(p.Item1) >= 5) && !r.Any(x => x.Nombre == p.Item1)).Select(p => new Paso { Que = 'M', Nombre = p.Item1 }));
    }
    return r;
  }
  // Los que quitan procesador a lo que se está usando. Uno a uno pueden parecer poco: cuenta lo que gastan juntos.
  public static List<string> Estorban(Muestra m, string delante, ICollection<string> suenan) {
    var l = m.Procesos.Where(p => p.Item2 >= 2 && !p.Item1.Equals(delante, StringComparison.OrdinalIgnoreCase) && !suenan.Contains(p.Item1, StringComparer.OrdinalIgnoreCase) && !Consejero.Propio(p.Item1) && Freno.Candidato(p.Item1, 0, 0, null)).ToList();
    return m.Cpu < 70 || l.Sum(p => p.Item2) < 10 ? new List<string>() : l.Select(p => p.Item1).ToList();
  }

  static Monitor rapido;
  static bool cerca;   // en la mirada anterior ya iba cargado, así que se sabe quién gasta desde entonces
  static readonly HashSet<string> frenados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  // Cada cinco segundos. Con el procesador libre solo mira un número; al llenarse, los de fondo esperan su turno hasta que vuelva a sobrar.
  public static void Vigilar(Ventana v) {
    if (!v.Pref.Instalado || !v.Pref.Optimizar || Gaming.Activo || mirando) return;
    mirando = true;
    var delante = BarraWindows.ProcesoDelante();
    Task.Run(() => {
      try {
        lock (turno) {
          if (rapido == null) rapido = new Monitor();
          var m = rapido.Rapida(cerca);
          if (m.Cpu < (frenando ? 50 : 70)) {
            cerca = false;
            if (frenando) lock (Freno.Candado) { if (!Gaming.Activo) Freno.Soltar(); frenando = false; frenados.Clear(); }
            return;
          }
          if (!cerca) { rapido.Rapida(true); cerca = true; return; }
          var estorban = Estorban(m, delante, Audio.Programas(true).Select(p => p.Item1).ToList());
          if (estorban.Count == 0) return;
          lock (Freno.Candado) { if (Gaming.Activo) return; frenando = true; Freno.Frenar(null, p => estorban.Contains(p.ProcessName)); }
          var nuevos = estorban.Where(frenados.Add).ToList();
          if (nuevos.Count > 0) Apuntar("He puesto a " + Lista(nuevos) + " a esperar su turno, porque quitaba" + (nuevos.Count > 1 ? "n" : "") + " procesador a lo que estabas usando.");
        }
      } catch (Exception ex) { Registro.Anotar("Vigilar: " + ex.Message); }
      finally { mirando = false; }
    });
  }
  // Lo que se pone delante recupera su sitio en el acto.
  public static void AlFrente() {
    if (!frenando || Gaming.Activo) return;
    var delante = BarraWindows.ProcesoDelante();
    if (delante != null) Task.Run(() => { try { lock (Freno.Candado) Freno.Soltar(delante); } catch (Exception ex) { Registro.Anotar("Al frente: " + ex.Message); } });
  }

  // Cada medio minuto. Fuera del hilo de la interfaz: mirar los procesos tarda.
  public static void Latir(Ventana v) {
    if (!v.Pref.Instalado || andando) return;
    if (!v.Pref.Optimizar || Gaming.Activo) { if (frenando && !Gaming.Activo) { lock (Freno.Candado) Freno.Soltar(); frenando = false; } return; }
    andando = true;
    var delante = BarraWindows.ProcesoDelante();
    Task.Run(() => {
      try {
        lock (turno) {
          bool primera = monitor == null;
          if (primera) { if (!frenando) lock (Freno.Candado) Freno.Soltar(); monitor = new Monitor(); }   // por si la última vez se cortó la luz con algo frenado
          var m = monitor.Leer(true);
          if (delante != null) usado[delante] = DateTime.Now;
          if (primera) return;
          var pasos = Decidir(m, delante, Ocio, Freno.ConVentana(), Sol.Actual.Cerrables, false);
          // Recoger memoria a cada rato haría que los programas tuvieran que volver a pedirla.
          if ((DateTime.Now - recogida).TotalMinutes < 10) pasos.RemoveAll(p => p.Que == 'M');
          var hecho = Hacer(pasos, m);
          if (hecho != null) Apuntar(hecho);
        }
      } catch (Exception ex) { Registro.Anotar("Optimizar: " + ex.Message); }
      finally { andando = false; }
    });
  }
  static double Ocio(string nombre) { DateTime t; return (DateTime.Now - (usado.TryGetValue(nombre, out t) ? t : desde)).TotalMinutes; }

  // Devuelve qué ha hecho, con lo que se ha ganado de verdad; null si nada.
  static string Hacer(List<Paso> pasos, Muestra antes) {
    var cerrados = new List<string>(); var pedidos = new List<string>();
    int recogidos = 0, mia;
    using (var yo = Process.GetCurrentProcess()) mia = yo.SessionId;
    foreach (var x in pasos) {
      DateTime t;
      if (x.Que == 'P' && pedido.TryGetValue(x.Nombre, out t) && (DateTime.Now - t).TotalMinutes < 30) continue;   // ya ha preguntado si se guarda: no se insiste
      if (x.Que == 'P') { pedido[x.Nombre] = DateTime.Now; Freno.Cerrar(new[] { x.Nombre }); pedidos.Add(x.Nombre); continue; }
      // Se mira otra vez justo antes: puede haber abierto una ventana mientras tanto.
      if (x.Que == 'C' && Freno.ConVentana().Contains(x.Nombre)) continue;
      foreach (var p in Process.GetProcessesByName(x.Nombre))
        using (p)
          try {
            if (p.SessionId != mia) continue;
            if (x.Que == 'C') { p.Kill(); if (!cerrados.Contains(x.Nombre)) cerrados.Add(x.Nombre); }
            else if (EmptyWorkingSet(p.Handle)) recogidos++;
          } catch (System.ComponentModel.Win32Exception) { } catch (InvalidOperationException) { }
    }
    if (recogidos > 0) recogida = DateTime.Now;
    if (cerrados.Count + pedidos.Count + recogidos == 0) return null;
    var partes = new List<string>();
    if (cerrados.Count > 0) partes.Add("he cerrado " + Lista(cerrados) + ", que estaba de fondo sin usarse");
    if (pedidos.Count > 0) partes.Add("he pedido que se cierre " + Lista(pedidos) + ", como me dijiste");
    if (recogidos > 0) partes.Add("he recogido la memoria que no estaban usando los programas de fondo");
    var texto = Sol.Mayuscula(String.Join("; ", partes)) + ".";
    System.Threading.Thread.Sleep(1500);
    var ganado = Diagnostico.Medir(100).RamLibre - antes.RamLibre;
    if (ganado > 50L << 20) texto += " Hay " + Espacio.Tam(ganado) + " más de memoria libre.";
    return texto;
  }
  static string Lista(List<string> l) { return String.Join(", ", l.Select(Diagnostico.Quien).Distinct()); }
  static void Apuntar(string texto) {
    Registro.Anotar("Optimizar: " + texto);
    var l = Guardado.Leer<List<Hecho>>(Fichero);
    l.Add(new Hecho { Cuando = DateTime.Now, Texto = texto });
    Guardado.Escribir(Fichero, l.Skip(Math.Max(0, l.Count - 40)).ToList());
  }

  // ---------- pedido por la persona ----------
  public static Contestacion Ahora() {
    lock (turno) {
      var m = Diagnostico.Medir(1000);
      var con = Freno.ConVentana();
      var delante = BarraWindows.ProcesoDelante();
      var hecho = Hacer(Decidir(m, delante, Ocio, con, Sol.Actual.Cerrables, true), m);
      if (hecho != null) Apuntar(hecho);
      var cambios = Catalogo.AplicarNivel(2, false);
      var inicio = Arranque.Aligerar();
      var r = new Contestacion { Texto = (hecho ?? "No había nada de fondo que sobrara.") + (cambios.StartsWith("0 ") ? "" : "\n" + cambios) + (inicio == "" ? "" : "\n" + inicio) };
      if (inicio != "") r.Con("Ver qué se abre al encender", "hacer:inicio");
      var grandes = m.Procesos.Where(p => con.Contains(p.Item1) && p.Item3 > 300L << 20 && !Consejero.Propio(p.Item1) && p.Item1 != delante).OrderByDescending(p => p.Item3).Take(3).ToList();
      if (grandes.Count > 0) r.Texto += "\nLo que más memoria ocupa ahora: " + String.Join(", ", grandes.Select(p => Diagnostico.Quien(p.Item1) + " (" + Espacio.Tam(p.Item3) + ")")) + ". Son tuyos: dime si los cierro.";
      foreach (var p in grandes) r.Con("Cerrar " + Diagnostico.Quien(p.Item1), "hacer:cerrar|" + p.Item1);
      if (grandes.Any(p => Alternativas.De(p.Item1) != null)) r.Con("Ver programas más ligeros", "hacer:ligeros");
      return r;
    }
  }
  public static Contestacion Contar() {
    var l = Guardado.Leer<List<Hecho>>(Fichero).Where(h => h.Cuando > DateTime.Now.AddDays(-2)).Reverse().Take(6).ToList();
    var r = new Contestacion { Texto = l.Count == 0 ? "En los dos últimos días no ha hecho falta tocar nada." : "Esto es lo último que he hecho por mi cuenta:\n" + String.Join("\n", l.Select(h => "• " + h.Cuando.ToString("dddd H:mm", new System.Globalization.CultureInfo("es-ES")) + ": " + h.Texto)) };
    return r.Con("Optimizar ahora", "hacer:optimizar").Con("Elegir qué hace sola", "pagina:" + Ventana.PaginaDeSolo);
  }
  public static Contestacion Cerrable(string x, bool si) {
    var p = si ? Acciones.ConVentana(x) ?? x : Sol.Actual.Cerrables.FirstOrDefault(n => Lanzador.Coincide(n, x)) ?? x;
    if (si && (Consejero.Propio(p) || !Freno.Candidato(p, 0, 0, null))) return "Ese no lo cierro: Windows lo necesita.";
    Sol.Cambiar(a => { a.Cerrables.RemoveAll(n => n.Equals(p, StringComparison.OrdinalIgnoreCase)); if (si) a.Cerrables.Add(p); });
    return si ? "Vale: si falta memoria y llevas diez minutos sin usar " + p + ", lo cierro yo. Si tiene algo sin guardar, te preguntará." : "Vale, no cierro " + p + " por mi cuenta.";
  }
}
