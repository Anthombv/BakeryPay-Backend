param(
    [ValidateRange(1, 4)]
    [int]$TestNumber
)

$tests = @(
    @{ Title = "Registro de pago"; Filter = "PaymentServiceTests.CreateAsync_ShouldCreatePaymentAndNormalizeReference_WhenDataIsValid" }
    @{ Title = "Registro de proveedor"; Filter = "ProviderServiceTests.CreateAsync_ShouldStoreProviderAndAccount_WhenDataIsValid" }
    @{ Title = "Inicio de sesión"; Filter = "AuthServiceTests.LoginAsync_ShouldReturnSession_WhenCredentialsAreValid" }
    @{ Title = "Creación de rol"; Filter = "RoleServiceTests.CreateAsync_ShouldStoreRole_WhenDataIsValid" }
)
$project = Join-Path $PSScriptRoot "BakeryPay.Backend.UnitTests.csproj"
$selected = if ($PSBoundParameters.ContainsKey("TestNumber")) { $TestNumber } else { 1..$tests.Count }
$passed = 0

foreach ($number in $selected) {
    $test = $tests[$number - 1]
    Write-Host ""
    Write-Host "PRUEBA UNITARIA $number/$($tests.Count) - $($test.Title)" -ForegroundColor Cyan

    dotnet test $project `
        --filter "FullyQualifiedName~$($test.Filter)" `
        --tl:off --verbosity quiet --logger "console;verbosity=minimal"

    if ($LASTEXITCODE -eq 0) {
        $passed++
        Write-Host "APROBADA - $($test.Title)" -ForegroundColor Green
    } else {
        Write-Host "FALLIDA - $($test.Title)" -ForegroundColor Red
    }
}

Write-Host ""
Write-Host "$passed de $(@($selected).Count) pruebas aprobadas."
if ($passed -ne @($selected).Count) { exit 1 }
exit 0
