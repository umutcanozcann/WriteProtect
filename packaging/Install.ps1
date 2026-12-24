param([switch]$NoTray, [ValidateSet('','tr','en')][string]$Language = '', [switch]$Quiet)
$ErrorActionPreference = 'Stop'
# Dil: parametre -> önceki kurulumda seçilen -> Windows arayüz dili. Servis günlükleri Türkçe kalır.
function Get-RegValue([string]$Path, [string]$Name) { try { (Get-ItemProperty -LiteralPath $Path -Name $Name -ErrorAction Stop).$Name } catch { $null } }
$lang = $Language
if (-not $lang) { $lang = Get-RegValue 'HKLM:\SOFTWARE\WriteProtectGuard' 'Language' }
if ($lang -ne 'tr' -and $lang -ne 'en') { $lang = if ((Get-UICulture).TwoLetterISOLanguageName -eq 'tr') { 'tr' } else { 'en' } }
$Language = $lang
# Kurulum exe'si çıktıyı yönlendirerek okur; Türkçe karakterler bozulmasın.
if ($Quiet) { [Console]::OutputEncoding = New-Object Text.UTF8Encoding($false) }
function M([string]$tr, [string]$en) { if ($Language -eq 'en') { $en } else { $tr } }
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]$identity).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $arguments = '-NoProfile -ExecutionPolicy Bypass -File "{0}" -Language {1}' -f $PSCommandPath, $Language
    if ($NoTray) { $arguments += ' -NoTray' }
    if ($Quiet) { $arguments += ' -Quiet' }
    $child = Start-Process powershell.exe -ArgumentList $arguments -Verb RunAs -WindowStyle Hidden -Wait -PassThru
    exit $child.ExitCode
}
$target = Join-Path $env:ProgramFiles 'WriteProtect'
$data = Join-Path $env:ProgramData 'WriteProtectGuard'
$serviceName = 'WriteProtectGuard'
$dataReady = $false
function Invoke-Sc([string[]]$ScArguments) {
    & "$env:SystemRoot\System32\sc.exe" @ScArguments | Out-Null
    if ($LASTEXITCODE -ne 0) { throw ((M 'sc.exe başarısız: {0} (kod {1})' 'sc.exe failed: {0} (code {1})') -f ($ScArguments -join ' '), $LASTEXITCODE) }
}
try {
    $unsafeBoot = Get-Disk | Where-Object { $_.BusType -eq 'USB' -and ($_.IsBoot -or $_.IsSystem) }
    if ($unsafeBoot) { throw (M 'USB üzerinden çalışan Windows bu sürümde desteklenmiyor.' 'Windows running from USB is not supported by this version.') }
    $existing = Get-CimInstance Win32_Service -Filter "Name='$serviceName'"
    $exe = Join-Path $target 'WriteProtect.exe'
    $binary = '"{0}" --service' -f $exe
    if ($existing -and $existing.PathName -ne $binary) { throw (M 'Aynı adla başka konumdan çalışan servis var; değiştirilmedi.' 'A service with the same name runs from another location; it was not changed.') }
    $hasState = (Test-Path -LiteralPath (Join-Path $data 'ownership.json')) -or (Test-Path -LiteralPath (Join-Path $data 'trusted.json'))
    $installedVersion = Get-RegValue 'HKLM:\SOFTWARE\WriteProtectGuard' 'InstalledVersion'
    if (-not $existing -and $hasState -and -not $installedVersion -and -not (Test-Path -LiteralPath 'HKLM:\SOFTWARE\WriteProtectGuard\PolicyBackup')) {
        throw (M 'Doğrulanamayan eski disk / güvenilir liste kaydı var; kurulum durduruldu.' 'An unverifiable old disk / trusted list record exists; installation stopped.')
    }
    $manifestPath = Join-Path $PSScriptRoot 'SHA256SUMS.txt'
    if (-not (Test-Path -LiteralPath $manifestPath)) { throw (M 'Paket SHA256SUMS.txt dosyası eksik.' 'The package SHA256SUMS.txt file is missing.') }
    $checked = @{}
    foreach ($line in Get-Content -LiteralPath $manifestPath) {
        # -cnotmatch: harf duyarsız karşılaştırma Türkçe bölge ayarında I/ı yüzünden geçerli adları reddeder.
        if ($line -cnotmatch '^([a-fA-F0-9]{64})  ([A-Za-z0-9._-]+)$') { throw (M 'Geçersiz paket manifesti.' 'Invalid package manifest.') }
        $expected = $Matches[1]; $name = $Matches[2]
        if ((Get-FileHash -LiteralPath (Join-Path $PSScriptRoot $name) -Algorithm SHA256).Hash -ne $expected) { throw ((M 'Paket bütünlüğü hatası: {0}' 'Package integrity error: {0}') -f $name) }
        $checked[$name] = $true
    }
    foreach ($name in @('WriteProtect.exe','Install.ps1','Uninstall.ps1','Verify-Service.ps1','Kur.cmd','Kaldir.cmd','KULLANIM.md','USAGE.md','LICENSE')) {
        if (-not $checked.ContainsKey($name)) { throw ((M 'Manifest girdisi eksik: {0}' 'Manifest entry missing: {0}') -f $name) }
    }
    foreach ($folder in @($target,$data)) {
        if ((Test-Path -LiteralPath $folder) -and ((Get-Item -LiteralPath $folder).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw ((M 'Bağlantı/junction klasöre kurulum yapılmaz: {0}' 'Will not install into a link/junction folder: {0}') -f $folder) }
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
        $acl = New-Object Security.AccessControl.DirectorySecurity
        $acl.SetAccessRuleProtection($true,$false)
        foreach ($sid in @('S-1-5-18','S-1-5-32-544')) {
            $rule = New-Object Security.AccessControl.FileSystemAccessRule([Security.Principal.SecurityIdentifier]::new($sid),'FullControl','ContainerInherit,ObjectInherit','None','Allow')
            $acl.AddAccessRule($rule)
        }
        $acl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule([Security.Principal.SecurityIdentifier]::new('S-1-5-32-545'),'ReadAndExecute','ContainerInherit,ObjectInherit','None','Allow')))
        $acl.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
        Set-Acl -LiteralPath $folder -AclObject $acl
        foreach ($item in Get-ChildItem -LiteralPath $folder -Force) {
            if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw ((M 'Uygulama klasöründe bağlantı/junction dosyası var: {0}' 'The application folder contains a link/junction: {0}') -f $item.Name) }
            if (-not $item.PSIsContainer) {
                $fileAcl = New-Object Security.AccessControl.FileSecurity
                $fileAcl.SetAccessRuleProtection($false,$false)
                $fileAcl.SetOwner([Security.Principal.SecurityIdentifier]::new('S-1-5-32-544'))
                Set-Acl -LiteralPath $item.FullName -AclObject $fileAcl
            }
        }
    }
    $dataReady = $true
    if ($existing -and $existing.State -ne 'Stopped') { Stop-Service $serviceName; (Get-Service $serviceName).WaitForStatus('Stopped',[TimeSpan]::FromSeconds(30)) }
    foreach ($running in @(Get-Process WriteProtect -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })) {
        Stop-Process -Id $running.Id -Force -ErrorAction SilentlyContinue
        if (-not $running.WaitForExit(10000)) { throw (M 'Eski WriteProtect süreci kapanmadı; güncelleme durduruldu.' 'The old WriteProtect process did not exit; update stopped.') }
    }
    foreach ($name in @('WriteProtect.exe','Install.ps1','Uninstall.ps1','Verify-Service.ps1','Kur.cmd','Kaldir.cmd','KULLANIM.md','USAGE.md','LICENSE','VALIDATION.md','SHA256SUMS.txt')) {
        $source = Join-Path $PSScriptRoot $name
        $dest = Join-Path $target $name
        if ([IO.Path]::GetFullPath($source) -ne [IO.Path]::GetFullPath($dest)) {
            for ($attempt=0; $attempt -lt 12; $attempt++) {
                try { Copy-Item -LiteralPath $source -Destination $dest -Force; break }
                catch { if ($attempt -eq 11) { throw }; Start-Sleep -Milliseconds 500 }
            }
        }
    }
    if (-not (Test-Path -LiteralPath 'HKLM:\SOFTWARE\WriteProtectGuard')) { New-Item -Path 'HKLM:\SOFTWARE\WriteProtectGuard' | Out-Null }
    New-ItemProperty -Path 'HKLM:\SOFTWARE\WriteProtectGuard' -Name InstalledVersion -Value '3.0.1' -PropertyType String -Force | Out-Null
    New-ItemProperty -Path 'HKLM:\SOFTWARE\WriteProtectGuard' -Name Language -Value $Language -PropertyType String -Force | Out-Null
    if (-not $existing) {
        New-Service -Name $serviceName -BinaryPathName $binary -DisplayName 'WriteProtect USB Yazma Koruması' -StartupType Automatic -Description 'Sürücü bazında USB yazma koruması; güvenilir sürücüler açılışta yazılabilir.' | Out-Null
    } else { Set-Service $serviceName -StartupType Automatic }
    Invoke-Sc @('failure',$serviceName,'reset=','86400','actions=','restart/5000/restart/5000/restart/10000')
    Invoke-Sc @('failureflag',$serviceName,'1')
    $runPath = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run'
    New-ItemProperty -Path $runPath -Name 'WriteProtect' -Value ('"{0}" --tray' -f $exe) -PropertyType String -Force | Out-Null
    Start-Service $serviceName
    (Get-Service $serviceName).WaitForStatus('Running',[TimeSpan]::FromSeconds(20))
    # Windows "Uygulamalar" listesinde görünür ve oradan kaldırılır.
    $uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\WriteProtect'
    if (-not (Test-Path -LiteralPath $uninstallKey)) { New-Item -Path $uninstallKey | Out-Null }
    $uninstallCommand = '"{0}\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "{1}"' -f $env:SystemRoot, (Join-Path $target 'Uninstall.ps1')
    $sizeKb = [int]((Get-ChildItem -LiteralPath $target -File | Measure-Object Length -Sum).Sum / 1KB)
    foreach ($entry in @(@('DisplayName','WriteProtect','String'), @('DisplayVersion','3.0.1','String'), @('DisplayIcon',$exe,'String'), @('InstallLocation',$target,'String'),
                         @('UninstallString',$uninstallCommand,'String'), @('NoModify',1,'DWord'), @('NoRepair',1,'DWord'), @('EstimatedSize',$sizeKb,'DWord'))) {
        New-ItemProperty -Path $uninstallKey -Name $entry[0] -Value $entry[1] -PropertyType $entry[2] -Force | Out-Null
    }
    $shell = New-Object -ComObject WScript.Shell
    $shortcut = $shell.CreateShortcut((Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'WriteProtect.lnk'))
    $shortcut.TargetPath = $exe; $shortcut.WorkingDirectory = $target; $shortcut.IconLocation = "$exe,0"; $shortcut.Save()
    # Simge önbelleği eski (simgesiz) görünümü tutmasın; başarısız olursa kurulum etkilenmez.
    try { & "$env:SystemRoot\System32\ie4uinit.exe" -show } catch { }
    @{ success=$true; installedUtc=[DateTime]::UtcNow.ToString('o'); target=$target; service=(Get-Service $serviceName).Status.ToString() } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'install-result.json') -Encoding UTF8
    if (-not $NoTray) { Start-Process -FilePath $exe -WorkingDirectory $target -WindowStyle Hidden }
    Write-Output (M 'WriteProtect kuruldu. Yeni bağlantılar korumalı; güvenilir sürücüler yazılabilir.' 'WriteProtect installed. New connections are protected; trusted drives are writable.')
} catch {
    $message = $_.Exception.Message
    if ($existing -and (Test-Path -LiteralPath $exe)) {
        try { if ((Get-Service $serviceName).Status -eq 'Stopped') { Start-Service $serviceName } } catch { $message += (M ' Servis tekrar başlatılamadı: ' ' The service could not be restarted: ') + $_.Exception.Message }
    }
    if ($dataReady) { @{ success=$false; error=$message } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $data 'install-result.json') -Encoding UTF8 }
    if ($Quiet) { [Console]::Error.WriteLine($message) }
    else {
        Add-Type -AssemblyName System.Windows.Forms
        [Windows.Forms.MessageBox]::Show($message,(M 'WriteProtect — Kurulum tamamlanamadı' 'WriteProtect — Installation could not be completed')) | Out-Null
    }
    exit 1
}
