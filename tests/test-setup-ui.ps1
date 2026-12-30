$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $root ('dist\setup-ui-test-'+[Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $out | Out-Null
$core=Join-Path $root 'src\Core'
$exe=Join-Path $out 'SetupUiTests.exe'
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc -PathType Leaf)){throw '.NET Framework 4.8 (x64) is required.'}
& $csc /nologo /target:exe /platform:x64 /codepage:65001 "/out:$exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll (Join-Path $core PortableConfig.cs) (Join-Path $PSScriptRoot SetupUiTests.cs)
if($LASTEXITCODE){throw "Setup UI compiler exit $LASTEXITCODE"}
# Only the standalone hidden synthetic fixture runs. The production host is not used.
$stdout=Join-Path $out 'result.txt'
$stderr=Join-Path $out 'stderr.txt'
$p=Start-Process -FilePath $exe -ArgumentList ('"'+$out+'"') -WindowStyle Hidden -Wait -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
Get-Content -LiteralPath $stdout
Get-Content -LiteralPath $stderr
if($p.ExitCode){throw "Setup UI tests exit $($p.ExitCode): $out"}
Write-Output "Setup UI synthetic evidence: $out"
