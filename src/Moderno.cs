// Lo que Windows 10 y 11 ya traen y se usa desde aquí: leer texto de imágenes, abrir PDF, saber qué canción suena
// y pasar cualquier audio a WAV. Todo dentro del equipo. Si una versión de Windows no lo tiene, se dice y ya está.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Media.Imaging;
using Windows.Foundation;
using Windows.Data.Pdf;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Control;
using Windows.Media.MediaProperties;
using Windows.Media.Ocr;
using Windows.Media.Transcoding;
using Windows.Storage;
using Windows.Storage.Streams;

static class Moderno {
  static void Fin(IAsyncInfo o) {
    for (int i = 0; o.Status == AsyncStatus.Started; i++) { if (i > 24000) { o.Cancel(); throw new TimeoutException("Windows no contestó a tiempo."); } Thread.Sleep(5); }
    if (o.Status == AsyncStatus.Error) throw o.ErrorCode;
  }
  static T Ya<T>(IAsyncOperation<T> o) { Fin(o); return o.GetResults(); }

  // ---------- texto de una imagen ----------
  static OcrEngine Lector() {
    var es = new Language("es-ES");
    var l = OcrEngine.IsLanguageSupported(es) ? OcrEngine.TryCreateFromLanguage(es) : OcrEngine.TryCreateFromUserProfileLanguages();
    if (l == null) throw new InvalidOperationException("Windows no tiene instalado el lector de textos para tu idioma. Se añade en Configuración de Windows, Idioma.");
    return l;
  }
  static string Leer(IRandomAccessStream s) {
    var d = Ya(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(s));
    uint max = OcrEngine.MaxImageDimension, w = d.PixelWidth, h = d.PixelHeight;
    // La letra pequeña de pantalla se lee mucho mejor ampliada; lo enorme hay que encogerlo.
    double k = Math.Max(w, h) > max ? (double)max / Math.Max(w, h) : Math.Max(w, h) < 1300 ? 2 : 1;
    var t = new BitmapTransform { ScaledWidth = (uint)(w * k), ScaledHeight = (uint)(h * k), InterpolationMode = BitmapInterpolationMode.Cubic };
    var b = Ya(d.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, t, ExifOrientationMode.RespectExifOrientation, ColorManagementMode.DoNotColorManage));
    return String.Join("\n", Ya(Lector().RecognizeAsync(b)).Lines.Select(x => x.Text));
  }
  // Llamar fuera del hilo de la interfaz.
  public static string TextoDeImagen(string fichero) {
    using (var s = Ya(Ya(StorageFile.GetFileFromPathAsync(Path.GetFullPath(fichero))).OpenAsync(FileAccessMode.Read))) return Leer(s);
  }
  public static string TextoDeImagen(BitmapSource imagen) {
    var f = Entorno.Ruta("lectura-" + Guid.NewGuid().ToString("N") + ".png");
    try {
      using (var s = File.Create(f)) { var c = new PngBitmapEncoder(); c.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(imagen)); c.Save(s); }
      return TextoDeImagen(f);
    } finally { File.Delete(f); }
  }
  // Un PDF se dibuja y se lee como si fuera una foto: vale también para los escaneados.
  public static string TextoDePdf(string fichero, int paginas) {
    var pdf = Ya(PdfDocument.LoadFromFileAsync(Ya(StorageFile.GetFileFromPathAsync(Path.GetFullPath(fichero)))));
    var t = new StringBuilder();
    for (uint i = 0; i < Math.Min(pdf.PageCount, (uint)paginas); i++)
      using (var p = pdf.GetPage(i)) t.AppendLine(Leer(Pagina(p, 1800)));
    return t.ToString().Trim();
  }
  static InMemoryRandomAccessStream Pagina(PdfPage p, uint ancho) {
    var s = new InMemoryRandomAccessStream();
    Fin(p.RenderToStreamAsync(s, new PdfPageRenderOptions { DestinationWidth = ancho }));
    s.Seek(0);
    return s;
  }
  // La primera página, para verla sin abrir el documento.
  public static byte[] FotoDePdf(string fichero, out int paginas) {
    var pdf = Ya(PdfDocument.LoadFromFileAsync(Ya(StorageFile.GetFileFromPathAsync(Path.GetFullPath(fichero)))));
    paginas = (int)pdf.PageCount;
    using (var p = pdf.GetPage(0))
    using (var s = Pagina(p, 1000)) {
      var r = new DataReader(s.GetInputStreamAt(0));
      var o = r.LoadAsync((uint)s.Size);
      Fin(o);
      var b = new byte[(int)s.Size];
      r.ReadBytes(b);
      return b;
    }
  }

  // ---------- lo que suena ----------
  static GlobalSystemMediaTransportControlsSessionManager musica;
  // Título y artista de lo que está sonando; null si nada suena o Windows no lo dice.
  public static string Sonando() {
    if (musica == null) musica = Ya(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
    var s = musica.GetCurrentSession();
    if (s == null || s.GetPlaybackInfo().PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) return null;
    var d = Ya(s.TryGetMediaPropertiesAsync());
    if (String.IsNullOrWhiteSpace(d.Title)) return null;
    return d.Title.Trim() + (String.IsNullOrWhiteSpace(d.Artist) ? "" : " · " + d.Artist.Trim());
  }

  // ---------- audio ----------
  // 16 kHz y un canal: lo que piden los programas que entienden la voz. Vale también para sacar el sonido de un vídeo.
  public static void AWav(string de, string a) {
    var origen = Ya(StorageFile.GetFileFromPathAsync(Path.GetFullPath(de)));
    File.WriteAllBytes(a, new byte[0]);
    var destino = Ya(StorageFile.GetFileFromPathAsync(Path.GetFullPath(a)));
    var perfil = new MediaEncodingProfile { Container = new ContainerEncodingProperties { Subtype = "WAVE" }, Audio = AudioEncodingProperties.CreatePcm(16000, 1, 16) };
    var p = Ya(new MediaTranscoder().PrepareFileTranscodeAsync(origen, destino, perfil));
    if (!p.CanTranscode) throw new InvalidOperationException("Windows no sabe abrir este audio (" + p.FailureReason + ").");
    var o = p.TranscodeAsync();
    while (o.Status == AsyncStatus.Started) Thread.Sleep(50);
    if (o.Status == AsyncStatus.Error) throw o.ErrorCode;
  }
}
