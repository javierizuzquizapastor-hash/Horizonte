# Prepara los archivos para publicar: el instalador completo (con la IA) y el ligero, con sus huellas.
# -IA: carpeta con motor\, el modelo y sus licencias.
param([string]$IA = "$env:LOCALAPPDATA\Horizonte\ia", [string]$Modelo = 'qwen2.5-1.5b-instruct-q4_k_m.gguf', [switch]$SoloLigero)
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot
$fw = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
& "$PSScriptRoot\Compilar.ps1"
$sal = "$raiz\publicar\descargas"
New-Item -ItemType Directory -Force $sal | Out-Null
$base = "$raiz\bin\Preparar.exe"
$refs = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.IO.Compression.dll', "$fw\WPF\WindowsBase.dll", "$fw\WPF\PresentationCore.dll", "$fw\WPF\PresentationFramework.dll" | ForEach-Object { "/r:$_" }
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$base" "/win32manifest:$raiz\src\app.manifest" "/win32icon:$raiz\src\Horizonte.ico" $refs "$raiz\instalador\Preparar.cs"
if ($LASTEXITCODE) { throw 'La compilación del instalador ha fallado.' }
$version = [Reflection.AssemblyName]::GetAssemblyName("$raiz\bin\Horizonte.exe").Version.ToString(3)

if (-not (Test-Path "$IA\motor\llama-completion.exe")) { throw "No encuentro el motor de IA en $IA." }
$archivos = @(Get-Item "$raiz\bin\Horizonte.exe") + @(Get-ChildItem "$raiz\lib" -File) | ForEach-Object { , @($_.FullName, $_.Name) }
$archivos += @(Get-ChildItem "$IA\motor" -File | Where-Object Name -ne 'ggml-rpc.dll' | ForEach-Object { , @($_.FullName, "motor/$($_.Name)") })
$archivos += @(Get-ChildItem "$IA\licencia*.txt" | ForEach-Object { , @($_.FullName, $_.Name) })
$archivos += , @("$raiz\LICENSE", 'Horizonte-LICENSE.txt')

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
function New-Instalador($nombre, $lista) {
  $exe = "$sal\$nombre"
  Copy-Item $base $exe -Force
  # Se escribe a partir del final del programa: el resultado es un .exe y, a la vez, un .zip válido.
  $a = [IO.File]::Open($exe, 'Open', 'ReadWrite'); [void]$a.Seek(0, 'End')
  $zip = New-Object IO.Compression.ZipArchive $a, 'Create'
  try {
    foreach ($f in $lista) {
      $nivel = if ($f[1] -like '*.gguf') { 'NoCompression' } else { 'Optimal' }   # un modelo no se deja comprimir
      [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f[0], $f[1], $nivel)
    }
  } finally { $zip.Dispose(); $a.Dispose() }
  $tam = (Get-Item $exe).Length
  if ($tam -ge 2GB) { throw "$nombre ocupa más de lo que admite GitHub (2 GB)." }
  "$nombre  $([math]::Round($tam / 1MB)) MB"
}
$hechos = @("Horizonte-$version-Ligero.exe")
New-Instalador $hechos[0] $archivos
if (-not $SoloLigero) {
  if (-not (Test-Path "$IA\$Modelo")) { throw "No encuentro el modelo $Modelo en $IA." }
  $hechos += "Horizonte-$version-Completo.exe"
  New-Instalador $hechos[1] ($archivos + , @("$IA\$Modelo", $Modelo))
}
$hechos | ForEach-Object { "$((Get-FileHash "$sal\$_" -Algorithm SHA256).Hash.ToLower())  $_" } | Set-Content "$sal\SHA256.txt" -Encoding ascii
Get-Content "$sal\SHA256.txt"

# El código para el repositorio, sin documentos internos ni proyectos antiguos.
$cod = "$raiz\publicar\codigo"
if (Test-Path $cod) { Remove-Item $cod -Recurse -Force }
New-Item -ItemType Directory -Force "$cod\docs", "$cod\scripts" | Out-Null
foreach ($d in 'src', 'lib', 'instalador') { Copy-Item "$raiz\$d" $cod -Recurse }
foreach ($f in 'LICENSE', 'README.md', 'TERCEROS.md') { Copy-Item "$raiz\$f" $cod }
foreach ($f in 'Compilar', 'Empaquetar', 'Test-Beta', 'Crear-Icono', 'Medir') { Copy-Item "$raiz\scripts\$f.ps1" "$cod\scripts" }
Copy-Item "$raiz\docs\img", "$raiz\docs\index.html" "$cod\docs" -Recurse
Copy-Item "$raiz\.github" $cod -Recurse
Copy-Item "$raiz\docs\NOTAS-$version.md" "$raiz\publicar\NOTAS.md" -Force
Set-Content "$cod\.gitignore" "bin/`r`npublicar/`r`nlogs/`r`ninformes/" -Encoding ascii
"Código listo en $cod"
