# 新产业 MAGLUMI 结果回写 LIS 调研报告

**日期：** 2026-07-20  
**状态：** 调研完成，待绑通道 + 建测试 ID 后联调  
**前身：** [2026-07-17-maglumi-scan-lis-design.md](2026-07-17-maglumi-scan-lis-design.md)（V1 扫码下发，未含回写）

> **公开版说明：** 文中仪器号、小组号、库名规模、样本号均为占位或示例，不代表任何具体医疗机构现场配置。

## 一、目标

调研「仪器做完后，把结果回写 ZKLIS」的实现方案，为二期 `LisDbWriter` 提供实证依据。重点回答：

1. ZKLIS 结果回写落在哪张表、哪些字段？
2. 回写如何区分小组（不同小组可能有相同样本号）？
3. 仪器通道号（EquipItem）在回写中起什么作用？回写时 EquipNo 是否填写？
4. 新产业 MAGLUMI（配置项 `EquipNo=<本机仪器>`、`SectionNo=<本机小组>`，当前 0 通道绑定）应如何实现回写？

## 二、调研方法与数据来源

- **MSSQL MCP** 连院内某门户库（远程 `<SQL主机>`），用三段式名 `ZKLIS.dbo.*` 跨库查表结构。
- **跟踪文件** `<本机 trace 路径>.trc` 在本机，远程 SQL Server 访问不到 → 改用本机 `MSSQLSERVER` 实例 + `sqlcmd` + `sys.fn_trace_gettable` 读取。
- 全库事件分布：多库合计百万～千万级事件；事件类以 `sp_executesql`(RPC:Completed) 与 Batch 为主（具体计数因环境而异，不入库）。
- 抽样两个已接入双向设备（代号设备 A / 设备 B）的完整回写事务序列做对比实证。

## 三、项目现状：TODO 已埋开关但未实现，无半成品

- `InterfaceSettings.EnableResultWrite` 开关已存在，UI 有勾选框。
- `LisTcpServer.HandleOulAsync` 收到 OUL^R22 后**只做通道映射预览 + 文件日志**，写库开关开了也只提示「V1 仍仅预览」。
- **没有 `LisDbWriter` 类、没有写 `RequestItem` 的 SQL**；`LisDbReader` 只读 `RequestItem`（查申请项目）。
- 结论：回写 LIS 是「已埋开关、未写实现」的二期 TODO，**项目里没有研究一半的成果**，需从 0 设计。

## 四、ZKLIS 设备与小组现状（示例结构）

| EquipNo | 设备（示例） | SectionNo | 小组名（示例） | DoubleDir | 通道数 |
|---|---|---|---|---|---|
| `<E1>` | 双向生化 A | `<S1>` | 小组 A | 1 | 已绑定 |
| `<E2>` | 双向生化 B | `<S2>` | 小组 B | 1 | 已绑定 |
| `<本机>` | 新产业化学发光 | `<本机小组>` | 新产业 | 1 | **0** |

- 新产业仪器记录在 LIS 中已存在、`DoubleDir=1`，但 **EquipItem 通道 0 绑定** —— 需先维护通道号才能回写。
- 设备 A / B 为同型双向生化参照样本，通道已绑全。

## 五、回写涉及表与操作次数（ZKLIS，单日抽样）

| 表 | 典型操作 | 作用 |
|---|---|---|
| **RequestItem** | INSERT / UPDATE / DELETE | **结果明细（回写核心）** |
| RequestForm | INSERT / UPDATE / DELETE | 申请单（不存在时补建） |
| ReportForm / ReportItem | DELETE | 清旧报告（与客户端行为相关） |
| QCData | INSERT | 质控数据 |
| RequestFormX | INSERT / UPDATE | 预约/申请扩展（**非回写阶段**） |

- UPDATE RequestItem 常见字段：`ReportValue`、`ReportDesc`、`ParItemNo`、`SampleNo` 等。
- EXEC 几乎全是 `sp_executesql`，**无命名存储过程**；无显式事务（自动提交）。

## 六、设备 B 完整回写事务实证（示例）

`SPID=<n>`，`SectionNo=<S2>`，`SampleNo='<样例短号>'`，`PatNo='<体检号>'`，病人信息已脱敏。

```
SET FMTONLY ON（ADO.NET 探查 RequestForm 结构）
INSERT RequestForm（PatNo='<体检号>', SampleNo='<样例短号>', SectionNo=<S2>, …）
Select * FROM ReportItem WHERE SectionNo='<S2>' AND SampleNo='<样例短号>'
Select * From RequestItem Where ItemNo=<项目号> AND SectionNO=<S2> …（先查后插）
INSERT RequestItem(… SectionNo=<S2> … EquipNo=NULL …)
… 逐项目重复「先查后插」
Delete FROM ReportItem / ReportForm（清旧报告，按 SectionNo+SampleNo）
```

INSERT RequestItem 为参数化 `sp_executesql`，`SectionNo`、`SampleNo`、`ItemNo`、`ReportValue`、`RefRange` 等均通过参数传入；`EquipNo` 在实证中为 **NULL**。

异常标记样例：`ReportDesc='[L]'` / `'[H]'`（低于/高于参考范围）。

## 七、关键表结构

