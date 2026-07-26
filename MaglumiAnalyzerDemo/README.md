# 新产业 MAGLUMI 机内扫码 LIS 接口（生产向）

基于《联网接口说明》HL7 部分，主路径为**机内扫码询问**：仪器扫体检号 → `TSREQ` → 本程序按 `PatNo` 查 ZKLIS → `OML^O33` 一次性下发本机全部应做项目。

## 系统说明

### 通信架构

```
┌─────────────────────┐         TCP/IP (MLLP)         ┌─────────────────────┐
│  MAGLUMI 仪器端      │  ──────── 客户端主动连接 ──────▶│   本程序 (LIS 服务端)  │
│  扫码后发 TSREQ       │◀────── OML^O33 项目清单 ──────│   查 ZKLIS / 写日志   │
└─────────────────────┘                               └─────────────────────┘
```

### 协议要点

| 项目 | 说明 |
|------|------|
| 传输层 | TCP/IP |
| 消息格式 | HL7 v2.5 |
| 帧封装 | MLLP：`<0x0B>` + HL7消息 + `<0x1C>` + `<0x0D>` |
| 字符编码 | UTF-8 |
| 连接角色 | **仪器为 TCP 客户端**，本程序为 TCP 服务端 |
| 应答 | MSH 使用 `NE\|NE`，结果消息无需 ACK |
| 默认查询键 | **PatNo（10 位体检号）** |

### 支持的消息类型（V1）

| 消息 | 方向 | 用途 |
|------|------|------|
| `TSREQ` | 仪器 → LIS | 机内扫码后询问测试项目 |
| `OML^O33` | LIS → 仪器 | 返回本机应做项目（RequestItem ∩ EquipItem） |
| `OUL^R22` | 仪器 → LIS | 发送检验结果（常规 `SPM\|P` / 质控 `SPM\|Q`）；V1 仅映射预览+日志 |

### 下发范围

- **不是**此人全院所有检验
- **是**当前配置小组工单中的申请项目，与当前仪器 `EquipItem` 通道求交后，用 `ItemCode` 一次性全部下发
- SPM 样本 ID 回显扫码值（PatNo），不用内部短 SampleNo
- 未命中工单：默认回空 OML；仅勾选「DEMO 回退」才返回示例 FT3/FT4

## 项目结构

```
MaglumiAnalyzerDemo/
├── MaglumiAnalyzerDemo.sln
└── src/
    ├── MaglumiDemo.Protocol/   # MLLP(0x0B)、HL7 解析/构建
    └── MaglumiDemo.App/        # WPF 常驻：设置 / LIS 服务 / 托盘 / 文件日志
```

## 环境要求

- .NET 8 SDK
- Windows（WPF）
- 可访问 `ZKLIS` 的只读账号

## 编译运行

```powershell
cd MaglumiAnalyzerDemo
dotnet restore
dotnet build
dotnet run --project src\MaglumiDemo.App\MaglumiDemo.App.csproj
```

## 使用步骤

联调请看专项文档：**[联调测试说明.md](联调测试说明.md)**（含实机对接与验收清单）。

1. **接口设置**：填写 ZKLIS 连接串 → 测试连接 → 选择小组/仪器 → 查询键选「体检号(PatNo)」→ 刷新通道 → 保存
2. **LIS 服务端**：启动服务（默认端口 `5100`）；可勾选「启动后自动监听」
3. 关闭主窗口会**最小化到托盘**，服务继续跑；托盘「退出」才真正关闭
4. **真实仪器**：将仪器配置为 TCP 客户端，连接本机局域网 IP 与监听端口；仪器扫码后发起 TSREQ
5. **消息日志** / `%LocalAppData%\MaglumiAnalyzerDemo\logs\`：查看真实仪器的 HL7 原文与映射摘要

## V1 / 二期

| V1 | 二期 |
|----|------|
| TSREQ→OML、OUL 预览与文件日志 | 结果写库 |
| 托盘常驻、自动监听 | 安装包 / 开机任务 |
| 不做 ASTM、RSREQ、LIS 主动下发 | 多仪器多端口 |

## 参考文档

- `联网接口说明(1).pdf`（项目上级目录）
- `docs/superpowers/specs/2026-07-17-maglumi-scan-lis-design.md`
