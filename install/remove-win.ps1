# Takes juke off Windows, with its sign-in, its settings and the Soloist in its folder.
& {
    $ErrorActionPreference = 'Stop'
    $base = Join-Path $env:LOCALAPPDATA 'Programs\juke'
    $app = Join-Path $base 'app'
    if (Get-Process juke -ErrorAction SilentlyContinue) { Write-Host 'Close juke first.'; return }
    if (Test-Path $base) { Remove-Item $base -Recurse -Force }
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    $path = [string]$key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
    if (($path -split ';') -contains $app) {
        $key.SetValue('Path', (($path -split ';') | Where-Object { $_ -and $_ -ne $app }) -join ';', 'ExpandString')
        [Environment]::SetEnvironmentVariable('JUKE_NEWS', '1', 'User'); [Environment]::SetEnvironmentVariable('JUKE_NEWS', $null, 'User')
    }
    $key.Close()
    Write-Host 'juke is gone.'
}
