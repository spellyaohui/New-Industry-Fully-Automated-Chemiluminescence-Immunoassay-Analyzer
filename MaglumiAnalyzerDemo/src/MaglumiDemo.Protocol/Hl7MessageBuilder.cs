namespace MaglumiDemo.Protocol;

/// <summary>
/// 根据新产业 MAGLUMI《联网接口说明》构建 HL7 消息。
/// </summary>
public static class Hl7MessageBuilder
{
    public const string DeviceName = "MAGLUMI X8";
    public const string LisName = "LIS";

    public static string BuildTsreq(
        string sampleId,
        string rackId = "",
        string position = "",
        string priority = "0",
        string messageControlId = "1")
    {
        var now = DateTime.Now.ToString("yyyyMMddHHmmss");
        var qpdSample = $"{sampleId}^^{rackId}^{position}";
        return string.Join('\r', new[]
        {
            $"MSH|^~\\&|{DeviceName}||{LisName}||{now}||TSREQ|{messageControlId}|P|2.5|||NE|NE||UTF-8",
            $"QPD|TSREQ||{qpdSample}|{priority}",
            "RCP|I||R|"
        });
    }

    /// <summary>
    /// 示例 OML^O33（库未命中时回退）。
    /// </summary>
    public static string BuildSampleOml(string sampleId, string messageControlId = "1")
    {
        var now = DateTime.Now.ToString("yyyyMMddHHmmss");
        return string.Join('\r', new[]
        {
            $"MSH|^~\\&|{LisName}||{DeviceName}||{now}||OML^O33|{messageControlId}|P|2.5|||NE|NE||UTF-8",
            "PID|1||DEMO001||张三||19900101|M||||||||||||||||||||||||||||||35^1",
            $"SPM|1|{sampleId}^^^^||0|||||||P||||||||",
            $"ORC|NW||||||0||{now}|||",
            "OBR|1|||FT3^",
            "OBR|2|||FT4^"
        });
    }

    /// <summary>
    /// 空项目清单 OML^O33（未命中工单或本机无可做项目时使用）。
    /// </summary>
    public static string BuildEmptyOml(
        string sampleId,
        string messageControlId = "1",
        string patientName = "",
        string patNo = "")
    {
        var now = DateTime.Now.ToString("yyyyMMddHHmmss");
        var pidPat = string.IsNullOrWhiteSpace(patNo) ? sampleId : patNo;
        var name = string.IsNullOrWhiteSpace(patientName) ? "" : patientName;
        return string.Join('\r', new[]
        {
            $"MSH|^~\\&|{LisName}||{DeviceName}||{now}||OML^O33|{messageControlId}|P|2.5|||NE|NE||UTF-8",
            $"PID|1||{pidPat}||{name}||||||||||||||||||||||||||||||||^1",
            $"SPM|1|{sampleId}^^^^||0|||||||P||||||||",
            $"ORC|NW||||||0||{now}|||"
        });
    }

    /// <summary>
    /// 根据 LIS 工单构建 OML^O33。无项目时不下发默认 OBR（由调用方决定空清单或 DEMO 回退）。
    /// </summary>
    public static string BuildOmlFromWorkOrder(
        string sampleId,
        string messageControlId,
        string patientName,
        string sex,
        double? age,
        string patNo,
        IEnumerable<(string Code, string Name)> orderedItems)
    {
        var now = DateTime.Now.ToString("yyyyMMddHHmmss");
        var sexCode = NormalizeSex(sex);
        var agePart = age.HasValue ? $"{(int)age.Value}^1" : "^1";

        var lines = new List<string>
        {
            $"MSH|^~\\&|{LisName}||{DeviceName}||{now}||OML^O33|{messageControlId}|P|2.5|||NE|NE||UTF-8",
            $"PID|1||{patNo}||{patientName}|||{sexCode}||||||||||||||||||||||||||||||{agePart}",
            $"SPM|1|{sampleId}^^^^||0|||||||P||||||||",
            $"ORC|NW||||||0||{now}|||"
        };

        var seq = 0;
        foreach (var item in orderedItems)
        {
            seq++;
            var shortName = string.IsNullOrWhiteSpace(item.Code) ? item.Name : item.Code;
            lines.Add($"OBR|{seq}|||{shortName}^");
        }

        return string.Join('\r', lines);
    }

    /// <summary>
    /// 构建 OUL^R22 检验结果（常规或质控）。
    /// </summary>
    public static string BuildOulResult(
        string sampleId,
        string patientName = "张三",
        bool isQc = false,
        string messageControlId = "1")
    {
        var now = DateTime.Now.ToString("yyyyMMddHHmmss");
        var start = DateTime.Now.AddMinutes(-5).ToString("yyyyMMddHHmmss");

        string spm;
        if (isQc)
        {
            // 质控：2.1 质控品名称 / 2.2 批号 / 2.3 质控品ID / 2.4 质控架 / 2.5 孔位，样本作用 Q
            spm = $"SPM|1|QC1^1001^#2020030301#^C01^4||0|||||||Q||||||||";
        }
        else
        {
            spm = $"SPM|1|{sampleId}^^^A006^2||0|||||||P||||||||";
        }

        return string.Join('\r', new[]
        {
            $"MSH|^~\\&|{DeviceName}||{LisName}||{now}||OUL^R22|{messageControlId}|P|2.5|||NE|NE||UTF-8",
            spm,
            $"ORC|NW||||||0||{now}|||",
            "OBR|1|||FT4",
            $"OBX|1||FT4||9.2|pg/mL|8.90-45.00|HH|||F|||{start}||||Module1^{DeviceName}|{now}|0|0",
            "SID|1|1212|1212|",
            "NTE|1",
            "OBR|2|||FT3",
            $"OBX|2||FT3||3.5|pg/mL|2.30-4.20|N|||F|||{start}||||Module1^{DeviceName}|{now}|0|0",
            "SID|2|1213|1213|",
            "NTE|2"
        });
    }

    private static string NormalizeSex(string sex)
    {
        if (string.IsNullOrWhiteSpace(sex))
            return "U";
        var s = sex.Trim();
        if (s is "1" or "M" or "Male" or "男")
            return "M";
        if (s is "2" or "F" or "Female" or "女")
            return "F";
        return "U";
    }
}