### 7.1 RequestItem（结果明细，回写核心）

| 字段 | 说明 |
|---|---|
| ReceiveDate | 接收日期（当天 0 点） |
| SectionNo | **小组号（区分小组的关键）** |
| TestTypeNo | 测试类型（1=常规） |
| SampleNo | **小组内短样本号（非 PatNo）** |
| ParItemNo / ItemNo | 父项目 / 项目号 |
| ReportValue / ReportDesc | 结果值 / 异常标记 |
| RefRange | 参考范围 |
| EquipNo | 仪器号（**回写实证多为 NULL**） |
| HisValue | 常与 ReportValue 一致 |

联合键：`(ReceiveDate, SectionNo, TestTypeNo, SampleNo, ParItemNo, ItemNo)`。

### 7.2 RequestForm

含 `PatNo`、`SampleNo`、`SectionNo`、`CName` 等；PatNo（体检号）与 SampleNo（小组短号）映射在此表。

### 7.3 EquipItem（通道绑定）

`EquipNo, ItemCode, ItemNo` — **ItemCode** 用于 OML/OUL 与 LIS **ItemNo** 互译。本机仪器通道未绑定时，OUL 无法落库。

## 八、关键机制解读

### 8.1 如何区分小组

所有回写 SQL 的 WHERE / INSERT 均带 **SectionNo**。不同小组可共用相同 `SampleNo` 字符串而不冲突。

### 8.2 通道号作用 / 回写为何不填 EquipNo

- EquipItem 是映射字典；回写 RequestItem 时 **EquipNo 常为 NULL**（结果归属样本+项目）。
- 通道号是「翻译器」，不是回写必填字段；本机 EquipItem 必须维护。

### 8.3 PatNo ↔ SampleNo

仪器扫码多为 PatNo；回写 RequestItem 用 SampleNo；映射：`PatNo + SectionNo + ReceiveDate → SampleNo`（`LisDbReader.FindWorkOrderAsync`）。

### 8.4 组合项目 ParItemNo

从工单 `RequestItem.ParItemNo` 取值（`GetWorkOrderItemsAsync` 已返回）。

### 8.5 异常标记 ReportDesc

OBX-8 → `ReportDesc`（如 `[L]`、`[H]`）。

### 8.6 清旧报告

部分环境在回写后 `Delete ReportItem` / `ReportForm`；是否由接口执行待联调确认。

## 九、对新产业 MAGLUMI 的回写实现建议

### 9.1 整体流程（`SectionNo=@SectionNo`，`EquipNo=@EquipNo` 来自配置）

```
OUL^R22 → SPM-2 sampleId(=PatNo 或 SampleNo，待确认)
  → RequestForm 解析 SampleNo / ReceiveDate
  → OBX-3 code → EquipItem(@EquipNo) → ItemNo + ParItemNo
  → RequestItem 先查后插或 UPDATE
  → (可选) 清旧报告
```

### 9.2 SQL 模板（参数化）

```sql
SELECT TOP 1 SampleNo, ReceiveDate, CName, GenderNo, Age
FROM RequestForm
WHERE PatNo=@PatNo AND SectionNo=@SectionNo AND ReceiveDate=@today;

SELECT * FROM RequestItem
WHERE ItemNo=@ItemNo AND SectionNo=@SectionNo AND TestTypeNo=1
  AND SampleNo=@SampleNo AND ReceiveDate=@ReceiveDate;

INSERT INTO RequestItem (…, SectionNo, …, EquipNo, …)
VALUES (…, @SectionNo, …, NULL, …);

UPDATE RequestItem SET ReportValue=@ReportValue, …
WHERE SectionNo=@SectionNo AND SampleNo=@SampleNo AND ItemNo=@ItemNo …;
```

### 9.3 字段赋值规则

| 字段 | 取值 |
|---|---|
| SectionNo / EquipNo（配置） | 界面保存的小组号、仪器号 |
| SampleNo / ParItemNo / ItemNo | 工单与通道映射 |
| ReportValue / ReportDesc / RefRange | OBX-5 / OBX-8 / OBX-7 |
| EquipNo（写入列） | NULL（与参照设备实证一致） |

## 十、待确认问题（实机联调）

1. OUL 的 SPM-2 是 PatNo 还是 SampleNo？
2. ParItemNo 来源：工单还是 EquipItem？
3. 是否由接口清 ReportForm/ReportItem？
4. 质控 SPM|Q 与 QCData 映射。
5. OBX-8 与 ReportDesc 字典对应关系。

## 十一、后续步骤

1. 维护本机 **EquipItem**（ItemCode ↔ ItemNo）。
2. 在 LIS 建测试 PatNo 与工单。
3. TSREQ → OML → OUL → 回写 RequestItem → 核对 ZKLIS。
4. 二期落地 `LisDbWriter` 与本文 SQL 模板。

## 十二、附录：trace 访问技术备忘

- 远程 MCP 通常访问不到本机 `.trc`；本机 `MSSQLSERVER` + `sqlcmd` + `sys.fn_trace_gettable`。
- `sqlcmd -y 0 -Y 0` 避免截断大字段；注意 GBK/UTF-8 编码。
- 跨库：`ZKLIS.dbo.*` / `OBJECT_ID('ZKLIS.dbo.表')`。
