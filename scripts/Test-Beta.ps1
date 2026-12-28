# Comprueba cada apartado de la sección 5 con pruebas reales en la VM y restaura lo que toca.
# Muestra OK, FALLO o MANUAL. Código de salida 1 si hay algún FALLO.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$raiz = Split-Path $PSScriptRoot
if ($env:HORIZONTE_PRUEBAS -ne '1') { throw 'Cambian ajustes de Windows y desinstalan. Solo en un equipo de pruebas, con $env:HORIZONTE_PRUEBAS = 1.' }
if (Get-Process Horizonte -ErrorAction SilentlyContinue) { throw 'Cierra Horizonte antes de probar.' }

if (Test-Path "$env:LOCALAPPDATA\Programs\Horizonte\Horizonte.exe") {
  throw 'Horizonte está instalado y las pruebas lo desinstalarían. Desinstálalo antes.' }

& "$PSScriptRoot\Compilar.ps1"
$exe = "$raiz\bin\Horizonte.exe"
$tmp = "$raiz\bin\prueba"
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Force "$tmp\datos" | Out-Null

# Juego de prueba: un ejecutable que solo espera.
Set-Content "$tmp\juego.cs" 'static class J { static void Main() { System.Threading.Thread.Sleep(120000); } }'
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$tmp\JuegoDePrueba.exe" "$tmp\juego.cs"
if ($LASTEXITCODE) { throw 'No se pudo compilar el juego de prueba.' }

function Invoke-Horizonte([string[]]$argumentos, [int]$minutos = 30) {
  $p = Start-Process $exe -ArgumentList $argumentos -PassThru
  if (-not $p.WaitForExit($minutos * 60000)) { $p.Kill(); throw "Horizonte $argumentos no terminó." }
  if ($p.ExitCode) { throw "Horizonte $argumentos terminó con código $($p.ExitCode). Mira $env:HORIZONTE_DATOS\logs" }
}

# Varias copias a la vez, cada una con sus datos. Cada grupo: nombre y argumentos.
function Invoke-Grupos([object[]]$grupos) {
  $antes = $env:HORIZONTE_DATOS
  $marcha = foreach ($g in $grupos) {
    $env:HORIZONTE_DATOS = "$tmp\datos-$($g[0])"
    New-Item -ItemType Directory -Force $env:HORIZONTE_DATOS | Out-Null
    $p = Start-Process $exe -ArgumentList $g[1..($g.Count - 1)] -PassThru
    [void]$p.Handle   # sin esto PowerShell pierde el código de salida
    [pscustomobject]@{ Nombre = $g[0]; Proceso = $p }
  }
  $env:HORIZONTE_DATOS = $antes
  foreach ($m in $marcha) {
    if (-not $m.Proceso.WaitForExit(30 * 60000)) { $marcha.Proceso | Where-Object { -not $_.HasExited } | Stop-Process -Force; throw "El grupo $($m.Nombre) no terminó." }
    if ($m.Proceso.ExitCode) { throw "El grupo $($m.Nombre) terminó con código $($m.Proceso.ExitCode). Mira $tmp\datos-$($m.Nombre)\logs" }
  }
}

