// Temporizadores, alarmas, nota y teclas de música: lo comparten la islita, el panel lateral y la ayuda.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

sealed class Aviso {
  public string Texto = "";
  public DateTime Cuando;
}

static class Utiles {
  static string Fichero { get { return Entorno.Ruta("avisos.json"); } }
  static string FicheroNota { get { return Entorno.Ruta("nota.txt"); } }
  public static event Action Cambiado;   // para repintar listas abiertas

  public static List<Aviso> Avisos() { return Guardado.Leer<List<Aviso>>(Fichero); }
  static void Guardar(List<Aviso> l) {
    Guardado.Escribir(Fichero, l);
    if (Cambiado != null) Cambiado();
  }
  public static Aviso Poner(DateTime cuando, string texto) {
    var a = new Aviso { Cuando = cuando.ToUniversalTime(), Texto = texto };
    var l = Avisos();
    l.Add(a);
    Guardar(l.OrderBy(x => x.Cuando).ToList());
    return a;
  }
  public static void Quitar(Aviso a) { Guardar(Avisos().Where(x => x.Cuando != a.Cuando || x.Texto != a.Texto).ToList()); }
  // Los que ya tocan; salen de la lista para sonar una sola vez.
  public static List<Aviso> Vencidos(DateTime ahora) {
    if (!File.Exists(Fichero)) return new List<Aviso>();
    var l = Avisos();
    var ya = l.Where(a => a.Cuando.ToUniversalTime() <= ahora.ToUniversalTime()).ToList();
    if (ya.Count > 0) Guardar(l.Except(ya).ToList());
    return ya;
  }

  // Al hablar, los números llegan en letra: «cinco minutos», «a las siete y media».
  static readonly string[] Letras = ("cero|uno|dos|tres|cuatro|cinco|seis|siete|ocho|nueve|diez|once|doce|trece|catorce|quince|diecis[eé]is|diecisiete|dieciocho|diecinueve|veinte|veintiuno|veintid[oó]s|veintitr[eé]s|veinticuatro|" +
    "veinticinco|veintis[eé]is|veintisiete|veintiocho|veintinueve").Split('|');
  static readonly string[] Decenas = { "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };
  public static string EnCifras(string t) {
    t = Regex.Replace(t, @"\btres cuartos de hora\b", "45 minutos");
    t = Regex.Replace(t, @"\b(?:un )?cuarto de hora\b", "15 minutos");
    t = Regex.Replace(t, @"\ba la una\b", "a las 1");
    for (int i = 0; i < Letras.Length; i++) t = Regex.Replace(t, @"\b" + Letras[i] + @"\b", i.ToString());
    for (int i = 0; i < Decenas.Length; i++) t = Regex.Replace(t, @"\b" + Decenas[i] + @"(?: y (\d)\b)?", m => (30 + i * 10 + (m.Groups[1].Success ? int.Parse(m.Groups[1].Value) : 0)).ToString());
    t = Regex.Replace(t, @"(a las \d{1,2}) y media\b", "$1:30");
    t = Regex.Replace(t, @"(a las \d{1,2}) y cuarto\b", "$1:15");
    return Regex.Replace(t, @"(a las \d{1,2}) y (\d{1,2})\b", m => m.Groups[1].Value + ":" + m.Groups[2].Value.PadLeft(2, '0'));
  }
  // Lo que se escribe en su casilla: ahí sobra decir «temporizador». «20» son minutos.
  public static DateTime? EnCasilla(string texto, DateTime ahora) {
    texto = texto.Trim();
    var orden = Idioma.Orden("timer " + texto);   // «20 minutes», «7 pm»
    if (Regex.IsMatch(orden, "^(?:temporizador|alarma) ") && !Regex.IsMatch(texto, @"^\d{1,3}$")) return Entender(orden, ahora);
    if (Regex.IsMatch(texto, @"^\d{1,3}$")) texto += " minutos";
    return Entender(texto, ahora) ?? Entender((Regex.IsMatch(texto, @"^\d{1,2}[:.h]\d{2}$") ? "alarma " : "temporizador ") + texto, ahora);
  }

  // «temporizador 5 minutos», «avísame en 1 hora», «alarma a las 7:30». null si no es eso.
  public static DateTime? Entender(string texto, DateTime ahora) {
    var t = (texto ?? "").ToLowerInvariant();
    if (!Regex.IsMatch(t, "temporizador|alarma|av[ií]same|despi[eé]rtame|recu[eé]rdame|cuenta atr[aá]s")) return null;
    t = EnCifras(t);
    t = Regex.Replace(t, @"(\d+) horas y media", "$1,5 horas");
    t = Regex.Replace(t, @"\b(?:1 |una )?hora y media\b", "90 minutos");
    t = Regex.Replace(t, @"\bmedia hora\b", "30 minutos");
    t = Regex.Replace(t, @"\buna? (?=hora|minuto)", "1 ");
    var dentro = Regex.Match(t, @"(\d+(?:[.,]\d+)?)\s*(segundos?|seg|s\b|minutos?|min|m\b|horas?|h\b)");
    if (dentro.Success) {
      double n = double.Parse(dentro.Groups[1].Value.Replace(',', '.'), CultureInfo.InvariantCulture);
      var u = dentro.Groups[2].Value[0];
      var s = n * (u == 'h' ? 3600 : u == 's' ? 1 : 60);
      return s >= 1 && s <= 7 * 86400 ? ahora.AddSeconds(s) : (DateTime?)null;
    }
    var hora = Regex.Match(t, @"(?:a las?|alarma)\s*(\d{1,2})(?:[:.h](\d{2}))?");
    if (!hora.Success) return null;
    int h = int.Parse(hora.Groups[1].Value), m = hora.Groups[2].Success ? int.Parse(hora.Groups[2].Value) : 0;
    if (h < 12 && Regex.IsMatch(t, @"de la (?:tarde|noche)")) h += 12;
    if (h > 23 || m > 59) return null;
    var cuando = ahora.Date.AddHours(h).AddMinutes(m);
    return cuando > ahora ? cuando : cuando.AddDays(1);
  }
  public static string Falta(Aviso a) {
    var f = a.Cuando.ToUniversalTime() - DateTime.UtcNow;
    if (f.TotalHours >= 1) return "a las " + a.Cuando.ToLocalTime().ToString("HH:mm");
    return (int)Math.Max(0, f.TotalMinutes) + ":" + Math.Max(0, f.Seconds).ToString("00");
  }

  public static string Nota() { return File.Exists(FicheroNota) ? File.ReadAllText(FicheroNota) : ""; }
  public static void GuardarNota(string s) { File.WriteAllText(FicheroNota, s); }
  public static void Apuntar(string linea) { var n = Nota(); GuardarNota((n.Length == 0 ? "" : n.TrimEnd() + "\r\n") + linea); }

  [DllImport("user32.dll")] static extern void keybd_event(byte tecla, byte scan, uint banderas, UIntPtr extra);
  static void Tecla(byte t) { keybd_event(t, 0, 0, UIntPtr.Zero); keybd_event(t, 0, 2, UIntPtr.Zero); }
  // Las teclas de música de cualquier teclado: valen para Spotify, el navegador y el reproductor.
  public static void Reproducir() { Tecla(0xB3); }
  public static void Siguiente() { Tecla(0xB0); }
  public static void Anterior() { Tecla(0xB1); }
}
