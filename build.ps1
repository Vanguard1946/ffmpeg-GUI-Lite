param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (!(Test-Path $compiler)) { $compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (!(Test-Path $compiler)) {throw 'Missing .NET Framework C# compiler'}
Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap 64,64
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$brush = New-Object Drawing.Drawing2D.LinearGradientBrush ([Drawing.Rectangle]::new(0,0,64,64)),([Drawing.Color]::FromArgb(57,154,255)),([Drawing.Color]::FromArgb(35,78,222)),([single]50)
$rect = New-Object Drawing.Drawing2D.GraphicsPath
$rect.AddArc(1,1,28,28,180,90);$rect.AddArc(35,1,28,28,270,90);$rect.AddArc(35,35,28,28,0,90);$rect.AddArc(1,35,28,28,90,90);$rect.CloseFigure()
$g.FillPath($brush,$rect)
$pen=New-Object Drawing.Pen ([Drawing.Color]::White),5
$pen.StartCap='Round';$pen.EndCap='Round';$pen.LineJoin='Round'
$g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(14,25),[Drawing.Point]::new(47,25),[Drawing.Point]::new(37,15)))
$g.DrawLines($pen,[Drawing.Point[]]@([Drawing.Point]::new(50,39),[Drawing.Point]::new(17,39),[Drawing.Point]::new(27,49)))
$icon=[Drawing.Icon]::FromHandle($bmp.GetHicon())
$file=[IO.File]::Create((Join-Path $PSScriptRoot 'src\app.ico'))
try {$icon.Save($file)} finally {$file.Dispose();$icon.Dispose();$pen.Dispose();$rect.Dispose();$brush.Dispose();$bmp.Dispose();$g.Dispose()}
$argsBuild = @('/nologo','/optimize+','/platform:anycpu','/codepage:65001','/win32icon:src\app.ico','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.Xml.dll','/r:System.Core.dll','src\Core.cs','src\Style.cs','src\Windows.cs','src\Merge.cs','src\MergeWindow.cs')
if($Test) {
    & $compiler /target:exe /main:LightConvert.Test '/out:test\Check.exe' @argsBuild 'test\Check.cs'
} else {
    if (!(Test-Path -LiteralPath '.\portable')) {New-Item -ItemType Directory -Path '.\portable' | Out-Null}
    & $compiler /target:winexe '/out:portable\ffmpeg GUI-Lite.exe' @argsBuild
}
if($LASTEXITCODE -ne 0){throw 'Build failed'}
