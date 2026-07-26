namespace MaglumiDemo.App.Models;

/// <summary>
/// 接口配置：小组 + 仪器是核心，通道绑定只读 LIS。
/// 双向通讯与结果回写为内置能力，始终启用。
/// </summary>
public sealed class InterfaceSettings
{
    public int SectionNo { get; set; }
    public int EquipNo { get; set; }
    public int ListenPort { get; set; } = 5100;
    public string ConnectionString { get; set; } =
        "Server=<SQL主机>;Database=ZKLIS;User Id=<账号>;Password=<密码>;TrustServerCertificate=True;Encrypt=False;";

    /// <summary>机内扫码查询键：默认 PatNo（体检号）。</summary>
    public string SampleQueryKey { get; set; } = "PatNo";

    /// <summary>启动后自动开始 TCP 监听。</summary>
    public bool AutoStartListener { get; set; } = true;

    public string SectionDisplayName { get; set; } = string.Empty;
    public string EquipDisplayName { get; set; } = string.Empty;

    public InterfaceSettings Clone() => new()
    {
        SectionNo = SectionNo,
        EquipNo = EquipNo,
        ListenPort = ListenPort,
        ConnectionString = ConnectionString,
        SampleQueryKey = SampleQueryKey,
        AutoStartListener = AutoStartListener,
        SectionDisplayName = SectionDisplayName,
        EquipDisplayName = EquipDisplayName
    };
}
