$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish './Flow.csproj' -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true -p:UseSharedCompilation=false -p:DebugType=None -o bin/portable
    if ($LASTEXITCODE) { throw 'Publish failed' }
    Copy-Item -LiteralPath 'bin/portable/Flow.exe' -Destination 'bin/Flow.exe' -Force
    Get-FileHash 'bin/Flow.exe' -Algorithm SHA256
} finally {
    Pop-Location
}
