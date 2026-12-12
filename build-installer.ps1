# Gera dist\Setup-ContadorFPS-<versao>.exe (instalador NSIS com o .NET embutido).
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { $dotnet = 'C:\Program Files\dotnet\dotnet.exe' }
$makensis = (Get-Command makensis -ErrorAction SilentlyContinue).Source
if (-not $makensis) { $makensis = 'C:\Program Files (x86)\NSIS\makensis.exe' }
if (-not (Test-Path $makensis)) { throw "makensis nao encontrado ($makensis). Instale o NSIS 3." }

$version = ([xml](Get-Content src/FpsCounter/FpsCounter.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$appDir = Join-Path $PSScriptRoot 'dist\installer-app'
$setup = Join-Path $PSScriptRoot "dist\Setup-ContadorFPS-$version.exe"

# Publish self-contained: so esta pasta e o setup sao recriados; dist\FpsCounter.exe (publish.ps1) fica intacto.
if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }
if (Test-Path $setup) { Remove-Item $setup -Force }
& $dotnet publish src/FpsCounter -c Release -r win-x64 --self-contained true `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true -p:DebugType=None -o $appDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

$files = @(Get-ChildItem $appDir)
$files | Select-Object Name, Length
if ($files.Count -ne 1 -or $files[0].Name -ne 'FpsCounter.exe') {
    throw "dist\installer-app deveria conter apenas FpsCounter.exe"
}
$sizeKb = [int][math]::Ceiling($files[0].Length / 1KB)

& $makensis /V2 /WX "/DVERSION=$version" "/DAPP_DIR=$appDir" "/DOUTFILE=$setup" "/DAPP_SIZE_KB=$sizeKb" installer\installer.nsi
if ($LASTEXITCODE -ne 0) { throw "makensis falhou ($LASTEXITCODE)" }

Get-Item $setup | Select-Object Name, @{n='MB'; e={[math]::Round($_.Length / 1MB, 1)}}
