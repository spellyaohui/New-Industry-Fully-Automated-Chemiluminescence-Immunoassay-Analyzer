# 新产业 MAGLUMI 机内扫码 LIS 接口

本仓库为 **新产业全自动化学发光免疫分析仪** 与院内 **ZKLIS** 的 HL7/MLLP 双向接口（WPF，.NET 8）。

## 目录

| 路径 | 说明 |
|------|------|
| `MaglumiAnalyzerDemo/` | 解决方案源码、README、联调说明 |
| `Docs/` | 版本说明、GitHub 上传规则 |
| `scripts/` | GitHub Release 脚本 |

## 快速开始

```powershell
cd MaglumiAnalyzerDemo
dotnet build MaglumiAnalyzerDemo.sln -c Release
dotnet run --project src\MaglumiDemo.App\MaglumiDemo.App.csproj
```

详细说明见 [MaglumiAnalyzerDemo/README.md](MaglumiAnalyzerDemo/README.md)。

## 配置与安全

- ZKLIS 连接串仅在程序界面配置，加密保存在本机 `%LocalAppData%\MaglumiAnalyzerDemo\settings.json`，**勿提交仓库**。
- 上传与发版流程见 [Docs/GitHub上传规则.md](Docs/GitHub上传规则.md)。
