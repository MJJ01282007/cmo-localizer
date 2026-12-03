<#
    CMOSimpleLoc 构建脚本
    只依赖系统自带的 .NET Framework 4.0 编译器，无需 VS / MSBuild / dotnet SDK。
    用法： powershell -ExecutionPolicy Bypass -File .\build.ps1
#>

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src\CMOSimpleLoc.cs'
$out  = Join-Path $root 'build\CMOSimpleLoc.dll'

$fw  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$wpf = Join-Path $fw 'WPF'

if (-not (Test-Path $csc)) {
    throw "找不到 csc.exe，确认已安装 .NET Framework 4.x：$csc"
}

New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null

$refs = @(
    '/r:System.Windows.Forms.dll'
    '/r:System.Drawing.dll'
    '/r:System.Xaml.dll'
    '/r:System.Data.dll'
    "/r:$wpf\WindowsBase.dll"
    "/r:$wpf\PresentationCore.dll"
    "/r:$wpf\PresentationFramework.dll"
    "/r:$wpf\WindowsFormsIntegration.dll"
    "/r:$wpf\UIAutomationClient.dll"
    "/r:$wpf\UIAutomationTypes.dll"
)

Write-Host "编译 $src" -ForegroundColor Cyan
& $csc /nologo /target:library /optimize+ /platform:anycpu $refs "/out:$out" $src

if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

$f = Get-Item $out
Write-Host "完成：$($f.FullName)  $($f.Length) 字节" -ForegroundColor Green
Write-Host ""
Write-Host "部署：把 build\CMOSimpleLoc.dll 和 dict\exact.tsv 复制到游戏根目录，" -ForegroundColor Yellow
Write-Host "      并给 Command-main.exe.config 加上 appDomainManager 两行（见 README）。" -ForegroundColor Yellow
