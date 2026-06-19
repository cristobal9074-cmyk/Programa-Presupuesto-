#Requires -Version 5.1
param([switch]$SkipBuild)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path $PSScriptRoot -Parent
$src  = Join-Path $root "src"
$pass = 0
$fail = 0

function Pass([string]$msg) { Write-Host "  [OK] $msg" -ForegroundColor Green; $script:pass++ }
function Fail([string]$msg) { Write-Host "  [!!] $msg" -ForegroundColor Red;   $script:fail++ }
function Section([string]$title) { Write-Host "" ; Write-Host "-- $title" -ForegroundColor Cyan }

# 1. Archivos eliminados no deben existir
Section "Archivos eliminados"
$deletedFiles = @(
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Calculadora.cs"
    "src\PresupuestoElectrico.WinForms\Pages\CalculadoraPage.cs"
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Clientes.cs"
    "src\PresupuestoElectrico.WinForms\Pages\ManoObraJornadaPage.cs"
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Varianza.cs"
    "src\PresupuestoElectrico.WinForms\Pages\VarianzaPage.cs"
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Sensibilidad.cs"
    "src\PresupuestoElectrico.WinForms\Pages\PreciosVencidosPage.cs"
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Versiones.cs"
)
foreach ($rel in $deletedFiles) {
    if (Test-Path (Join-Path $root $rel)) { Fail "Existe (debia eliminarse): $rel" }
    else { Pass "Eliminado: $rel" }
}

# 1b. Paginas legacy IAppPageRenderer sustituidas por WorkspacePage
Section "Paginas legacy eliminadas"
$legacyPages = @(
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.Pages.cs"
    "src\PresupuestoElectrico.WinForms\Forms\MainForm.ProjectLoader.cs"
    "src\PresupuestoElectrico.WinForms\Pages\AppPageRenderer.cs"
    "src\PresupuestoElectrico.WinForms\Pages\PageRenderRegistry.cs"
    "src\PresupuestoElectrico.WinForms\Pages\ViewModels.cs"
    "src\PresupuestoElectrico.WinForms\Features\Apus\ApuPage.cs"
    "src\PresupuestoElectrico.WinForms\Features\Precios\PreciosPage.cs"
    "src\PresupuestoElectrico.WinForms\Composition\PageServiceFactory.cs"
    "src\PresupuestoElectrico.WinForms\Hybrid\HybridUiContracts.cs"
)
foreach ($rel in $legacyPages) {
    if (Test-Path (Join-Path $root $rel)) { Fail "Existe pagina/servicio legacy: $rel" }
    else { Pass "Eliminado: $rel" }
}

$navigator = Get-Content (Join-Path $src "PresupuestoElectrico.WinForms\Navigation\PageNavigator.cs") -Raw
if ($navigator -match 'IAppPageRenderer|PageRenderRegistry') { Fail "PageNavigator referencia renderer legacy" }
else { Pass "PageNavigator solo usa WorkspacePageFactory" }

# 2. Claves de navegacion eliminadas no registradas
Section "Claves de navegacion eliminadas"
$navFile    = Join-Path $src "PresupuestoElectrico.WinForms\Navigation\NavigationService.cs"
$navContent = Get-Content $navFile -Raw
$removedKeys = @("Calculadora","Varianza","ManoObraJornada","PreciosVencidos",
                 "Versiones","Comparador","OrdenesCambio","EstadosPago",
                 "Sensibilidad","ReajustePrecios","Clientes")
foreach ($key in $removedKeys) {
    if ($navContent -match [regex]::Escape("""$key""")) { Fail "Registrada en NavigationService: '$key'" }
    else { Pass "No registrada: '$key'" }
}

# 3. Ctrl+E hacia Calculadora eliminado
Section "Atajos de teclado eliminados"
$historyContent = Get-Content (Join-Path $src "PresupuestoElectrico.WinForms\Forms\MainForm.History.cs") -Raw
if ($historyContent -match 'Navigate\("Calculadora"\)') { Fail "Navigate(Calculadora) sigue en MainForm.History.cs" }
else { Pass "Ctrl+E hacia Calculadora eliminado" }

