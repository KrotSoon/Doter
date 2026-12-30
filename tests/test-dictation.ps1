$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root ('dist\dictation-test-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $out | Out-Null
$core=Join-Path $root 'src\Core'
$exe=Join-Path $out 'DictationTests.exe'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:exe /platform:x64 /codepage:65001 "/out:$exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Security.dll (Join-Path $core DictationSettings.cs) (Join-Path $core DictationSession.cs) (Join-Path $core VoiceAttempt.cs) (Join-Path $core OfficialCallDecision.cs) (Join-Path $core AnimationIntentQueue.cs) (Join-Path $core DiscordHold.cs) (Join-Path $core DiscordSetup.cs) (Join-Path $core DiscordOfflineRecord.cs) (Join-Path $core DiscordLevelDb.cs) (Join-Path $core DiscordOfflineSetup.cs) (Join-Path $core DiscordOfflineWindows.cs) (Join-Path $PSScriptRoot DictationTests.cs)
if($LASTEXITCODE){throw "Compiler exit $LASTEXITCODE"}
& $exe (Join-Path $out 'dictation.json')
if($LASTEXITCODE){throw "Native tests exit $LASTEXITCODE"}
