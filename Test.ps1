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
# Türkçe I/ı kuralı yalnız tr-TR kültüründe hata üretir; ikisi de her zaman sınanır.
foreach ($culture in @('tr-TR','en-US')) {
    $before = [Threading.Thread]::CurrentThread.CurrentCulture
    try {
        [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]$culture
        $pattern = [regex]::Match([IO.File]::ReadAllText((Join-Path $PSScriptRoot 'packaging\Install.ps1')), "-(c?notmatch) '(\^\(\[a-fA-F0-9\].*?\$)'")
        if (-not $pattern.Success) { throw 'Install.ps1 manifest denetimi bulunamadı.' }
        foreach ($line in Get-Content -LiteralPath (Join-Path $PSScriptRoot 'dist\SHA256SUMS.txt')) {
            $rejected = if ($pattern.Groups[1].Value -ceq 'cnotmatch') { $line -cnotmatch $pattern.Groups[2].Value } else { $line -notmatch $pattern.Groups[2].Value }
            if ($rejected) { throw "Manifest satırı $culture kültüründe reddedildi: $line" }
        }
    } finally { [Threading.Thread]::CurrentThread.CurrentCulture = $before }
    Write-Output "PASS: manifest $culture"
}
$tests = Join-Path $testOut 'Tests.exe'
$cultureRun = "[Globalization.CultureInfo]::DefaultThreadCurrentCulture='tr-TR'; [Threading.Thread]::CurrentThread.CurrentCulture='tr-TR'; `$a=[Reflection.Assembly]::LoadFrom('$tests'); exit `$a.EntryPoint.Invoke(`$null,(,[string[]]@()))"
& "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -STA -Command $cultureRun | Tee-Object -FilePath (Join-Path $testOut 'results-tr.txt')
if ($LASTEXITCODE -ne 0) { throw 'Davranış testleri tr-TR kültüründe başarısız.' }
$parseFailures = @()
Get-ChildItem -LiteralPath $PSScriptRoot -Filter *.ps1 -Recurse | ForEach-Object {
    $tokens = $null; $problems = $null
    [Management.Automation.Language.Parser]::ParseFile($_.FullName,[ref]$tokens,[ref]$problems) | Out-Null
    if ($problems) { $parseFailures += $problems }
}
if ($parseFailures.Count -gt 0) { $parseFailures | Out-String | Write-Error }
Write-Output 'PowerShell betikleri: ayrıştırma başarılı.'
