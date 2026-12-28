// Pasar archivos entre el PC y el móvil por el wifi de casa: se lee un código con la cámara y ya. Sin cuentas ni nube.
// Solo funciona con la ventana abierta, solo desde la red local, solo con la clave del código y solo con los archivos elegidos.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

// Código QR: modo de bytes, corrección baja, versiones 1 a 6 (134 letras). Sobra para una dirección.
static class Qr {
  static readonly int[] Datos = { 19, 34, 55, 80, 108, 136 }, Correccion = { 7, 10, 15, 20, 26, 18 }, Bloques = { 1, 1, 1, 1, 1, 2 };
  static readonly byte[] Exp = new byte[512], Log = new byte[256];
  static Qr() { int x = 1; for (int i = 0; i < 255; i++) { Exp[i] = Exp[i + 255] = (byte)x; Log[x] = (byte)i; x <<= 1; if (x > 255) x ^= 0x11D; } }
  static byte Por(byte a, byte b) { return a == 0 || b == 0 ? (byte)0 : Exp[Log[a] + Log[b]]; }
  public static byte[] Resto(byte[] datos, int n) {
    var g = new byte[] { 1 };
    for (int i = 0; i < n; i++) { var h = new byte[g.Length + 1]; for (int j = 0; j < g.Length; j++) { h[j] ^= g[j]; h[j + 1] ^= Por(g[j], Exp[i]); } g = h; }
    var r = new byte[datos.Length + n];
    datos.CopyTo(r, 0);
    for (int i = 0; i < datos.Length; i++) { var c = r[i]; if (c != 0) for (int j = 0; j < g.Length; j++) r[i + j] ^= Por(g[j], c); }
    return r.Skip(datos.Length).ToArray();
  }
  // Quince bits: nivel L (01) y máscara, con su corrección.
  public static int Formato(int mascara) { int d = 8 | mascara, r = d << 10; for (int i = 14; i >= 10; i--) if ((r >> i & 1) != 0) r ^= 0x537 << i - 10; return (d << 10 | r) ^ 0x5412; }
  static bool Mascara(int m, int f, int c) {
    switch (m) {
      case 0: return (f + c) % 2 == 0; case 1: return f % 2 == 0; case 2: return c % 3 == 0; case 3: return (f + c) % 3 == 0;
      case 4: return (f / 2 + c / 3) % 2 == 0; case 5: return f * c % 2 + f * c % 3 == 0; case 6: return (f * c % 2 + f * c % 3) % 2 == 0; default: return ((f + c) % 2 + f * c % 3) % 2 == 0;
    }
  }
  public static bool[,] Crear(string texto) {
    var b = Encoding.UTF8.GetBytes(texto);
    int v = Enumerable.Range(1, 6).FirstOrDefault(x => Datos[x - 1] >= b.Length + 2);
    if (v == 0) throw new ArgumentException("Es demasiado largo para un código.");
    var bits = new List<bool>();
    Action<int, int> mete = (n, cuantos) => { for (int i = cuantos - 1; i >= 0; i--) bits.Add((n >> i & 1) != 0); };
    mete(4, 4); mete(b.Length, 8); foreach (var x in b) mete(x, 8);
    int total = Datos[v - 1] * 8;
    for (int i = 0; i < 4 && bits.Count < total; i++) bits.Add(false);
    while (bits.Count % 8 != 0) bits.Add(false);
    for (int i = 0; bits.Count < total; i++) mete(i % 2 == 0 ? 0xEC : 0x11, 8);
    var todo = Enumerable.Range(0, Datos[v - 1]).Select(i => (byte)Enumerable.Range(0, 8).Sum(j => bits[i * 8 + j] ? 128 >> j : 0)).ToArray();
    // Los bloques van intercalados: primero los datos de todos, luego la corrección de todos.
    int nb = Bloques[v - 1], lb = todo.Length / nb;
    var partes = Enumerable.Range(0, nb).Select(i => todo.Skip(i * lb).Take(lb).ToArray()).ToList();
    var ec = partes.Select(p => Resto(p, Correccion[v - 1])).ToList();
    var final = new List<byte>();
    for (int i = 0; i < lb; i++) foreach (var p in partes) final.Add(p[i]);
    for (int i = 0; i < Correccion[v - 1]; i++) foreach (var p in ec) final.Add(p[i]);

    int l = 17 + 4 * v;
    var m = new bool[l, l]; var fijo = new bool[l, l];
    Action<int, int, bool> pon = (f, c, n) => { if (f >= 0 && c >= 0 && f < l && c < l) { m[f, c] = n; fijo[f, c] = true; } };
    foreach (var e in new[] { new[] { 3, 3 }, new[] { 3, l - 4 }, new[] { l - 4, 3 } })
      for (int f = -4; f <= 4; f++) for (int c = -4; c <= 4; c++) { int d = Math.Max(Math.Abs(f), Math.Abs(c)); pon(e[0] + f, e[1] + c, d != 2 && d != 4); }
    if (v > 1) for (int f = -2; f <= 2; f++) for (int c = -2; c <= 2; c++) pon(l - 7 + f, l - 7 + c, Math.Max(Math.Abs(f), Math.Abs(c)) != 1);
    for (int i = 8; i < l - 8; i++) { pon(6, i, i % 2 == 0); pon(i, 6, i % 2 == 0); }
    for (int i = 0; i < 9; i++) { if (i != 6) { fijo[8, i] = true; fijo[i, 8] = true; } if (i < 8) { fijo[8, l - 1 - i] = true; fijo[l - 1 - i, 8] = true; } }
    int k = 0;
    bool sube = true;
    for (int c = l - 1; c > 0; c -= 2, sube = !sube) {
      if (c == 6) c--;
      for (int i = 0; i < l; i++) for (int j = 0; j < 2; j++) {
        int f = sube ? l - 1 - i : i;
        if (fijo[f, c - j]) continue;
        m[f, c - j] = k < final.Count * 8 && (final[k / 8] >> 7 - k % 8 & 1) != 0;
        k++;
      }
    }
    bool[,] mejor = null; int menos = int.MaxValue;
    for (int x = 0; x < 8; x++) {
      var p = (bool[,])m.Clone();
      for (int f = 0; f < l; f++) for (int c = 0; c < l; c++) if (!fijo[f, c] && Mascara(x, f, c)) p[f, c] = !p[f, c];
      int fo = Formato(x);
      Func<int, bool> bit = i => (fo >> i & 1) != 0;
      for (int i = 0; i < 6; i++) { p[8, i] = bit(14 - i); p[i, 8] = bit(i); }
      p[8, 7] = bit(8); p[8, 8] = bit(7); p[7, 8] = bit(6);
      for (int i = 0; i < 8; i++) p[8, l - 1 - i] = bit(i);
      for (int i = 0; i < 7; i++) p[l - 1 - i, 8] = bit(14 - i);
      p[l - 8, 8] = true;
      int n = Castigo(p, l);
      if (n < menos) { menos = n; mejor = p; }
    }
    return mejor;
  }
  static int Castigo(bool[,] p, int l) {
    int n = 0, negros = 0;
    for (int f = 0; f < l; f++) {
      int a = 1, b = 1;
      for (int c = 0; c < l; c++) {
        if (p[f, c]) negros++;
        if (c > 0) { if (p[f, c] == p[f, c - 1]) { a++; if (a == 5) n += 3; else if (a > 5) n++; } else a = 1; if (p[c, f] == p[c - 1, f]) { b++; if (b == 5) n += 3; else if (b > 5) n++; } else b = 1; }
        if (f > 0 && c > 0 && p[f, c] == p[f - 1, c] && p[f, c] == p[f, c - 1] && p[f, c] == p[f - 1, c - 1]) n += 3;
      }
    }
    return n + Math.Abs(negros * 20 / (l * l) - 10) * 10;
  }
  public static FrameworkElement Dibujo(string texto, double lado) {
    var m = Crear(texto); int l = m.GetLength(0);
    var g = new StreamGeometry();
    using (var c = g.Open()) for (int f = 0; f < l; f++) for (int x = 0; x < l; x++) if (m[f, x]) { c.BeginFigure(new Point(x, f), true, true); c.PolyLineTo(new[] { new Point(x + 1, f), new Point(x + 1, f + 1), new Point(x, f + 1) }, false, false); }
    // Siempre negro sobre blanco y con su margen: con los colores al revés muchos móviles no lo leen.
    return new Border { Background = Brushes.White, Padding = new Thickness(lado / l * 4), CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Left,
      Child = new System.Windows.Shapes.Path { Data = g, Fill = Brushes.Black, Width = lado, Height = lado, Stretch = Stretch.Uniform, SnapsToDevicePixels = true } };
  }
}

