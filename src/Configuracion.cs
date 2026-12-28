// La configuración del PC, en Horizonte. Cada cambio pasa por el núcleo (se puede deshacer en Recuperación).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Controls;
using Win32 = Microsoft.Win32;

// Windows solo lee estos valores del registro al iniciar sesión: se le avisa para que valgan ya.
static class AlMomento {
  [DllImport("user32.dll")] static extern bool SystemParametersInfo(int accion, int n, IntPtr dato, int avisar);
  public const string Raton = @"HKCU\Control Panel\Mouse", Teclado = @"HKCU\Control Panel\Keyboard", Escritorio = @"HKCU\Control Panel\Desktop";

  [DllImport("user32.dll")] static extern bool SystemParametersInfo(int accion, int n, int[] dato, int avisar);
  // La aceleración del puntero son tres valores que Windows recibe juntos.
  static void Aceleracion() {
    Func<string, int, int> leer = (n, fabrica) => {
      int v;
      return int.TryParse(Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Mouse", n, null) as string, out v) ? v : fabrica;
    };
    SystemParametersInfo(4, 0, new[] { leer("MouseThreshold1", 6), leer("MouseThreshold2", 10), leer("MouseSpeed", 1) }, 2);
  }

  // valor null = el cambio se deshizo y no existía: se pone el de fábrica de Windows.
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr w, int msg, IntPtr a, string b, int banderas, int espera, out IntPtr r);
  public static void Aplicar(string nombre, string valor) {
    // Sin este aviso, las ventanas abiertas de Windows siguen con los colores de antes.
    if (nombre == "SystemUsesLightTheme" || nombre == "AccentColorMenu") System.Threading.Tasks.Task.Run(() => { IntPtr r; SendMessageTimeout((IntPtr)0xFFFF, 0x1A, IntPtr.Zero, "ImmersiveColorSet", 2, 200, out r); });
    if (nombre == "IconSize") IconosEscritorio.Poner(int.Parse(valor ?? "48"));
    else if (nombre == "MouseSpeed" || nombre == "MouseThreshold1" || nombre == "MouseThreshold2") Aceleracion();
    else if (nombre == "MouseSensitivity") SystemParametersInfo(0x71, 0, (IntPtr)int.Parse(valor ?? "10"), 2);
    else if (nombre == "SwapMouseButtons") SystemParametersInfo(0x21, int.Parse(valor ?? "0"), IntPtr.Zero, 2);
    else if (nombre == "DoubleClickSpeed") SystemParametersInfo(0x20, int.Parse(valor ?? "500"), IntPtr.Zero, 2);
    else if (nombre == "WheelScrollLines") SystemParametersInfo(0x69, int.Parse(valor ?? "3"), IntPtr.Zero, 2);
    else if (nombre == "KeyboardDelay") SystemParametersInfo(0x17, int.Parse(valor ?? "1"), IntPtr.Zero, 2);
    else if (nombre == "KeyboardSpeed") SystemParametersInfo(0x0B, int.Parse(valor ?? "31"), IntPtr.Zero, 2);
  }
}

sealed class Programa_ {
  public string Nombre, Quitar, Carpeta;
  public long Bytes;      // lo que dice el propio programa; 0 si no lo dice
}

static class Instalados {
  // Los mismos programas que ofrece quitar Windows, sin componentes del sistema ni actualizaciones.
  public static List<Programa_> Listar() {
    var l = new List<Programa_>();
    const string ruta = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    foreach (var colmena in new[] { Win32.RegistryHive.CurrentUser, Win32.RegistryHive.LocalMachine })
      foreach (var vista in new[] { Win32.RegistryView.Registry64, Win32.RegistryView.Registry32 })
        using (var raiz = Win32.RegistryKey.OpenBaseKey(colmena, vista))
        using (var k = raiz.OpenSubKey(ruta)) {
          if (k == null) continue;
          foreach (var id in k.GetSubKeyNames())
            using (var p = k.OpenSubKey(id)) {
              string nombre = p.GetValue("DisplayName") as string, quitar = p.GetValue("UninstallString") as string;
              if (String.IsNullOrEmpty(nombre) || String.IsNullOrEmpty(quitar) || p.GetValue("ParentKeyName") != null ||
                  Convert.ToString(p.GetValue("SystemComponent")) == "1" || l.Any(x => x.Nombre == nombre)) continue;
              var kb = p.GetValue("EstimatedSize");
              l.Add(new Programa_ { Nombre = nombre, Quitar = quitar, Carpeta = p.GetValue("InstallLocation") as string, Bytes = kb is int ? (long)(uint)(int)kb << 10 : 0 });
            }
        }
    return l.OrderBy(x => x.Nombre, StringComparer.CurrentCultureIgnoreCase).ToList();
  }
}

partial class Ventana {
  public const int PaginaDeConfiguracion = 9, PaginaDeSistema = 10, PaginaDeIslas = 11, PaginaDeSol = 12;

