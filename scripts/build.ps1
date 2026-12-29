param()
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
# Unique build output; never overwrite a previous installation or build.
New-Item -ItemType Directory -Force -Path (Join-Path $root 'dist') | Out-Null
$build = Join-Path $root ('dist\build-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
New-Item -ItemType Directory -Path $build | Out-Null
$coreStage = Join-Path $build 'core'
$petStage = Join-Path $build 'pet'
$payload = Join-Path $build 'DoterPortable'
$native = Join-Path $payload 'Native'
$pet = Join-Path $native 'Pet'
New-Item -ItemType Directory -Force -Path $coreStage,$petStage,$Native,$pet | Out-Null

# Official pinned WebView2 must already be restored with the NuGet client. No downloads here.
& (Join-Path $root 'src\Core\Build-Core.ps1') -OutDir $coreStage
& (Join-Path $root 'src\Pet\Build-Pet.ps1') -OutputDirectory $petStage
$manifest = Join-Path $coreStage 'payload-files.txt'
if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { throw 'Core output manifest is missing.' }
$names = @(Get-Content -LiteralPath $manifest | Where-Object { $_ -ne '' })
if (!$names.Count) { throw 'Empty core manifest.' }
$seen = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach($name in $names){
    if ($name -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,100}\.(exe|dll|js|txt)$' -or !$seen.Add($name)) { throw "Unexpected core payload name: $name" }
    $source = Join-Path $coreStage $name
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing core payload: $name" }
    Copy-Item -LiteralPath $source -Destination (Join-Path $native $name)
}
if (!(Test-Path -LiteralPath (Join-Path $native 'DoterNative.exe'))) { throw 'Core host missing.' }
foreach($name in @('DoterPet.exe','Doter.ico')){
    $source=Join-Path $petStage $name
    if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "Missing pet payload: $name" }
    Copy-Item -LiteralPath $source -Destination (Join-Path $pet $name)
}
Copy-Item -LiteralPath (Join-Path $pet 'Doter.ico') -Destination (Join-Path $native 'Doter.ico')
Copy-Item -LiteralPath (Join-Path $pet 'Doter.ico') -Destination (Join-Path $build 'Doter.ico')
# Compile the original tiny Win32 launcher using installed MSVC. No network.
$vswhere = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio Build Tools with Desktop development with C++ is required.' }
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw 'MSVC x64 compiler not found.' }
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
$lsrc = Join-Path $root 'src\Installer\DoterLauncher.c'
$lrc = Join-Path $root 'src\Installer\DoterLauncher.rc'
$res = Join-Path $build 'launcher.res';$obj=Join-Path $build 'launcher.obj'
$launcher = Join-Path $payload 'DoterLauncher.exe'
$compile = 'call "'+$vcvars+'" && cd /d "'+$build+'" && rc /nologo /fo "'+$res+'" "'+$lrc+'" && cl /nologo /O2 /MT /DUNICODE /D_UNICODE "'+$lsrc+'" "'+$res+'" /Fo"'+$obj+'" /Fe"'+$launcher+'" /link /SUBSYSTEM:WINDOWS /ENTRY:wWinMainCRTStartup user32.lib'
& $env:ComSpec /d /c $compile
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $launcher)){throw 'Launcher compiler failed.'}
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination (Join-Path $payload 'README.md')
Copy-Item -LiteralPath (Join-Path $root 'SECURITY.md') -Destination (Join-Path $payload 'SECURITY.md')
Copy-Item -LiteralPath (Join-Path $root 'src\Pet\README.md') -Destination (Join-Path $payload 'PET.md')
# SHA-256 manifest covers everything in the explicit staging payload.
$files=Get-ChildItem -LiteralPath $payload -Recurse -File | Sort-Object FullName
$lines=@($files | ForEach-Object {
    if($_.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Reparse-point payload not allowed.'}
    $r=$_.FullName.Substring($payload.Length+1).Replace('\','/')
    (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$r
})
$lines | Set-Content -LiteralPath (Join-Path $payload 'payload.sha256') -Encoding ASCII
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=Join-Path $build 'DoterPortable-x64.zip'
[IO.Compression.ZipFile]::CreateFromDirectory($payload,$archive)
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$setup=Join-Path $build 'DoterSetup-x64.exe'
$icon=Join-Path $build 'Doter.ico'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.CSharp.dll "/win32icon:$icon" "/resource:$archive,DoterPayload.zip" "/out:$setup" (Join-Path $root 'src\Installer\DoterSetup.cs')
if($LASTEXITCODE -ne 0){throw 'Installer compiler failed.'}
# Isolated test of installer extraction, integrity verification and update preservation. No login or app launch.
$test=Start-Process -FilePath $setup -ArgumentList '--selftest' -WindowStyle Hidden -Wait -PassThru
if($test.ExitCode -ne 0){throw "Installer selftest failed: $($test.ExitCode)"}
@($archive,$setup) | ForEach-Object{
    (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_)
} | Set-Content -LiteralPath (Join-Path $build 'SHA256SUMS.txt') -Encoding ASCII
Write-Output "Build and installer selftest successful: $build"
