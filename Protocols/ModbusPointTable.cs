using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SerialDemo.Protocols
{
    /// <summary>点位的数据类型。决定占用几个寄存器、如何解释位模式。</summary>
    public enum ModbusDataType
    {
        UInt16,
        Int16,
        UInt32,
        Int32,
        Float32,
        Bit
    }

    /// <summary>
    /// 32 位数据的字节序排列。以 0x12345678 为例：
    /// ABCD = 12 34 56 78（大端，最常见）
    /// BADC = 34 12 78 56（字节交换）
    /// CDAB = 56 78 12 34（字交换，部分 PLC 默认）
    /// DCBA = 78 56 34 12（小端）
    /// </summary>
    public enum ModbusByteOrder
    {
        ABCD,
        BADC,
        CDAB,
        DCBA
    }

    /// <summary>点表中的一个数据点。</summary>
    public sealed class ModbusPoint
    {
        public ushort Address { get; set; }

        public string Name { get; set; } = string.Empty;

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ModbusDataType DataType { get; set; } = ModbusDataType.UInt16;

        /// <summary>物理量 = 原始值 × Scale + Offset。</summary>
        public double Scale { get; set; } = 1.0;

        public double Offset { get; set; }

        public string Unit { get; set; } = string.Empty;

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public ModbusByteOrder ByteOrder { get; set; } = ModbusByteOrder.ABCD;

        /// <summary>Bit 类型取第几位（0~15），其它类型忽略。</summary>
        public int BitIndex { get; set; }

        /// <summary>该点位占用的寄存器个数。</summary>
        [JsonIgnore]
        public int RegisterCount => DataType switch
        {
            ModbusDataType.UInt32 or ModbusDataType.Int32 or ModbusDataType.Float32 => 2,
            _ => 1
        };

        public ModbusPoint Clone() => (ModbusPoint)MemberwiseClone();
    }

    /// <summary>
    /// 一份完整的点表配置。独立存放在 points.json，
    /// 换设备时只换这个文件，代码无需改动。
    /// </summary>
    public sealed class ModbusPointTable
    {
        public string Name { get; set; } = "新建点表";

        public byte SlaveAddress { get; set; } = 1;

        public int PollIntervalMs { get; set; } = 500;

        public List<ModbusPoint> Points { get; set; } = new();

        private static string DirectoryPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SerialDemo");

        private static string FilePath => Path.Combine(DirectoryPath, "points.json");

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        /// <summary>演示用默认点表，覆盖全部数据类型与字节序。</summary>
        public static ModbusPointTable CreateSample()
        {
            ModbusPointTable table = new()
            {
                Name = "示例点表（模拟）",
                SlaveAddress = 1,
                PollIntervalMs = 500
            };

            table.Points.Add(new ModbusPoint
            {
                Address = 0, Name = "当前温度", DataType = ModbusDataType.Int16,
                Scale = 0.1, Unit = "℃"
            });
            table.Points.Add(new ModbusPoint
            {
                Address = 1, Name = "设定温度", DataType = ModbusDataType.Int16,
                Scale = 0.1, Unit = "℃"
            });
            table.Points.Add(new ModbusPoint
            {
                Address = 2, Name = "压力", DataType = ModbusDataType.Float32,
                Unit = "kPa", ByteOrder = ModbusByteOrder.ABCD
            });
            table.Points.Add(new ModbusPoint
            {
                Address = 4, Name = "累计产量", DataType = ModbusDataType.UInt32,
                Unit = "件"
            });
            table.Points.Add(new ModbusPoint
            {
                Address = 6, Name = "运行状态", DataType = ModbusDataType.UInt16,
                Unit = ""
            });
            table.Points.Add(new ModbusPoint
            {
                Address = 7, Name = "报警标志", DataType = ModbusDataType.Bit,
                BitIndex = 3
            });

            return table;
        }

        public static ModbusPointTable Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return CreateSample();

                string json = File.ReadAllText(FilePath);
                ModbusPointTable? table = JsonSerializer.Deserialize<ModbusPointTable>(json, SerializerOptions);

                if (table == null || table.Points.Count == 0)
                    return CreateSample();

                table.PollIntervalMs = Math.Clamp(table.PollIntervalMs, 50, 60000);
                return table;
            }
            catch
            {
                return CreateSample();
            }
        }

        public bool TrySave()
        {
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(this, SerializerOptions));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public bool TryExport(string path)
        {
            try
            {
                File.WriteAllText(path, JsonSerializer.Serialize(this, SerializerOptions));
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static ModbusPointTable? TryImport(string path)
        {
            try
            {
                string json = File.ReadAllText(path);
                return JsonSerializer.Deserialize<ModbusPointTable>(json, SerializerOptions);
            }
            catch
            {
                return null;
            }
        }
    }
}
