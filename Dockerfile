# 数据中心管理平台 · Linux 容器镜像（适用于 Linux 主机与 Windows + Docker Desktop Linux 容器模式）
# 构建：docker build -t datahub-api:1.0.0 .
# 运行：docker compose up -d --build

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# 先复制项目文件，利用层缓存加速 NuGet 还原
COPY src/DataHub.Api/DataHub.Api.csproj src/DataHub.Api/
RUN dotnet restore src/DataHub.Api/DataHub.Api.csproj

COPY src/ src/
RUN dotnet publish src/DataHub.Api/DataHub.Api.csproj -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

ENV ASPNETCORE_URLS=http://+:5080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_EnableDiagnostics=0 \
    TZ=Asia/Shanghai

COPY --from=build /out ./

# 日志目录，非 root 运行（APP_UID 由官方镜像提供）
RUN mkdir -p /app/logs && chown -R $APP_UID:$APP_UID /app
USER $APP_UID

EXPOSE 5080
ENTRYPOINT ["dotnet", "DataHub.Api.dll"]
