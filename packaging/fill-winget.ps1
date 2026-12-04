param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Repository = "yigitbozyaka/labelwright",
    [string]$OutputDirectory
)

$ErrorActionPreference = "Stop"
$tag = "v$Version"
if (-not $OutputDirectory) {
    $OutputDirectory = Join-Path $PSScriptRoot "winget\out\$Version"
}

$downloadDirectory = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $downloadDirectory | Out-Null
gh release download $tag --repo $Repository --pattern "labelwright-$Version-checksums.txt" --dir $downloadDirectory
if ($LASTEXITCODE -ne 0) { throw "could not download the checksums of $tag" }
$checksums = Get-Content (Join-Path $downloadDirectory "labelwright-$Version-checksums.txt")

function Get-Checksum([string]$archiveName) {
    $line = $checksums | Where-Object { $_ -match "\s\*?$([regex]::Escape($archiveName))$" } | Select-Object -First 1
    if (-not $line) { throw "no checksum for $archiveName" }
    return ($line -split "\s+")[0].ToUpperInvariant()
}

$releaseDate = (gh release view $tag --repo $Repository --json publishedAt --jq ".publishedAt").Substring(0, 10)
$values = @{
    "{{VERSION}}"          = $Version
    "{{RELEASE_DATE}}"     = $releaseDate
    "{{SHA256_WIN_X64}}"   = Get-Checksum "labelwright-$Version-win-x64.zip"
    "{{SHA256_WIN_ARM64}}" = Get-Checksum "labelwright-$Version-win-arm64.zip"
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
foreach ($template in Get-ChildItem (Join-Path $PSScriptRoot "winget") -Filter "*.yaml") {
    $content = Get-Content $template.FullName -Raw -Encoding UTF8
    foreach ($key in $values.Keys) { $content = $content.Replace($key, $values[$key]) }
    [IO.File]::WriteAllText((Join-Path $OutputDirectory $template.Name), $content, (New-Object Text.UTF8Encoding $false))
}

Write-Output $OutputDirectory
