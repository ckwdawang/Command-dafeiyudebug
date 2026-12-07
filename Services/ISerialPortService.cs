using SerialDemo.Models;

namespace SerialDemo.Services
{
    /// <summary>
    /// 串口通信服务。唯一职责是"搬字节"，不感知界面。
    /// 实现类禁止引用 System.Windows.Forms，以保证可脱离 UI 独立测试。
    /// </summary>
    public interface ISerialPortService : IDisposable
    {
        /// <summary>串口是否处于打开状态。</summary>
        bool IsOpen { get; }

        /// <summary>当前连接参数；未打开时为 null。</summary>
        SerialSettings? CurrentSettings { get; }

        /// <summary>
        /// 打开串口。已打开时会先关闭旧连接再重开，保证调用幂等。
        /// 失败时抛异常，调用方按类型给出不同提示：
        /// <list type="bullet">
        /// <item><see cref="UnauthorizedAccessException"/> -- 端口已被其他程序占用</item>
        /// <item><see cref="IOException"/> -- 端口不存在或设备已拔出</item>
        /// <item><see cref="ArgumentException"/> -- 串口参数非法</item>
        /// </list>
        /// </summary>
        /// <exception cref="ArgumentNullException">settings 为 null</exception>
        void OpenPort(SerialSettings settings);

        /// <summary>
        /// 关闭串口。允许重复调用（未打开时什么也不做），不抛异常。
        /// 设备已拔出时底层 Close 会抛 IOException，实现内部消化并记录日志。
        /// </summary>
        void ClosePort();

        /// <summary>
        /// 收到数据。抛出的是**原始字节**，编码与显示格式（ASCII / HEX / GBK）由 UI 层决定。
        /// 注意：该事件在串口 IO 线程（线程池线程）上触发，订阅方不得直接操作 UI 控件。
        /// </summary>
        event Action<byte[]>? DataReceived;

        /// <summary>
        /// 串口发送。指令发送时报错和异常处理。    
        /// <item><see cref="TimeoutException"> -- 指令写入超时或硬件设备未响应</item>
        /// <item><see cref="IOException"/> -- 设备已拔出</item>
        /// <item><see cref="Exception"/> -- 未知异常</item>
        /// </summary>
        /// <param name="data"></param>
        void Write(byte[] data);
    }
}
