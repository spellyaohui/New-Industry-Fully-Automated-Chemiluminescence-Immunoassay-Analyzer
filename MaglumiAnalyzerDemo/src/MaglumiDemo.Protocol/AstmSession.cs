using System.Text;

namespace MaglumiDemo.Protocol;

/// <summary>
/// ASTM E1394 会话控制与简单帧提取（新产业 MAGLUMI 文档 2.x）。
/// 仪器先发 ENQ，LIS 必须回 ACK，否则约数秒后判定断开并重连。
/// </summary>
public static class AstmSession
{
    public const byte Enq = 0x05;
    public const byte Ack = 0x06;
    public const byte Stx = 0x02;
    public const byte Etx = 0x03;
    public const byte Eot = 0x04;
    public const byte Nak = 0x15;
    public const byte Cr = 0x0D;

    public static byte[] AckBytes { get; } = [Ack];

    /// <summary>
    /// 处理缓冲区中的 ENQ/EOT 等单字节控制符，返回需要写出的应答（通常是 ACK）。
    /// </summary>
    public static bool TryConsumeControl(List<byte> buffer, out byte[]? response, out string? note)
    {
        response = null;
        note = null;
        if (buffer.Count == 0)
            return false;

        var b = buffer[0];
        if (b == Enq)
        {
            buffer.RemoveAt(0);
            response = AckBytes;
            note = "收到 ASTM <ENQ>，已回 <ACK>（会话握手）";
            return true;
        }

        if (b == Eot)
        {
            buffer.RemoveAt(0);
            response = AckBytes;
            note = "收到 ASTM <EOT>，已回 <ACK>";
            return true;
        }

        if (b == Ack || b == Nak)
        {
            buffer.RemoveAt(0);
            note = b == Ack ? "收到 ASTM <ACK>" : "收到 ASTM <NAK>";
            return true;
        }

        return false;
    }

    /// <summary>
    /// 提取 &lt;STX&gt;...&lt;ETX&gt; 帧（不含外层 ENQ/EOT）。
    /// </summary>
    public static bool TryExtractFrame(List<byte> buffer, out byte[]? frame)
    {
        frame = null;
        if (buffer.Count < 2)
            return false;

        var start = buffer.IndexOf(Stx);
        if (start < 0)
            return false;

        if (start > 0)
        {
            // 保留控制符给 TryConsumeControl；其它前缀记录后丢弃
            buffer.RemoveRange(0, start);
        }

        var end = buffer.IndexOf(Etx, 1);
        if (end < 0)
            return false;

        var length = end + 1;
        frame = buffer.Take(length).ToArray();
        buffer.RemoveRange(0, length);
        return true;
    }

    public static string FrameToText(byte[] frame)
    {
        if (frame.Length < 2)
            return string.Empty;
        // 去掉 STX/ETX
        var from = frame[0] == Stx ? 1 : 0;
        var to = frame[^1] == Etx ? frame.Length - 1 : frame.Length;
        if (to <= from)
            return string.Empty;
        return Encoding.ASCII.GetString(frame, from, to - from);
    }

    public static string ToHexPreview(byte[] data, int maxBytes = 64)
    {
        var n = Math.Min(data.Length, maxBytes);
        var sb = new StringBuilder(n * 3);
        for (var i = 0; i < n; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(data[i].ToString("X2"));
        }
        if (data.Length > maxBytes)
            sb.Append($" ...(+{data.Length - maxBytes}B)");
        return sb.ToString();
    }

    public static string DescribeByte(byte b) => b switch
    {
        Enq => "ENQ",
        Ack => "ACK",
        Stx => "STX",
        Etx => "ETX",
        Eot => "EOT",
        Nak => "NAK",
        0x0B => "SB(MLLP)",
        0x1C => "EB(MLLP)",
        _ => $"0x{b:X2}"
    };
}
