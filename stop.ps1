# 数据中心管理平台 · 一键停止
# 入口：双击根目录 stop.cmd（或终端执行 .\stop.ps1）
# 行为：结束 start.ps1 启动的服务进程树（PID 记录在 logs\datahub.pid），
#       若 PID 文件缺失/失效，则回退按端口 5080 的监听进程清理。

$ErrorActionPreference = 'Stop'

# 与 run.ps1 中的监听端口保持一致
$Port           = 5080
$TimeoutSeconds = 60

$Root    = $PSScriptRoot
$PidFile = Join-Path $Root 'logs\datahub.pid'

function Write-Step { param([string]$Message) Write-Host "==> $Message" -ForegroundColor Cyan }
function Write-Fail { param([string]$Message) Write-Host "[失败] $Message" -ForegroundColor Red }

function Get-PortOwner {
    param([int]$PortNumber)
    $conn = Get-NetTCPConnection -LocalPort $PortNumber -State Listen -ErrorAction SilentlyContinue |
        Select-Object -First 1
    if ($conn) { return [int]$conn.OwningProcess }
    return 0
}

function Stop-ProcessTree {
    param([int]$ProcessId)
    & taskkill /PID $ProcessId /T /F 2>&1 | Out-Null
}

$stopped = $false

# ---------- 1. 按 PID 文件停止 ----------
if (Test-Path -LiteralPath $PidFile) {
    $targetId = 0
    [void][int]::TryParse((Get-Content -LiteralPath $PidFile -ErrorAction SilentlyContinue |
        Select-Object -First 1), [ref]$targetId)

    if ($targetId -gt 0 -and (Get-Process -Id $targetId -ErrorAction SilentlyContinue)) {
        $info = Get-CimInstance Win32_Process -Filter "ProcessId = $targetId" -ErrorAction SilentlyContinue
        $isOurs = $info -and $info.Name -in @('powershell.exe', 'pwsh.exe') -and $info.CommandLine -like '*run.ps1*'

        if ($isOurs) {
            Write-Step "停止服务进程树（PID $targetId）……"
            Stop-ProcessTree -ProcessId $targetId
            $stopped = $true
        } else {
            Write-Host "PID 文件已过期（PID $targetId 不是本服务的启动进程），忽略。" -ForegroundColor DarkYellow
        }
    }

    Remove-Item -LiteralPath $PidFile -Force -ErrorAction SilentlyContinue
}

# ---------- 2. 回退：按端口清理 ----------
$ownerId = Get-PortOwner -PortNumber $Port
if ($ownerId -ne 0) {
    $owner = Get-Process -Id $ownerId -ErrorAction SilentlyContinue
    $ownerName = if ($owner) { $owner.ProcessName } else { '未知' }

    if ($ownerName -in @('DataHub.Api', 'dotnet')) {
        Write-Step "结束监听 $Port 端口的进程（$ownerName，PID $ownerId）……"
        Stop-ProcessTree -ProcessId $ownerId
        $stopped = $true
    } else {
        Write-Fail "端口 $Port 被其他程序占用（$ownerName，PID $ownerId），未做处理，请手动确认。"
        exit 1
    }
}

# ---------- 3. 等待端口释放 ----------
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while ((Get-Date) -lt $deadline -and (Get-PortOwner -PortNumber $Port) -ne 0) {
    Start-Sleep -Milliseconds 500
}

if ((Get-PortOwner -PortNumber $Port) -ne 0) {
    Write-Fail "端口 $Port 仍在监听，服务可能未完全停止，请稍后重试或手动检查。"
    exit 1
}

if ($stopped) {
    Write-Host "服务已停止，端口 $Port 已释放。" -ForegroundColor Green
} else {
    Write-Host "未检测到运行中的服务（端口 $Port 空闲）。" -ForegroundColor Green
}
exit 0
