# Runs the sync file the way a person would, against a temporary folder in place of the I: drive.
$ErrorActionPreference = 'Stop'
$folder = Join-Path $env:RUNNER_TEMP 'sync test\COMFORT PLUMBING'
$text = [IO.File]::ReadAllText("$PSScriptRoot\..\Sync\COMFORT PLUMBING SYNC.bat")
$text = $text -replace '(?m)^set "DEST=[^\r\n]*', "set `"DEST=$folder`""
$bat = Join-Path $env:RUNNER_TEMP 'sync.bat'
[IO.File]::WriteAllText($bat, $text)
# One choice per run: a blank line afterward closes the menu.
$output = '3', '1', '1', '3' | ForEach-Object { $_ | & $bat } | Out-String
Write-Host $output
if ($output -notmatch 'Choose 1 first' -or $output -notmatch 'files are now in this folder' -or $output -notmatch 'has the latest from GitHub') { throw 'A menu choice did not finish.' }
if (-not (Test-Path "$folder\INSTALL COMFORT PLUMBING.bat")) { throw 'The files were not pulled.' }
exit 0
