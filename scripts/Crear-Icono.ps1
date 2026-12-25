# Dibuja src\Horizonte.ico: un sol que asoma sobre el horizonte, blanco sobre azul.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$raiz = Split-Path $PSScriptRoot
$pngs = foreach ($n in 16, 20, 24, 32, 48, 64, 128, 256) {
  $b = New-Object Drawing.Bitmap $n, $n
  $g = [Drawing.Graphics]::FromImage($b)
  $g.SmoothingMode = 'AntiAlias'
  $g.ScaleTransform($n / 32, $n / 32)
  $caja = New-Object Drawing.Drawing2D.GraphicsPath
  $caja.AddArc(0, 0, 14, 14, 180, 90); $caja.AddArc(18, 0, 14, 14, 270, 90)
  $caja.AddArc(18, 18, 14, 14, 0, 90); $caja.AddArc(0, 18, 14, 14, 90, 90); $caja.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(0, 103, 192))), $caja)
  $g.FillPie([Drawing.Brushes]::White, 8, 11, 16, 16, 180, 180)
  $g.FillRectangle([Drawing.Brushes]::White, 5, 21.5, 22, 2.5)
  $m = New-Object IO.MemoryStream
  $b.Save($m, [Drawing.Imaging.ImageFormat]::Png)
  $g.Dispose(); $b.Dispose()
  , @($n, $m.ToArray())
}
$s = [IO.File]::Create("$raiz\src\Horizonte.ico")
$w = New-Object IO.BinaryWriter $s
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count)
$posicion = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
  $lado = [byte]($p[0] % 256)
  $w.Write($lado); $w.Write($lado); $w.Write([byte]0); $w.Write([byte]0)
  $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$p[1].Length); $w.Write([uint32]$posicion)
  $posicion += $p[1].Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p[1]) }
$w.Close()
"Icono creado con $($pngs.Count) tamaños"
