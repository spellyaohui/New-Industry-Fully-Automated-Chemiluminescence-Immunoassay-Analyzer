# 新产业全自动化学发光免疫分析仪 — GitHub 上传规则

## 一、目的与适用范围

本文档约束**本仓库**（新产业 MAGLUMI 机内扫码 LIS 接口 / `MaglumiAnalyzerDemo`）向 GitHub 提交、推送与 Release 的流程，确保：

- 只上传源码与设计文档，不上传医院环境凭据、真实患者数据或本机构内网信息；
- 提交与发布文案统一使用中文；
- 与仓库内脚本 `scripts\create-github-release.ps1` 保持一致。

不覆盖现场部署、ZKLIS 账号开通、仪器网络改配等运行侧操作；现场步骤见 `MaglumiAnalyzerDemo\联调测试说明.md`。

## 二、仓库约定（固定项）

| 项 | 本仓库约定 |
|----|------------|
| GitHub 远程仓库 | HTTPS：`https://github.com/spellyaohui/New-Industry-Fully-Automated-Chemiluminescence-Immunoassay-Analyzer.git` |
| | SSH：`git@github.com:spellyaohui/New-Industry-Fully-Automated-Chemiluminescence-Immunoassay-Analyzer.git` |
| 仓库根目录 | 含 `MaglumiAnalyzerDemo\`、`Docs\`、`scripts\` 的目录 |
| 解决方案 | `MaglumiAnalyzerDemo\MaglumiAnalyzerDemo.sln` |
| 默认分支 | `main`（首次初始化仓库时建议采用此名） |
| 主说明文档 | `MaglumiAnalyzerDemo\README.md` |
| 联调文档 | `MaglumiAnalyzerDemo\联调测试说明.md` |
| 版本说明 | `Docs\版本更新说明_YYYY-MM-DD.md`（每次上传前新建或更新） |
| 发布脚本 | 在仓库根目录执行：`pwsh .\scripts\create-github-release.ps1` |
| 技术栈 | .NET 8、WPF、Windows；HL7/MLLP 与 ZKLIS（SQL Server）只读/回写 |

发布脚本会自动在 `Docs\` 下查找最新的 `版本更新说明_*.md` 推断标签（如 `v2026-07-26-update`）并创建或更新 GitHub Release。

## 三、敏感信息与禁止入库（强制）

### 1. 绝不允许进入 Git 的内容

- **ZKLIS / SQL Server 连接串**（含服务器名、实例名、库名、账号、密码、`TrustServerCertificate` 等完整串）
- 本机运行时配置：`%LocalAppData%\MaglumiAnalyzerDemo\settings.json`（内含 DPAPI 加密的连接串，仍属凭据）
- **运行日志**：`%LocalAppData%\MaglumiAnalyzerDemo\logs\`（含 HL7 原文、体检号、姓名等）
- 密钥、证书、`.pfx`、私钥、VPN/跳板机账号、GitHub Token 明文
- 编译产物与 IDE 缓存：`bin\`、`obj\`、`.vs\`、`*.user`、`PublishOutputs.*`
- 从医院导出的工单截图、抓包、含真实 `PatNo`/姓名的调试记录（除非已脱敏）

### 2. 文档与代码中的连接串写法

说明文档、版本说明、Issue、Release 正文中**只使用占位符**，不得粘贴现场真实连接串。

**允许写入仓库的示例（占位）：**

```text
Server=<SQL主机或实例>;Database=ZKLIS;User Id=<只读或业务账号>;Password=<由现场配置>;TrustServerCertificate=True;Encrypt=False;
```

或分字段说明：

| 字段 | 说明 |
|------|------|
| `Server` | 现场 SQL 地址，文档中写 `<SQL主机>` |
| `Database` | 一般为 `ZKLIS`，若院方有别名仅写在现场运维文档，不入库 |
| `User Id` / `Password` | 由检验科/信息科发放，**永不提交** |
| 程序内默认值 | `InterfaceSettings` 中仅为本地开发模板（空密码 + `127.0.0.1`），不得改成现场地址后提交 |

程序在界面填写连接串后，由 `SettingsStore` 加密写入 `%LocalAppData%`，该文件路径**不得**复制进仓库。

### 3. 提交前敏感自查命令

在仓库根目录执行（PowerShell）：

```powershell
git status
git diff
```

重点检索（若命中真实值，必须先脱敏再提交）：

```powershell
git diff | Select-String -Pattern 'Password=|User Id=|Data Source=|Server=[^<]' 
```

文档中禁止出现：真实内网 IP、真实职工姓名与体检号组合、真实 `SectionNo`/`EquipNo` 与医院名称绑定的运维表（除非院方书面同意公开）。

### 4. 建议的 `.gitignore`（仓库根目录）

若尚未添加，应在根目录创建 `.gitignore`，至少包含：

```gitignore
# .NET
**/bin/
**/obj/
**/.vs/
*.user
*.suo

# 本地配置与日志（勿提交）
**/settings.json
**/logs/

