namespace MaglumiDemo.Protocol;

public sealed class ParsedResultItem
{
    public string SampleId { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string Sex { get; set; } = string.Empty;
    public string SampleRole { get; set; } = "P";
    public string TestMode { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;
    public string MessageControlId { get; set; } = string.Empty;
    public bool IsQc => string.Equals(SampleRole, "Q", StringComparison.OrdinalIgnoreCase);
    public List<ResultItem> Items { get; set; } = new();
}

public sealed class ResultItem
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public string ReferenceRange { get; set; } = string.Empty;
    public string AbnormalFlag { get; set; } = string.Empty;
}

public static class Hl7ResultParser
{
    /// <summary>
    /// 解析 OUL^R22 结果消息。
    /// </summary>
    public static ParsedResultItem ParseOul(Hl7Message message)
    {
        var spm = message.GetSegments("SPM").FirstOrDefault();
        var sampleIdField = spm?.GetField(2) ?? string.Empty;
        var sampleId = sampleIdField.Split('^')[0];
        var sampleRole = spm?.GetField(11) ?? "P";

        var result = new ParsedResultItem
        {
            MessageType = message.MessageType,
            MessageControlId = message.MessageControlId,
            SampleId = sampleId,
            PatientName = message.GetField("PID", 5)?.Replace("^", "") ?? string.Empty,
            Sex = message.GetField("PID", 8) ?? string.Empty,
            SampleRole = sampleRole,
            TestMode = sampleRole.Equals("Q", StringComparison.OrdinalIgnoreCase) ? "质控" : "常规"
        };

        foreach (var obx in message.GetSegments("OBX"))
        {
            var identifier = obx.GetField(3) ?? string.Empty;
            var parts = identifier.Split('^');
            var shortName = parts.Length > 0 ? parts[0] : identifier;

            result.Items.Add(new ResultItem
            {
                Code = shortName,
                Name = shortName,
                Value = obx.GetField(5) ?? string.Empty,
                Unit = obx.GetField(6) ?? string.Empty,
                ReferenceRange = obx.GetField(7) ?? string.Empty,
                AbnormalFlag = obx.GetField(8) ?? string.Empty
            });
        }

        return result;
    }

    /// <summary>
    /// 从 TSREQ 的 QPD-3.1 提取样本号（机内扫码值，通常为体检号 PatNo）。
    /// </summary>
    public static string? GetTsreqSampleId(Hl7Message message)
    {
        var ctx = GetTsreqContext(message);
        return ctx?.SampleId;
    }

    /// <summary>
    /// 解析 TSREQ 的 QPD：样本 ID / 样本架 ID / 孔位。
    /// </summary>
    public static TsreqContext? GetTsreqContext(Hl7Message message)
    {
        if (!message.MessageType.StartsWith("TSREQ", StringComparison.OrdinalIgnoreCase))
            return null;

        var qpd3 = message.GetField("QPD", 3);
        if (string.IsNullOrWhiteSpace(qpd3))
            return null;

        var parts = qpd3.Split('^');
        return new TsreqContext
        {
            SampleId = parts.Length > 0 ? parts[0] : string.Empty,
            RackId = parts.Length > 2 ? parts[2] : string.Empty,
            Position = parts.Length > 3 ? parts[3] : string.Empty
        };
    }
}

/// <summary>TSREQ 查询参数。</summary>
public sealed class TsreqContext
{
    public string SampleId { get; set; } = string.Empty;
    public string RackId { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
}