// El servidor mínimo: enseña los archivos elegidos y recibe los que mande el móvil.
sealed class Pasarela : IDisposable {
  readonly TcpListener oido;
  public readonly string Clave;
  public readonly int Puerto;
  readonly List<string> archivos;
  readonly string destino;
  readonly Action<string> recibido;
  volatile bool cerrada;
  int dentro;   // conexiones a la vez: alguien de la misma red no puede ocupar el equipo abriendo miles
  public Pasarela(IPAddress donde, IEnumerable<string> archivos, string destino, Action<string> recibido) {
    this.archivos = archivos.ToList(); this.destino = destino; this.recibido = recibido;
    var b = new byte[12];
    using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
    Clave = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant();
    oido = new TcpListener(donde, 0);
    oido.Start(8);
    Puerto = ((IPEndPoint)oido.LocalEndpoint).Port;
    new Thread(Escuchar) { IsBackground = true }.Start();
  }
  public void Dispose() { cerrada = true; oido.Stop(); }
  void Escuchar() {
    while (!cerrada) {
      TcpClient c;
      try { c = oido.AcceptTcpClient(); } catch (SocketException) { return; } catch (ObjectDisposedException) { return; }
      if (Interlocked.Increment(ref dentro) > 16) { Interlocked.Decrement(ref dentro); c.Close(); continue; }
      new Thread(() => {
        using (c) try { Atender(c); } catch (Exception ex) { if (!(ex is IOException || ex is SocketException)) Registro.Anotar("Móvil: " + ex.Message); } finally { Interlocked.Decrement(ref dentro); }
      }) { IsBackground = true }.Start();
    }
  }
  static string Linea(Stream s) {
    var b = new List<byte>();
    for (int x; (x = s.ReadByte()) >= 0 && x != 10;) { if (b.Count > 8192) throw new IOException("Demasiado largo."); if (x != 13) b.Add((byte)x); }
    return Encoding.UTF8.GetString(b.ToArray());
  }
  static void Responder(Stream s, string estado, string tipo, byte[] que) {
    var c = Encoding.ASCII.GetBytes("HTTP/1.1 " + estado + "\r\nContent-Type: " + tipo + "\r\nContent-Length: " + que.Length + "\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");
    s.Write(c, 0, c.Length); s.Write(que, 0, que.Length);
  }
  // Nombre sin carpetas ni signos raros: lo que mande el móvil solo puede caer en la carpeta elegida.
  public static string Nombre(string s) {
    var n = Regex.Replace((s ?? "").Split('/', '\\').Last(), "[\\x00-\\x1f<>:\"/\\\\|?*]", "_").Trim(' ', '.');
    if (n.Length == 0 || Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) n = "archivo_" + n;
    return n.Length > 120 ? n.Substring(0, 100) + Path.GetExtension(n) : n;
  }
  void Atender(TcpClient c) {
    c.ReceiveTimeout = c.SendTimeout = 30000;
    // Se lee con reserva y se escribe directo: escribir con algo aún sin leer en la reserva da error.
    using (var red = c.GetStream())
    using (var s = new BufferedStream(red, 1 << 16)) {
      var p = Linea(s).Split(' ');
      long largo = 0;
      int lineas = 0;
      for (string l; (l = Linea(s)).Length > 0;) if (++lineas > 100) return; else if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) long.TryParse(l.Substring(15).Trim(), out largo);
      if (p.Length < 2) return;
      var ruta = p[1].Split('?')[0].Trim('/').Split('/');
      if (ruta[0] != Clave) { Responder(red, "404 Not Found", "text/plain", Encoding.ASCII.GetBytes("No.")); return; }
      int n;
      if (p[0] == "POST" && ruta.Length == 3 && ruta[1] == "subir") {
        if (largo <= 0 || largo > 20L << 30 || largo > new DriveInfo(Path.GetPathRoot(destino)).AvailableFreeSpace - (1L << 30)) { Responder(red, "413 Payload Too Large", "text/plain", Encoding.UTF8.GetBytes("No cabe.")); return; }
        var nombre = Nombre(Uri.UnescapeDataString(ruta[2]));
        var f = Archivos.Libre(Path.Combine(destino, nombre));
        try {
          using (var a = new FileStream(f, FileMode.CreateNew)) {
            var t = new byte[1 << 16];
            for (long van = 0; van < largo;) { int x = s.Read(t, 0, (int)Math.Min(t.Length, largo - van)); if (x == 0) throw new IOException("Se ha cortado."); a.Write(t, 0, x); van += x; }
          }
        } catch (IOException) { File.Delete(f); throw; }
        // La marca de «vino de fuera»: Windows avisará antes de abrir un programa.
        try { File.WriteAllText(f + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); } catch (Exception ex) { if (!(ex is IOException || ex is NotSupportedException || ex is ArgumentException)) throw; }
        if (recibido != null) recibido(f);
        Responder(red, "200 OK", "text/plain", Encoding.ASCII.GetBytes("ok"));
      } else if (p[0] == "GET" && ruta.Length == 3 && ruta[1] == "bajar" && int.TryParse(ruta[2], out n) && n >= 0 && n < archivos.Count && File.Exists(archivos[n])) {
        using (var a = new FileStream(archivos[n], FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
          var cab = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: " + a.Length + "\r\nContent-Disposition: attachment; filename*=UTF-8''" + Uri.EscapeDataString(Path.GetFileName(archivos[n])) + "\r\nConnection: close\r\n\r\n");
          red.Write(cab, 0, cab.Length);
          a.CopyTo(red, 1 << 16);
        }
      } else if (p[0] == "GET" && ruta.Length == 1) Responder(red, "200 OK", "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Pagina()));
      else Responder(red, "404 Not Found", "text/plain", Encoding.ASCII.GetBytes("No."));
    }
  }
  string Pagina() {
    var l = String.Join("", archivos.Select((f, i) => "<a class=f href=\"/" + Clave + "/bajar/" + i + "\">" + WebUtility.HtmlEncode(Path.GetFileName(f)) + "<small>" + Espacio.Tam(File.Exists(f) ? new FileInfo(f).Length : 0) + "</small></a>"));
    return "<!doctype html><html lang=es><meta charset=utf-8><meta name=viewport content=\"width=device-width,initial-scale=1\"><title>Horizon PC</title><style>:root{color-scheme:light dark}body{font:17px system-ui;margin:0 auto;max-width:560px;padding:24px;background:Canvas;color:CanvasText}h1{font-size:24px}h2{font-size:17px;margin-top:30px}" +
      ".f,label{display:block;padding:16px;margin:8px 0;border-radius:12px;background:color-mix(in srgb,CanvasText 8%,Canvas);color:inherit;text-decoration:none;overflow-wrap:anywhere}small{display:block;opacity:.7}label{background:#0067c0;color:#fff;text-align:center}input{position:absolute;opacity:0}</style><h1>Horizon PC</h1>" +
      "<h2>Del ordenador al móvil</h2>" + (l.Length > 0 ? l : "<p>No hay ningún archivo elegido.") + "<h2>Del móvil al ordenador</h2><label>Elegir fotos o archivos<input type=file multiple id=e></label><p id=t role=status></p><script>const t=document.getElementById('t');document.getElementById('e').onchange=async e=>{let n=0,a=[...e.target.files];" +
      "for(const f of a){t.textContent='Enviando '+(n+1)+' de '+a.length+': '+f.name;try{const r=await fetch('/" + Clave + "/subir/'+encodeURIComponent(f.name),{method:'POST',body:f});if(!r.ok)throw 0;n++}catch(x){t.textContent='No se ha podido enviar '+f.name;return}}t.textContent=n+(n==1?' archivo enviado.':' archivos enviados.')}</script></html>";
  }
}

// El cortafuegos de Windows corta lo que llega de fuera sin decirlo: sin una regla, el móvil se queda esperando.
static class Paso {
  const string Regla = "Horizon PC: pasar archivos al móvil";
  static string Yo { get { return Process.GetCurrentProcess().MainModule.FileName; } }
  // ¿Deja pasar a este programa en la red en la que se está? Solo mira.
  public static bool Abierto() {
    dynamic fw = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
    int redes = fw.CurrentProfileTypes;
    var l = new List<int[]>();
    foreach (dynamic r in fw.Rules)
      if (String.Equals(Environment.ExpandEnvironmentVariables((string)r.ApplicationName ?? ""), Yo, StringComparison.OrdinalIgnoreCase) && r.Enabled && (int)r.Direction == 1) l.Add(new[] { (int)r.Action, (int)r.Profiles, (int)r.Protocol });
    int activas = 0;
    foreach (var p in new[] { 1, 2, 4 }) if ((redes & p) != 0 && (bool)fw.FirewallEnabled[p]) activas |= p;
    return Deja(l, activas);
  }
  // Cada regla: 0 bloquea o 1 permite, en qué redes y para qué protocolo (6 = TCP, 256 = todos). Bloquear manda siempre.
  public static bool Deja(List<int[]> reglas, int redes) {
    var l = reglas.Where(r => r[2] == 6 || r[2] == 256).ToList();
    return !l.Any(r => r[0] == 0 && (r[1] & redes) != 0) && (l.Where(r => r[0] == 1).Aggregate(0, (a, r) => a | r[1]) & redes) == redes;
  }
  // Con permiso de administrador. Solo Horizonte, solo desde la misma red; quita antes los bloqueos que deja decir «Cancelar» a Windows.
  public static void Poner(bool si) {
    try { Proc.Salida("netsh.exe", "advfirewall firewall delete rule name=all dir=in program=\"" + Yo + "\"", 20000); } catch (InvalidOperationException) { }   // no había ninguna
    if (si) Proc.Salida("netsh.exe", "advfirewall firewall add rule name=\"" + Regla + "\" dir=in action=allow protocol=TCP remoteip=localsubnet profile=any program=\"" + Yo + "\"", 20000);
    Registro.Anotar(si ? "Cortafuegos: se deja llegar al móvil." : "Cortafuegos: permiso quitado.");
  }
}

static class Telefono {
  // Las redes de mentira (máquinas virtuales, VPN) tienen dirección, pero el móvil no llega a ellas.
  static readonly Regex DeMentira = new Regex(@"VirtualBox|VMware|vEthernet|Hyper-V Virtual|WSL|Radmin|Hamachi|ZeroTier|Tailscale|VPN|\bTAP\b|Wintun|WireGuard", RegexOptions.IgnoreCase);
  public static bool Virtual(string nombre) { return DeMentira.IsMatch(nombre); }
  // La dirección de este equipo en la red de casa; null sin red.
  public static IPAddress Casa() {
    foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel).OrderBy(n => Virtual(n.Name + " " + n.Description)).ThenByDescending(n => n.GetIPProperties().GatewayAddresses.Count))
      foreach (var a in n.GetIPProperties().UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && Vigia.Casa(a.Address)) return a.Address;
    return null;
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Pasar cosas al móvil");
    var texto = Ui.Texto(en, "Elige qué quieres enviar, o nada si solo vas a recibir. El móvil tiene que estar en tu mismo wifi.");
    var elegidos = new List<string>();
    var lista = new StackPanel();
    en.Children.Add(lista);
    var f = new WrapPanel();
    en.Children.Add(f);
    var sitio = new StackPanel();
    en.Children.Add(sitio);
    Pasarela abierta = null;
    Action cerrar = () => { if (abierta != null) { abierta.Dispose(); abierta = null; } sitio.Children.Clear(); };
    Button abrir = null;
    Ui.Boton(f, "Elegir archivos…", () => {
      var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true };
      if (d.ShowDialog() != true) return;
      foreach (var x in d.FileNames.Except(elegidos)) { elegidos.Add(x); lista.Children.Add(new TextBlock { Text = "• " + Path.GetFileName(x), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 0, 4) }); }
      cerrar(); abrir.Content = "Mostrar el código";
    });
    Action mostrar = null;
    abrir = Ui.Boton(f, "Mostrar el código", async () => {
      if (abierta != null) { cerrar(); abrir.Content = "Mostrar el código"; return; }
      cerrar();
      abrir.IsEnabled = false;
      bool pasa = true;
      try { pasa = await System.Threading.Tasks.Task.Run(() => Paso.Abierto()); } catch (Exception ex) { Registro.Anotar("Cortafuegos: " + ex.Message); }
      abrir.IsEnabled = true;
      if (!en.IsVisible) return;
      if (pasa) { Ui.Intentar(mostrar); return; }
      Ui.Texto(sitio, "El cortafuegos de Windows no deja que el móvil llegue a este equipo. Hay que permitirlo una vez, y Windows te pedirá permiso. Solo vale para Horizon PC y desde tu misma red.");
      Ui.Boton(sitio, "Permitir y mostrar el código", async () => {
        try { await System.Threading.Tasks.Task.Run(() => Nucleo.Elevar("--elevado movil 1")); }
        catch (Exception ex) { Registro.Anotar("Cortafuegos: " + ex.Message); texto.Text = "No se ha dado el permiso, así que el móvil no podrá entrar."; return; }
        if (en.IsVisible) Ui.Intentar(mostrar);
      }).Style = Estilo.De("Principal");
    });
    mostrar = () => {
      cerrar();
      var ip = Casa();
      if (ip == null) { texto.Text = "Este equipo no está en una red de casa. Conéctalo al wifi o al router."; return; }
      var destino = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
      abierta = new Pasarela(ip, elegidos, destino, r => en.Dispatcher.BeginInvoke(new Action(() => Notita.Decir("Ha llegado «" + Path.GetFileName(r) + "» a Descargas."))));
      var url = "http://" + ip + ":" + abierta.Puerto + "/" + abierta.Clave;
      sitio.Children.Add(Qr.Dibujo(url, 190));
      Ui.Texto(sitio, "Apunta con la cámara del móvil y abre la dirección. Lo que mandes desde él llega a Descargas.");
      var a_mano = new TextBox { Text = url, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
      AutomationProperties.SetName(a_mano, "Dirección para el móvil");
      sitio.Children.Add(a_mano);
      Ui.Texto(sitio, "Si no se abre: comprueba que el móvil usa el mismo wifi (no los datos ni la red de invitados). Al cerrar esta ventana deja de funcionar.");
      Ui.Boton(sitio, "Quitar el permiso del cortafuegos", async () => {
        cerrar(); abrir.Content = "Mostrar el código";
        try { await System.Threading.Tasks.Task.Run(() => Nucleo.Elevar("--elevado movil 0")); } catch (Exception ex) { Registro.Anotar("Cortafuegos: " + ex.Message); }
      });
      abrir.Content = "Dejar de compartir";
    };
    en.Unloaded += (s, e) => cerrar();
    Ui.Rotulo(en, "Ver la pantalla del móvil aquí");
    var g = new WrapPanel();
    en.Children.Add(g);
    var scrcpy = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links") })
      .Where(d => d.Trim().Length > 0 && d.IndexOfAny(Path.GetInvalidPathChars()) < 0).Select(d => Path.Combine(d.Trim(), "scrcpy.exe")).FirstOrDefault(File.Exists);
    if (scrcpy != null) Ui.Boton(g, "Abrir scrcpy", () => Process.Start(new ProcessStartInfo(scrcpy) { UseShellExecute = true }).Dispose());
    else Ui.Boton(g, "Instalar scrcpy (Android)", () => Recomendados.Instalar("Genymobile.scrcpy"));
    Ui.Boton(g, "Enlace Móvil de Windows", () => Lanzador.Uri("ms-phone:"));
  }
}