# 发布临时文件
PublishOutputs.*
*.pubxml.user
```

本地仅自己使用的忽略规则可写入 `.git\info\exclude`，不必改共享 `.gitignore`。

## 四、强制流程规则

### 1. 优先使用统一发布脚本

推送代码并打好标签后，在仓库根目录执行：

```powershell
pwsh .\scripts\create-github-release.ps1
```

需要指定文档或标签时：

```powershell
pwsh .\scripts\create-github-release.ps1 -DocPath "Docs\版本更新说明_2026-07-26.md" -Tag "v2026-07-26-update"
```

依赖：`git`、`gh`（`gh auth login` 完成后再发布）。

### 2. 提交前先写版本说明

路径：`Docs\版本更新说明_YYYY-MM-DD.md`

建议包含：

- 本次功能/修复项（如 HL7 消息、LIS 查询、结果回写、UI）
- 影响的模块（`MaglumiDemo.Protocol` / `MaglumiDemo.App`）
- 现场联调核对项（端口、PatNo 查询键、通道绑定）
- 是否需更新 `README` 或 `联调测试说明`

### 3. 行为或部署方式变更时同步主文档

若改动涉及安装方式、默认端口、消息类型、ZKLIS 表依赖或联调步骤，须同步更新：

- `MaglumiAnalyzerDemo\README.md`
- 必要时 `MaglumiAnalyzerDemo\联调测试说明.md`

### 4. 文案语言

本仓库统一使用**中文**：Git 提交说明、Release 标题与正文、版本更新说明。

### 5. `git add` 使用白名单

禁止使用：

```powershell
git add .
git add -A
```

推荐按路径添加，例如：

```powershell
git add MaglumiAnalyzerDemo\src\MaglumiDemo.App\Services\LisTcpServer.cs
git add MaglumiAnalyzerDemo\src\MaglumiDemo.Protocol\Hl7Message.cs
git add Docs\版本更新说明_2026-07-26.md
git add MaglumiAnalyzerDemo\README.md
```

添加后用 `git status` 确认**未** staged `bin\`、`obj\`、`settings.json`、日志或 `.env`。

## 五、标准上传顺序

1. `git status` — 确认改动范围。
2. 新建或更新 `Docs\版本更新说明_YYYY-MM-DD.md`。
3. 按需更新 `README.md` / `联调测试说明.md`。
4. 按第三节做敏感信息与 `.gitignore` 自查。
5. 白名单 `git add`。
6. `git commit -m "feat: …"` 或 `fix:` / `docs:` 等简短中文说明。
7. `git push origin main`（或当前功能分支，合并后再推 `main`）。
8. 执行 `pwsh .\scripts\create-github-release.ps1` 创建/更新 Release。

**示例（仅源码与文档）：**

```powershell
cd "D:\Trae\WPF\中科类\检验科接口\新产业全自动化学发光免疫分析仪"
git status
dotnet build MaglumiAnalyzerDemo\MaglumiAnalyzerDemo.sln -c Release
git add MaglumiAnalyzerDemo\src\MaglumiDemo.App\MainWindow.xaml.cs Docs\版本更新说明_2026-07-26.md
git commit -m "fix: 修正 TSREQ 查询键映射说明"
git push origin main
pwsh .\scripts\create-github-release.ps1
```

## 六、.NET / WPF 构建检查

上传前建议在本地通过编译，避免将明显无法构建的代码推送到 `main`：

```powershell
cd MaglumiAnalyzerDemo
dotnet restore
dotnet build MaglumiAnalyzerDemo.sln -c Release
```

若 Release 需要附带可执行文件：

1. 使用 `dotnet publish` 生成发布目录；
2. **不要**把含现场 `settings.json` 的目录打进压缩包；
3. 通过 GitHub Release 附件上传时，在 Release 说明中写明运行环境与 ZKLIS 账号需现场配置。

本仓库发布脚本默认**只**同步版本说明到 Release，不自动上传 `bin`；是否附带上传产物由发版人按院方要求决定。

## 七、临时文件与研发草稿

默认不入库：

- 一次性 SQL、抓包 `.pcap`、仪器导出 Excel
- `docs\superpowers\` 下仅供个人推演且含真实数据的草稿（提交前须脱敏）
- 本机路径下的测试脚本

任务结束后删除或加入 `.git\info\exclude`，保持 `git status` 干净。

## 八、禁止事项

- 跳过版本说明直接 push / 发 Release
- 中英文混用提交信息与 Release 标题
- `git add .` / `git add -A`
- 提交连接串、日志、`settings.json`、含真实患者信息的 HL7 样例
- 未安装或未登录 `gh` 时假装“已发版”（应先 `gh auth login`）
- 将 `InterfaceSettings` 或文档中的占位符改成现场真实地址/密码后提交

## 九、发布完成后记录

建议记下：

- 本次 commit SHA
- GitHub Release URL
- 是否已推送到 `main`
- 现场是否还需手工拷贝程序或配置连接串（连接串**仅**在现场界面或 `%LocalAppData%` 配置，不写进仓库）

最后再次执行：

```powershell
git status
```

确认工作区无未处理的敏感文件或误添加的 `bin`/`obj`。

## 十、首次初始化 GitHub 仓库（可选）

若本地尚未 `git init`，在仓库根目录：

```powershell
git init -b main
git add .gitignore Docs\GitHub上传规则.md scripts\ MaglumiAnalyzerDemo\ --dry-run
# 确认 dry-run 列表无 bin/obj/settings 后再真正 add
git remote add origin https://github.com/spellyaohui/New-Industry-Fully-Automated-Chemiluminescence-Immunoassay-Analyzer.git
# 若已配置 SSH 密钥，也可：git remote add origin git@github.com:spellyaohui/New-Industry-Fully-Automated-Chemiluminescence-Immunoassay-Analyzer.git
```

`git add` 前务必先配置好第四节、第三节中的 `.gitignore`，并完成一次 `git status` 人工核对。

---

后续凡“上传 GitHub”“发版”“提交并发布”，默认按本文档执行。若与医院信息安全规定冲突，**以院方规定为准**，且仍不得将真实连接串与患者数据提交到公开或院外托管仓库。
