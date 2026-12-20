param([switch]$CrashRecovery)
$ErrorActionPreference = 'Stop'
# The application targets .NET Framework; use Windows PowerShell for its assemblies.
if ($PSVersionTable.PSEdition -eq 'Core') {
    $arguments = @('-NoProfile','-ExecutionPolicy','Bypass','-File',$PSCommandPath)
    if ($CrashRecovery) { $arguments += '-CrashRecovery' }
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" @arguments
    exit $LASTEXITCODE
}
$exe = Join-Path $env:ProgramFiles 'WriteProtect\WriteProtect.exe'
[Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe)) | Out-Null
$svc = Get-CimInstance Win32_Service -Filter "Name='WriteProtectGuard'"
if (-not $svc -or $svc.State -ne 'Running') { throw 'Servis çalışmıyor.' }
$status = [WriteProtect.PipeClient]::Call('status',$false)
if (-not $status.Ok -or -not $status.Healthy) { throw "Servis doğrulanamadı: $($status.Error)" }
$result = [ordered]@{ service=$svc.Name; processId=$svc.ProcessId; automatic=($svc.StartMode -eq 'Auto'); trustedCount=$status.TrustedDevices.Count; policyConflict=$status.PolicyEnabled; healthy=$status.Healthy; crashRecovery='not-run'; status=$status }
if ($CrashRecovery) {
    $protectedTrusted = @($status.Disks | Where-Object { $_.Trusted -and $_.DesiredReadOnly } | ForEach-Object { $_.TrustId })
    if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Çökme testi yönetici yetkisi gerektirir.' }
    if ($status.Disks | Where-Object { $_.Eligible -and -not $_.Trusted -and -not $_.DesiredReadOnly }) { throw 'Çökme testinde normal disklerin bağlantılık yazma izni sıfırlanır. Önce bu disklerde korumayı açın.' }
    $oldPid = $svc.ProcessId
    $process = Get-Process -Id $oldPid
    if ($process.Path -ne $exe) { throw 'Servis süreç yolu doğrulanamadı.' }
    Stop-Process -Id $oldPid -Force
    $limit = [DateTime]::UtcNow.AddSeconds(35)
    do {
        Start-Sleep -Milliseconds 500
        $svc = Get-CimInstance Win32_Service -Filter "Name='WriteProtectGuard'"
    } until (($svc.State -eq 'Running' -and $svc.ProcessId -ne $oldPid) -or [DateTime]::UtcNow -gt $limit)
    if ($svc.State -ne 'Running' -or $svc.ProcessId -eq $oldPid) { throw 'Servis çökme sonrası geri dönmedi.' }
    do {
        Start-Sleep -Milliseconds 500
        try { $status = [WriteProtect.PipeClient]::Call('status',$false) } catch { $status = $null }
    } until (($status -and $status.Healthy) -or [DateTime]::UtcNow -gt $limit)
    if (-not $status -or -not $status.Healthy) { throw 'Servis döndü fakat sürücü durumları doğrulanamadı.' }
    foreach ($disk in $status.Disks | Where-Object Eligible) {
        if ($disk.Trusted -and $protectedTrusted -contains $disk.TrustId) {
            if (-not $disk.ReadOnly -or $disk.Writable -ne $false -or $disk.FileSystemReadOnly -ne $true) { throw 'Elle korunan disk servis yeniden baslayinca acildi.' }
            continue
        }
        if ($disk.Trusted -and ($disk.ReadOnly -or $disk.Writable -ne $true -or $disk.FileSystemReadOnly -ne $false)) { throw 'Güvenilir disk yazılabilir başlamadı.' }
        if (-not $disk.Trusted -and (-not $disk.ReadOnly -or $disk.Writable -ne $false -or $disk.FileSystemReadOnly -ne $true)) { throw 'Normal disk korumalı başlamadı.' }
    }
    $result.crashRecovery = 'passed'; $result.processId = $svc.ProcessId; $result.status = $status
}
$result | ConvertTo-Json -Depth 7
