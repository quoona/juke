# Gets juke for Windows and opens it. The same line updates juke later.
& {
    $ErrorActionPreference = 'Stop'
    $ProgressPreference = 'SilentlyContinue'
    $base = Join-Path $env:LOCALAPPDATA 'Programs\juke'
    $app = Join-Path $base 'app'
    if (Get-Process juke -ErrorAction SilentlyContinue) { Write-Host 'juke is open. Close it first, then paste the line again.'; return }
    $new = Join-Path ([IO.Path]::GetTempPath()) ('juke-' + [Guid]::NewGuid())
    New-Item -ItemType Directory $new | Out-Null
    try {
        Write-Host 'Downloading juke, about 30 MB'
        Invoke-WebRequest -UseBasicParsing https://github.com/quoona/juke/releases/latest/download/juke-windows.zip -OutFile (Join-Path $new 'juke-windows.zip')
        Expand-Archive (Join-Path $new 'juke-windows.zip') $new
        New-Item -ItemType Directory -Force $app, (Join-Path $base 'soloist') | Out-Null
        Copy-Item (Join-Path $new 'juke\app\juke.exe') $app -Force
    }
    finally { Remove-Item $new -Recurse -Force }
    # As it is written, so that entries such as %USERPROFILE% stay.
    $key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
    $path = [string]$key.GetValue('Path', '', 'DoNotExpandEnvironmentNames')
    if (($path -split ';') -notcontains $app) {
        $key.SetValue('Path', (@($path.TrimEnd(';'), $app) | Where-Object { $_ }) -join ';', 'ExpandString')
        # Tells Windows that something changed.
        [Environment]::SetEnvironmentVariable('JUKE_NEWS', '1', 'User'); [Environment]::SetEnvironmentVariable('JUKE_NEWS', $null, 'User')
    }
    $key.Close()
    if (($env:Path -split ';') -notcontains $app) { $env:Path += ";$app" }
    Write-Host 'juke is installed. Later, open a new terminal and type: juke'
    if (-not $env:JUKE_QUIET) { & (Join-Path $app 'juke.exe') }
}
