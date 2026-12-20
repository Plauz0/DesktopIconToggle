$ErrorActionPreference = "Stop"
$dir = $PSScriptRoot

# 1. Generate icons if missing
$icoPath = Join-Path $dir "app.ico"
$pausedIcoPath = Join-Path $dir "app_paused.ico"
if ((-not (Test-Path $icoPath)) -or (-not (Test-Path $pausedIcoPath))) {
    & (Join-Path $dir "make_icon.ps1")
}

# 2. Find .NET Framework C# compiler
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$srcPath = Join-Path $dir "Program.cs"
$outExe = Join-Path $dir "DesktopIconToggle.exe"

& $csc `
    /nologo `
    /noconfig `
    /codepage:65001 `
    /target:winexe `
    /platform:x64 `
    /optimize+ `
    /debug- `
    /win32icon:$icoPath `
    /resource:"$pausedIcoPath,paused.ico" `
    /out:$outExe `
    $srcPath

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

$info = Get-Item $outExe
Write-Output "Built $($info.FullName) ($($info.Length) bytes)"
