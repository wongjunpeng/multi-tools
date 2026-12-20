param([switch]$Test, [switch]$WindowTest)
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Missing .NET Framework 4.x x64 compiler.' }
$work = Join-Path $PSScriptRoot 'build'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force -Path $work,$dist | Out-Null

# Store a multi-resolution PNG icon directly in the executable.
Add-Type -AssemblyName System.Drawing
$icon = Join-Path $work 'pin.ico'
$sizes = 16,20,24,32,40,48,64,128,256
$writer = [IO.BinaryWriter]::new([IO.File]::Create($icon))
try {
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $offset = 6 + $sizes.Count * 16
    $images = foreach ($size in $sizes) {
        $bitmap = [Drawing.Bitmap]::new($size,$size)
        $graphics = [Drawing.Graphics]::FromImage($bitmap)
        $stream = [IO.MemoryStream]::new()
        $mint = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(96,243,214))
        $dark = [Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(15,48,62))
        try {
            $graphics.SmoothingMode = 'AntiAlias'
            $graphics.ScaleTransform($size/32.0,$size/32.0)
            $graphics.FillRectangle($dark,7,0,18,32)
            $graphics.FillRectangle($dark,0,7,32,18)
            foreach ($x in 0,18) { foreach ($y in 0,18) { $graphics.FillEllipse($dark,$x,$y,14,14) } }
            $graphics.TranslateTransform(16,16)
            $graphics.RotateTransform(42)
            $graphics.FillRectangle($mint,-7,-11,14,3)
            $graphics.FillRectangle($mint,-5,-9,10,9)
            $graphics.FillPolygon($mint,[Drawing.Point[]]@(
                [Drawing.Point]::new(-5,-2),[Drawing.Point]::new(5,-2),
                [Drawing.Point]::new(9,4),[Drawing.Point]::new(-9,4)))
            $graphics.FillRectangle($mint,-1,4,2,9)
            $graphics.FillRectangle($dark,-3,-7,2,5)
            $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
            $writer.Write([byte]($size % 256))
            $writer.Write([byte]($size % 256))
            $writer.Write([uint16]0)
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([int]$stream.Length)
            $writer.Write([int]$offset)
            $offset += $stream.Length
            ,$stream.ToArray()
        } finally {
            $mint.Dispose(); $dark.Dispose(); $graphics.Dispose(); $bitmap.Dispose(); $stream.Dispose()
        }
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
} finally { $writer.Dispose() }

$sources = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs').FullName
$flags = @('/nologo','/optimize+','/codepage:65001','/platform:x64','/warnaserror+',
    "/win32icon:$icon","/win32manifest:$PSScriptRoot\app.manifest","/lib:$framework\WPF",
    '/reference:System.Xaml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Drawing.dll,System.Windows.Forms.dll')
$exe = Join-Path $dist 'QuickPin.exe'
& $compiler @flags /target:winexe "/out:$exe" @sources
if ($LASTEXITCODE) { throw 'Build failed' }
Get-Item -LiteralPath $exe | Select-Object FullName,Length
if ($Test -or $WindowTest) {
    $tests = Join-Path $work 'Tests.exe'
    $testSources = @((Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -Filter '*.cs').FullName)
    & $compiler @flags /target:exe /main:QuickPin.Tests "/out:$tests" @sources @testSources
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & $tests ([int]$WindowTest.IsPresent)
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