$env:HORIZONTE_DATOS = "$tmp\datos"
$env:HORIZONTE_JUEGO = "$tmp\JuegoDePrueba.exe"
if (-not $env:HORIZONTE_IA) { $env:HORIZONTE_IA = "$env:LOCALAPPDATA\Horizonte\ia" }   # solo se lee
$lineas = @()
try {
  # Cuatro grupos a la vez, cada uno con sus datos. Lo que cambia ajustes de Windows va en fila en el primero;
  # seguridad, IA y asistente solo leen, y su «queda como estaba» se comprueba aquí al acabar todos.
  Invoke-Horizonte '--probar', "`"$tmp\foto1.txt`"", 'foto'
  Invoke-Grupos @(
    @('nucleo', '--probar', "`"$tmp\resultado-nucleo.txt`"", 'nucleo,5.2,5.3,5.4,5.5,5.6'),
    @('5.7', '--probar', "`"$tmp\resultado-5.7.txt`"", '5.7'),
    @('5.8', '--probar', "`"$tmp\resultado-5.8.txt`"", '5.8'),
    @('6.0', '--probar', "`"$tmp\resultado-6.0.txt`"", '6.0'),
    @('7.0', '--probar', "`"$tmp\resultado-7.0.txt`"", '7.0'),
    @('idioma', '--probar', "`"$tmp\resultado-idioma.txt`"", 'idioma'))
  foreach ($n in 'nucleo', '5.7', '5.8', '6.0', '7.0', 'idioma') { $lineas += Get-Content "$tmp\resultado-$n.txt" -Encoding UTF8 }
  Invoke-Horizonte '--probar', "`"$tmp\foto2.txt`"", 'foto'
  $igual = (Get-Content "$tmp\foto1.txt" -Raw) -eq (Get-Content "$tmp\foto2.txt" -Raw)
  foreach ($n in '5.7', '5.8', '6.0', '7.0', 'idioma') { $lineas += "$(if ($igual) {'OK'} else {'FALLO'})|$n|Al terminar, los ajustes de Windows quedan como estaban" }
  Invoke-Grupos @(
    @('claras', '--capturas', "`"$tmp\capturas`"", 'claras'),
    @('oscuras', '--capturas', "`"$tmp\capturas-oscuras`"", 'oscuras'),
    @('caja', '--capturas', "`"$tmp\capturas-caja`"", 'caja'),
    @('utiles', '--capturas', "`"$tmp\capturas-utiles`"", 'utiles'),
    @('piezas', '--capturas', "`"$tmp\capturas-piezas`"", 'piezas'))
  foreach ($n in 'capturas', 'capturas-oscuras', 'capturas-caja', 'capturas-utiles', 'capturas-piezas') { $lineas += Get-Content "$tmp\$n\resultado.txt" -Encoding UTF8 }

  # 5.9: instalar, usar, desinstalar y comparar con el estado inicial.
  Remove-Item "$tmp\datos\*" -Recurse -Force
  Invoke-Horizonte '--probar', "`"$tmp\antes.txt`"", 'foto'
  Invoke-Horizonte '--probar', "`"$tmp\instalar.txt`"", 'instalar'
  $lineas += Get-Content "$tmp\instalar.txt" -Encoding UTF8
  Invoke-Horizonte '--probar', "`"$tmp\residente.txt`"", 'residente'
  $lineas += Get-Content "$tmp\residente.txt" -Encoding UTF8
  Invoke-Horizonte '--probar', "`"$tmp\despues.txt`"", 'foto'
  $igual = (Get-Content "$tmp\antes.txt" -Raw) -eq (Get-Content "$tmp\despues.txt" -Raw)
  $lineas += "$(if ($igual) {'OK'} else {'FALLO'})|5.9|Tras desinstalar, el estado de Windows es igual al inicial"
  Start-Sleep 5
  $restos = Test-Path "$env:LOCALAPPDATA\Programs\Horizonte\Horizonte.exe"
  $lineas += "$(if (-not $restos) {'OK'} else {'FALLO'})|5.9|La desinstalación quita el programa"
} finally {
  Remove-Item Env:HORIZONTE_DATOS, Env:HORIZONTE_JUEGO
  Get-Process JuegoDePrueba -ErrorAction SilentlyContinue | Stop-Process -Force
}

$nombres = @{ 'nucleo'='Núcleo de cambios'; '5.1'='Interfaz'; '5.2'='Lanzador y panel'; '5.3'='Personalización'; '5.4'='Limpieza'
  '5.5'='Rendimiento'; '5.6'='Gaming'; '5.7'='Seguridad'; '5.8'='IA local'; '5.9'='Instalador y recuperación'; '6.0'='Asistente' }
foreach ($clave in 'nucleo','5.1','5.2','5.3','5.4','5.5','5.6','5.7','5.8','5.9','6.0') {
  ""
  "== $clave $($nombres[$clave]) =="
  $lineas | Where-Object { $_.Split('|')[1] -eq $clave } | ForEach-Object { $c = $_.Split('|', 3); "{0,-6} {1}" -f $c[0], $c[2] }
}
$ok = @($lineas -like 'OK|*').Count; $mal = @($lineas -like 'FALLO|*').Count; $manual = @($lineas -like 'MANUAL|*').Count
""
"Resumen: $ok OK, $mal FALLO, $manual MANUAL ($(Get-Date -Format 'dd/MM/yyyy HH:mm'))"
if ($mal) { exit 1 }
