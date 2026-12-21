<#
.SYNOPSIS
  Builds the plugin and prepares a release: zip, draft changelog, draft YouTube text.

.DESCRIPTION
  Everything is written to release\<Version>\. Nothing is uploaded, tagged or pushed.
  The install PDF and the data files come from the previous release package, because
  the copies in the game folder may have been edited while testing.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\release.ps1 2.1
#>
[CmdletBinding()]
param(
    # Version to release, e.g. 2.1 or 2.2beta. Written into the source if it differs.
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidatePattern('^\d+\.\d+[0-9A-Za-z.\-]*$')]
    [string]$Version,

    # Previous release, as a folder or a zip. Default: P06LastPackage in Directory.Build.props.user.
    [string]$LastPackage,

    # Git ref of the last release. Default: the newest v* tag, or the 2.0beta commit if there is none.
    [string]$Since,

    # Overwrite the two drafts if they already exist (the zip is always rebuilt).
    [switch]$Force,

    # The bonus levels mod (P06XLevels.dll and the level folders). Default: P06LevelsDir in
    # Directory.Build.props.user, or a P06X-levels folder next to one of the repo's parents.
    [string]$LevelsDir,

    # Music that may be shared (NCS), packaged as custom_music.ogg. Default: P06MusicFile.
    [string]$Music
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# The repo path may contain [ ], so use -LiteralPath or .NET calls for every path.
$repo = [IO.Path]::GetDirectoryName($PSScriptRoot)
$copyDir = 'copy my contents into the game folder'
$pdfName = 'How to Install P-06X Plugin.pdf'
$firstReleaseCommit = '435fb26'   # 2.0beta, released before the repo had tags

# The only data files that are ever packaged. If the mod needs a new one, add it here;
# it is taken from the game folder when the last package doesn't have it.
$dataFiles = @(
    'custom_music.ogg', 'custom_music_2.ogg', 'land_concrete.ogg', 'next_area.txt',
    'Particle.png', 'ring.ogg', 'stomp_land.ogg'
)
# Not used by the code, so it is left out when the last package doesn't have it.
$optionalFiles = @('custom_music_2.ogg')

function Invoke-Git {
    $out = & git -C $repo @args
    if ($LASTEXITCODE -ne 0) { throw "git $($args -join ' ') failed" }
    $out
}

function Get-UserProperty([string]$name) {
    $file = Join-Path $repo 'Directory.Build.props.user'
    if (-not [IO.File]::Exists($file)) { return $null }
    $node = ([xml][IO.File]::ReadAllText($file)).SelectSingleNode("//*[local-name()='$name']")
    if ($node) { $node.InnerText.Trim() }
}

function Get-RelativeFiles([string]$root) {
    $root = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
    [IO.Directory]::GetFiles($root, '*', 'AllDirectories') | ForEach-Object { $_.Substring($root.Length) }
}

# Replaces the version captured by the pattern, keeping the file's BOM and line endings.
function Set-SourceVersion([string]$file, [string]$pattern) {
    $path = Join-Path $repo $file
    $text = [IO.File]::ReadAllText($path)
    $m = [regex]::Match($text, $pattern)
    if (-not $m.Success) { throw "Could not find the version in $file" }
    $g = $m.Groups[1]
    if ($g.Value -eq $Version) { return }
    $text = $text.Substring(0, $g.Index) + $Version + $text.Substring($g.Index + $g.Length)
    [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $true))
    Write-Host "Version in ${file}: $($g.Value) -> $Version (commit this change)"
}

