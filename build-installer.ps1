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
# Sem PublishSingleFile: o DirectWriteForwarder.dll do WPF (C++/CLI) nao carrega de dentro de um exe unico.
& $dotnet publish src/FpsCounter -c Release -r win-x64 --self-contained true -p:DebugType=None -o $appDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish falhou ($LASTEXITCODE)" }

$appRoot = (Resolve-Path $appDir).Path.TrimEnd('\')
$files = @(Get-ChildItem $appRoot -Recurse -File)
if (-not (Test-Path "$appRoot\FpsCounter.exe")) { throw "FpsCounter.exe nao foi gerado" }
if (-not (Test-Path "$appRoot\DirectWriteForwarder.dll")) { throw "DirectWriteForwarder.dll deveria estar solto em dist\installer-app" }
"{0} arquivos, {1:N1} MB" -f $files.Count, (($files | Measure-Object Length -Sum).Sum / 1MB)
$sizeKb = [int][math]::Ceiling((($files | Measure-Object Length -Sum).Sum) / 1KB)

# Listas para o NSIS (instalar e desinstalar so o que foi instalado, sem apagar a pasta recursivamente).
$gen = Join-Path $PSScriptRoot 'installer\generated'
New-Item -ItemType Directory -Force $gen | Out-Null
function Escape-Nsis([string]$t) { $t.Replace('$', '$$') }
$rels = @($files | ForEach-Object { $_.FullName.Substring($appRoot.Length + 1) } | Sort-Object)
$install = New-Object System.Collections.Generic.List[string]
$uninstall = New-Object System.Collections.Generic.List[string]
$dirs = @{}
foreach ($g in ($rels | Group-Object { Split-Path $_ -Parent } | Sort-Object Name)) {
    $d = $g.Name
    $outPath = if ($d) { '$INSTDIR\' + (Escape-Nsis $d) } else { '$INSTDIR' }
    $install.Add("SetOutPath `"$outPath`"")
    foreach ($r in $g.Group) {
        $install.Add("File `"`${APP_DIR}\$(Escape-Nsis $r)`"")
        $install.Add("FileWrite `$9 `"$(Escape-Nsis $r)`$\r`$\n`"")
        $uninstall.Add("Delete `"`$INSTDIR\$(Escape-Nsis $r)`"")
    }
    $p = $d
    while ($p) { $dirs[$p] = $true; $p = Split-Path $p -Parent }
}
foreach ($d in ($dirs.Keys | Sort-Object { $_.Split('\').Count } -Descending)) {
    $uninstall.Add("RMDir `"`$INSTDIR\$(Escape-Nsis $d)`"")
}
$utf8 = New-Object System.Text.UTF8Encoding($true)
[IO.File]::WriteAllLines("$gen\files-install.nsh", $install, $utf8)
[IO.File]::WriteAllLines("$gen\files-uninstall.nsh", $uninstall, $utf8)

& $makensis /V2 /WX "/DVERSION=$version" "/DAPP_DIR=$appDir" "/DOUTFILE=$setup" "/DAPP_SIZE_KB=$sizeKb" installer\installer.nsi
if ($LASTEXITCODE -ne 0) { throw "makensis falhou ($LASTEXITCODE)" }

Get-Item $setup | Select-Object Name, @{n='MB'; e={[math]::Round($_.Length / 1MB, 1)}}
