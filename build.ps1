$ErrorActionPreference = "Stop"
Write-Host "========================================================" -ForegroundColor Cyan
Write-Host "     Building Antigravity Gateway (Release)" -ForegroundColor Cyan
Write-Host "========================================================" -ForegroundColor Cyan
Write-Host ""

$msBuild = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\msbuild.exe"
$cscTool = Join-Path $PSScriptRoot "tools\roslyn_netfx"
$slnPath = Join-Path $PSScriptRoot "Antigravity Gateway.sln"

if (-not (Test-Path $msBuild)) {
    Write-Host "[ERROR] msbuild.exe not found at: $msBuild" -ForegroundColor Red
    exit 1
}

Write-Host "Compiling solution..." -ForegroundColor Yellow
& $msBuild $slnPath "/p:Configuration=Release" "/p:DebugType=none" "/p:DebugSymbols=false" "/p:CscToolPath=$cscTool" "/p:LangVersion=9.0" "/v:m"

if ($LASTEXITCODE -eq 0) {
    Write-Host ""
    Write-Host "========================================================" -ForegroundColor Green
    Write-Host " [SUCCESS] Build completed successfully!" -ForegroundColor Green
    Write-Host " Output: Antigravity Gateway\bin\Release\Antigravity Gateway.exe" -ForegroundColor Green
    Write-Host "========================================================" -ForegroundColor Green
} else {
    Write-Host ""
    Write-Host "[ERROR] Build failed with exit code $LASTEXITCODE" -ForegroundColor Red
    exit $LASTEXITCODE
}
