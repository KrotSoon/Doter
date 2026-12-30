$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root ('dist\r8-settings-fixture-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $out | Out-Null
$core=Join-Path $root 'src\Core'
$exe=Join-Path $out 'SettingsRenderFixture.exe'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$files=@('DictationSettings.cs','DiscordHold.cs','DiscordOfflineRecord.cs','DiscordLevelDb.cs','DiscordOfflineSetup.cs','DiscordOfflineWindows.cs') | ForEach-Object {Join-Path $core $_}
& $csc /nologo /target:exe /platform:x64 /codepage:65001 "/out:$exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Security.dll @files (Join-Path $PSScriptRoot 'SettingsRenderFixture.cs')
if($LASTEXITCODE){throw 'Fixture compiler failed'}
& $exe $out
if($LASTEXITCODE){throw 'Fixture render failed'}
Write-Output "Hidden settings render: $out"
