$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$testOut = Join-Path $PSScriptRoot 'artifacts\tests'
New-Item -ItemType Directory -Path $testOut -Force | Out-Null
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$app = Join-Path $PSScriptRoot 'bin\Release\WriteProtect.exe'
& $compiler /nologo /target:exe /platform:x64 /langversion:5 "/out:$testOut\Tests.exe" "/reference:$app" /reference:System.Core.dll /reference:System.ServiceProcess.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll (Join-Path $PSScriptRoot 'tests\Tests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Test derlemesi başarısız.' }
Copy-Item -LiteralPath $app -Destination $testOut -Force
& (Join-Path $testOut 'Tests.exe') 2>&1 | Tee-Object -FilePath (Join-Path $testOut 'results.txt')
if ($LASTEXITCODE -ne 0) { throw 'Davranış testleri başarısız.' }
$parseFailures = @()
Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.ps1 -Recurse | ForEach-Object {
    $tokens = $null; $problems = $null
    [Management.Automation.Language.Parser]::ParseFile($_.FullName,[ref]$tokens,[ref]$problems) | Out-Null
    if ($problems) { $parseFailures += $problems }
}
if ($parseFailures.Count -gt 0) { $parseFailures | Out-String | Write-Error }
Write-Output 'PowerShell betikleri: ayrıştırma başarılı.'