# 4. Servicios experimentales eliminados
Section "Servicios experimentales eliminados"
$removedServices = @(
    "src\PresupuestoElectrico.Application\Services\EstadoPagoService.cs"
    "src\PresupuestoElectrico.Application\Services\SensitivityAnalysisService.cs"
    "src\PresupuestoElectrico.Infrastructure\Crm\ClientCrmStore.cs"
    "src\PresupuestoElectrico.Infrastructure\Security\CrmDataProtector.cs"
    "src\PresupuestoElectrico.Domain\PriceRevision\PolynomialPriceRevision.cs"
)
foreach ($rel in $removedServices) {
    if (Test-Path (Join-Path $root $rel)) { Fail "Sigue existiendo: $rel" }
    else { Pass "Eliminado: $rel" }
}

# 5. Modelos legacy con [Obsolete] para deserializacion
Section "Modelos legacy con [Obsolete]"
$legacyModels = @(
    "src\PresupuestoElectrico.Domain\Models\CalcCellRow.cs"
    "src\PresupuestoElectrico.Domain\Models\EstadoPago.cs"
)
foreach ($rel in $legacyModels) {
    $path = Join-Path $root $rel
    if (!(Test-Path $path)) { Fail "Archivo no encontrado: $rel"; continue }
    if ((Get-Content $path -Raw) -match '\[.*Obsolete.*\]') { Pass "[Obsolete] en: $rel" }
    else { Fail "Falta [Obsolete] en: $rel" }
}

# 6. ProjectFileData preserva campo Calculadora para compatibilidad
Section "Compatibilidad apertura de proyectos antiguos"
$pfd = Get-ChildItem -Path $src -Recurse -Filter "ProjectFileData.cs" | Select-Object -First 1
if ($pfd) {
    if ((Get-Content $pfd.FullName -Raw) -match 'Calculadora') { Pass "ProjectFileData.Calculadora preservado" }
    else { Fail "ProjectFileData.Calculadora no encontrado (proyectos antiguos pueden fallar al abrir)" }
} else { Fail "ProjectFileData.cs no encontrado" }

# 7. BudgetVarianceService sigue activo
Section "Servicios activos conservados"
$count = (Get-ChildItem -Path $src -Recurse -Filter "*.cs" |
    Select-String -Pattern 'AnalyzeVariance' -List).Count
if ($count -ge 2) { Pass "BudgetVarianceService activo ($count archivos)" }
else { Fail "BudgetVarianceService sin callers activos" }

# 8. Build + Tests
if (-not $SkipBuild) {
    Section "Build Release"
    $sln = Join-Path $root "PresupuestoElectrico.sln"
    $buildOut = dotnet build $sln -c Release --no-restore 2>&1
    if ($buildOut | Select-String '0 Error') { Pass "Build Release: 0 errores" }
    else { Fail "Build con errores"; $buildOut | Select-String 'error' | Write-Host }

    Section "Tests"
    $testOut = dotnet test $sln --no-build -c Release --logger "console;verbosity=minimal" 2>&1
    if ($testOut | Select-String 'Con error:\s+0|failed:\s+0') { Pass "Tests: sin fallos" }
    elseif ($testOut | Select-String 'Superado') {
        $summary = ($testOut | Select-String 'Superado' | Select-Object -Last 1).Line.Trim()
        Pass "Tests: $summary"
    } else { Fail "Tests con fallos" }
}

# Resumen
Write-Host ""
Write-Host ("=" * 60) -ForegroundColor DarkGray
$total = $pass + $fail
if ($fail -eq 0) { Write-Host "  RESULTADO: $pass/$total checks pasaron" -ForegroundColor Green }
else             { Write-Host "  RESULTADO: $pass/$total pasaron, $fail fallaron" -ForegroundColor Red }
Write-Host ("=" * 60) -ForegroundColor DarkGray

exit $fail
