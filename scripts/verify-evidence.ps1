$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot

$expectedBundles = @(
    "slm-managed-001",
    "slm-managed-002",
    "readiness-pathname-001"
)

$expectedFiles = @(
    "slm.cfg",
    "runtime-events.jsonl",
    "analysis.json",
    "manifest.json"
)

$passed = 0
$failed = 0

foreach ($bundle in $expectedBundles) {

    $directory = Join-Path (Join-Path $root "evidence") $bundle

    $checksumFile = Join-Path $directory "SHA256SUMS.txt"

    Write-Host ""
    Write-Host "Checking evidence bundle: $bundle"

    if (-not (Test-Path -LiteralPath $checksumFile)) {
        throw "Checksum file not found: $checksumFile"
    }

    $checksums = @{}

    foreach ($line in Get-Content -LiteralPath $checksumFile) {

        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }

        if ($line -notmatch '^([a-fA-F0-9]{64})\s+(.+)$') {
            throw "Invalid checksum entry in $bundle"
        }

        $hash = $Matches[1]
        $file = $Matches[2]

        if ($file -notin $expectedFiles) {
            throw "Unexpected evidence file: $file"
        }

        if ($checksums.ContainsKey($file)) {
            throw "Duplicate checksum entry: $file"
        }

        $checksums[$file] = $hash
    }

    foreach ($file in $expectedFiles) {

        if (-not $checksums.ContainsKey($file)) {
            throw "Missing checksum entry: $file"
        }

        $path = Join-Path $directory $file

        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {

            Write-Host "FAIL: $file (missing)"

            $failed++

            continue
        }

        $actual = (Get-FileHash `
            -Algorithm SHA256 `
            -LiteralPath $path).Hash

        if ($actual -ieq $checksums[$file]) {

            Write-Host "PASS: $file"

            $passed++

        } else {

            Write-Host "FAIL: $file"

            $failed++
        }
    }
}

Write-Host ""
Write-Host "Evidence Integrity Summary"
Write-Host "Passed: $passed"
Write-Host "Failed: $failed"

if ($failed -gt 0) {
    exit 1
}

exit 0