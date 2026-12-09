using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SerialDemo.Services;

namespace SerialDemo.Protocols
{
    /// <summary>
    /// Modbus RTU 主站。基于 <see cref="ISerialPortService"/> 的字节通道实现
    /// 「发一帧 → 等一帧」的请求响应模型，不感知界面。
    ///
    /// 半双工约束：同一时刻只能有一次交互，因此所有公开方法都通过 <see cref="_sync"/> 串行化。
    /// </summary>
    public sealed class ModbusMaster : IDisposable
    {
        /// <summary>异常响应固定长度：地址 + 功能码 + 异常码 + CRC16。</summary>
        private const int ExceptionFrameLength = 5;

        /// <summary>等待响应的轮询间隔。5ms 足够细，又不会把 CPU 拖起来。</summary>
        private const int PollIntervalMs = 5;

        private readonly ISerialPortService _serial;
        private readonly object _sync = new();
        private readonly List<byte> _buffer = new();
        private bool _disposed;

        public ModbusMaster(ISerialPortService serial)
        {
            _serial = serial ?? throw new ArgumentNullException(nameof(serial));
            _serial.DataReceived += OnSerialDataReceived;
        }

        /// <summary>串口 IO 线程回调，只做缓冲累积。</summary>
        private void OnSerialDataReceived(byte[] data)
        {
            if (data == null || data.Length == 0)
                return;

            lock (_sync)
            {
                _buffer.AddRange(data);
            }
        }

        #region 公开操作

        /// <summary>读保持寄存器（03）或输入寄存器（04）。</summary>
        public Task<ModbusResponse> ReadRegistersAsync(
            byte slave, byte function, ushort startAddress, ushort count,
            int timeoutMs, CancellationToken ct)
        {
            byte[] request = ModbusFrame.BuildReadRequest(slave, function, startAddress, count);
            int expected = ModbusFrame.ExpectedResponseLength(function, count);
            return ExchangeAsync(request, function, expected, timeoutMs, ct);
        }

        /// <summary>写单个寄存器（06）。</summary>
        public Task<ModbusResponse> WriteSingleAsync(
            byte slave, ushort address, ushort value,
            int timeoutMs, CancellationToken ct)
        {
            byte[] request = ModbusFrame.BuildWriteSingleRequest(slave, address, value);
            int expected = ModbusFrame.ExpectedResponseLength(ModbusFunction.WriteSingleRegister, 1);
            return ExchangeAsync(request, ModbusFunction.WriteSingleRegister, expected, timeoutMs, ct);
        }

        /// <summary>
        /// 扫描从站地址。逐地址发「读 1 个保持寄存器」，收到任意合法响应即判定存在。
        /// RS485 半双工不能并发，只能串行扫，耗时约 (地址数 × 超时)。
        /// </summary>
        public async Task<List<ScanHit>> ScanSlavesAsync(
            byte fromAddress, byte toAddress, int timeoutMs,
            IProgress<ScanProgress>? progress, CancellationToken ct)
        {
            List<ScanHit> hits = new();
            int total = toAddress - fromAddress + 1;

            for (int address = fromAddress; address <= toAddress; address++)
            {
                ct.ThrowIfCancellationRequested();

                ModbusResponse response = await ReadRegistersAsync(
                    (byte)address, ModbusFunction.ReadHoldingRegisters, 0, 1, timeoutMs, ct)
                    .ConfigureAwait(false);

                if (response.SlaveResponded)
                {
                    hits.Add(new ScanHit((byte)address, response));
                }

                progress?.Report(new ScanProgress(address - fromAddress + 1, total, (byte)address,
                    response.SlaveResponded));
            }

            return hits;
        }

        #endregion

        #region 核心交互

