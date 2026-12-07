# Builds "Quest Tracker.html" from the page template and the quest/ending data.
# Run from anywhere: powershell -File page\build.ps1
$here = $PSScriptRoot
$root = Split-Path $here -Parent
$utf8 = New-Object System.Text.UTF8Encoding($false)
$t = [IO.File]::ReadAllText((Join-Path $here 'template.html'), $utf8)
$q = [IO.File]::ReadAllText((Join-Path $here 'quests.json'), $utf8)
$e = [IO.File]::ReadAllText((Join-Path $here 'endings.json'), $utf8)
$null = $q | ConvertFrom-Json   # fail early on bad JSON
$null = $e | ConvertFrom-Json
$q = $q -replace '</', '<\/'
$e = $e -replace '</', '<\/'
$out = $t.Replace('__QUESTS__', $q).Replace('__ENDINGS__', $e)
$dst = Join-Path $root 'Quest Tracker.html'
[IO.File]::WriteAllText($dst, $out, $utf8)
"built $((Get-Item $dst).Length) bytes"