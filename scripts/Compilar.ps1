# Compila Horizonte con el csc.exe que trae Windows. No cambia nada del sistema.
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force "$raiz\bin" | Out-Null
$refs = @('System.dll','System.Core.dll','System.Management.dll','System.Web.Extensions.dll','System.Windows.Forms.dll',
  'System.Xaml.dll',"$fw\WPF\System.Speech.dll",'Microsoft.CSharp.dll',"$fw\WPF\WindowsBase.dll","$fw\WPF\PresentationCore.dll","$fw\WPF\PresentationFramework.dll",
  "$raiz\lib\Microsoft.Web.WebView2.Core.dll","$raiz\lib\Microsoft.Web.WebView2.Wpf.dll",
  'System.IO.Compression.dll','System.IO.Compression.FileSystem.dll',"$fw\System.Runtime.dll","$fw\System.Runtime.InteropServices.WindowsRuntime.dll") +
  # Leer texto de imágenes, PDF y audio: lo trae Windows
  @('Foundation','Media','Globalization','Graphics','Storage','Data' | ForEach-Object { "$env:windir\System32\WinMetadata\Windows.$_.winmd" }) |
  ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror- `
  "/out:$raiz\bin\Horizonte.exe" "/win32manifest:$raiz\src\app.manifest" "/win32icon:$raiz\src\Horizonte.ico" $refs "$raiz\src\*.cs"
if ($LASTEXITCODE) { throw 'La compilación ha fallado.' }
Copy-Item "$raiz\lib\*" "$raiz\bin" -Force   # WebView2, para los vídeos de la islita lateral
"Compilado: $raiz\bin\Horizonte.exe"
