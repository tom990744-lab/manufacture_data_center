# 数据中心管理平台 · 本地启动脚本
# 前置：.NET 8 SDK、PostgreSQL 16（默认 127.0.0.1:5432，库 datahub，账号 postgres/postgres）
# 首次使用请先执行 db 目录下 01~07 初始化脚本，再运行本脚本。

$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet run --project "$PSScriptRoot\src\DataHub.Api" --urls "http://localhost:5080"
