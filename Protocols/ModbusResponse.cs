using System;

namespace SerialDemo.Protocols
{
    /// <summary>一次 Modbus 交互的结果。请求帧与原始响应帧始终保留，便于对照排查。</summary>
    public sealed class ModbusResponse
    {
        /// <summary>是否成功完成（CRC 正确、地址匹配、无异常码）。</summary>
        public bool Success { get; init; }

        /// <summary>面向用户的一句话结论，成功或失败原因。</summary>
        public string Message { get; init; } = string.Empty;

        public byte[]? RequestFrame { get; init; }

        /// <summary>实际收到的原始字节，可能不完整（超时场景）。</summary>
        public byte[]? ResponseFrame { get; init; }

        /// <summary>读寄存器成功时的寄存器值。</summary>
        public ushort[]? Registers { get; init; }

        /// <summary>异常响应的异常码（功能码最高位置 1 时有效）。</summary>
        public byte? ExceptionCode { get; init; }

        /// <summary>从发出请求到收到完整响应的耗时。</summary>
        public long ElapsedMs { get; init; }

        /// <summary>
        /// 从站是否有应答。地址扫描用这个判断——设备对不支持的功能码会返回异常响应，
        /// 那也是"存在"的证据，不能用 <see cref="Success"/> 判。
        /// </summary>
        public bool SlaveResponded { get; init; }
    }
}
