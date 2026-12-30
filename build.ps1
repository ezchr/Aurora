<#
  Builds Aureola. Needs the .NET 8 SDK on Windows.
    .\build.ps1            app\Aureola.exe, for this PC (uses the installed .NET 8 Desktop Runtime)
    .\build.ps1 -Release   release\Aureola-<version>-win-x64.zip, which includes .NET and runs on any PC,
                           and the installer, if Inno Setup 7 is here (-Inno path\to\ISCC.exe)
#>
param([switch]$Release, [string]$Dotnet = 'dotnet', [string]$Inno = 'ISCC.exe')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = ([xml](Get-Content Aureola.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if ($Release) {
    $folder = Join-Path $PSScriptRoot 'release\Aureola'
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    $app = Join-Path $folder 'app'
    & $Dotnet publish Aureola.csproj -c Release -r win-x64 --self-contained true -o $app -p:DebugType=none -p:DebugSymbols=false -v quiet -nologo -clp:ErrorsOnly
} else {
    $app = Join-Path $PSScriptRoot 'app'
    & $Dotnet build Aureola.csproj -c Release -v quiet -nologo -clp:ErrorsOnly
}
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

# Compile the shaders now, so the app opens fast the first time. Without a graphics card this step is skipped and the app does it later.
$temp = Join-Path ([IO.Path]::GetTempPath()) ('aureola_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
$before = $env:AUREOLA_DATOS; $env:AUREOLA_DATOS = $temp
try {
    $p = Start-Process (Join-Path $app 'Aureola.exe') -ArgumentList '--prueba-compilar', "`"$temp`"" -PassThru
    if (-not $p.WaitForExit(240000)) { $p.Kill() }
    $made = @(Get-ChildItem (Join-Path $app 'sombras') -Filter *.cso -ErrorAction SilentlyContinue).Count
    "Shaders compiled: $made"
} finally { $env:AUREOLA_DATOS = $before; Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue }

if ($Release) {
    Get-ChildItem $app -Recurse -Include *.pdb, *.xml, *.lib | Remove-Item -Force
    Get-ChildItem (Join-Path $app 'runtimes') -Directory -ErrorAction SilentlyContinue | Where-Object Name -ne 'win-x64' | Remove-Item -Recurse -Force
    Copy-Item LICENSE, THIRD_PARTY.md $folder
    Set-Content (Join-Path $folder 'Open Aureola.cmd') "@start `"`" `"%~dp0app\Aureola.exe`"" -Encoding ascii
    Set-Content (Join-Path $folder 'READ ME.txt') -Encoding utf8 -Value @"
Aureola $version

EN  Open "Open Aureola.cmd". Aureola appears next to the Windows clock.
    It uses the language of your Windows. The Guide tab in its settings explains everything.
    Settings and sign-ins are stored in the "datos" folder here. Don't share that folder.
    To remove Aureola, turn off "Start with Windows" in the System tab, exit from its menu and delete this folder.

ES  Abre "Open Aureola.cmd". Aureola aparece junto al reloj de Windows.
    La pestaña Guía de sus ajustes explica cómo usarla.
    Los ajustes y las sesiones se guardan aquí, en la carpeta "datos". No la compartas.
    Para quitar Aureola, apaga "Iniciar con Windows" en la pestaña Sistema, sal desde su menú y borra esta carpeta.
"@
    $zip = Join-Path $PSScriptRoot "release\Aureola-$version-win-x64.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($folder, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
    [IO.File]::WriteAllText("$zip.sha256", "$hash  $(Split-Path $zip -Leaf)`n")
    "Ready: $zip"
    "SHA-256: $hash"
    if (Get-Command $Inno -ErrorAction SilentlyContinue) {
        & $Inno /Q "/DVersion=$version" "/DOrigen=$folder" "/DSalida=$(Join-Path $PSScriptRoot 'release')" (Join-Path $PSScriptRoot 'instalador\aureola.iss')
        if ($LASTEXITCODE -ne 0) { throw 'The installer failed.' }
        "Ready: $(Join-Path $PSScriptRoot "release\Aureola-$version-instalador.exe")"
    } else { 'Inno Setup is not here: no installer.' }
} else { "Ready: $(Join-Path $app 'Aureola.exe')" }
