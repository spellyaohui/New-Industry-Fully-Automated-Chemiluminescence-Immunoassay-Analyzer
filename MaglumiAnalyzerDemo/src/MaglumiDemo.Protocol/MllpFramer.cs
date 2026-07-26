using System.Text;

namespace MaglumiDemo.Protocol;

/// <summary>
/// 新产业 MAGLUMI HL7 MLLP 帧封装/解封装。
/// 协议规定：起始符 0x0B（SB），结束符 0x1C（EB），回车 0x0D，消息体 UTF-8。
/// </summary>
public static class MllpFramer
{
    public const byte StartBlock = 0x0B;
    public const byte EndBlock = 0x1C;
    public const byte CarriageReturn = 0x0D;

    public static byte[] Wrap(string hl7Message)
    {
        var body = Encoding.UTF8.GetBytes(NormalizeSegments(hl7Message));
        var frame = new byte[body.Length + 3];
        frame[0] = StartBlock;
        Buffer.BlockCopy(body, 0, frame, 1, body.Length);
        frame[^2] = EndBlock;
        frame[^1] = CarriageReturn;
        return frame;
    }

    public static string Unwrap(byte[] frame)
    {
        if (frame.Length < 3 || frame[0] != StartBlock)
            throw new InvalidOperationException("无效的 MLLP 帧：缺少起始符 0x0B");

        var endIndex = Array.IndexOf(frame, EndBlock, 1);
        if (endIndex < 0)
            throw new InvalidOperationException("无效的 MLLP 帧：缺少结束符 0x1C");

        return Encoding.UTF8.GetString(frame, 1, endIndex - 1);
    }

    public static bool TryExtractFrame(List<byte> buffer, out byte[]? frame)
    {
        frame = null;
        if (buffer.Count < 3)
            return false;

        var start = buffer.IndexOf(StartBlock);
        if (start < 0)
            return false; // 不在此清空：可能是 ASTM ENQ/STX，交由上层处理

        if (start > 0)
            buffer.RemoveRange(0, start);

        var end = buffer.IndexOf(EndBlock, 1);
        if (end < 0)
            return false;

        if (buffer.Count <= end + 1)
            return false;

        var length = end + 2;
        frame = buffer.Take(length).ToArray();
        buffer.RemoveRange(0, length);
        return true;
    }

    private static string NormalizeSegments(string hl7Message)
    {
        var lines = hl7Message
            .Replace("\r\n", "\r")
            .Replace("\n", "\r")
            .Split('\r', StringSplitOptions.RemoveEmptyEntries);
        return string.Join('\r', lines);
    }
}
