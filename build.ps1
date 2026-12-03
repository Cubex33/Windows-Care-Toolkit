$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    throw "The .NET Framework C# compiler was not found: $compiler"
}

$outputDirectory = Join-Path $PSScriptRoot 'dist'
$outputFile = Join-Path $outputDirectory 'Poryadok.exe'
$sourceFiles = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

& $compiler /nologo /target:winexe /platform:anycpu /optimize+ /reference:Microsoft.VisualBasic.dll "/out:$outputFile" $sourceFiles.FullName
if ($LASTEXITCODE -ne 0) {
    throw "The build failed (exit code $LASTEXITCODE)."
}

Write-Output $outputFile
