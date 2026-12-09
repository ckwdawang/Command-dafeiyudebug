using System;

namespace SerialDemo.Protocols
{
    /// <summary>
    /// Modbus RTU 的 CRC16 校验。多项式 0xA001（0x8005 反向），初值 0xFFFF，
    /// 帧内按「低字节在前」存放。
    /// </summary>
    public static class ModbusCrc16
    {
        /// <summary>计算数据区的 CRC16 值。</summary>
        public static ushort Compute(ReadOnlySpan<byte> data)
        {
            ushort crc = 0xFFFF;

            foreach (byte b in data)
            {
                crc ^= b;

                for (int bit = 0; bit < 8; bit++)
                {
                    if ((crc & 0x0001) != 0)
                    {
                        crc >>= 1;
                        crc ^= 0xA001;
                    }
                    else
                    {
                        crc >>= 1;
                    }
                }
            }

            return crc;
        }

        /// <summary>
        /// 给帧的最后两个字节填入 CRC。调用方需保证数组末尾已预留 2 字节空间。
        /// </summary>
        public static void Append(byte[] frame)
        {
            if (frame == null || frame.Length < 4)
                throw new ArgumentException("帧长度不足以附加 CRC。", nameof(frame));

            ushort crc = Compute(frame.AsSpan(0, frame.Length - 2));
            frame[^2] = (byte)(crc & 0xFF);        // 低字节在前
            frame[^1] = (byte)(crc >> 8);
        }

        /// <summary>校验整帧（含末尾 2 字节 CRC）是否合法。</summary>
        public static bool Verify(ReadOnlySpan<byte> frame)
        {
            if (frame.Length < 4)
                return false;

            ushort expected = Compute(frame[..^2]);
            ushort actual = (ushort)(frame[^2] | (frame[^1] << 8));
            return expected == actual;
        }
    }
}