  public void AbrirConfiguracion() {
    Mostrar();
    Ir(PaginaDeConfiguracion);
  }

  void Opcion(string titulo, string clave, string nombre, string fabrica, string[] rotulos, string[] valores) {
    Texto(titulo);
    string clase;
    var actual = Nucleo.Leer(Cambio.Texto(clave, nombre, ""), out clase) ?? fabrica;
    Elegir(nombre, rotulos, Array.IndexOf(valores, actual), n => {
      Nucleo.Aplicar("configuracion", titulo, new[] { Cambio.Texto(clave, nombre, valores[n]) });
      Decir(titulo + ": " + rotulos[n] + ".");
    });
  }

  // Avanzado: lo que rara vez se toca.
  void PaginaSistema() {
    Titulo("Pantalla y sonido");
    Deslizador("Volumen", Audio.Nivel(), v => Audio.Nivel(v));
    Deslizador("Brillo", Controles.Brillo(), Controles.PonerBrillo);

    SeccionesDelEquipo();

    Titulo("Ratón");
    Opcion("Velocidad del puntero", AlMomento.Raton, "MouseSensitivity", "10",
      new[] { "Lenta", "Normal", "Rápida", "Muy rápida" }, new[] { "6", "10", "14", "18" });
    Opcion("Doble clic", AlMomento.Raton, "DoubleClickSpeed", "500",
      new[] { "Lento", "Normal", "Rápido" }, new[] { "750", "500", "300" });
    Opcion("Líneas que avanza la rueda", AlMomento.Escritorio, "WheelScrollLines", "3",
      new[] { "1", "3", "6", "9" }, new[] { "1", "3", "6", "9" });
    Opcion("Botón principal", AlMomento.Raton, "SwapMouseButtons", "0", new[] { "Izquierdo", "Derecho (zurdos)" }, new[] { "0", "1" });

    Titulo("Teclado");
    Opcion("Espera antes de repetir una tecla", AlMomento.Teclado, "KeyboardDelay", "1",
      new[] { "Corta", "Normal", "Larga" }, new[] { "0", "1", "3" });
    Opcion("Velocidad de repetición", AlMomento.Teclado, "KeyboardSpeed", "31",
      new[] { "Lenta", "Media", "Rápida" }, new[] { "10", "20", "31" });

    Titulo("Notificaciones");
    const string avisos = @"HKCU\Software\Microsoft\Windows\CurrentVersion\PushNotifications";
    string tipo;
    Marca(pagina, "Mostrar avisos de las aplicaciones", Nucleo.Leer(Cambio.Dword(avisos, "ToastEnabled", 1), out tipo) != "0",
      v => Nucleo.Aplicar("configuracion", "Avisos de aplicaciones", new[] { Cambio.Dword(avisos, "ToastEnabled", v ? 1 : 0) }));

    Titulo("Programas instalados");
    var lista = Lista(200);
    Luego(() => { foreach (var p in Instalados.Listar()) Poner(lista, p.Nombre, p.Quitar); });
    Boton(Fila(), "Desinstalar programa", () => {
      var orden = Elegido(lista);
      if (!Confirmar("Se abrirá el desinstalador de «" + ((ListBoxItem)lista.SelectedItem).Content + "». No se puede deshacer.")) return;
      Process.Start(new ProcessStartInfo(Entorno.Sistema("cmd.exe"), "/c \"" + orden + "\"") { UseShellExecute = false, CreateNoWindow = true }).Dispose();
    });

    Titulo("Equipo");
    long total, libre;
    Monitor.Memoria(out total, out libre);
    Texto(Environment.MachineName + " · " + Environment.ProcessorCount + " hilos de procesador · " + Monitor.GB(total) + " de memoria · Disco: " +
      IA.DiscoGB().ToString("0.0") + " GB libres\n" + Entorno.Windows + ", compilación " + Entorno.Compilacion);

    Titulo("Todavía en Windows");
    Texto("La red y el sonido de cada día están en Horizon PC. Cuentas, actualizaciones, Bluetooth, idioma y aplicaciones predeterminadas se cambian todavía en Windows.");
    var w = Fila();
    Action<string, string> abrir = (nombre, destino) => Boton(w, nombre, () => Lanzador.Uri(destino));
    Boton(w, "Red y Wi-Fi", () => VentanaPanel.Alternar(this, "red"));
    Boton(w, "Sonido y altavoces", () => VentanaPanel.Alternar(this, "sonido"));
    abrir("Red (avanzado)", "ms-settings:network");
    abrir("Cuentas", "ms-settings:yourinfo");
    abrir("Actualizaciones", "ms-settings:windowsupdate");
    abrir("Bluetooth", "ms-settings:bluetooth");
    abrir("Sonido (avanzado)", "ms-settings:sound");
    abrir("Idioma", "ms-settings:regionlanguage");
    abrir("Aplicaciones predeterminadas", "ms-settings:defaultapps");
    abrir("Configuración de Windows", "ms-settings:");
  }
}
