# Mide lo que gasta el Horizonte instalado (arranque, memoria, procesador y cierre) en cada situación.
# Uso: powershell -NoProfile -ExecutionPolicy Bypass -File scripts\Medir.ps1 [-Salida fichero] [-Segundos 30]
# Cierra y vuelve a abrir Horizonte; no cambia ningún ajuste.
param([string]$Salida = "$PSScriptRoot\..\bin\rendimiento.md", [int]$Segundos = 30)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$exe = "$env:LOCALAPPDATA\Programs\Horizonte\Horizonte.exe"
if (-not (Test-Path $exe)) { throw 'Horizonte no está instalado.' }
$lineas = New-Object Collections.Generic.List[string]
function Add-Linea($t) { $lineas.Add($t); $t }

function Stop-Horizonte {
  $p = @(Get-Process Horizonte -ErrorAction SilentlyContinue)
  if (-not $p) { return 0 }
  $r = [Diagnostics.Stopwatch]::StartNew()
  try { [Threading.EventWaitHandle]::OpenExisting('Local\HorizonteSalir').Set() | Out-Null } catch {}
  $p | Wait-Process -Timeout 30
  $r.ElapsedMilliseconds
}
# Horizonte, su vigilante y todo lo que cuelga de ellos (el visor web abre varios procesos).
function Get-Arbol {
  $todos = Get-CimInstance Win32_Process
  $ids = @($todos | Where-Object { $_.Name -eq 'Horizonte.exe' } | ForEach-Object ProcessId)
  for ($i = 0; $i -lt $ids.Count; $i++) { $ids += @($todos | Where-Object { $_.ParentProcessId -eq $ids[$i] -and $ids -notcontains $_.ProcessId } | ForEach-Object ProcessId) }
  Get-Process -Id $ids -ErrorAction SilentlyContinue
}
function Measure-Estado($nombre) {
  Start-Sleep 5
  $antes = @{}; Get-Arbol | ForEach-Object { $antes[$_.Id] = $_.TotalProcessorTime.TotalMilliseconds }
  Start-Sleep $Segundos
  $cpu = 0; $mem = 0; $propia = 0; $web = 0; $n = 0
  foreach ($p in Get-Arbol) {
    $n++
    if ($antes.ContainsKey($p.Id)) { $cpu += $p.TotalProcessorTime.TotalMilliseconds - $antes[$p.Id] }
    $mem += $p.PrivateMemorySize64
    if ($p.ProcessName -eq 'Horizonte') { $propia += $p.PrivateMemorySize64 } else { $web += $p.PrivateMemorySize64 }
  }
  Add-Linea ('| {0} | {1:0.00} % | {2:0} MB | {3:0} MB | {4:0} MB | {5} |' -f $nombre, ($cpu / ($Segundos * 10)), ($propia / 1MB), ($web / 1MB), ($mem / 1MB), $n)
}
function Find-Control($nombre) {
  $c = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty), $nombre
  $suyos = @(Get-Process Horizonte | ForEach-Object Id)
  foreach ($i in 1..20) {
    foreach ($e in [Windows.Automation.AutomationElement]::RootElement.FindAll('Descendants', $c)) {
      $pulsable = @($e.GetSupportedPatterns() | Where-Object { $_.ProgrammaticName -match '^(Invoke|Toggle|SelectionItem)Pattern' })
      if ($suyos -contains $e.Current.ProcessId -and $pulsable) { return $e }
    }
    Start-Sleep -Milliseconds 500
  }
  throw "No encuentro «$nombre»."
}
function Invoke-Control($nombre) {
  $e = Find-Control $nombre
  $p = $null
  if ($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern, [ref]$p)) { $p.Invoke() }
  else { $e.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }
  Start-Sleep 1
}

$os = Get-CimInstance Win32_OperatingSystem
$pc = Get-CimInstance Win32_Processor | Select-Object -First 1
Add-Linea "# Medición de $(Get-Date -Format 'dd-MM-yyyy HH:mm')"
Add-Linea "$($pc.Name.Trim()), $($pc.NumberOfLogicalProcessors) núcleos lógicos, $([math]::Round($os.TotalVisibleMemorySize / 1MB, 1)) GB de RAM, $($os.Caption) $($os.BuildNumber)."
Add-Linea ''
Stop-Horizonte | Out-Null

# Arranque: lo que Horizonte anota al pintar su primera ventana.
$log = "$env:LOCALAPPDATA\Horizonte\logs"
$tiempos = @()
foreach ($i in 1..5) {
  $desde = (Get-ChildItem $log -Filter *.log | Get-Content | Select-String 'Arranque en').Count
  Start-Process $exe
  foreach ($j in 1..100) {
    Start-Sleep -Milliseconds 200
    $m = @(Get-ChildItem $log -Filter *.log | Get-Content | Select-String 'Arranque en (\d+) ms')
    if ($m.Count -gt $desde) { $tiempos += [int]$m[-1].Matches[0].Groups[1].Value; break }
  }
  Start-Sleep 2
  $cierre = Stop-Horizonte
}
$o = $tiempos | Sort-Object
Add-Linea "Arranque con ventana (5 veces): $($tiempos -join ', ') ms; mediana $($o[[int][math]::Floor($o.Count / 2)]) ms. Cierre: $cierre ms."
Add-Linea ''
Add-Linea "| Situación ($Segundos s sin tocar) | Procesador (de 1 núcleo) | Memoria de Horizonte | Memoria del visor web | Total | Procesos |"
Add-Linea '| --- | --- | --- | --- | --- | --- |'
Start-Process $exe -ArgumentList '--fondo'
Start-Sleep 8
Measure-Estado 'En reposo (solo barra, islita y pestaña lateral)'
Invoke-Control 'Controles rápidos'
Measure-Estado 'Islita de arriba abierta'
Invoke-Control 'Controles rápidos'
Measure-Estado 'Islita cerrada otra vez'
Invoke-Control 'Panel lateral'
Measure-Estado 'Panel lateral con la calculadora'
Invoke-Control 'Móvil: vídeos y música'
Measure-Estado 'Panel lateral con el móvil (TikTok cargado)'
Invoke-Control 'Panel lateral'
Measure-Estado 'Panel cerrado después del móvil'
$Segundos = 30; Start-Sleep 150
Measure-Estado 'Panel cerrado, 3 minutos después'
Stop-Horizonte | Out-Null
Start-Process $exe -ArgumentList '--fondo'
[IO.File]::WriteAllLines($Salida, $lineas, (New-Object Text.UTF8Encoding $true))
"FIN $Salida"
