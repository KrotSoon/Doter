param(
 [Parameter(Mandatory=$true)][string]$DependenciesDir,
 [Parameter(Mandatory=$true)][string]$OutDir
)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($DependenciesDir)
$out=[IO.Path]::GetFullPath($OutDir)
$level=Join-Path $root 'leveldb'
$snappy=Join-Path $root 'snappy'
$expected=@{
 $level='99b3c03b3284f5886f9ef9a4ef703d57373e61be'
 $snappy='6af9287fbdb913f0794d0148c6aa43b58e63c8e3'
}
foreach($source in @($level,$snappy)){
 if(!(Test-Path -LiteralPath (Join-Path $source '.git'))){throw "Missing offline dependency checkout: $source. See README."}
 $actual=(& git -C $source rev-parse HEAD).Trim()
 if($LASTEXITCODE -ne 0 -or $actual -ne $expected[$source]){throw 'Wrong pinned storage dependency commit'}
 $dirty=@(& git -C $source status --porcelain --untracked-files=all)
 if($LASTEXITCODE -ne 0 -or $dirty.Count){throw 'Storage dependency checkout is not clean'}
}
$vswhere=Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs=& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(!$vs){throw 'Visual Studio 2022 C++ BuildTools is required.'}
$cmake=Join-Path $vs 'Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe'
if(!(Test-Path -LiteralPath $cmake)){throw 'CMake from Visual Studio BuildTools is required.'}
$env:DOTER_LEVELDB_SOURCE=$level
$env:DOTER_SNAPPY_SOURCE=$snappy
$build=Join-Path $root ('build-'+[Guid]::NewGuid().ToString('N'))
& $cmake -S $PSScriptRoot -B $build -G 'Visual Studio 17 2022' -A x64
if($LASTEXITCODE -ne 0){throw 'Pinned LevelDB configuration failed.'}
$snappyConfig=Join-Path $build 'leveldb-build\include\port\port_config.h'
if(!(Test-Path -LiteralPath $snappyConfig) -or !(Select-String -LiteralPath $snappyConfig -Pattern '^#define HAVE_SNAPPY 1$' -Quiet)){throw 'LevelDB must have Snappy compression support.'}
& $cmake --build $build --config Release --target leveldb --parallel 4
if($LASTEXITCODE -ne 0){throw 'Pinned LevelDB build failed.'}
$dll=Join-Path $build 'leveldb-build\Release\DoterLevelDb.dll'
if(!(Test-Path -LiteralPath $dll -PathType Leaf)){throw 'DoterLevelDb.dll missing.'}
New-Item -ItemType Directory -Force -Path $out | Out-Null
Copy-Item -LiteralPath $dll -Destination $out -Force
Copy-Item -LiteralPath (Join-Path $level 'LICENSE') -Destination (Join-Path $out 'LevelDB-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $snappy 'COPYING') -Destination (Join-Path $out 'Snappy-LICENSE.txt') -Force
Write-Output "Built pinned x64 Google LevelDB 1.23 + Snappy 1.2.2 (BSD licenses included)."
