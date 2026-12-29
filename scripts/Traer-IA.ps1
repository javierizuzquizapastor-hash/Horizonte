# Baja de su origen el motor, el modelo y sus licencias que van en el instalador, y comprueba que son los originales.
# Las direcciones y las huellas son las mismas que usa el programa: se leen de src\Motor.cs y src\IA.cs.
param([Parameter(Mandatory = $true)][string]$Destino, [string]$Modelo = 'qwen2.5-1.5b-instruct-q4_k_m.gguf')
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$src = "$(Split-Path $PSScriptRoot)\src"
function Get-Dato($texto, $patron) { $m = [regex]::Match($texto, $patron); if (-not $m.Success) { throw "No encuentro en el código: $patron" }; $m.Groups }
function Get-Original($url, $fichero, $huella) {
  (New-Object Net.WebClient).DownloadFile($url, $fichero)
  if ($huella -and (Get-FileHash $fichero -Algorithm SHA256).Hash -ne $huella) { throw "Lo descargado no es el original: $url" }
}
New-Item -ItemType Directory -Force "$Destino\motor" | Out-Null

$motor = Get-Content "$src\Motor.cs" -Raw -Encoding UTF8
$url = (Get-Dato $motor 'const string Url = "([^"]+)"')[1].Value
$zip = "$Destino\motor.zip"
Get-Original $url $zip (Get-Dato $motor 'const string Huella = "([^"]+)"')[1].Value
Add-Type -AssemblyName System.IO.Compression.FileSystem
$z = [IO.Compression.ZipFile]::OpenRead($zip)
try {
  # Del motor sobran las herramientas sueltas: solo hacen falta las librerías, el servidor y llama-completion.
  foreach ($e in $z.Entries | Where-Object { $_.Name -match '^(llama-server|llama-completion|LICENSE)' -or ($_.Name -like '*.dll' -and $_.Name -notlike '*-impl.dll') }) {
    [IO.Compression.ZipFileExtensions]::ExtractToFile($e, "$Destino\motor\$($e.Name)", $true)
  }
} finally { $z.Dispose() }
Remove-Item $zip
Get-Original "https://raw.githubusercontent.com/ggml-org/llama.cpp/$((Get-Dato $url 'download/([^/]+)/')[1].Value)/LICENSE" "$Destino\licencia-llama.txt"

$g = Get-Dato (Get-Content "$src\IA.cs" -Raw -Encoding UTF8) ('Repo = "([^"]+)", Fichero = "' + [regex]::Escape($Modelo) + '",\s*Version = "([^"]+)", Huella = "([^"]+)"')
$base = "https://huggingface.co/$($g[1].Value)/resolve/$($g[2].Value)"
Get-Original "$base/$Modelo" "$Destino\$Modelo" $g[3].Value
Get-Original "$base/LICENSE" "$Destino\licencia-qwen.txt"
Get-ChildItem $Destino -Recurse -File | ForEach-Object { "$($_.Length)  $($_.Name)" }
