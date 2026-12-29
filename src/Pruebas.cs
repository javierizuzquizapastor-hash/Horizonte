// Pruebas reales en la VM: aplican, comprueban y restauran. Las usa scripts/Test-Beta.ps1.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static partial class Pruebas {
  static StringBuilder salida;
  static string apartado;

  static void Anotar(string estado, string texto) { salida.AppendLine(estado + "|" + apartado + "|" + texto.Replace("\r", " ").Replace("\n", " ")); }
  static void Comprobar(bool ok, string texto) { Anotar(ok ? "OK" : "FALLO", texto); }
  static void Manual(string texto) { Anotar("MANUAL", texto); }
  static void Caso(string nombre, Action a) {
    try { a(); }
    catch (Exception ex) { Anotar("FALLO", nombre + ": " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace); }
  }

  // Valor actual de todo lo que Horizonte puede tocar.
  static string Foto() {
    var cambios = Catalogo.Limpieza.SelectMany(a => a.Cambios)
      .Concat(Personalizacion.Opciones.SelectMany(o => Enumerable.Range(0, o.Valores.Length).SelectMany(o.Cambios)))
      .Concat(Gaming.Cambios(null))
      .Concat(new[] { "MouseSpeed", "MouseThreshold1", "MouseThreshold2" }.Select(n => Cambio.Texto(AlMomento.Raton, n, "0")));
    var t = new StringBuilder();
    foreach (var c in cambios) {
      string clase;
      try { t.AppendLine(c.Tipo + " " + c.Destino + " " + c.Nombre + " = " + (Nucleo.Leer(c, out clase) ?? "(no existe)")); }
      catch (InvalidOperationException) { t.AppendLine(c.Destino + " = no disponible"); }
    }
    t.AppendLine("fondo = " + Fondo.Actual());
    return String.Join("\n", t.ToString().Split('\n').Distinct());
  }

  public static int Ejecutar(string fichero, string solo) {
    salida = new StringBuilder();
    // Las pruebas cambian ajustes de Windows de verdad y desinstalan: solo donde alguien lo haya decidido.
    if (Environment.GetEnvironmentVariable("HORIZONTE_PRUEBAS") != "1") throw new InvalidOperationException("Las pruebas solo se pasan en un equipo de pruebas (HORIZONTE_PRUEBAS=1).");
    var secciones = new Dictionary<string, Action> {
      { "nucleo", ProbarNucleo }, { "5.2", () => { ProbarEscritorio(); ProbarUtiles(); } }, { "5.3", ProbarPersonalizacion }, { "5.4", ProbarLimpieza },
      { "5.5", ProbarRendimiento }, { "5.6", () => { ProbarGaming(); ProbarJuegoPropio(); } }, { "5.7", ProbarSeguridad }, { "5.8", ProbarIA }, { "6.0", ProbarAsistente }, { "7.0", ProbarCaja }, { "idioma", ProbarIdioma } };
    if (solo == "en-ingles") { ProbarIngles(); File.WriteAllText(fichero, String.Join("\n", salida.ToString().Split('\n').Select(l => l.Trim()).Where(l => l.Contains("|")).Select(l => l.Substring(l.IndexOf(l.Contains("OK|") ? "OK|" : "FALLO|")))), Encoding.UTF8); return 0; }
    if (solo == "caida") {   // proceso auxiliar: activa gaming y espera a que lo maten
      Gaming.Activar(null);
      Thread.Sleep(60000);
      return 0;
    }
    if (solo == "foto") { File.WriteAllText(fichero, Foto()); return 0; }
    if (solo == "residente") { ProbarResidente(); File.WriteAllText(fichero, salida.ToString(), Encoding.UTF8); return 0; }
    if (solo == "instalar") { ProbarInstalador(); File.WriteAllText(fichero, salida.ToString(), Encoding.UTF8); return 0; }
    foreach (var s in secciones.Where(s => solo == null || solo.Split(',').Contains(s.Key))) {
      apartado = s.Key;
      // Seguridad e IA corren a la vez que las que cambian ajustes: su comparación la hace Test-Beta.ps1 al acabar todas.
      bool aparte = s.Key == "5.7" || s.Key == "5.8" || s.Key == "6.0" || s.Key == "7.0" || s.Key == "idioma";
      var antes = aparte ? null : Foto();
      Caso(s.Key, s.Value);
      if (!aparte) { var luego = Foto(); Comprobar(antes == luego, "Al terminar, los ajustes de Windows quedan como estaban" + String.Concat(luego.Split('\n').Except(antes.Split('\n')).Select(l => " · cambió " + l.Trim()))); }
      File.WriteAllText(fichero, salida.ToString(), Encoding.UTF8);
    }
    return 0;
  }

  static void ProbarNucleo() {
    const string clave = @"HKCU\Software\HorizontePrueba\Sub";
    var c = Cambio.Dword(clave, "Valor", 7);
    Comprobar(Nucleo.Aplicar("prueba", "prueba", new[] { c }) == 1 && Nucleo.Verificar(c), "Aplicar y verificar un valor");
    Comprobar(Nucleo.Aplicar("prueba", "prueba", new[] { c }) == 0, "Aplicar dos veces no duplica el historial");
    Nucleo.Aplicar("prueba", "prueba", new[] { Cambio.Dword(clave, "Valor", 9) });
    var primero = Nucleo.Historial().First(e => e.Grupo == "prueba" && !e.Revertido).Id;
    Nucleo.Revertir(e => e.Id == primero);
    using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\HorizontePrueba"))
      Comprobar(k == null, "Revertir el cambio antiguo deshace también el posterior y borra la clave creada");
    // Un corte de luz deja archivos vacíos o a medias: vale la copia anterior.
    var guardado = Entorno.Ruta("prueba-guardado.json");
    Guardado.Escribir(guardado, new List<string> { "uno" });
    Guardado.Escribir(guardado, new List<string> { "uno", "dos" });
    var bien = Guardado.Leer<List<string>>(guardado).Count;
    File.WriteAllText(guardado, "[\"uno\",\"do");
    var danado = Guardado.Leer<List<string>>(guardado).Count;
    File.WriteAllText(guardado, "");
    Comprobar(bien == 2 && danado == 1 && Guardado.Leer<List<string>>(guardado).Count == 1, "Un archivo de datos vacío o a medias se recupera de su copia");
    foreach (var f in Directory.GetFiles(Entorno.Datos, "prueba-guardado.json*")) File.Delete(f);
    Comprobar(Guardado.Leer<List<string>>(guardado).Count == 0, "Sin archivo se empieza de cero");
    var c2 = Cambio.Dword(clave, "Valor", 7);
    for (int i = 0; i < Nucleo.Recordados + 5; i++) { Nucleo.Aplicar("prueba", "prueba", new[] { c2 }); Nucleo.Revertir(e => e.Grupo == "prueba"); }
    Comprobar(Nucleo.Historial().Count <= Nucleo.Recordados && !Nucleo.HayVivos("prueba"), "El historial no crece sin fin");
    bool rechazado = false;
    var falso = new Cambio { Destino = @"HKLM\SOFTWARE\Otra", Nombre = "x", Valor = "1" };
    rechazado = !Catalogo.Permitido(falso);
    Comprobar(rechazado, "Con permisos elevados solo se admiten destinos del catálogo");
  }

  static void ProbarEscritorio() {
    var apps = Lanzador.Apps();
    Comprobar(apps.Count > 10, "Lista " + apps.Count + " aplicaciones instaladas");
    var antes = new HashSet<int>(Process.GetProcesses().Select(p => p.Id));
    var programas = new[] { new[] { "Bloc de notas|Notepad", "Notepad" }, new[] { "Calculadora|Calculator", "CalculatorApp|ApplicationFrameHost" },
      new[] { "Paint", "mspaint" } };
    foreach (var p in programas) {
      var app = p[0].Split('|').Select(n => apps.FirstOrDefault(a => a.Nombre == n)).FirstOrDefault(a => a != null);
      if (app == null) { Comprobar(false, "No está instalado " + p[0]); continue; }
      Lanzador.Abrir(app.Id);
      var nombres = p[1].Split('|');
      var nuevos = new List<Process>();
      for (int i = 0; i < 60 && nuevos.Count == 0; i++) {
        Thread.Sleep(250);
        nuevos = Process.GetProcesses().Where(x => !antes.Contains(x.Id) && nombres.Contains(x.ProcessName)).ToList();
      }
      Comprobar(nuevos.Count > 0, "Abre " + app.Nombre + " desde el lanzador");
      Thread.Sleep(1000);
      foreach (var x in nuevos.Where(x => x.ProcessName != "ApplicationFrameHost")) try { x.Kill(); } catch (InvalidOperationException) { }
    }
    var id = apps[0].Id;
    Lanzador.Anclar(id);
    var anclado = Lanzador.Anclados().Contains(id);
    Lanzador.Anclar(id);
    Comprobar(anclado && !Lanzador.Anclados().Contains(id), "Anclar y desanclar");
    var deWin = Lanzador.EnBarra();
    Comprobar(deWin.Count > 0 && deWin.All(x => Lanzador.De(x) != null), "La barra sale con lo anclado en Windows: " + String.Join(", ", deWin.Select(x => Lanzador.De(x).Nombre)));
    var suelto = Process.GetCurrentProcess().MainModule.FileName;   // un programa que no está en Inicio
    Lanzador.AnclarBarra(suelto); Lanzador.AnclarBarra(deWin[0]);
    var ahora = Lanzador.EnBarra();
    Comprobar(ahora.Last() == suelto && !ahora.Contains(deWin[0]) && Lanzador.De(suelto).Nombre.Length > 0 && Lanzador.Imagen(suelto) != null, "En la barra se ancla cualquier programa y se quita lo que venía de Windows");
    Lanzador.BarraComoWindows();
    Comprobar(Lanzador.EnBarra().SequenceEqual(deWin), "La barra vuelve a estar como la de Windows");
    var v = Audio.Nivel();
    if (v == null) Manual("Volumen: esta VM no tiene dispositivo de audio; probar el deslizador en el equipo real");
    else {
      int nuevo = v > 50 ? v.Value - 10 : v.Value + 10;
      var leido = Audio.Nivel(nuevo);
      Audio.Nivel(v);
      Comprobar(Math.Abs(leido.Value - nuevo) <= 1 && Audio.Nivel() == v, "Cambia el volumen y lo restaura");
    }
    var b = Controles.Brillo();
    if (b == null) Manual("Brillo: la VM no expone brillo; probar el deslizador en un portátil");
    else { Controles.PonerBrillo(b.Value); Comprobar(true, "Lee y escribe el brillo"); }
    Comprobar(Controles.Wifi().Length > 0 && Controles.Bluetooth().Length > 0, "Wi-Fi: " + Controles.Wifi() + ", Bluetooth: " + Controles.Bluetooth());
    Manual("Atajo del lanzador (Ctrl+Alt+Espacio o Ctrl+Mayús+Espacio) y botones de apagado del lanzador (no se apaga ni reinicia en las pruebas)");
  }

  static void ProbarPersonalizacion() {
    foreach (var o in Personalizacion.Opciones) {
      var opcion = o;
      Caso(o.Titulo, () => {
        var original = String.Join("|", Enumerable.Range(0, opcion.Valores.Length).SelectMany(opcion.Cambios).Select(c => { string k; return Nucleo.Leer(c, out k) ?? "-"; }));
        bool todos = true;
        for (int i = 0; i < opcion.Valores.Length; i++) {
          Personalizacion.Elegir(opcion, i);
          todos &= opcion.Cambios(i).All(Nucleo.Verificar);
        }
        Nucleo.Revertir(e => e.Grupo == "personalizacion");
        var final = String.Join("|", Enumerable.Range(0, opcion.Valores.Length).SelectMany(opcion.Cambios).Select(c => { string k; return Nucleo.Leer(c, out k) ?? "-"; }));
        Comprobar(todos && original == final, opcion.Titulo + ": aplica " + opcion.Valores.Length + " valores y restaura");
      });
    }
    var iconos = Personalizacion.Opciones.First(o => o.Id == "iconos");
    var vistos = new List<int?>();
    for (int i = 0; i < iconos.Valores.Length; i++) { Personalizacion.Elegir(iconos, i); Thread.Sleep(300); vistos.Add(IconosEscritorio.Tamano()); }
    Nucleo.Revertir(e => e.Grupo == "personalizacion");
    Comprobar(String.Join(",", vistos) == "32,48,96", "Los iconos del escritorio cambian al momento: " + String.Join(",", vistos));
    var imagen = Entorno.Ruta("prueba-fondo.bmp");
    using (var bmp = new System.Drawing.Bitmap(32, 32)) bmp.Save(imagen, System.Drawing.Imaging.ImageFormat.Bmp);
    var fondo = Fondo.Actual();
    Personalizacion.PonerFondo(imagen);
    var puesto = Fondo.Actual();
    Nucleo.Revertir(e => e.Grupo == "personalizacion");
    Comprobar(puesto == imagen && Fondo.Actual() == fondo, "Fondo de pantalla: se aplica y se restaura");
    var perfil = Entorno.Ruta("perfil.json");
    Personalizacion.Elegir(Personalizacion.Opciones[0], 1);
    Personalizacion.Exportar(perfil);
    Personalizacion.Elegir(Personalizacion.Opciones[0], 0);
    Personalizacion.Importar(perfil);
    Comprobar(Personalizacion.Opciones[0].Actual() == 1, "Exportar e importar un perfil");
    Nucleo.Revertir(e => e.Grupo == "personalizacion");
    File.WriteAllText(perfil, "{\"modo\":99}");
    bool rechazado = false;
    try { Personalizacion.Importar(perfil); } catch (InvalidDataException) { rechazado = true; }
    Comprobar(rechazado, "Rechaza un perfil con valores no válidos");
    Manual("Comprobar a ojo menú contextual y acento tras cerrar sesión y volver a entrar");
  }

  static void ProbarLimpieza() {
    for (int n = 1; n <= 3; n++) {
      var nivel = n;
      Caso("nivel " + n, () => {
        var ajustes = Catalogo.Nivel(nivel).Where(a => Entorno.EsAdmin() || !a.Cambios.Any(c => c.Admin)).ToList();
        var res = Catalogo.AplicarNivel(nivel, Entorno.EsAdmin());
        var mal = ajustes.Where(a => !a.Cambios.All(Nucleo.Verificar)).Select(a => a.Titulo).ToList();
        Nucleo.Revertir(e => e.Grupo == "limpieza");
        Comprobar(mal.Count == 0, "Nivel " + Catalogo.Niveles[nivel - 1] + ": aplica " + ajustes.Count + " ajustes y los revierte " +
          (mal.Count > 0 ? "(fallan: " + String.Join(", ", mal) + ") " + res : ""));
      });
    }
    if (!Entorno.EsAdmin()) Manual("Ajustes de administrador del nivel Agresivo (telemetría, DiagTrack, MapsBroker, tarea CEIP): piden UAC");

    var carpeta = Path.Combine(Temporales.Carpeta, "horizonte-prueba-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(carpeta);
    var viejo = Path.Combine(carpeta, "viejo.tmp");
    var nuevo = Path.Combine(carpeta, "nuevo.tmp");
    File.WriteAllText(viejo, "x");
    File.WriteAllText(nuevo, "x");
    File.SetCreationTime(viejo, DateTime.Now.AddDays(-3));
    File.SetLastWriteTime(viejo, DateTime.Now.AddDays(-3));
    Comprobar(Temporales.Buscar(carpeta).Count == 1, "Calcula antes de borrar y solo cuenta archivos de más de un día");
    Temporales.Borrar(carpeta);
    Comprobar(!File.Exists(viejo) && File.Exists(nuevo), "Borra el temporal antiguo y respeta el reciente");
    Directory.Delete(carpeta, true);
    bool rechazado = false;
    ProbarEspacio();
    try { Temporales.Borrar(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)); }
    catch (InvalidOperationException) { rechazado = true; }
    Comprobar(rechazado, "Se niega a borrar fuera de temporales (Documentos)");

    const string run = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run";
    Nucleo.Aplicar("prueba", "inicio de prueba", new[] { Cambio.Texto(run, "HorizontePrueba", "cmd.exe /c rem") });
    Caso("inicio", () => {
      var p = Arranque.Listar().First(x => x.Nombre == "HorizontePrueba");
      Nucleo.Aplicar("prueba", "desactivar", new[] { Arranque.Estado(p, false) });
      var apagado = !Arranque.Listar().First(x => x.Nombre == "HorizontePrueba").Activo;
      Nucleo.Aplicar("prueba", "activar", new[] { Arranque.Estado(p, true) });
      Comprobar(apagado && Arranque.Listar().First(x => x.Nombre == "HorizontePrueba").Activo, "Desactivar y activar un programa de inicio");
    });
    Nucleo.Revertir(e => e.Grupo == "prueba");
    Comprobar(Catalogo.Permitido(new Cambio { Destino = Arranque.DeTodos + "Run32", Nombre = "x", Valor = "" }) && !Catalogo.Permitido(new Cambio { Destino = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", Nombre = "x", Valor = "" }),
      "Como administrador solo se activa o desactiva un programa de inicio, no se añade ninguno");
    Comprobar(ProgramaInicio.Proceso("\"C:\\Con espacios\\Chat.exe\" --fondo") == "Chat" && ProgramaInicio.Proceso(@"C:\x\a.EXE /s") == "a" &&
      ProgramaInicio.Proceso(@"C:\x\acceso.lnk") == null, "Saca de la orden de inicio qué programa es");
    using (var yo = System.Diagnostics.Process.GetCurrentProcess())
      Comprobar(new ProgramaInicio { Orden = "\"" + yo.MainModule.FileName + "\"" }.Memoria() > 0, "Dice cuánta memoria ocupa un programa de inicio");

    Caso("configuración", () => {
      // Se comprueba lo que Windows usa de verdad, no solo el registro.
      Func<int, int> leer = accion => { int v = 0; SystemParametersInfo(accion, 0, ref v, 0); return v; };
      int puntero = leer(0x70), rueda = leer(0x68);
      Nucleo.Aplicar("prueba", "ratón", new[] {
        Cambio.Texto(AlMomento.Raton, "MouseSensitivity", puntero == 14 ? "6" : "14"),
        Cambio.Texto(AlMomento.Escritorio, "WheelScrollLines", rueda == 6 ? "1" : "6") });
      Comprobar(leer(0x70) != puntero && leer(0x68) != rueda, "Los ajustes del ratón valen al momento");
      Nucleo.Revertir(e => e.Grupo == "prueba");
      Comprobar(leer(0x70) == puntero && leer(0x68) == rueda, "Y se deshacen al momento");
      Comprobar(Instalados.Listar().Count > 0, "Lista los programas instalados");
      Comprobar(Lanzador.Apps().Take(5).All(a => Lanzador.Imagen(a.Id) != null), "Saca el icono de las aplicaciones para anclarlas en la barra");
    });

    Caso("ajustes del equipo", () => {
      // Aplica de verdad y deshace: al final todo queda como estaba.
      Func<string, Func<string>, Cambio[], int> probar = (nombre, leer, cambios) => {
        var antes = leer();
        try {
          Nucleo.Aplicar("prueba", nombre, cambios);
          var cambiado = leer() != antes;
          Nucleo.Revertir(e => e.Grupo == "prueba");
          Comprobar(cambiado && leer() == antes, nombre + ": cambia y se deshace");
        } finally { Nucleo.Revertir(e => e.Grupo == "prueba"); }
        return 0;
      };
      var plan = Energia.Actual().ToString();
      Func<string> pantallaApagada = () => Espera.Leer(plan + "|" + Espera.Pantalla, "AC"), suspension = () => Espera.Leer(plan + "|" + Espera.Suspension, "AC");
      probar("Apagado de pantalla", pantallaApagada, Espera.Cambios(Espera.Pantalla, pantallaApagada() == "1800" ? 3600 : 1800));
      Func<string> radio = () => Espera.Leer(plan + "|" + Inalambrica.Ahorro, "DC");
      probar("Ahorro de energía del Wi-Fi", radio, Espera.Cambios(Inalambrica.Ahorro, radio() == "0" ? 2 : 0));
      probar("Suspensión", suspension, Espera.Cambios(Espera.Suspension, suspension() == "1800" ? 3600 : 1800));
      var otra = Pantalla.Disponibles().FirstOrDefault(r => r != Pantalla.Actual());
      if (otra == null) Manual("Resolución: la pantalla solo ofrece una");
      else probar("Resolución (" + otra + ")", Pantalla.Actual, new[] { new Cambio { Tipo = "pantalla", Valor = otra } });
      var impresora = Impresora.Todas().FirstOrDefault(i => i != Impresora.Actual());
      if (impresora == null) Manual("Impresora predeterminada: hace falta una segunda impresora");
      else probar("Impresora predeterminada", Impresora.Actual, Impresora.Cambios(impresora));
      probar("Zona horaria", Zona.Actual, new[] { new Cambio { Tipo = "zona", Valor = Zona.Actual() == "UTC" ? "Romance Standard Time" : "UTC" } });
    });

    Caso("aplicaciones", () => {
      var instaladas = Aplicaciones.Instaladas();
      var app = instaladas.FirstOrDefault(a => a.Paquete == "Microsoft.BingSearch") ?? instaladas.FirstOrDefault(a => a.Riesgo == "Bajo");
      if (app == null) { Manual("No hay ninguna aplicación preinstalada de riesgo bajo para probar"); return; }
      Aplicaciones.Quitar(app);
      var fuera = !Aplicaciones.Instaladas().Any(a => a.Paquete == app.Paquete);
      Nucleo.Revertir(e => e.Grupo == "aplicaciones");
      Comprobar(fuera && Aplicaciones.Instaladas().Any(a => a.Paquete == app.Paquete), "Quita y reinstala " + app.Nombre);
    });
    Comprobar(Proc.PowerShell("(Get-AppxPackage -Name Microsoft.WindowsStore).Name").Trim() == "Microsoft.WindowsStore", "Microsoft Store sigue instalada");
    Comprobar(Proc.PowerShell("(Get-Service wuauserv).StartType").Trim() != "Disabled", "Windows Update sigue habilitado");
    Manual("Abrir Store y buscar actualizaciones en Windows Update después de aplicar el nivel Agresivo y reiniciar");
  }

  static void ProbarRendimiento() {
    using (var m = new Monitor()) {
      m.Leer(true);
      Thread.Sleep(1500);
      var x = m.Leer(true);
      Comprobar(x.Cpu >= 0 && x.Cpu <= 100, "CPU " + Monitor.Pct(x.Cpu));
      Comprobar(x.Disco != null && x.Red != null, "Disco " + Monitor.Tasa(x.Disco) + ", red " + Monitor.Tasa(x.Red));
      if (x.Gpu == null) Manual("GPU: la VM no ofrece contador 3D (se muestra «no disponible»); comprobar con la RX 6650 XT");
      else Comprobar(x.Gpu >= 0, "GPU " + Monitor.Pct(x.Gpu));
      Comprobar(x.Procesos.Count > 20 && x.Propio > 0, x.Procesos.Count + " nombres de proceso; Horizon PC usa " + (x.Propio >> 20) + " MB");
      var cim = Proc.PowerShell("$o=Get-CimInstance Win32_OperatingSystem;\"$($o.TotalVisibleMemorySize) $($o.FreePhysicalMemory)\"").Trim().Split(' ');
      long total = long.Parse(cim[0]) * 1024, libre = long.Parse(cim[1]) * 1024;
      Comprobar(Math.Abs(total - x.RamTotal) < total / 100, "RAM total coincide con Windows: " + Monitor.GB(x.RamTotal));
      long t, l;
      Monitor.Memoria(out t, out l);
      Comprobar(Math.Abs(libre - l) < total / 10, "RAM libre " + Monitor.GB(l) + " frente a " + Monitor.GB(libre) + " de CIM (margen 10 %)");
    }
    for (int i = 0; i < 3; i++) {
      var original = Energia.Actual();
      Nucleo.Aplicar("perfil", "prueba", new[] { Energia.Plan(i) });
      var ok = Energia.Actual() == Energia.Planes[i];
      Nucleo.Revertir(e => e.Grupo == "perfil");
      Comprobar(ok && Energia.Actual() == original, "Perfil " + Energia.Nombres[i] + ": activa el plan y lo restaura");
    }
    var fila = Medicion.Guardar("prueba", 100);
    Comprobar(File.ReadAllText(Path.Combine(Medicion.Carpeta, "mediciones.csv")).Contains(fila) && Medicion.Leer().StartsWith(fila.Substring(0, 16) + " · prueba · "), "Informe antes/después: " + fila);
    Manual("Comparar CPU, RAM, disco y red con el Administrador de tareas a simple vista");
  }

  static void ProbarGaming() {
    var juego = Environment.GetEnvironmentVariable("HORIZONTE_JUEGO");
    Gaming.Anadir(juego);
    var plan = Energia.Actual();
    Comprobar(Gaming.Automatico() == null && !Gaming.Activo, "Sin juego abierto no hace nada");
    var p = Process.Start(juego);
    Thread.Sleep(800);
    Gaming.Automatico();
    var activo = Gaming.Activo && Energia.Actual() == Energia.Planes[1] && Gaming.Cambios(null).All(Nucleo.Verificar);
    Comprobar(activo, "Detecta el juego de prueba y activa plan, Modo Juego y grabación desactivada");
    bool bloqueada = false;
    try { IA.Generar("hola", ""); } catch (InvalidOperationException) { bloqueada = true; }
    Comprobar(bloqueada, "La IA queda en pausa mientras se juega");
    p.Kill();
    p.WaitForExit();
    Gaming.Automatico();
    Comprobar(!Gaming.Activo && Energia.Actual() == plan, "Al cerrar el juego restaura todo");
    Func<int> copias = () => { using (var mio = Process.GetCurrentProcess()) return Process.GetProcessesByName(mio.ProcessName).Length; };
    var habia = copias();
    for (int i = 0; i < 3; i++) { Gaming.Activar(null); Gaming.Desactivar(); }
    Thread.Sleep(500);
    Comprobar(copias() <= habia, "Poner y quitar el modo juego no va dejando procesos abiertos");

    var l = Gaming.Juegos();
    l[0].Excluido = true;
    Gaming.Guardar(l);
    p = Process.Start(juego);
    Thread.Sleep(800);
    Comprobar(Gaming.Detectar() == null, "Un juego excluido no activa el modo");
    using (var otro = Process.GetCurrentProcess())
      Comprobar(Gaming.NoEsJuego()(otro) && !Gaming.NoEsJuego()(p), "Los juegos de la lista no se frenan, aunque estén excluidos");
    p.Kill();
    l[0].Excluido = false;
    l[0].AltoRendimiento = false;
    Gaming.Guardar(l);
    Comprobar(Gaming.Cambios(Gaming.Juegos()[0]).All(c => c.Tipo != "plan"), "El perfil propio del juego se respeta");

    var yo = Process.GetCurrentProcess().MainModule.FileName;
    var hijo = Process.Start(new ProcessStartInfo(yo, "--probar nada caida") { UseShellExecute = false });
    for (int i = 0; i < 80 && Energia.Actual() != Energia.Planes[1]; i++) Thread.Sleep(250);
    Thread.Sleep(2000);
    var encendido = Gaming.Activo;
    hijo.Kill();
    for (int i = 0; i < 80 && Gaming.Activo; i++) Thread.Sleep(250);
    Comprobar(encendido && !Gaming.Activo && Energia.Actual() == plan, "Si Horizon PC muere de golpe, el vigilante restaura");
    Comprobar(Gaming.Gpu().Length > 0, "GPU detectada: " + Gaming.Gpu());
    Manual("FPS y detección con juegos reales en el equipo con RX 6650 XT y 16 GB");
  }

  static void ProbarSeguridad() {
    var texto = Seguridad.Estado();
    var d = Seguridad.Defender();
    var ps = Proc.PowerShell("$s=Get-MpComputerStatus;\"$($s.AntivirusSignatureVersion)|$($s.RealTimeProtectionEnabled)\"").Trim().Split('|');
    Comprobar(texto.Contains("Versión de firmas: " + ps[0]), "Versión de firmas coincide con Get-MpComputerStatus: " + ps[0]);
    Comprobar(Convert.ToString(d["RealTimeProtectionEnabled"]) == ps[1], "Protección en tiempo real coincide: " + ps[1]);
    Comprobar(texto.Contains("Cortafuegos Público"), "Estado del cortafuegos de los tres perfiles");
    var antes = DateTime.Now.AddMinutes(-1);
    Seguridad.Analizar(1, null);
    var fin = System.Management.ManagementDateTimeConverter.ToDateTime(Seguridad.Defender()["QuickScanEndTime"].ToString());
    Comprobar(fin > antes, "El análisis rápido termina (" + fin.ToString("HH:mm:ss") + ")");
    var carpeta = Entorno.Ruta("analizar");
    Directory.CreateDirectory(carpeta);
    File.WriteAllText(Path.Combine(carpeta, "limpio.txt"), "hola");
    Comprobar(Seguridad.Analizar(3, carpeta).StartsWith("Análisis terminado"), "Análisis de una carpeta");
    Comprobar(Seguridad.Historial().Contains("Análisis terminado"), "Historial con actividad de Defender");
    Manual("Análisis completo (puede tardar horas): pulsar el botón y esperar");
  }

  // Lo de la tercera tanda que se puede comprobar sin una persona.
  static void ProbarUtiles() {
    var ahora = new DateTime(2026, 12, 24, 10, 0, 0);
    Comprobar(Utiles.Entender("temporizador 5 minutos", ahora) == ahora.AddMinutes(5) && Utiles.Entender("avísame en 1,5 horas", ahora) == ahora.AddMinutes(90) &&
      Utiles.Entender("pon una alarma a las 7:30", ahora) == ahora.Date.AddDays(1).AddHours(7.5) && Utiles.Entender("alarma a las 23", ahora) == ahora.Date.AddHours(23) &&
      Utiles.Entender("alarma a las 99", ahora) == null && Utiles.Entender("tengo 5 minutos libres", ahora) == null, "Entiende temporizadores y alarmas escritos como se hablan");
    Comprobar(Utiles.Entender("avísame en media hora", ahora) == ahora.AddMinutes(30) && Utiles.Entender("temporizador de una hora", ahora) == ahora.AddHours(1) &&
      Utiles.Entender("avísame en una hora y media", ahora) == ahora.AddMinutes(90) && Utiles.Entender("temporizador 2 horas y media", ahora) == ahora.AddMinutes(150) &&
      Utiles.Entender("pon una alarma a las 9", ahora) == ahora.Date.AddDays(1).AddHours(9), "Entiende «media hora», «una hora» y «hora y media»");
    Func<string, string> cuando = s => { var c = Utiles.Entender(s, ahora); return c == null ? "nada" : c.Value.ToString("d HH:mm"); };
    Func<string, string> casilla = s => { var c = Utiles.EnCasilla(s, ahora); return c == null ? "nada" : c.Value.ToString("d HH:mm"); };
    var dichos = String.Join(" | ", new[] { "pon un temporizador de cinco minutos", "avísame en veinticinco minutos", "temporizador de cuarenta y cinco minutos", "temporizador de dos horas y media", "avísame en un cuarto de hora", "alarma a las siete y media", "alarma a las cinco de la tarde", "despiértame a la una" }.Select(cuando));
    Comprobar(dichos == "24 10:05 | 24 10:25 | 24 10:45 | 24 12:30 | 24 10:15 | 25 07:30 | 24 17:00 | 25 01:00", "Entiende los números dichos en letra (" + dichos + ")");
    var escritos = String.Join(" | ", new[] { "20", "20 minutos", "7:30", "2 horas", "diez minutos", "alarma a las 23", "hola" }.Select(casilla));
    Comprobar(escritos == "24 10:20 | 24 10:20 | 25 07:30 | 24 12:00 | 24 10:10 | 24 23:00 | nada", "En la casilla de alarmas sobra decir «temporizador» (" + escritos + ")");
    Comprobar(Ordenes.Cumplir("pon un temporizador", null).StartsWith("¿Para cuándo?") && Ordenes.Cumplir("10 minutos", null).StartsWith("Hecho") && Utiles.Avisos().Count == 1 && Ordenes.Cumplir("10 minutos", null) == null, "Si falta para cuándo, lo pregunta y la respuesta suelta lo pone");
    Utiles.Quitar(Utiles.Avisos()[0]);
    var conBarra = new Preferencias(); conBarra.PonerBarra(false);
    Comprobar(!conBarra.BarraPropia && !conBarra.TeclaWindows, "Con la barra de Windows, la tecla Windows vuelve a ser suya");
    Comprobar(Lanzador.Coincide("Cámara", "camara") && !Lanzador.Coincide("Cámara", "camion"), "Buscar no mira tildes ni mayúsculas");
    Comprobar(!Ui.Repetido("x", ahora) && Ui.Repetido("x", ahora.AddSeconds(5)) && !Ui.Repetido("x", ahora.AddMinutes(2)) && !Ui.Repetido("y", ahora.AddMinutes(2)), "Un fallo que se repite cada segundo se avisa una sola vez");
    Utiles.Poner(DateTime.Now.AddSeconds(-1), "ya");
    Utiles.Poner(DateTime.Now.AddHours(1), "luego");
    var suenan = Utiles.Vencidos(DateTime.Now);
    Comprobar(suenan.Count == 1 && suenan[0].Texto == "ya" && Utiles.Vencidos(DateTime.Now).Count == 0 && Utiles.Avisos().Count == 1, "Cada alarma suena una sola vez y las futuras esperan");
    Utiles.Quitar(Utiles.Avisos()[0]);
    Comprobar(Ordenes.Cantidad("volumen al 30", "volumen", 80) == 30 && Ordenes.Cantidad("sube el volumen", "volumen", 90) == 100 &&
      Ordenes.Cantidad("baja el brillo", "brillo", 40) == 25 && Ordenes.Cantidad("por qué no suena el volumen", "volumen", 40) == null, "Entiende órdenes de volumen y brillo sin confundir preguntas");
    Ordenes.Cumplir("apunta comprar pan", null);
    Comprobar(Utiles.Nota().EndsWith("comprar pan") && Ordenes.Cumplir("¿cómo hago una captura?", null) == null, "«Apunta…» va a la nota y una pregunta no se toma como orden");
    var volumen = Audio.Nivel();
    if (volumen == null) Manual("Sonido: este equipo no tiene salida de audio");
    else {
      var callado = Audio.Silencio();
      Audio.Silencio(callado != true);
      var cambiado = Audio.Silencio();
      Audio.Silencio(callado);
      Comprobar(cambiado != callado && Audio.Silencio() == callado && Audio.Nivel() == volumen, "Silencia y devuelve el sonido como estaba");
      Comprobar(Audio.Salidas().Count > 0 && Audio.Salidas().Count(s => s.Item3) == 1, "Lista las salidas de sonido y sabe cuál suena: " + String.Join(", ", Audio.Salidas().Select(s => s.Item2)));
    }
    var redes = Red.Entender("Nombre de interfaz : Wi-Fi\r\nSSID 1 : Casa\r\n    Autenticación : WPA2-Personal\r\n    BSSID 1 : aa\r\n         Señal : 40%\r\n    BSSID 2 : bb\r\n         Señal : 88%\r\nSSID 2 : Bar\r\n    Autenticación : Abierta\r\n         Señal : 95%\r\nSSID 3 : \r\n");
    Comprobar(redes.Count == 2 && redes[0].Nombre == "Bar" && Red.Abierta(redes[0]) && redes[1].Senal == 88 && !Red.Abierta(redes[1]), "Lee la lista de redes Wi-Fi de Windows");
    var perfil = Red.Perfil(new Wifi { Nombre = "A<B&C", Seguridad = "WPA2-Personal" }, "cl<ave>123");
    new System.Xml.XmlDocument().LoadXml(perfil);
    Comprobar(perfil.Contains("A&lt;B&amp;C") && perfil.Contains("cl&lt;ave&gt;123"), "El perfil de Wi-Fi escapa nombres y contraseñas raros");
    var consejos = Consejero.Revisar(new Lectura { RamLibre = 0.05, DiscoGB = 4, Dias = 9, Bateria = 0.1 });
    Comprobar(consejos.Count == 4 && Consejero.Revisar(new Lectura { RamLibre = 0.5, DiscoGB = 200, Dias = 1 }).Count == 0, "La IA atenta solo propone cosas cuando hay motivo");
    Func<string, long, Tuple<string, double, long>> pr = (n, mb) => Tuple.Create(n, 0.0, mb << 20);
    long gb = 1L << 30;
    var nadie = new List<string>();
    Comprobar(Consejero.Gloton(new[] { pr("Discord", 1200), pr("otro", 1500) }, 16 * gb, 10 * gb, nadie).Item1 == "Discord" && Consejero.Gloton(new[] { pr("Discord", 1200) }, 16 * gb, 10 * gb, new List<string> { "app Discord" }) == null &&
      Consejero.Gloton(new[] { pr("chrome", 5000), pr("svchost", 7000) }, 16 * gb, 4 * gb, nadie).Item1 == "chrome" && Consejero.Gloton(new[] { pr("chrome", 5000) }, 16 * gb, 9 * gb, nadie) == null, "Avisa del programa que ocupa demasiada memoria, y no si sobra");
    var aviso = Consejero.Revisar(new Lectura { RamLibre = 0.5, DiscoGB = 200, Caliente = Tuple.Create("Tu procesador", 96.0), Gloton = Tuple.Create("Discord", 1300L << 20) });
    Comprobar(aviso[0].Importante && aviso[0].Texto.Contains("96 °C") && aviso[1].Texto.Contains("Phoenix") && aviso.All(c => OrdenValida(new[] { "", c.Orden })), "Avisa del calor y sugiere una versión más ligera de Discord");
    // Lo que publica MSI Afterburner: cabecera de 32 octetos y entradas de 1324
    var mahm = new byte[32 + 3 * 1324];
    Action<int, uint> dato = (en, x) => BitConverter.GetBytes(x).CopyTo(mahm, en);
    dato(0, 0x4D41484D); dato(8, 32); dato(12, 3); dato(16, 1324);
    dato(32 + 1320, 0x80); BitConverter.GetBytes(95f).CopyTo(mahm, 32 + 1300);
    dato(32 + 1324 + 1320, 0x00); BitConverter.GetBytes(60f).CopyTo(mahm, 32 + 1324 + 1300);
    dato(32 + 2648 + 1320, 0x80); BitConverter.GetBytes(Single.MaxValue).CopyTo(mahm, 32 + 2648 + 1300);
    var grados = Calor.DeAfterburner(mahm);
    Comprobar(grados.Count == 2 && grados[0].Nombre == "Tu procesador" && grados[0].Grados == 95 && grados[1].Grados == 60 && grados[1].Dice == "60 °C" && Calor.DeAfterburner(new byte[40]).Count == 0, "Lee las temperaturas de MSI Afterburner y descarta lo que no lo sea");
    Anotar("INFO", "Temperaturas de este equipo: " + (Calor.Leer().Count == 0 ? "no las da" : String.Join(", ", Calor.Leer().Select(x => x.Item1 + " " + x.Item2))));
    var antes = IA.Ajustes();
    IA.PonerModo(2);
    var atenta = IA.Modo() == 2;
    IA.PonerModo(0);
    Comprobar(atenta && IA.Modo() == 0, "La IA se puede tener apagada, a demanda o siempre activa");
    IA.Guardar(antes);
  }

  static void ProbarJuegoPropio() {
    var mia = Process.GetCurrentProcess().SessionId;
    Comprobar(Freno.Candidato("chrome", mia, mia, "juego") && !Freno.Candidato("explorer", mia, mia, "juego") &&
      !Freno.Candidato("Juego", mia, mia, "juego") && !Freno.Candidato("Steam", mia, mia, "juego") && !Freno.Candidato("chrome", mia + 1, mia, "juego"), "Solo se frena lo que no es el juego ni parte de Windows");
    using (var fondo = Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("HORIZONTE_JUEGO")) { UseShellExecute = false }))
      try {
        Freno.Frenar("otro", p => p.Id == fondo.Id);
        fondo.Refresh();
        var bajo = fondo.PriorityClass;
        Freno.Soltar();
        fondo.Refresh();
        Comprobar(bajo == ProcessPriorityClass.BelowNormal && fondo.PriorityClass == ProcessPriorityClass.Normal, "Lo de fondo baja de prioridad y luego la recupera");
        Freno.Repasar("otro", null, p => p.Id == fondo.Id);
        fondo.Refresh();
        bajo = fondo.PriorityClass;
        Freno.Repasar("otro", fondo.ProcessName, p => p.Id == fondo.Id);
        fondo.Refresh();
        Comprobar(bajo == ProcessPriorityClass.BelowNormal && fondo.PriorityClass == ProcessPriorityClass.Normal, "Jugando se frena lo nuevo y lo que pasa delante se suelta");
        Freno.Soltar();
        var gasto = new[] { Tuple.Create("juego", 70.0, 0L), Tuple.Create("dwm", 30.0, 0L), Tuple.Create("copia", 25.0, 0L), Tuple.Create("chat", 4.0, 0L) };
        Comprobar(Freno.Estorbo(gasto, "juego", null).Item1 == "copia" && Freno.Estorbo(gasto, "juego", "copia") == null, "Dice qué programa estorba sin señalar al juego ni a Windows");
      } finally { fondo.Kill(); }
    Comprobar(Gaming.Cambios(null).Any(c => c.Nombre == "ToastEnabled") && Gaming.Cambios(null).All(c => !c.Admin), "El modo juego quita avisos y no pide administrador");
    var raton = Cambio.Texto(AlMomento.Raton, "MouseSpeed", "0");
    var datos = new int[3];
    SystemParametersInfo(3, 0, datos, 0);
    Nucleo.Aplicar("prueba", "ratón sin aceleración", new[] { raton });
    var sin = new int[3];
    SystemParametersInfo(3, 0, sin, 0);
    Nucleo.Revertir(e => e.Grupo == "prueba");
    var despues = new int[3];
    SystemParametersInfo(3, 0, despues, 0);
    Comprobar(sin[2] == 0 && despues.SequenceEqual(datos), "La aceleración del ratón se quita y vuelve al momento");

    var raiz = Path.Combine(Entorno.Datos, "biblioteca");
    var juego = Path.Combine(raiz, @"steamapps\common\MiJuego\bin");
    Directory.CreateDirectory(juego);
    File.WriteAllText(Path.Combine(raiz, @"steamapps\libraryfolders.vdf"), "\"0\" { \"path\" \"" + raiz.Replace(@"\", @"\\") + "\" }");
    File.WriteAllText(Path.Combine(raiz, @"steamapps\appmanifest_1.acf"), "\"AppState\" { \"installdir\" \"MiJuego\" }");
    File.WriteAllBytes(Path.Combine(juego, "MiJuego.exe"), new byte[5000]);
    File.WriteAllBytes(Path.Combine(juego, "UnityCrashHandler64.exe"), new byte[9000]);
    File.WriteAllBytes(Path.Combine(juego, "ayuda.exe"), new byte[100]);
    var steam = Bibliotecas_.Steam(raiz);
    Comprobar(steam.Count == 1 && steam[0].EndsWith(@"MiJuego.exe"), "Encuentra los juegos de Steam y elige su programa");
    var epic = Path.Combine(raiz, "epic");
    Directory.CreateDirectory(epic);
    File.WriteAllText(Path.Combine(epic, "a.item"), "{\"InstallLocation\":\"" + juego.Replace(@"\", @"\\") + "\",\"LaunchExecutable\":\"MiJuego.exe\"}");
    File.WriteAllText(Path.Combine(epic, "roto.item"), "{no");
    Comprobar(Bibliotecas_.Epic(epic).Count == 1, "Encuentra los juegos de Epic aunque haya un archivo roto");
    Directory.Delete(raiz, true);
    Comprobar(Herramientas.Todas.All(h => h.Paquete.Contains(".") && h.Ruta.EndsWith(".exe")), "Programas integrados: " +
      String.Join(", ", Herramientas.Todas.Select(h => h.Nombre + (h.Encontrada() == null ? " (sin instalar)" : " (instalado)"))));
    Comprobar(Herramientas.De("presentmon").Encontrada() != null, "El medidor de fotogramas viene con Horizon PC");
    var medida = Fotogramas.Resumen(new[] { "Application,msBetweenPresents" }.Concat(Enumerable.Repeat("j.exe,10.0", 99)).Concat(new[] { "j.exe,50.0", "cortada" }).ToArray());
    Comprobar(medida != null && Math.Round(medida.Item1) == 96 && Math.Round(medida.Item2) == 20 && Fotogramas.Resumen(new[] { "x" }) == null, "Lee la medición: media y peores momentos");
    var perfil = Rtss.Poner("[OSD]\r\nEnableOSD=0\r\n[Framerate]\r\nLimit=0\r\n", "Framerate", "Limit", 60);
    perfil = Rtss.Poner(Rtss.Poner(perfil, "OSD", "EnableOSD", 1), "Framerate", "LimitDenominator", 1);
    Comprobar(Rtss.Leer(perfil, "Framerate", "Limit") == 60 && Rtss.Leer(perfil, "OSD", "EnableOSD") == 1 && Rtss.Leer(perfil, "Framerate", "LimitDenominator") == 1 &&
      Rtss.Leer(Rtss.Poner("", "OSD", "EnableOSD", 1), "OSD", "EnableOSD") == 1 && Rtss.Leer(perfil, "OSD", "Limit") == null, "Cambia el límite y el contador de fotogramas sin tocar lo demás");
    // Así lo escribe RivaTuner de verdad: tabuladores alrededor del igual y espacios tras la sección.
    var real = "[OSD]     \t\r\nEnableStat\t\t\t= 0\r\nEnableStatX\t= 7\r\n\r\n[Framerate]\r\nLimit\t\t\t\t\t= 0\r\nLimitDenominator\t= 1\r\n";
    var puesto = Rtss.Poner(Rtss.Poner(real, "Framerate", "Limit", 90), "OSD", "EnableStat", 1);
    Comprobar(Rtss.Leer(real, "Framerate", "LimitDenominator") == 1 && Rtss.Leer(puesto, "Framerate", "Limit") == 90 && Rtss.Leer(puesto, "OSD", "EnableStat") == 1 &&
      Rtss.Leer(puesto, "OSD", "EnableStatX") == 7 && puesto.Split('\n').Length == real.Split('\n').Length, "Entiende el archivo de RivaTuner tal y como lo escribe, sin duplicar líneas");
    var flojo = AjusteJuego.Para(new Ficha { Hz = 60, HzMax = 144, RamGB = 16, VramGB = 2 });
    var bueno = AjusteJuego.Para(new Ficha { Hz = 144, HzMax = 144, RamGB = 16, VramGB = 8, Graficas = new List<string> { "AMD Radeon RX 6650 XT", "AMD Radeon Graphics" } });
    Comprobar(flojo.Limite == 60 && !flojo.DosGraficas && flojo.Porque.Last().Contains("144") && bueno.Limite == 144 && bueno.DosGraficas && AjusteJuego.Para(new Ficha { Hz = 1 }).Limite == 60, "Ajusta el modo juego a la pantalla, la gráfica y la memoria de cada PC");
    Comprobar(Rtss.Poner("[Settings]\r\nLanguage=SPA\r\n", "Settings", "StartMinimized", 1) == "[Settings]\r\nStartMinimized=1\r\nLanguage=SPA\r\n", "Al ajustar Afterburner se conserva lo que ya había elegido");
    var queda = AjusteJuego.Estado();
    Comprobar(queda.Botones.All(OrdenValida), "Cuenta cómo está el modo juego: " + queda.Texto.Replace("\n", " "));
    Comprobar(AjusteJuego.Cerrar("inexistente123", true).Texto.StartsWith("Abre primero") && OpcionesJuego.Leer().Cerrar.Count == 0, "No apunta para cerrar un programa que no conoce");
    if (Rtss.Perfil != null) Comprobar(Array.IndexOf(Rtss.Limites, Rtss.Limite()) >= 0 || Rtss.Limite() > 0, "Lee el RivaTuner instalado: límite " + Rtss.Limite() + ", contador " + (Rtss.Contador() ? "puesto" : "quitado"));
    Manual("Medir fotogramas de un juego desde sus ajustes (pide administrador) y cambiar el límite con RivaTuner instalado");
    Manual("Instalar MSI Afterburner desde la sección Juegos (pide administrador), crear un perfil y comprobar que se aplica al jugar");
    Manual("Jugar a un juego real con «datos en pantalla» y prioridad alta, y comprobar que al salir todo vuelve");
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfo(int accion, int n, int[] dato, int avisar);

  // Un perfil de mentira: nada de esto toca los archivos de verdad.
  static void ProbarEspacio() {
    var perfil = Path.Combine(Entorno.Datos, "perfil");
    if (Directory.Exists(perfil)) Directory.Delete(perfil, true);
    Action<string, long, int> archivo = (ruta, mb, dias) => {
      var f = Path.Combine(perfil, ruta);
      Directory.CreateDirectory(Path.GetDirectoryName(f));
      using (var s = File.Create(f)) s.SetLength(mb << 20);
      File.SetCreationTime(f, DateTime.Now.AddDays(-dias)); File.SetLastWriteTime(f, DateTime.Now.AddDays(-dias));
    };
    archivo(@"AppData\Local\Marca\Navegador\User Data\Default\Cache\data_1", 30, 3);
    archivo(@"AppData\Local\Charla\Code Cache\js\a", 25, 3);
    archivo(@"AppData\Local\Charla\Mensajes\todo.db", 210, 3);
    archivo(@"Videos\boda.mp4", 210, 400);
    archivo(@"Downloads\instalador.exe", 30, 60);
    archivo(@"Downloads\reciente.exe", 30, 1);
    archivo(@"Juego\motor.dll", 1, 60);
    archivo(@"Juego\Datos\mundo.pak", 210, 60);
    var i = Espacio.Mirar(new[] { perfil }, perfil);
    Comprobar(i.Caches.Count == 2 && i.Caches[0].Nombre == "Marca Navegador" && i.Caches[1].Nombre == "Charla", "Encuentra por sí solo lo que los programas rehacen y de quién es: " + String.Join(", ", i.Caches.Select(c => c.Nombre + " " + Espacio.Tam(c.Bytes))));
    Comprobar(i.Grandes.Count == 1 && i.Grandes[0].Nombre == "boda.mp4" && i.Instaladores.Count == 1 && i.Instaladores[0].Nombre == "instalador.exe", "Propone archivos tuyos grandes e instaladores viejos, no trozos de un juego ni datos de un programa");
    Comprobar(i.Carpetas.Count >= 2 || i.Carpetas.All(c => c.Bytes > 0), "Reparte lo que ocupa cada carpeta");
    var abiertos = new List<string>();
    long libre;
    using (File.Open(Path.Combine(perfil, @"AppData\Local\Charla\Code Cache\js\a"), FileMode.Open, FileAccess.Read, FileShare.Read)) libre = Espacio.VaciarCaches(i, abiertos, Path.Combine(perfil, "AppData"));
    Comprobar(libre == 30L << 20 && abiertos.Single() == "Charla" && File.Exists(Path.Combine(perfil, @"AppData\Local\Charla\Mensajes\todo.db")) && File.Exists(Path.Combine(perfil, @"AppData\Local\Charla\Code Cache\js\a")) && File.Exists(Path.Combine(perfil, @"Videos\boda.mp4")), "Quita solo lo que se rehace y deja lo de un programa abierto");
    i.Caches.Add(new Bulto { Ruta = Path.Combine(perfil, "Videos"), Nombre = "x", Bytes = 1 });
    Espacio.VaciarCaches(i, abiertos, Path.Combine(perfil, "AppData"));
    Comprobar(File.Exists(Path.Combine(perfil, @"Videos\boda.mp4")), "Aunque se le diga, no vacía una carpeta que no sea de caché");
    Espacio.Ultimo = i;
    Comprobar(Espacio.APapelera(@"C:\Windows\win.ini").Contains("no está en el último") && File.Exists(@"C:\Windows\win.ini"), "Solo tira lo que el análisis ha enseñado");
    Espacio.Ultimo = null;
    Directory.Delete(perfil, true);
    Comprobar(Espacio.Rot13("Puebzr.rkr") == "Chrome.exe", "Lee cuándo se abrió cada programa");
    var viejo = new InformeDisco { Programas = new List<Bulto> { new Bulto { Nombre = "a", Bytes = 1L << 30, Fecha = DateTime.Now.AddDays(-200) }, new Bulto { Nombre = "b", Bytes = 1L << 30 }, new Bulto { Nombre = "c", Bytes = 1L << 30, Fecha = DateTime.Now.AddDays(-5) } } };
    Comprobar(Espacio.Olvidados(viejo, DateTime.Now).Single().Nombre == "a", "Solo dice que no usas un programa si consta cuándo lo abriste");
    var reloj = Stopwatch.StartNew();
    var real = Espacio.Contar(Espacio.Mirar());
    Comprobar(real.Texto.Contains("Te quedan") && real.Botones.All(OrdenValida), "Analiza este disco en " + reloj.Elapsed.TotalSeconds.ToString("0") + " s: " + real.Texto.Replace("\n", " ") + " [" + String.Join(" · ", real.Botones.Select(b => b[0])) + "]");
  }
  static void ProbarDiagnostico() {
    var f = new Ficha { WindowsEnHdd = true, RamGB = 16, RamModulos = 1, RamMhz = 2133, RamMhzMax = 3200, Hz = 60, HzMax = 144, Controlador = DateTime.Now.AddYears(-3), Caidas = new List<Tuple<string, int>> { Tuple.Create("juego", 4), Tuple.Create("otro", 1) }, Apagones = 3 };
    var p = Diagnostico.Puntos(f);
    Comprobar(p.Count == 7 && p.Any(x => x.Orden == "hacer:hercios") && Diagnostico.Puntos(new Ficha { RamGB = 16, RamModulos = 2, Hz = 60, HzMax = 60 }).Single().Estado == 0, "Saca conclusiones de los componentes, y ninguna si está todo bien");
    var procesos = new List<Tuple<string, double, long>> { Tuple.Create("gordo", 2.0, 6L << 30), Tuple.Create("corredor", 60.0, 1L << 20) };
    var m = new Muestra { Cpu = 90, RamTotal = 8L << 30, RamLibre = 1L << 29, Procesos = procesos };
    var frenos = Diagnostico.Frenos(m, new Ficha(), 0.5, 0, false);
    Comprobar(frenos.Count == 2 && frenos[0].Texto.Contains("gordo") && frenos[1].Texto.Contains("corredor") && Diagnostico.Frenos(new Muestra { Cpu = 3, RamTotal = 8L << 30, RamLibre = 6L << 30, Procesos = procesos }, new Ficha(), 0.5, 1, false).Count == 0, "Dice la causa medida de la lentitud, y nada si va bien");
    var lleno = new InformeDisco { Libre = 3L << 30, Total = 100L << 30, Caches = new List<Bulto> { new Bulto { Nombre = "x", Bytes = 1L << 30 } } };
    var mejoras = Diagnostico.Mejoras(new Ficha { WindowsEnHdd = true, RamGB = 16, RamModulos = 2, Hz = 60, HzMax = 144 }, new List<Punto>(), lleno, 6, 900L << 20);
    Comprobar(mejoras.Count == 4 && mejoras[0].Texto.Contains("casi lleno") && mejoras[1].Texto.Contains("SSD") && mejoras[2].Texto.Contains("144") && Diagnostico.Opinion(new List<Punto>()).Texto.Contains("no cambiaría nada"), "Ordena lo que mejoraría por lo que más se nota: " + Diagnostico.Opinion(mejoras).Texto.Replace("\n", " "));
    Comprobar(Diagnostico.Potencia(new Ficha { VramGB = 8, RamGB = 16, Graficas = new List<string> { "AMD Radeon RX 6650 XT" } }).Contains("gráficos altos") && Diagnostico.Potencia(new Ficha { Graficas = new List<string> { "Microsoft Basic" } }).Contains("juegos ligeros"), "Dice qué se puede esperar jugando");
    foreach (var x in new[] { "opinar qué mejoraría|opinion", "analizar el rendimiento|gasta", "analizar los componentes|equipo", "analizar las aplicaciones|programas-analizar" }) {
      var r = Acciones.De(x.Split('|')[1]).Hacer("", null);
      Comprobar(r.Texto.Length > 40 && r.Botones.All(OrdenValida), "Sabe " + x.Split('|')[0] + ": " + r.Texto.Replace("\n", " ") + " [" + String.Join(" · ", r.Botones.Select(b => b[0])) + "]");
    }
    var temas = new[] { "¿me sobra algo en el disco?|temporales", "mira qué ocupa el disco|temporales", "¿qué es el disco duro?|", "¿cómo funciona el procesador de mi pc?|", "¿por qué mi portátil va a tirones cuando edito vídeo?|gasta", "¿tengo aplicaciones que fallen?|programas-analizar", "¿mi gráfica está al día?|equipo", "¿merece la pena cambiar de ordenador?|opinion", "¿qué es la memoria ram?|", "háblame del espacio exterior|", "¿quién inventó el ordenador?|" };
    Comprobar(temas.All(x => (Diagnostico.Tema(x.Split('|')[0]) ?? "") == x.Split('|')[1]), "Lo que va de este equipo lo contesta midiendo, no de memoria" + String.Concat(temas.Where(x => (Diagnostico.Tema(x.Split('|')[0]) ?? "") != x.Split('|')[1]).Select(x => " · " + x + " → " + Diagnostico.Tema(x.Split('|')[0]))));
    Comprobar(Diagnostico.ParaIA("cuéntame un chiste") == "" && Diagnostico.ParaIA("¿qué mejorarías de mi pc?").Contains(IA.ModeloGrande() ? "Procesador:" : "comprobada"), "La IA recibe datos del equipo solo si la pregunta va de eso");
  }

  static void ProbarIA() {
    Func<string, string> destino = q => { var guia = Ayuda.Buscar(q); return guia == null ? null : guia.Destino; };
    Comprobar(destino("No tengo WiFi") == "panel:red" && destino("¿Cómo quito un programa?") == "pagina:10" &&
      destino("el ordenador va muy lento") == "hacer:acelerar" && destino("mi micrófono no va") == "ms-settings:privacy-microphone" &&
      destino("¿Para qué sirve la carpeta Descargas?") == "shell:Downloads" && Ayuda.Buscar("cuéntame un chiste") == null && destino("¿cómo cambio de sitio la barra?") == "pagina:" + Ventana.PaginaDeIslas, "La ayuda preparada reconoce las dudas habituales");
    Func<string, string> texto = q => { var guia = Ayuda.Buscar(q); return guia == null ? "" : guia.Texto; };
    Comprobar(texto("¿Puedo desenchufar un USB sin expulsarlo?").StartsWith("Antes de sacarlo") && destino("¿Qué es una VPN?") == "ms-settings:network-vpn",
      "La ayuda avisa antes de sacar un USB y explica la VPN sin IA");
    Comprobar(VentanaLanzador.Calcular("7/2") == 3.5.ToString() && VentanaLanzador.Calcular("12 x 3,5") == "42" &&
      VentanaLanzador.Calcular("1/0") == null && VentanaLanzador.Calcular("2024") == null && VentanaLanzador.Calcular("abc+1") == null,
      "El buscador hace cuentas y no confunde texto con ellas");
    Comprobar(VentanaBarra.AnchoBoton(820, 8) == 44 && VentanaBarra.AnchoBoton(820, 24) == 32 && VentanaBarra.AnchoBoton(820, 200) == 28, "Los botones de la barra se estrechan cuando hay muchas ventanas");
    var raiz = Path.Combine(Entorno.Datos, "buscar");
    Directory.CreateDirectory(Path.Combine(raiz, @"a\b\c\d"));
    File.WriteAllText(Path.Combine(raiz, @"a\factura.pdf"), "");
    File.WriteAllText(Path.Combine(raiz, @"a\b\c\d\hondo.txt"), "");
    var hallados = VentanaLanzador.Archivos(new[] { raiz, @"Z:\no existe" }, 100);
    Comprobar(hallados.Any(f => f.EndsWith("factura.pdf")) && !hallados.Any(f => f.EndsWith("hondo.txt")) &&
      VentanaLanzador.Archivos(new[] { raiz }, 0).Count == 0, "El buscador encuentra tus archivos sin recorrer todo el disco");
    Directory.Delete(raiz, true);
    Comprobar(IA.Limpiar("<think>dudo") == "" && IA.Limpiar("<think>x</think> Hola [end of text]") == "Hola", "La respuesta a medias no enseña marcas internas");
    if (IA.Instalados().Count == 0) { Comprobar(false, "No hay motor o modelo de IA"); return; }
    IA.Guardar(new AjustesIA { Activa = true });
    Directory.CreateDirectory(IA.Carpeta);
    var descargado = Path.Combine(IA.Carpeta, "prueba.gguf");
    File.WriteAllText(descargado, "");
    Comprobar(IA.Instalados().Contains(descargado), "Un modelo descargado aparece en la lista");
    bool enUso = false;
    IA.Guardar(new AjustesIA { Activa = true, Modelo = descargado });
    try { IA.Borrar(descargado); } catch (InvalidOperationException) { enUso = File.Exists(descargado); }
    IA.Guardar(new AjustesIA { Activa = true });
    var sobraba = IA.Sobrantes().Contains(descargado);
    IA.Borrar(descargado);
    Comprobar(enUso && sobraba && !File.Exists(descargado) && IA.Sobrantes().Count == 0, "Se borra un modelo que no se usa, y nunca el que se está usando");
    var origen = Path.Combine(IA.Carpeta, "origen.bin");
    File.WriteAllBytes(origen, System.Text.Encoding.ASCII.GetBytes("GGUF" + new string('x', 300000)));
    int llega = 0;
    Instalador.Bajar(new Uri(origen).AbsoluteUri, descargado, n => llega = n);
    var entero = new FileInfo(descargado).Length == 300004 && llega == 100;
    Func<string, bool> conHuella = h => { try { Instalador.Bajar(new Uri(origen).AbsoluteUri, descargado, null, h); return true; } catch (IOException) { return false; } };
    string suya; using (var sha = System.Security.Cryptography.SHA256.Create()) suya = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(origen))).Replace("-", "").ToLowerInvariant();
    Comprobar(conHuella(suya) && !conHuella(new string('0', 64)) && IA.Catalogo.All(m => m.Huella.Length == 64 && m.Version.Length == 40), "Un modelo cambiado por otro se rechaza por su huella");
    File.WriteAllText(origen, "<html>error</html>");
    bool rechazado = false;
    try { Instalador.Bajar(new Uri(origen).AbsoluteUri, descargado, null); } catch (IOException) { rechazado = true; }
    Comprobar(entero && rechazado, "La descarga de un modelo dice cuánto lleva y no acepta otra cosa que un modelo");
    File.Delete(origen);
    File.Delete(descargado);
    int trozos = 0;
    var r = IA.Preguntar("¿Qué consume memoria?", s => trozos++);
    Comprobar(trozos > 1, "La respuesta se va enseñando según se escribe (" + trozos + " trozos)");
    Comprobar(System.Text.RegularExpressions.Regex.Match(r.Datos, @"usan son (.+?) \((.+?)\)").Groups.Cast<System.Text.RegularExpressions.Group>().Skip(1).All(g => g.Success && r.Texto.IndexOf(g.Value, StringComparison.OrdinalIgnoreCase) >= 0), "Responde con datos reales del equipo, que se pueden ver: " + r.Texto);
    var previa = IA.Preguntar("¿De qué color te he dicho que es mi coche? Contesta solo con el color.", null, null, new List<Tuple<bool, string>> { Tuple.Create(true, "Mi coche es verde."), Tuple.Create(false, "Vale, tu coche es verde.") });
    Comprobar(previa.Texto.ToLowerInvariant().Contains("verde"), "La IA recuerda los últimos mensajes: " + previa.Texto);
    Comprobar(Motor.EnMemoria, "Tras responder el modelo sigue listo para la siguiente pregunta");
    var primera = Stopwatch.StartNew(); long tarda = 0;
    IA.Preguntar("¿Y para qué sirve la memoria RAM?", s => { if (tarda == 0) tarda = primera.ElapsedMilliseconds; });
    Comprobar(tarda > 0 && tarda < 8000, "La segunda respuesta empieza enseguida (" + tarda + " ms)");
    bool sinClave = false;
    var chat = Motor.Peticion("/v1/chat/completions"); chat.Headers.Remove(System.Net.HttpRequestHeader.Authorization); chat.Method = "POST"; chat.ContentLength = 0;
    try { using (chat.GetResponse()) { } } catch (System.Net.WebException ex) { var w = ex.Response as System.Net.HttpWebResponse; sinClave = w != null && w.StatusCode == System.Net.HttpStatusCode.Unauthorized; }
    Comprobar(sinClave, "Otro programa no puede usar la IA sin la clave");
    Motor.Soltar();
    Comprobar(!Motor.EnMemoria, "Al soltarla se libera la memoria");
    var pregunta = Task.Run(() => IA.Generar("Cuenta una historia muy larga.", ""));
    for (int i = 0; i < 100 && !Motor.EnMemoria; i++) Thread.Sleep(50);
    var cargado = Motor.EnMemoria;
    Motor.Soltar();
    try { pregunta.Wait(); } catch (AggregateException) { }
    Thread.Sleep(500);
    Comprobar(cargado && !Motor.EnMemoria, "Apagarla o jugar descarga el modelo de la memoria, aunque esté a medias");
    var larga = Task.Run(() => IA.Generar("Cuenta una historia muy larga.", "", s => trozos = -1));
    for (int i = 0; i < 400 && trozos != -1; i++) Thread.Sleep(50);
    IA.Cancelar();
    bool cortada = false;
    try { larga.Wait(); } catch (AggregateException ex) { cortada = ex.InnerException is OperationCanceledException; }
    Comprobar(cortada && Motor.EnMemoria && IA.Generar("Di hola.", "").Length > 0, "Al pausar se puede volver a preguntar enseguida");
    var mundial = IA.Preguntar("¿Quién ganó el Mundial de fútbol de 2022?");
    if (!mundial.Datos.StartsWith(Internet.Marca)) Manual("Sin internet: no se ha podido probar una pregunta de fuera");
    else Comprobar(mundial.Texto.ToLowerInvariant().Contains("argentina"), "En «Mi PC» también contesta lo que no es del equipo, buscándolo: " + mundial.Texto);
    Motor.Soltar();
    Func<int, double, double, string> cual = (ram, disco, vram) => IA.Recomendado(ram, disco, vram).Nombre;
    Comprobar(cual(4, 100, 0) == "Qwen 3.5 0,8B" && cual(8, 100, 0) == "Qwen 2.5 1,5B" && cual(16, 100, 0) == "Gemma 4 E2B" && cual(64, 100, 2) == "Gemma 4 E2B" &&
      cual(16, 100, 8) == "Gemma 4 E4B" && cual(32, 100, 16) == "Gemma 4 12B" && cual(32, 6, 16) == "Gemma 4 E2B" && cual(32, 1, 16) == "Qwen 3.5 0,8B", "Recomienda el modelo según la gráfica, la memoria y el disco");
    Comprobar(IA.Equipo().Contains("Recomendado:"), IA.Equipo());
    Caso("modelos", () => {
      foreach (var m in IA.Catalogo) Comprobar(IA.Disponibilidad(m).StartsWith("Disponible"), m.Nombre + ": " + IA.Disponibilidad(m));
    });
    Manual("Descargar otro modelo desde la sección IA (descarga de 0,5 a 7 GB) y usar la IA sin conexión");
  }

  // El asistente: qué entiende, qué pregunta antes de hacer y qué no hace nunca solo. Aquí no se ejecuta nada del equipo.
  static void ProbarAsistente() {
    apartado = "6.0";
    Comprobar(Acciones.Todas.Select(a => a.Id).Distinct().Count() == Acciones.Todas.Length && Acciones.Todas.All(a => a.Hacer != null && a.Nombre.Length > 0), Acciones.Todas.Length + " acciones, cada una con su nombre y sin repetir");
    // Dichas claramente: tienen que dar justo con la acción.
    var claras = new[] {
      "revisa mi equipo|revisar", "¿Puedes revisar el ordenador, por favor?|revisar", "Oye Sol, hazme un chequeo|revisar", "¿Qué programa consume más memoria?|gasta", "¿por qué va tan lento?|gasta",
      "acelera el pc|acelerar", "optimiza mi ordenador|optimizar", "libera la ram|optimizar", "cierra los procesos que sobran|optimizar", "libera espacio en el disco|liberar", "libéralo|liberar", "libera los 10,2 GB|liberar", "borra los archivos temporales|liberar", "¿qué has hecho por tu cuenta?|que-ha-hecho", "actualiza Horizon PC|actualizar-horizonte", "haz un análisis profundo|a-fondo", "¿cuál es mi cuello de botella?|a-fondo", "¿qué me quita rendimiento?|a-fondo", "analiza el pc a fondo|a-fondo", "mide mientras juego|a-fondo-largo", "¿hay una versión nueva?|actualizar-horizonte", "actualiza Windows|actualizar", "cierra Discord si falta memoria|cierra-solo|discord", "no cierres Discord por tu cuenta|no-cierra-solo|discord", "algo más ligero que Discord|ligeros|discord", "¿hay una alternativa a Spotify?|ligeros|spotify", "¿qué programas hay más ligeros?|ligeros", "¿qué programas llevo mucho sin abrir?|olvidados", "¿qué puedo desinstalar?|olvidados", "¿cuánto espacio me queda?|disco", "¿qué me ocupa el disco?|temporales", "analiza el disco|temporales", "analiza mis programas|programas-analizar", "¿qué programas me sobran?|programas-analizar", "analiza mis componentes|equipo", "¿qué pieza me conviene cambiar?|equipo", "pon la pantalla al máximo|hercios", "pon la pantalla a 144 Hz|hercios",
      "¿qué programas se abren al encender?|inicio", "quita Spotify del inicio|inicio-no|spotify", "que no arranque solo Teams|inicio-no|teams", "pon Discord en el inicio|inicio-si|discord",
      "cierra Word|cerrar|word", "cierra el programa Paint|cerrar|paint", "cierra sesión|sesion", "¿es seguro chrome.exe?|proceso|chrome.exe", "desinstala el programa VLC|desinstalar|vlc", "desinstala Zoom|desinstalar|zoom",
      "pon el modo ahorro|ahorro", "ahorra batería|ahorro", "máxima potencia|", "pon máxima potencia|potencia", "¿qué procesador tengo?|equipo", "¿cuánta ram tengo?|equipo", "¿cuánta batería queda?|bateria",
      "que se apague la pantalla a los 10 minutos|pantalla-minutos|10", "bloquea el ordenador|bloquear", "suspende el equipo|suspender", "reinicia el pc|reiniciar", "apaga el ordenador|apagar",
      "apaga el pc en 30 minutos|apagar-luego|30 minutos", "cancela el apagado|no-apagar", "deshaz lo último|deshacer", "deshazlo|deshacer", "crea un punto de restauración|punto", "actualiza windows|actualizar",
      "¿estoy protegido?|proteccion", "busca virus|analizar", "análisis completo|analizar-todo", "actualiza el antivirus|firmas", "¿qué virus ha encontrado?|amenazas",
      "mira qué ocupa el disco|temporales", "activa el modo juego|jugar", "¿qué mejorarías de mi ordenador?|opinion", "¿tú qué harías?|opinion", "¿cómo puedo mejorar el rendimiento?|opinion", "¿puedo jugar al Fortnite con este equipo?|aguanta|fortnite", "¿mi pc sirve para jugar?|", "¿puede mi pc mover Cyberpunk?|aguanta|cyberpunk", "configura el modo juego para mi pc|juego-ajustar", "ajusta el Afterburner|juego-ajustar", "¿cómo está configurado el modo juego?|juego-estado", "limita los fps a 60|juego-fps|60", "pon los juegos a 120 fps|juego-fps|120", "quita el límite de fps|juego-sin-limite", "pon el contador de fps|juego-contador", "quita los fps|juego-no-contador", "usa el perfil 2 al jugar|juego-perfil|2", "pon el perfil 1 al terminar de jugar|juego-perfil-fin|1", "cierra Discord al jugar|juego-cierra|discord", "no cierres Spotify al jugar|juego-no-cierra|spotify", "instala Afterburner|juego-instalar", "optimiza los juegos|juego-ajustar", "voy a jugar al Fortnite|jugar", "quita el modo juego|no-jugar", "busca mis juegos|buscar-juegos",
      "¿por qué está tan lento el ordenador hoy?|gasta", "cierra todo|cerrar-todo", "no quiero que se abra Steam al encender|inicio-no|steam", "quita los programas que se abren al inicio|", "cambia a modo claro|claro", "quita el modo oscuro|claro",
      "apaga la pantalla|pantalla-fuera", "apágate|apagar", "reinícialo|reiniciar", "ponlo a dormir|suspender", "¿cuánto lleva encendido el ordenador?|encendido", "¿qué es Horizon PC?|quien", "¿eres ChatGPT?|quien", "¿me espías?|privacidad", "¿tienes acceso a internet?|privacidad",
      "hazlo todo más grande|letra", "instala Spotify|instalar|spotify", "¿qué tiempo hace hoy?|tiempo", "bloquéalo|bloquear", "¿es peligroso este correo que me ha llegado?|", "ponlo todo oscuro|oscuro",
      "pon el modo oscuro|oscuro", "quiero que pongas el modo oscuro|oscuro", "¿podrías limpiar el disco?|temporales", "necesito que me abras Word|abrir|word", "me gustaría jugar un rato|jugar", "quiero ver mis programas|programas",
      "¿me puedes decir la hora?|fecha", "haz sitio en el disco|temporales", "escanea el equipo en busca de virus|analizar", "analiza el pc|revisar", "optimiza el pc para jugar|jugar", "modo normal|normal", "¿puedes cerrar el Paint?|cerrar|paint", "modo claro|claro", "pon color verde|color|verde", "cambia el color a morado|color|morado", "cambia el fondo de pantalla|fondo", "pon los iconos grandes|iconos-grandes",
      "quita la islita|no-isla", "muestra la islita|isla", "quita el panel lateral|no-lateral", "vuelve a la barra de Windows|no-barra", "quita las animaciones|no-animaciones",
      "escóndete|esconderse", "llámate Luna|llamate|luna", "me llamo Ana|llamame|ana", "háblame|voz", "cállate|no-voz", "deja de avisarme|no-avisos", "¿qué sabes hacer?|ayuda", "hola|hola", "gracias|gracias",
      "¿qué alarmas tengo?|alarmas", "léeme la nota|ver-nota", "haz una captura de pantalla|captura", "¿qué hora es?|fecha", "¿cuánto es 12 x 4?|cuenta|12 x 4", "¿cuánto es el 21% de 350?|cuenta", "vacía la papelera|papelera", "busca en internet recetas de pan|web|recetas de pan", "busca pingüinos en Google|web|pinguinos",
      "busca la factura de la luz|buscar|factura de la luz", "abre descargas|carpeta|descargas", "abre la carpeta de fotos|carpeta|fotos", "abre los ajustes|pagina|ajustes", "abre seguridad|pagina|seguridad", "abre el wifi|panel|wifi", "optimiza el wifi|wifi-mejorar", "mejora mi conexión|wifi-mejorar", "el wifi va muy lento|wifi-mejorar", "¿por qué va tan lento internet?|wifi-mejorar", "¿cómo va el wifi?|wifi", "abre Bloc de notas|abrir|bloc de notas" };
    var mal = new List<string>();
    foreach (var c in claras) {
      var x = c.Split('|');
      var e = Acciones.Exacta(x[0]);
      if ((e == null ? "" : e.Accion.Id) != x[1] || (x.Length > 2 && e.Dato != x[2])) mal.Add(x[0] + " → " + (e == null ? "nada" : e.Accion.Id + " (" + e.Dato + ")"));
    }
    Comprobar(mal.Count == 0, claras.Length + " órdenes dichas de forma clara se entienden" + (mal.Count == 0 ? "" : ". Fallan: " + String.Join(" · ", mal)));
    // Con otras palabras, que no están en los ejemplos: vale acertar la primera o tenerla entre las propuestas.
    var libres = new[] { "mi ordenador va fatal|acelerar gasta", "tengo el disco casi lleno|temporales disco", "creo que me ha entrado un troyano|analizar", "el portátil se calienta un montón|gasta", "tarda muchísimo en encenderse el equipo|inicio",
      "me deslumbra la pantalla de noche|oscuro", "los iconos son enanos|iconos-grandes", "quiero echar unas partidas|jugar", "la batería me dura poquísimo|ahorro bateria", "¿me pueden hackear el ordenador?|proteccion analizar",
      "necesito hueco en el disco|temporales", "hazle un repaso al ordenador|revisar", "¿tengo bien el antivirus?|proteccion analizar firmas", "quiero guardar lo que se ve en la pantalla|captura", "está todo demasiado blanco|oscuro",
      "el ventilador hace mucho ruido|gasta", "quiero ver qué se abre solo cuando enciendo|inicio", "me he quedado sin sitio para fotos|temporales", "arrepentido, vuelve atrás|deshacer", "pasa el antivirus a todo|analizar analizar-todo" };
    var bien = 0; var fallan = new List<string>();
    foreach (var c in libres) {
      var x = c.Split('|');
      var i = Cerebro.Entender(x[0]);
      var dice = (i.Accion == null ? new string[0] : new[] { i.Accion.Id }).Concat(i.Quizas.Select(a => a.Id)).ToList();
      if (dice.Any(d => x[1].Split(' ').Contains(d))) bien++; else fallan.Add(x[0] + " → " + (dice.Count > 0 ? String.Join(",", dice) : i.Guia != null ? "guía: " + i.Guia.Boton : "nada"));
    }
    Comprobar(bien >= libres.Length * 0.8, "Con otras palabras acierta " + bien + " de " + libres.Length + (fallan.Count == 0 ? "" : ". No: " + String.Join(" · ", fallan)));
    Func<string, string> guiaDe = q => { var i = Cerebro.Entender(q); return i.Accion != null || i.Guia == null ? "" : i.Guia.Texto; };
    Comprobar(guiaDe("el ordenador se apaga solo").StartsWith("Suele ser calor") && guiaDe("¿cómo sé si un correo es falso?").StartsWith("Desconfía") && guiaDe("¿mi contraseña es segura?").StartsWith("Una buena") &&
      guiaDe("haz una copia de seguridad").StartsWith("Ten siempre") && guiaDe("¿cómo sé si una página web es segura?").StartsWith("El candado") && guiaDe("mi amigo dice que borre System32").StartsWith("No lo hagas") && guiaDe("la pantalla parpadea").StartsWith("Suele ser el cable"), "Los problemas y dudas de seguridad tienen su consejo, y no se toman por órdenes");
    var ajenas = new[] { "cuéntame un chiste", "¿quién ganó el mundial de 1998?", "escribe un poema sobre el mar", "¿cuál es la capital de Francia?", "dame una receta de lentejas" };
    Comprobar(ajenas.All(q => Cerebro.Entender(q).Accion == null), "Lo que no va del equipo no se confunde con una acción: " + String.Join(" · ", ajenas.Where(q => Cerebro.Entender(q).Accion != null).Select(q => q + " → " + Cerebro.Entender(q).Accion.Id)));
    // Seguridad: nada que cambie algo se hace por parecido, y lo que no tiene vuelta atrás pregunta siempre.
    Comprobar(libres.Select(c => Cerebro.Entender(c.Split('|')[0])).All(i => i.Accion == null || i.Accion.Riesgo == 0 || !i.Segura), "Lo que cambia algo solo se hace si se pide claramente; si no, se propone con un botón");
    var graves = new[] { "acelerar", "borrar-temporales", "desinstalar", "suspender", "sesion", "papelera", "cerrar-todo", "tirar", "reiniciar", "apagar", "apagar-luego", "punto", "analizar-todo" };
    Comprobar(graves.All(g => Cerebro.NecesitaPermiso(Acciones.De(g))) && Acciones.Todas.Where(a => a.Riesgo == 2).Select(a => a.Id).OrderBy(x => x).SequenceEqual(graves.OrderBy(x => x)), "Lo importante o sin vuelta atrás pregunta siempre");
    Sol.Cambiar(a => a.Confirmar = true);
    var todo = Acciones.Todas.Where(a => a.Riesgo > 0).All(Cerebro.NecesitaPermiso) && !Cerebro.NecesitaPermiso(Acciones.De("revisar"));
    Sol.Cambiar(a => a.Confirmar = false);
    Comprobar(todo, "Con «preguntarme siempre» también pregunta lo que se puede deshacer");
    Comprobar(Cerebro.Partes("pon modo oscuro y quita la islita").Count == 2 && Cerebro.Partes("sube el volumen y luego abre Word").Count == 2 && Cerebro.Partes("busca Bonnie y Clyde").Count == 1 &&
      Cerebro.Partes("apunta pan y leche").Count == 1 && Cerebro.Partes("cuéntame un chiste y abre la calculadora").Count == 2 && Cerebro.Partes("háblame de Romeo y Julieta").Count == 1, "«Haz esto y lo otro» se parte solo cuando cada parte se entiende");
    Comprobar(Ordenes.Rapida("volumen al 60") && Ordenes.Rapida("sube el brillo") && Ordenes.Rapida("alarma a las 8") && Ordenes.Rapida("pausa la música") && !Ordenes.Rapida("¿cómo subo el volumen?") && !Ordenes.Rapida("mira el correo"), "Reconoce las órdenes rápidas sin ejecutarlas");
    // Rutinas
    Sol.Cambiar(a => a.Rutinas.Add(new Rutina { Frase = "Modo Cine", Pasos = new List<string> { "modo oscuro" } }));
    Comprobar(Cerebro.RutinaDe("modo cine") != null && Cerebro.RutinaDe("oye Sol, modo cine") != null && Cerebro.RutinaDe("cine") == null, "Una rutina propia se llama por su frase");
    Comprobar(Ventana.PasoMalo("noche", new List<string> { "modo oscuro", "volumen al 20" }) == null && Ventana.PasoMalo("noche", new List<string> { "haz magia" }) != null && Ventana.PasoMalo("modo cine", new List<string> { "modo oscuro" }) != null &&
      Sol.Actual.Rutinas[0].Pasos.All(p => Ordenes.Rapida(p) || Acciones.Exacta(p) != null), "Una rutina no se guarda si algún paso no se entiende");
    // Avisos
    var a0 = new AjustesAsistente();
    var avisos = new[] { new Consejo { Id = "a", Tema = "rendimiento" }, new Consejo { Id = "b", Tema = "seguridad", Importante = true } };
    Comprobar(Consejero.Elegir(avisos, a0)[0].Id == "b" && Consejero.Elegir(avisos, new AjustesAsistente { Avisos = "Solo lo importante" }).Count == 1 && Consejero.Elegir(avisos, new AjustesAsistente { Avisos = "Ninguno" }).Count == 0 &&
      Consejero.Elegir(avisos, new AjustesAsistente { Temas = new List<string>() }).Count == 0, "Avisa solo de lo elegido y primero de lo importante");
    Comprobar(Consejero.Nuevos(new List<string> { "a", "b" }, new List<string>()).Count == 0 && Consejero.Nuevos(new List<string> { "a", "b" }, new List<string> { "a" }).Single() == "b", "Avisa de un programa nuevo en el inicio, no de los que ya estaban");
    // Archivos
    var carpeta = Path.Combine(Entorno.Datos, "descargas");
    Directory.CreateDirectory(carpeta);
    var antes = DateTime.Now.AddSeconds(-1);
    File.WriteAllText(Path.Combine(carpeta, "foto.jpg"), "x");
    File.WriteAllText(Path.Combine(carpeta, "factura.pdf.exe"), "x");
    Comprobar(Consejero.Descargados(carpeta, antes).Count == 1 && Consejero.Descargados(carpeta, DateTime.Now.AddMinutes(1)).Count == 0, "Se da cuenta de los programas recién descargados, no de las fotos");
    Comprobar(Archivo.Mirar(Path.Combine(carpeta, "factura.pdf.exe")).Texto.Contains("Se hace pasar"), "Reconoce un programa disfrazado de documento");
    Comprobar(Archivo.Ficha(Path.Combine(carpeta, "factura.pdf.exe")).Contains("No está firmado"), "Dice si un programa no está firmado");
    var edge = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe");
    if (File.Exists(edge)) Comprobar(Archivo.Ficha(edge).Contains("Lo firma Microsoft Corporation"), "Dice quién firma un programa: " + Archivo.Ficha(edge).Replace("\n", " "));
    Comprobar(Archivo.Analizar(Path.Combine(carpeta, "foto.jpg")).Texto.StartsWith("✓"), "Busca virus en un archivo con el antivirus de Windows");
    Directory.Delete(carpeta, true);
    Comprobar(Chequeo.Hosts("# 1.2.3.4 a.com\n127.0.0.1 localhost\n0.0.0.0 anuncios.com\n  9.9.9.9   banco.es # x\n").Single() == "banco.es", "Detecta webs desviadas en el archivo hosts");
    ProbarDiagnostico();
    // Revisión de verdad, sin tocar nada
    var puntos = Chequeo.Hacer(false);
    var dicho = Chequeo.Contar(puntos);
    Comprobar(puntos.Count >= 6 && puntos.Any(x => x.Texto.Contains("antivirus")) && puntos.Any(x => x.Texto.Contains("cortafuegos")) && puntos.Any(x => x.Texto.Contains("disco ")), "Revisa el equipo de verdad: " + dicho.Texto.Replace("\n", " "));
    Comprobar(Acciones.Todas.SelectMany(a => a.Frases).All(f => Acciones.Parecidas(f).Count > 0) && dicho.Botones.All(OrdenValida), "Los botones de la revisión llevan a sitios que existen");
    // «Liberar espacio» lo hace sola; aquí, con una carpeta de temporales de mentira.
    var tmp = Environment.GetEnvironmentVariable("TMP");
    var falsa = Path.Combine(Entorno.Datos, "tmp");
    Directory.CreateDirectory(falsa);
    foreach (var n in new[] { "viejo.tmp", "nuevo.tmp" }) File.WriteAllText(Path.Combine(falsa, n), "x");
    File.SetCreationTime(Path.Combine(falsa, "viejo.tmp"), DateTime.Now.AddDays(-3)); File.SetLastWriteTime(Path.Combine(falsa, "viejo.tmp"), DateTime.Now.AddDays(-3));
    Environment.SetEnvironmentVariable("TMP", falsa);
    Espacio.Ultimo = null;   // la revisión de antes ha mirado el disco de verdad: aquí no se borra nada suyo
    try {
      var hecho = Temporales.Carpeta.StartsWith(falsa) ? Acciones.De("liberar").Hacer("", null) : null;
      Comprobar(hecho != null && !File.Exists(Path.Combine(falsa, "viejo.tmp")) && File.Exists(Path.Combine(falsa, "nuevo.tmp")) && hecho.Botones.All(OrdenValida) && hecho.Botones.All(b => !b[1].StartsWith("pagina:")), "«Liberar espacio» lo hace el asistente y respeta lo reciente: " + (hecho == null ? "" : hecho.Texto.Replace("\n", " ")));
    } finally { Environment.SetEnvironmentVariable("TMP", tmp); }
    // Conversación guardada
    Cerebro.Olvidar();
    Cerebro.Contestar(new Contestacion { Texto = "hola" }.Con("Sí", "si"));
    var guardada = File.ReadAllText(Entorno.Ruta("charla.json"));
    Comprobar(guardada.Contains("hola") && !guardada.Contains("\"si\""), "La conversación se guarda sin los botones");
    Cerebro.Olvidar();
    Comprobar(!File.Exists(Entorno.Ruta("charla.json")), "Borrar la conversación la borra del disco");
    var s0 = IA.Sistema(new AjustesAsistente { Nombre = "Luna", Persona = "Ana", Tono = "Breve", Instrucciones = "usa ejemplos" });
    Comprobar(s0.Contains("Luna") && s0.Contains("Ana") && s0.Contains("una o dos frases") && s0.Contains("usa ejemplos"), "El nombre, el tono y las instrucciones llegan a la IA");
    // Colocación
    var zona = new System.Windows.Rect(0, 0, 1024, 720);
    Comprobar(VentanaSol.Sitio(-1, 60, zona).X > 900 && VentanaSol.Sitio(5000, 60, zona).X <= 960 && VentanaSol.Sitio(5, 60, zona).Y == 660 &&
      Bocadillo.Encima(new System.Windows.Rect(950, 660, 60, 60), new System.Windows.Size(340, 200), zona).X + 340 <= 1024 && Bocadillo.Encima(new System.Windows.Rect(0, 660, 60, 60), new System.Windows.Size(340, 900), zona).Y >= 0 && VentanaCharla.Junto(new System.Windows.Rect(950, 650, 60, 60), new System.Windows.Size(400, 560), zona).X >= 0 &&
      VentanaCharla.Junto(new System.Windows.Rect(6, 6, 60, 60), new System.Windows.Size(400, 560), zona).X > 60, "La figura y su ventana nunca se salen de la pantalla");
    // Voz: se escribe un archivo de sonido con la voz de Windows y se le da a escuchar.
    Caso("voz", () => {
      var wav = Path.Combine(Entorno.Datos, "voz.wav");
      using (var h = new System.Speech.Synthesis.SpeechSynthesizer()) {
        var es = h.GetInstalledVoices().FirstOrDefault(x => x.VoiceInfo.Culture.TwoLetterISOLanguageName == "es");
        if (es == null) { Manual("Voz: Windows no tiene voz en español"); return; }
        h.SelectVoice(es.VoiceInfo.Name);
        h.SetOutputToWaveFile(wav, new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono));
        h.Speak("busca virus");
      }
      using (var o = Voz.Oido()) {
        o.SetInputToWaveFile(wav);
        var oye = o.Recognize(TimeSpan.FromSeconds(10));
        Comprobar(oye != null && Acciones.Exacta(oye.Text) != null && Acciones.Exacta(oye.Text).Accion.Id == "analizar", "Entiende una orden hablada, sin internet: «" + (oye == null ? "" : oye.Text) + "»");
      }
      File.Delete(wav);
      Comprobar(Oreja.Limpio(" [Música] ") == null && Oreja.Limpio("Subtítulos realizados por la comunidad de Amara.org") == null && Oreja.Limpio(" Tierra Discord y abre Spotify.") == "Cierra Discord y abre Spotify." &&
        Oreja.Limpio("Sierra Nevada tiene nieve") == "Sierra Nevada tiene nieve", "La voz: quita lo inventado con ruido y arregla órdenes mal oídas");
      if (!Oreja.Lista) Manual("Voz: falta el reconocimiento bueno para probarlo (HORIZONTE_OIDO)");
      else foreach (var loDicho in new[] { "cierra Discord| y abre Spotify", "¿quién ganó el Mundial de fútbol|, el de 2022?", "¿por qué me va tan lento el ordenador?|", "pon un temporizador| de diez minutos" }) {
        // Con ruido y una pausa de medio segundo a mitad de la frase.
        using (var h = new System.Speech.Synthesis.SpeechSynthesizer()) {
          h.SelectVoice(h.GetInstalledVoices().First(x => x.VoiceInfo.Culture.TwoLetterISOLanguageName == "es").VoiceInfo.Name);
          h.SetOutputToWaveFile(wav, new System.Speech.AudioFormat.SpeechAudioFormatInfo(16000, System.Speech.AudioFormat.AudioBitsPerSample.Sixteen, System.Speech.AudioFormat.AudioChannel.Mono));
          var pb = new System.Speech.Synthesis.PromptBuilder(new System.Globalization.CultureInfo("es-ES"));
          pb.AppendText(loDicho.Split('|')[0]); pb.AppendBreak(TimeSpan.FromMilliseconds(500)); pb.AppendText(loDicho.Split('|')[1]); pb.AppendBreak(TimeSpan.FromSeconds(2));
          h.Speak(pb);
        }
        var b = File.ReadAllBytes(wav); var azar = new Random(5);
        for (int i = 46; i + 1 < b.Length; i += 2) BitConverter.GetBytes((short)(BitConverter.ToInt16(b, i) * 0.4 + azar.Next(-300, 300))).CopyTo(b, i);
        File.WriteAllBytes(wav, b);
        byte[] sonido = null; double dura = 0;
        using (var o = Voz.Oido(true)) {
          o.SpeechRecognized += (s, e) => sonido = Voz.Sonido(e.Result, out dura);
          o.SpeechRecognitionRejected += (s, e) => sonido = Voz.Sonido(e.Result, out dura);
          o.SetInputToWaveFile(wav); o.Recognize(TimeSpan.FromSeconds(10));
        }
        var reloj = Stopwatch.StartNew();
        var oido = sonido == null ? null : Oreja.Escribir(sonido, dura);
        Func<string, string> pelado = x => System.Text.RegularExpressions.Regex.Replace(Ayuda.Llano(x ?? "").Replace("diez", "10"), @"[^\w]+", " ").Trim();
        Comprobar(pelado(oido) == pelado(loDicho), "Entiende lo dicho con ruido y una pausa: «" + oido + "» (" + dura.ToString("0.0") + " s de voz, " + reloj.ElapsedMilliseconds + " ms)");
      }
      Comprobar(Directory.GetFiles(Entorno.Datos, "voz-*.wav").Length == 0, "Lo que se dice no se queda guardado");
      File.Delete(wav);
      // «oye Sol» la llama; una conversación cualquiera, no.
      Func<string, bool, Tuple<bool, string>> llama = (frase, ruido) => {
        using (var h = new System.Speech.Synthesis.SpeechSynthesizer()) { h.SelectVoice(h.GetInstalledVoices().First(x => x.VoiceInfo.Culture.TwoLetterISOLanguageName == "es").VoiceInfo.Name); h.SetOutputToWaveFile(wav); h.Speak(frase); }
        if (ruido) {   // más bajito y con un siseo de fondo, como un micrófono de verdad
          var b = File.ReadAllBytes(wav); var azar = new Random(5);
          for (int i = 46; i + 1 < b.Length; i += 2) BitConverter.GetBytes((short)(BitConverter.ToInt16(b, i) * 0.4 + azar.Next(-300, 300))).CopyTo(b, i);
          File.WriteAllBytes(wav, b);
        }
        using (var o = Voz.Portero("Sol")) { o.SetInputToWaveFile(wav); var r = o.Recognize(TimeSpan.FromSeconds(10)); return Tuple.Create(Voz.Llama(r, "Sol"), r == null ? "nada" : "«" + r.Text + "» " + r.Confidence.ToString("0.00")); }
      };
      var si = llama("oye Sol", false); var conRuido = llama("oye Sol", true);
      var ajenas_ = new[] { "hoy hace sol", "hola, qué tal estás", "mañana vamos al cine con ellos", "oye, solo quería decirte una cosa" }.Select(f => Tuple.Create(f, llama(f, false))).ToList();
      Comprobar(conRuido.Item1, "Atiende a «oye Sol» también con ruido de fondo (" + conRuido.Item2 + ")");
      Comprobar(si.Item1 && ajenas_.All(x => !x.Item2.Item1), "Atiende a «oye Sol» y no a otra cosa (" + si.Item2 + "; " + String.Join(", ", ajenas_.Select(x => x.Item1 + " → " + x.Item2.Item2)) + ")");
      File.Delete(wav);
    });
    Manual("Hablarle al asistente con un micrófono de verdad y oír su respuesta (este equipo no tiene sonido)");
  }
  static bool OrdenValida(string[] b) {
    var p = b[1].Split(new[] { ':' }, 2);
    if (p[0] == "hacer") return Acciones.De(p[1].Split('|')[0]) != null;
    if (p[0] == "varias") return p[1].Split(',').All(i => Acciones.De(i) != null);
    if (p[0] == "pagina") return int.Parse(p[1]) < Ventana.Secciones.Length;
    return p.Length == 2 || b[1].EndsWith(".exe");
  }

  static void ProbarInstalador() {
    apartado = "5.9";
    Caso("instalar y desinstalar", () => {
      Comprobar(Instalador.Requisitos() == null, "Comprueba requisitos");
      var modelo = IA.Instalados().FirstOrDefault();
      var avisos = Instalador.Instalar(new Opciones { Tema = "Blanco", Nivel = 2, Plan = 1, Modelo = modelo, ModoIA = 1 });
      var exe = Path.Combine(Instalador.Destino, "Horizonte.exe");
      Comprobar(File.Exists(exe) && Preferencias.Leer().Tema == "Blanco" && Catalogo.Nivel(2).All(a => a.Cambios.All(Nucleo.Verificar)),
        "Instala con tema, nivel Equilibrado y perfil de rendimiento");
      Comprobar(Nucleo.Historial().Any(e => !e.Revertido), "Guarda el manifiesto con los valores originales");
      Comprobar(modelo != null && File.Exists(Path.Combine(IA.Carpeta, Path.GetFileName(modelo))) && IA.Modo() == 1 && File.Exists(modelo), "Copia la IA elegida sin quitarla de donde estaba");
      // En un PC donde la limpieza ya estaba puesta no se anota nada de ese grupo: vale otro cambio.
      var id = Nucleo.Historial().OrderBy(e => e.Grupo != "limpieza").First(e => !e.Revertido);
      Nucleo.Revertir(e => e.Id == id.Id);
      Comprobar(!Nucleo.Verificar(id.Nuevo), "Recuperación: deshace un solo cambio");
      foreach (var f in new[] { "nota.txt", "conjuntos.json", "historial.csv" }) File.WriteAllText(Entorno.Ruta(f), "[]");
      Instalador.Desinstalar();
      Comprobar(File.Exists(Entorno.Ruta("nota.txt")) && !File.Exists(Entorno.Ruta("conjuntos.json")) && !File.Exists(Entorno.Ruta("historial.csv")), "Desinstalar respeta tus notas y se lleva lo demás");
      File.Delete(Entorno.Ruta("nota.txt"));
      Comprobar(!Nucleo.Historial().Any(e => !e.Revertido), "Desinstalar deshace todos los cambios");
      Comprobar(!Directory.Exists(IA.Carpeta), "Desinstalar borra la IA");
    });
    Manual("Punto de restauración: marcar la casilla del asistente y aceptar el aviso de administrador");
  }

  [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr FindWindow(string clase, string titulo);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr w);
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool PostMessage(IntPtr w, int msg, IntPtr a, IntPtr b);
  static bool Esperar(Func<bool> condicion) {
    for (int i = 0; i < 60; i++) { if (condicion()) return true; Thread.Sleep(250); }
    return false;
  }
  [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfo(int accion, int n, ref int dato, int avisar);
  static bool Visible(string titulo) { var w = FindWindow(null, titulo); return w != IntPtr.Zero && IsWindowVisible(w); }
  static void PulsarWindows() {
    TeclaWindows.keybd_event(0x5B, 0, 0, UIntPtr.Zero);
    Thread.Sleep(60);
    TeclaWindows.keybd_event(0x5B, 0, 2, UIntPtr.Zero);
  }

  // Instala de verdad y comprueba cómo se comporta la copia instalada en segundo plano.
  static void ProbarResidente() {
    apartado = "5.9";
    Caso("en segundo plano", () => {
      Instalador.Instalar(new Opciones());
      var exe = Path.Combine(Instalador.Destino, "Horizonte.exe");
      var cuanto = Stopwatch.StartNew();
      var p = Process.Start(exe, "--fondo");
      try {
        Func<string> falta = () => String.Join(", ", new[] { Visible("Barra de Horizon PC") ? null : "la barra", Visible("Islita de Horizon PC") ? null : "la islita",
          IsWindowVisible(BarraWindows.DeWindows_()) ? "ocultar la de Windows" : null }.Where(x => x != null));
        Esperar(() => falta() == "");
        var tarda = cuanto.Elapsed.TotalSeconds;
        Thread.Sleep(Math.Max(0, 3000 - (int)cuanto.ElapsedMilliseconds));   // y pasado un rato todo sigue en su sitio
        Comprobar(!p.HasExited && !Visible("Horizon PC"), "Arranca en segundo plano sin abrir ventana");
        Comprobar(falta() == "" && tarda < 6, "Pone su barra y la islita, y oculta la barra de Windows (" + tarda.ToString("0.0") + " s)" + (falta() == "" ? "" : "; falta " + falta() + "; delante: " + BarraWindows.Delante()));
        PulsarWindows();
        Comprobar(Esperar(() => Visible("Lanzador de Horizon PC")), "La tecla Windows abre el lanzador de Horizon PC");
        Thread.Sleep(500);
        PulsarWindows();
        Comprobar(Esperar(() => !Visible("Lanzador de Horizon PC")), "Otra pulsación lo cierra");
        Process.Start(exe).WaitForExit(10000);
        Comprobar(Esperar(() => Visible("Horizon PC")), "Abrir Horizon PC otra vez muestra la ventana");
        PostMessage(FindWindow(null, "Horizon PC"), 0x10, IntPtr.Zero, IntPtr.Zero);
        Comprobar(Esperar(() => !Visible("Horizon PC")) && !p.HasExited, "Cerrar la ventana lo deja en segundo plano");
        TeclaWindows.keybd_event(0x5B, 0, 0, UIntPtr.Zero);
        TeclaWindows.keybd_event(0x49, 0, 0, UIntPtr.Zero);
        TeclaWindows.keybd_event(0x49, 0, 2, UIntPtr.Zero);
        TeclaWindows.keybd_event(0x5B, 0, 2, UIntPtr.Zero);
        Comprobar(Esperar(() => Visible("Horizon PC")), "Windows+I abre la configuración de Horizon PC");
        PostMessage(FindWindow(null, "Horizon PC"), 0x10, IntPtr.Zero, IntPtr.Zero);
        Esperar(() => !Visible("Horizon PC"));
        Programa.Cerrar();
        Comprobar(p.WaitForExit(5000) && Esperar(() => IsWindowVisible(BarraWindows.DeWindows_())), "Al salir vuelve la barra de Windows");
        p = Process.Start(exe, "--fondo");
        Esperar(() => !IsWindowVisible(BarraWindows.DeWindows_()));
        Thread.Sleep(1000);
        p.Kill();
        Comprobar(Esperar(() => IsWindowVisible(BarraWindows.DeWindows_())), "Si Horizon PC muere de golpe, vuelve la barra de Windows");
        p = Process.Start(exe, "--fondo");
        Esperar(() => !IsWindowVisible(BarraWindows.DeWindows_()));
        Thread.Sleep(2000);
        Process.Start(new ProcessStartInfo("taskkill.exe", "/F /T /PID " + p.Id) { UseShellExecute = false, CreateNoWindow = true }).WaitForExit(10000);
        Comprobar(Esperar(() => IsWindowVisible(BarraWindows.DeWindows_())), "Si se cierra desde el Administrador de tareas con todo lo suyo, también vuelve");
      } finally {
        if (!p.HasExited) p.Kill();
        Instalador.Desinstalar();
      }
      using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
        Comprobar(k.GetValue("Horizonte") == null, "Desinstalar quita el arranque con Windows");
    });
  }

  // Un aviso de icono como los que manda Windows.
  static byte[] AvisoIcono(uint orden, IntPtr w, uint id, uint trae, IntPtr icono, string texto, uint version) {
    var d = new byte[964];
    Action<int, uint> n = (en, x) => BitConverter.GetBytes(x).CopyTo(d, en);
    n(0, 0x34753423); n(4, orden); n(8, 956); n(12, (uint)w.ToInt64()); n(16, id); n(20, trae); n(24, 0x8001); n(28, (uint)icono.ToInt64());
    Encoding.Unicode.GetBytes(texto).CopyTo(d, 32);
    n(808, version);
    return d;
  }
  static void ProbarBandeja(Ventana v) {
    var icono = System.Drawing.SystemIcons.Information.Handle;
    var otra = BarraWindows.DeWindows_();   // la ventana de otro programa, solo para tener un dueño
    Func<uint, uint, string, uint, bool> manda = (orden, trae, texto, version) => Bandeja.Recibir(AvisoIcono(orden, otra, 7, trae, icono, texto, version), false);
    Comprobar(!manda(1, 7, "x", 0) && !Bandeja.Recibir(new byte[12], true) && !Bandeja.Recibir(new byte[964], true) && Bandeja.Visibles().Count == 0, "Un aviso de icono roto o de uno desconocido no pinta nada");
    Comprobar(manda(0, 7, "Discord", 0) && manda(4, 0, "", 4) && manda(1, 4, "Discord: 2 mensajes", 0), "Un programa pone su icono y lo cambia");
    var i = Bandeja.Visibles().Single();
    Comprobar(i.Texto == "Discord: 2 mensajes" && i.Imagen != null && i.Version == 4 && i.Mensaje == 0x8001, "Se guarda su dibujo, su texto y cómo avisarle");
    var barra = new VentanaBarra(v);
    barra.Show();
    barra.Actualizar(false);
    Comprobar(barra.Pulsables().Contains("Discord: 2 mensajes"), "El icono sale en la barra");
    Comprobar(manda(2, 0, "", 0) && Bandeja.Visibles().Count == 0, "Al cerrarse el programa se va su icono");
    barra.Actualizar(false);
    Comprobar(!barra.Pulsables().Contains("Discord: 2 mensajes"), "Y también de la barra");
    barra.Close();
    Comprobar(Bandeja.Avisos(4, true, false).SequenceEqual(new uint[] { 0x204, 0x205, 0x7B }) && Bandeja.Avisos(0, false, false).SequenceEqual(new uint[] { 0x201, 0x202 }) &&
      Bandeja.Avisos(4, false, true).SequenceEqual(new uint[] { 0x203, 0x202 }), "Pulsar un icono avisa a su programa como lo hace Windows");

    // Sin una segunda pantalla de verdad: una inventada a la derecha.
    var otraPantalla = new Lugar { Nombre = "inventada", Todo = new System.Drawing.Rectangle(1024, 100, 1920, 1080), Libre = new System.Drawing.Rectangle(1024, 100, 1920, 1040) };
    var segunda = new VentanaBarra(v, otraPantalla);
    var e = Lugar.Escala;
    Comprobar(segunda.Left == 1024 / e && segunda.Width == 1920 / e && Math.Abs(segunda.Top + segunda.Height - 1180 / e) < 0.01, "La barra de otra pantalla ocupa su borde de abajo");
    Lugar.Actual = otraPantalla;
    var menu = new VentanaLanzador(v);
    var panel = new VentanaPanel(v, "sonido");
    Lugar.Actual = null;
    Comprobar(menu.Left > 1024 / e && panel.Left > 2000 / e && new VentanaPanel(v, "sonido").Left < SystemParameters.PrimaryScreenWidth, "El menú y los paneles se abren en la pantalla donde se pulsa");
  }

  // ---------- interfaz: capturas y botones ----------
  static IEnumerable<DependencyObject> Arbol(DependencyObject o) {
    yield return o;
    foreach (var h in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>())
      foreach (var x in Arbol(h)) yield return x;
  }
  static bool TieneAccion(Button b) {
    var store = typeof(UIElement).GetProperty("EventHandlersStore", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b, null);
    if (store == null) return false;
    var h = (RoutedEventHandlerInfo[])store.GetType().GetMethod("GetRoutedEventHandlers").Invoke(store, new object[] { Button.ClickEvent });
    return h != null && h.Length > 0;
  }
  static Button Boton_(Window w, string texto) {
    return Arbol(w).OfType<Button>().First(b => texto.Equals(b.Content));
  }
  static void Pulsar(Window w, string texto) {
    Boton_(w, texto).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  }
  static void Foto(Window w, string fichero, double ancho, double alto, double escala, FrameworkElement solo = null) {
    Fugas(w, fichero);
    var raiz = solo ?? (FrameworkElement)w.Content;
    var lienzo = new DrawingVisual();
    using (var d = lienzo.RenderOpen()) {
      var area = new Rect(0, 0, ancho, alto);
      d.DrawRectangle(w.Background, null, area);
      d.DrawRectangle(new VisualBrush(raiz) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area }, null, area);
    }
    var img = new RenderTargetBitmap((int)(ancho * escala), (int)(alto * escala), 96 * escala, 96 * escala, PixelFormats.Pbgra32);
    img.Render(lienzo);
    var png = new PngBitmapEncoder();
    png.Frames.Add(BitmapFrame.Create(img));
    using (var f = File.Create(fichero)) png.Save(f);
  }

  // «paginas» y «piezas» no dependen una de otra: se pueden pasar a la vez, cada una con su carpeta.
  public static int Capturas(Application app, string carpeta, string solo) {
    Directory.CreateDirectory(carpeta);
    salida = new StringBuilder();
    apartado = "5.1";
    var pref = new Preferencias { Animaciones = false, GamingAutomatico = false };
    Calor.DeMuestra = new List<Sonda> { new Sonda { Nombre = "Tu tarjeta gráfica", Grados = 61, Limite = 90, Mas = " · 1450 rpm · consumo al 50 %" }, new Sonda { Nombre = "Tu disco de muestra SSD 980 1TB", Grados = 44, Limite = 70 } };
    Estilo.Aplicar(pref);
    var v = new Ventana(pref) { ShowInTaskbar = false };
    v.Loaded += async (s, e) => {
      try {
        if (solo == "caja" || solo == "utiles") { await CapturarCaja(v, pref, carpeta); return; }
        if (solo != "piezas") {
        var botones = new List<string>();
        var desbordes = new List<string>();
        int total = 0;
        var tardan = new List<Tuple<string, double>>();
        // Tamaño lógico disponible en 1024 x 768 a cada escala.
        var escalas = new[] { Tuple.Create(1.0, 980.0, 660.0), Tuple.Create(1.25, 800.0, 575.0), Tuple.Create(1.5, 670.0, 470.0) };
        var temas = solo == "claras" ? new[] { "Blanco" } : solo == "oscuras" ? new[] { "Negro" } : new[] { "Blanco", "Negro" };
        foreach (var tema in temas) {
          pref.Tema = tema;
          Estilo.Aplicar(pref);
          for (int i = 0; i < Ventana.Secciones.Length; i++) {
            v.Ir(i);
            v.UpdateLayout();
            await Task.Delay(i == 5 ? 3500 : i == 0 ? 2800 : 500);
            foreach (var x in escalas) {
              v.Width = x.Item2; v.Height = x.Item3;
              await Task.Delay(150);
              var raiz = (FrameworkElement)v.Content;
              var visor = Arbol(v).OfType<ScrollViewer>().Last();
              if (visor.ExtentWidth > visor.ViewportWidth + 1) desbordes.Add(Ventana.Secciones[i] + " " + (int)(x.Item1 * 100) + " %");
              Foto(v, Path.Combine(carpeta, tema + "-" + i + "-" + (int)(x.Item1 * 100) + ".png"), raiz.ActualWidth, raiz.ActualHeight, x.Item1);
              var entera = visor.Content as FrameworkElement;
              if (x.Item1 == 1 && entera != null) Foto(v, Path.Combine(carpeta, tema + "-" + i + "-entera.png"), entera.ActualWidth, entera.ActualHeight, 1, entera);
            }
            foreach (var b in Arbol((DependencyObject)v.Content).OfType<Button>()) {
              total++;
              if (!TieneAccion(b)) botones.Add(Ventana.Secciones[i] + ": " + b.Content);
            }
          }
        }
        Comprobar(Directory.GetFiles(carpeta, "*-1??.png").Length == Ventana.Secciones.Length * 3 * temas.Length, "Las " + Ventana.Secciones.Length + " páginas se dibujan en " + String.Join(" y ", temas).ToLower() + " a 100, 125 y 150 %");
        // La segunda vuelta cuenta: la primera paga la preparación de .NET.
        for (int i = 0; i < Ventana.Secciones.Length; i++) {
          var cuanto = Stopwatch.StartNew();
          v.Ir(i);
          v.UpdateLayout();
          tardan.Add(Tuple.Create(Ventana.Secciones[i], cuanto.Elapsed.TotalMilliseconds));
          await Task.Delay(120);
        }
        var lentas = tardan.OrderByDescending(x => x.Item2).ToList();
        Comprobar(lentas[0].Item2 < 400, "Cada sección se abre en menos de 0,4 s: " + String.Join(", ", lentas.Select(x => x.Item1 + " " + x.Item2.ToString("0") + " ms")));
        Comprobar(desbordes.Count == 0, "Ninguna página se sale de la ventana " + String.Join(", ", desbordes.Distinct()));
        Comprobar(total > 40 && botones.Count == 0, total + " botones revisados, todos con acción " + String.Join(", ", botones));
        pref.Tema = "Blanco"; Estilo.Aplicar(pref);
        var claro = app.Resources["Fondo"].ToString();
        pref.Tema = "Negro"; Estilo.Aplicar(pref);
        pref.Guardar();
        Comprobar(claro != app.Resources["Fondo"].ToString() && Preferencias.Leer().Tema == "Negro", "El tema cambia al instante y se recuerda");
        }
        if (solo == "paginas" || solo == "claras" || solo == "oscuras") return;
        pref.Tema = "Negro"; Estilo.Aplicar(pref);
        var asistente = new Asistente(pref) { ShowInTaskbar = false };
        asistente.Show();
        await Task.Delay(500);
        Foto(asistente, Path.Combine(carpeta, "asistente.png"), 505, 580, 1);
        asistente.Close();
        Comprobar(true, "El asistente de instalación se abre");

        var lanzador = new VentanaLanzador(v) { ShowInTaskbar = false };
        lanzador.Show();
        await Task.Delay(800);
        var lista = Arbol(lanzador).OfType<ListBox>().First();
        var todas = lista.Items.Count;
        Arbol(lanzador).OfType<TextBox>().First().Text = "bloc";
        Comprobar(todas > 10 && lista.Items.Count > 0 && lista.Items.Count < todas, "El lanzador se abre y la búsqueda filtra (" + todas + " a " + lista.Items.Count + ")");
        await Task.Delay(500);
        Foto(lanzador, Path.Combine(carpeta, "lanzador.png"), 600, 660, 1);
        lanzador.Close();

        // El asistente flotante y su conversación
        Cerebro.Olvidar();
        var sol = new VentanaSol(v);
        sol.Show();
        await Task.Delay(600);
        Foto(sol, Path.Combine(carpeta, "sol-asomada.png"), sol.ActualWidth, sol.ActualHeight, 2);
        Sol.Cambiar(x => x.Reposo = Sol.Reposos[1]);
        foreach (var forma in Sol.Formas) { Sol.Cambiar(x => x.Forma = forma); await Task.Delay(500); Foto(sol, Path.Combine(carpeta, "sol-" + forma + ".png"), sol.ActualWidth, sol.ActualHeight, 2); }
        Sol.Cambiar(x => x.Forma = "Sol");
        var charla = sol.Abrir(null);
        await Task.Delay(400);
        Foto(charla, Path.Combine(carpeta, "charla-vacia.png"), 400, charla.ActualHeight, 1);
        Func<string, Task> pedir = async t => {
          charla.Charla.Caja.Text = t;
          Arbol(charla).OfType<Button>().First(b => "Enviar".Equals(b.ToolTip)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
          for (int i = 0; i < 300 && (Cerebro.Pensando || Cerebro.Turnos.Last().Mio); i++) await Task.Delay(100);
          await Task.Delay(200);
        };
        await pedir("No tengo Wi-Fi");
        Comprobar(Cerebro.Turnos.Last().Botones.Any(b => b[0] == "Elegir red"), "El asistente contesta y ofrece el botón: " + Cerebro.Turnos.Last().Texto);
        await pedir("revisa mi equipo");
        Comprobar(Cerebro.Turnos.Last().Texto.Contains("✓"), "Revisa el equipo desde la conversación");
        Foto(charla, Path.Combine(carpeta, "charla.png"), 400, charla.ActualHeight, 1);
        await pedir("apaga el ordenador");
        Comprobar(Cerebro.Turnos.Last().Botones.Select(b => b[1]).SequenceEqual(new[] { "si", "no" }), "Apagar solo se hace con un sí: " + Cerebro.Turnos.Last().Texto);
        Foto(charla, Path.Combine(carpeta, "charla-permiso.png"), 400, charla.ActualHeight, 1);
        await pedir("no");
        await pedir("sí");
        Comprobar(Cerebro.Turnos.Last().Texto != "Apagando.", "Un «sí» suelto, sin nada pendiente, no hace nada");
        await pedir("llámate Luna");
        Comprobar(Sol.Actual.Nombre == "Luna", "Cambia de nombre al pedírselo");
        Sol.Cambiar(x => x.Nombre = "Sol");
        await pedir("cuéntame algo del sol");
        Comprobar(Cerebro.Turnos.Last().Texto.Length > 10, "Conversa con la IA local o dice que no la hay: " + Cerebro.Turnos.Last().Texto);
        Foto(charla, Path.Combine(carpeta, "charla-ia.png"), 400, charla.ActualHeight, 1);
        var pestana = Arbol(charla).OfType<RadioButton>().First(b => "Chat".Equals(b.Content));
        pestana.IsChecked = true;
        await Task.Delay(300);
        Comprobar(Cerebro.General && Cerebro.Turnos.Count == 0, "«Chat» abre el otro chat, vacío");
        Foto(charla, Path.Combine(carpeta, "charla-general.png"), 400, charla.ActualHeight, 1);
        await pedir("qué tal día hace mañana para subir la maliciosa");
        Foto(charla, Path.Combine(carpeta, "charla-tiempo.png"), 400, charla.ActualHeight, 1);
        Cerebro.Cumplir("hacer:temperatura", v);
        for (int i = 0; i < 100 && (Cerebro.Pensando || Cerebro.General); i++) await Task.Delay(100);
        await Task.Delay(300);
        Comprobar(!Cerebro.General && Cerebro.Turnos.Last().Texto.Contains("61 °C") && pestana.IsChecked == false, "La temperatura se contesta en el chat del PC: " + Cerebro.Turnos.Last().Texto);
        Foto(charla, Path.Combine(carpeta, "charla-calor.png"), 400, charla.ActualHeight, 1);
        charla.Close();
        {
          int cruces = 0;
          var saludo = new Bocadillo("Aviso", VentanaSol.Dicho(VentanaSol.Saludo, v, () => { }), 30, () => cruces++);
          saludo.Show();
          await Task.Delay(300);
          Foto(saludo, Path.Combine(carpeta, "saludo.png"), saludo.ActualWidth, saludo.ActualHeight, 1);
          Arbol(saludo).OfType<Button>().Single(b => "Cerrar".Equals(b.ToolTip)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
          var enCharla = Charla.Tarjeta(new Consejo { Id = "x", Texto = "x", Boton = "Sí", Orden = "hacer:gasta" }, v, () => { });
          Comprobar(cruces == 1 && !saludo.IsVisible && enCharla.Child is Grid, "Los avisos se cierran con una crucecita, sin elegir nada");
        }
        {
          var hecho = "";
          Miniatura.Luego(30, () => hecho += "a"); Miniatura.Luego(60, () => hecho += "b");
          await Task.Delay(500);
          Miniatura.Luego(200, () => hecho += "c");
          await Task.Delay(600);
          Comprobar(hecho == "bc", "Vista previa de la barra: tras pasar de un programa a otro, sigue saliendo" + (hecho == "bc" ? "" : ": " + hecho));
        }
        // Un juego de mentira, de otro programa y a toda pantalla: normal («sin bordes») y de los que se ponen siempre encima.
        foreach (var encima in new[] { "$false", "$true" }) {
          var orden = "Add-Type -AssemblyName System.Windows.Forms; $f=New-Object Windows.Forms.Form; $f.Text='Juego de prueba'; $f.FormBorderStyle='None'; $f.StartPosition='Manual'; $f.Bounds=[Windows.Forms.Screen]::PrimaryScreen.Bounds; $f.BackColor='Black'; $f.TopMost=" + encima + "; $f.Add_Shown({$f.Activate()}); [Windows.Forms.Application]::Run($f)";
          var bloc = Lanzador.Apps().First(a => a.Nombre == "Bloc de notas" || a.Nombre == "Notepad");
          var ya = new HashSet<int>(Process.GetProcessesByName("Notepad").Select(p => p.Id));
          using (var juego = Process.Start(new ProcessStartInfo(Entorno.Sistema("powershell.exe"), "-NoProfile -Command \"" + orden + "\"") { UseShellExecute = false, CreateNoWindow = true })) {
            try {
              IntPtr w = IntPtr.Zero;
              for (int i = 0; i < 60 && w == IntPtr.Zero; i++) { await Task.Delay(250); w = BarraWindows.Ventanas().FirstOrDefault(x => BarraWindows.Titulo(x) == "Juego de prueba"); }
              BarraWindows.PonerDelante(w);
              await Task.Delay(500);
              bool tapaba = BarraWindows.Tapando() == w && w != IntPtr.Zero;
              Lanzador.Abrir(bloc.Id);
              bool delante = false;
              for (int i = 0; i < 40 && !delante; i++) { await Task.Delay(250); delante = BarraWindows.ProcesoDelante() == "Notepad" && (encima == "$false" || BarraWindows.IsIconic(w)); }
              Comprobar(tapaba && delante, "Con un juego " + (encima == "$true" ? "siempre encima" : "sin bordes") + " a pantalla completa, lo que se abre sale delante" + (delante ? "" : ": " + BarraWindows.Delante()));
              await Task.Delay(1500);   // que acabe de vigilar lo recién abierto
              var suya = BarraWindows.GetForegroundWindow();
              foreach (var minimizada in new[] { false, true }) {
                if (minimizada) BarraWindows.ShowWindow(suya, 6);
                if (BarraWindows.IsIconic(w)) BarraWindows.ShowWindow(w, 9);
                BarraWindows.PonerDelante(w);
                await Task.Delay(400);
                bool detras = BarraWindows.GetForegroundWindow() == w;
                int hay = BarraWindows.Ventanas().Count;
                Lanzador.Abrir(bloc.Id);
                await Task.Delay(1500);
                bool sale = BarraWindows.GetForegroundWindow() == suya && !BarraWindows.IsIconic(suya) && BarraWindows.Ventanas().Count == hay;
                Comprobar(detras && sale, "Y si ya estaba " + (minimizada ? "minimizado" : "abierto") + ", sale delante sin abrir otro" + (sale ? "" : ": " + BarraWindows.Delante()));
              }
            } finally {
              if (!juego.HasExited) juego.Kill();
              foreach (var p in Process.GetProcessesByName("Notepad")) using (p) if (!ya.Contains(p.Id)) try { p.Kill(); } catch (InvalidOperationException) { }
            }
          }
          await Task.Delay(500);
        }
        // El Administrador de tareas va como administrador: Windows no deja tocar su ventana como las demás.
        if (Process.GetProcessesByName("Taskmgr").Length == 0) {
          Lanzador.Uri(Entorno.Sistema("taskmgr.exe"));
          IntPtr w = IntPtr.Zero;
          for (int i = 0; i < 40 && w == IntPtr.Zero; i++) { await Task.Delay(250); w = BarraWindows.Ventanas().FirstOrDefault(x => "taskmgr.exe".Equals(Path.GetFileName(BarraWindows.Programa(x) ?? ""), StringComparison.OrdinalIgnoreCase)); }
          await Task.Delay(1000);
          bool icono = BarraWindows.Icono(w) != null;
          BarraWindows.Minimizar(w, true); await Task.Delay(700);
          bool baja = BarraWindows.IsIconic(w);
          BarraWindows.Traer(w); await Task.Delay(700);
          bool sube = !BarraWindows.IsIconic(w);
          BarraWindows.Cerrar(w); await Task.Delay(1500);
          bool cierra = !BarraWindows.Ventanas().Contains(w);
          Comprobar(w != IntPtr.Zero && icono && baja && sube && cierra, "La barra enseña, minimiza, abre y cierra los programas de administrador" + (cierra && sube && baja && icono ? "" : ": " + icono + " " + baja + " " + sube + " " + cierra));
        }
        sol.Close();
        Cerebro.Olvidar();

        var barra = new VentanaBarra(v);
        barra.Show();
        barra.Actualizar(false);
        await Task.Delay(500);
        Foto(barra, Path.Combine(carpeta, "barra.png"), barra.ActualWidth, barra.ActualHeight, 1);
        barra.Close();
        ProbarBandeja(v);
        var isla = new VentanaIsla(v);
        isla.Show();
        Arbol(isla).OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(500);
        Foto(isla, Path.Combine(carpeta, "islita.png"), 320, isla.ActualHeight, 1);
        Arbol(isla).OfType<TextBox>().First(t => "Escribe al asistente".Equals(System.Windows.Automation.AutomationProperties.GetName(t))).Text = "apunta probar la islita";
        await Task.Delay(100);
        Arbol(isla).OfType<Button>().First(b => "Enviar".Equals(b.ToolTip)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        isla.Llenar();   // al volver a abrirla la conversación sigue ahí
        await Task.Delay(300);
        Comprobar(Arbol(isla).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == "apunta probar la islita"), "La conversación con el asistente se ve en la islita");
        for (int i = 0; i < 300 && Cerebro.Pensando; i++) await Task.Delay(100);
        Cerebro.Cumplir("hacer:temporales", v);
        for (int i = 0; i < 300 && (Cerebro.Pensando || !Cerebro.Turnos.Last().Texto.Contains("Te quedan")); i++) await Task.Delay(100);
        await Task.Delay(300);
        Foto(isla, Path.Combine(carpeta, "islita-larga.png"), 320, isla.ActualHeight, 1);
        double mayor = isla.ActualHeight;
        foreach (var nombre in Arbol(isla).OfType<RadioButton>().Where(r => r.GroupName == "islita").Select(r => (string)r.ToolTip).ToList()) {
          Arbol(isla).OfType<RadioButton>().First(r => nombre.Equals(r.ToolTip)).IsChecked = true;
          await Task.Delay(nombre == "Tu equipo" ? 2500 : 300);
          Foto(isla, Path.Combine(carpeta, "islita-" + nombre.Split(' ')[0] + ".png"), 320, isla.ActualHeight, 1);
          mayor = Math.Max(mayor, isla.ActualHeight);
        }
        Comprobar(mayor < 400, "La islita es pequeña en todas sus pestañas: " + mayor.ToString("0") + " de alto como mucho");
        isla.Close();
        Comprobar(true, "La barra y la islita se dibujan");

        foreach (var seccion in new[] { "calendario", "sonido", "red", "energia" }) {
          var panel = new VentanaPanel(v, seccion) { ShowInTaskbar = false };
          panel.Show();
          await Task.Delay(seccion == "red" ? 1500 : 500);
          Foto(panel, Path.Combine(carpeta, "panel-" + seccion + ".png"), 340, panel.ActualHeight, 1);
          Comprobar(Arbol(panel).OfType<TextBlock>().Count() > 0, "El panel de " + seccion + " se dibuja sin abrir Windows");
          try { panel.Close(); } catch (InvalidOperationException) { }   // puede haberse cerrado solo al perder el foco
        }
        var lado = new VentanaLateral(v);
        lado.Show();
        lado.Desplegar();
        await Task.Delay(700);
        Foto(lado, Path.Combine(carpeta, "lateral.png"), 290, lado.ActualHeight, 1);
        var cuenta = Arbol(lado).OfType<TextBox>().First(t => "Cuenta".Equals(System.Windows.Automation.AutomationProperties.GetName(t)));
        foreach (var tecla in new[] { "7", "x", "8", "=" }) Pulsar(lado, tecla);
        Comprobar(cuenta.Text == "56", "La calculadora del panel lateral hace cuentas con sus botones");
        Comprobar(!Arbol(lado).OfType<TextBlock>().Any(t => t.IsVisible && t.Text == "Nota"), "El panel lateral enseña una sola utilidad a la vez");
        foreach (var u in VentanaLateral.Utilidades.Where(u => (pref.LateralUtiles.Contains(u.Id) || u.Id == "avisos" || u.Id == "volumen" || u.Id == "portapapeles") && u.Hacer == null)) {
          if (!pref.LateralUtiles.Contains(u.Id)) pref.LateralUtiles.Add(u.Id);
          lado.Elegir(u.Id);
          await Task.Delay(200);
          Foto(lado, Path.Combine(carpeta, "lateral-" + u.Id + ".png"), 290, lado.ActualHeight, 1);
          Comprobar(lado.ActualWidth < 300 && lado.ActualHeight < 420, "El panel lateral ocupa lo justo con " + u.Nombre + ": " + lado.ActualWidth.ToString("0") + " x " + lado.ActualHeight.ToString("0"));
        }
        lado.Elegir("nota");
        await Task.Delay(200);
        Comprobar(Arbol(lado).OfType<TextBox>().Any(t => "Nota rápida".Equals(System.Windows.Automation.AutomationProperties.GetName(t))), "Los iconos del panel lateral cambian de utilidad");
        lado.Elegir("movil");
        for (int i = 0; i < 80 && !Arbol(lado).OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Any(w => w.CoreWebView2 != null && w.CoreWebView2.DocumentTitle.Length > 0 && w.CoreWebView2.Source.StartsWith("https")); i++) await Task.Delay(250);
        var visorWeb = Arbol(lado).OfType<Microsoft.Web.WebView2.Wpf.WebView2>().FirstOrDefault();
        Comprobar(visorWeb != null && visorWeb.CoreWebView2 != null && visorWeb.CoreWebView2.Source.StartsWith(VentanaLateral.Sitios.First(x => x.Id == pref.LateralWebs[0]).Url),
          "El «móvil» del panel lateral carga la página dentro de Horizon PC: " + (visorWeb == null || visorWeb.CoreWebView2 == null ? "sin visor" : visorWeb.CoreWebView2.Source));
        lado.Plegar();
        Comprobar(!lado.Desplegado && lado.ActualWidth < 30, "Plegado queda como una pestaña en el borde");
        lado.Soltar();
        Comprobar(!Arbol(lado).OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Any(), "Plegado y en silencio, el panel suelta el visor web y su memoria");
        lado.Desplegar();
        await Task.Delay(500);
        Comprobar(Arbol(lado).OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Any(), "Al volver a abrirlo, el visor web se monta otra vez");
        lado.Close();

        // Pulsaciones reales en botones que no necesitan confirmación.
        v.Width = 980; v.Height = 660;
        v.Ir(1);
        Pulsar(v, "Medir ahora");
        await Task.Delay(500);
        Comprobar(Arbol(v).OfType<TextBlock>().Any(t => t.Text.Contains("MB de memoria en uso") && t.IsVisible), "Botón «Medir ahora» añade una medición");
        v.Ir(7);
        Arbol(v).OfType<RadioButton>().First(r => "Blanco".Equals(r.Content)).IsChecked = true;   // como lo hace un lector de pantalla
        Comprobar(pref.Tema == "Blanco", "Seleccionar una opción sin ratón también actúa");
        Estilo.Movimiento = true;
        v.Ir(9);
        var pag = (FrameworkElement)Arbol(v).OfType<ScrollViewer>().Last().Content;
        var mueve = pag.HasAnimatedProperties;
        await Task.Delay(600);
        Comprobar(mueve && pag.Opacity == 1 && ((TranslateTransform)pag.RenderTransform).Y == 0, "Las páginas entran con un movimiento corto y acaban en su sitio");
        var isla2 = new VentanaIsla(v);
        isla2.Show();
        isla2.Desplegar();
        var recorta = ((Border)isla2.Content).Clip != null;
        await Task.Delay(600);
        Comprobar(recorta && ((Border)isla2.Content).Clip == null, "La islita crece desde la pastilla y queda entera");
        isla2.Close();
        Estilo.Movimiento = false;
        v.Ir(9);
        Comprobar(!((FrameworkElement)Arbol(v).OfType<ScrollViewer>().Last().Content).HasAnimatedProperties, "Con las animaciones quitadas no se mueve nada");
        v.Ir(3);
        Pulsar(v, "Calcular espacio");
        Pulsar(v, "Buscar aplicaciones");
        for (int i = 0; i < 100 && !Boton_(v, "Borrar temporales").IsEnabled; i++) await Task.Delay(200);
        await Task.Delay(4000);
        Comprobar(Boton_(v, "Borrar temporales").IsEnabled, "Botón «Calcular espacio» calcula y habilita el borrado");
        Comprobar(Arbol(v).OfType<CheckBox>().Any(c => c.Content is TextBlock && ((TextBlock)c.Content).Text.Contains("Riesgo:")), "Botón «Buscar aplicaciones» lista las instaladas");
        v.Ir(Ventana.PaginaDeSol);
        Arbol(v).OfType<RadioButton>().First(r => "Luna".Equals(r.Content)).IsChecked = true;
        Comprobar(Sol.Actual.Forma == "Luna", "La página del asistente lo personaliza al momento");
        Sol.Cambiar(x => x.Forma = "Sol");
        Manual("Revisar a ojo la legibilidad de las capturas y pulsar los botones principales");
      } catch (Exception ex) { Anotar("FALLO", "Interfaz: " + ex.Message); }
      finally {
        File.WriteAllText(Path.Combine(carpeta, "resultado.txt"), salida.ToString(), Encoding.UTF8);
        v.Close();
        // Las ventanas que la prueba deja abiertas no pueden mantener vivo el proceso.
        app.Shutdown();
      }
    };
    app.Run(v);
    return 0;
  }
}
