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

[assembly: AssemblyTitle("Instalador de Horizonte")]
[assembly: AssemblyProduct("Horizonte")]
[assembly: AssemblyVersion("1.0.12.0")]
[assembly: AssemblyFileVersion("1.0.12.0")]

static class Preparar {
  static readonly string Destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Horizonte\paquete");

  static void Limpiar() {
    // El antivirus puede tener algo abierto un momento.
    for (int i = 0; i < 20 && Directory.Exists(Destino); i++)
      try { Directory.Delete(Destino, true); } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); }
  }
  static void Descomprimir(string yo, BackgroundWorker aviso) {
    Limpiar();
    ZipArchive zip;
    try { zip = new ZipArchive(File.OpenRead(yo), ZipArchiveMode.Read); }
    catch (InvalidDataException) { throw new InvalidDataException("Este archivo está incompleto. Vuelve a descargarlo."); }
    using (zip) {
      long total = zip.Entries.Sum(e => e.Length), van = 0;
      if (new DriveInfo(Path.GetPathRoot(Destino)).AvailableFreeSpace < total + (1L << 29))
        throw new IOException("Hace falta más sitio en el disco: " + (total + (1L << 29) >> 20) + " MB libres.");
      var trozo = new byte[1 << 20];
      foreach (var e in zip.Entries) {
        var f = Path.GetFullPath(Path.Combine(Destino, e.FullName));
        if (!f.StartsWith(Destino + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("El archivo está dañado.");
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
      todo.Children.Add(new TextBlock { Text = "Preparando Horizonte…", FontSize = 18, FontWeight = FontWeights.SemiBold });
      todo.Children.Add(new TextBlock { Text = "Todo va dentro de este archivo: no hace falta internet.", Margin = new Thickness(0, 6, 0, 0), Opacity = 0.75 });
      todo.Children.Add(barra);
      var w = new Window { Title = "Horizonte", Content = todo, Width = 420, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.CanMinimize,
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
        if (fallo != null) { MessageBox.Show(fallo.Message, "Horizonte"); return 1; }
        var orden = new ProcessStartInfo(Path.Combine(Destino, "Horizonte.exe"), "--instalar") { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() };
        orden.EnvironmentVariables["HORIZONTE_PAQUETE"] = Destino + "\\";
        using (var p = Process.Start(orden)) { p.WaitForExit(); return p.ExitCode; }
      } finally { Limpiar(); }
    }
  }
}
