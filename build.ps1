<#
  Builds Aurora. Needs the .NET 8 SDK on Windows.
    .\build.ps1            app\Aurora.exe, for this PC (uses the installed .NET 8 Desktop Runtime)
    .\build.ps1 -Release   release\Aurora-<version>-win-x64.zip, which includes .NET and runs on any PC
#>
param([switch]$Release, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$version = ([xml](Get-Content Aurora.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if ($Release) {
    $folder = Join-Path $PSScriptRoot 'release\Aurora'
    if (Test-Path $folder) { Remove-Item $folder -Recurse -Force }
    $app = Join-Path $folder 'app'
    & $Dotnet publish Aurora.csproj -c Release -r win-x64 --self-contained true -o $app -p:DebugType=none -p:DebugSymbols=false -v quiet -nologo -clp:ErrorsOnly
} else {
    $app = Join-Path $PSScriptRoot 'app'
    & $Dotnet build Aurora.csproj -c Release -v quiet -nologo -clp:ErrorsOnly
}
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }

# Compile the shaders now, so the app opens fast the first time. Without a graphics card this step is skipped and the app does it later.
$temp = Join-Path ([IO.Path]::GetTempPath()) ('aurora_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $temp | Out-Null
$before = $env:AURORA_DATOS; $env:AURORA_DATOS = $temp
try {
    $p = Start-Process (Join-Path $app 'Aurora.exe') -ArgumentList '--prueba-compilar', "`"$temp`"" -PassThru
    if (-not $p.WaitForExit(240000)) { $p.Kill() }
    $made = @(Get-ChildItem (Join-Path $app 'sombras') -Filter *.cso -ErrorAction SilentlyContinue).Count
    "Shaders compiled: $made"
} finally { $env:AURORA_DATOS = $before; Remove-Item $temp -Recurse -Force -ErrorAction SilentlyContinue }

if ($Release) {
    Get-ChildItem $app -Recurse -Include *.pdb, *.xml, *.lib | Remove-Item -Force
    Copy-Item LICENSE, THIRD_PARTY.md $folder
    Set-Content (Join-Path $folder 'Open Aurora.cmd') "@start `"`" `"%~dp0app\Aurora.exe`"" -Encoding ascii
    Set-Content (Join-Path $folder 'READ ME.txt') -Encoding utf8 -Value @"
Aurora $version

EN  Open "Open Aurora.cmd". Aurora appears next to the Windows clock.
    The Guía tab in its settings has a guide in English.
    Settings and sign-ins are stored in the "datos" folder here. Don't share that folder.
    To remove Aurora, turn off "Iniciar con Windows" in the Sistema tab, exit from its menu and delete this folder.

ES  Abre "Open Aurora.cmd". Aurora aparece junto al reloj de Windows.
    La pestaña Guía de sus ajustes explica cómo usarla.
    Los ajustes y las sesiones se guardan aquí, en la carpeta "datos". No la compartas.
    Para quitar Aurora, apaga "Iniciar con Windows" en la pestaña Sistema, sal desde su menú y borra esta carpeta.
"@
    $zip = Join-Path $PSScriptRoot "release\Aurora-$version-win-x64.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($folder, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
    $hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLower()
    [IO.File]::WriteAllText("$zip.sha256", "$hash  $(Split-Path $zip -Leaf)`n")
    "Ready: $zip"
    "SHA-256: $hash"
} else { "Ready: $(Join-Path $app 'Aurora.exe')" }