// Programas buenos y gratuitos, instalados con el instalador de Windows desde su fuente oficial.
static class Recomendados {
  public static readonly string[][] Todos = {
    new[] { "Navegar y ver", "VLC", "VideoLAN.VLC", "Abre cualquier vídeo o audio." }, new[] { "Navegar y ver", "Firefox", "Mozilla.Firefox", "Navegador que protege tu privacidad." }, new[] { "Navegar y ver", "uBlock Origin", "https://ublockorigin.com", "Quita anuncios. Se instala en el navegador." },
    new[] { "Trabajar", "LibreOffice", "TheDocumentFoundation.LibreOffice", "Documentos, hojas y presentaciones, compatible con Office." }, new[] { "Trabajar", "7-Zip", "7zip.7zip", "Abre y crea archivos comprimidos." }, new[] { "Trabajar", "Bitwarden", "Bitwarden.Bitwarden", "Guarda tus contraseñas con una sola clave." },
    new[] { "Crear", "OBS Studio", "OBSProject.OBSStudio", "Graba la pantalla o retransmite." }, new[] { "Crear", "Audacity", "Audacity.Audacity", "Graba y corta sonido." }, new[] { "Crear", "paint.net", "dotPDN.PaintDotNet", "Retoca fotos sin complicarse." }, new[] { "Crear", "HandBrake", "HandBrake.HandBrake", "Convierte y encoge vídeos." },
    new[] { "Tu equipo", "Fan Control", "Rem0o.FanControl", "Decide cuándo y cuánto giran los ventiladores." }, new[] { "Tu equipo", "CrystalDiskInfo", "CrystalDewWorld.CrystalDiskInfo", "Todos los detalles de la salud del disco." }, new[] { "Tu equipo", "PowerToys", "Microsoft.PowerToys", "Más herramientas de Microsoft." }, new[] { "Tu equipo", "scrcpy", "Genymobile.scrcpy", "La pantalla de tu Android en el PC." },
    new[] { "Jugar", "Steam", "Valve.Steam", "Tienda y biblioteca de juegos." }, new[] { "Jugar", "MSI Afterburner", "Guru3D.Afterburner", "Ajusta la gráfica. Horizon PC lo configura." }, new[] { "Jugar", "Playnite", "Playnite.Playnite", "Todos tus juegos juntos." },
  };
  // Con la ventana a la vista: se ve qué baja, de dónde y si ha terminado.
  public static void Instalar(string id) {
    if (!Todos.Any(t => t[2] == id) && !Alternativas.Todas.Any(a => a.Destino == id)) throw new InvalidOperationException("No está en la lista.");
    Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c winget install --id " + id + " --exact --source winget & pause") { UseShellExecute = true }).Dispose();
  }
  public static void Vista(Panel en, Ventana v) {
    Ui.Rotulo(en, "Programas recomendados");
    Ui.Texto(en, "Gratuitos y conocidos. «Instalar» usa el instalador de Windows y descarga cada uno de su página oficial. Horizon PC no gana nada con ellos.");
    List<string> hay;
    try { hay = Instalados.Listar().Select(i => i.Nombre).ToList(); } catch (Exception ex) { Registro.Anotar(ex.Message); hay = new List<string>(); }
    foreach (var g in Todos.GroupBy(t => t[0])) {
      Ui.Rotulo(en, g.Key);
      foreach (var t in g) {
        var x = t;
        if (hay.Any(h => h.IndexOf(x[1], StringComparison.OrdinalIgnoreCase) >= 0)) Piezas.Renglon(en, x[1] + "  ✓", x[3] + " Ya lo tienes.");
        else Piezas.Renglon(en, x[1], x[3], x[2].StartsWith("https:", StringComparison.Ordinal) ? Piezas.Acc("\uE774", "Abrir la página de " + x[1], () => Lanzador.Uri(x[2])) : Piezas.Acc("\uE896", "Instalar " + x[1], () => Instalar(x[2])));
      }
    }
  }
}

