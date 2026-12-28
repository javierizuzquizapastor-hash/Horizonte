# Estar en winget

`Horizonte.yaml` es la plantilla para que cualquiera pueda instalar Horizon PC con `winget install`. Antes hace falta:

1. Haber publicado la versión en GitHub.
2. Cambiar `USUARIO` y la huella (está en `publicar\descargas\SHA256.txt`, en mayúsculas).
3. Comprobarla con `winget validate --manifest instalador\winget` y enviarla a <https://github.com/microsoft/winget-pkgs>.

El instalador todavía pregunta en pantalla; winget lo admite, pero no podrá instalarse en silencio.
