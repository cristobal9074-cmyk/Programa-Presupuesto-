param(
    [string]$OutputPath = ""
)

$ErrorActionPreference = "Stop"

$root = Resolve-Path (Join-Path $PSScriptRoot "..")

# Lee la versión directamente desde ProductVersionInfo.cs para no desincronizarla.
$versionFile = Join-Path $root.Path "src\PresupuestoElectrico.Application\ProductVersionInfo.cs"
if (-not (Test-Path $versionFile)) {
    $versionFile = Get-ChildItem -LiteralPath $root.Path -Recurse -Filter "ProductVersionInfo.cs" |
        Select-Object -First 1 -ExpandProperty FullName
}
if (-not $versionFile) { throw "No se encontró ProductVersionInfo.cs" }

$versionLine = Select-String -LiteralPath $versionFile -Pattern 'ProductVersion\s*=\s*"([^"]+)"' |
    Select-Object -First 1
if (-not $versionLine) { throw "No se encontró ProductVersion en $versionFile" }
$version = $versionLine.Matches[0].Groups[1].Value
Write-Host "Versión detectada: $version"

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $outputDirectory = Join-Path $root.Path "artifacts"
    $OutputPath = Join-Path $outputDirectory "PresupuestoElectricoPRO-source-$version.zip"
} else {
    $outputDirectory = Split-Path -Parent $OutputPath
    if ([string]::IsNullOrWhiteSpace($outputDirectory)) {
        $outputDirectory = $root.Path
        $OutputPath = Join-Path $outputDirectory $OutputPath
    }
}

New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null

$excludeDirectoryNames = @(".git", ".vs", "bin", "obj", "TestResults", "artifacts", "publish")
$excludeFileExtensions  = @(".dll", ".exe", ".pdb", ".ilk", ".exp", ".lib", ".cache", ".zip")
$excludeFileNames       = @("Thumbs.db", ".DS_Store", "desktop.ini", "company.iss")

# Excluir imágenes de la raíz y archivos temporales
$excludeRootImages = $true

$files = Get-ChildItem -LiteralPath $root.Path -Recurse -Force -File | Where-Object {
    $relative = $_.FullName.Substring($root.Path.Length).TrimStart("\", "/")
    $parts    = $relative -split "[\\/]"

    # Skip directorio excluido en cualquier nivel del path
    if ($parts | Where-Object { $excludeDirectoryNames -contains $_ }) { return $false }

    # Skip extensiones excluidas
    if ($excludeFileExtensions -contains $_.Extension.ToLowerInvariant()) { return $false }

    # Skip nombres excluidos
    if ($excludeFileNames -contains $_.Name) { return $false }

    # Skip imágenes sueltas en la raíz (screenshots, capturas debug)
    if ($excludeRootImages -and $parts.Count -eq 1) {
        $imgExts = @(".png", ".jpg", ".jpeg", ".gif", ".bmp")
        if ($imgExts -contains $_.Extension.ToLowerInvariant()) { return $false }
    }

    return $true
}

if (Test-Path -LiteralPath $OutputPath) {
    Remove-Item -LiteralPath $OutputPath -Force
}

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("pepro-source-" + [System.Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null

try {
    foreach ($file in $files) {
        $relative       = $file.FullName.Substring($root.Path.Length).TrimStart("\", "/")
        $target         = Join-Path $tempRoot $relative
        $targetDirectory = Split-Path -Parent $target
        New-Item -ItemType Directory -Path $targetDirectory -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
    }

    Compress-Archive -Path (Join-Path $tempRoot "*") -DestinationPath $OutputPath -Force
    $size = [math]::Round((Get-Item $OutputPath).Length / 1MB, 1)
    Write-Host "ZIP fuente creado: $OutputPath ($size MB, $($files.Count) archivos)"
} finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force
    }
}