static partial class Caja {
  // Una pregunta cada vez, con lo que ya hay puesto marcado. Se puede cerrar cuando se quiera.
  static void Primeros(Panel en, Ventana v) { Paso(en, v, 0); }
  public static void Paso(Panel en, Ventana v, int n) {
    en.Children.Clear();
    Action<string, string> cabeza = (t, d) => { en.Children.Add(new TextBlock { Text = t, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 6) }); Ui.Texto(en, d); };
    Action<string[], int, Action<int>> elegir = (textos, puesto, hacer) => {
      var f = new WrapPanel(); en.Children.Add(f);
      for (int i = 0; i < textos.Length; i++) { int k = i; var b = Ui.Boton(f, textos[i], () => { hacer(k); Paso(en, v, n + 1); }); if (i == puesto) b.Style = Estilo.De("Principal"); }
    };
    if (n == 0) {
      var modo = Personalizacion.Opciones.First(o => o.Id == "modo");
      cabeza("¿Claro u oscuro?", "Vale para Horizon PC y para Windows. Oscuro cansa menos la vista de noche.");
      elegir(modo.Valores, modo.Actual(), i => { if (modo.Actual() != i) Personalizacion.Elegir(modo, i); v.Pref.Tema = "Sistema"; v.Pref.Guardar(); Estilo.Aplicar(v.Pref); });
    } else if (n == 1) {
      cabeza("¿Qué tamaño de letra prefieres?", "Grande pone el modo sencillo: letra mayor y solo lo imprescindible en el menú.");
      elegir(new[] { "Normal", "Grande" }, v.Pref.Sencillo ? 1 : 0, i => { v.Pref.Sencillo = i == 1; v.Pref.Guardar(); v.Rehacer(); });
    } else if (n == 2) {
      cabeza("¿Cuánto quieres que hable " + Sol.Actual.Nombre + "?", "Te avisa si algo va mal: calor, poco espacio, un programa que se cuela en el inicio…");
      elegir(Sol.Avisos, Array.IndexOf(Sol.Avisos, Sol.Actual.Avisos), i => Sol.Cambiar(a => a.Avisos = Sol.Avisos[i]));
    } else if (n == 3) {
      cabeza("Tres atajos que lo hacen todo", "Los demás están en la lista de atajos.");
      foreach (var t in new[] { new[] { "Windows", "Abrir programas y buscar cualquier cosa" }, new[] { "Ctrl + Alt + S", "Pedirle algo a " + Sol.Actual.Nombre }, new[] { "Ctrl + Alt + K", "Ver todos los atajos" } }) Piezas.Renglon(en, t[0], t[1]);
      elegir(new[] { "Entendido" }, 0, i => { });
    } else {
      cabeza("Ya está", "Todo esto se cambia cuando quieras en Configuración. Si algo no te gusta, «deshazlo» lo deja como estaba.");
      var f = new WrapPanel(); en.Children.Add(f);
      Ui.Boton(f, "Revisar mi equipo", () => { Window.GetWindow(en).Close(); Cerebro.Cumplir("hacer:revisar", v); }).Style = Estilo.De("Principal");
      Ui.Boton(f, "Programas recomendados", () => Caja.Abrir("recomendados", v));
      Ui.Boton(f, "Volver a empezar", () => Paso(en, v, 0));
    }
    if (n < 4) { var s = Ui.Texto(en, "Paso " + (n + 1) + " de 4"); s.Margin = new Thickness(0, 8, 0, 0); }
  }
  static void InformeFallo(Panel en, Ventana v) {
    Ui.Rotulo(en, "Contar un fallo");
    Ui.Texto(en, "Esto es lo que ayuda a entender qué ha pasado. Tu nombre, el del equipo, correos, direcciones y carpetas van tapados. No se envía nada: tú lo copias y lo mandas a quien quieras.");
    var t = Piezas.Area(en, "Informe del fallo", "", 240);
    t.IsReadOnly = true; t.Text = Semana.Informe();
    var f = new WrapPanel();
    en.Children.Add(f);
    Ui.Boton(f, "Copiar", () => { Piezas.Copiar(t.Text); Notita.Decir("Copiado."); });
  }
}
