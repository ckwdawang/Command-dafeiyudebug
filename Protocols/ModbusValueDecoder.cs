using System;
using System.Collections.Generic;
using System.Globalization;

namespace SerialDemo.Protocols
{
    /// <summary>
    /// 把寄存器原始值按点位定义解码成物理量。
    /// 32 位类型的字节序处理是本模块最容易出错的地方，故内置 <see cref="SelfTest"/> 用已知向量自检。
    /// </summary>
    public static class ModbusValueDecoder
    {
        /// <summary>
        /// 解码单个点位。
        /// </summary>
        /// <param name="registers">本轮读到的全部寄存器，键为地址。</param>
        /// <param name="value">物理量（已应用 Scale 与 Offset）。</param>
        /// <param name="rawText">原始值的可读描述，用于对照。</param>
        /// <param name="error">失败原因。</param>
        public static bool TryDecode(
            ModbusPoint point,
            IReadOnlyDictionary<ushort, ushort> registers,
            out double value,
            out string rawText,
            out string error)
        {
            value = 0;
            rawText = string.Empty;
            error = string.Empty;

            if (!registers.TryGetValue(point.Address, out ushort first))
            {
                error = $"地址 {point.Address} 未读到数据";
                return false;
            }

            double raw;

            switch (point.DataType)
            {
                case ModbusDataType.UInt16:
                    raw = first;
                    rawText = $"0x{first:X4}";
                    break;

                case ModbusDataType.Int16:
                    raw = (short)first;
                    rawText = $"0x{first:X4}";
                    break;

                case ModbusDataType.Bit:
                {
                    int bit = Math.Clamp(point.BitIndex, 0, 15);
                    bool set = (first & (1 << bit)) != 0;
                    rawText = $"0x{first:X4}[bit{bit}]";
                    // 位类型不参与缩放，直接输出 0/1
                    value = set ? 1 : 0;
                    return true;
                }

                case ModbusDataType.UInt32:
                case ModbusDataType.Int32:
                case ModbusDataType.Float32:
                {
                    if (!registers.TryGetValue((ushort)(point.Address + 1), out ushort second))
                    {
                        error = $"地址 {point.Address + 1} 未读到数据（32 位类型需 2 个寄存器）";
                        return false;
                    }

                    uint combined = Combine(first, second, point.ByteOrder);
                    rawText = $"0x{combined:X8}";

                    // 必须用 switch 语句逐分支赋值，不能写成 switch 表达式：
                    // 表达式会因分支类型混合（uint / int / float）推断成 float，
                    // 32 位整数超过 2^24 就会被舍入（如 305419896 变成 305419904）。
                    switch (point.DataType)
                    {
                        case ModbusDataType.UInt32:
                            raw = combined;
                            break;
                        case ModbusDataType.Int32:
                            raw = (int)combined;
                            break;
                        case ModbusDataType.Float32:
                            raw = BitConverter.Int32BitsToSingle((int)combined);
                            break;
                        default:
                            raw = 0;
                            break;
                    }
                    break;
                }

                default:
                    error = "未知数据类型";
                    return false;
            }

            value = raw * point.Scale + point.Offset;
            return true;
        }

        /// <summary>把两个寄存器按字节序拼成 32 位值。</summary>
        public static uint Combine(ushort first, ushort second, ModbusByteOrder order) => order switch
        {
            ModbusByteOrder.ABCD => ((uint)first << 16) | second,
            ModbusByteOrder.CDAB => ((uint)second << 16) | first,
            ModbusByteOrder.BADC => ((uint)Swap(first) << 16) | Swap(second),
            ModbusByteOrder.DCBA => ((uint)Swap(second) << 16) | Swap(first),
            _ => ((uint)first << 16) | second
        };

        /// <summary>交换一个寄存器的高低字节。</summary>
        public static ushort Swap(ushort value) => (ushort)((value >> 8) | (value << 8));

        /// <summary>
        /// 自检：用已知向量验证 16/32 位与四种字节序的解码结果。
        /// 返回 false 时 <paramref name="report"/> 给出第一个失败项。
        /// </summary>
        public static bool SelfTest(out string report)
        {
            report = string.Empty;

            // 25.5f 的 IEEE754 位模式是 0x41CC0000
            (ModbusByteOrder order, ushort a, ushort b)[] floatCases =
            {
                (ModbusByteOrder.ABCD, 0x41CC, 0x0000),
                (ModbusByteOrder.CDAB, 0x0000, 0x41CC),
                (ModbusByteOrder.BADC, 0xCC41, 0x0000),
                (ModbusByteOrder.DCBA, 0x0000, 0xCC41)
            };

            foreach ((ModbusByteOrder order, ushort a, ushort b) in floatCases)
            {
                ModbusPoint point = new()
                {
                    Address = 0, DataType = ModbusDataType.Float32, ByteOrder = order
                };

                Dictionary<ushort, ushort> regs = new() { [0] = a, [1] = b };

                if (!TryDecode(point, regs, out double value, out _, out string error))
                {
                    report = $"Float32 {order} 解码失败：{error}";
                    return false;
                }

                if (Math.Abs(value - 25.5) > 1e-6)
                {
                    report = $"Float32 {order} 期望 25.5，实际 {value.ToString(CultureInfo.InvariantCulture)}";
                    return false;
                }
            }

            // int16 / uint16 / bit
            if (!TryDecode(new ModbusPoint { Address = 0, DataType = ModbusDataType.Int16 },
                    new Dictionary<ushort, ushort> { [0] = 0xFFFE }, out double i16, out _, out _)
                || Math.Abs(i16 - (-2)) > 1e-9)
            {
                report = $"Int16 期望 -2，实际 {i16}";
                return false;
            }

            if (!TryDecode(new ModbusPoint { Address = 0, DataType = ModbusDataType.UInt16 },
                    new Dictionary<ushort, ushort> { [0] = 0xFFFE }, out double u16, out _, out _)
                || Math.Abs(u16 - 65534) > 1e-9)
            {
                report = $"UInt16 期望 65534，实际 {u16}";
                return false;
            }

            if (!TryDecode(new ModbusPoint { Address = 0, DataType = ModbusDataType.Bit, BitIndex = 3 },
                    new Dictionary<ushort, ushort> { [0] = 0x0008 }, out double bit, out _, out _)
                || Math.Abs(bit - 1) > 1e-9)
            {
                report = $"Bit3 期望 1，实际 {bit}";
                return false;
            }

            // uint32 大端：0x12345678 = 305419896
            uint direct = Combine(0x1234, 0x5678, ModbusByteOrder.ABCD);
            if (direct != 0x12345678u)
            {
                report = $"Combine(0x1234,0x5678,ABCD) 期望 0x12345678，实际 0x{direct:X8}";
                return false;
            }

            Dictionary<ushort, ushort> u32Regs = new() { [0] = 0x1234, [1] = 0x5678 };
            ModbusPoint u32Point = new() { Address = 0, DataType = ModbusDataType.UInt32 };
            bool u32Ok = TryDecode(u32Point, u32Regs, out double u32, out string u32Raw, out string u32Err);

            if (!u32Ok || Math.Abs(u32 - 305419896) > 1e-9)
            {
                report = $"UInt32: ok={u32Ok} err='{u32Err}' raw={u32Raw} value={u32} " +
                         $"scale={u32Point.Scale} offset={u32Point.Offset} " +
                         $"order={u32Point.ByteOrder} regs0=0x{u32Regs[0]:X4} regs1=0x{u32Regs[1]:X4}";
                return false;
            }

            report = "全部通过";
            return true;
        }
    }
}
