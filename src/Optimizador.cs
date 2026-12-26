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
  public sealed class Paso { public char Que; public string Nombre; }   // C: cerrar un sobrante · P: pedir que se cierre · M: recoger memoria · F: frenar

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
  static string acaparaba;
  static bool frenando, andando;

  // Qué toca hacer con esta medida. «ocio» son los minutos que lleva un programa sin estar delante.
  public static List<Paso> Decidir(Muestra m, string delante, Func<string, double> ocio, ICollection<string> conVentana, ICollection<string> cerrables, string acaparaba, bool pedido) {
    var r = new List<Paso>();
    var libre = m.RamTotal == 0 ? 1 : (double)m.RamLibre / m.RamTotal;
    var otros = m.Procesos.Where(p => !p.Item1.Equals(delante, StringComparison.OrdinalIgnoreCase) && !Consejero.Propio(p.Item1) && Freno.Candidato(p.Item1, 0, 0, null)).ToList();
    if (pedido || libre < 0.2) {
      r.AddRange(otros.Where(p => Sobrantes.Contains(p.Item1) && !conVentana.Contains(p.Item1)).Select(p => new Paso { Que = 'C', Nombre = p.Item1 }));
      r.AddRange(otros.Where(p => cerrables.Contains(p.Item1, StringComparer.OrdinalIgnoreCase) && ocio(p.Item1) >= 10).Select(p => new Paso { Que = conVentana.Contains(p.Item1) ? 'P' : 'C', Nombre = p.Item1 }));
      r.AddRange(otros.Where(p => p.Item3 > 100L << 20 && p.Item2 < 5 && (pedido || ocio(p.Item1) >= 5) && !r.Any(x => x.Nombre == p.Item1)).Select(p => new Paso { Que = 'M', Nombre = p.Item1 }));
    }
    var fuerte = Acapara(m, delante);
    if (fuerte != null && fuerte == acaparaba) r.Add(new Paso { Que = 'F', Nombre = fuerte });
    return r;
  }
  // El que más procesador gasta sin estar delante, si de verdad está estorbando.
  public static string Acapara(Muestra m, string delante) {
    return m.Cpu < 70 ? null : m.Procesos.Where(p => p.Item2 > 25 && !p.Item1.Equals(delante, StringComparison.OrdinalIgnoreCase) && !Consejero.Propio(p.Item1) && Freno.Candidato(p.Item1, 0, 0, null)).OrderByDescending(p => p.Item2).Select(p => p.Item1).FirstOrDefault();
  }

  // Cada medio minuto. Fuera del hilo de la interfaz: mirar los procesos tarda.
  public static void Latir(Ventana v) {
    if (!v.Pref.Instalado || andando) return;
    if (!v.Pref.Optimizar || Gaming.Activo) { if (frenando && !Gaming.Activo) { Freno.Soltar(); frenando = false; } return; }
    andando = true;
    var delante = BarraWindows.ProcesoDelante();
    Task.Run(() => {
      try {
        lock (turno) {
          bool primera = monitor == null;
          if (primera) { Freno.Soltar(); monitor = new Monitor(); }   // por si la última vez se cortó la luz con algo frenado
          var m = monitor.Leer(true);
          if (delante != null) usado[delante] = DateTime.Now;
          if (primera) return;
          if (frenando && (m.Cpu < 50 || delante != null)) { if (m.Cpu < 50) { Freno.Soltar(); frenando = false; } else Freno.Soltar(delante); }
          var pasos = Decidir(m, delante, Ocio, Freno.ConVentana(), Sol.Actual.Cerrables, acaparaba, false);
          acaparaba = Acapara(m, delante);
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
    var cerrados = new List<string>(); var pedidos = new List<string>(); var frenados = new List<string>();
    int recogidos = 0, mia;
    using (var yo = Process.GetCurrentProcess()) mia = yo.SessionId;
    foreach (var x in pasos) {
      DateTime t;
      if (x.Que == 'P' && pedido.TryGetValue(x.Nombre, out t) && (DateTime.Now - t).TotalMinutes < 30) continue;   // ya ha preguntado si se guarda: no se insiste
      if (x.Que == 'F') { if (Freno.Frenar(null, p => p.ProcessName == x.Nombre) > 0) { frenados.Add(x.Nombre); frenando = true; } continue; }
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
    if (cerrados.Count + pedidos.Count + frenados.Count + recogidos == 0) return null;
    var partes = new List<string>();
    if (cerrados.Count > 0) partes.Add("he cerrado " + Lista(cerrados) + ", que estaba de fondo sin usarse");
    if (pedidos.Count > 0) partes.Add("he pedido que se cierre " + Lista(pedidos) + ", como me dijiste");
    if (frenados.Count > 0) partes.Add("he puesto a " + Lista(frenados) + " a esperar su turno, porque acaparaba el procesador");
    if (recogidos > 0) partes.Add("he recogido la memoria que no estaban usando los programas de fondo");
    var texto = Sol.Mayuscula(String.Join("; ", partes)) + ".";
    if (cerrados.Count + pedidos.Count + recogidos > 0) {
      System.Threading.Thread.Sleep(1500);
      var ganado = Diagnostico.Medir(100).RamLibre - antes.RamLibre;
      if (ganado > 50L << 20) texto += " Hay " + Espacio.Tam(ganado) + " más de memoria libre.";
    }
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
      var hecho = Hacer(Decidir(m, delante, Ocio, con, Sol.Actual.Cerrables, null, true), m);
      if (hecho != null) Apuntar(hecho);
      var cambios = Catalogo.AplicarNivel(2, false);
      Nucleo.Aplicar("limpieza", "Programas de inicio sin espera", Arranque.SinEspera());
      var r = new Contestacion { Texto = (hecho ?? "No había nada de fondo que sobrara.") + (cambios.StartsWith("0 ") ? "" : "\n" + cambios) };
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
