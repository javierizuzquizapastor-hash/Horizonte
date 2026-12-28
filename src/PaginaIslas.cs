// Personalizar las dos islitas.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

partial class Ventana {
  // Una casilla por elemento; lo nuevo va al final, para no deshacer el orden de la persona.
  void Casillas(IEnumerable<string[]> catalogo, List<string> puestos, Action<List<string>> guardar) {
    var todos = catalogo.ToList();
    var panel = new WrapPanel();
    pagina.Children.Add(panel);
    foreach (var m in todos) {
      var id = m[0];
      var c = Marca(panel, m[1], puestos.Contains(id), si => {
        if (si && !puestos.Contains(id)) puestos.Add(id);
        if (!si) puestos.Remove(id);
        guardar(puestos.ToList());
      });
      c.Width = 250;
    }
  }

  void PaginaIslas() {
    Titulo("Barra de abajo");
    if (Pref.Instalado) Marca(pagina, "Barra de Horizon PC en lugar de la barra de Windows", Pref.BarraPropia, si => { Pref.PonerBarra(si); Pref.Guardar(); Escritorio(); });
    var alineacion = Personalizacion.Opciones.First(o => o.Id == "barra");
    Texto("Dónde van los iconos:");
    Elegir("alineacion", alineacion.Valores, alineacion.Actual(), n => { Personalizacion.Elegir(alineacion, n); Refrescar(); });
    Texto("El reloj:");
    Elegir("reloj", VentanaBarra.Relojes, Array.IndexOf(VentanaBarra.Relojes, Pref.BarraReloj), n => { Pref.BarraReloj = VentanaBarra.Relojes[n]; Pref.Guardar(); Refrescar(); });
    Texto("Iconos de otros programas, junto al reloj:");
    Elegir("iconos", VentanaBarra.Iconos, Array.IndexOf(VentanaBarra.Iconos, Pref.BarraIconos), n => { Pref.BarraIconos = VentanaBarra.Iconos[n]; Pref.Guardar(); Refrescar(); });
    Marca(pagina, "Botón de buscar", Pref.BarraBuscar, si => { Pref.BarraBuscar = si; Pref.Guardar(); Refrescar(); });
    Marca(pagina, "También en las demás pantallas", Pref.BarraTodas, si => { Pref.BarraTodas = si; Pref.Guardar(); if (barras.Count > 0) PonerBarras(); });
    Texto("Para anclar, quitar u ordenar aplicaciones, clic derecho sobre su icono en la barra o en el menú.");
    Boton(Fila(), "Ponerla como la barra de Windows", () => {
      if (!Confirmar("La barra volverá a tener lo que hay anclado en la de Windows, en el mismo orden. ¿Sigo?")) return;
      Lanzador.BarraComoWindows(); Refrescar(); Decir("Hecho.");
    });

    Titulo("Islita de arriba");
    Marca(pagina, "Mostrar la islita", Pref.Isla, si => { Pref.Isla = si; Pref.Guardar(); Escritorio(); });
    Texto("Dónde va:");
    var sitios = new[] { "Izquierda", "Centro", "Derecha" };
    Elegir("sitio", sitios, Array.IndexOf(sitios, Pref.IslaSitio), n => { Pref.IslaSitio = sitios[n]; Pref.Guardar(); if (isla != null) isla.Colocar(); });
    Marca(pagina, "Ver procesador, temperatura y memoria junto a la hora", Pref.IslaDatos, si => { Pref.IslaDatos = si; Pref.Guardar(); });
    Texto("Qué aparece al abrirla:");
    Casillas(VentanaIsla.Modulos, Pref.IslaModulos.ToList(), l => { Pref.IslaModulos = l; Pref.Guardar(); });

    Titulo("Panel lateral");
    Marca(pagina, "Mostrar la pestaña en el borde", Pref.Lateral, si => { Pref.Lateral = si; Pref.Guardar(); Escritorio(); if (si && lado != null) lado.Desplegar(); });   // plegado casi no se ve
    Texto("En qué lado de la pantalla:");
    var lados = new[] { "Izquierda", "Derecha" };
    Elegir("lado", lados, Array.IndexOf(lados, Pref.LateralLado), n => { Pref.LateralLado = lados[n]; Pref.Guardar(); RehacerLateral(); });
    Texto("A qué altura:");
    var alturas = new[] { "Arriba", "Centro", "Abajo" };
    Elegir("altura", alturas, Array.IndexOf(alturas, Pref.LateralAltura), n => { Pref.LateralAltura = alturas[n]; Pref.Guardar(); RehacerLateral(); });
    Texto("Utilidades. Con cuatro o cinco se maneja mejor; todas están siempre en la página Utilidades. Para cambiarlas de orden, clic derecho sobre su icono en el panel.");
    Casillas(VentanaLateral.Utilidades.Select(u => new[] { u.Id, u.Nombre }), Pref.LateralUtiles.ToList(), l => { Pref.LateralUtiles = l; Pref.Guardar(); RehacerLateral(); });
    Texto("Móvil (mensajes, vídeos y música):");
    Casillas(VentanaLateral.SitiosDe(Pref).Select(s => new[] { s.Id, s.Nombre }), Pref.LateralWebs.ToList(), l => { Pref.LateralWebs = l; Pref.Guardar(); RehacerLateral(); });
    Texto("¿Falta una web? Escribe su dirección y, si quieres, un nombre:");
    var escribir = Fila();
    Func<string, double, TextBox> caja = (rotulo, ancho) => { var t = new TextBox { Width = ancho, MaxLength = 200, Margin = new Thickness(0, 0, 8, 8), ToolTip = rotulo }; AutomationProperties.SetName(t, rotulo); Ui.Pista(escribir, t, rotulo); return t; };
    var direccion = caja("Dirección, como ejemplo.com", 260); var nombre = caja("Nombre", 140);
    var f = Fila();
    Boton(f, "Añadir esta web", () => {
      var url = SitioPropio.Limpia(direccion.Text);
      if (url == null) throw new InvalidOperationException("Escribe la dirección de una web, como ejemplo.com.");
      if (!Pref.MisWebs.Any(w => w.Url == url)) Pref.MisWebs.Add(new SitioPropio { Url = url, Nombre = nombre.Text.Trim().Length > 0 ? nombre.Text.Trim() : new Uri(url).Host });
      if (!Pref.LateralWebs.Contains(url)) Pref.LateralWebs.Add(url);
      Pref.Guardar(); RehacerLateral(); Ir(PaginaDeIslas); Decir("Añadida a «Móvil».");
    });
    if (Pref.MisWebs.Count > 0) Boton(f, "Borrar las que he añadido", () => {
      foreach (var w in Pref.MisWebs) Pref.LateralWebs.Remove(w.Url);
      Pref.MisWebs.Clear(); Pref.Guardar(); RehacerLateral(); Ir(PaginaDeIslas);
    });
    Texto("Las que vienen de serie son las páginas oficiales de cada servicio, abiertas con el visor de Windows. Lo que hagas en ellas lo ve ese servicio, como en cualquier navegador.");

    Titulo("Asistente");
    Boton(Fila(), "Personalizar el asistente", () => Ir(PaginaDeSol));
  }
}
