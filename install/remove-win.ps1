# Takes juke off Windows, with its sign-in, its settings and the Soloist in its folder.
& {
    $ErrorActionPreference = 'Stop'
    $base = Join-Path $env:LOCALAPPDATA 'Programs\juke'
    $app = Join-Path $base 'app'
    $exe = Join-Path $app 'juke.exe'
    if (Get-Process juke -ErrorAction SilentlyContinue | Where-Object { -not $_.Path -or $_.Path -eq $exe }) { Write-Host 'Close juke first.'; return }
    # By name: another program called juke may keep its things in the same folder.
    foreach ($its in 'app\juke.exe', 'app\new-juke.exe', 'app\*.old', 'app\juke-player.cmd', 'data\settings.json*', 'data\signin.bin*', 'data\open.lock', 'data\soloist', 'soloist') {
        $it = Join-Path $base $its
        if (Test-Path $it) { Remove-Item $it -Recurse -Force }
    }
    foreach ($folder in $app, (Join-Path $base 'data'), $base) {
        if ((Test-Path $folder) -and -not (Get-ChildItem $folder -Force)) { Remove-Item $folder }
    }
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    $path = [string]$key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
    if (($path -split ';') -contains $app) {
        $key.SetValue('Path', (($path -split ';') | Where-Object { $_ -and $_ -ne $app }) -join ';', 'ExpandString')
        [Environment]::SetEnvironmentVariable('JUKE_NEWS', '1', 'User'); [Environment]::SetEnvironmentVariable('JUKE_NEWS', $null, 'User')
    }
    $key.Close()
    Write-Host 'juke is gone.'
}
