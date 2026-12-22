$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework C# compiler was not found. Enable .NET Framework 4.8 and try again.'
}
$outputPath = Join-Path $PSScriptRoot 'MouseMover.exe'
$sourcePath = Join-Path $PSScriptRoot 'MouseMover.cs'
$iconPath = Join-Path $PSScriptRoot 'assets\mouse-mover.ico'
& $compiler /nologo /target:winexe /optimize+ /platform:anycpu "/out:$outputPath" "/win32icon:$iconPath" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll $sourcePath
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host "Built $outputPath"