function Write-Draft([string]$path, [string[]]$lines) {
    if ([IO.File]::Exists($path) -and -not $Force) {
        Write-Warning "Kept the existing $([IO.Path]::GetFileName($path)); use -Force to regenerate it."
        return
    }
    [IO.File]::WriteAllLines($path, $lines, (New-Object Text.UTF8Encoding $false))
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ('p06x-release-' + [guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($temp)
try {
    # --- Last package -------------------------------------------------------
    if (-not $LastPackage) { $LastPackage = Get-UserProperty 'P06LastPackage' }
    if (-not $LastPackage) { throw 'Pass -LastPackage, or set P06LastPackage in Directory.Build.props.user.' }
    # Relative paths start at the repo root: PowerShell 5 can't start in a folder with [ ] in its name.
    $base = [IO.Path]::GetFullPath([IO.Path]::Combine($repo, $LastPackage))
    if (-not (Test-Path -LiteralPath $base)) { throw "Last package not found: $base" }
    if ([IO.File]::Exists($base)) {
        $unzipped = Join-Path $temp 'last'
        [IO.Compression.ZipFile]::ExtractToDirectory($base, $unzipped)
        $base = $unzipped
    }
    if (-not [IO.File]::Exists((Join-Path $base $pdfName))) {
        # A release zip has one top folder around everything.
        $inner = @([IO.Directory]::GetDirectories($base))
        if ($inner.Count -eq 1) { $base = $inner[0] }
    }
    if (-not [IO.File]::Exists((Join-Path $base $pdfName))) { throw "'$pdfName' not found in $LastPackage" }

    # --- Git state ----------------------------------------------------------
    [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
    if (-not $Since) {
        $Since = Invoke-Git tag --list 'v*' --merged HEAD --sort=-creatordate |
            Where-Object { $_ -ne "v$Version" } | Select-Object -First 1
        if (-not $Since) { $Since = $firstReleaseCommit }
    }
    [void](Invoke-Git rev-parse --verify --quiet "$Since^{commit}")
    $dirty = @(Invoke-Git status --porcelain)
    if ($dirty.Count) {
        Write-Warning "Uncommitted changes will be in the build but not in the changelog:`n$($dirty -join "`n")"
    }

    # --- Build --------------------------------------------------------------
    Set-SourceVersion 'P06Extended\XCommon.cs' 'string Version = "([^"]*)"'
    Set-SourceVersion 'P06Extended\Properties\AssemblyInfo.cs' 'MelonInfo\(typeof\(P06X\.Main\), "[^"]*", "([^"]*)"'

    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not [IO.File]::Exists($vswhere)) { throw 'Visual Studio or the Build Tools are not installed (no vswhere.exe).' }
    $msbuild = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' |
        Select-Object -First 1
    if (-not $msbuild) { throw 'MSBuild not found.' }

    # Empty build events: don't close the running game or copy the DLL into it.
    # No debug info: the DLL would otherwise contain the full path of the .pdb on this PC.
    & $msbuild (Join-Path $repo 'P06X.sln') -t:Rebuild -p:Configuration=Release -p:PreBuildEvent= -p:PostBuildEvent= `
        -p:DebugType=none -p:DebugSymbols=false -nologo -v:minimal -clp:ErrorsOnly | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

    $dll = Join-Path $repo 'P06Extended\bin\Release\P06Extended.dll'
    $bytes = [IO.File]::ReadAllBytes($dll)
    $latin = [Text.Encoding]::GetEncoding(28591).GetString($bytes)
    # C# string literals are UTF-16 in the DLL, so each character is followed by a zero byte.
    $wide = { param($s) -join ($s.ToCharArray() | ForEach-Object { "$_`0" }) }
    if (-not $latin.Contains((& $wide $Version))) { throw "The built DLL does not contain version $Version." }
    foreach ($private in @($repo, $env:USERPROFILE)) {
        if ($latin.Contains($private) -or $latin.Contains((& $wide $private))) { throw "The built DLL contains a local path: $private" }
    }

    # --- Package ------------------------------------------------------------
    $name = "P-06X Plugin $Version"
    $outDir = Join-Path $repo "release\$Version"
    [void][IO.Directory]::CreateDirectory($outDir)
    $zipPath = Join-Path $outDir "$name.zip"

    $files = [ordered]@{ "$copyDir\Plugins\P06Extended.dll" = $dll }
    foreach ($f in $dataFiles) {
        $rel = "$copyDir\Plugins\P06X\$f"
        $source = Join-Path $base $rel
        if (-not [IO.File]::Exists($source)) {
            if ($optionalFiles -contains $f) { continue }
            $gameDir = Get-UserProperty 'P06GameDir'
            if (-not $gameDir) { $gameDir = $env:P06GameDir }
            if ($gameDir) { $source = Join-Path $gameDir "Plugins\P06X\$f" }
            if (-not [IO.File]::Exists($source)) { throw "Data file not found in the last package or the game folder: $f" }
            Write-Warning "$f is not in the last package; taken from the game folder."
        }
        $files[$rel] = $source
    }
    $files[$pdfName] = Join-Path $base $pdfName

    # Shareable music replaces the game's soundtrack.
    if (-not $Music) { $Music = Get-UserProperty 'P06MusicFile' }
    if ($Music) {
        if (-not [IO.File]::Exists($Music)) { throw "Music file not found: $Music" }
        $files["$copyDir\Plugins\P06X\custom_music.ogg"] = $Music
    }
    foreach ($f in $optionalFiles) {
        $rel = "$copyDir\Plugins\P06X\$f"
        if ($files.Contains($rel) -and [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($files[$rel])) -match 'Original Sound ?track') {
            $files.Remove($rel); Write-Warning "$f left out: it is official soundtrack music."
        }
    }

    # The bonus levels (Hidden Palace, The ARK) are a second mod in the Mods folder.
    if (-not $LevelsDir) { $LevelsDir = Get-UserProperty 'P06LevelsDir' }
    if (-not $LevelsDir) {
        $dir = $repo
        while ($dir -and -not [IO.Directory]::Exists((Join-Path $dir 'P06X-levels'))) { $dir = [IO.Path]::GetDirectoryName($dir) }
        if ($dir) { $LevelsDir = Join-Path $dir 'P06X-levels' }
    }
    if (-not $LevelsDir -or -not [IO.File]::Exists((Join-Path $LevelsDir 'P06XLevels.dll'))) { throw "Levels mod not found (set -LevelsDir or P06LevelsDir)." }
    $files["$copyDir\Mods\P06XLevels.dll"] = Join-Path $LevelsDir 'P06XLevels.dll'
    foreach ($level in @('palace', 'ark', 'gravity', 'iron')) {
        $out = Join-Path $LevelsDir "$level\out"
        if (-not [IO.Directory]::Exists($out)) { throw "Level not built: $out" }
        foreach ($rel in Get-RelativeFiles $out) { $files["$copyDir\Mods\P06X-Levels\$level\$rel"] = Join-Path $out $rel }
    }

    # Mediafire blocked the first 2.0beta upload because of the game's soundtrack.
    $soundtrack = @($files.Keys | Where-Object { $_ -like '*.ogg' } | Where-Object {
        [Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($files[$_])) -match 'Original Sound ?track'
    } | ForEach-Object { [IO.Path]::GetFileName($_) })

    if ([IO.File]::Exists($zipPath)) { [IO.File]::Delete($zipPath) }
    $zip = [IO.Compression.ZipFile]::Open($zipPath, 'Create')
    try {
        foreach ($rel in $files.Keys) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $files[$rel], "$name/$($rel.Replace('\', '/'))", 'Optimal')
        }
    } finally { $zip.Dispose() }

    # --- Check the finished zip against the last package --------------------
    $check = Join-Path $temp 'check'
    [IO.Compression.ZipFile]::ExtractToDirectory($zipPath, $check)
    $new = @(Get-RelativeFiles (Join-Path $check $name))
    $old = @(Get-RelativeFiles $base)
    $missing = @($old | Where-Object { $new -notcontains $_ })
    $added = @($new | Where-Object { $old -notcontains $_ })
    if ($missing.Count) {
        [IO.File]::Delete($zipPath)
        throw "Layout check failed, zip deleted. In the last package but not in this one:`n$($missing -join "`n")"
    }
    if ($added.Count) { Write-Warning "New since the last package:`n$($added -join "`n")" }

    # --- Drafts -------------------------------------------------------------
    $features = @(); $fixes = @(); $other = @(); $internal = @()
    foreach ($s in @(Invoke-Git log --no-merges --reverse --format=%s "$Since..HEAD")) {
        if ($s -match '^(docs|style|refactor|chore|build|test|ci)(\([^)]*\))?!?:|^\[refactor\]|gitignore|README|LICENSE|COPYING|build event|debug build' -or
            ($s -match '\brefactor\b' -and $s -notmatch '[+,]')) { $internal += "- $s" }
        elseif ($s -match '^feat(\([^)]*\))?!?:\s*(.+)') { $features += "- $($Matches[2])" }
        elseif ($s -match '^(?:\[fix\]|fix(?:\([^)]*\))?!?:)\s*(.+)') { $fixes += "- $($Matches[1])" }
        elseif ($s -match '^(quick )?fix\b') { $fixes += "- $s" }
        else { $other += "- $s" }
    }

    $changelog = @("# P-06X Plugin $Version", '', "Draft from the commits in $Since..HEAD. Reword it for players and delete what they won't notice.")
    foreach ($section in @(@('New', $features), @('Changes', $other), @('Fixes', $fixes), @('Internal (delete before publishing)', $internal))) {
        if ($section[1].Count) { $changelog += @('', "## $($section[0])", '') + $section[1] }
    }
    Write-Draft (Join-Path $outDir 'CHANGELOG-draft.md') $changelog

    $youtube = @(
        "=== Downloads (Plugin Version - should be compatible with ALL versions) ===",
        "P-06X Plugin $Version",
        'download: [PASTE MEDIAFIRE LINK]',
        '',
        "What's new in ${Version}:"
    ) + $features + $other + $fixes + @('', 'Music: NCS (NoCopyrightSounds)', 'The ARK textures: ambientCG (CC0), NASA Earth Observatory and NASA/Goddard SVS, Earth clouds by Solar System Scope (CC BY 4.0)')
    # YouTube rejects descriptions that contain angle brackets.
    $youtube = $youtube | ForEach-Object { $_ -replace '[<>]', '' }
    Write-Draft (Join-Path $outDir 'youtube-draft.txt') $youtube

    Write-Host ''
    Write-Host "Layout matches the last package ($($old.Count) files, $($added.Count) added)."
    Write-Host "Zip:    $zipPath"
    Write-Host "SHA256: $((Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash)"
    Write-Host "Drafts: CHANGELOG-draft.md, youtube-draft.txt (same folder, changes since $Since)"
    Write-Host 'Nothing was uploaded, tagged or pushed.'
    if ($soundtrack.Count) {
        Write-Warning "DO NOT UPLOAD: $($soundtrack -join ', ') is official soundtrack music. Mediafire blocked 2.0beta for this. Use a last package with music you may share."
    }
} finally {
    [IO.Directory]::Delete($temp, $true)
}
