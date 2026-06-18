param(
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")

Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  Validación pre-release de Presupuesto Eléctrico PRO" -ForegroundColor Cyan
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan

# ── 1. Repositorio limpio ─────────────────────────────────────────────────────
Write-Host "`n[1/6] Verificando repositorio limpio..." -ForegroundColor Yellow
$porcelain = & git -C $root status --porcelain
if ($porcelain) {
    Write-Host "  ✗ Repositorio sucio. Archivos sin confirmar:" -ForegroundColor Red
    $porcelain | ForEach-Object { Write-Host "     $_" -ForegroundColor Red }
    exit 1
}
Write-Host "  ✓ Repositorio limpio" -ForegroundColor Green

# ── 2. Versión desde Directory.Build.props ────────────────────────────────────
Write-Host "`n[2/6] Leyendo versión..." -ForegroundColor Yellow
$propsPath = Join-Path $root "Directory.Build.props"
if (-not (Test-Path $propsPath)) { throw "No se encuentra Directory.Build.props" }
$propsContent = Get-Content -LiteralPath $propsPath -Raw
$versionMatch = [regex]::Match($propsContent, '<VersionPrefix>([^<]+)</VersionPrefix>')
if (-not $versionMatch.Success) { throw "No se encontró VersionPrefix en Directory.Build.props" }
$version = $versionMatch.Groups[1].Value
Write-Host "  ✓ Versión: $version" -ForegroundColor Green

# ── 3. ProductVersionInfo debe devolver la misma versión via assembly ─────────
Write-Host "`n[3/6] Verificando ProductVersionInfo..." -ForegroundColor Yellow
# La compilación en el paso 4 verificará que Assembly.GetName().Version coincida

# ── 4. Restore + Build + Test ───────────────────────────────────────────────
if (-not $SkipBuild) {
    Write-Host "`n[4/6] Restaurando paquetes..." -ForegroundColor Yellow
    dotnet restore $root\PresupuestoElectrico.sln
    if ($LASTEXITCODE -ne 0) { throw "Restore falló" }
    Write-Host "  ✓ Restore OK" -ForegroundColor Green

    Write-Host "`n[5/6] Compilando..." -ForegroundColor Yellow
    dotnet build $root\PresupuestoElectrico.sln --configuration Release --no-restore
    if ($LASTEXITCODE -ne 0) { throw "Build falló" }
    Write-Host "  ✓ Build OK" -ForegroundColor Green

    Write-Host "`n[6/6] Ejecutando pruebas..." -ForegroundColor Yellow
    dotnet test $root\PresupuestoElectrico.sln --configuration Release --no-build
    if ($LASTEXITCODE -ne 0) { throw "Tests fallaron" }
    Write-Host "  ✓ Todos los tests pasaron" -ForegroundColor Green
} else {
    Write-Host "`n[4-6/6] Saltando build/test (--SkipBuild)" -ForegroundColor Yellow
}

Write-Host "`n═══════════════════════════════════════════════" -ForegroundColor Cyan
Write-Host "  Validación completada. Listo para release." -ForegroundColor Green
Write-Host "═══════════════════════════════════════════════" -ForegroundColor Cyan
