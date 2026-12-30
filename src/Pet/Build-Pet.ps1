param([Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x x64 C# compiler not found.' }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$out = Join-Path (Resolve-Path -LiteralPath $OutputDirectory) 'DoterPet.exe'
& $compiler /nologo /target:winexe /platform:x64 /codepage:65001 /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll /out:$out (Join-Path $PSScriptRoot 'DoterPet.cs') (Join-Path $PSScriptRoot 'PetSyncRequest.cs') (Join-Path $PSScriptRoot 'PetAssetMutex.cs')
if ($LASTEXITCODE -ne 0) { throw 'Pet compilation failed.' }
$test = Start-Process -FilePath $out -ArgumentList '--selftest' -Wait -PassThru -WindowStyle Hidden
if ($test.ExitCode -ne 0) { throw 'Pet self-test failed.' }
$icon = Join-Path (Resolve-Path -LiteralPath $OutputDirectory) 'Doter.ico'
$export = Start-Process -FilePath $out -ArgumentList @('--export-icon', ('"' + $icon + '"')) -Wait -PassThru -WindowStyle Hidden
if ($export.ExitCode -ne 0 -or !(Test-Path -LiteralPath $icon)) { throw 'Pet icon export failed.' }
Write-Output "Built and tested $out; exported $icon"
