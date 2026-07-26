# Maglumi HL7 DEMO Implementation Plan

> **For agentic workers:** Implement task-by-task. Steps use checkbox syntax.

**Goal:** 复制 Comen DEMO 骨架，替换为新产业 MAGLUMI HL7（0x0B MLLP）联网接口演示程序。

**Architecture:** Protocol 层负责帧与消息；App 层复用 Comen 的设置/服务端/日志 UI 与 ZKLIS 只读访问。

**Tech Stack:** .NET 8、WPF、Microsoft.Data.SqlClient、TCP/MLLP/HL7 2.5

## Global Constraints

- MLLP StartBlock = `0x0B`（非科曼 `0x1B`）
- HL7 版本 `2.5`，字符集 `UTF-8`，设备名默认 `MAGLUMI X8`
- 消息仅：TSREQ / OML^O33 / OUL^R22
- 不实现 ASTM、RSREQ、写库

## Tasks

- [ ] Task 1: 协议层（MllpFramer / Hl7Message / Builder / Parser）
- [ ] Task 2: App 模型与 ZKLIS 服务（Settings / DbReader / Cache）
- [ ] Task 3: LisTcpServer（Maglumi 消息流）
- [ ] Task 4: WPF UI + README，编译通过
