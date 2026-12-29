# Horizon PC

[English](README.md) · **Español**

**Un Windows más limpio y más fácil, con una mascota que cuida tu PC.** En español y en inglés.

> Hasta la versión 1.0.12 se llamaba Horizonte. Si ya lo tienes, se actualiza solo y conserva tus ajustes.

Horizon PC pone un menú, una barra y una configuración sencillos encima de Windows, y una mascota que vive en tu pantalla: revisa la seguridad, acelera el equipo, responde dudas y hace lo que le pidas. Todo pasa dentro de tu ordenador.

![La mascota avisando](docs/img/mascota.png)

## Instalar

1. Descarga **Horizon-PC-1.3.0.exe** en **Releases** (1,1 GB). Va todo dentro.
2. Ábrelo y elige:
   - **Versión básica** (lo justo y fácil) o **Versión normal** (todo a la vista). Se cambia cuando quieras en Opciones, sin reinstalar.
   - Si quieres incluir la **IA** para conversar, que ocupa 1 GB. Se puede añadir después.
3. Pulsa **Instalar**.

> Windows puede avisar de que no conoce el programa, porque no está firmado con un certificado de pago. En ese caso: «Más información» → «Ejecutar de todas formas». Antes puedes comprobar que el archivo es el original comparando su huella con `SHA256.txt`:
> `Get-FileHash .\Horizon-PC-1.3.0.exe`

Necesitas Windows 11, o Windows 10 al día (2004 o posterior; en pruebas), de 64 bits, 4 GB de memoria (8 GB para que la IA vaya bien) y 2,5 GB libres durante la instalación completa.

## La mascota

Se asoma tras la barra. Tócala y háblale, escríbele en la islita de arriba (`Ctrl + Alt + S`) o arrástrale un archivo: te contesta con bocadillos. Si no la quieres, clic derecho → «Quitar la mascota».

| Puedes decirle | Y hace esto |
| --- | --- |
| «Revisa mi equipo» | Mira antivirus, cortafuegos, disco, memoria e inicio, y te propone arreglos |
| «¿Por qué va tan lento?» | Te enseña qué gasta más |
| «¿Es seguro este archivo?» (o arrástralo) | Comprueba quién lo firma, de dónde viene y si tiene virus |
| «Quita Spotify del inicio» | Deja de abrirse solo al encender |
| «Modo oscuro y volumen al 30» | Las dos cosas seguidas |
| «Voy a jugar» | Frena lo que sobra; al terminar, todo vuelve |
| «Deshazlo» | Lo último que cambió vuelve a como estaba |

- **Sale a avisarte** si algo va mal: el equipo se calienta demasiado, una aplicación se come la memoria, un programa nuevo que se cuela en el inicio, una descarga que conviene comprobar, poco espacio, la batería… Tú eliges de qué.
- **Se personaliza**: nombre, figura, color, tamaño, forma de hablar, botones rápidos y rutinas propias («modo cine» → baja la luz, sube el volumen…).
- **Pregunta** antes de lo que no tiene vuelta atrás, salvo que se lo pidas con todas las letras («libera espacio»). La IA solo conversa: lo que se hace solo, como recoger memoria, sigue reglas fijas, queda apuntado y se apaga en Automático.

## Y además

- Menú de inicio, barra y Configuración propios, claros u oscuros, con el fondo de pantalla a juego.
- Se pone a tu gusto: color, reloj y botones de la barra, sitio de la islita, qué sale en cada panel, tus webs, el orden de todo y cada atajo.
- Una islita arriba y un panel lateral con lo que elijas: calculadora, notas, traductor, transcriptor, WhatsApp, música…
- Más de 40 utilidades: mapa del disco, archivos repetidos, copias de seguridad, colocar ventanas, leer texto de la pantalla, pasar archivos al móvil…
- Atajos para todo (`Ctrl + Alt + K` enseña la lista) y un panel de juego (`Ctrl + Alt + G`).
- Un buscador que encuentra cualquier ajuste, y cosas que se hacen solas: luz cálida, claro de día y oscuro de noche, descansos.
- Analiza el disco entero, los programas y los componentes, y dice qué cambiaría primero y por qué.
- Un análisis a fondo que mide el equipo mientras lo usas y encuentra el cuello de botella.
- Modo juego automático y ajustado a cada PC, con MSI Afterburner y RivaTuner si los quieres.
- Mejora del Wi-Fi: quita su ahorro de energía, busca la mejor banda y canal, y frena las búsquedas de redes mientras juegas.
- Limpieza, programas de inicio y rendimiento.
- Todo lo que cambia queda apuntado y se puede deshacer, de uno en uno o entero.

