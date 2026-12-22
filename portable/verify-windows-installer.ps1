$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$installer = Join-Path $root 'build/installer-output/PlayDo-Token-Odometer-Setup-win-x64.exe'
$payload = Join-Path $root 'build/installer-payload'
$setupVersion = (Get-Item -LiteralPath $installer).VersionInfo.FileVersionRaw
$appVersion = (Get-Item -LiteralPath (Join-Path $payload 'PlayDoTokenOdometer.exe')).VersionInfo.FileVersionRaw
if (!$appVersion -or $setupVersion -ne $appVersion) {
    throw "Setup version $setupVersion does not match the Windows app version $appVersion"
}
$check = Join-Path $root ('build/installer-check-' + [guid]::NewGuid())
$destination = Join-Path $check 'Installed App'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) "PlayDo's Token Odometer.lnk"
$data = Join-Path $env:LOCALAPPDATA 'PlayDo/TokenOdometer/Desktop'
$sentinel = Join-Path $data ('installer-check-' + [guid]::NewGuid())
New-Item -ItemType Directory -Path $check,$data -Force | Out-Null
Set-Content -LiteralPath $sentinel -Value 'Preserve user data'

$exe = Join-Path $destination 'PlayDoTokenOdometer.exe'
$stale = Join-Path $destination 'removed-in-a-later-version.dll'
$kept = Join-Path $destination 'my-notes.txt'

try {
    foreach ($attempt in 1..2) {
        if ($attempt -eq 2) {
            Set-Content -LiteralPath $stale -Value 'Old program file'
            Set-Content -LiteralPath $kept -Value 'Not part of the app'
            $running = Start-Process -FilePath $exe -ArgumentList ('--tray --data "{0}"' -f (Join-Path $check 'running-data')) -PassThru
            Start-Sleep -Seconds 8
            if ($running.HasExited) { throw 'Installed app did not stay running' }
        }
        $arguments = '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="{0}" /LOG="{1}"' -f $destination,(Join-Path $check "setup-$attempt.log")
        $setup = Start-Process -FilePath $installer -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
        if ($setup.ExitCode -ne 0) { throw "Setup failed ($($setup.ExitCode))" }
    }

    if (!$running.WaitForExit(5000)) { throw 'Update left the old app running' }
    if (Test-Path -LiteralPath $stale) { throw 'Update left an old program file behind' }
    if (!(Test-Path -LiteralPath $kept)) { throw 'Update deleted a file that is not part of the app' }

    foreach ($source in Get-ChildItem -LiteralPath $payload -File -Recurse) {
        $target = Join-Path $destination ([IO.Path]::GetRelativePath($payload, $source.FullName))
        if ((Get-FileHash -LiteralPath $source.FullName).Hash -ne (Get-FileHash -LiteralPath $target).Hash) {
            throw "Installed file differs from release package: $($source.Name)"
        }
    }

    $shell = New-Object -ComObject WScript.Shell
    if (!(Test-Path -LiteralPath $shortcut) -or $shell.CreateShortcut($shortcut).TargetPath -ne $exe) {
        throw 'Missing or incorrect Start menu shortcut'
    }
    & (Join-Path $PSScriptRoot 'verify-desktop.ps1') -Executable $exe

    $uninstaller = Get-Item -LiteralPath (Join-Path $destination 'unins000.exe')
    $remove = Start-Process -FilePath $uninstaller.FullName -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait -WindowStyle Hidden
    if ($remove.ExitCode -ne 0 -or (Test-Path -LiteralPath $exe) -or (Test-Path -LiteralPath $shortcut)) {
        throw 'Uninstall failed to remove the app and shortcut'
    }
    if ((Get-Content -LiteralPath $sentinel -Raw).Trim() -ne 'Preserve user data') {
        throw 'Installer or uninstaller modified user data'
    }
} finally {
    if (Test-Path -LiteralPath $sentinel) { Remove-Item -LiteralPath $sentinel }
}

$hash = (Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant()
[IO.File]::WriteAllText($installer + '.sha256', "$hash  $([IO.Path]::GetFileName($installer))`n")
Write-Output 'PASS install, update over a running app, old file removal, release file parity, Start menu shortcut, native app and uninstall data preservation'
