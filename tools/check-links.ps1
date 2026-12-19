<#
.SYNOPSIS
  Checks Mediafire links without being signed in. Downloads nothing.

.EXAMPLE
  tools\check-links.ps1 -Link https://www.mediafire.com/file/... -Zip 'release\2.1\P-06X Plugin 2.1.zip'
  tools\check-links.ps1 -Description release\2.1\description-new.txt   # every link in the text
#>
[CmdletBinding()]
param(
    [string[]]$Link = @(),
    [string]$Zip,          # every -Link must serve exactly this file
    [string]$Description
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2
# Relative paths start at the repo root: PowerShell 5 can't start in a folder with [ ] in its name.
if ($Zip) { $Zip = [IO.Path]::GetFullPath([IO.Path]::Combine([IO.Path]::GetDirectoryName($PSScriptRoot), $Zip)) }
if ($Description) { $Description = [IO.Path]::GetFullPath([IO.Path]::Combine([IO.Path]::GetDirectoryName($PSScriptRoot), $Description)) }

$sha = if ($Zip) { (Get-FileHash -LiteralPath $Zip -Algorithm SHA256).Hash }
$all = @($Link)
if ($Description) {
    $text = [IO.File]::ReadAllText($Description)
    $all += [regex]::Matches($text, 'https://www\.mediafire\.com/\S+') | ForEach-Object { $_.Value }
}
$all = @($all | Select-Object -Unique)
if (-not $all.Count) { throw 'No links to check.' }

$failed = 0
foreach ($url in $all) {
    $problem = $null
    $answer = "$(& curl.exe -sL --max-time 60 -o NUL -w '%{http_code} %{url_effective}' $url)"
    if ($answer -match 'errno=388') { $problem = 'blocked by Mediafire (copyright)' }
    elseif ($answer -notmatch '^200 ' -or $answer -match 'error\.php') { $problem = "does not open ($answer)" }
    elseif ($sha -and $Link -contains $url) {
        # Mediafire's public API gives the SHA256 of the uploaded file.
        if ($url -notmatch '/file/([a-z0-9]+)') { throw "Not a Mediafire file link: $url" }
        $info = (& curl.exe -s --max-time 60 "https://www.mediafire.com/api/1.5/file/get_info.php?quick_key=$($Matches[1])&response_format=json") -join '' | ConvertFrom-Json
        if ($info.response.result -ne 'Success') { $problem = 'Mediafire gave no file information' }
        elseif ($info.response.file_info.hash -ne $sha) { $problem = 'is a different file than the zip' }
    }
    if ($problem) { $failed++; Write-Host "BAD  $url - $problem" } else { Write-Host "OK   $url" }
}
if ($failed) { Write-Host "$failed of $($all.Count) links are bad."; exit 1 }
