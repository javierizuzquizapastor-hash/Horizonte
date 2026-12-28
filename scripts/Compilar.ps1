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
# El código está en español. Cada texto que esté en src\ingles.txt se cambia por «(Idioma.Ingles ? inglés : español)» en una copia, que es lo que se compila.
$utf8 = New-Object Text.UTF8Encoding $false
$pares = New-Object 'Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
$valores = New-Object Text.StringBuilder
foreach ($l in [IO.File]::ReadAllLines("$raiz\src\ingles.txt", $utf8)) {
  if (-not $l -or $l[0] -eq '#') { continue }
  $p = $l.Split("`t")
  if ($p.Length -ne 2) { throw "Línea mal puesta en ingles.txt: $l" }
  if ($l[0] -eq '=') { [void]$valores.Append("{ `"$($p[0].Substring(1))`", `"$($p[1])`" },`r`n"); $pares["*$($p[0])"] = $p[1] } else { $pares[$p[0]] = $p[1] }
}
$obj = "$raiz\bin\obj"
if (Test-Path $obj) { Remove-Item "$obj\*.cs" } else { New-Item -ItemType Directory $obj | Out-Null }
[IO.File]::WriteAllText("$obj\Textos_en.cs", "static class Textos_en { public static readonly System.Collections.Generic.Dictionary<string, string> Pares = new System.Collections.Generic.Dictionary<string, string> {`r`n$valores}; }", $utf8)
# comentarios, textos con @, constantes y casos de un switch se dejan como están
$trozos = New-Object Text.RegularExpressions.Regex '(?<no>//[^\n]*|/\*[\s\S]*?\*/|@"(?:[^"]|"")*"|''(?:[^''\\]|\\.[0-9a-fA-F]*)''|\bconst string [^;\n]*|\bcase "(?:[^"\\\n]|\\.)*")|"(?<t>(?:[^"\\\n]|\\.)*)"', 'Compiled'
# las pruebas solo buscan los botones por su nombre a la vista
$pulsa = New-Object Text.RegularExpressions.Regex '(?<no>(?!))|(?<=\b(?:Pulsar|Boton_)\([^,\n]+, )"(?<t>[^"\n]*)"|"(?<t>[^"\n]*)"(?=\.Equals\()'
$cambia = [Text.RegularExpressions.MatchEvaluator] {
  param($m)
  if ($m.Groups['no'].Success) { return $m.Value }
  $en = $null; $es = $m.Groups['t'].Value
  if ($pares.TryGetValue("${archivo}:$es", [ref]$en) -or $pares.TryGetValue($es, [ref]$en) -or ($archivo -like 'Pruebas*' -and $pares.TryGetValue("*=$es", [ref]$en))) { return "(Idioma.Ingles ? `"$en`" : `"$es`")" }
  return $m.Value
}
foreach ($f in Get-ChildItem "$raiz\src\*.cs") {
  $archivo = $f.BaseName
  $t = [IO.File]::ReadAllText($f.FullName, $utf8)
  if ($archivo -notlike 'Pruebas*') { $t = $trozos.Replace($t, $cambia) }
  else { $t = $pulsa.Replace($t, $cambia) }
  [IO.File]::WriteAllText("$obj\$($f.Name)", "#line 1 `"src\$($f.Name)`"`r`n$t", $utf8)
}
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warnaserror- `
  "/out:$raiz\bin\Horizonte.exe" "/win32manifest:$raiz\src\app.manifest" "/win32icon:$raiz\src\Horizonte.ico" $refs "$obj\*.cs"
if ($LASTEXITCODE) { throw 'La compilación ha fallado.' }
Copy-Item "$raiz\lib\*" "$raiz\bin" -Force   # WebView2, para los vídeos de la islita lateral
"Compilado: $raiz\bin\Horizonte.exe"
