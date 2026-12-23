$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$iscc) { throw 'Install Inno Setup 6 first.' }
New-Item -ItemType Directory -Force dist | Out-Null
& $compiler /nologo /optimize+ /platform:x64 /target:winexe /out:dist\ShiftTile.exe ShiftTile.cs
if ($LASTEXITCODE) { throw 'ShiftTile compilation failed.' }
& $iscc /Qp ShiftTile.iss
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }
