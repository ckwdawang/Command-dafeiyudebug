using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.IO.Ports;

namespace SerialDemo.Models
{
    /// <summary>
    /// 串口连接参数。构造后不可变——参数一旦用于打开串口，就应视为快照，
    /// 避免"界面改了参数但端口仍按旧参数工作"的隐性 bug。
    /// </summary>
    public sealed class SerialSettings
    {
        public string PortName { get; }
        public int BaudRate { get; }
        public int DataBits { get; }
        public StopBits StopBits { get; }
        public Parity Parity { get; }
        public Handshake Handshake { get; }

        public SerialSettings(string portName, int baudRate, int dataBits,
                              StopBits stopBits, Parity parity, Handshake handshake)
        {
            // 参数校验（端口名非空且以 "COM" 开头、BaudRate > 0、DataBits 在 5~8 之间）
            // StopBits / Parity / Handshake 需排除非法值（如 StopBits.None）
            // 赋值给上面 6 个属性
            if (String.IsNullOrEmpty(portName))
                throw new ArgumentNullException("串口名不能为空", nameof(portName));
            if (!portName.StartsWith("COM", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"无效的串口格式:{portName},串口名必须以COM开头", nameof(portName));
            //1.参数校验：波特率baudRate必须大于0
            if (baudRate <= 0)
                throw new ArgumentOutOfRangeException(nameof(baudRate), "波特率必须大于0");

            //2.参数校验：数据位dateBits必须在5~8之间
            if (dataBits < 5 || dataBits > 8)
                throw new ArgumentOutOfRangeException(nameof(dataBits), "数据位必须在5~8之间");

            //3.参数校验：停止位stopBits不能为StopBits.None
            if (stopBits == StopBits.None)
                throw new ArgumentException("停止位不能为StopBits.None", nameof(stopBits));

            //4.参数校验：奇偶校验parity必须是Parity.None、Parity.Odd或Parity.Even
            if (!Enum.IsDefined(typeof(Parity), parity))
                throw new ArgumentException("无效的校验位", nameof(parity));
            if (!Enum.IsDefined(typeof(Handshake), handshake))
                throw new ArgumentException("无效的流控模式", nameof(handshake));




            //赋值给上面6个属性
            PortName = portName;
            BaudRate = baudRate;
            DataBits = dataBits;
            StopBits = stopBits;
            Parity = parity;
            Handshake = handshake;

        }

        /// <summary>
        /// 供状态栏和日志使用的简短描述，约定格式：
        /// COM3 115200,8,One,None
        /// </summary>
        public override string ToString()
        {

            //按照注释的格式返回字符串
            return $"{PortName} {BaudRate},{DataBits},{StopBits},{Parity}";

        }
    }
}

