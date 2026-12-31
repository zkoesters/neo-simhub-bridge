# Builds bin\NeoXOverBase.dll with the C# compiler that ships with Windows.
param([string]$SimHub = 'C:\Program Files (x86)\SimHub')
$ErrorActionPreference = 'Stop'
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$out = Join-Path $PSScriptRoot 'bin'
if (-not (Test-Path "$SimHub\SimHub.Plugins.dll")) { throw "SimHub not found in $SimHub" }
New-Item -ItemType Directory -Force $out | Out-Null
$refs = 'BA63Driver','SimHub.Plugins','GameReaderCommon','SimHub.Logging','log4net','HidSharp' | ForEach-Object { "-r:$SimHub\$_.dll" }
$refs += 'PresentationFramework','PresentationCore','WindowsBase' | ForEach-Object { "-r:$fw\WPF\$_.dll" }
$refs += "-r:$fw\System.Xaml.dll"
& "$fw\csc.exe" -nologo -target:library "-out:$out\NeoXOverBase.dll" $refs (Get-ChildItem "$PSScriptRoot\src\*.cs").FullName
if ($LASTEXITCODE) { throw "csc failed ($LASTEXITCODE)" }
"OK: $out\NeoXOverBase.dll"
