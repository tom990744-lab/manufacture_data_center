# 数据中心管理平台（DataHub）

面向制造业集团的多 ERP 数据汇聚与治理平台：接入金蝶云星空 / 用友 U9 数据，完成字段映射与主数据编码统一，产出标准单据、业财对账结果，并向 MES 等下游应用提供授权数据服务。

- 后端：.NET 8 + ASP.NET Core + SqlSugar + PostgreSQL 16
- 调度：Quartz.NET（按任务 Cron 动态注册）
- 缓存：Redis（可选，默认进程内缓存）
- 日志：Serilog（按天滚动，TraceId 贯穿）
- 前端：Vue 3 + Ant Design Vue 4（无构建 UMD，静态托管）
- 认证：JWT + AppKey/AppSecret 双通道，RBAC + 数据范围

---

## 快速开始

前置：.NET SDK 8+、PostgreSQL 16（默认 `127.0.0.1:5432`，账号 `postgres/postgres`）。

```powershell
# 1. 建库
createdb -h 127.0.0.1 -U postgres datahub

# 2. 初始化脚本（顺序执行 01 → 07）
$env:PGPASSWORD="postgres"; $env:PGCLIENTENCODING="UTF8"
Get-ChildItem db\*.sql | Sort-Object Name | ForEach-Object {
  psql -h 127.0.0.1 -U postgres -d datahub -v ON_ERROR_STOP=1 -f $_.FullName
}

# 3. 启动（http://localhost:5080）
.\run.ps1
```

打开 http://localhost:5080，使用 `admin / Admin@12345` 登录。

### 一键启动 / 停止（Windows 双击）

根目录提供双击即用的入口，内部仍调用 `run.ps1`，启动方式与原有做法一致：

| 文件 | 说明 |
|---|---|
| `start.cmd` | 双击一键启动：后台运行 `run.ps1`，服务就绪后自动打开浏览器 |
| `stop.cmd` | 双击一键停止：结束服务进程树并释放 5080 端口 |

运行日志写入 `logs\datahub-console.log`，进程号记录在 `logs\datahub.pid`；命令行也可直接执行 `.\start.ps1`、`.\stop.ps1`。

### Docker 部署

**Linux 主机 / Windows + Docker Desktop（Linux 容器）**

```bash
cp .env.example .env      # 修改数据库密码与 JWT_SECRET
docker compose up -d --build
```

内置 PostgreSQL 会在首次启动时自动执行 `db/01~07` 初始化脚本；访问 http://localhost:5080。

**Windows Server 2022 / Windows 11（Windows 容器）**

宿主机需先安装 PostgreSQL 16 并初始化数据库，然后：

```powershell
docker compose -f docker-compose.windows.yml up -d --build
```

| 文件 | 说明 |
|---|---|
| `Dockerfile` | Linux 镜像（多阶段构建，非 root 运行，监听 5080） |
| `Dockerfile.windows` | Windows 容器镜像（windowsservercore-ltsc2022） |
| `docker-compose.yml` | API + PostgreSQL（+ 可选 Redis profile） |
| `docker-compose.windows.yml` | API + 宿主机 PostgreSQL |
| `.env.example` | 数据库密码、JWT 密钥、Redis 开关示例 |

---

## 演示账号

| 账号 | 密码 | 角色 | 说明 |
|---|---|---|---|
| `admin` | `Admin@12345` | 系统管理员 | 全部功能 |
| `dataadmin` | `Admin@12345` | 数据管理员 | 接入、调度、主数据、对账 |
| `auditor` | `Admin@12345` | 审计员 | 审计查询与导出 |
| `viewer` | `Admin@12345` | 业务查询员 | 单据/主数据/对账只读 |
| `mes_app` | `Admin@12345` | 下游集成账号 | AppKey 调用演示 |

> 生产环境请立即修改默认密码与 `appsettings.json` 中的 `Jwt:Secret`。

---

## 功能概览

| 菜单组 | 功能 |
|---|---|
| 系统管理 | 用户、角色（权限树 + 数据范围）、权限、组织、审计日志、系统设置 |
| 数据接入 | 数据源管理（连通性测试）、字段映射（8 类规则 + 试算 + 版本管理） |
| 主数据 | 编码映射（冲突检测/仲裁/导入导出）、主数据查询（物料/往来/人员） |
| 调度中心 | 同步任务（Cron/手工执行/停止）、水位线、批次日志、异常重试 |
| 数据中心 | 标准单据（查询/明细/原文/导出）、业财对账（重算/差异导出） |
| 数据服务 | 应用授权（AppKey）、订阅配置、推送日志 |

界面支持侧栏折叠、面包屑 / Tab 页签两种导航模式（系统设置切换）、页签右键批量关闭、表格高度自适应、总条数与页码跳转。

