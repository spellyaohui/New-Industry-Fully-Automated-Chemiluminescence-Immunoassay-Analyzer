# MAGLUMI 本地独立质控中心开发计划

> 文档日期：2026-07-21  
> 文档状态：设计冻结，等待后续开发  
> 适用项目：`MaglumiAnalyzerDemo`  
> 技术基线：.NET 8、WPF、HL7 v2.5、SQLite  
> 目标读者：后续负责模块开发、测试、联调和验收的工程师或 Agent

---

## 1. 文档目的

本计划用于在现有 MAGLUMI 双向接口程序内建设一套不依赖 ZKLIS 或其他业务系统的本地质控中心。

后续开发应以本文为实施依据。除实机协议差异、法规变化或明确的新需求外，不应在开发过程中重新决定产品范围、数据模型或核心工作流。

最终系统必须做到：

1. 即使没有配置 ZKLIS 连接串，也能接收仪器质控结果。
2. 质控数据在本地 SQLite 中可靠、长期、可审计地保存。
3. 自动生成质控图、统计数据、Westgard 判断和失控事件。
4. 支持本地打印、PDF、Excel、CSV 和图像输出。
5. 支持质控品数据和脱敏患者数据质控。
6. 预留用户、角色、电子签名、多仪器和局域网客户端扩展能力。
7. 可配置地将质控状态与患者结果回写联动。

---

## 2. 已冻结的产品决策

### 2.1 产品形态

- 质控中心位于当前 WPF 程序中，不拆分为第二个应用。
- 保留现有接口设置、TCP 服务、LIS 查询、结果回写和消息日志功能。
- 质控模块不得依赖 ZKLIS 的数据库、项目字典或用户体系。
- LIS 集成是可选能力；质控是程序的本地核心能力。

### 2.2 部署方式

- 首版为单台 Windows 主机运行。
- SQLite 数据库只能由本机程序直接访问。
- 禁止将 SQLite 文件放置在 SMB/NAS 网络共享目录中供多机直接打开。
- 服务接口和领域契约应可序列化，后续可以增加局域网 API 和多个只读客户端。

### 2.3 用户与审核

- 首版不要求登录。
- 每次操作记录 Windows 用户、计算机名、进程会话和时间。
- 数据库从第一版开始保留用户、角色、审核人、签名和权限字段。
- 后续增加完整角色审核时，不得修改核心质控数据表或丢失历史审计信息。

### 2.4 患者数据

- 支持患者数据质控，但只保存完成质量监测所需的脱敏数据。
- 不在 QC 数据库中保存患者姓名、明文患者号或完整患者 HL7 原文。
- 稳定患者标识采用 HMAC-SHA256 生成不可逆本地标识。
- 没有稳定 PID-3 时，不执行需要患者纵向关联的差值法。

### 2.5 质控门控

每个仪器项目可独立配置：

1. `MonitorOnly`：仅提示，患者结果继续处理，首版默认。
2. `ManualRelease`：患者结果进入待放行队列，人工确认后处理。
3. `HardBlock`：患者结果保持阻断，质控恢复或执行强制覆盖后才能处理。

门控仅影响失控项目，不得阻断同一消息中的其他正常项目。

---

## 3. 调研与规范基线

### 3.1 接口文档

MAGLUMI《联网接口说明》确认：

- HL7 使用 `OUL^R22` 发送常规和质控结果。
- `SPM-11=P` 表示患者样本。
- `SPM-11=Q` 表示质控品。
- `SPM-2` 可携带质控品名称、质控批号、质控品 ID、质控架和孔位。
- `OBX` 携带结果、单位、参考范围、异常标记和检测时间。
- `SID` 携带试剂批号和试剂瓶号。

### 3.2 规范基线

- `WS/T 641-2018` 作为现有运行基线。
- `WS/T 641-2026` 已于 2026-05-25 发布，将于 2026-11-01 实施。
- 本模块应直接覆盖新版要求，避免正式实施后再次改造。
- 设计同时参考 ISO 15189、CLSI C24、Westgard 多规则和国内临床实验室质量管理要求。

### 3.3 主流软件共同能力

调研 Bio-Rad Unity、Roche cobas infinity、Thermo Fisher LabLink 等主流产品后，本模块应具备：

- 集中质控驾驶舱。
- 待审核、警告、失控、排除和批号到期队列。
- Levey-Jennings 图和多规则判断。
- 均值、SD、CV、Bias、Sigma 和累计统计。
- 多水平、多批号、多仪器和同行组比较。
- 失控原因、纠正措施和审核闭环。
- 可复现的报告快照和审计记录。

---

## 4. 当前项目现状

### 4.1 已具备

- WPF/.NET 8 桌面程序。
- TCP 服务端和 MLLP 拆帧。
- HL7 消息解析。
- `TSREQ`、`OML^O33` 和 `OUL^R22` 处理。
- `SPM-11=Q` 质控识别。
- OBX 基础结果解析。
- 当前界面可展示接收到的常规/质控类型。
- 文件日志和托盘常驻。

### 4.2 当前缺口

- `Hl7ResultParser` 未完整解析质控批号、质控品 ID、SID、检测时间、复查和 NTE。
- `LisDbWriter` 遇到质控结果会直接跳过。
- 无本地数据库。
- 无质控目标、批号和规则配置。
- 无统计引擎、规则引擎、图表、审核和失控处置。
- 无测试项目。
- 当前 `MainWindow` 以 Code-Behind 为主，不适合继续承载大型质控功能。

---

## 5. 总体架构

### 5.1 项目结构

在现有解决方案中新增：

```text
src/
├── MaglumiDemo.Protocol/          # HL7/MLLP 协议
├── MaglumiDemo.Qc.Core/           # 领域模型、统计、规则、门控
├── MaglumiDemo.Qc.Persistence/    # SQLite、迁移、仓储、备份
└── MaglumiDemo.App/               # WPF UI、TCP 服务、应用编排

tests/
├── MaglumiDemo.Protocol.Tests/
├── MaglumiDemo.Qc.Core.Tests/
├── MaglumiDemo.Qc.Persistence.Tests/
└── MaglumiDemo.App.IntegrationTests/
```

### 5.2 依赖方向

```text
MaglumiDemo.App
    ├── MaglumiDemo.Protocol
    ├── MaglumiDemo.Qc.Core
    └── MaglumiDemo.Qc.Persistence

MaglumiDemo.Qc.Persistence
    └── MaglumiDemo.Qc.Core

MaglumiDemo.Qc.Core
    └── 不依赖 WPF、SQLite、SQL Server 或网络
```

边界规则：

- `MaglumiDemo.Protocol` 只负责将 HL7 文本解析为协议模型。
- `MaglumiDemo.App` 负责把协议模型和连接上下文转换为 `QcIngestionCommand` 或 `PatientQcInput`。
- `MaglumiDemo.Qc.Core` 不得引用 `MaglumiDemo.Protocol`，也不得接收 `Hl7Message`、`ParsedOulResult`、`ResultEnvelope` 或原始 HL7 文本。
- 原始消息加密、幂等校验和数据库事务由应用编排与 Persistence 层完成。
- Core 中的统计、规则和门控输入必须是纯领域 DTO，保证可以脱离仪器协议进行测试。

### 5.3 推荐依赖

- `Microsoft.Data.Sqlite`：SQLite 访问。
- `Microsoft.Extensions.Hosting`：依赖注入、后台任务和生命周期。
- `CommunityToolkit.Mvvm`：新质控页面 MVVM。
- `ScottPlot.WPF`：交互图表和 PNG 输出。
- `ClosedXML`：XLSX 导入导出。
- `PDFsharp-MigraDoc`：PDF 报告。
- `xunit`：自动化测试。

所有新依赖应锁定明确版本，并在实施时完成许可证和供应链检查。

### 5.4 UI 实施策略（冻结）

- 应用层的新质控页面统一使用 `CommunityToolkit.Mvvm` 管理 ViewModel、命令、状态通知和异步交互，不继续把大型质控逻辑写入 `MainWindow.xaml.cs`。
- 质控图统一使用 `ScottPlot.WPF` 实现，覆盖交互显示、缩放、平移、点选、标注和 PNG 导出。
- 现有“接口设置”“LIS 服务端”“消息日志”等页面应先按原行为提取为 `UserControl`，再嵌入新的导航壳。
- 提取旧页面时只迁移界面承载方式，不同时重写 TCP、LIS 查询、结果回写或日志逻辑。
- 新质控页面从第一张页面开始使用 MVVM；旧页面可按后续独立任务逐步迁移，禁止为了建设质控模块而一次性重写全部旧功能。
- ViewModel 只能依赖应用服务接口，不得直接持有 `SqliteConnection`、`SqlConnection`、`NetworkStream` 或图表之外的具体基础设施对象。

官方参考：

