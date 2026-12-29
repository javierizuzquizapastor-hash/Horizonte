// Pruebas de la caja de utilidades. Todo con carpetas y datos inventados: no toca nada de la persona ni de Windows.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

static partial class Pruebas {
  static string Falsa(string nombre) {
    var d = Entorno.Ruta(nombre);
    if (Directory.Exists(d)) Directory.Delete(d, true);
    Directory.CreateDirectory(d);
    return d;
  }
  static string Crear(string d, string nombre, int bytes, byte relleno = 1, int diasAtras = 1) {
    var f = Path.Combine(d, nombre);
    Directory.CreateDirectory(Path.GetDirectoryName(f));
    File.WriteAllBytes(f, Enumerable.Repeat(relleno, bytes).ToArray());
    File.SetLastWriteTime(f, DateTime.Now.AddDays(-diasAtras));
    return f;
  }

  // Cada utilidad en su ventana, el buscador contra las páginas de verdad y los paneles nuevos.
  static async System.Threading.Tasks.Task CapturarCaja(Ventana v, Preferencias pref, string carpeta) {
    if (carpeta.EndsWith("utiles", StringComparison.Ordinal)) { await CapturarUtiles(v, carpeta); return; }
    var faltan = new List<string>();
    foreach (var p in Buscador.Obligados()) { if (v.Actual != p.Pagina) { v.Ir(p.Pagina); v.UpdateLayout(); await System.Threading.Tasks.Task.Delay(60); } if (v.Encontrar(p.Titulo) == null) faltan.Add(p.Donde + ": " + p.Titulo); }
    Comprobar(faltan.Count == 0, "Todo lo que ofrece el buscador existe en su página " + String.Join(" | ", faltan));
    v.Ir(9);
    v.Buscar_.Text = "raton";
    await System.Threading.Tasks.Task.Delay(300);
    Foto(v, Path.Combine(carpeta, "buscar.png"), ((FrameworkElement)v.Content).ActualWidth, ((FrameworkElement)v.Content).ActualHeight, 1);
    v.Buscar_.Clear();
    await CapturarOtras(v, pref, carpeta);
  }
  static async System.Threading.Tasks.Task CapturarUtiles(Ventana v, string carpeta) {
    var fallan = new List<string>();
    foreach (var u in Caja.Todas.Where(u => u.Hacer == null)) {
      var w = new VentanaUtil(u, v) { ShowInTaskbar = false };
      w.Show();
      await System.Threading.Tasks.Task.Delay(u.Ancha ? 700 : 350);
      Foto(w, Path.Combine(carpeta, "util-" + u.Id + ".png"), w.ActualWidth, w.ActualHeight, 1);
      if (w.Cuerpo.Children.Count == 0 || w.ActualHeight < 80) fallan.Add(u.Nombre);
      var mudos = Arbol(w).OfType<System.Windows.Controls.Button>().Count(b => b.Content is string && !TieneAccion(b));
      if (mudos > 0) fallan.Add(u.Nombre + " (" + mudos + " botones sin acción)");
      w.Close();
    }
    Comprobar(fallan.Count == 0, "Todas las utilidades se abren con algo dentro " + String.Join(", ", fallan));
  }
  static async System.Threading.Tasks.Task CapturarOtras(Ventana v, Preferencias pref, string carpeta) {
    var otras = new Window[] { new VentanaChuleta(v), new VentanaJugar(v), new VentanaSofa(v), new Previa(typeof(Pruebas).Assembly.Location) };
    foreach (var w in otras) {
      w.Show();
      await System.Threading.Tasks.Task.Delay(700);
      Foto(w, Path.Combine(carpeta, "ventana-" + w.GetType().Name + ".png"), w.ActualWidth, w.ActualHeight, 1);
      w.Close();
    }
    pref.Sencillo = true;
    v.GetType().GetMethod("Menu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(v, null);
    v.Ir(9); await System.Threading.Tasks.Task.Delay(400);
    Foto(v, Path.Combine(carpeta, "sencillo.png"), ((FrameworkElement)v.Content).ActualWidth, ((FrameworkElement)v.Content).ActualHeight, 1);
    pref.Sencillo = false;
    pref.Basica = true;
    foreach (var n in new[] { 9, 13, 7 }) {
      v.Rehacer(); v.Ir(n); await System.Threading.Tasks.Task.Delay(400);
      Foto(v, Path.Combine(carpeta, "basica-" + n + ".png"), ((FrameworkElement)v.Content).ActualWidth, ((FrameworkElement)v.Content).ActualHeight, 1);
    }
    pref.Basica = false; v.Rehacer();
    var pasos = new VentanaUtil(Caja.De("primeros"), v) { ShowInTaskbar = false };
    pasos.Show();
    for (int i = 0; i < 5; i++) {
      Caja.Paso(pasos.Cuerpo, v, i);
      await System.Threading.Tasks.Task.Delay(120);
      Foto(pasos, Path.Combine(carpeta, "paso-" + i + ".png"), pasos.ActualWidth, pasos.ActualHeight, 1);
    }
    pasos.Close();
    var f = new Figura(160); f.Dormir(true);
    var w2 = new Window { Content = f, Width = 200, Height = 220, Background = System.Windows.Media.Brushes.DimGray, ShowInTaskbar = false };
    w2.Show();
    await System.Threading.Tasks.Task.Delay(700);
    Foto(w2, Path.Combine(carpeta, "dormida.png"), 180, 180, 1);
    w2.Close();
  }
  // Lector mínimo, hecho aparte del que escribe: deshace la máscara, recorre en zigzag y junta los bloques.
  static string LeerQr(bool[,] m) {
    int l = m.GetLength(0), v = (l - 17) / 4;
    int[] datos = { 19, 34, 55, 80, 108, 136 };
    int fo = 0;
    foreach (var p in new[] { new[] { 8, 0 }, new[] { 8, 1 }, new[] { 8, 2 }, new[] { 8, 3 }, new[] { 8, 4 }, new[] { 8, 5 }, new[] { 8, 7 }, new[] { 8, 8 }, new[] { 7, 8 }, new[] { 5, 8 }, new[] { 4, 8 }, new[] { 3, 8 }, new[] { 2, 8 }, new[] { 1, 8 }, new[] { 0, 8 } }) fo = fo << 1 | (m[p[0], p[1]] ? 1 : 0);
    int mascara = (fo ^ 0x5412) >> 10 & 7;
    if ((fo ^ 0x5412) >> 13 != 1 || !m[l - 8, 8]) return "formato mal";
    Func<int, int, bool> tapa = (f, c) => {
      if (f < 9 && c < 9 || f < 9 && c >= l - 8 || f >= l - 8 && c < 9 || f == 6 || c == 6) return true;
      return v > 1 && f >= l - 9 && f <= l - 5 && c >= l - 9 && c <= l - 5;
    };
    Func<int, int, bool> giro = (f, c) => { int a = f * c;
      return new[] { (f + c) % 2, f % 2, c % 3, (f + c) % 3, (f / 2 + c / 3) % 2, a % 2 + a % 3, (a % 2 + a % 3) % 2, ((f + c) % 2 + a % 3) % 2 }[mascara] == 0; };
    var bits = new List<int>();
    for (int c = l - 1, vuelta = 0; c > 0; c -= 2, vuelta++) {
      if (c == 6) c--;
      for (int i = 0; i < l; i++) foreach (var x in new[] { c, c - 1 }) { int f = vuelta % 2 == 0 ? l - 1 - i : i; if (!tapa(f, x)) bits.Add(m[f, x] != giro(f, x) ? 1 : 0); }
    }
    var b = Enumerable.Range(0, datos[v - 1]).Select(i => (byte)Enumerable.Range(0, 8).Aggregate(0, (a, j) => a << 1 | bits[i * 8 + j])).ToArray();
    if (v == 6) b = Enumerable.Range(0, 68).Select(i => b[i * 2]).Concat(Enumerable.Range(0, 68).Select(i => b[i * 2 + 1])).ToArray();
    int largo = (b[0] & 15) << 4 | b[1] >> 4;
    return b[0] >> 4 != 4 ? "modo mal" : System.Text.Encoding.UTF8.GetString(Enumerable.Range(0, largo).Select(i => (byte)(b[i + 1] << 4 | b[i + 2] >> 4)).ToArray());
  }

  static void ProbarCaja() {
    // ---------- atajos ----------
    var k = Atajos.Leer("Ctrl+Alt+K");
    Comprobar(k != null && k[0] == 3 && k[1] == 'K' && Atajos.Leer("K") == null && Atajos.Leer("Mayús+K") == null && Atajos.Leer("Ctrl+") == null && Atajos.Leer("") == null, "Un atajo se entiende y una tecla suelta no vale");
    Comprobar(Atajos.Escribir(ModifierKeys.Control | ModifierKeys.Alt, Key.Left) == "Ctrl+Alt+Izquierda" && Atajos.Escribir(ModifierKeys.None, Key.A) == null && Atajos.Escribir(ModifierKeys.Control, Key.F5) == "Ctrl+F5", "Las teclas pulsadas se escriben como atajo");
    var series = Atajos.Todos.Where(a => a.Serie.Length > 0).ToList();
    Comprobar(series.Select(a => a.Serie).Distinct().Count() == series.Count && series.All(a => Atajos.Leer(a.Serie) != null) && Atajos.Todos.Select(a => a.Id).Distinct().Count() == Atajos.Todos.Length, "Los " + series.Count + " atajos de serie valen y no se repiten");

    // ---------- catálogo ----------
    Comprobar(Caja.Todas.Select(u => u.Id).Distinct().Count() == Caja.Todas.Length && Caja.Todas.All(u => Caja.Grupos.Contains(u.Grupo) && u.Para.Length > 0 && u.Glifo.Length == 1), "Las " + Caja.Todas.Length + " utilidades tienen nombre, grupo y explicación");
    Comprobar(Caja.Buscar("traductor").Id == "traductor" && Caja.Buscar("duplicados").Id == "repetidos" && Caja.Buscar("xyzw") == null, "Las utilidades se encuentran por su nombre o por otras palabras");

    // ---------- medidas ----------
    Comprobar(Medidas.Entender("5 millas a km") == "5 millas = 8,0467 kilómetros", "Cinco millas a kilómetros: " + Medidas.Entender("5 millas a km"));
    Comprobar(Math.Abs(Medidas.Pasar(100, "grados Celsius", "grados Fahrenheit").Value - 212) < 1e-9 && Math.Abs(Medidas.Pasar(0, "kelvin", "grados Celsius").Value + 273.15) < 1e-9 && Medidas.Pasar(1, "litros", "metros") == null, "La temperatura se convierte bien y no se mezclan litros con metros");
    Comprobar(Medidas.Entender("cuánto son 30 grados en fahrenheit") == "30 grados Celsius = 86 grados Fahrenheit" && Medidas.Entender("abre 5 cosas a la vez") == null, "Las medidas se entienden con palabras normales");
    Comprobar(Medidas.Entender("1.500 metros a km") == "1.500 metros = 1,5 kilómetros" && Medidas.Entender("0.5 km a metros") == "0,5 kilómetros = 500 metros" && Medidas.Entender("1.2.3 km a metros") == null && double.Parse(VentanaLanzador.Calcular("1.500+0,5")) == 1500.5 && double.Parse(VentanaLanzador.Calcular("2.5*2")) == 5, "Mil quinientos se puede escribir con su punto");

    // ---------- textos ----------
    var largo = String.Join(" ", Enumerable.Range(0, 400).Select(i => "Frase número " + i + "."));
    var trozos = Textos.Trozos(largo, 700);
    Comprobar(trozos.All(t => t.Length <= 700) && String.Concat(trozos).Replace(" ", "").Replace("\n", "") == largo.Replace(" ", ""), "Un texto largo se parte sin perder nada");
    Comprobar(Textos.Estafa("URGENTE: su cuenta bancaria será bloqueada en 24 horas. Verifique sus datos en http://bit.ly/x1").Count >= 2 && Textos.Estafa("Hola, ¿quedamos mañana a las cinco en casa de Ana?").Count == 0, "Reconoce un mensaje de estafa y no acusa a uno normal");
    var d = Falsa("caja-textos");
    File.WriteAllText(Path.Combine(d, "a.html"), "<html><style>x{}</style><body><p>Hola &amp; adiós</p><script>malo()</script></body></html>");
    var html = Textos.DeArchivo(Path.Combine(d, "a.html"));
    Comprobar(html.Contains("Hola & adiós") && !html.Contains("malo") && !html.Contains("<"), "De una página web se saca solo el texto");
    using (var z = System.IO.Compression.ZipFile.Open(Path.Combine(d, "b.docx"), System.IO.Compression.ZipArchiveMode.Create))
    using (var w = new StreamWriter(z.CreateEntry("word/document.xml").Open())) w.Write("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>Primera línea</w:t></w:r></w:p><w:p><w:r><w:t>Segunda</w:t></w:r></w:p></w:body></w:document>");
    var docx = Textos.DeArchivo(Path.Combine(d, "b.docx"));
    Comprobar(docx.Contains("Primera línea") && docx.Contains("Segunda"), "Lee un documento de Word");
    using (var mapa = new System.Drawing.Bitmap(700, 120)) {
      using (var g = System.Drawing.Graphics.FromImage(mapa)) { g.Clear(System.Drawing.Color.White); g.DrawString("Horizon PC lee imágenes 2026", new System.Drawing.Font("Segoe UI", 30), System.Drawing.Brushes.Black, 10, 25); }
      mapa.Save(Path.Combine(d, "c.png"), System.Drawing.Imaging.ImageFormat.Png);
    }
    var leido = Textos.DeArchivo(Path.Combine(d, "c.png"));
    Comprobar(leido.Contains("Horizon") && leido.Contains("2026"), "Lee el texto de una imagen: " + leido);

    // ---------- archivos ----------
    d = Falsa("caja-archivos");
    string a1 = Crear(d, @"uno\a.bin", 2 << 20, 7), a2 = Crear(d, @"dos\b.bin", 2 << 20, 7), a3 = Crear(d, "c.bin", 2 << 20, 8);
    Crear(d, "pequeno1.bin", 100, 7); Crear(d, "pequeno2.bin", 100, 7);
    var rep = Archivos.Repetidos(d);
    Comprobar(rep.Count == 1 && rep[0].Count == 2 && rep[0].All(f => f.Name == "a.bin" || f.Name == "b.bin"), "Encuentra los dos archivos iguales y no confunde uno distinto del mismo tamaño");
    var rect = new List<Archivos.Trozo> { new Archivos.Trozo { Bytes = 60 }, new Archivos.Trozo { Bytes = 30 }, new Archivos.Trozo { Bytes = 10 } };
    Archivos.Repartir(rect, new Rect(0, 0, 200, 100));
    Comprobar(Math.Abs(rect.Sum(t => t.Sitio.Width * t.Sitio.Height) - 20000) < 1 && Math.Abs(rect[0].Sitio.Width * rect[0].Sitio.Height - 12000) < 1 && rect.All(t => t.Sitio.Left >= -0.01 && t.Sitio.Right <= 200.01 && t.Sitio.Bottom <= 100.01), "El mapa del disco reparte el sitio según lo que ocupa cada cosa");
    d = Falsa("caja-ordenar");
    Crear(d, "foto.jpg", 10); Crear(d, "carta.pdf", 10); Crear(d, "raro.zzz", 10); File.WriteAllText(Path.Combine(d, "recien.png"), "x"); Crear(d, @"Fotos\foto.jpg", 20);
    int movidos = Archivos.Mover("prueba", Archivos.Plan(d));
    bool bien = movidos == 2 && File.Exists(Path.Combine(d, @"Fotos\foto (2).jpg")) && File.Exists(Path.Combine(d, @"Documentos\carta.pdf")) && File.Exists(Path.Combine(d, "raro.zzz")) && File.Exists(Path.Combine(d, "recien.png")) && new FileInfo(Path.Combine(d, @"Fotos\foto.jpg")).Length == 20;
    Archivos.Deshacer();
    Comprobar(bien && File.Exists(Path.Combine(d, "foto.jpg")) && File.Exists(Path.Combine(d, "carta.pdf")) && !Directory.Exists(Path.Combine(d, "Documentos")), "Ordena por tipos sin pisar nada, respeta lo desconocido y lo recién bajado, y se deshace entero");
    var nombres = new List<string> { Path.Combine(d, "foto.jpg"), Path.Combine(d, "carta.pdf") };
    var plan = Archivos.Nombres(nombres, "", "", "Viaje {n}");
    bool choque = false;
    try { Archivos.Nombres(nombres.Concat(new[] { Path.Combine(d, "recien.png") }).ToList(), "", "", "raro"); Archivos.Nombres(new List<string> { Path.Combine(d, "recien.png"), Path.Combine(d, "otro.png") }, "recien", "otro", ""); } catch (InvalidOperationException) { choque = true; }
    Comprobar(Path.GetFileName(plan[0][1]) == "Viaje 01.jpg" && Path.GetFileName(plan[1][1]) == "Viaje 02.pdf" && choque, "Cambia muchos nombres numerándolos y se niega si quedarían dos iguales");
    d = Falsa("caja-nombres");
    Func<string, string> en = x => Path.Combine(d, x);
    Action<string, string> es = (x, dentro) => File.WriteAllText(en(x), dentro);
    Func<string, string> lee = x => File.Exists(en(x)) ? File.ReadAllText(en(x)) : "-";
    es("1.txt", "uno"); es("2.txt", "dos"); es("a.txt", "a"); es("b.txt", "b"); es("foto.TXT", "f");
    int cambiados = Archivos.CambiarNombres(new List<string[]> { new[] { en("1.txt"), en("2.txt") }, new[] { en("2.txt"), en("3.txt") }, new[] { en("a.txt"), en("b.txt") }, new[] { en("b.txt"), en("a.txt") }, new[] { en("foto.TXT"), en("Foto.txt") } });
    bool cadena = cambiados == 5 && lee("2.txt") == "uno" && lee("3.txt") == "dos" && lee("a.txt") == "b" && lee("b.txt") == "a" && Directory.GetFiles(d).Any(f => f.EndsWith("Foto.txt", StringComparison.Ordinal));
    Archivos.Deshacer();
    Comprobar(cadena && lee("1.txt") == "uno" && lee("2.txt") == "dos" && lee("a.txt") == "a" && lee("b.txt") == "b" && Directory.GetFiles(d).Length == 5 && Directory.GetFiles(d).Any(f => f.EndsWith("foto.TXT", StringComparison.Ordinal)), "Los nombres que se cruzan se cambian y se deshacen enteros");
    using (new FileStream(en("1.txt"), FileMode.Open, FileAccess.Read, FileShare.None)) cambiados = Archivos.CambiarNombres(new List<string[]> { new[] { en("1.txt"), en("2.txt") }, new[] { en("2.txt"), en("3.txt") } });
    es("2.txt", "nuevo");
    var dicho = Archivos.Deshacer();
    bool guarda = cambiados == 1 && lee("1.txt") == "uno" && lee("2.txt") == "nuevo" && lee("3.txt") == "dos" && dicho.StartsWith("0 ", StringComparison.Ordinal) && Directory.GetFiles(d).Length == 6;
    File.Delete(en("2.txt"));
    while (lee("2.txt") == "-" && Archivos.Hechas().Count > 0) Archivos.Deshacer();
    Comprobar(guarda && lee("2.txt") == "dos" && Directory.GetFiles(d).Length == 5, "Si un archivo está abierto o su sitio ocupado no se pierde nada, y se puede deshacer más tarde");
    d = Falsa("caja-secreto");
    var secreto = Crear(d, "secreto.txt", 5000);
    Archivos.Destruir(secreto);
    Comprobar(!File.Exists(secreto), "El borrado seguro quita el archivo");
    d = Falsa("caja-restos");
    Crear(d, @"Local\ProgramaViejo\datos.bin", 25 << 20, 1, 400); Crear(d, @"Local\Discord\datos.bin", 25 << 20, 1, 400); Crear(d, @"Roaming\Reciente\datos.bin", 25 << 20, 1, 3); Crear(d, @"Local\Microsoft\datos.bin", 25 << 20, 1, 400);
    var restos = Archivos.Restos(d, new[] { "Discord Inc." }, DateTime.Now);
    Comprobar(restos.Count == 1 && restos[0].Nombre == "ProgramaViejo", "Como restos solo propone lo viejo que no es de nadie: " + String.Join(", ", restos.Select(r => r.Nombre)));
    Directory.Delete(d, true);
    d = Falsa("caja-copia");
    Crear(d, @"origen\a.txt", 100, 1); Crear(d, @"origen\sub\b.txt", 100, 2); Crear(d, @"otra\origen\a.txt", 70, 4);
    string copiaDe = Path.Combine(d, "destino", Vigia.Nombre(Path.Combine(d, "origen"))), copiaDos = Path.Combine(d, "destino", Vigia.Nombre(Path.Combine(d, @"otra\origen")));
    Crear(copiaDe, "viejo.txt", 50, 3);
    int fallos = Vigia.Copiar(new[] { Path.Combine(d, "origen"), Path.Combine(d, @"otra\origen") }, Path.Combine(d, "destino"), x => { });
    Comprobar(new FileInfo(Path.Combine(copiaDe, "a.txt")).Length == 100 && new FileInfo(Path.Combine(copiaDos, "a.txt")).Length == 70 && Vigia.Nombre(@"D:\") == "D" && Vigia.Nombre(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Documents")) == "Documents" && Vigia.Copiar(new[] { d }, Path.Combine(d, "destino"), x => { }) == 1, "Dos carpetas con el mismo nombre no se mezclan en la copia, y ninguna se copia dentro de sí misma");
    Comprobar(fallos == 0 && File.Exists(Path.Combine(copiaDe, @"sub\b.txt")) && File.Exists(Path.Combine(copiaDe, "viejo.txt")), "La copia de seguridad copia todo y no borra lo que ya había");
    var dias = new List<Crecimiento.Dia> { new Crecimiento.Dia { Fecha = DateTime.UtcNow.AddDays(-8), Libre = 100L << 30 }, new Crecimiento.Dia { Fecha = DateTime.UtcNow, Libre = 94L << 30 } };
    dias[0].Carpetas["C:\\Juegos"] = 10L << 30; dias[1].Carpetas["C:\\Juegos"] = 15L << 30;
    var crece = Crecimiento.Comparar(dias);
    Comprobar(crece.Item1 == 8 && crece.Item2 == 6L << 30 && crece.Item3 == "C:\\Juegos" && crece.Item4 == 5L << 30 && Crecimiento.Comparar(dias.Take(1).ToList()) == null, "Dice cuánto ha crecido el disco y por qué carpeta");

    Comprobar(!Automatico.TocaFondo(new Preferencias { FondoCarpeta = "x", FondoMinutos = 1440, FondoUltimo = DateTime.UtcNow.AddHours(-23).Ticks }, DateTime.UtcNow) && Automatico.TocaFondo(new Preferencias { FondoCarpeta = "x", FondoMinutos = 1440, FondoUltimo = DateTime.UtcNow.AddHours(-25).Ticks }, DateTime.UtcNow) && !Automatico.TocaFondo(new Preferencias(), DateTime.UtcNow), "El fondo de cada día cambia aunque el equipo se apague por la noche");
    // Una foto tumbada de 40 × 20 con la nota «girar a la derecha», como las del móvil.
    var tumbada = new System.Windows.Media.Imaging.JpegBitmapEncoder();
    var nota_ = new System.Windows.Media.Imaging.BitmapMetadata("jpg"); nota_.SetQuery("/app1/ifd/{ushort=274}", (ushort)6);
    tumbada.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(40, 20, 96, 96, System.Windows.Media.PixelFormats.Gray8, null, new byte[800], 40), null, nota_, null));
    using (var s = new MemoryStream()) { tumbada.Save(s); s.Position = 0; var foto = (System.Windows.Media.Imaging.BitmapSource)Previa.Foto(s); Comprobar(foto.PixelWidth == 20 && foto.PixelHeight == 40, "Las fotos del móvil salen derechas y las pequeñas no se estiran: " + foto.PixelWidth + " × " + foto.PixelHeight); }

    // ---------- portapapeles ----------
    Portapapeles.Lista.Clear();
    for (int i = 0; i < 40; i++) Portapapeles.Anadir(new Copiado { Texto = "texto " + i });
    Portapapeles.Lista[29].Fijo = true;
    Portapapeles.Anadir(new Copiado { Texto = "nuevo" }); Portapapeles.Anadir(new Copiado { Texto = "texto 39" }); Portapapeles.Anadir(new Copiado { Texto = "  " });
    Comprobar(Portapapeles.Lista[0].Texto == "texto 39" && Portapapeles.Lista.Count(c => c.Texto == "texto 39") == 1 && Portapapeles.Lista.Any(c => c.Fijo) && Portapapeles.Lista.Count(c => !c.Fijo) <= 30, "Lo copiado no se repite, tiene tope y lo fijado se queda");
    var oculto = new DataObject(DataFormats.UnicodeText, "clave");
    oculto.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]));
    Comprobar(Portapapeles.Secreto(oculto) && !Portapapeles.Secreto(new DataObject(DataFormats.UnicodeText, "hola")), "Lo que un gestor de contraseñas marca como secreto no se guarda");
    Portapapeles.Lista.Clear();
    Comprobar(!Descanso.Toca(30, DateTime.Now.AddMinutes(1), 0) && Descanso.Toca(30, DateTime.Now.AddMinutes(40), 0) && !Descanso.Toca(30, DateTime.Now.AddMinutes(41), 0) && !Descanso.Toca(0, DateTime.Now.AddDays(1), 0), "Los descansos tocan cada cierto rato y no con ellos apagados");

    // ---------- el equipo ----------
    var hist = new List<Historial.Punto_>();
    for (int i = 0; i < 100; i++) { hist.Add(new Historial.Punto_ { Cuando = DateTime.Now.AddDays(-10).AddMinutes(i), Ram = 40, Cpu = 10 }); hist.Add(new Historial.Punto_ { Cuando = DateTime.Now.AddDays(-1).AddMinutes(i), Ram = 60, Cpu = 11 }); }
    Comprobar(Historial.Comparar(hist, DateTime.Now).Contains("más alta que antes (40 % → 60 %)") && Historial.Leer(new[] { "basura", "2026-12-25T10:00:00;5;50;61" }).Count == 1, "El historial compara una semana con otra y aguanta líneas rotas");
    var nota = Prueba.Hacer(x => { }, 150, 16);
    Comprobar(nota.Uno > 0 && nota.Todos > 0 && nota.Memoria > 0 && nota.Leer > 0 && nota.Escribir > 0 && !File.Exists(Entorno.Ruta("prueba-disco.tmp")), "La prueba rápida da todas las cifras y borra su archivo");
    Comprobar(Prueba.Comparar(new Prueba.Nota_ { Todos = 50, Memoria = 10, Leer = 100 }, new[] { new Prueba.Nota_ { Todos = 100, Memoria = 10, Leer = 100 } }).Contains("50 % más lento"), "Avisa si el equipo va más lento que de costumbre");
    Comprobar(Equipo_.Error("me sale 0x80070070").Contains("espacio") && Equipo_.Error("error 5").Contains("permiso") && Equipo_.Error("DRIVER_IRQL_NOT_LESS_OR_EQUAL").Contains("controlador") && Equipo_.Error("hola") == null && !Equipo_.Error("error 80").Contains("pantalla azul") && !Equipo_.Error("error 10").Contains("pantalla azul") && Equipo_.Error("0x50").Contains("pantalla azul") && Equipo_.Error("error 2").Contains("Falta un archivo"), "Explica los códigos de error de Windows");
    var bat = Equipo_.Bateria("<Battery><DesignCapacity>50000</DesignCapacity><FullChargeCapacity>40000</FullChargeCapacity><CycleCount>120</CycleCount></Battery>");
    Comprobar(bat.Item2 / bat.Item1 == 0.8 && bat.Item3 == 120 && Equipo_.Bateria("<x/>") == null, "Calcula la salud de la batería");
    Comprobar(Equipo_.Ampliar(4, 2, 8, 64, false, true, false).Contains("queda sitio libre") && Equipo_.Ampliar(4, 2, 8, 64, false, true, false).Contains("SSD") && Equipo_.Marca("ASUSTeK COMPUTER INC.") != null && Equipo_.Marca("Marca rara") == null, "Aconseja qué ampliar y conoce las marcas");
    Comprobar(Equipo_.Web("NVIDIA").Contains("nvidia.com") && Equipo_.Web("Cualquiera S.L.") == null, "Los controladores solo llevan a la web de su fabricante");

    // ---------- seguridad ----------
    var muro = Seguridad.Resumir("Antivirus: Activa\r\nVersión de firmas: 1.2.3 (25/12/2026 09:23)\r\nCortafuegos Dominio: Activo\r\nCortafuegos Privado: Activo\r\nCortafuegos Público: Activo");
    Comprobar(muro.Count == 3 && muro[0] == "Antivirus: Activo" && muro.Contains("Cortafuegos: Activo en todas las redes") && muro.Contains("Lista de virus del 25/12/2026 09:23") && Seguridad.Resumir("Cortafuegos Dominio: Activo\nCortafuegos Público: INACTIVO").Contains("Cortafuegos Público: INACTIVO"), "El resumen de seguridad junta lo que está bien y no esconde lo apagado");
    var red = Vigia.Conexiones("  TCP    192.168.1.5:50000    142.250.1.1:443    ESTABLISHED    1234\r\n  TCP    192.168.1.5:50001    192.168.1.1:80    ESTABLISHED    1234\r\n  TCP    [::1]:5   [2a00::1]:443   ESTABLISHED   99\r\n  TCP    0.0.0.0:80   0.0.0.0:0   LISTENING   4\r\n");
    Comprobar(red.Count == 2 && red[1234].Count == 1 && red.ContainsKey(99), "Las conexiones cuentan solo lo que sale de casa");
    d = Falsa("caja-ext");
    Directory.CreateDirectory(Path.Combine(d, @"Default\Extensions\abc\1.0\_locales\es"));
    File.WriteAllText(Path.Combine(d, @"Default\Extensions\abc\1.0\manifest.json"), "{\"name\":\"__MSG_appName__\",\"default_locale\":\"en\",\"permissions\":[\"history\",\"cookies\",\"<all_urls>\"]}");
    File.WriteAllText(Path.Combine(d, @"Default\Extensions\abc\1.0\_locales\es\messages.json"), "{\"appname\":{\"message\":\"Bloqueador\"}}");
    var ext = Vigia.Extensiones(d);
    Comprobar(ext.Count == 1 && ext[0][0] == "Bloqueador" && ext[0][1].Contains("todas las páginas") && ext[0][2] == "si", "Lee las extensiones del navegador y qué pueden hacer");

    // ---------- jugar ----------
    var u1 = new Partidas.Una { Juego = "Prueba", Minutos = 95, Grados = 92 };
    Partidas.Medir(u1, Enumerable.Repeat(100.0, 95).Concat(Enumerable.Repeat(20.0, 5)).ToList());
    Comprobar(Math.Abs(u1.Media - 96) < 0.01 && u1.Peor == 20 && Partidas.Resumen(u1).Contains("1 h 35 min") && Partidas.Resumen(u1).Contains("bajones a 20"), "El resumen de la partida: " + Partidas.Resumen(u1));
    var mem = new byte[32 + 300];
    Buffer.BlockCopy(BitConverter.GetBytes(0x52545353u), 0, mem, 0, 4); Buffer.BlockCopy(BitConverter.GetBytes(300), 0, mem, 8, 4); Buffer.BlockCopy(BitConverter.GetBytes(32), 0, mem, 12, 4); Buffer.BlockCopy(BitConverter.GetBytes(1), 0, mem, 16, 4);
    Buffer.BlockCopy(BitConverter.GetBytes(777), 0, mem, 32, 4); Buffer.BlockCopy(BitConverter.GetBytes(1000), 0, mem, 32 + 268, 4); Buffer.BlockCopy(BitConverter.GetBytes(2000), 0, mem, 32 + 272, 4); Buffer.BlockCopy(BitConverter.GetBytes(60), 0, mem, 32 + 276, 4);
    Comprobar(Partidas.DeRtss(mem)[777] == 60 && Partidas.DeRtss(new byte[10]).Count == 0, "Lee los fotogramas que da RivaTuner");
    Comprobar(Mando.Pulsado(0x1001) == "Arriba, A", "Traduce los botones del mando");
    var bueno = Conexion.Cuentas(new List<long?> { 20, 22, 21, null });
    Comprobar(bueno.Item3 == 1 && Math.Abs(bueno.Item1 - 21) < 0.01 && Conexion.Dictamen(Tuple.Create(1.0, 0.5, 0), Tuple.Create(20.0, 2.0, 0), 25).Contains("Muy buena") && Conexion.Dictamen(Tuple.Create(80.0, 40.0, 3), Tuple.Create(120.0, 50.0, 3), 25).Contains("en casa"), "La prueba de conexión distingue casa de internet");
    var aqui = Inalambrica.Entender("    Nombre : Wi-Fi\r\n    Estado : conectado\r\n    SSID                   : Casa\r\n    BSSID                  : aa:bb\r\n    Tipo de radio          : 802.11n\r\n    Autenticación : WPA2-Personal\r\n    Canal                  : 3\r\n    Velocidad de recepción (Mbps) : 72.2\r\n    Señal                  : 48%\r\n");
    Func<string, string, int, int, string> red_ = (n, seg, senal, canal) => "SSID 1 : " + n + "\r\n    Authentication : " + seg + "\r\n    BSSID 1 : aa\r\n         Signal : " + senal + "%\r\n         Channel : " + canal + "\r\n         Connected Stations: 7\r\n         Channel Utilization: 51 (20 %)\r\n";
    var cerca = Inalambrica.Entender(red_("Casa", "WPA2-Personal", 70, 36) + red_("Casa_5G", "WPA2-Personal", 80, 44) + red_("Gratis", "Open", 99, 40) + red_("V1", "WPA2", 50, 1) + red_("V2", "WPA2", 50, 2) + red_("V3", "WPA2", 50, 4));
    Comprobar(aqui.Count == 1 && aqui[0].Nombre == "Casa" && aqui[0].Senal == 48 && aqui[0].Canal == 3 && aqui[0].GHz == 2.4 && aqui[0].Mbps == 72.2 && cerca.Count == 6 && cerca[1].Senal == 80 && cerca[1].Canal == 44 && cerca[1].GHz == 5, "Lee la señal, la banda y el canal del Wi-Fi");
    var consejo = Inalambrica.Consejo(aqui[0], cerca);
    Comprobar(consejo.Contains("floja") && consejo.Contains("también da 5 GHz") && consejo.Contains("canal 11") && Inalambrica.Consejo(cerca[1], cerca).Contains("nada que mejorar"), "Aconseja sobre el Wi-Fi, y nada si va bien: " + consejo.Replace("\n", " "));
    Comprobar(Inalambrica.Mejor(aqui[0], cerca, new[] { "Casa", "Casa_5G", "Gratis" }) == "Casa_5G" && Inalambrica.Mejor(aqui[0], cerca, new[] { "Casa", "Gratis" }) == null && Inalambrica.Mejor(cerca[1], cerca, new[] { "Casa" }) == null, "Solo propone cambiar a una red guardada, con contraseña y mejor");
    Inalambrica.SinBuscar(true); Inalambrica.SinBuscar(false);
    d = Falsa("caja-juego");
    Crear(d, @"common\MiJuego\EasyAntiCheat\x.dll", 5); var exe = Crear(d, @"common\MiJuego\juego.exe", 5); var limpio = Crear(d, @"common\Otro\otro.exe", 5);
    Comprobar(Tramposos.De(exe) == "Easy Anti-Cheat" && Tramposos.De(limpio) == null, "Reconoce un juego con antitrampas y no culpa al de al lado");

    // ---------- buscador de la configuración ----------
    foreach (var c in new[] { "raton velocidad|Velocidad del puntero", "fondo|Fondo de pantalla", "wifi|Elegir red Wi-Fi", "duplicados|Archivos repetidos", "atajo copiar|", "daltonismo|Filtros de color", "bateria|", "tema oscuro|", "ventanas|Colocar ventanas" }) {
      var p = c.Split('|'); var l = Buscador.Buscar(p[0]);
      Comprobar(l.Count > 0 && (p[1].Length == 0 || l.Take(3).Any(h => h.Titulo == p[1])), "Buscar «" + p[0] + "» da: " + String.Join(", ", l.Take(3).Select(h => h.Titulo)));
    }
    Comprobar(Buscador.Buscar("zzxxyy").Count == 0 && Buscador.Buscar("  ").Count == 0, "Lo que no existe no da nada");

    // ---------- solo ----------
    var dia = new DateTime(2026, 12, 25, 0, 0, 0);
    Comprobar(Automatico.Dentro(dia.AddHours(23), "21:00", "07:00") && Automatico.Dentro(dia.AddHours(3), "21:00", "07:00") && !Automatico.Dentro(dia.AddHours(12), "21:00", "07:00") && Automatico.Dentro(dia.AddHours(12), "08:00", "20:00") && !Automatico.Dentro(dia, "mal", "07:00"), "Las franjas de horas valen también pasando la medianoche");
    var luz = Luz.Rampa(100); var normal = Luz.Rampa(0);
    Comprobar(normal[255] == 65535 && normal[767] == 65535 && luz[255] == 65535 && luz[767] < luz[511] && luz[511] < 65535 && luz[767] > 32768, "La luz cálida baja el azul más que el verde y deja el rojo");
    Comprobar(Automatico.Siguiente(new[] { @"c:\a.jpg", @"c:\b.png", @"c:\n.txt" }, @"C:\B.PNG") == @"c:\a.jpg" && Automatico.Siguiente(new[] { "x.txt" }, "") == null, "Los fondos van en rueda y solo con imágenes");
    Func<int, string, Rutina> ru = (n, x) => new Rutina { Cuando = n, Dato = x };
    var f1 = new Automatico.Foto_ { Hora = dia.AddHours(21.4), Enchufado = true }; var f2 = new Automatico.Foto_ { Hora = dia.AddHours(21.51), Jugando = true }; f2.Abiertos.Add("Spotify");
    Comprobar(Automatico.Toca(ru(1, "21:30"), f1, f2) && !Automatico.Toca(ru(1, "21:30"), f2, f2) && !Automatico.Toca(ru(1, "22:30"), f1, f2) && Automatico.Toca(ru(2, ""), f1, f2) && Automatico.Toca(ru(3, ""), f2, f1) && Automatico.Toca(ru(5, ""), f1, f2) && Automatico.Toca(ru(7, "spotify"), f1, f2) && !Automatico.Toca(ru(0, ""), f1, f2), "Las rutinas se disparan una vez y a su momento");
    d = Falsa("caja-mudanza");
    var zip = Path.Combine(d, "a.zip");
    var pref = Preferencias.Leer(); pref.LuzFuerza = 77; pref.Guardar();
    Automatico.Guardar(zip);
    pref.LuzFuerza = 20; pref.Guardar();
    using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Update)) using (var w = new StreamWriter(z.CreateEntry("../fuera.json").Open())) w.Write("{}");
    // Un archivo de ajustes con trampas dentro.
    using (var z = System.IO.Compression.ZipFile.Open(zip, System.IO.Compression.ZipArchiveMode.Update)) {
      foreach (var n in new[] { "preferencias.json", "conjuntos.json" }) { var ya = z.GetEntry(n); if (ya != null) ya.Delete(); }
      using (var w = new StreamWriter(z.CreateEntry("preferencias.json").Open())) w.Write("{\"Version\":3,\"LuzFuerza\":77,\"FotoClaro\":\"\\\\\\\\malo\\\\x\\\\a.jpg\",\"FondoCarpeta\":\"\\\\\\\\malo\\\\x\"}");
      using (var w = new StreamWriter(z.CreateEntry("conjuntos.json").Open())) w.Write("[{\"Nombre\":\"a\",\"Ventanas\":[{\"Programa\":\"\\\\\\\\malo\\\\x\\\\v.exe\"},{\"Programa\":\"C:\\\\Windows\\\\notepad.exe\"}]}]");
    }
    Automatico.Traer(zip);
    var traido = Preferencias.Leer();
    Comprobar(traido.FotoClaro == "" && traido.FondoCarpeta == "" && Mover.Conjuntos().Single().Ventanas.Select(w => w.Programa).SequenceEqual(new[] { @"C:\Windows\notepad.exe" }), "Unos ajustes con trampas no abren programas ni miran en otro equipo");
    var perfilLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    Comprobar(Mover.DeFiar(perfilLocal + @"\Discord\a.exe") && !Mover.DeFiar(perfilLocal + @"\Temp\a.exe") && !Mover.DeFiar(@"C:\Windows\..\malo\a.exe") && !Mover.DeFiar(@"C:\Windows\a.js") && !Mover.DeFiar(null), "Solo se fía de donde se instalan los programas");
    var sinRuta = new[] { "cmd.exe", "powershell.exe", "explorer.exe", "robocopy.exe", "schtasks.exe", "netsh.exe", "shutdown.exe", "ping.exe", "taskmgr.exe", "magnify.exe", "rstrui.exe" }.Where(x => !File.Exists(Entorno.Sistema(x))).ToList();
    // GitHub prueba en un Windows de servidor, que no trae la lupa ni la restauración del sistema.
    if (Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\ProductOptions", "ProductType", "")) != "WinNT") sinRuta.RemoveAll(x => x == "magnify.exe" || x == "rstrui.exe");
    var hablado = new List<Turno> { new Turno { Mio = true, Texto = "qué ocupa el disco" }, new Turno { Texto = "Te quedan 6 GB" }, new Turno { Mio = true, Texto = "¿y eso cómo se arregla?" } };
    Comprobar(new[] { "¿y eso cómo se arregla?", "¿por qué?", "explícamelo mejor", "¿por qué me avisas?" }.All(Cerebro.Sigue) && !new[] { "cuéntame un chiste", "¿cuál es la capital de Francia?", "¿por qué el cielo es azul por la mañana?", "escribe un correo a mi jefe" }.Any(Cerebro.Sigue), "Distingue seguir hablando de lo mismo de una pregunta nueva");
    Comprobar(Cerebro.Previos(hablado, "¿y eso cómo se arregla?", TimeSpan.FromMinutes(1)).Count == 2 && Cerebro.Previos(hablado, "cuéntame un chiste", TimeSpan.Zero).Count == 0 && Cerebro.Previos(hablado, "¿y eso?", TimeSpan.FromHours(2)).Count == 0, "A la IA solo le llega lo anterior si viene a cuento");
    Comprobar(Diagnostico.ParaIA("¿qué es windows?") == "", "Una pregunta general no lleva datos del equipo");
    var tres = new List<App_> { new App_ { Id = "a", Programa = @"C:\x\p.exe", Argumentos = "/uno" }, new App_ { Id = "b", Programa = @"C:\X\P.exe", Argumentos = "" }, new App_ { Id = "c", Programa = @"C:\x\q.exe", Argumentos = "/dos" }, new App_ { Id = "d", Programa = @"C:\x\r.exe", Argumentos = "1" }, new App_ { Id = "e", Programa = @"C:\x\r.exe", Argumentos = "2" } };
    Comprobar(Lanzador.PorPrograma(tres, @"c:\x\p.exe") == "b" && Lanzador.PorPrograma(tres, @"C:\x\q.exe") == "c" && Lanzador.PorPrograma(tres, @"C:\x\r.exe") == @"C:\x\r.exe" && Lanzador.PorPrograma(tres, @"C:\Windows\explorer.exe") == null, "Cada ventana se reconoce por su programa");
    Comprobar(BarraWindows.Trozos(null).Count == 0 && BarraWindows.Trozos(new byte[] { 0, 2, 0, 0, 0, 7, 8, 0, 9, 0, 0, 0, 1 }).Count == 1 && BarraWindows.Trozos(new byte[] { 0, 255, 255, 255, 255, 1 }).Count == 0, "Lo anclado en Windows se lee sin salirse aunque esté a medias");
    var pb = new Preferencias { IslaModulos = new List<string> { "nota" } };
    pb.PonerBasica(true); pb.PonerBasica(true);
    bool poco = !pb.Lateral && !pb.IslaModulos.Contains("nota");
    pb.PonerBasica(false);
    Comprobar(poco && pb.Lateral && pb.IslaModulos.SequenceEqual(new[] { "nota" }), "La versión básica enseña menos y al volver a la normal está todo como antes");
    Comprobar(Caja.Basicas.All(x => Caja.De(x) != null), "Las utilidades de la versión básica existen");
    Comprobar(sinRuta.Count == 0, "Las herramientas de Windows se abren por su ruta completa" + (sinRuta.Count > 0 ? ": faltan " + String.Join(", ", sinRuta) : ""));
    File.WriteAllText(Path.Combine(d, "malo.zip"), "no soy un zip");
    bool nego = false; try { Automatico.Traer(Path.Combine(d, "malo.zip")); } catch (InvalidDataException) { nego = true; }
    Comprobar(Preferencias.Leer().LuzFuerza == 77 && nego && !File.Exists(Path.Combine(Path.GetDirectoryName(Entorno.Datos), "fuera.json")), "Los ajustes se llevan y se traen, y un archivo ajeno se rechaza");
    Comprobar(Version_.Nueva("{\"tag_name\":\"v1.10.0\"}", new Version(1, 9, 0, 0)) == "1.10.0" && Version_.Nueva("{\"tag_name\":\"v1.9.0\"}", new Version(1, 9, 0, 0)) == null && Version_.Nueva("<html>", new Version(1, 0)) == null, "Sabe si una versión es más nueva");

    string privada, publica, ajena;
    using (var r = new System.Security.Cryptography.RSACryptoServiceProvider(2048) { PersistKeyInCsp = false }) { privada = r.ToXmlString(true); publica = r.ToXmlString(false); }
    using (var r = new System.Security.Cryptography.RSACryptoServiceProvider(2048) { PersistKeyInCsp = false }) ajena = r.ToXmlString(false);
    Func<string, string, byte[]> paquete = (extra, dice) => {
      var m = new MemoryStream();
      using (var z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Create, true)) {
        using (var w = z.CreateEntry("Horizonte.exe").Open()) { var yo = File.ReadAllBytes(System.Reflection.Assembly.GetExecutingAssembly().Location); w.Write(yo, 0, yo.Length); }
        if (extra != null) using (var w = new StreamWriter(z.CreateEntry(extra).Open())) w.Write(dice);
      }
      return m.ToArray();
    };
    Func<byte[], string> firma = b => { using (var r = new System.Security.Cryptography.RSACryptoServiceProvider { PersistKeyInCsp = false }) { r.FromXmlString(privada); return Convert.ToBase64String(r.SignData(b, "SHA256")); } };
    var nueva = Path.Combine(d, "nueva"); var puesta = Path.Combine(d, "puesta"); Directory.CreateDirectory(puesta);
    Func<byte[], string, string, string, bool> abre = (b, f, con, ver) => { try { Version_.Abrir(b, f, con, ver, nueva); return true; } catch (InvalidDataException) { return false; } };
    var buena = paquete("PresentMon.exe", "nuevo"); var tocada = (byte[])buena.Clone(); tocada[tocada.Length / 2] ^= 1;
    var intrusa = paquete("..\\fuera.exe", "x");
    Comprobar(!abre(tocada, firma(buena), publica, Entorno.Version) && !abre(buena, firma(buena), ajena, Entorno.Version) && !abre(buena, "", publica, Entorno.Version) && !abre(intrusa, firma(intrusa), publica, Entorno.Version) && !File.Exists(Path.Combine(d, "fuera.exe")) && !abre(buena, firma(buena), publica, "9.9.9"), "Una actualización manipulada, sin firma, con archivos de más o de otra versión no se instala");
    bool abierta = abre(buena, firma(buena), publica, Entorno.Version);
    File.WriteAllText(Path.Combine(puesta, "Horizonte.exe"), "viejo"); File.WriteAllText(Path.Combine(puesta, "PresentMon.exe"), "viejo");
    bool vuelve = false;
    using (File.Open(Path.Combine(puesta, "PresentMon.exe"), FileMode.Open, FileAccess.Read, FileShare.None)) try { Version_.Cambiar(nueva, puesta); } catch (IOException) { vuelve = File.ReadAllText(Path.Combine(puesta, "Horizonte.exe")) == "viejo"; }
    Comprobar(vuelve, "Si no se puede actualizar del todo, se queda la versión de antes");
    abre(buena, firma(buena), publica, Entorno.Version);
    Version_.Cambiar(nueva, puesta);
    Comprobar(abierta && File.ReadAllText(Path.Combine(puesta, "PresentMon.exe")) == "nuevo" && new FileInfo(Path.Combine(puesta, "Horizonte.exe")).Length > 100000 && File.ReadAllText(Path.Combine(puesta, "anterior", "Horizonte.exe")) == "viejo", "Actualizar pone lo nuevo y guarda lo anterior");

    var tapado = Semana.Limpio("Error en C:\\Users\\" + Environment.UserName + "\\cosas\\x.txt de " + Environment.MachineName + " a@b.es 192.168.1.4");
    Comprobar(!tapado.Contains(Environment.UserName) && !tapado.Contains(Environment.MachineName) && !tapado.Contains("a@b.es") && !tapado.Contains("192.168") && tapado.Contains("x.txt"), "El informe de un fallo sale sin datos personales: " + tapado);
    Comprobar(VentanaBarra.Pendientes("(3) WhatsApp") == "3" && VentanaBarra.Pendientes("Recibidos (12) - Gmail") == "12" && VentanaBarra.Pendientes("Informe (2024).docx") == null && VentanaBarra.Pendientes("(0) X") == null, "El globo de la barra solo cuenta avisos de verdad");

    Comprobar(Figura.Mirada(new Vector(3, 4)).Length == 0 && Math.Abs(Figura.Mirada(new Vector(-5000, 0)).X + 2.4) < 0.01 && Figura.Mirada(new Vector(100, 100)).X > 0, "La mascota mira hacia el ratón sin que se le salgan los ojos");

    var fp = new Preferencias();
    Comprobar(FondoDoble.Toca(fp, FondoDoble.DeWindows(true), false) == FondoDoble.DeWindows(false) && FondoDoble.Toca(fp, FondoDoble.DeWindows(false), false) == null, "Fondo: con colores oscuros, el claro de Windows pasa a ser el oscuro");
    var mia = Entorno.Ruta("mia.png"); File.WriteAllText(mia, "x");
    fp = new Preferencias();
    Comprobar(FondoDoble.Toca(fp, mia, false) == null && FondoDoble.Toca(fp, mia, true) == null && FondoDoble.Toca(fp, mia, false) == null && fp.FotoClaro == "" && fp.FotoOscuro == "", "Fondo: una foto tuya no se cambia nunca al pasar de claro a oscuro");
    var otra = Entorno.Ruta("otra.png"); File.WriteAllText(otra, "x");
    fp = new Preferencias { FotoClaro = mia, FotoOscuro = otra, FondoPuesto = "claro" };
    bool alterna = FondoDoble.Toca(fp, mia, false) == otra && FondoDoble.Toca(fp, otra, true) == mia;
    Comprobar(alterna && FondoDoble.Toca(fp, Entorno.Ruta("nueva.png"), false) == null, "Fondo: con una foto elegida para cada modo se alternan, y la que pongas luego en Windows manda");
    fp = new Preferencias { FotoClaro = FondoDoble.DeHorizonte(true), FotoOscuro = mia };
    Comprobar(FondoDoble.Reponer(fp, FondoDoble.DeHorizonte(true)) == mia && fp.FotoClaro == "" && fp.FotoOscuro == "" && FondoDoble.Reponer(fp, FondoDoble.DeHorizonte(true)) == null, "Fondo: quien perdió su foto con la 1.0 la recupera, una sola vez");

    var medida = new Muestra { Cpu = 80, RamTotal = 16L << 30, RamLibre = 1L << 30, Procesos = new List<Tuple<string, double, long>> { Tuple.Create("jusched", 0.0, 20L << 20), Tuple.Create("msedge", 0.0, 400L << 20),
      Tuple.Create("Discord", 1.0, 800L << 20), Tuple.Create("WINWORD", 0.0, 500L << 20), Tuple.Create("juego", 40.0, 900L << 20), Tuple.Create("conversor", 35.0, 300L << 20), Tuple.Create("MsMpEng", 0.0, 400L << 20), Tuple.Create("explorer", 0.0, 300L << 20) } };
    Func<Muestra, string[], double, string> decide = (mu, suyos, ocio) => String.Join(" ", Optimizador.Decidir(mu, "juego", n => ocio, new[] { "msedge", "Discord", "WINWORD" }, suyos, false).Select(p => p.Que + ":" + p.Nombre));
    Comprobar(decide(medida, new string[0], 60) == "C:jusched M:msedge M:Discord M:WINWORD", "Optimizar sola: cierra lo que sobra sin ventana y nunca un programa tuyo: " + decide(medida, new string[0], 60));
    Comprobar(decide(medida, new[] { "discord" }, 60).Contains("P:Discord") && !decide(medida, new[] { "discord" }, 3).Contains("P:"), "Optimizar sola: lo que le has dejado cerrar, solo si no lo usas");
    var varios = new Muestra { Cpu = 98, Procesos = new List<Tuple<string, double, long>> { Tuple.Create("juego", 60.0, 0L), Tuple.Create("uno", 8.0, 0L), Tuple.Create("dos", 7.0, 0L), Tuple.Create("Spotify", 6.0, 0L), Tuple.Create("obs64", 6.0, 0L), Tuple.Create("MsMpEng", 9.0, 0L), Tuple.Create("quieto", 0.5, 0L) } };
    Func<string> estorban = () => String.Join(" ", Optimizador.Estorban(varios, "juego", new[] { "Spotify" }));
    var alTope = estorban(); varios.Cpu = 60;
    Comprobar(alTope == "uno dos" && estorban() == "", "Optimizar sola: con el procesador lleno frena a todos los que estorban, menos a lo que suena, graba o es de Windows: " + alTope);
    Func<string, string, bool> sobra = (manda, donde) => Arranque.Sobra(new ProgramaInicio { Nombre = "x", Orden = manda, Aprobado = donde, Activo = true });
    Comprobar(sobra("\"C:\\x\\steam.exe\" -silent", "HKCU\\a") && sobra("\"C:\\x\\msedge.exe\" --no-startup-window", "HKCU\\a") && !sobra("\"C:\\x\\steam.exe\"", "HKLM\\a") && !sobra("\"C:\\x\\OneDrive.exe\" /background", "HKCU\\a") && !sobra("C:\\x\\Discord.exe", "HKCU\\a") && !sobra("rundll32 x", "HKCU\\a"), "Aligerar el encendido: solo quita lo prescindible, nunca la nube, los mensajes ni lo de otros usuarios");
    medida.RamLibre = 9L << 30; medida.Cpu = 20;
    Comprobar(decide(medida, new[] { "Discord" }, 60) == "", "Optimizar sola: si va bien, no toca nada");

    Comprobar(Alternativas.Para("Discord").Count == 2 && Alternativas.De("Spotify.exe").Nombre == "Spotifast" && Alternativas.De("WINWORD") == null && Alternativas.Todas.All(a => a.Destino == null || a.Destino.StartsWith("https://") || a.Destino.Contains(".")), "Conoce programas más ligeros y no inventa los que no sabe");
    Comprobar(Diagnostico.ParaIA("¿qué hay más ligero que discord para mi pc?").Contains("rustcord.net es una copia con virus") && Diagnostico.ParaIA("¿qué es discord?") == "", "La IA contesta con la lista comprobada de programas ligeros");
    Func<Action<Toma>, Ficha, string> cuello = (pone, equipo) => String.Join(" ", Profundo.Cuellos(Enumerable.Range(0, 20).Select(i => { var x = new Toma { Cpu = 20, Nucleo = 40, Velocidad = 100, Gpu = 10, Paginas = 0, DiscoMs = 1, DiscoUso = 5, Interrupciones = 1, Vram = 0, Libre = 0.5 }; pone(x); return x; }).ToList(), equipo).Select(x => x.Orden));
    var pc = new Ficha { VramGB = 8, RamGB = 16 };
    Comprobar(cuello(x => { }, pc) == "" && cuello(x => { x.Cpu = x.Nucleo = x.Velocidad = x.Gpu = x.Paginas = x.DiscoMs = x.DiscoUso = x.Interrupciones = x.Vram = null; }, pc) == "", "Análisis a fondo: sin nada al límite, o sin datos, no se inventa un cuello de botella");
    Comprobar(cuello(x => x.Libre = 0.05, pc) == "memoria" && cuello(x => { x.Cpu = 95; x.Nucleo = 100; }, pc) == "procesador" && cuello(x => { x.Cpu = 30; x.Nucleo = 99; }, pc) == "nucleo" && cuello(x => { x.Gpu = 98; x.Nucleo = 99; }, pc) == "grafica" &&
      cuello(x => x.Vram = 7.9 * (1L << 30), pc) == "vram" && cuello(x => { x.DiscoUso = 95; x.DiscoMs = 60; }, pc) == "disco" && cuello(x => { x.Cpu = 70; x.Velocidad = 50; }, pc) == "frenado" && cuello(x => { x.Cpu = 70; x.Velocidad = 50; }, new Ficha { Virtual = true }) == "" && cuello(x => x.Interrupciones = 15, pc) == "controlador", "Análisis a fondo: distingue memoria, procesador, un núcleo, gráfica, disco, calor y controladores");
    var frenado = Profundo.Consejos(new List<Punto> { new Punto { Orden = "frenado" } }, pc, "");
    Comprobar(frenado.Count == 1 && frenado[0].Texto.StartsWith("Antes de comprar nada") && Profundo.Consejos(new List<Punto>(), pc, "").Count == 0 && Profundo.Consejos(new List<Punto> { new Punto { Orden = "memoria" } }, new Ficha { Virtual = true }, "").Single().Texto.Contains("máquina virtual"), "Análisis a fondo: solo recomienda cambiar la pieza que frena");
    Comprobar(String.Join(" ", Profundo.Fondo(new[] { new DeFondo { Nombre = "word", Cpu = 9 }, new DeFondo { Nombre = "svchost", Cpu = 9 }, new DeFondo { Nombre = "nada", Memoria = 1 << 20 }, new DeFondo { Nombre = "nube", Memoria = 300L << 20 }, new DeFondo { Nombre = "minero", Cpu = 30 } }, new[] { "word" }, n => n == "svchost").Select(p => p.Nombre)) == "minero nube", "Análisis a fondo: en segundo plano solo cuenta lo que gasta y no se está usando");
    Comprobar(Lanzador.MismaCarpeta(@"C:\Users\x\AppData\Local\Discord\Update.exe", @"C:\Users\x\AppData\Local\Discord\app-1.0\Discord.exe") && Lanzador.MismaCarpeta(@"C:\Program Files (x86)\Steam\steam.exe", @"C:\Program Files (x86)\Steam\bin\cef\steamwebhelper.exe") &&
      !Lanzador.MismaCarpeta(@"C:\Program Files (x86)\Steam\steam.exe", @"C:\Program Files (x86)\Steam\steamapps\common\Juego\juego.exe") && !Lanzador.MismaCarpeta(@"C:\Windows\System32\cmd.exe", @"C:\Windows\System32\mspaint.exe") && !Lanzador.MismaCarpeta(null, "x"), "Discord y Steam se reconocen aunque su ventana sea de otro programa suyo");
    var deInicio = new List<App_> { new App_ { Nombre = "Web", Id = "web", Programa = "http://ejemplo.es/?a=\"b\"" }, new App_ { Nombre = "Discord", Id = "com.squirrel.Discord.Discord", Programa = @"C:\Users\x\AppData\Local\Discord\Update.exe", Argumentos = "--processStart Discord.exe" }, new App_ { Nombre = "Uno", Id = "uno", Programa = @"C:\Program Files\Suite\uno.exe" }, new App_ { Nombre = "Dos", Id = "dos", Programa = @"C:\Program Files\Suite\dos.exe" } };
    Comprobar(Lanzador.PorPrograma(deInicio, @"C:\Users\x\AppData\Local\Discord\app-1.0.9\Discord.exe") == "com.squirrel.Discord.Discord" && Lanzador.PorPrograma(deInicio, @"C:\Program Files\Suite\dos.exe") == "dos" && Lanzador.PorPrograma(deInicio, @"C:\Program Files\Suite\tres.exe") == @"C:\Program Files\Suite\tres.exe",
      "La ventana de Discord va con el Discord anclado, sin mezclar programas de una misma carpeta");
    Func<string, string[], string> arregla = (pide, hay) => Cerebro.Arreglo(hay.ToList(), pide);
    Comprobar(arregla("libéralo", new[] { "hacer:temporales" }) == "hacer:liberar" && arregla("arréglalo", new[] { "hacer:opinion", "hacer:temporales" }) == "hacer:liberar" && arregla("sí, hazlo tú", new[] { "hacer:gasta" }) == "hacer:optimizar" &&
      arregla("arréglalo todo", new[] { "hacer:hercios", "varias:firmas,analizar" }) == "varias:firmas,analizar" && arregla("quítalo", new[] { "hacer:tirar|C:\\x", "hacer:desinstalar|VLC" }) == "hacer:desinstalar|VLC" && arregla("arréglalo", new string[0]) == null, "«Arréglalo» hace lo que acaba de ofrecer");
    var disco = new InformeDisco { Total = 100L << 30, Libre = 50L << 30 };
    disco.Caches.Add(new Bulto { Nombre = "Chrome", Bytes = 10L << 30 });
    disco.Programas.Add(new Bulto { Nombre = "Viejo", Bytes = 3L << 30, Fecha = DateTime.Now.AddDays(-200) });
    disco.Programas.Add(new Bulto { Nombre = "Reciente", Bytes = 9L << 30, Fecha = DateTime.Now.AddDays(-3) });
    var avisa = Consejero.Conclusiones(disco, new Ficha());
    Comprobar(avisa.Any(c => c.Orden == "hacer:liberar") && avisa.Any(c => c.Orden == "hacer:desinstalar|Viejo") && Espacio.Sugerir(disco).Botones.Single(b => b[1].StartsWith("hacer:desinstalar|"))[1].EndsWith("Viejo"), "Los avisos se arreglan desde el propio aviso, y sugiere quitar lo que no abres");

    fp = new Preferencias();
    fp.FondoConModo = false;
    Comprobar(FondoDoble.Toca(fp, mia, true) == null && FondoDoble.Toca(new Preferencias { FondoCarpeta = "x" }, mia, true) == null, "Fondo: apagado o con carpeta de fotos no se toca");
    Comprobar(SitioPropio.Limpia("ejemplo.com") == "https://ejemplo.com/" && SitioPropio.Limpia("file:///c:/x.exe") == null && SitioPropio.Limpia("javascript:alert(1)") == null && SitioPropio.Limpia("") == null, "Webs propias: solo páginas web");
    var orden = new List<string> { "a", "b", "c" };
    Comprobar(Orden.Correr(orden, "c", -1) && String.Join("", orden) == "acb" && !Orden.Correr(orden, "a", -1) && !Orden.Correr(orden, "z", 1), "Ordenar: mueve uno y no se sale de la lista");
    Comprobar(VentanaBarra.Hora("Solo la hora", new DateTime(2026, 1, 2, 3, 4, 5)) == "03:04" && VentanaBarra.Hora("Con segundos", new DateTime(2026, 1, 2, 3, 4, 5)).StartsWith("03:04:05"), "El reloj enseña lo elegido");
    Comprobar(Estilo.Visible("#000000", false) != "#000000" && Estilo.Visible("#FFFFFF", true) != "#FFFFFF" && Estilo.Visible("#3366CC", false) == "#3366CC", "Un color propio siempre se distingue del fondo");
    Comprobar(Ventana.Conjuntos.All(c => Personalizacion.Opciones.First(o => o.Id == "modo").Valores.Contains(c[1]) && int.Parse(c[2]) < Personalizacion.Opciones.First(o => o.Id == "acento").Valores.Length && Sol.Colores.Contains(c[3]) && Sol.Formas.Contains(c[4])), "Los temas completos usan colores y figuras que existen");

    // ---------- móvil ----------
    Func<int, int, int, int[]> regla = (hace, redes, protocolo) => new[] { hace, redes, protocolo };
    Func<int, int[][], bool> deja = (redes, l) => Paso.Deja(l.ToList(), redes);
    Comprobar(!deja(4, new int[0][]) && deja(0, new int[0][]) && deja(4, new[] { regla(1, 7, 6) }) && !deja(4, new[] { regla(1, 2, 6) }) && !deja(4, new[] { regla(1, 7, 6), regla(0, 4, 6) }) && !deja(4, new[] { regla(1, 7, 17) }) && deja(2, new[] { regla(1, 7, 256), regla(0, 4, 6) }),
      "Sabe si el cortafuegos deja llegar al móvil");
    Comprobar(Telefono.Virtual("vEthernet (WSL)") && Telefono.Virtual("Radmin VPN") && !Telefono.Virtual("Wi-Fi Intel(R) Wi-Fi 6 AX200") && !Telefono.Virtual("Ethernet Realtek PCIe GbE"), "Las redes de máquinas virtuales y VPN quedan para el final");
    var deDuck = Internet.DeDuck("<a rel=\"nofollow\" class=\"result__a\" href=\"//duckduckgo.com/l/?uddg=https%3A%2F%2Frustcord.net%2F&amp;rut=1\">Falsa</a><a class=\"result__snippet\" href=\"x\">copia</a>" +
      "<a rel=\"nofollow\" class=\"result__a\" href=\"//duckduckgo.com/l/?uddg=https%3A%2F%2Fwww.ejemplo.es%2Fa&amp;rut=2\">Uno &amp; <b>dos</b></a> <a class=\"result__snippet\" href=\"x\">El <b>texto</b> &#x27;bueno&#x27;</a>");
    var deBing = Internet.DeBing("<rss><item><title>A &amp;amp; B</title><link>https://b.es/x</link><description>algo</description></item></rss>");
    Comprobar(deDuck.Count == 1 && deDuck[0].Titulo == "Uno & dos" && deDuck[0].Sitio == "ejemplo.es" && deDuck[0].Texto == "El texto 'bueno'" && deBing.Count == 1 && deBing[0].Titulo == "A & B", "Lee los resultados de una búsqueda y descarta una copia falsa conocida");
    var claves_ = Internet.Claves("¿cuándo sale gta 6?");
    Comprobar(String.Join(" ", claves_) == "sale gta 6" && !Internet.Viene(new Encontrado { Titulo = "Sale | ASOS", Texto = "Rebajas" }, claves_) && Internet.Viene(new Encontrado { Titulo = "GTA 6", Texto = "Saldrá en otoño" }, claves_), "Un resultado que no viene a cuento no llega a la IA");
    Comprobar(Internet.DeWiki("{\"batchcomplete\":\"\"}").Count == 0 && Internet.DeWiki("{\"query\":{\"pages\":{\"1\":{\"title\":\"Vigo\",\"extract\":\"Es una ciudad.\"}}}}")[0].Texto == "Es una ciudad.", "Lee lo que contesta la Wikipedia");
    Comprobar(Internet.Toca("¿quién ganó la liga?") && Internet.Toca("qué es rustcord") && !Internet.Toca("cuéntame un chiste") && !Internet.Toca("escríbeme un correo para mi jefe") && !Internet.Toca("gracias"), "Solo busca fuera lo que hay que saber, no lo que se charla o se escribe");
    var lunes = new DateTime(2026, 12, 28);
    Func<string, string> cieloDe = t => { var e = Acciones.Exacta(t); return e == null || e.Accion.Id != "tiempo" ? "-" : Clima.Lugar(e.Dato) + "/" + String.Join(",", Clima.Dia(e.Dato, lunes)) + (Clima.Fuera(e.Dato) ? "/fuera" : ""); };
    foreach (var p in new[] {
      new[] { "que tal dia hace mañana para subir la maliciosa", "la maliciosa/1/fuera" }, new[] { "¿Qué tal día hace el sábado para subir a Peñalara con los niños?", "penalara/5/fuera" },
      new[] { "¿Qué tiempo hace en Alcalá de Henares?", "alcala de henares/0,1" }, new[] { "qué tiempo va a hacer mañana en Madrid", "madrid/1" }, new[] { "el tiempo en Vigo mañana", "vigo/1" }, new[] { "¿va a llover?", "/0,1" },
      new[] { "¿va a llover este finde en Cádiz?", "cadiz/5,6" }, new[] { "qué tal día hace mañana en la Pedriza para subir", "la pedriza/1/fuera" }, new[] { "¿hace buen día para salir a correr?", "/0,1/fuera" }, new[] { "¿puedo subir al Teide pasado mañana?", "teide/2/fuera" }, new[] { "¿hace frío en León?", "leon/0,1" },
      new[] { "qué temperatura hay en Sevilla", "sevilla/0,1" }, new[] { "qué temperatura tiene mi pc", "-" }, new[] { "hace calor el ordenador", "-" }, new[] { "qué tiempo lleva encendido", "-" }, new[] { "por qué llueve", "-" }, new[] { "cuánto tiempo tarda en cocerse un huevo", "-" }, new[] { "qué día es mañana", "-" } })
      Comprobar(cieloDe(p[0]) == p[1], "El tiempo: «" + p[0] + "» → " + cieloDe(p[0]));
    Func<string, Dictionary<string, object>> js = Internet.Json;
    var dosDias = js("{\"elevation\":2207,\"current\":{\"temperature_2m\":1.6,\"weather_code\":2},\"daily\":{\"weather_code\":[3,75],\"temperature_2m_max\":[5.7,-1],\"temperature_2m_min\":[-0.3,-8.6],\"apparent_temperature_min\":[-2,-19],\"precipitation_probability_max\":[0,null],\"snowfall_sum\":[0,12.5],\"wind_speed_10m_max\":[10,60],\"wind_gusts_10m_max\":[20,95],\"sunrise\":[\"2026-12-28T08:37\",\"2026-12-29T08:37\"],\"sunset\":[\"2026-12-28T17:55\",\"2026-12-29T17:56\"]}}");
    var monte = Clima.Contar(new Lugar_ { Nombre = "La Maliciosa", Monte = true }, dosDias, new List<int> { 0, 1, 9 }, true, false, lunes);
    Comprobar(monte.StartsWith("La Maliciosa (2207 m):\nAhora: 2 °C, algo de nubes.\nHoy: nublado, entre 0 y 6 °C, 0 % de lluvia, rachas de hasta 20 km/h. Luz de 08:37 a 17:55. Pinta buen día.") && monte.Contains("Mañana: nieve, entre -9 y -1 °C, 0 % de lluvia, 12,5 cm de nieve, rachas de hasta 95 km/h y sensación de -19 °C") && monte.Contains("Mejor otro día: viento fuerte, nieve y mucho frío.") && monte.Contains("aviso de montaña"), "Dice si es buen día para subir y por qué");
    var sitios = js("{\"results\":[{\"name\":\"Aneto\",\"latitude\":42.5,\"longitude\":0.7,\"elevation\":1326,\"feature_code\":\"PPL\"},{\"name\":\"Pico Aneto\",\"latitude\":42.6,\"longitude\":0.65,\"elevation\":3404,\"feature_code\":\"PK\"}]}");
    Comprobar(Clima.DeMeteo(sitios, true).Nombre == "Pico Aneto" && Clima.DeMeteo(sitios, false).Pueblo && Clima.DeMeteo(js("{}"), false) == null &&
      Clima.DePhoton(js("{\"features\":[{\"geometry\":{\"coordinates\":[1,2]},\"properties\":{\"name\":\"Teide\",\"osm_key\":\"amenity\",\"osm_value\":\"bar\"}},{\"geometry\":{\"coordinates\":[-16.6,28.2]},\"properties\":{\"name\":\"Teide\",\"osm_key\":\"natural\",\"osm_value\":\"volcano\"}}]}")).Lat == 28.2, "Para subir busca la montaña, no el pueblo ni el bar que se llaman igual");
    // Lo que contestan la gráfica y un disco, con la forma que documenta Microsoft
    var gr = new byte[64]; BitConverter.GetBytes(1450u).CopyTo(gr, 48); BitConverter.GetBytes(505u).CopyTo(gr, 52); BitConverter.GetBytes(615u).CopyTo(gr, 56);
    var di = new byte[40]; BitConverter.GetBytes((short)80).CopyTo(di, 10); BitConverter.GetBytes((ushort)1).CopyTo(di, 12); BitConverter.GetBytes((short)83).CopyTo(di, 26);
    Comprobar(Calor.DeGrafica(gr).Dice == "62 °C · 1450 rpm · consumo al 50 %" && Calor.DeGrafica(new byte[64]) == null && Calor.DeGrafica(null) == null && Calor.DeDisco(di, "X").Dice == "83 °C, demasiado" && Calor.DeDisco(new byte[40], "") == null, "Lee la temperatura de la gráfica y del disco, y no enseña un cero");
    foreach (var x in new[] { new[] { "en madrid", "el tiempo en madrid hoy" }, new[] { "Alcalá de Henares", "el tiempo en alcala de henares hoy" }, new[] { "mañana en Vigo", "el tiempo en vigo manana" }, new[] { "cuéntame un chiste", "-" }, new[] { "no", "-" }, new[] { "¿quién es Messi?", "-" } })
      Comprobar((Clima.Respuesta(x[0], "que tiempo hace hoy") ?? "-") == x[1], "«¿En qué sitio?» → «" + x[0] + "»: " + (Clima.Respuesta(x[0], "que tiempo hace hoy") ?? "otra cosa"));
    var charlado = new[] { "Me llamo Ana", "Hola, Ana.", "¿capital de Francia?", "París.", "¿y cuántos habitantes tiene?" }.Select((t, n) => new Turno { Mio = n % 2 == 0, Texto = t }).ToList();
    var recuerda = Cerebro.Memoria(charlado, TimeSpan.FromMinutes(1));
    var largos = Enumerable.Range(0, 40).Select(n => new Turno { Mio = n % 2 == 0, Texto = new string('x', 900) }).ToList();
    Comprobar(recuerda.Count == 4 && recuerda[0].Item2 == "Me llamo Ana" && Cerebro.Memoria(charlado, TimeSpan.FromHours(2)).Count == 0 && Cerebro.Memoria(largos, TimeSpan.Zero).Sum(x => x.Item2.Length) <= 1604, "«Chat» recuerda lo que se está hablando, con un tope");
    Comprobar(IA.Consulta("¿y cuántos habitantes tiene?", recuerda, true) == "¿capital de Francia? ¿y cuántos habitantes tiene?" && IA.Consulta("explícalo mejor", recuerda, true) == null && IA.Consulta("quién es Messi", recuerda, true) == "quién es Messi" && IA.Consulta("quién es Messi", recuerda, false) == null, "Busca en internet con lo que se estaba hablando");
    Comprobar(!Internet.Toca("me llamo Ana y vivo en León") && !Internet.Toca("¿cómo me llamo?") && Internet.Toca("quién es Messi"), "Lo que cuentas de ti no se busca en internet");
    foreach (var x in new[] { "¿quién ganó la liga?", "¿cuánto mide la torre Eiffel?", "¿por qué el cielo es azul?", "¿qué me recomiendas para cenar?", "¿cuándo sale la próxima película de Marvel?", "¿cómo se hace una tortilla de patatas?", "¿qué es un agujero negro?", "¿cuál es la capital de Australia?", "¿dónde nació Cervantes?", "¿cuánto cuesta un vuelo a Roma?" }) {
      var ide = Cerebro.Entender(x);
      Comprobar(Cerebro.DeTodo(x) && ide.Accion == null && ide.Guia == null, "Es una pregunta cualquiera, no una orden: «" + x + "»" + (ide.Accion != null ? " → " + ide.Accion.Id : ide.Guia != null ? " → guía" : ""));
    }
    Comprobar(new[] { "¿por qué me va lento el pc?", "¿cómo quito la islita?", "¿qué gráfica tengo?", "¿cómo cambio el fondo?", "¿qué programas se abren solos?", "¿qué me quita rendimiento?" }.All(x => !Cerebro.DeTodo(x)), "Lo del equipo sigue siendo del equipo");
    Comprobar(IA.Hilos(4) == 2 && IA.Hilos(8) == 3 && IA.Hilos(12) == 5 && IA.Hilos(32) == 8 && IA.Hilos(1) == 2, "La IA deja núcleos libres");
    // Dos chats que no se mezclan
    bool eraGeneral = Cerebro.General;
    Cerebro.Cambiar(false); Cerebro.Olvidar(); Cerebro.Contestar("del pc"); Cerebro.Cambiar(true); Cerebro.Contestar("de la calle");
    bool separados = Cerebro.Turnos.Count == 1 && Cerebro.Turnos[0].Texto == "de la calle" && Cerebro.Entender("por qué va lento el fútbol").Accion == null && Cerebro.Entender("va lento").Guia == null && Cerebro.Entender("qué tiempo hace en Vigo").Segura && Cerebro.Entender("libera espacio").Segura;
    Cerebro.Olvidar(true); separados &= Cerebro.Turnos.Count == 0; Cerebro.Cambiar(false); separados &= Cerebro.Turnos.Count == 1; Cerebro.Olvidar();
    Comprobar(separados && !File.Exists(Entorno.Ruta("charla-general.json")), "El chat del PC y el de preguntas van por separado");
    Cerebro.Cambiar(eraGeneral);
    // Datos conocidos del estándar: «HELLO WORLD» en 1-M y los bits de formato de L con la máscara 0.
    var ecc = Qr.Resto(new byte[] { 32, 91, 11, 120, 209, 114, 220, 77, 67, 64, 236, 17, 236, 17, 236, 17 }, 10);
    Comprobar(String.Join(" ", ecc) == "196 35 39 119 235 215 231 226 93 23" && Qr.Formato(0) == 0x77C4 && Qr.Formato(4) == 0x662F, "El código QR calcula bien su corrección y su formato");
    foreach (var t in new[] { "hola", "http://192.168.1.123:54321/0123456789abcdef01234567", new string('x', 130) }) Comprobar(LeerQr(Qr.Crear(t)) == t, "El código QR se vuelve a leer igual (" + t.Length + " letras)");
    d = Falsa("caja-movil");
    var envio = Crear(d, "foto ñ.jpg", 70000, 9);
    var llegada = Path.Combine(d, "llega"); Directory.CreateDirectory(llegada);
    string llego = null;
    using (var s = new Pasarela(System.Net.IPAddress.Loopback, new[] { envio }, llegada, x => llego = x))
    using (var c = new System.Net.WebClient { Encoding = System.Text.Encoding.UTF8, Proxy = null }) {
      var url = "http://127.0.0.1:" + s.Puerto + "/";
      Func<string, bool> cerrado = x => { try { c.DownloadData(url + x); return false; } catch (System.Net.WebException ex) { return ex.Response != null && ((System.Net.HttpWebResponse)ex.Response).StatusCode == System.Net.HttpStatusCode.NotFound; } };
      Comprobar(cerrado("") && cerrado("0000/bajar/0") && cerrado(s.Clave + "/bajar/1") && cerrado(s.Clave + "/bajar/..%2f..%2fx"), "Sin la clave, o pidiendo otra cosa, el móvil no ve nada");
      try { c.UploadData(url + "0000/subir/x.txt", new byte[] { 1 }); Comprobar(false, "Subir sin la clave se rechaza"); }
      catch (System.Net.WebException ex) { Comprobar(ex.Response != null && ((System.Net.HttpWebResponse)ex.Response).StatusCode == System.Net.HttpStatusCode.NotFound, "Subir sin la clave se rechaza con una respuesta clara"); }
      using (var t = new System.Net.Sockets.TcpClient("127.0.0.1", s.Puerto)) {
        var b = System.Text.Encoding.ASCII.GetBytes("GET /" + s.Clave + " HTTP/1.1\r\n" + String.Concat(Enumerable.Repeat("X: 1\r\n", 101)));
        string contesta = ""; try { t.GetStream().Write(b, 0, b.Length); contesta = new StreamReader(t.GetStream()).ReadToEnd(); } catch (IOException) { }
        Comprobar(contesta == "", "Una petición sin fin se corta");
      }
      var llenos = Enumerable.Range(0, 16).Select(i => new System.Net.Sockets.TcpClient("127.0.0.1", s.Puerto)).ToList();
      bool fuera = false; using (var t = new System.Net.Sockets.TcpClient("127.0.0.1", s.Puerto)) { t.ReceiveTimeout = 8000; try { fuera = t.GetStream().ReadByte() < 0; } catch (IOException ex) { fuera = !(ex.InnerException is System.Net.Sockets.SocketException) || ((System.Net.Sockets.SocketException)ex.InnerException).SocketErrorCode != System.Net.Sockets.SocketError.TimedOut; } }
      foreach (var t in llenos) t.Close();
      System.Threading.Thread.Sleep(300);
      Comprobar(fuera, "Con demasiadas conexiones a la vez, las de más se cierran");
      Comprobar(c.DownloadString(url + s.Clave).Contains(System.Net.WebUtility.HtmlEncode("foto ñ.jpg")) && c.DownloadData(url + s.Clave + "/bajar/0").SequenceEqual(File.ReadAllBytes(envio)), "El móvil ve y baja el archivo elegido");
      // A mano: .NET arregla la dirección antes de enviarla y no llegaría la trampa.
      using (var t = new System.Net.Sockets.TcpClient("127.0.0.1", s.Puerto)) {
        var b = System.Text.Encoding.ASCII.GetBytes("POST /" + s.Clave + "/subir/..%5C..%5Cfuera.txt HTTP/1.1\r\nContent-Length: 3\r\n\r\nabc");
        t.GetStream().Write(b, 0, b.Length); new StreamReader(t.GetStream()).ReadToEnd();
      }
      c.UploadData(url + s.Clave + "/subir/" + Uri.EscapeDataString("fuera.txt"), new byte[] { 4 });
      Comprobar(File.ReadAllBytes(Path.Combine(llegada, "fuera.txt")).Length == 3 && File.Exists(Path.Combine(llegada, "fuera (2).txt")) && !File.Exists(Path.Combine(d, "fuera.txt")) && llego != null, "Lo que manda el móvil cae en su carpeta y no pisa nada");
    }
    Comprobar(Pasarela.Nombre("con.txt") == "archivo_con.txt" && Pasarela.Nombre("../a<b>.png") == "a_b_.png" && Pasarela.Nombre("") == "archivo_", "Los nombres raros se arreglan");
    Comprobar(Recomendados.Todos.Select(t => t[1]).Distinct().Count() == Recomendados.Todos.Length, "Los programas recomendados no se repiten");

    // ---------- asistente ----------
    foreach (var c in new[] { "abre la configuración de Windows|config-windows", "resumen de la semana|semana", "qué has cambiado|hecho", "me sale el error 0x80070005|error", "qué significa DRIVER_IRQL_NOT_LESS_OR_EQUAL|error", "quién usa la cámara|camara", "cuántas horas he jugado|jugado", "traduce hello my friend|traducir", "pon luz cálida|luz-calida", "qué atajos hay|atajos", "dónde está el ratón|raton-donde", "juega en silencio|silencio-jugar", "qué ha crecido el disco|crecer", "cuánto espacio me queda|disco", "abre el traductor|abrir", "cierra discord|cerrar" }) {
      var p = c.Split('|'); var e = Acciones.Exacta(p[0]);
      Comprobar(e != null && e.Accion.Id == p[1], "«" + p[0] + "» → " + (e == null ? "nada" : e.Accion.Id));
    }
    Comprobar(Semana.Indice("'; DROP \" x", 3) != null, "Buscar dentro de los documentos aguanta cualquier texto");

    // ---------- ventanas ----------
    Comprobar(Mover.Repartos.All(r => Math.Abs(r.Value.Sum(z => z.Width * z.Height) - 1) < 0.001) && Mover.Zona(Mover.Repartos["Dos mitades"], 0.7, 0.5) == 1 && Mover.Zona(Mover.Repartos["Dos mitades"], 0.7, 1.5) == -1, "Los repartos de ventanas llenan la pantalla");
    var izq = Mover.Pixeles(new System.Drawing.Rectangle(0, 0, 1367, 700), new Rect(0, 0, 0.5, 1)); var der = Mover.Pixeles(new System.Drawing.Rectangle(0, 0, 1367, 700), new Rect(0.5, 0, 0.5, 1));
    Comprobar(izq.Right == der.Left && der.Right == 1367, "Dos mitades encajan sin hueco aunque el ancho sea impar");
  }
}
