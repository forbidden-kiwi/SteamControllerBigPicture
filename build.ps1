$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$source = Join-Path $root "src\SteamPuckButton.cs"
$dist = Join-Path $root "dist"
$output = Join-Path $dist "SteamPuckButton.exe"
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"

if (-not (Test-Path $csc)) {
    throw "C# compiler not found: $csc"
}

New-Item -ItemType Directory -Force -Path $dist | Out-Null
& $csc /nologo /optimize+ /target:winexe /out:$output $source
if ($LASTEXITCODE -ne 0) {
    throw "Build failed."
}

Write-Output "Built $output"
