param([ValidateSet('Debug','Release')][string]$Configuration = 'Release')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = if (Test-Path $vswhere) { & $vswhere -latest -requires Microsoft.Component.MSBuild -find '**\Bin\MSBuild.exe' | Select-Object -First 1 }
if (-not $msbuild) {
    $msbuild = @((Join-Path $env:ProgramFiles 'Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe'), (Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (-not $msbuild) { throw 'Visual Studio Build Tools / MSBuild ve .NET Framework 4.8 targeting pack gerekli.' }
& $msbuild (Join-Path $PSScriptRoot 'WriteProtect.csproj') /t:Rebuild "/p:Configuration=$Configuration" /p:LangVersion=5 /nologo /v:minimal
if ($LASTEXITCODE -ne 0) { throw 'Derleme başarısız.' }
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $dist -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "bin\$Configuration\WriteProtect.exe") -Destination $dist -Force
foreach ($file in @('Install.ps1','Uninstall.ps1','Verify-Service.ps1','Kur.cmd','Kaldir.cmd','KULLANIM.md','USAGE.md')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "packaging\$file") -Destination $dist -Force
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'VALIDATION.md') -Destination $dist -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination $dist -Force
$manifest = Get-ChildItem -LiteralPath $dist -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object { '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name }
# LF satır sonu: sha256sum -c Linux ve Git Bash'te de çalışsın.
[IO.File]::WriteAllText((Join-Path $dist 'SHA256SUMS.txt'), (($manifest -join "`n") + "`n"), [Text.Encoding]::ASCII)
Write-Output "Paket hazır: $dist"

# Tek dosyalı kurulum exe'si: dist içeriği gömülür; Install.ps1 kurulumda SHA256SUMS ile doğrular.
$csc = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$releases = Join-Path $PSScriptRoot 'releases'
New-Item -ItemType Directory -Path $releases -Force | Out-Null
$setupExe = Join-Path $releases 'WriteProtect-3.0.2-Setup.exe'
$resources = Get-ChildItem -LiteralPath $dist -File | Sort-Object Name | ForEach-Object { '/resource:{0},payload/{1}' -f $_.FullName, $_.Name }
& $csc /nologo /target:winexe /platform:x64 /langversion:5 /optimize+ /debug- "/out:$setupExe" "/win32manifest:$(Join-Path $PSScriptRoot 'setup\setup.manifest')" "/win32icon:$(Join-Path $PSScriptRoot 'assets\app.ico')" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Core.dll @resources (Join-Path $PSScriptRoot 'setup\Setup.cs')
if ($LASTEXITCODE -ne 0) { throw 'Kurulum exe derlemesi başarısız.' }
[IO.File]::WriteAllText("$setupExe.sha256", ('{0}  {1}' -f (Get-FileHash -LiteralPath $setupExe -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $setupExe -Leaf)) + "`n", [Text.Encoding]::ASCII)
Write-Output "Kurulum exe'si hazır: $setupExe"
