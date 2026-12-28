# =============================================================================
# PERMANENT DEV TOOL (DOES NOT SELF-DELETE)
#   Exports a clean ASCII file tree of all editable game-dev files in
#   C:\Games\Dungeon\RPG (Scripts, Scenes, Prefabs, ScriptableObject .assets,
#   Animators, InputActions, Shaders, Configs, ProjectSettings).
#
#   Recommended permanent location:
#     C:\Games\Dungeon\RPG\Tools\Export_Dungeon_FileTree.ps1
#
#   Usage:
#     powershell -ExecutionPolicy Bypass -File "C:\Games\Dungeon\RPG\Tools\Export_Dungeon_FileTree.ps1"
#   Optional switch to also list art/audio files individually:
#     powershell -ExecutionPolicy Bypass -File "C:\Games\Dungeon\RPG\Tools\Export_Dungeon_FileTree.ps1" -IncludeMedia
#
#   Output:
#     C:\Games\Dungeon\RPG\AuditBundles\FileTree\Dungeon_Editable_FileTree.txt
# PowerShell 5.1+ compatible. UTF-8 no BOM. No $() in double-quoted strings.
# =============================================================================

param(
    [string]$ProjectRoot = "C:\Games\Dungeon\RPG",
    [switch]$IncludeMedia
)

$ErrorActionPreference = "Stop"