---

## 目录结构

```
manufacture_data_center
├─ db/                      # 01_schema ~ 07_demo 初始化脚本
├─ docs/                    # 五类交付文档
│  ├─ 01_系统架构设计文档.md
│  ├─ 02_功能设计文档.md
│  ├─ 03_功能操作文档.md
│  ├─ 04_测试用例文档.md
│  └─ 05_实施运维文档.md
├─ src/DataHub.Api/
│  ├─ Program.cs            # 启动、DI、认证、中间件、Quartz
│  ├─ Auth/ Audit/ Common/  # 认证、审计、通用
│  ├─ Domain/               # 27 张表实体
│  ├─ DataSource/           # 连接器与映射引擎
│  ├─ Sync/                 # 同步、对账、订阅、调度
│  ├─ MockErp/              # 内置 Mock ERP
│  ├─ Modules/              # 各业务 API
│  └─ wwwroot/              # 前端 SPA 与 vendor
├─ Dockerfile               # Linux 镜像
├─ Dockerfile.windows       # Windows 容器镜像
├─ docker-compose.yml       # Linux 编排（API + PostgreSQL + 可选 Redis）
├─ docker-compose.windows.yml
├─ .env.example             # 容器环境变量示例
├─ run.ps1                  # 本地启动脚本
└─ README.md
```

---

## 接口与集成

- 统一前缀 `/api/v1`，返回 `{ code, message, traceId, data }`。
- 用户端：`Authorization: Bearer <accessToken>`。
- 下游应用：

```bash
curl -H "X-App-Key: mes-app-key-0001" \
     -H "X-App-Secret: Admin@12345" \
     "http://localhost:5080/api/v1/standard-orders?pageSize=10"
```

- 内置 Mock ERP：`/mock-erp/kingdee/*`、`/mock-erp/u9/*`、`/mock-erp/callback`、`/mock-erp/health`，用于无真实 ERP 凭证时端到端联调。

---

## 数据初始化说明

| 脚本 | 内容 |
|---|---|
| 01_schema.sql | 27 张表（组织权限、接入配置、主数据、ODS/DWD/DWS、调度日志、应用授权） |
| 02_org.sql | 5 个演示组织 |
| 03_permission.sql | 46 个权限码（16 菜单 / 27 接口 / 3 按钮）与内置角色授权 |
| 04_data_scope.sql | 各角色数据范围 |
| 05_user.sql | 演示用户与角色绑定 |
| 06_field_mapping.sql | 字段映射基线 |
| 07_demo.sql | 数据源、12 个任务、水位线、主数据、冲突样例、应用与订阅 |

---

## 实现约定与偏差

| 项 | 说明 |
|---|---|
| JSON 字段 | 采用 TEXT 存储 + `jsonb_typeof` 校验（SqlSugar/Npgsql 直写 jsonb 报 42804） |
| 时间 | 连接串固定 `Timezone=UTC`，时间字段映射 `timestamptz`，避免时区偏移 |
| 权限树 | `sys_permission` 无 `parent_id`，前端按菜单码与业务前缀构造树，展示中文名称 |
| 调度 | Quartz RAMJobStore，单实例部署；多实例需改持久化 JobStore + Redis |
| 数据源 | 默认指向内置 Mock ERP，切换真实 ERP 只需改数据源地址与凭证并调整映射 |
| 演示状态 | 默认启用 `u9_material_incr`、`u9_sales_order_incr`、`dws_reconcile_hourly` |

---

## 文档索引

| 文档 | 内容 |
|---|---|
| [系统架构设计文档](docs/01_系统架构设计文档.md) | 架构、技术选型、认证、抽取管线、数据模型、非功能设计 |
| [功能设计文档](docs/02_功能设计文档.md) | 20 项功能、业务规则、状态机、接口与页面映射 |
| [功能操作文档](docs/03_功能操作文档.md) | 登录、菜单、各页面操作步骤与常见提示 |
| [测试用例文档](docs/04_测试用例文档.md) | 测试环境、90+ 用例、端到端回归记录、缺陷跟踪 |
| [实施运维文档](docs/05_实施运维文档.md) | 安装部署、配置、备份恢复、监控告警、故障处理、安全加固 |

---

## 已验证状态

- 12 个同步任务端到端执行成功，异常 0 条。
- 标准单据 7 条（销售/采购/出库/应收 5 类），对账结果 1 条 MATCHED、2 条 MISSING_FIN。
- 水位线与批次时间与 UTC 一致，无 ±8h 偏移。
- AppKey 调用标准单据成功，错误密钥返回 401。
- 前端登录、用户、角色、权限、数据源、字段映射、编码映射、任务、批次、单据、对账等页面渲染正常，无脚本异常。
