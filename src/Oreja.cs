// El oído de verdad: Whisper, dentro del equipo. Windows avisa de cuándo se empieza y se acaba de hablar; esto lo pasa a texto.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

static class Oreja {
  const string UrlMotor = "https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip";
  const string HuellaMotor = "ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b";
  const string UrlModelo = "https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-small-q5_1.bin";
  const string HuellaModelo = "ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb";
  static readonly bool Prueba = Environment.GetEnvironmentVariable("HORIZONTE_PRUEBAS") == "1";
  static string Carpeta { get { return Environment.GetEnvironmentVariable("HORIZONTE_OIDO") ?? Entorno.Ruta("oido"); } }
  static string Modelo { get { return Path.Combine(Carpeta, "modelo.bin"); } }
  public static bool Lista { get { return File.Exists(Modelo); } }   // el modelo es lo último que se guarda

  static readonly object turno = new object();
  public static void Bajar() {
    lock (turno) {
      if (Lista) return;
      if (IA.DiscoGB() < 1) throw new IOException("No hay espacio en disco suficiente.");
      Directory.CreateDirectory(Carpeta);
      var zip = Path.Combine(Carpeta, "motor.zip");
      var parte = Modelo + ".part";
      try {
        Motor.Traer(UrlMotor, zip, HuellaMotor);
        using (var z = ZipFile.OpenRead(zip))
          foreach (var e in z.Entries.Where(e => Regex.IsMatch(e.Name, @"^(whisper-cli\.exe|whisper\.dll|ggml(-base|-cpu-\w+)?\.dll)$"))) e.ExtractToFile(Path.Combine(Carpeta, e.Name), true);
        Motor.Traer(UrlModelo, parte, HuellaModelo);
        File.Move(parte, Modelo);
      } finally { File.Delete(zip); File.Delete(parte); }
      Registro.Anotar("Reconocimiento de voz nuevo, listo.");
    }
  }
  static DateTime proxima;
  // La primera vez que se usa la voz. Mientras llega, se sigue con el de Windows.
  public static void Pedir() {
    if (Prueba || Lista || DateTime.Now < proxima) return;
    proxima = DateTime.Now.AddHours(1);
    Notita.Decir("Estoy descargando un oído mejor para entenderte (200 MB). Solo es esta vez.");
    Task.Run(() => { try { Bajar(); } catch (Exception ex) { Registro.Anotar("Descargar el oído: " + ex.Message); } });
  }

  // Unas frases de ejemplo le dicen de qué se suele hablar aquí: así «Pon» no acaba siendo «Con». Mezcla órdenes y preguntas: solo con órdenes, oía mal las preguntas.
  static string Ejemplos { get { return Idioma.Ingles ? "Set a timer, open Spotify and close Discord. Who won the match yesterday? Why is the sky blue? Turn on dark mode." :
    "Pon un temporizador, abre Spotify y cierra Discord. ¿Quién ganó el partido de ayer? ¿Por qué el cielo es azul? Quita la islita."; } }
  // null si no se ha dicho nada que se entienda.
  public static string Escribir(byte[] wav, double segundos) {
    var f = Entorno.Ruta("voz-" + Guid.NewGuid().ToString("N") + ".wav");
    try {
      File.WriteAllBytes(f, wav);
      var i = new ProcessStartInfo(Path.Combine(Carpeta, "whisper-cli.exe"), "-m \"" + Modelo + "\" -f \"" + f + "\" -l " + Idioma.Codigo + " -t " + IA.Hilos(Environment.ProcessorCount) +
        " -nt -np -sns -ac " + (segundos > 18 ? 1500 : 1000) + " --prompt \"" + Ejemplos + "\"") {   // 1000 son 20 segundos: escuchar menos rato tarda menos, y por debajo de eso se equivoca más
        UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
      using (var p = Process.Start(i)) {
        p.ErrorDataReceived += (s, e) => { }; p.BeginErrorReadLine();
        var texto = p.StandardOutput.ReadToEndAsync();
        if (!p.WaitForExit(40000)) { p.Kill(); throw new InvalidOperationException("Ha tardado demasiado."); }
        if (p.ExitCode != 0) throw new InvalidOperationException("Ha terminado con código " + p.ExitCode + ".");
        return Limpio(texto.Result);
      }
    } finally { File.Delete(f); }   // lo dicho no se guarda
  }
  // Con ruido y sin voz, Whisper se inventa rótulos de vídeo: eso no lo ha dicho nadie.
  public static string Limpio(string t) {
    t = Regex.Replace(Regex.Replace(t ?? "", @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*|♪|\uFFFD", " "), @"\s+", " ").Trim(' ', '-');
    return !t.Any(Char.IsLetterOrDigit) || Regex.IsMatch(t, @"amara\.org|^subt[ií]tulos|gracias por ver|thanks for watching", RegexOptions.IgnoreCase) ? null : Orden(t);
  }
  // «Tierra Discord» es «Cierra Discord»; solo se cambia si así pasa a ser una orden conocida.
  static string Orden(string t) {
    var c = Regex.Replace(t, @"^\W*Tierra ", "Cierra ", RegexOptions.IgnoreCase);
    Func<string, bool> clara = x => Cerebro.Partes(x.TrimEnd('.')).All(p => Ordenes.Rapida(p) || Acciones.Exacta(p) != null);
    return c != t && !clara(t) && clara(c) ? c : t;
  }
}
