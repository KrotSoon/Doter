param([Parameter(Mandatory=$true)][string]$OutDir)
$ErrorActionPreference='Stop'
$src=$PSScriptRoot
$out=[IO.Path]::GetFullPath($OutDir)
$active=[IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'DoterLauncher'))
if($out.StartsWith($active,[StringComparison]::OrdinalIgnoreCase)){throw 'Refusing to overwrite previous installation.'}
New-Item -ItemType Directory -Force -Path $out | Out-Null
$version='1.0.2903.40'
$cache=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget\packages'}
$pkg=Join-Path $cache "microsoft.web.webview2\$version"
if(!(Test-Path -LiteralPath (Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.Core.dll'))){throw 'Install the pinned Microsoft.Web.WebView2 1.0.2903.40 package with the official NuGet client before running this offline build.'}
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fx 'csc.exe';if(!(Test-Path -LiteralPath $csc)){throw '.NET Framework 4.8 (x64) is required.'}
$core=Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$forms=Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$loader=Join-Path $pkg 'runtimes\win-x64\native\WebView2Loader.dll'
foreach($path in @($core,$forms,$loader)){
 if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw 'Missing pinned WebView2 dependency.'}
 $signed=Get-AuthenticodeSignature -LiteralPath $path
 if($signed.Status -ne 'Valid' -or $signed.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,'){throw 'WebView2 dependency signature not valid Microsoft Corporation.'}
}
$refs=@('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Runtime.Serialization.dll','/r:System.Security.dll',('/r:'+(Join-Path $fx 'WPF\UIAutomationClient.dll')),('/r:'+(Join-Path $fx 'WPF\UIAutomationTypes.dll')),('/r:'+(Join-Path $fx 'WPF\WindowsBase.dll')),"/r:$core","/r:$forms")
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 ("/out:"+(Join-Path $out 'DoterNative.exe')) @refs (Join-Path $src 'DoterNative.cs') (Join-Path (Split-Path $src -Parent) 'Pet\\PetSyncRequest.cs') (Join-Path (Split-Path $src -Parent) 'Pet/PetAssetMutex.cs') (Join-Path $src 'PortableConfig.cs') (Join-Path $src 'ThemePalette.cs') (Join-Path $src 'UsageRefresh.cs') (Join-Path $src 'DictationSession.cs') (Join-Path $src 'VoiceAttempt.cs') (Join-Path $src 'OfficialCallDecision.cs') (Join-Path $src 'OfficialCallPreflight.cs') (Join-Path $src 'AnimationIntentQueue.cs') (Join-Path $src 'DictationSettings.cs') (Join-Path $src 'DiscordHold.cs') (Join-Path $src 'DictationHost.cs') (Join-Path $src 'DiscordSetup.cs') (Join-Path $src 'DiscordSetupUia.cs') (Join-Path $src 'DiscordOfflineRecord.cs') (Join-Path $src 'DiscordLevelDb.cs') (Join-Path $src 'DiscordOfflineSetup.cs') (Join-Path $src 'DiscordOfflineWindows.cs')
if($LASTEXITCODE -ne 0){throw "Host compiler exit $LASTEXITCODE"}
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 ("/out:"+(Join-Path $out 'DoterBannerGuard.exe')) /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll (Join-Path $src 'DoterBannerGuard.cs') (Join-Path $src 'PortableConfig.cs')
if($LASTEXITCODE -ne 0){throw "Guard compiler exit $LASTEXITCODE"}
foreach($path in @($core,$forms,$loader)){Copy-Item -LiteralPath $path -Destination $out -Force}
foreach($name in @('LICENSE.txt','NOTICE.txt')){Copy-Item -LiteralPath (Join-Path $pkg $name) -Destination (Join-Path $out "WebView2-$name") -Force}
foreach($name in @('dictation.js','pet-sync.js','watch.js','theme.js','usage-widget.js','voice-context-v24.js','voice-start-v22.js','voice-end-v23.js','voice-probe.js','activity.js','activity-context.js')){Copy-Item -LiteralPath (Join-Path $src $name) -Destination $out -Force}
$test=Start-Process -FilePath (Join-Path $out 'DoterNative.exe') -ArgumentList '--selftest' -PassThru -Wait -WindowStyle Hidden
if($test.ExitCode -ne 0){throw "Route selftest exit $($test.ExitCode)"}
$manifest=@('DoterNative.exe','DoterBannerGuard.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','WebView2-LICENSE.txt','WebView2-NOTICE.txt','dictation.js','pet-sync.js','watch.js','theme.js','usage-widget.js','voice-context-v24.js','voice-start-v22.js','voice-end-v23.js','voice-probe.js','activity.js','activity-context.js')
# Offline restart setup is intentionally optional for developer builds.
if($env:DOTER_STORAGE_DEPS){
 & (Join-Path (Split-Path $src -Parent) 'OfflineStorage\Build-Storage.ps1') -DependenciesDir $env:DOTER_STORAGE_DEPS -OutDir $out
 $manifest+=@('DoterLevelDb.dll','LevelDB-LICENSE.txt','Snappy-LICENSE.txt')
}else{Write-Output 'Optional offline Discord setup disabled; set DOTER_STORAGE_DEPS to verified LevelDB/Snappy checkout directory to include it.'}
$manifest | Set-Content -LiteralPath (Join-Path $out 'payload-files.txt') -Encoding UTF8
Write-Output "Built x64 host/guard; route selftest passed. WebView2 $version (Microsoft redistribution notices included)."