if (-not (Test-Path -LiteralPath $ProjectRoot)) {
    Write-Host ("Project root not found: " + $ProjectRoot) -ForegroundColor Red
    exit 1
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$outDir = Join-Path $ProjectRoot "AuditBundles\FileTree"
if (-not (Test-Path -LiteralPath $outDir)) {
    New-Item -ItemType Directory -Force -Path $outDir | Out-Null
}
$outFile = Join-Path $outDir "Dungeon_Editable_FileTree.txt"

# Editable game-dev file extensions
$editableExts = @(
    ".cs", ".unity", ".prefab", ".asset", ".controller", ".overrideController",
    ".anim", ".inputactions", ".mat", ".shader", ".shadergraph", ".hlsl",
    ".json", ".xml", ".txt", ".md", ".csv", ".uxml", ".uss", ".asmdef"
)

$mediaExts = @(
    ".png", ".jpg", ".jpeg", ".psd", ".tga", ".bmp", ".wav", ".mp3", ".ogg",
    ".ttf", ".otf", ".fbx", ".obj"
)

# Directories to skip completely (non-editable/generated/noise)
$skipDirNames = @(
    ".git", ".vs", ".idea", "Library", "Temp", "Obj", "Logs", "UserSettings",
    "AuditBundles", "MemoryCaptures", "Builds", "Build", "Examples & Extras"
)

$script:TotalEditable = 0
$script:ExtCounts = @{}

function Test-SkipDir {
    param([string]$DirName)
    foreach ($s in $skipDirNames) {
        if ($DirName.Equals($s, [System.StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Write-TreeNode {
    param(
        [string]$DirPath,
        [string]$Prefix,
        [System.Text.StringBuilder]$Builder
    )

    $subDirs = @()
    $allFiles = @()
    try {
        $subDirs = Get-ChildItem -LiteralPath $DirPath -Directory -ErrorAction SilentlyContinue | Sort-Object Name
        $allFiles = Get-ChildItem -LiteralPath $DirPath -File -ErrorAction SilentlyContinue | Sort-Object Name
    } catch {
        return
    }

    $keptDirs = New-Object System.Collections.Generic.List[System.IO.DirectoryInfo]
    foreach ($d in $subDirs) {
        if (-not (Test-SkipDir $d.Name)) {
            $keptDirs.Add($d)
        }
    }

    $keptFiles = New-Object System.Collections.Generic.List[System.IO.FileInfo]
    $mediaCount = 0
    $otherCount = 0

    foreach ($f in $allFiles) {
        $ext = $f.Extension.ToLowerInvariant()
        if ($ext -eq ".meta") { continue }

        $isEditable = $editableExts -contains $ext
        $isMedia = $mediaExts -contains $ext

        if ($isEditable -or ($IncludeMedia -and $isMedia)) {
            $keptFiles.Add($f)
            $script:TotalEditable++
            if ($script:ExtCounts.ContainsKey($ext)) {
                $script:ExtCounts[$ext] = $script:ExtCounts[$ext] + 1
            } else {
                $script:ExtCounts[$ext] = 1
            }
        } elseif ($isMedia) {
            $mediaCount++
        } else {
            $otherCount++
        }
    }

    $entries = New-Object System.Collections.Generic.List[PSObject]
    foreach ($d in $keptDirs) {
        $entries.Add([PSCustomObject]@{ Kind = "Dir"; Obj = $d; Label = ($d.Name + "/") })
    }
    foreach ($f in $keptFiles) {
        $entries.Add([PSCustomObject]@{ Kind = "File"; Obj = $f; Label = $f.Name })
    }
    if ((-not $IncludeMedia) -and ($mediaCount -gt 0)) {
        $entries.Add([PSCustomObject]@{ Kind = "Summary"; Obj = $null; Label = ("[" + $mediaCount + " media/art/audio files omitted; use -IncludeMedia to list]") })
    }

    $total = $entries.Count
    for ($i = 0; $i -lt $total; $i++) {
        $item = $entries[$i]
        $isLast = ($i -eq ($total - 1))
        $branch = if ($isLast) { "\-- " } else { "|-- " }
        $childPrefix = if ($isLast) { $Prefix + "    " } else { $Prefix + "|   " }

        if ($item.Kind -eq "Dir") {
            # Render directory into a temp builder so completely empty non-editable dirs are omitted
            $subSb = New-Object System.Text.StringBuilder
            Write-TreeNode -DirPath $item.Obj.FullName -Prefix $childPrefix -Builder $subSb
            if ($subSb.Length -gt 0) {
                [void]$Builder.AppendLine($Prefix + $branch + $item.Label)
                [void]$Builder.Append($subSb.ToString())
            }
        } else {
            [void]$Builder.AppendLine($Prefix + $branch + $item.Label)
        }
    }
}

$treeSb = New-Object System.Text.StringBuilder

$rootsToScan = @("Assets", "ProjectSettings")
foreach ($rName in $rootsToScan) {
    $rFull = Join-Path $ProjectRoot $rName
    if (Test-Path -LiteralPath $rFull) {
        [void]$treeSb.AppendLine("")
        [void]$treeSb.AppendLine($rName + "/")
        Write-TreeNode -DirPath $rFull -Prefix "" -Builder $treeSb
    }
}

# Build final header + summary + tree
$finalSb = New-Object System.Text.StringBuilder
$stamp = (Get-Date).ToString("yyyy-MM-dd HH:mm:ss")
[void]$finalSb.AppendLine("=====================================================================")
[void]$finalSb.AppendLine("DUNGEON RPG - EDITABLE GAME DEV FILE TREE")
[void]$finalSb.AppendLine("ProjectRoot: " + $ProjectRoot)
[void]$finalSb.AppendLine("Generated:   " + $stamp)
[void]$finalSb.AppendLine("Total Listed Editable Files: " + $script:TotalEditable)
[void]$finalSb.AppendLine("=====================================================================")

# Extension breakdown sorted by count descending
$sortedExts = $script:ExtCounts.GetEnumerator() | Sort-Object Value -Descending
$extSummaryParts = New-Object System.Collections.Generic.List[string]
foreach ($kv in $sortedExts) {
    $extSummaryParts.Add($kv.Key + "=" + $kv.Value)
}
[void]$finalSb.AppendLine("Breakdown: " + ($extSummaryParts -join " | "))
[void]$finalSb.AppendLine("=====================================================================")
[void]$finalSb.Append($treeSb.ToString())

[System.IO.File]::WriteAllText($outFile, $finalSb.ToString(), $utf8NoBom)

Write-Host ("[OK] Exported editable file tree (" + $script:TotalEditable + " files) to:") -ForegroundColor Green
Write-Host ("     " + $outFile) -ForegroundColor Cyan
Write-Host "NOTE: This script is PERMANENT and will NOT self-delete." -ForegroundColor Yellow

explorer.exe $outDir
