param([Parameter(Mandatory=$true)][string]$DependenciesDir)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root ('dist\r6-storage-test-'+[Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $out | Out-Null
& (Join-Path $root 'src\OfflineStorage\Build-Storage.ps1') -DependenciesDir $DependenciesDir -OutDir $out
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$cache=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{Join-Path $HOME '.nuget\packages'}
$pkg=Join-Path $cache 'microsoft.web.webview2\1.0.2903.40'
$core=Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.Core.dll'
$forms=Join-Path $pkg 'lib\net462\Microsoft.Web.WebView2.WinForms.dll'
$loader=Join-Path $pkg 'runtimes\win-x64\native\WebView2Loader.dll'
foreach($dependency in @($core,$forms,$loader)){
 $signed=Get-AuthenticodeSignature -LiteralPath $dependency
 if($signed.Status -ne 'Valid' -or $signed.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,'){throw 'Invalid pinned WebView2 dependency.'}
 Copy-Item -LiteralPath $dependency -Destination $out
}
$src=Join-Path $root 'src\Core'
$test=Join-Path $out 'OfflineStorageTests.exe'
$files=@('DiscordOfflineRecord.cs','DiscordLevelDb.cs','DiscordOfflineSetup.cs','DiscordOfflineWindows.cs','DiscordHold.cs') | ForEach-Object {Join-Path $src $_}
& (Join-Path $fx 'csc.exe') /nologo /target:exe /platform:x64 /codepage:65001 "/out:$test" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Runtime.Serialization.dll /r:System.Security.dll "/r:$core" "/r:$forms" @files (Join-Path $PSScriptRoot 'OfflineStorageTests.cs')
if($LASTEXITCODE){throw 'Offline storage fixture compiler failed.'}
# Only the disposable profile under this fresh test output is passed to the test.
& $test (Join-Path $out 'synthetic-only')
if($LASTEXITCODE){throw 'Offline storage fixture failed.'}
Write-Output "Offline storage fixture successful: $out"
