// El instalador de un solo archivo: lleva un .zip pegado al final, lo descomprime y abre el asistente de Horizonte.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

[assembly: AssemblyTitle("Instalador de Horizon PC")]
[assembly: AssemblyProduct("Horizon PC")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

static class Preparar {
  static readonly string Destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Horizonte\paquete");

  static string T(string es, string en) { return System.Text.RegularExpressions.Regex.IsMatch(System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, "^(es|ca|gl|eu)$") ? es : en; }

  static void Limpiar() {
    // El antivirus puede tener algo abierto un momento.
    for (int i = 0; i < 20 && Directory.Exists(Destino); i++)
      try { Directory.Delete(Destino, true); } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); }
  }
  static void Descomprimir(string yo, BackgroundWorker aviso) {
    Limpiar();
    ZipArchive zip;
    try { zip = new ZipArchive(File.OpenRead(yo), ZipArchiveMode.Read); }
    catch (InvalidDataException) { throw new InvalidDataException(T("Este archivo está incompleto. Vuelve a descargarlo.", "This file is incomplete. Download it again.")); }
    using (zip) {
      long total = zip.Entries.Sum(e => e.Length), van = 0;
      if (new DriveInfo(Path.GetPathRoot(Destino)).AvailableFreeSpace < total + (1L << 29))
        throw new IOException(T("Hace falta más sitio en el disco: ", "More disk space is needed: ") + (total + (1L << 29) >> 20) + T(" MB libres.", " MB free."));
      var trozo = new byte[1 << 20];
      foreach (var e in zip.Entries) {
        var f = Path.GetFullPath(Path.Combine(Destino, e.FullName));
        if (!f.StartsWith(Destino + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(T("El archivo está dañado.", "The file is damaged."));
        Directory.CreateDirectory(Path.GetDirectoryName(f));
        using (var de = e.Open()) using (var a = File.Create(f))
          for (int n; (n = de.Read(trozo, 0, trozo.Length)) > 0; van += n) { a.Write(trozo, 0, n); aviso.ReportProgress((int)(100 * van / total)); }
      }
    }
  }

  // Solo librerías de Windows: en Descargas puede haber una falsa esperando al lado.
  [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint donde);

  [STAThread]
  static int Main() {
    SetDefaultDllDirectories(0x800);
    bool primero;
    using (new Mutex(true, "Local\\HorizontePreparar", out primero)) {
      if (!primero) return 0;
      Exception fallo = null;
      var barra = new ProgressBar { Height = 6, Margin = new Thickness(0, 14, 0, 0), BorderThickness = new Thickness(0) };
      var todo = new StackPanel { Margin = new Thickness(28, 22, 28, 26) };
      todo.Children.Add(new TextBlock { Text = T("Preparando Horizon PC…", "Preparing Horizon PC…"), FontSize = 18, FontWeight = FontWeights.SemiBold });
      todo.Children.Add(new TextBlock { Text = T("Todo va dentro de este archivo: no hace falta internet.", "Everything is inside this file: no internet needed."), Margin = new Thickness(0, 6, 0, 0), Opacity = 0.75 });
      todo.Children.Add(barra);
      var w = new Window { Title = "Horizon PC", Content = todo, Width = 420, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize,
        WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 13.5 };
      var trabajo = new BackgroundWorker { WorkerReportsProgress = true };
      trabajo.DoWork += (s, e) => Descomprimir(Assembly.GetExecutingAssembly().Location, trabajo);
      trabajo.ProgressChanged += (s, e) => barra.Value = e.ProgressPercentage;
      bool acabado = false;
      trabajo.RunWorkerCompleted += (s, e) => { fallo = e.Error; acabado = true; w.Close(); };
      w.Closing += (s, e) => e.Cancel = !acabado;   // son segundos: cerrarla a medias dejaría restos
      w.Loaded += (s, e) => trabajo.RunWorkerAsync();
      w.ShowDialog();
      try {
        if (fallo != null) { MessageBox.Show(fallo.Message, "Horizon PC"); return 1; }
        var orden = new ProcessStartInfo(Path.Combine(Destino, "Horizonte.exe"), "--instalar") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        orden.EnvironmentVariables["HORIZONTE_PAQUETE"] = Destino + "\\";
        using (var p = Process.Start(orden)) { p.WaitForExit(); return p.ExitCode; }
      } finally { Limpiar(); }
    }
  }
}
