$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    dotnet build Projects/Regression/Regression.csproj -c Release --nologo
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

    $dll = Join-Path $root 'Projects/Regression/bin/Release/net10.0/War3Frame.Regression.dll'
    foreach ($group in 'generator', 'correctness', 'build') {
        dotnet $dll $group
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    }
}
finally {
    Pop-Location
}