        private async Task<ModbusResponse> ExchangeAsync(
            byte[] request, byte function, int expectedLength, int timeoutMs, CancellationToken ct)
        {
            if (!_serial.IsOpen)
            {
                return new ModbusResponse
                {
                    Success = false,
                    Message = "串口未打开",
                    RequestFrame = request
                };
            }

            // 清空上一轮残留，避免把旧响应当成本次结果
            lock (_sync)
            {
                _buffer.Clear();
            }

            Stopwatch watch = Stopwatch.StartNew();

            try
            {
                _serial.Write(request);
            }
            catch (Exception ex)
            {
                return new ModbusResponse
                {
                    Success = false,
                    Message = $"发送失败：{ex.Message}",
                    RequestFrame = request,
                    ElapsedMs = watch.ElapsedMilliseconds
                };
            }

            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                ct.ThrowIfCancellationRequested();

                byte[] snapshot;
                lock (_sync)
                {
                    snapshot = _buffer.ToArray();
                }

                // 异常响应固定 5 字节，先判它；否则按正常长度等齐
                bool exceptionArrived = snapshot.Length >= ExceptionFrameLength
                                        && (snapshot[1] & 0x80) != 0;
                bool normalArrived = snapshot.Length >= expectedLength;

                if (exceptionArrived || normalArrived)
                {
                    return Parse(request, snapshot, function, watch.ElapsedMilliseconds);
                }

                try
                {
                    await Task.Delay(PollIntervalMs, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
            }

            // 超时：把已收到的部分字节一并返回，方便判断是「完全没响应」还是「响应不完整」
            byte[] partial;
            lock (_sync)
            {
                partial = _buffer.ToArray();
            }

            string reason = partial.Length == 0
                ? $"响应超时（{timeoutMs} ms 内无数据）"
                : $"响应不完整：收到 {partial.Length} 字节，期望 {expectedLength} 字节";

            return new ModbusResponse
            {
                Success = false,
                Message = reason,
                RequestFrame = request,
                ResponseFrame = partial,
                SlaveResponded = IsValidFrame(partial),
                ElapsedMs = watch.ElapsedMilliseconds
            };
        }

        private static ModbusResponse Parse(byte[] request, byte[] response, byte function, long elapsed)
        {
            if (!IsValidFrame(response))
            {
                return new ModbusResponse
                {
                    Success = false,
                    Message = "响应帧 CRC 校验失败（检查波特率、校验位或线路干扰）",
                    RequestFrame = request,
                    ResponseFrame = response,
                    SlaveResponded = false,
                    ElapsedMs = elapsed
                };
            }

            if (response[0] != request[0])
            {
                return new ModbusResponse
                {
                    Success = false,
                    Message = $"从站地址不匹配：期望 {request[0]}，实际 {response[0]}",
                    RequestFrame = request,
                    ResponseFrame = response,
                    SlaveResponded = true,
                    ElapsedMs = elapsed
                };
            }

            // 功能码最高位为 1 表示异常响应
            if ((response[1] & 0x80) != 0)
            {
                byte code = response.Length > 2 ? response[2] : (byte)0;
                return new ModbusResponse
                {
                    Success = false,
                    Message = $"设备返回异常：{DescribeException(code)}",
                    ExceptionCode = code,
                    RequestFrame = request,
                    ResponseFrame = response,
                    SlaveResponded = true,
                    ElapsedMs = elapsed
                };
            }

            if (response[1] != function)
            {
                return new ModbusResponse
                {
                    Success = false,
                    Message = $"功能码不匹配：期望 0x{function:X2}，实际 0x{response[1]:X2}",
                    RequestFrame = request,
                    ResponseFrame = response,
                    SlaveResponded = true,
                    ElapsedMs = elapsed
                };
            }

            if (ModbusFunction.IsRead(function))
            {
                int byteCount = response[2];
                if (response.Length < 3 + byteCount + 2 || byteCount % 2 != 0)
                {
                    return new ModbusResponse
                    {
                        Success = false,
                        Message = $"数据区长度异常：声明 {byteCount} 字节",
                        RequestFrame = request,
                        ResponseFrame = response,
                        SlaveResponded = true,
                        ElapsedMs = elapsed
                    };
                }

                ushort[] registers = new ushort[byteCount / 2];
                for (int i = 0; i < registers.Length; i++)
                {
                    registers[i] = (ushort)((response[3 + i * 2] << 8) | response[4 + i * 2]);
                }

                return new ModbusResponse
                {
                    Success = true,
                    Message = $"读取成功，共 {registers.Length} 个寄存器",
                    Registers = registers,
                    RequestFrame = request,
                    ResponseFrame = response,
                    SlaveResponded = true,
                    ElapsedMs = elapsed
                };
            }

            return new ModbusResponse
            {
                Success = true,
                Message = "写入成功",
                RequestFrame = request,
                ResponseFrame = response,
                SlaveResponded = true,
                ElapsedMs = elapsed
            };
        }

        /// <summary>长度足够且 CRC 正确，即视为合法帧。</summary>
        private static bool IsValidFrame(byte[] frame)
            => frame.Length >= ExceptionFrameLength && ModbusCrc16.Verify(frame);

        #endregion

        public static string DescribeException(byte code) => code switch
        {
            0x01 => "非法功能码 (01)：设备不支持该功能",
            0x02 => "非法数据地址 (02)：寄存器地址不存在",
            0x03 => "非法数据值 (03)：写入值超出允许范围",
            0x04 => "从站设备故障 (04)：设备内部错误",
            0x05 => "确认 (05)：设备已接受，正在处理",
            0x06 => "从站设备忙 (06)：稍后重试",
            0x08 => "存储奇偶性差错 (08)：设备存储校验失败",
            0x0A => "网关路径不可用 (0A)",
            0x0B => "网关目标设备无响应 (0B)",
            _ => $"未知异常码 (0x{code:X2})"
        };

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _serial.DataReceived -= OnSerialDataReceived;

            lock (_sync)
            {
                _buffer.Clear();
            }
        }
    }

    /// <summary>扫描进度。</summary>
    public sealed record ScanProgress(int Current, int Total, byte Address, bool Responded);

    /// <summary>扫描命中的从站。</summary>
    public sealed record ScanHit(byte Address, ModbusResponse Response);
}
