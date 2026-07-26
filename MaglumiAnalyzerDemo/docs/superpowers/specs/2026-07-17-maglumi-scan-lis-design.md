# 新产业 MAGLUMI 机内扫码 LIS 接口设计

**日期：** 2026-07-17  
**状态：** 已批准并实现（V1）  
**前身：** 2026-07-11 DEMO 设计（协议骨架）

## 目标

将 `MaglumiAnalyzerDemo` 演进为检验科可常驻运行的 **单 WPF LIS 接口程序**：真实 MAGLUMI 机内扫码后发 `TSREQ`，本程序按 **PatNo（10 位体检号）** 查 ZKLIS，一次性下发本机应做项目。

## 线上查库证据（ZKLIS.RequestForm）

| 字段 | 观察 |
|------|------|
| PatNo | 多数为 10 位纯数字，形如 `2607170114`（`YYMMDD`+序号），与体检号 `2301110023` 同型 |
| SampleNo | 小组内短序号（1、5、577…），非机内扫码目标 |
| TubeBarCode / SerialNo | 样本库中多为空 |

故默认查询键为 **PatNo**。

## 主路径

```
仪器扫码(PatNo) → TSREQ → 本程序
  → RequestForm(SectionNo + PatNo)
  → RequestItem ∩ EquipItem(EquipNo)
  → OML^O33（多条 OBR，码=ItemCode，SPM 回显扫码值）
仪器检测 → OUL^R22 → 通道映射预览 + 文件日志（V1 不写库）
```

## 职责分工

| 角色 | 行为 |
|------|------|
| 仪器 | 只上报扫到的体检号，不自带项目列表 |
| 本程序 | 算出「此人 + 本小组工单 + 本机可做」项目，全部推回 |
| 范围 | 不是全院所有检验；无本机通道绑定时回空清单 |

## 范围

- **协议：** HL7 2.5；MLLP `0x0B` / `0x1C` / `0x0D`；UTF-8
- **消息：** `TSREQ` → `OML^O33`；`OUL^R22`（`SPM|P` / `SPM|Q`）
- **部署：** 单 WPF 常驻、托盘、可选启动后自动监听
- **不做（V1）：** ASTM、`RSREQ`、LIS 主动下发、结果写库、Windows Service

## 生产策略

- 未命中工单：默认 **空 OML**；仅 `AllowDemoOmlFallback` 才回 DEMO FT3/FT4
- OBR 项目码：优先 `EquipItem.ItemCode`
- 文件日志：`%LocalAppData%\MaglumiAnalyzerDemo\logs\`

## 架构

```
MaglumiAnalyzerDemo/
├── MaglumiDemo.Protocol/  # MLLP + HL7
└── MaglumiDemo.App/       # 设置 / LIS 服务 / 托盘 / 文件日志
```
