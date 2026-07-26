# 新产业 MAGLUMI HL7 联网接口 DEMO 设计

**日期：** 2026-07-11  
**状态：** 已被生产向设计取代 → 见 [2026-07-17-maglumi-scan-lis-design.md](2026-07-17-maglumi-scan-lis-design.md)

## 目标

在 `新产业全自动化学发光免疫分析仪` 下新建 WPF DEMO，按《联网接口说明》HL7 部分实现联调，结构对齐科曼 `ComenBloodAnalyzerDemo`。

## 范围

- **协议：** 仅 HL7 2.5；MLLP 起始 `0x0B`、结束 `0x1C`、回车 `0x0D`；UTF-8
- **消息：** `TSREQ` → `OML^O33`；`OUL^R22`（病人 `SPM|P` / 质控 `SPM|Q`）
- **不做：** ASTM、`RSREQ`、LIS 主动下发申请、结果写库
- **角色：** 仪器 = TCP 客户端；本 DEMO = LIS TCP 服务端
- **LIS：** ZKLIS 只读（小组/仪器/通道/工单）

## 架构

```
MaglumiAnalyzerDemo/
├── MaglumiDemo.Protocol/  # MLLP + HL7 解析/构建
└── MaglumiDemo.App/       # 设置 / LIS 服务端 / 日志
```

质控与常规结果共用 `OUL^R22`，靠 SPM 样本作用 `P`/`Q` 区分。