![Elegir el aspecto y el fondo](docs/img/aspecto.png)

![Hablar con ella en la islita](docs/img/islita.png)

![Personalizar la mascota](docs/img/personalizar.png)

## Privacidad

No hay cuentas, ni estadísticas, ni servidores de Horizon PC. La IA piensa dentro de tu equipo y debajo de cada respuesta se ve qué datos ha usado. Si le preguntas algo que no es del equipo, busca tu pregunta en internet (DuckDuckGo, o Wikipedia y Bing), sin tu nombre ni datos del equipo; el tiempo lo mira en Open-Meteo con el sitio que digas (si no lo conoce, lo busca en Photon, de OpenStreetMap). Se apaga en Opciones → IA. Por lo demás, Horizon PC solo usa internet cuando tú abres algo que lo necesita: una web o búsqueda, los vídeos y la música del panel lateral, descargar otro modelo de IA (de Hugging Face), instalar programas, o probar tu conexión. Aparte de eso, una vez al día mira en GitHub si hay una versión nueva, sin enviar nada tuyo; se apaga en Opciones → Actualizaciones. Pasar archivos al móvil va por tu wifi, sin salir de casa. Lo que dices se pasa a texto dentro de tu PC con [Whisper](https://github.com/ggml-org/whisper.cpp), que se descarga la primera vez que usas la voz (200 MB); la grabación se borra al momento. El micrófono solo escucha cuando tocas la mascota, salvo que actives «oye Sol».

La IA incluida es pequeña para que funcione en cualquier PC: **puede equivocarse**.

## Actualizarlo

Horizon PC avisa cuando hay una versión nueva y la pone él: son unos pocos MB y conserva tus ajustes y la IA. También en Opciones → Actualizaciones, o diciendo «actualiza Horizon PC». Cada actualización va firmada y se comprueba antes de instalarla. Desde la 1.0.1 o anteriores hay que instalar la 1.3.0 a mano, encima.

## Cambiar el idioma

Sale en el idioma de tu Windows: español o inglés. Se cambia arriba del todo al instalarlo, o después en Opciones → Idioma. Al asistente se le puede hablar en los dos.

## Quitarlo

Horizon PC → **Desinstalar Horizon PC**, o desde las aplicaciones instaladas de Windows. Devuelve los ajustes a como estaban y borra la IA.

## Política de firma (code signing policy)

Horizon PC todavía no está firmado: está pidiendo la firma gratuita de [SignPath.io](https://about.signpath.io), con certificado de [SignPath Foundation](https://signpath.org). Cuando se apruebe, las versiones firmadas seguirán estas normas:

- Solo se firman el instalador y el programa que fabrica [GitHub Actions](.github/workflows/instalador.yml) con el código de este repositorio. Las piezas de terceros ([lista](TERCEROS.md)) van tal como las publican sus autores.
- Quien escribe, revisa y aprueba: [javierizuzquizapastor-hash](https://github.com/javierizuzquizapastor-hash). Cada versión se aprueba a mano.
- Privacidad: mira [Privacidad](#privacidad). Los cambios en el sistema quedan apuntados y se pueden deshacer, y al [quitarlo](#quitarlo) todo vuelve a como estaba.

## Para quien programa

C# y WPF, sin instalar nada: se compila con el compilador que trae Windows.

```powershell
scripts\Compilar.ps1              # deja bin\Horizonte.exe
scripts\Traer-IA.ps1 -Destino <carpeta>   # baja la IA que va en el instalador (1,1 GB)
scripts\Empaquetar.ps1 -IA <carpeta>   # crea el instalador
```

`-IA` es una carpeta con `motor\` ([llama.cpp](https://github.com/ggml-org/llama.cpp)), el modelo [Qwen2.5-1.5B-Instruct](https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF) y sus licencias.

`scripts\Test-Beta.ps1` pasa las pruebas. **Cambian ajustes de Windows de verdad y desinstalan Horizon PC**: solo en una máquina de pruebas, con `$env:HORIZONTE_PRUEBAS = '1'`.

Los textos se escriben en español en el código y su inglés está en `src\ingles.txt`; `Compilar.ps1` los une. Para corregir una traducción basta con cambiar ese archivo.

## Licencia

Horizon PC es software libre, con licencia [GPL-3.0](LICENSE): puedes usarlo, estudiarlo, cambiarlo y compartirlo. Si repartes una versión tuya, tiene que llevar esta misma licencia y ofrecer su código. Se ofrece sin ninguna garantía.

Lo de otros autores tiene sus propias licencias: están en [TERCEROS.md](TERCEROS.md).
