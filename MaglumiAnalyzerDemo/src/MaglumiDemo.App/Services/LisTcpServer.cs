using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using MaglumiDemo.App.Models;
using MaglumiDemo.Protocol;

namespace MaglumiDemo.App.Services;

/// <summary>
/// LIS TCP 服务端：机内扫码 TSREQ → 查工单 → RequestItem∩EquipItem 下发 OML；
/// 接收 OUL^R22 通道映射后回写 RequestItem。
/// </summary>
public sealed class LisTcpServer : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, TcpClient> _clients = new();
    private readonly ChannelMappingCache _channelCache;
    private readonly FileLogSink _fileLog;
    private InterfaceSettings _settings;
    private LisDbReader? _dbReader;
    private LisDbWriter? _resultWriter;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Task? _acceptTask;

    public event Action<LogEntry>? LogReceived;
    public event Action<ParsedResultItem>? ResultReceived;
    public event Action<IReadOnlyList<MappedResultLine>>? MappingPreviewReceived;
    public event Action<bool>? RunningChanged;

    public LisTcpServer(InterfaceSettings settings, ChannelMappingCache channelCache, FileLogSink? fileLog = null)
    {
        _settings = settings.Clone();
        _channelCache = channelCache;
        _fileLog = fileLog ?? new FileLogSink();
        RefreshDbReader();
    }

    public bool IsRunning => _listener != null;
    public int Port { get; private set; }
    public FileLogSink FileLog => _fileLog;

    public void ApplySettings(InterfaceSettings settings)
    {
        _settings = settings.Clone();
        RefreshDbReader();
    }

    private void RefreshDbReader()
    {
        _dbReader = string.IsNullOrWhiteSpace(_settings.ConnectionString)
            ? null
            : new LisDbReader(_settings.ConnectionString);
        _resultWriter = string.IsNullOrWhiteSpace(_settings.ConnectionString)
            ? null
            : new LisDbWriter(_settings.ConnectionString);
    }

    public async Task StartAsync(int? portOverride = null, CancellationToken cancellationToken = default)
    {
        if (IsRunning)
            await StopAsync();

        if (_settings.SectionNo <= 0 || _settings.EquipNo <= 0)
            throw new InvalidOperationException("请先在「接口设置」中配置检验小组和仪器");

        Port = portOverride ?? _settings.ListenPort;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _listener = new TcpListener(IPAddress.Any, Port);
        _listener.Start();
        RunningChanged?.Invoke(true);

        Emit(LogDirection.Info, "LIS",
            $"服务已启动 端口={Port} 小组={_settings.SectionNo}({_settings.SectionDisplayName}) " +
            $"仪器={_settings.EquipNo}({_settings.EquipDisplayName}) 查询键={_settings.SampleQueryKey} 通道缓存={_channelCache.Count}");

        _acceptTask = Task.Run(() => AcceptLoopAsync(_cts.Token), _cts.Token);
        await Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        try
        {
            _cts?.Cancel();
        }
        catch { /* ignore */ }

        try
        {
            _listener?.Stop();
        }
        catch { /* ignore */ }
        _listener = null;

        foreach (var kv in _clients.ToArray())
        {
            try { kv.Value.Close(); } catch { /* ignore */ }
            _clients.TryRemove(kv.Key, out _);
        }

        if (_acceptTask != null)
        {
            try { await _acceptTask.WaitAsync(TimeSpan.FromSeconds(3)); }
            catch { /* ignore timeout/cancel */ }
        }

        try { _cts?.Dispose(); } catch { /* ignore */ }
        _cts = null;
        _acceptTask = null;

        try { RunningChanged?.Invoke(false); } catch { /* ignore */ }
        Emit(LogDirection.Info, "LIS", "服务已停止");
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && _listener != null)
        {
            try
            {
                var client = await _listener.AcceptTcpClientAsync(token);
                var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
                var clientId = Guid.NewGuid().ToString("N")[..8];
                _clients[clientId] = client;
                Emit(LogDirection.Info, "LIS", $"仪器已连接: {endpoint}");
                _ = Task.Run(async () =>
                {
                    try { await HandleClientAsync(clientId, client, token); }
                    catch (Exception ex) { Emit(LogDirection.Error, "LIS", $"客户端任务异常: {ex.Message}"); }
                }, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex) when (token.IsCancellationRequested || _listener == null)
            {
                Emit(LogDirection.Info, "LIS", $"接受循环结束: {ex.SocketErrorCode}");
                break;
            }
            catch (Exception ex)
            {
                Emit(LogDirection.Error, "LIS", $"接受连接失败: {ex.Message}");
                if (token.IsCancellationRequested || _listener == null)
                    break;
                try { await Task.Delay(200, token); } catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task HandleClientAsync(string clientId, TcpClient client, CancellationToken token)
    {
        var endpoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        var buffer = new List<byte>();
        var readBuffer = new byte[8192];

        try
        {
            // 关闭 Nagle，便于立刻回 ACK
            client.NoDelay = true;
            using var stream = client.GetStream();
            while (!token.IsCancellationRequested && client.Connected)
            {
                var read = await stream.ReadAsync(readBuffer.AsMemory(0, readBuffer.Length), token);
                if (read == 0)
                    break;

                var chunk = new byte[read];
                Buffer.BlockCopy(readBuffer, 0, chunk, 0, read);
                Emit(LogDirection.Info, endpoint,
                    $"收原始 {read}B: {AstmSession.ToHexPreview(chunk)} " +
                    $"[首字节={AstmSession.DescribeByte(chunk[0])}]");

                buffer.AddRange(chunk);
                await DrainBufferAsync(stream, buffer, endpoint, token);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Emit(LogDirection.Error, "LIS", $"处理连接异常 [{endpoint}]: {ex.Message}");
        }
        finally
        {
            _clients.TryRemove(clientId, out _);
            client.Close();
            Emit(LogDirection.Info, "LIS", $"仪器已断开: {endpoint}");
        }
    }

    /// <summary>
    /// 先处理 ASTM 握手/帧，再处理 HL7 MLLP；避免把 ENQ 当垃圾清掉导致仪器 2 秒超时重连。
    /// </summary>
    private async Task DrainBufferAsync(NetworkStream stream, List<byte> buffer, string endpoint, CancellationToken token)
    {
        var guard = 0;
        while (buffer.Count > 0 && guard++ < 1000)
        {
            // 1) ASTM 控制符 ENQ/EOT/ACK
            if (AstmSession.TryConsumeControl(buffer, out var ctrlResp, out var note))
            {
                if (!string.IsNullOrEmpty(note))
                    Emit(LogDirection.Info, endpoint, note!);
                if (ctrlResp is { Length: > 0 })
                {
                    await stream.WriteAsync(ctrlResp, token);
                    await stream.FlushAsync(token);
                    Emit(LogDirection.Outbound, endpoint,
                        $"发原始 {ctrlResp.Length}B: {AstmSession.ToHexPreview(ctrlResp)}");
                }
                continue;
            }

            // 2) ASTM 数据帧 <STX>...<ETX>
            if (buffer.Count > 0 && buffer[0] == AstmSession.Stx
                && AstmSession.TryExtractFrame(buffer, out var astmFrame) && astmFrame != null)
            {
                var text = AstmSession.FrameToText(astmFrame);
                Emit(LogDirection.Inbound, endpoint,
                    "收到 ASTM 帧（仪器可能配置为 ASTM 而非 HL7）", text.Replace('\r', '\n'));

                // 文档要求：收到后立即 ACK，否则仪器认为 LIS 断开
                await stream.WriteAsync(AstmSession.AckBytes, token);
                await stream.FlushAsync(token);
                Emit(LogDirection.Outbound, endpoint, "发 ASTM <ACK>（确认收到数据帧）");

                Emit(LogDirection.Error, "LIS",
                    "当前接口仅完整实现 HL7。请在仪器端将联网协议改为 HL7；" +
                    "若必须用 ASTM，需另开 ASTM 询问/结果解析。");
                continue;
            }

            // 3) HL7 MLLP <0x0B>...<0x1C><0x0D>
            if (MllpFramer.TryExtractFrame(buffer, out var mllpFrame) && mllpFrame != null)
            {
                var hl7 = MllpFramer.Unwrap(mllpFrame);
                await ProcessMessageAsync(stream, hl7, endpoint, token);
                continue;
            }

            // 4) 缓冲区开头既不是控制符也不是 STX/MLLP：记日志后丢掉 1 字节，避免卡死
            if (buffer.Count > 0)
            {
                var hasMllp = buffer.IndexOf(MllpFramer.StartBlock) >= 0;
                var hasStx = buffer.IndexOf(AstmSession.Stx) >= 0;
                var hasEnq = buffer.IndexOf(AstmSession.Enq) >= 0;
                if (hasMllp || hasStx || hasEnq)
                    break; // 等更多字节凑帧

                var junk = buffer[0];
                buffer.RemoveAt(0);
                Emit(LogDirection.Info, endpoint,
                    $"丢弃无法识别字节 {AstmSession.DescribeByte(junk)}");
            }
        }
    }

    private async Task ProcessMessageAsync(NetworkStream stream, string hl7, string endpoint, CancellationToken token)
    {
        var message = Hl7Message.Parse(hl7);
        var msgType = message.MessageType;
        var controlId = message.MessageControlId;

        Emit(LogDirection.Inbound, endpoint,
            $"收到 {msgType} [小组{_settings.SectionNo}/仪器{_settings.EquipNo}]", hl7);

        if (msgType.StartsWith("TSREQ", StringComparison.OrdinalIgnoreCase))
        {
            await HandleTsreqAsync(stream, message, controlId, endpoint, token);
            return;
        }

        if (msgType.StartsWith("OUL", StringComparison.OrdinalIgnoreCase))
        {
            await HandleOulAsync(message);
            return;
        }

        Emit(LogDirection.Info, "LIS", $"未处理的消息类型: {msgType}");
    }

    private async Task HandleTsreqAsync(NetworkStream stream, Hl7Message message, string controlId, string endpoint, CancellationToken token)
    {
        var ctx = Hl7ResultParser.GetTsreqContext(message);
        var sampleId = ctx?.SampleId ?? string.Empty;
        if (string.IsNullOrWhiteSpace(sampleId))
        {
            Emit(LogDirection.Error, "LIS", "TSREQ 未包含扫码样本 ID，忽略");
            return;
        }

        if (ctx != null && (!string.IsNullOrEmpty(ctx.RackId) || !string.IsNullOrEmpty(ctx.Position)))
        {
            Emit(LogDirection.Info, "LIS",
                $"机内扫码 样本ID={sampleId} 架号={ctx.RackId} 孔位={ctx.Position}");
        }
        else
        {
            Emit(LogDirection.Info, "LIS", $"机内扫码 样本ID={sampleId}");
        }

        WorkOrderInfo? order = null;
        try
        {
            if (_dbReader != null)
            {
                order = await _dbReader.FindWorkOrderAsync(
                    _settings.SectionNo,
                    sampleId,
                    _settings.SampleQueryKey,
                    token);
            }
        }
        catch (Exception ex)
        {
            Emit(LogDirection.Error, "LIS", $"查询工单失败(小组{_settings.SectionNo}/{sampleId}): {ex.Message}");
        }

        string oml;
        if (order == null)
        {
            Emit(LogDirection.Error, "LIS",
                $"未找到工单 SectionNo={_settings.SectionNo} {_settings.SampleQueryKey}={sampleId}，回空 OML");
            oml = Hl7MessageBuilder.BuildEmptyOml(sampleId, controlId);
        }
        else
        {
            // RequestItem ∩ EquipItem：仅下发本机通道可做的项目，码用 ItemCode
            var machineItems = new List<(string Code, string Name)>();
            var skipped = 0;
            foreach (var item in order.Items)
            {
                if (_channelCache.TryGetByItemNo(item.ItemNo, out var binding) && binding != null
                    && !string.IsNullOrWhiteSpace(binding.ItemCode))
                {
                    machineItems.Add((
                        binding.ItemCode.Trim(),
                        string.IsNullOrWhiteSpace(binding.ItemCName) ? item.ItemName : binding.ItemCName));
                }
                else
                {
                    skipped++;
                }
            }

            if (machineItems.Count == 0)
            {
                Emit(LogDirection.Info, "LIS",
                    $"工单命中 {order.PatientName} 内部样本={order.SampleNo}，但本机 EquipNo={_settings.EquipNo} 无通道可做项目（工单项目={order.Items.Count}，跳过={skipped}），回空 OML");
                oml = Hl7MessageBuilder.BuildEmptyOml(
                    sampleId, controlId, order.PatientName, order.PatNo);
            }
            else
            {
                // SPM 回显仪器扫到的码，不用内部短 SampleNo
                oml = Hl7MessageBuilder.BuildOmlFromWorkOrder(
                    sampleId,
                    controlId,
                    order.PatientName,
                    order.SexText,
                    order.Age,
                    string.IsNullOrWhiteSpace(order.PatNo) ? sampleId : order.PatNo,
                    machineItems);

                Emit(LogDirection.Info, "LIS",
                    $"工单命中 {order.PatientName} 扫码={sampleId} 内部样本={order.SampleNo} " +
                    $"下发本机项目={machineItems.Count}（跳过非本机={skipped}）: " +
                    string.Join(",", machineItems.Select(i => i.Code)));
            }
        }

        await SendAsync(stream, oml, endpoint, token);
    }

    private async Task HandleOulAsync(Hl7Message message)
    {
        var parsed = Hl7ResultParser.ParseOul(message);
        ResultReceived?.Invoke(parsed);

        var mapped = new List<MappedResultLine>();
        foreach (var item in parsed.Items)
        {
            var channel = item.Name;
            if (!_channelCache.TryMap(channel, out var binding))
                _channelCache.TryMap(item.Code, out binding);

            mapped.Add(new MappedResultLine
            {
                ChannelCode = string.IsNullOrWhiteSpace(channel) ? item.Code : channel,
                ItemNo = binding?.ItemNo,
                ItemName = binding?.ItemCName ?? string.Empty,
                Value = item.Value,
                Unit = item.Unit,
                ReferenceRange = item.ReferenceRange,   // OBX-7 参考范围
                AbnormalFlag = item.AbnormalFlag        // OBX-8 异常标识
            });
        }

        MappingPreviewReceived?.Invoke(mapped);
        _fileLog.WriteMappingPreview(parsed.SampleId, parsed.TestMode, mapped);

        var mappedCount = mapped.Count(m => m.Mapped);
        var role = parsed.IsQc ? "质控" : "常规";

        if (_resultWriter == null)
        {
            Emit(LogDirection.Error, "LIS",
                $"OUL^R22 ({role}) 通道映射 成功={mappedCount}/{mapped.Count} 仪器={_settings.EquipNo}（未配置连接串，无法回写）");
            return;
        }

        try
        {
            var r = await _resultWriter.ExecuteWriteBackAsync(
                parsed, mapped, _settings, _settings.EquipNo, _fileLog);

            Emit(LogDirection.Info, "LIS",
                $"OUL^R22 ({role}) 通道映射 成功={mappedCount}/{mapped.Count} 仪器={_settings.EquipNo}" +
                $" 回写 生成{r.Generated}条UPDATE 影响{r.Affected}行" +
                (r.ZeroAffected > 0 ? $" 0行命中={r.ZeroAffected}" : "") +
                (r.MultiAffected > 0 ? $" 多行命中={r.MultiAffected}" : "") +
                (r.Error != null ? $" 错误={r.Error}" : ""));
        }
        catch (Exception ex)
        {
            Emit(LogDirection.Error, "LIS", $"回写执行失败: {ex.Message}");
        }
    }

    private async Task SendAsync(NetworkStream stream, string hl7, string endpoint, CancellationToken token)
    {
        var frame = MllpFramer.Wrap(hl7);
        await stream.WriteAsync(frame, token);
        await stream.FlushAsync(token);

        var msgType = Hl7Message.Parse(hl7).MessageType;
        Emit(LogDirection.Outbound, endpoint, $"发送 {msgType}", hl7);
    }

    private void Emit(LogDirection direction, string source, string summary, string raw = "")
    {
        try
        {
            var entry = new LogEntry
            {
                Direction = direction,
                Source = source,
                Summary = summary,
                RawHl7 = raw
            };
            _fileLog.Write(entry);
            try
            {
                LogReceived?.Invoke(entry);
            }
            catch
            {
                // UI 订阅方异常不影响通讯主流程
            }
        }
        catch
        {
            // 日志失败不影响主流程
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }
}
