# Gera dist\FpsCounter.exe (arquivo unico, requer .NET 11 Desktop Runtime instalado)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = 'C:\Program Files\dotnet\dotnet.exe' }

# Limpa so a saida deste script (dist pode ter tambem o instalador e dist\installer-app).
if (Test-Path dist) {
    Get-ChildItem dist -File | Where-Object { $_.Name -notlike 'Setup-*' } | Remove-Item -Force
}

# Sem IncludeNativeLibrariesForSelfExtract: nada e extraido para %TEMP% ao abrir o exe elevado
# (as DLLs nativas do TraceEvent ficam fora da saida; ver FpsCounter.csproj). DebugType=None: sem .pdb.
& $dotnet publish src/FpsCounter -c Release -r win-x64 --self-contained false `
    -p:PublishSingleFile=true -p:DebugType=None -o dist
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

$files = @(Get-ChildItem dist -File | Where-Object { $_.Name -notlike 'Setup-*' })
$files | Select-Object Name, Length
if ($files.Count -ne 1 -or $files[0].Name -ne 'FpsCounter.exe') {
    throw "dist deveria conter apenas FpsCounter.exe (alem do instalador)"
}
