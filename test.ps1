# Checks the P700 messages without SimHub or pedals.
$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" -nologo "-out:$out\P700Tests.exe" "$PSScriptRoot\tests\P700Tests.cs" "$PSScriptRoot\src\P700Protocol.cs"
if ($LASTEXITCODE) { throw "csc failed ($LASTEXITCODE)" }
& "$out\P700Tests.exe"
if ($LASTEXITCODE) { throw "$LASTEXITCODE test(s) failed" }
