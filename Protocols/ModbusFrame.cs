using System;
using System.Collections.Generic;

namespace SerialDemo.Protocols
{
    /// <summary>Modbus 功能码。只覆盖调试器需要的四个。</summary>
    public static class ModbusFunction
    {
        public const byte ReadHoldingRegisters = 0x03;
        public const byte ReadInputRegisters = 0x04;
        public const byte WriteSingleRegister = 0x06;
        public const byte WriteMultipleRegisters = 0x10;

        public static string Describe(byte function) => function switch
        {
            ReadHoldingRegisters => "03 读保持寄存器",
            ReadInputRegisters => "04 读输入寄存器",
            WriteSingleRegister => "06 写单个寄存器",
            WriteMultipleRegisters => "10 写多个寄存器",
            _ => $"0x{function:X2} 未知功能"
        };

        public static bool IsRead(byte function) => function is ReadHoldingRegisters or ReadInputRegisters;
    }

    /// <summary>
    /// Modbus RTU 帧的构造与长度推算。所有帧为：
    /// [从站地址 1B][功能码 1B][数据 N B][CRC16 2B]
    /// </summary>
    public static class ModbusFrame
    {
        /// <summary>读保持/输入寄存器请求。count 为寄存器个数（1~125）。</summary>
        public static byte[] BuildReadRequest(byte slave, byte function, ushort startAddress, ushort count)
        {
            byte[] frame = new byte[8];
            frame[0] = slave;
            frame[1] = function;
            frame[2] = (byte)(startAddress >> 8);
            frame[3] = (byte)(startAddress & 0xFF);
            frame[4] = (byte)(count >> 8);
            frame[5] = (byte)(count & 0xFF);
            ModbusCrc16.Append(frame);
            return frame;
        }

        /// <summary>写单个寄存器请求（功能码 06）。</summary>
        public static byte[] BuildWriteSingleRequest(byte slave, ushort address, ushort value)
        {
            byte[] frame = new byte[8];
            frame[0] = slave;
            frame[1] = ModbusFunction.WriteSingleRegister;
            frame[2] = (byte)(address >> 8);
            frame[3] = (byte)(address & 0xFF);
            frame[4] = (byte)(value >> 8);
            frame[5] = (byte)(value & 0xFF);
            ModbusCrc16.Append(frame);
            return frame;
        }

        /// <summary>
        /// 推算正常响应的完整长度。异常响应固定 5 字节，由调用方另行判断。
        /// </summary>
        public static int ExpectedResponseLength(byte function, ushort count)
        {
            return function switch
            {
                ModbusFunction.ReadHoldingRegisters or ModbusFunction.ReadInputRegisters
                    => 3 + count * 2 + 2,     // 地址 + 功能 + 字节数 + 数据 + CRC
                ModbusFunction.WriteSingleRegister => 8,   // 原样回显
                ModbusFunction.WriteMultipleRegisters => 8,
                _ => 8
            };
        }

        /// <summary>把字节数组格式化为 "01 03 00 00 00 01 84 0A" 形式。</summary>
        public static string ToHexString(byte[]? data)
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            System.Text.StringBuilder sb = new(data.Length * 3);
            for (int i = 0; i < data.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(data[i].ToString("X2"));
            }
            return sb.ToString();
        }
    }
}
