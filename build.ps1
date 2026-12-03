[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$solution = Join-Path $PSScriptRoot 'WindowsCareToolkit.sln'
dotnet build $solution -c $Configuration -m:1
if ($LASTEXITCODE -ne 0) {
    throw "Build failed (exit code $LASTEXITCODE)."
}

$tests = Join-Path $PSScriptRoot "tests\WindowsCareToolkit.Tests\bin\$Configuration\net48\WindowsCareToolkit.Tests.exe"
& $tests
if ($LASTEXITCODE -ne 0) {
    throw "Tests failed (exit code $LASTEXITCODE)."
}

$app = Join-Path $PSScriptRoot "src\WindowsCareToolkit.App\bin\$Configuration\net48"
$output = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null

$files = @('WindowsCareToolkit.exe', 'WindowsCareToolkit.exe.config', 'WindowsCareToolkit.Core.dll') | ForEach-Object {
    Join-Path $app $_
}
$archive = Join-Path $output 'Windows-Care-Toolkit.zip'
Compress-Archive -LiteralPath $files -DestinationPath $archive -Force
Write-Output $archive
