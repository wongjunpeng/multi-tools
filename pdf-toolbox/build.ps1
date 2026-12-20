param([switch]$Test, [string]$Python = "$PSScriptRoot\.venv\Scripts\python.exe")
$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Missing .NET Framework 4.x x64 compiler.' }
$work = Join-Path $PSScriptRoot 'build'
$dist = Join-Path $PSScriptRoot 'dist\PdfToolbox'
New-Item -ItemType Directory -Force -Path $work,$dist | Out-Null

# Store a multi-resolution PNG icon directly in the executable.
Add-Type -AssemblyName System.Drawing
$icon = Join-Path $work 'pdf.ico'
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
            $graphics.FillRectangle($mint,7,9,14,17)
            $graphics.FillRectangle($dark,9,7,16,17)
            $graphics.FillRectangle([Drawing.Brushes]::White,11,5,14,17)
            $graphics.FillRectangle($dark,13,11,10,2)
            $graphics.FillRectangle($dark,13,15,7,2)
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
$flags += @('/r:Microsoft.CSharp.dll,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll',
    "/resource:$PSScriptRoot\src\Main.xaml,Main.xaml")
$flags += 'Windows.Data','Windows.Foundation','Windows.Storage','Windows.Graphics' | ForEach-Object {"/r:$env:windir\System32\WinMetadata\$_.winmd"}
$exe = Join-Path $dist 'PdfToolbox.exe'
& $compiler @flags /target:winexe "/out:$exe" @sources
if ($LASTEXITCODE) { throw 'Build failed' }
Get-Item -LiteralPath $exe | Select-Object FullName,Length

$deps = Join-Path $PSScriptRoot '.deps'
$zip = Join-Path $deps 'qpdf.zip'
$engine = Join-Path $dist 'engine'
New-Item -ItemType Directory -Force -Path $deps,$engine | Out-Null
if (!(Test-Path -LiteralPath $zip)) {
    $ProgressPreference='SilentlyContinue'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/qpdf/qpdf/releases/download/v12.4.3/qpdf-12.4.3-mingw64.zip' -OutFile "$zip.part"
    Move-Item -LiteralPath "$zip.part" -Destination $zip
}
if ((Get-FileHash -LiteralPath $zip).Hash -ne 'a57bcfb65b55586401a53a70a723c5ab831cbfcd88333ed230e401ba10b885fb') {
    throw 'Unexpected qpdf SHA-256. Check .deps/qpdf.zip.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach ($file in 'qpdf.exe','qpdf30.dll','libgcc_s_seh-1.dll','libstdc++-6.dll','libwinpthread-1.dll') {
        $entry=$archive.GetEntry("qpdf-12.4.3-mingw64/bin/$file")
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $engine $file),$true)
    }
} finally { $archive.Dispose() }
Copy-Item -LiteralPath "$PSScriptRoot\licenses" -Destination $engine -Recurse -Force
& "$engine\qpdf.exe" --version
if ($LASTEXITCODE) { throw 'Engine check failed' }

if ($Test) {
    $tests = Join-Path $work 'Tests.exe'
    Copy-Item -LiteralPath $engine -Destination $work -Recurse -Force
    & $compiler @flags /target:exe /main:PdfToolbox.Tests "/out:$tests" @sources "$PSScriptRoot\tests\Tests.cs"
    if ($LASTEXITCODE) { throw 'Test build failed' }
    $samples=Join-Path $work ("samples-"+[Guid]::NewGuid().ToString("N").Substring(0,8))
    & $Python "$PSScriptRoot\tests\fixtures.py" create $samples
    if ($LASTEXITCODE) { throw 'Failed to create fixtures' }
    & $tests $samples
    if ($LASTEXITCODE) { throw 'Tests failed' }
    & $Python "$PSScriptRoot\tests\fixtures.py" verify $samples
    if ($LASTEXITCODE) { throw 'Independent verification failed' }
    Write-Output $samples
}
