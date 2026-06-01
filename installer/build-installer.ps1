param(
    [string]$Configuration = "Release",
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"

$Root = Resolve-Path (Join-Path $PSScriptRoot "..")
$Project = Join-Path $Root "src\NdiColorTrigger\NdiColorTrigger.csproj"
$PublishDir = Join-Path $Root "artifacts\publish\NdiColorTrigger"
$InstallerOut = Join-Path $Root "artifacts\installer"
$IssFile = Join-Path $PSScriptRoot "NdiColorTrigger.iss"

New-Item -ItemType Directory -Force -Path $PublishDir, $InstallerOut | Out-Null

if (-not $SkipPublish) {
    dotnet publish $Project `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        /p:PublishSingleFile=false `
        /p:PublishReadyToRun=true `
        -o $PublishDir
}

$Iscc = (Get-Command "ISCC.exe" -ErrorAction SilentlyContinue).Source
if (-not $Iscc) {
    $Candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
    )

    $Iscc = $Candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

if (-not $Iscc) {
    throw "Inno Setup 6 compiler (ISCC.exe) was not found. Install Inno Setup 6, then rerun this script."
}

& $Iscc "/DPublishDir=$PublishDir" "/DOutputDir=$InstallerOut" $IssFile

Write-Host "Installer output: $InstallerOut"
