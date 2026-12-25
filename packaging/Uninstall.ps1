param([switch]$KeepProtection, [switch]$Quiet)
$ErrorActionPreference = 'Stop'
function Get-RegValue([string]$Path, [string]$Name) { try { (Get-ItemProperty -LiteralPath $Path -Name $Name -ErrorAction Stop).$Name } catch { $null } }
$Language = Get-RegValue 'HKLM:\SOFTWARE\WriteProtectGuard' 'Language'
if ($Language -ne 'tr' -and $Language -ne 'en') { $Language = if ((Get-UICulture).TwoLetterISOLanguageName -eq 'tr') { 'tr' } else { 'en' } }
function M([string]$tr, [string]$en) { if ($Language -eq 'en') { $en } else { $tr } }
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments = '-NoProfile -ExecutionPolicy Bypass -File "{0}"' -f $PSCommandPath
    if ($KeepProtection) { $arguments += ' -KeepProtection' }
    if ($Quiet) { $arguments += ' -Quiet' }
    $child = Start-Process powershell.exe -ArgumentList $arguments -Verb RunAs -WindowStyle Hidden -Wait -PassThru
    exit $child.ExitCode
}
try {
    $target = [IO.Path]::GetFullPath((Join-Path $env:ProgramFiles 'WriteProtect'))
    $exe = Join-Path $target 'WriteProtect.exe'
    $service = Get-CimInstance Win32_Service -Filter "Name='WriteProtectGuard'"
    if (-not $service) { throw (M 'WriteProtectGuard servisi kurulu değil.' 'The WriteProtectGuard service is not installed.') }
    if ($service.PathName -ne ('"{0}" --service' -f $exe)) { throw (M 'Servis yolu beklenen kurulum yoluyla uyuşmuyor.' 'The service path does not match the expected installation path.') }
    if ($service.State -ne 'Stopped') { Stop-Service WriteProtectGuard; (Get-Service WriteProtectGuard).WaitForStatus('Stopped',[TimeSpan]::FromSeconds(30)) }
    # Yeni USB kalkanı servissiz bırakılamaz: ilke kaldırılır, devralınan diskler orijinal sürücüsüne döner.
    $shield = Start-Process -FilePath $exe -ArgumentList '--shield-off' -WindowStyle Hidden -Wait -PassThru
    if ($shield.ExitCode -ne 0) { throw (M 'USB kalkanı kapatılamadı. Servis ve kayıtlar kaldırılmadı.' 'The USB shield could not be turned off. The service and records were not removed.') }
    if (-not $KeepProtection) {
        $restore = Start-Process -FilePath $exe -ArgumentList '--restore' -WindowStyle Hidden -Wait -PassThru
        if ($restore.ExitCode -ne 0) { throw (M 'Eski koruma ayarları geri yüklenemedi. Servis ve kayıtlar kaldırılmadı.' 'The previous protection settings could not be restored. The service and records were not removed.') }
    }
    & "$env:SystemRoot\System32\sc.exe" delete WriteProtectGuard | Out-Null
    if ($LASTEXITCODE -ne 0) { throw (M 'Servis kaydı kaldırılamadı.' 'The service registration could not be removed.') }
    $runPath = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
    $run = Get-RegValue $runPath 'WriteProtect'
    # Kaydın adı bizimdir; içeriği elle değiştirilmiş olsa da (ör. gizli başlatma) geride bırakılmaz.
    if ($null -ne $run) { Remove-ItemProperty -Path $runPath -Name WriteProtect }
    Get-Process WriteProtect -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Stop-Process -Force
    if (-not $KeepProtection) {
        Remove-Item -LiteralPath 'HKLM:\SOFTWARE\WriteProtectGuard\PolicyBackup' -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path 'HKLM:\SOFTWARE\WriteProtectGuard' -Name InstalledVersion -ErrorAction SilentlyContinue
        Remove-ItemProperty -Path 'HKLM:\SOFTWARE\WriteProtectGuard' -Name Language -ErrorAction SilentlyContinue
        foreach ($name in @('ownership.json','ownership.json.new','trusted.json','trusted.json.new')) {
            $stateFile = Join-Path $env:ProgramData ('WriteProtectGuard\' + $name)
            if (Test-Path -LiteralPath $stateFile) { Remove-Item -LiteralPath $stateFile }
        }
    }
    # Delete only the explicit application files in the verified installation folder; retain logs.
    $uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WriteProtect'
    if (Test-Path -LiteralPath $uninstallKey) { Remove-Item -LiteralPath $uninstallKey }
    foreach ($name in @('WriteProtect.exe','Install.ps1','Uninstall.ps1','Verify-Service.ps1','Kur.cmd','Kaldir.cmd','KULLANIM.md','USAGE.md','LICENSE','VALIDATION.md','SHA256SUMS.txt')) {
        $file = [IO.Path]::GetFullPath((Join-Path $target $name))
        if ([IO.Path]::GetDirectoryName($file) -ne $target) { throw (M 'Kurulum klasörü sınırı ihlali.' 'Installation folder boundary violation.') }
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    $link = Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'WriteProtect.lnk'
    if (Test-Path -LiteralPath $link) {
        $shell = New-Object -ComObject WScript.Shell
        if ($shell.CreateShortcut($link).TargetPath -eq $exe) { Remove-Item -LiteralPath $link }
    }
    if (-not $Quiet) {
        Add-Type -AssemblyName System.Windows.Forms
        [Windows.Forms.MessageBox]::Show((M 'WriteProtect kaldırıldı. İşlem günlükleri ProgramData\WriteProtectGuard klasöründe saklandı.' 'WriteProtect was removed. Operation logs were kept in the ProgramData\WriteProtectGuard folder.'),'WriteProtect') | Out-Null
    }
} catch {
    if ($Quiet) { [Console]::Error.WriteLine($_.Exception.Message) }
    else {
        Add-Type -AssemblyName System.Windows.Forms
        [Windows.Forms.MessageBox]::Show($_.Exception.Message,(M 'WriteProtect — Kaldırma tamamlanamadı' 'WriteProtect — Removal could not be completed')) | Out-Null
    }
    exit 1
}