- [CommunityToolkit.Mvvm 官方文档](https://learn.microsoft.com/zh-cn/dotnet/communitytoolkit/mvvm/)
- [ScottPlot WPF Quickstart](https://scottplot.net/quickstart/wpf/)

### 5.5 数据处理链路

```text
仪器 OUL^R22
  → MLLP 解帧
  → HL7 完整解析与边界校验
  → ResultEnvelope
  → App 映射为纯领域命令
  → 结果分类
      ├─ SPM-11=Q
      │   → QcIngestionCommand
      │   → 质控幂等检查
      │   → SQLite 原始消息和质控点事务入库
      │   → 目标版本匹配
      │   → 统计与规则评估
      │   → 更新质量门控
      │   → 推送 UI
      └─ SPM-11=P
          → PatientQcInput
          → 生成脱敏患者质控记录
          → 计算患者数据质控
          → 查询质量门控
          → 允许回写或进入待放行队列
```

原则：必须先可靠持久化，再更新 UI；不得以 UI 成功显示代替数据入库成功。

---

## 6. 配置模型改造

现有 `InterfaceSettings` 需拆分为：

### 6.1 `ApplicationSettings`

- `InstrumentSettings Instrument`
- `QcSettings Qc`
- `LisIntegrationSettings Lis`
- `UiSettings Ui`

### 6.2 `InstrumentSettings`

- 本地仪器 ID。
- 显示名称。
- 设备型号。
- 监听地址和端口。
- 仪器时区，默认 `Asia/Shanghai`。
- 默认模块名称。
- 是否自动监听。

### 6.3 `QcSettings`

- 是否启用质控模块，默认启用。
- SQLite 路径。
- 备份路径。
- 默认门控模式。
- 数据库完整性检查时间。
- 日/月/年备份数量。
- 患者数据质控是否启用。
- HMAC/加密密钥标识。

### 6.4 `LisIntegrationSettings`

- 是否启用 LIS，默认根据已有连接串迁移。
- SQL Server 连接串。
- SectionNo、EquipNo 和查询键。
- 结果回写是否启用。

### 6.5 配置迁移

- 首次加载旧版 `settings.json` 时自动转换。
- 迁移前创建备份副本。
- 迁移失败时保留原文件并显示明确错误。
- 不允许因为 LIS 配置缺失而阻止仪器监听或质控模块启动。

### 6.6 功能开关默认值

- `EnableQcCenter`：开发阶段默认关闭，完成阶段3验收后默认开启。
- `EnablePatientQc`：默认关闭；至少存在一个 Active 患者质控配置后才能开启。
- `EnableQcGate`：默认关闭；开启后各项目默认仍为 `MonitorOnly`。
- `EnablePeerComparison`：默认关闭。
- `EnableFullDiagnosticHl7Logging`：始终默认关闭，并带自动失效时间。

功能开关只能控制功能是否暴露，不能用于跳过数据库迁移、审计或隐私保护。

---

## 7. HL7 解析契约

### 7.1 新结果信封

`ResultEnvelope` 属于 App 应用边界，不属于 Qc.Core：

```csharp
public sealed record ResultEnvelope(
    string CorrelationId,
    string RemoteEndpoint,
    DateTimeOffset ReceivedAt,
    ParsedOulResult Result,
    string PayloadHash,
    string RawHl7);
```

App 层必须将其转换为不含协议类型和原始 HL7 的领域命令：

```csharp
public sealed record QcIngestionCommand(
    string CorrelationId,
    long InstrumentId,
    DateTimeOffset ReceivedAt,
    QcSampleInput Sample,
    IReadOnlyList<QcObservationInput> Observations,
    string SourceMessageId);
```

### 7.2 `ParsedOulResult`

必须包含：

- `MessageType`
- `MessageControlId`
- `SendingApplication`
- `SendingFacility`
- `SampleRole`
- `PatientKey`
- `PatientName`，仅限现有常规业务流程，进入 QC 前必须移除
- `QcSample`
- `Items`

### 7.3 `QcSampleInfo`

- `Name`：SPM-2.1。
- `LotNumber`：SPM-2.2。
- `ControlId`：SPM-2.3。
- `RackId`：SPM-2.4。
- `RackPosition`：SPM-2.5。
- `SampleType`：SPM-4。
- `Role`：SPM-11。

### 7.4 `ParsedResultItem`

- OBR/OBX/SID/NTE 关联序号。
- 项目码和显示名称。
- 原始结果字符串。
- 可空数值结果。
- 单位和参考范围。
- 异常标记。
- 结果状态。
- 开始/结束时间。
- 模块和设备名称。
- 复查标志。
- 传输类型。
- 试剂批号列表。
- 试剂瓶号列表。
- 错误代码列表。

### 7.5 关联规则

- 优先使用 OBR-1、OBX-1、SID-1 和 NTE-1 关联。
- 实机消息序号不一致时，保留原始顺序并记录解析警告。
- 时间字段无时区时使用仪器配置时区解释，再转换为 UTC。
- 规则计算按检测时间排序；检测时间缺失时允许回退到接收时间，但必须记录 `TimeSource=ReceivedAt`。
- 超出允许时钟偏差的未来时间、明显过早时间和乱序消息必须标记数据质量警告。
- 数值解析使用 `InvariantCulture`。
- 非数值结果必须保存原文，但不进入数值统计。
- 不得因为单个 OBX 错误而丢弃整条消息中的其他有效结果。
- `OBX-7` 仅作为仪器传来的参考范围原文保存，绝不能自动解释为质控靶值、SD 或控制限。
- 质控品 ID 中类似 `#...#` 的包裹字符应同时保存 RawValue 和 NormalizedValue；匹配使用规范化值，审计和详情显示原始值。
- 消息哈希前先移除 MLLP 包装，将换行统一为 `CR`，保留字段内容和段顺序不变。
- `SPM-11=Q` 时允许加密保存完整原始消息；`SPM-11=P` 时默认只保存脱敏摘要和哈希，不保存患者原始 HL7。

### 7.6 边界限制

默认限制：

- 单个 MLLP 帧最大 1 MiB。
- 单条 HL7 最多 1000 个消息段。
- 单个字段最大 16 KiB。
- CSV/XLSX 单次导入最大 100 MiB、100万行。

超过限制时拒绝进入业务解析，记录不含敏感内容的安全日志。限制值应可配置，但不得允许设置为无限制。

---

## 8. SQLite 设计

### 8.1 数据库位置

默认：

```text
%ProgramData%\MaglumiAnalyzerDemo\Qc\qc.db
%ProgramData%\MaglumiAnalyzerDemo\Qc\Backups\
%ProgramData%\MaglumiAnalyzerDemo\Qc\Exports\
```

目录无法创建或无写权限时必须阻止 QC 服务启动并显示修复指引，不得静默切换到其他目录。

### 8.2 SQLite 参数

初始化时执行：

```sql
PRAGMA journal_mode = WAL;
PRAGMA synchronous = FULL;
PRAGMA foreign_keys = ON;
PRAGMA busy_timeout = 5000;
PRAGMA temp_store = MEMORY;
```

所有写入必须使用参数化 SQL 和显式事务。

### 8.3 迁移机制

- 使用 `SchemaMigration` 表记录版本。
- 每个版本使用不可变 SQL 迁移资源。
- 应用迁移前先执行在线备份。
- 迁移失败必须回滚事务并停止启动。
- 不允许直接在生产代码中临时执行 `ALTER TABLE`。

### 8.4 核心表

#### 8.4.1 基础资料

`Instrument`

- `Id INTEGER PRIMARY KEY`
- `Code TEXT UNIQUE NOT NULL`
- `Name TEXT NOT NULL`
- `Model TEXT`
- `SerialNumber TEXT`
- `TimeZoneId TEXT NOT NULL`
- `IsActive INTEGER NOT NULL`

`Assay`

- `Id INTEGER PRIMARY KEY`
- `Code TEXT UNIQUE NOT NULL`
- `Name TEXT NOT NULL`
- `DefaultUnit TEXT`
- `DecimalPlaces INTEGER`
- `IsActive INTEGER NOT NULL`

`InstrumentAssay`

- `Id INTEGER PRIMARY KEY`
- `InstrumentId INTEGER NOT NULL`
- `AssayId INTEGER NOT NULL`
- `ChannelCode TEXT NOT NULL`
- `ModuleName TEXT`
- `IsQcEnabled INTEGER NOT NULL`
- `GateMode TEXT NOT NULL`
- 唯一键：`InstrumentId + ChannelCode`

`AssayAlias`

- `InstrumentId`
- `RawAssayCode`
- `InstrumentAssayId`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `Priority`
- 唯一键：`InstrumentId + RawAssayCode + EffectiveFromUtc`

`UnitAlias`

- `InstrumentAssayId`
- `RawUnit`
- `CanonicalUnit`
- `ScaleFactor`
- `Offset`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- 默认只允许完全相同单位；只有经过明确配置和验证后才允许执行 `NormalizedValue = RawValue × ScaleFactor + Offset`。

`QcMaterial`

- 厂家、产品名、货号、基质、备注和启用状态。

`QcLot`

- `MaterialId`
- `LotNumber`
- `ControlId`
- `LevelCode`
- `LevelName`
- `ManufacturedAtUtc`
- `ExpiresAtUtc`
- `OpenedAtUtc`
- `Status`
- `IsCurrent`
- 唯一键：`MaterialId + LotNumber + LevelCode`

`QcSampleMapping`

- `InstrumentId`
- `QcLotId`
- `RawControlName`
- `RawLotNumber`
- `RawControlId`
- `RackId`
- `RackPosition`
- `Priority`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- 支持使用部分字段建立匹配，但启用前必须通过冲突检查，保证同一输入最多命中一个有效映射。

#### 8.4.2 目标与规则

`QcTargetVersion`

- `InstrumentAssayId`
- `QcLotId`
- `Source`：Manufacturer、Laboratory、PeerImport。
- `TargetMean`
- `TargetSd`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `Status`
- `ApprovedByActorId`
- `ApprovedAtUtc`

同一仪器项目、质控批号和水平的有效区间不得重叠。
`TargetCv` 不作为独立权威字段保存，由 `TargetSd / TargetMean × 100` 计算；厂家仅提供 CV 时，建立目标版本时反算 SD，并保存原始厂家声明作为附件或备注。

`QualityGoalVersion`

- `InstrumentAssayId`
- `GoalName`
- `GoalType`
- `TeaType`：Percent、Absolute。
- `TeaValue`
- `Source`
- `ReferenceDocument`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `Status`
- `ApprovedByActorId`
- `ApprovedAtUtc`

TEa 和质量目标属于项目/方法，不绑定具体质控批号或水平。Sigma 计算使用检测时间点有效的 `QualityGoalVersion`。

`MeasurementUncertaintyProfile`

- `InstrumentAssayId`
- `Name`
- `ModelVersion`
- `CoverageFactor`
- `ComponentsJson`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `Status`

`MeasurementUncertaintySnapshot`

- `ProfileId`
- `PeriodStartUtc`
- `PeriodEndUtc`
- `WithinLabUncertainty`
- `BiasUncertainty`
- `CombinedStandardUncertainty`
- `ExpandedUncertainty`
- `CoverageFactor`
- `SampleCount`
- `CalculationDetailsJson`
- `GeneratedAtUtc`

组件不完整或数据量不足时只能生成“估算/未完成”状态，不得将结果标记为正式测量不确定度。

`QcRuleProfile`

- 名称、版本、来源、是否默认、生效区间和配置哈希。

`QcRuleEntry`

- `RuleProfileId`
- `RuleCode`
- `Severity`
- `Enabled`
- `PointCount`
- `SigmaMin`
- `SigmaMax`
- `Scope`
- `ParametersJson`

`QcSchedulePolicy`

- `InstrumentAssayId`
- `Name`
- `FrequencyType`：PerShift、Daily、PerBatch、AfterCalibration、AfterMaintenance、AfterReagentLotChange、CustomWindow。
- `RequiredLevelsJson`
- `RequiredCount`
- `WindowStartLocal`
- `WindowEndLocal`
- `GraceMinutes`
- `BlockOnOverdue`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `IsEnabled`

`QcScheduleState`

- `SchedulePolicyId`
- `State`
- `CurrentWindowStartUtc`
- `CurrentWindowEndUtc`
- `SatisfiedCount`
- `LastSatisfiedAtUtc`
- `NextDueAtUtc`
- `OverdueAtUtc`
- `UpdatedAtUtc`

质控结果、校准、维护和试剂换批事件到达后都必须重新计算相关 ScheduleState。

#### 8.4.3 原始消息与质控点

`InboundMessage`

- `InstrumentId`
- `MessageType`
- `MessageControlId`
- `ReceivedAtUtc`
- `LastReceivedAtUtc`
- `RemoteEndpoint`
- `CanonicalPayloadHash`
- `DuplicateReceiptCount`
- `PayloadStoragePolicy`：EncryptedFull、RedactedSummary、HashOnly。
- `EncryptedRawPayload`，仅当策略为 EncryptedFull 时存在。
- `RedactedSummaryJson`
- `ParseStatus`
- `ParseWarningsJson`
- 唯一键：`InstrumentId + CanonicalPayloadHash`

精确重复消息不新增第二条业务消息，但要增加 `DuplicateReceiptCount`、更新 `LastReceivedAtUtc` 并写入接收审计。若 MSH-10 复用但消息内容不同，以内容哈希区分。

患者消息默认使用 `RedactedSummary` 或 `HashOnly`；只有质控消息允许默认使用 `EncryptedFull`。

`QcRun`

- `InboundMessageId`
- `InstrumentId`
- `QcLotId`
- `ControlName`
- `ControlLot`
- `ControlId`
- `RackId`
- `RackPosition`
- `MeasuredAtUtc`
- `ReceivedAtUtc`
- `Source`

`QcObservation`

- `QcRunId`
- `InstrumentAssayId`
- `QcTargetVersionId`
- `ObxSequence`
- `RawValue`
- `NumericValue`
- `Unit`
- `NormalizedValue`
- `NormalizedUnit`
- `UnitAliasId`
- `TargetMeanSnapshot`
- `TargetSdSnapshot`
- `ZScoreSnapshot`
- `AbnormalFlag`
- `ResultStatus`
- `RetestFlag`
- `TransferType`
- `ModuleName`
- `DeviceName`
- `ReagentLotsJson`
- `ReagentBottlesJson`
- `ErrorCodesJson`
- `Disposition`
- `StatisticalUse`
- `SupersedesObservationId`
- `MeasuredAtUtc`
- `CreatedAtUtc`
- 唯一键：`QcRunId + ObxSequence`

质控点不得物理删除。

#### 8.4.4 规则评估与失控

`QcEvaluationBatch`

- 评估时间。
- 算法版本。
- 规则配置哈希。
- 目标版本。
- 是否当前有效批次。

`QcViolation`

- `EvaluationBatchId`
- `ObservationId`
- `RuleCode`
- `Severity`
- `Scope`
- `RelatedObservationIdsJson`
- `Explanation`

`QcIncident`

- `PublicId`
- `InstrumentAssayId`
- `QcLotId`
- `Status`
- `Severity`
- `StartedAtUtc`
- `ResolvedAtUtc`
- `ClosedAtUtc`
- `RootCauseCategory`
- `RootCauseText`
- `CorrectiveAction`
- `VerificationResult`
- `OpenedByActorId`
- `ClosedByActorId`

`QcIncidentAction`

- 事件、动作类型、内容、附件、操作者和时间。

`QcOperationalEvent`

- 校准、维护、试剂换批、质控换批、停机、环境异常等事件。
- 图表中以时间标记线显示。

#### 8.4.5 患者数据质控

`PatientQcObservation`

- `InstrumentAssayId`
- `PatientHash`
- `NumericValue`
- `Unit`
- `SampleType`
- `SexGroup`
- `AgeBand`
- `EncounterGroup`
- `MeasuredAtUtc`
- `Included`
- `ExclusionReason`
- 不包含患者姓名和明文 ID。

`PatientQcProfile`

- 算法类型。
- 窗口大小或时间窗口。
- 截断上下限。
- 排除规则。
- 分组条件。
- 基线均值/SD。
- EWMA lambda 等算法参数。

`PatientQcBaselineVersion`

- `PatientQcProfileId`
- `Version`
- `BaselineStartUtc`
- `BaselineEndUtc`
- `MinimumSampleCount`
- `ActualSampleCount`
- `BaselineMean`
- `BaselineSd`
- `LowerControlLimit`
- `UpperControlLimit`
- `Status`：Draft、WarmingUp、Active、Retired。
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `ResetReason`

`PatientQcAlert`

- 监测配置、时间、统计值、限值、状态和处置记录。

#### 8.4.6 同行组与室间质评

`PeerGroupSnapshot`

- `Provider`
- `SchemeName`
- `InstrumentAssayId`
- `MethodGroup`
- `QcLotNumber`
- `LevelCode`
- `PeriodStartUtc`
- `PeriodEndUtc`
- `LaboratoryCount`
- `PeerMean`
- `PeerSd`
- `PeerCv`
- `ImportedAtUtc`
- `ImportBatchId`

`EqaScheme`

- 提供方、计划名称、年度、项目、方法组和启用状态。

`EqaRound`

- `EqaSchemeId`
- 轮次、样品编号、截止日期、状态和报告日期。

`EqaResult`

- `EqaRoundId`
- `InstrumentAssayId`
- 本实验室结果。
- 指定值或同行均值/SD。
- Z 分数、SDI、允许范围和评价状态。
- 关联失控/CAPA 事件。

同行组和 EQA 导入必须保存提供方、原始文件哈希、模板版本和导入批次，不能只把同行均值写入质控靶值。

#### 8.4.7 门控、审计和报告

`QcGateState`

- `InstrumentAssayId`
- `State`
- `Reason`
- `SourceIncidentId`
- `EffectiveFromUtc`
- `ExpiresAtUtc`
- `UpdatedAtUtc`

`QcGateStateHistory`

- `InstrumentAssayId`
- `PreviousState`
- `NewState`
- `Reason`
- `SourceIncidentId`
- `EffectiveFromUtc`
- `EffectiveToUtc`
- `ActorId`
- `CorrelationId`

每次状态变化都追加历史记录；不得只更新当前状态而丢失变化轨迹。

`PendingPatientResult`

- 质控门控阻断的最小患者结果载荷。
- 患者和样本业务标识必须加密。
- 保存回写幂等键、阻断原因、释放状态和释放人。

`Actor`

- 首版自动创建 Windows 类型 Actor。
- 预留 LocalUser、Role、DisplayName、PasswordHash、IsActive。

`AuditEvent`

- `OccurredAtUtc`
- `ActorId`
- `MachineName`
- `SessionId`
- `Action`
- `EntityType`
- `EntityId`
- `BeforeJson`
- `AfterJson`
- `CorrelationId`
- `KeyVersion`
- `PreviousMac`
- `EventMac`

审计事件只允许追加。`EventMac` 使用受保护密钥执行 HMAC-SHA256，输入包含规范化事件字段和 `PreviousMac`；普通 SHA-256 链不能作为防篡改保证。

`AuditCheckpoint`

- `LastAuditEventId`
- `LastEventMac`
- `KeyVersion`
- `CreatedAtUtc`
- `EncryptedCheckpointSignature`
- `ExportedFileHash`

定期检查点应随备份或月报导出，用于发现数据库内审计链被整体重写。

`ReportSnapshot`

- 报告类型、期间、过滤条件、统计快照、配置快照、生成文件哈希、生成者和时间。

`BackupHistory`

- 文件、类型、开始/完成时间、结果、校验哈希和恢复验证状态。

`EncryptionKeyMetadata`

- `KeyId`
- `KeyVersion`
- `Purpose`
- `CreatedAtUtc`
- `RetiredAtUtc`
- `Status`
- 只保存元数据，不保存明文密钥。

`Artifact`

- `PublicId`
- `Category`：IncidentAttachment、ImportSource、Report、DiagnosticBundle。
- `FileName`
- `ContentType`
- `EncryptedPath`
- `FileHash`
- `SizeBytes`
- `CreatedAtUtc`
- `CreatedByActorId`

附件和大文件不直接写入 SQLite BLOB；文件单独加密保存，数据库只保存元数据、路径和哈希。

### 8.5 索引

至少建立：

- `QcObservation(InstrumentAssayId, MeasuredAtUtc)`
- `QcObservation(QcTargetVersionId, MeasuredAtUtc)`
- `QcObservation(QcRunId)`
- `QcScheduleState(NextDueAtUtc, State)`
- `QcIncident(Status, StartedAtUtc)`
- `QcViolation(ObservationId)`
- `PatientQcObservation(InstrumentAssayId, MeasuredAtUtc)`
- `PatientQcObservation(PatientHash, InstrumentAssayId, MeasuredAtUtc)`
- `PeerGroupSnapshot(InstrumentAssayId, PeriodEndUtc)`
- `PendingPatientResult(Status, CreatedAtUtc)`
- `QcGateStateHistory(InstrumentAssayId, EffectiveFromUtc)`
- `AuditEvent(EntityType, EntityId, OccurredAtUtc)`

### 8.6 数据保留

- 质控原始消息、质控点、目标版本、规则评估、失控事件、审计事件和报告快照默认永久保留。
- 患者脱敏质控明细默认保留5年，允许配置更长时间，但不得短于实验室制度要求。
- 到达保留期时先生成审计记录和汇总快照，再按批次清理患者脱敏明细。
- 待放行患者结果在成功回写或明确取消后转为归档状态，业务标识密文默认保留2年。
- 任何自动清理任务必须支持预览、暂停和导出清单。

---

## 9. 统计与规则引擎

### 9.1 数值原则

- 数据库存储原始字符串和 `REAL` 数值。
- 计算使用 `double`，采用数值稳定的 Welford 算法计算均值和方差。
- SD 使用样本标准差，分母为 `n-1`。
- 计算过程不提前四舍五入；只在 UI 和报告层格式化。
- 非数值、单位不一致、目标缺失的数据不得进入统计。

### 9.2 公式

```text
Mean = Σx / n

SD = sqrt(Σ(x - Mean)² / (n - 1))

CV% = SD / Mean × 100

Z = (Result - TargetMean) / TargetSD

Bias% = (ObservedMean - TargetMean) / TargetMean × 100

Sigma(百分比TEa) = (TEa% - abs(Bias%)) / CV%

Sigma(绝对TEa) = (TEaAbsolute - abs(BiasAbsolute)) / SD
```

除数为零、样本量不足或目标缺失时返回明确的不可计算状态，不得返回无穷或 NaN 给 UI。

### 9.3 测量不确定度

支持基于长期质控数据的测量不确定度辅助评估：

```text
CombinedStandardUncertainty = sqrt(Σ(SensitivityCoefficient × StandardUncertainty)²)

ExpandedUncertainty = CoverageFactor × CombinedStandardUncertainty
```

默认组件：

- 实验室内长期精密度分量，可由长期质控 SD/CV 估计。
- 偏倚及偏倚不确定度，可来源于有证参考物质、同行组或 EQA。
- 校准品、参考值和其他已知来源的不确定度。

要求：

- 每个分量保存来源、单位、计算方式、数据期间和版本。
- 默认覆盖因子可配置为2，但报告必须明确显示实际 CoverageFactor。
- 项目单位或目标版本变化后必须建立新的不确定度快照。
- 组件不完整、数据量不足或无法统一量纲时，不输出正式 ExpandedUncertainty，只显示缺失项和估算状态。
- 不确定度计算结果不得直接参与 Westgard 规则判断。

### 9.4 Westgard 规则

首版必须支持：

- `1_2s`：单点达到或超过 ±2SD，默认警告。
- `1_3s`：单点达到或超过 ±3SD，拒绝。
- `2_2s`：连续两点或同批两个水平在同一侧达到 ±2SD，拒绝。
- `R_4s`：同批高低水平一正一负且跨度达到 4SD，拒绝。
- `4_1s`：连续四点在同一侧超过 1SD，拒绝。
- `10x`：连续十点位于均值同一侧，拒绝。

扩展规则：

- `2of3_2s`
- `3_1s`
- `6x`
- `7T`
- `8x`
- `9x`
- `12x`

规则必须由配置驱动，不允许在 UI 或业务代码中散落硬编码阈值。

默认语义：

| 规则 | 默认判定 |
|---|---|
| `1_2s` | 任一有效点 `abs(Z) >= 2`，警告 |
| `1_3s` | 任一有效点 `abs(Z) >= 3`，拒绝 |
| `2_2s` | 同水平连续两点，或同一 QcRun 两个水平，在同一侧达到 `abs(Z) >= 2` |
| `R_4s` | 同一 QcRun 内至少一点 `Z >= 2` 且至少一点 `Z <= -2` |
| `4_1s` | 同水平连续四点位于同一侧且 `abs(Z) >= 1` |
| `2of3_2s` | 同水平连续三点中至少两点在同一侧达到 `abs(Z) >= 2` |
| `3_1s` | 同水平连续三点在同一侧达到 `abs(Z) >= 1` |
| `6x/8x/9x/10x/12x` | 指定数量连续点全部位于均值同一侧 |
| `7T` | 同水平连续七点严格单调升高或严格单调降低 |

通用规则：

- 阈值默认包含等于边界。
- 跨水平判断仅允许使用同一 `QcRun` 内的数据。
- 连续规则不得跨越目标版本、单位版本或仪器项目映射版本。
- Excluded、Invalid 和仅作为验证用途的复查点不进入连续规则窗口。
- 乱序数据到达后，从该点开始按规则最大回看窗口创建新的评估批次，不覆盖原评估。
- Sigma 推荐规则组合以版本化种子配置写入数据库，来源标识为 `WS/T 641-2026`；启用前由实验室确认，不在代码中按 Sigma 自动静默切换。

### 9.5 评估顺序

1. 校验数值、单位、质控批号和目标版本。
2. 读取检测时间点有效的规则配置。
3. 按仪器、项目、质控水平和时间排序。
4. 先执行单点规则，再执行同批跨水平规则，最后执行连续趋势规则。
5. 保存评估批次和每个违规项。
6. 警告规则更新为 `Warning`。
7. 拒绝规则更新为 `OutOfControl` 并自动创建或合并失控事件。

### 9.6 排除和重算

- 原始统计包含全部有效数值点。
- 审核统计排除明确标记为 Excluded/Invalid 的点。
- 累计统计按已批准目标版本和审核状态计算。
- 手工排除后创建新的评估批次，不覆盖旧评估结果。
- 报告必须同时展示原始、排除后及累计均值、SD 和 CV。

### 9.7 复查结果

- 初始失控结果必须保留。
- 复查结果通过 `SupersedesObservationId` 关联。
- 复查不得自动删除或覆盖初始失控证据。
- 初始值默认进入原始统计；最终审核值进入审核统计。
- 复查结果可作为失控事件的验证依据。

---

## 10. 质控资料与批号流程

### 10.1 项目发现

- 首次收到未知项目码时自动建立“待配置项目”。
- 操作者可将其映射为本地 Assay。
- 未配置前保存数据，但不计算统计和规则。
- 原始项目码与本地项目的对应关系写入 `AssayAlias`，不得只保存在界面配置或内存缓存中。
- 项目单位与目标单位不一致时默认进入待配置状态，不允许静默换算。
- 经验证的单位换算必须建立版本化 `UnitAlias`，同时保存原始值和规范化值。

### 10.2 质控品匹配

匹配优先级：

1. 质控品 ID。
2. 质控品名称 + 批号。
3. 质控架和孔位映射。
4. 人工配置别名。

无法唯一匹配时进入待配置队列，不得猜测水平。
人工匹配结果必须写入 `QcSampleMapping`，记录匹配字段、优先级、生效时间和操作者。

### 10.3 靶值建立

支持：

- 厂家靶值手工录入。
- CSV/XLSX 导入。
- 实验室建立值。
- 同行组统计导入。

实验室建立值向导：

1. 至少20个有效质控点。
2. 显示原始分布、异常点和初步统计。
3. 异常点只能标记排除并填写原因。
4. 生成新的 `QcTargetVersion` 草稿。
5. 确认后设定生效时间。
6. 旧目标版本自动结束，但历史结果不重新归属。

靶值导入流程：

1. 选择明确版本的 CSV/XLSX 模板。
2. 计算并保存源文件 SHA-256。
3. 只读预检全部行，不立即写库。
4. 显示新增、更新、重复、冲突和错误行。
5. 操作者确认后在单个事务中提交。
6. 任一行失败则整批回滚。
7. 已提交批次如需撤销，只能通过新版本纠正，不能删除已生效历史。

任何导入模板均须包含模板版本、项目码、单位、质控批号、水平、靶值、SD、来源和生效时间。

### 10.4 新旧批号平行验证

- 同项目、同水平展示新旧批号配对结果。
- 输出均值差、Bias%、CV 和回归结果。
- 可生成批号验证 PDF。
- 批号通过后才允许设为当前批号。

### 10.5 有效期与库存提醒

- 默认提前30天、14天和7天提醒。
- 到期批号自动转为 Expired。
- 到期数据仍可查看，不得删除。
- 允许维护库存数量，但本模块不承担完整耗材库存管理。

### 10.6 质控频率与漏做提醒

支持以下策略：

- 每班至少指定次数和指定水平。
- 每自然日或自定义时间窗。
- 每个检测批次。
- 校准完成后。
- 维护完成后。
- 试剂换批后。
- 质控品换批后。

处理规则：

- 每次质控结果和操作事件到达后重新计算 `QcScheduleState`。
- 时间窗结束但未满足要求时进入 `Overdue`。
- `GraceMinutes` 内显示即将过期警告，超过后按项目门控配置处理。
- 补做质控可以满足当前窗口，但不得修改历史窗口的漏做事实。
- 班次和本地时间计算统一通过注入的 `TimeProvider` 和仪器时区执行。

---

## 11. 患者数据质控

### 11.1 数据进入条件

- 仅处理 `SPM-11=P`。
- 仅处理最终数值结果。
- 项目必须启用患者数据质控。
- 结果必须符合配置的截断和分组条件。
- 不保存患者姓名和明文 ID。

### 11.2 支持算法

- MA：移动平均。
- WMA：加权移动平均。
- EMA：指数移动平均。
- EWMA：指数加权移动平均控制图。
- Moving Median：移动中位数。
- p Chart：正常/异常或超过阈值比例。
- Delta Check：具有稳定 PatientHash 时的前后结果差异。
- SDI 和分组偏移趋势。

### 11.3 配置项

- 窗口点数或时间窗口。
- Lambda 和权重。
- 上下截断限。
- 上下报警限。
- 样本类型、年龄段、性别和来源分组。
- 极端值排除。
- 是否纳入复查结果。

### 11.4 基线生命周期

每个 `PatientQcProfile` 必须绑定版本化基线：

1. `Draft`：配置尚未完成。
2. `WarmingUp`：持续采集数据但不产生正式失控报警。
3. `Active`：达到最小样本量且经确认后生效。
4. `Retired`：被新基线替代，仅供历史计算和报告使用。

默认要求：

- 最小样本量、最小覆盖天数和分组条件由项目配置。
- 基线建立期间显示试算控制限，但必须标记“未批准”。
- 方法、单位或项目映射变化时强制建立新基线。
- 试剂换批、重大校准或维护后默认进入观察状态；是否重建基线由项目策略决定。
- 基线切换不得重新解释旧患者质控点。
- 患者数据乱序到达时按检测时间重算受影响窗口，并生成新的评估版本。

### 11.5 隐私

- `PatientHash = HMACSHA256(InstallationSecret, PID-3)`。
- 安装密钥由 DPAPI 保护。
- 禁止以 SampleId 替代 PatientHash 进行跨次差值。
- 导出患者质控数据时只允许输出聚合值和脱敏键。

---

## 12. 质量门控与患者结果队列

### 12.1 门控状态

- `Unknown`
- `InControl`
- `Warning`
- `OutOfControl`
- `Overdue`
- `Suspended`

### 12.2 门控判断

`IQcGateService` 根据以下信息返回项目级决策：

- 仪器和项目。
- 患者结果检测时间。
- 当前质控状态。
- 质控有效期和频率。
- 项目门控模式。
- 是否存在未关闭的失控事件。

每次门控变化同时更新当前 `QcGateState` 并追加 `QcGateStateHistory`。历史状态必须能够回答任意患者结果在其检测时间点为什么被允许或阻断。

### 12.3 三种模式

#### MonitorOnly

- 患者结果正常处理。
- 写入警告日志。
- 在驾驶舱显示风险数量。

#### ManualRelease

- 只阻断相关项目。
- 将最小必要回写载荷加密存入 `PendingPatientResult`。
- 操作者填写放行理由后执行原有 LIS 回写。
- 放行操作写审计日志。

#### HardBlock

- 相关项目必须等待质控恢复。
- 强制覆盖需要填写原因。
- 后续启用角色权限后，强制覆盖仅允许主管角色。
- 质控恢复只将 GateState 更新为 InControl，不自动释放此前已阻断的患者结果。
- 默认由操作者检查阻断期间、患者结果数量和恢复质控证据后批量放行。
- 可预留 `AutoReleaseAfterRecovery` 配置，但默认关闭，启用时必须有明确审计和回滚策略。

### 12.4 队列要求

- 仪器不要求 ACK 时，不向仪器伪造失败响应。
- 阻断结果不得丢弃。
- 同一患者项目只能写回一次。
- 回写成功、失败、重试和取消均有状态及审计记录。
- 程序重启后继续显示并处理未完成队列。
- 每个待放行项目保存独立幂等键，不以整条 OUL 消息作为唯一处理单位。

### 12.5 现有 LIS 回写改造要求

当前 `LisDbWriter.ExecuteWriteBackAsync` 在一个事务中遍历整条消息的所有项目。接入门控时必须拆分为：

1. App 层逐项目取得 `QcGateDecision`。
2. Allowed 项目形成允许写回集合。
3. Held 项目分别写入 `PendingPatientResult`。
4. `LisDbWriter` 只接收允许集合，并使用项目级幂等键。
5. 允许集合仍可在一个 SQL Server 事务中提交。
6. 后续释放 Held 项目时复用同一个项目级写回命令，防止重复写库。

不得在 `LisDbWriter` 内直接调用图表、规则或 SQLite 服务，门控编排属于 App 应用层。

---

## 13. 失控处置工作流

### 13.1 状态

```text
Open → Investigating → Corrected → Verified → Closed
```

### 13.2 自动创建

拒绝级规则触发时：

- 自动创建或合并同项目、同批号的开放事件。
- 记录所有触发规则和相关质控点。
- 将质量门控更新为 OutOfControl。
- 发送托盘、声音和页面提醒。

### 13.3 原因分类

- 质控品。
- 试剂。
- 校准。
- 仪器。
- 环境。
- 操作。
- 数据录入。
- 未知。

### 13.4 纠正措施

- 重测质控。
- 重新校准。
- 更换试剂。
- 更换质控品。
- 仪器维护。
- 联系厂商。
- 排除录入错误。
- 其他。

### 13.5 关闭条件

- 填写原因或说明无法确定。
- 填写纠正措施。
- 至少关联一个验证结果或填写无验证说明。
- 质量门控恢复策略已执行。
- 记录操作者和关闭时间。

首版免登录时使用 Windows 用户作为操作者。

---

## 14. UI 信息架构

### 14.1 主导航

将现有简单 TabControl 改为左侧导航壳：

1. 实时质控
2. 结果工作台
3. 质控图
4. 统计分析
5. 患者数据质控
6. 质控品与批号
7. 质控计划与频率
8. 失控处置
9. 报告中心
10. 数据与备份
11. 接口设置
12. 接口服务
13. 消息日志

现有页面应先提取为 UserControl，再嵌入新壳，不应在同一次提交中重写现有业务逻辑。

### 14.2 实时质控驾驶舱

顶部筛选：

- 日期。
- 仪器/模块。
- 项目。
- 质控品批号。
- 水平。

状态卡：

- 今日质控次数。
- 在控项目。
- 警告项目。
- 失控项目。
- 漏做/过期项目。
- 待审核点。
- 待配置数据。
- 待放行患者结果。
- 即将过期批号。

下方展示：

- 最近失控事件。
- 项目状态矩阵。
- 仪器在线状态。
- 最近24小时质控趋势。
- 当前班次/时间窗即将到期的质控任务。

### 14.3 结果工作台

表格列：

- 检测时间。
- 仪器/模块。
- 项目。
- 质控品。
- 批号。
- 水平。
- 结果。
- 单位。
- 靶值。
- SD。
- Z 分数。
- 规则。
- 状态。
- 试剂批号。
- 复查标志。
- 审核状态。
- 备注。

支持：

- 分页、排序和组合筛选。
- 详情抽屉。
- 接受、排除、标记无效。
- 查看原始消息。
- 跳转失控事件。
- 批量导出。

### 14.4 质控图工作区

默认 Levey-Jennings 图：

- 靶值实线。
- ±1SD 细线。
- ±2SD 黄色警戒线。
- ±3SD 红色拒绝线。
- 正常、警告、失控、排除和复查使用不同点形及文字。
- 垂直显示校准、维护、试剂换批和质控换批事件。
- 鼠标悬停显示完整数据。
- 点选后同步定位数据表。
- 支持缩放、平移、范围选择、重置和 PNG 导出。

其他图表：

- 多水平 Z 分数图。
- Youden 图。
- 直方图和箱线图。
- 均值/SD/CV/Bias/Sigma 趋势。
- EWMA/CUSUM。
- 新旧批号比较。
- 多仪器比较。
- Bland-Altman。

### 14.5 质控计划与频率

- 按仪器、项目和水平展示当前班次/时间窗的完成情况。
- 显示 Required、Completed、DueAt、GraceUntil 和 Overdue 状态。
- 支持日历、列表和项目矩阵三种视图。
- 可配置每班、每日、每批和事件触发策略。
- 变更策略时展示对当前未结束窗口的影响，确认后生成新版本。
- 历史漏做记录只允许补充说明，不允许改为“已按时完成”。

### 14.6 视觉规范

- 背景使用浅灰白，主要操作使用蓝色。
- 绿色表示在控，黄色表示警告，红色表示失控，灰色表示排除。
- 任何状态不得只依赖颜色，必须同时显示图形或文字。
- 数值列使用等宽数字。
- 支持键盘操作和清晰焦点。
- 图表旁必须提供等价数据表。
- 默认窗口适配 1366×768，最低支持 1180×700。

---

## 15. 报告与数据输出

### 15.1 报告类型

- 每日质控报告。
- 周报。
- 月度质控报告。
- 年度汇总。
- 失控处理报告。
- 新旧批号验证报告。
- Sigma 分析报告。
- 测量不确定度报告。
- 同行组/室间质评导入报告。
- EQA 轮次评价和纠正措施报告。
- 患者数据质控报告。
- 审计报告。

### 15.2 月报必须包含

- 实验室、仪器、项目、质控品、批号和水平。
- 靶值和 SD。
- 原始结果列表。
- Levey-Jennings 图。
- 原始均值、SD、CV。
- 排除失控点后的均值、SD、CV。
- 累计均值、SD、CV。
- Bias 和 Sigma。
- 规则违规列表。
- 排除点及原因。
- 失控事件和纠正措施。
- 生成者、生成时间、审核信息和文件哈希。

### 15.3 输出格式

- PDF：正式归档和打印。
- XLSX：统计和原始数据。
- CSV：系统间交换。
- PNG：单张图表。
- JSON：完整备份/未来 API 交换，不作为普通用户默认入口。

报告生成时必须保存 `ReportSnapshot`，以后重新打开应显示生成当时的数据和配置，而不是按最新配置重新计算。

---

## 16. 安全、隐私与审计

### 16.1 信任边界

以下输入一律视为不可信：

- HL7 消息。
- CSV/XLSX 文件。
- 手工输入。
- 备份文件。
- 未来局域网 API。

必须限制消息、字段、文件和文本长度。

### 16.2 数据保护

- 所有 SQL 参数化。
- 患者明文标识不得写入 QC 主表。
- 首次运行生成随机256位安装密钥环，使用 Windows DPAPI `LocalMachine` 作用域保护，并依靠数据目录 ACL 限制读取。
- 每条 AES-GCM 密文保存 `KeyId`、`KeyVersion`、Nonce、Tag 和算法版本，禁止依赖进程内默认值推断。
- 原始 QC 报文、阻断队列敏感载荷、附件和备份包使用 AES-GCM。
- 备份包包含 SHA-256 校验和、密钥版本和格式版本。
- 密钥轮换时生成新 ActiveKey，旧密钥转为 Retired 但继续保留用于读取历史数据。
- 数据目录只授予指定本地用户组和管理员访问。
- 诊断模式如需记录患者原始 HL7，必须显式开启、限时、加密并显示隐私警告。

### 16.3 日志脱敏与现有日志迁移

当前 `FileLogSink` 会把 `RawHl7` 和回写 SQL 预览直接写入 `%LocalAppData%\MaglumiAnalyzerDemo\logs\`。建设质控模块时必须先完成：

- 引入 `IMessageLogPolicy`，根据 Q/P 类型决定日志策略。
- `SPM-11=Q`：普通文本日志只记录摘要；完整原文进入加密消息存储。
- `SPM-11=P`：默认删除 PID 姓名、明文患者号、样本号和其他直接标识，只保留消息类型、项目数、状态和关联 ID。
- SQL 预览不得输出明文 PatNo、SampleNo、姓名或连接串。
- 完整诊断日志只允许在显式诊断模式下生成，必须加密并设置自动失效时间。
- 升级时扫描已有明文日志，向用户显示风险提示；提供“加密归档”或“保留不处理”选择，不得静默删除历史文件。

日志脱敏必须在写文件前完成，而不是依靠 UI 隐藏。

### 16.4 可移植恢复密钥

- 系统必须提供“导出恢复密钥”功能，生成受用户口令保护的 `.qckey` 文件。
- `.qckey` 包含读取当前及历史备份所需的密钥环副本，使用 PBKDF2-HMAC-SHA256 派生密钥和 AES-GCM 加密；Salt、迭代次数、Nonce、Tag 和格式版本写入文件头。
- 实施时应依据当时有效的安全建议确定最低迭代次数，禁止在代码中使用不可升级的固定旧参数。
- 新电脑恢复时先导入 `.qckey`，验证后重新使用新电脑 DPAPI 保护。
- 未导出恢复密钥时，界面持续显示“仅可在本机恢复”的高优先级提醒。
- 恢复口令不可写入配置、日志或数据库。
- 每次密钥轮换后必须提示重新导出恢复密钥。

### 16.5 审计

下列操作必须审计：

- 新建和修改项目、批号、目标和规则。
- 手工录入和导入。
- 接受、排除和恢复质控点。
- 新建、修改和关闭失控事件。
- 人工放行和强制覆盖。
- 报告生成。
- 备份和恢复。
- 设置修改。

审计记录不得由普通业务功能删除或编辑。
审计 MAC 密钥来自安装密钥环，任何审计验证失败都必须将系统状态标记为 `AuditIntegrityWarning`，但不得自动删除或重写可疑记录。
HMAC 输入使用字段顺序固定、UTF-8、无多余空白的规范化 JSON，保证不同进程和版本可重复验证。

---

## 17. 备份、恢复与可靠性

### 17.1 自动备份

- 每日首次空闲时执行在线备份。
- 数据库迁移前强制备份。
- 手工支持立即备份。
- 默认保留30个日备份、12个月备份和5个年备份。
- 删除旧备份前先确认至少存在一个最近成功且通过校验的备份。
- 自动备份使用当前 ActiveKey；备份头记录 KeyVersion。
- 每月至少一次使用恢复密钥执行只读验证，确认备份可在非当前 DPAPI 环境下解密。

### 17.2 恢复

恢复向导：

1. 选择备份文件。
2. 验证密码、版本和哈希。
3. 检查本机密钥环是否包含备份 KeyVersion；缺少时要求导入 `.qckey`。
4. 展示备份日期、数据库版本和记录数量。
5. 停止质控写入。
6. 备份当前数据库。
7. 恢复到临时文件。
8. 执行 `integrity_check` 和审计 MAC 链验证。
9. 原子替换正式文件。
10. 重新打开并验证关键记录数。

任何一步失败都恢复原数据库。

### 17.3 异常降级

- SQLite 写入通过单一有界 `Channel<DatabaseWriteCommand>` 串行化；读取继续使用独立短连接。
- SQLite 暂时锁定：采用有限次数、指数退避和随机抖动重试。
- 数据库不可用或写入队列满：写入加密本地暂存队列并持续报警。
- 暂存文件包含顺序号、消息哈希、KeyVersion 和校验 MAC；恢复后按顺序重放并依赖幂等键去重。
- 磁盘空间不足：停止非必要导出，继续尝试保存关键消息并高优先级报警。
- 图表或报告失败不得影响质控结果持久化。
- UI 崩溃不得终止后台 TCP 监听和数据入库。
- 全部时间相关服务通过注入的 `TimeProvider` 获取当前时间，禁止在 Core 中直接调用 `DateTime.Now`。
- 延迟或乱序质控消息按检测时间重新评估受影响窗口，并创建新评估批次。

---

## 18. 公共接口

```csharp
public interface IQcIngestionService
{
    Task<QcIngestionResult> IngestAsync(
        QcIngestionCommand command,
        CancellationToken cancellationToken = default);
}

public interface IQcRuleEngine
{
    QcEvaluationResult Evaluate(QcEvaluationContext context);
}

public interface IQcStatisticsService
{
    QcStatisticsResult Calculate(QcSeries series);
}

public interface IPatientQcService
{
    Task<PatientQcEvaluationResult> IngestAndEvaluateAsync(
        PatientQcInput input,
        CancellationToken cancellationToken = default);
}

public interface IQcGateService
{
    Task<QcGateDecision> DecideAsync(
        QcGateRequest request,
        CancellationToken cancellationToken = default);
}

public interface IQcScheduleService
{
    Task<QcScheduleEvaluationResult> RecalculateAsync(
        QcScheduleTrigger trigger,
        CancellationToken cancellationToken = default);
}

public interface IQualityGoalService
{
    Task<QualityGoalVersion?> ResolveAsync(
        long instrumentAssayId,
        DateTimeOffset measuredAt,
        CancellationToken cancellationToken = default);
}

public interface IQcIncidentService
{
    Task<QcIncident> OpenOrMergeAsync(
        QcViolationSet violations,
        CancellationToken cancellationToken = default);
}

public interface IQcReportService
{
    Task<GeneratedReport> GenerateAsync(
        QcReportRequest request,
        CancellationToken cancellationToken = default);
}

public interface IQcBackupService
{
    Task<BackupResult> BackupAsync(
        BackupRequest request,
        CancellationToken cancellationToken = default);

    Task<RestoreValidationResult> ValidateRestoreAsync(
        string backupPath,
        CancellationToken cancellationToken = default);
}

public interface IMessageLogPolicy
{
    SanitizedLogPayload CreatePayload(ResultEnvelope envelope);
}

public interface IAuditIntegrityService
{
    Task<AuditVerificationResult> VerifyAsync(
        CancellationToken cancellationToken = default);
}

public interface IRecoveryKeyService
{
    Task<RecoveryKeyExportResult> ExportAsync(
        RecoveryKeyExportRequest request,
        CancellationToken cancellationToken = default);

    Task<RecoveryKeyImportResult> ImportAsync(
        RecoveryKeyImportRequest request,
        CancellationToken cancellationToken = default);
}

public interface IActorContext
{
    ActorIdentity Current { get; }
}
```

接口不得返回 WPF 控件、SQLite 连接或 SQL Server 类型。
`ResultEnvelope` 只能出现在 App 层的协议适配、日志策略和应用编排接口中，不能作为 Qc.Core 领域服务参数。

---

## 19. 可观测性

系统必须能够回答：

1. 某条质控消息是否收到、解析、入库和评估成功？
2. 某个项目为什么是 Warning/OutOfControl？
3. 某条患者结果为什么被允许、警告或阻断？
4. 最近一次备份是否有效？

结构化事件至少包括：

- `qc_message_received`
- `qc_message_duplicate`
- `qc_message_parse_failed`
- `qc_observation_stored`
- `qc_target_missing`
- `qc_rule_violated`
- `qc_incident_opened`
- `qc_gate_changed`
- `patient_result_held`
- `patient_result_released`
- `qc_backup_completed`
- `qc_backup_failed`

所有事件包含 `CorrelationId`，不得记录患者姓名、密码、连接串或未脱敏患者号。

驾驶舱运行状态应显示：

- 最后一次仪器消息时间。
- 最后一次质控入库时间。
- 数据库状态。
- 未处理暂存消息数。
- 最近备份时间。
- 待处理失控和待放行数量。

---

## 20. 实施阶段与任务

开发必须按垂直切片推进，每个阶段完成后保持程序可编译、可运行。

### 阶段 0：测试与工程基础

- [ ] 新增 Core、Persistence 和测试项目。
- [ ] 引入依赖注入和应用生命周期。
- [ ] 保持现有功能行为不变。
- [ ] 为当前 HL7 解析建立回归测试。
- [ ] 注入 `TimeProvider`，禁止 Core 直接读取系统时间。
- [ ] 建立新质控页面使用 MVVM、旧页面保持原行为的功能开关。

验收：

```powershell
dotnet restore
dotnet build MaglumiAnalyzerDemo.sln
dotnet test MaglumiAnalyzerDemo.sln
```

### 阶段 1：完整协议解析

- [ ] 先编写 SPM/OBX/SID/NTE 解析失败测试。
- [ ] 扩展结果模型。
- [ ] 完成序号关联、时间和数值解析。
- [ ] 增加重复、缺字段和非数值测试。
- [ ] 实现消息规范化哈希和 Q/P 原始消息存储策略。
- [ ] 在改造质控功能前先完成现有 `FileLogSink` 患者日志脱敏。

验收：

- 文档中的质控示例能完整解析。
- 单个错误 OBX 不影响其他有效结果。
- 现有 TSREQ/OML 行为不变。
- 默认文件日志中不存在患者姓名、明文患者号和完整患者 HL7。

### 阶段 2：SQLite 最小闭环

- [ ] 实现迁移、连接工厂和基础仓储。
- [ ] 建立 Instrument、Assay、Alias、UnitAlias、QcLot、SampleMapping、Target、QualityGoal、Schedule、Message、Run、Observation。
- [ ] 打通 `OUL^R22(Q) → 入库 → 查询`。
- [ ] 增加幂等和事务测试。
- [ ] 实现单写入队列、加密暂存和顺序重放。

验收：

- 未配置 ZKLIS 时可保存质控结果。
- 重复消息只保存一次。
- 程序重启后数据仍可查询。
- 数据库临时不可用后可从加密暂存队列恢复。

### 阶段 3：首张质控图

- [ ] 实现目标配置和匹配。
- [ ] 实现均值、SD、CV 和 Z 分数。
- [ ] 实现 TEa/QualityGoal 版本选择和 Sigma 基础计算。
- [ ] 建立结果工作台和 Levey-Jennings 图。
- [ ] 图表与数据表联动。

验收：

- 选择项目、批号和日期即可查看完整图表。
- 图表、数据表和导出值一致。
- 缺目标数据明确显示待配置。

### 阶段 4：规则和失控闭环

- [ ] 以测试驱动实现每条 Westgard 规则。
- [ ] 实现 Sigma 推荐规则配置种子和人工确认流程。
- [ ] 保存评估批次和违规项。
- [ ] 自动建立失控事件。
- [ ] 实现接受、排除、纠正和关闭流程。
- [ ] 实现状态驾驶舱。

验收：

- 每条规则都有黄金数据集。
- 排除点不会被删除。
- 重算会保留旧评估批次。

### 阶段 5：批号、报告和备份

- [ ] 质控品、批号、有效期和建立值向导。
- [ ] 新旧批号比较。
- [ ] 测量不确定度配置、快照和报告。
- [ ] PDF/XLSX/CSV/PNG 输出。
- [ ] 报告快照。
- [ ] 自动备份、恢复向导、密钥轮换和 `.qckey` 恢复密钥导入导出。
- [ ] CSV/XLSX 导入预检、预览和事务提交。

验收：

- 月报字段齐全。
- 恢复后数据、统计和报告哈希一致。
- 使用 `.qckey` 可在另一台测试电脑完成恢复验证。

### 阶段 6：质量门控

- [ ] 实现项目级 GateState 和追加式 GateStateHistory。
- [ ] 接入现有患者结果回写。
- [ ] 实现 MonitorOnly、ManualRelease、HardBlock。
- [ ] 实现待放行队列和幂等释放。
- [ ] 将现有整消息写回编排拆分为项目级允许项和阻断项。

验收：

- 失控项目按配置被提示或阻断。
- 同一消息中的其他项目继续处理。
- 重启后待放行队列不丢失。
- 质控恢复后 Held 项目默认仍需人工确认，不会自动写回。

### 阶段 7：患者数据质控

- [ ] 实现脱敏数据入口。
- [ ] 实现 MA/WMA/EMA/EWMA/Median/p Chart。
- [ ] PID-3 可用时实现 Delta Check。
- [ ] 建立患者质控配置、基线版本、预热状态和图表。

验收：

- QC 数据库和导出中不存在患者姓名或明文患者号。
- 算法结果通过固定测试数据验证。

### 阶段 8：高级分析与硬化

- [ ] Sigma、Youden、CUSUM、同行导入、多仪器和 Bland-Altman。
- [ ] PeerGroupSnapshot、EQA 轮次/结果和纠正措施。
- [ ] 加密、HMAC 审计链、审计检查点和诊断日志脱敏。
- [ ] 百万级数据性能优化。
- [ ] 故障注入和断电恢复测试。
- [ ] 实机联调和用户验收。

---

## 21. 测试计划

### 21.1 单元测试

- 所有统计公式。
- 所有 Westgard 规则。
- 各规则边界值、跨水平范围、目标版本切换和乱序数据。
- 目标版本选择。
- QualityGoal/TEa 版本选择和测量不确定度。
- 质控品匹配。
- 项目别名、质控别名和单位转换。
- 质控频率、班次、宽限期和 Overdue。
- 门控状态机。
- GateStateHistory 和恢复后人工放行。
- 患者脱敏和患者质控算法。
- 患者基线 Draft/WarmingUp/Active/Retired 状态。
- 报告数据模型。
- 使用 FakeTimeProvider 验证全部时间相关行为。

### 21.2 SQLite 集成测试

- 使用临时文件数据库，不以纯内存数据库代替 WAL 场景。
- 测试迁移、事务、约束和索引。
- 测试重复消息。
- 测试并发读写。
- 测试备份和恢复。
- 测试单写入队列和加密暂存重放。
- 测试 HMAC 审计链和审计检查点。
- 测试密钥轮换和旧密钥读取。
- 测试 `.qckey` 在新测试环境中的恢复。

### 21.3 应用集成测试

- 模拟 TCP/MLLP 发送质控 OUL。
- 验证从消息到 SQLite、规则、事件和 UI 通知的完整链路。
- 模拟 LIS 未配置。
- 模拟数据库暂时不可用。
- 模拟质控失控后患者结果到达。
- 验证患者消息只产生脱敏日志，质控消息原文进入加密存储。
- 验证同一患者 OUL 中 Allowed 与 Held 项目可分别处理。
- 模拟延迟、乱序和精确重复消息。
- 验证 CSV/XLSX 导入预检失败时数据库无部分写入。

### 21.4 UI 验收

- 数据为空、加载中、错误和正常状态。
- 日期、项目、批号和水平筛选。
- 图表缩放、点选和导出。
- 失控处置流程。
- 报告预览和打印。
- 键盘操作及高 DPI。

### 21.5 性能目标

使用至少100万条质控/脱敏患者记录：

- 常用驾驶舱查询不超过2秒。
- 单项目常用时间范围图表首次加载不超过1秒。
- 大数据图表采用查询聚合或抽稀，不一次性渲染全部点。
- 单条 OUL 正常入库和规则判断目标小于200毫秒。
- UI 不得因数据库和报告任务冻结。

---

## 22. 验收标准

模块完成必须同时满足：

- [ ] 无 ZKLIS 配置时可独立运行。
- [ ] 质控 OUL 可完整解析和幂等入库。
- [ ] SQLite 数据可备份、恢复和迁移。
- [ ] `.qckey` 可在不同测试电脑恢复加密备份。
- [ ] 患者 HL7 和回写 SQL 默认日志完成脱敏。
- [ ] Levey-Jennings 图与原始数据一致。
- [ ] Westgard 规则通过全部黄金测试。
- [ ] 质控频率、Overdue 和班次判断通过时间模拟测试。
- [ ] TEa/QualityGoal 与质控靶值独立版本化。
- [ ] 测量不确定度在组件完整时可生成版本化快照。
- [ ] 失控事件具备完整处置闭环。
- [ ] 月报包含原始、排除后和累计统计。
- [ ] 患者质控数据完成脱敏。
- [ ] 三级质量门控全部可验证。
- [ ] Held 项目在质控恢复后默认不会自动写回。
- [ ] 所有关键操作均有审计记录。
- [ ] HMAC 审计链和检查点验证成功。
- [ ] 百万级数据达到性能目标。
- [ ] `dotnet build` 和 `dotnet test` 全部成功。
- [ ] 完成真实仪器至少一次完整联调。

---

## 23. 明确不做或延后

- 首版不让多台电脑直接共享 SQLite 文件。
- 首版不建设云端同行组服务。
- 首版不自动对接国家或省级室间质评平台。
- 首版不要求账号登录，但必须保留升级接口。
- 不删除或覆盖原始质控结果。
- 不允许质控规则直接替代实验室主管的专业判断。
- 不在缺少实机证据时猜测质控水平或项目映射。

---

## 24. 风险与缓解

| 风险 | 影响 | 缓解措施 |
|---|---|---|
| 实机 HL7 与文档不一致 | 解析失败或字段错位 | 保存加密原文；解析容错；先用真实消息建立测试夹具 |
| 仪器不发送质控水平 | 无法自动匹配目标 | 使用 ControlId、名称、批号、架位和人工别名匹配 |
| 目标或 SD 配置错误 | 产生错误失控判断 | 版本化、双重确认、审计和生效时间 |
| SQLite 文件损坏 | 历史数据丢失 | WAL、FULL 同步、自动备份、完整性检查和恢复演练 |
| 电脑损坏且未导出恢复密钥 | 加密备份无法跨机恢复 | 首次运行持续提醒导出 `.qckey`；月度跨环境恢复验证 |
| 质控阻断影响业务 | 延迟患者结果 | 默认 MonitorOnly；按项目启用；保留人工覆盖 |
| 患者数据泄露 | 隐私风险 | 不保存姓名和明文 ID；HMAC；加密暂存和日志脱敏 |
| 历史 FileLogSink 明文日志 | 升级后仍残留患者信息 | 升级扫描、风险提示、加密归档；不静默删除 |
| 错误单位换算 | 质控统计和规则错误 | 默认拒绝单位不一致；仅允许版本化、验证后的 UnitAlias |
| 系统时间或仪器时间错误 | 连续规则和 Overdue 判断错误 | 仪器时区、时钟偏差校验、TimeProvider 和时间质量标记 |
| 同行/EQA 文件来源不可靠 | 产生错误偏倚或 SDI | 保存提供方、文件哈希和导入批次；预检后人工确认 |
| 图表数据过多 | UI 卡顿 | 分页、按范围查询、聚合和抽稀 |
| 免登录审计力度不足 | 无法确认真实操作者 | 首版记录 Windows 用户；架构预留完整角色和签名 |

---

## 25. 开发纪律

后续实现必须遵循：

1. 先写失败测试，再写规则、统计和协议代码。
2. 按本文阶段逐步实现，每个阶段保持可编译、可运行。
3. 单次任务尽量不超过5个文件。
4. 数据库迁移、公共接口和新增依赖必须单独评审。
5. 不把大规模旧代码重构与质控功能混在同一提交。
6. 每个垂直切片完成后运行：

```powershell
dotnet build MaglumiAnalyzerDemo.sln
dotnet test MaglumiAnalyzerDemo.sln
```

7. 提交信息使用：

```text
test: add QC parser fixtures
feat: persist QC observations in SQLite
feat: add Levey-Jennings chart
feat: evaluate Westgard rules
feat: add QC incident workflow
```

8. 新功能未完成时必须通过功能开关隐藏，默认不得影响现有 LIS 接口。

---

## 26. 开发启动检查表

未来正式启动模块开发前，先完成：

- [ ] 收集至少10份真实质控 `OUL^R22` 原文。
- [ ] 确认各质控水平在 SPM 中的实际编码。
- [ ] 确认 SID 的真实试剂批号和瓶号格式。
- [ ] 确认复查结果 OBX-20 的实际值。
- [ ] 获取仪器项目码、项目名和单位列表。
- [ ] 确认质控品厂家、批号、水平和靶值来源。
- [ ] 确认每个项目的 TEa/质量目标来源及生效策略。
- [ ] 确认实验室需要启用的 Westgard 规则。
- [ ] 确认班次、每天、每批及事件触发的质控频率。
- [ ] 确认初期仅使用 MonitorOnly 门控。
- [ ] 确认 ProgramData 目录和备份磁盘容量。
- [ ] 确认患者脱敏质控明细保留期限。
- [ ] 盘点现有 `%LocalAppData%\MaglumiAnalyzerDemo\logs\` 明文日志。
- [ ] 确认恢复密钥保管人、保管位置和跨机恢复演练流程。
- [ ] 为项目建立 Git 仓库或确认正式代码仓库位置。

完成上述检查后，从“阶段 0：测试与工程基础”开始实施。

---

## 27. 调研与参考资料

> 核对日期：2026-07-21。未来启动开发时应重新确认标准状态、产品版本和依赖许可证。

### 27.1 规范

- [WS/T 641-2026《临床检验定量测定室内质量控制》正式文本](https://wjw.fujian.gov.cn/jggk/csxx/jhsyjtfzczcfgc/gzdt_37901/202606/P020260618620447136718.pdf)
  - 2026-05-25 发布。
  - 2026-11-01 实施；截至本文日期尚未正式实施。
  - 用于 Levey-Jennings、Z 分数、Youden、Sigma 规则选择、月度统计、失控处理和患者数据质控设计。
- WS/T 641-2018：作为 2026-11-01 前的现有运行参考。
- ISO 15189：医学实验室质量和能力要求。
- CLSI C24：定量测量程序统计质量控制原则。

### 27.2 规则与产品参考

- [Westgard Rules 官方说明](https://westgard.com/westgard-rules.html)
- [Bio-Rad Unity Real Time 参考指南](https://www.bio-rad.com/sites/default/files/2025-03/Q-1717-qc-URT2-Ref-Guide.pdf)
- Roche cobas infinity laboratory solution User Assistance 的 QC Review、结果历史、批号审核和接受/拒绝流程。
- [Thermo Fisher LabLink 360 Dashboard 示例](https://documents.thermofisher.com/TFS-Assets/CDD/Flyers/LabLink-360-Interactive-Dashboard_CDD-FR-MTL-0687-EN%20%283%29%20%281%29.pdf)

### 27.3 开发组件

- [CommunityToolkit.Mvvm 官方文档](https://learn.microsoft.com/zh-cn/dotnet/communitytoolkit/mvvm/)
- [ScottPlot WPF Quickstart](https://scottplot.net/quickstart/wpf/)
- Microsoft.Data.Sqlite 官方文档。
- ClosedXML 官方文档。
- PDFsharp/MigraDoc 官方文档。

---

## 28. 文档变更记录

| 日期 | 变更 |
|---|---|
| 2026-07-21 | 建立本地独立质控中心完整开发计划 |
| 2026-07-21 | 明确 CommunityToolkit.Mvvm、ScottPlot.WPF 和保留旧页面的增量迁移策略 |
| 2026-07-21 | 补充质控频率、别名/单位映射、QualityGoal、测量不确定度、同行/EQA 数据模型 |
| 2026-07-21 | 补充患者日志脱敏、可移植恢复密钥、HMAC 审计链和加密暂存 |
| 2026-07-21 | 补充门控历史、恢复后人工放行、患者基线生命周期和可靠性测试 |
