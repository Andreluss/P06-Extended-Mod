<#
.SYNOPSIS
  Prepares the new YouTube description for a release and shows it as a diff. Never changes YouTube.

.DESCRIPTION
  Reads the live description from the public video page, swaps only the plugin download
  section for release\<Version>\youtube-draft.txt, and writes description-old.txt,
  description-new.txt and description.diff next to it.

  The printed checksum is c = (c * 31 + UTF-16 code unit) mod 2147483647, so the text in the
  YouTube Studio editor can be compared with the files without copying it.

.EXAMPLE
  tools\youtube-description.ps1 2.1                      # preview, with a placeholder for the link
  tools\youtube-description.ps1 2.1 -Link https://...    # final text
  tools\youtube-description.ps1 2.1 -Verify              # after saving: is the live text the new text?
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)][string]$Version,
    [ValidatePattern('^https://www\.mediafire\.com/file/')][string]$Link,
    [switch]$Verify,
    [string]$VideoId = 'bUYLfmtYh9E'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2
$utf8 = New-Object Text.UTF8Encoding $false
$dir = Join-Path ([IO.Path]::GetDirectoryName($PSScriptRoot)) "release\$Version"
$oldFile = Join-Path $dir 'description-old.txt'
$newFile = Join-Path $dir 'description-new.txt'
$sectionStart = '=== Downloads (Plugin Version'
$placeholder = '[PASTE MEDIAFIRE LINK]'

function Get-Checksum([string]$text) {
    [int64]$c = 0
    foreach ($ch in $text.ToCharArray()) { $c = ($c * 31 + [int]$ch) % 2147483647 }
    "$($text.Length) chars, checksum $c"
}

function Get-LiveDescription {
    $page = [IO.Path]::GetTempFileName()
    try {
        & curl.exe -sSfL --max-time 60 -H 'Accept-Language: en' -o $page "https://www.youtube.com/watch?v=$VideoId"
        if ($LASTEXITCODE -ne 0) { throw 'Could not load the video page.' }
        $html = [IO.File]::ReadAllText($page, $utf8)
    } finally { [IO.File]::Delete($page) }

    $marker = '"attributedDescription":{"content"'
    $at = $html.IndexOf($marker)
    if ($at -lt 0) { throw 'The video page has no description in the expected format; YouTube may have changed it.' }
    $start = $at + '"attributedDescription":'.Length
    $depth = 0; $inString = $false; $i = $start
    for (; $i -lt $html.Length; $i++) {
        $ch = $html[$i]
        if ($inString) {
            if ($ch -eq '\') { $i++ } elseif ($ch -eq '"') { $inString = $false }
        } elseif ($ch -eq '"') { $inString = $true }
        elseif ($ch -eq '{') { $depth++ }
        elseif ($ch -eq '}') { $depth--; if ($depth -eq 0) { break } }
    }
    $data = $html.Substring($start, $i - $start + 1) | ConvertFrom-Json

    # The page shortens link texts; the full address is in each link's redirect URL.
    $text = $data.content
    $runs = if ($data.PSObject.Properties['commandRuns']) { @($data.commandRuns) } else { @() }
    foreach ($run in ($runs | Sort-Object startIndex -Descending)) {
        $shown = $text.Substring($run.startIndex, $run.length)
        if ($shown -notmatch '^https?://') { continue }
        $url = $run.onTap.innertubeCommand.urlEndpoint.url
        if ($url -match '[?&]q=([^&]+)') { $url = [uri]::UnescapeDataString($Matches[1]) }
        $text = $text.Remove($run.startIndex, $run.length).Insert($run.startIndex, $url)
    }
    $text
}

$live = Get-LiveDescription

if ($Verify) {
    $want = [IO.File]::ReadAllText($newFile, $utf8)
    if ($live -cne $want) { throw "The live description is not description-new.txt yet (live: $(Get-Checksum $live); wanted: $(Get-Checksum $want)). YouTube can take a few minutes to update." }
    Write-Host 'The live description is exactly description-new.txt.'
    return
}

$section = ([IO.File]::ReadAllText((Join-Path $dir 'youtube-draft.txt'), $utf8) -replace "`r", '').TrimEnd()
if (-not $section.StartsWith($sectionStart)) { throw "youtube-draft.txt must start with '$sectionStart'." }
if ($Link) {
    if (-not $section.Contains($placeholder)) { throw "youtube-draft.txt has no $placeholder to replace." }
    $section = $section.Replace($placeholder, $Link)
}

$from = $live.IndexOf($sectionStart)
if ($from -lt 0 -or $live.IndexOf($sectionStart, $from + 1) -ge 0) { throw 'Expected exactly one plugin download section in the live description.' }
$next = $live.IndexOf("`n=== Downloads", $from)
if ($next -lt 0) { throw 'No other download section after the plugin section; not sure where it ends.' }
$oldSection = $live.Substring($from, $next - $from).TrimEnd()
$new = $live.Substring(0, $from) + $section + $live.Substring($from + $oldSection.Length)

if ($new.Length -gt 5000) { throw "The new description has $($new.Length) characters; YouTube allows 5000. Shorten youtube-draft.txt." }
if ($new -match '[<>]') { throw 'YouTube does not accept angle brackets in a description.' }

[IO.File]::WriteAllText($oldFile, $live, $utf8)
[IO.File]::WriteAllText($newFile, $new, $utf8)
[Console]::OutputEncoding = $utf8
Push-Location -LiteralPath $dir
try { $diff = & git -c core.safecrlf=false diff --no-index -U2 -- description-old.txt description-new.txt } finally { Pop-Location }
[IO.File]::WriteAllLines((Join-Path $dir 'description.diff'), [string[]]@($diff), $utf8)
$diff

Write-Host ''
Write-Host "Old: $(Get-Checksum $live)"
Write-Host "New: $(Get-Checksum $new)"
Write-Host "Replace characters $from to $($from + $oldSection.Length) of the old text with the new section."
if (-not $Link) { Write-Host 'Preview only: pass -Link after the upload.' }
