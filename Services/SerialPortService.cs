using System.IO.Ports;
using SerialDemo.Models;
using log4net;

namespace SerialDemo.Services
{
    public sealed class SerialPortService : ISerialPortService
    {
        // 为当前类创建一个 Logger 实例
        private static readonly ILog _log = LogManager.GetLogger(typeof(SerialPortService));

        private SerialPort? _port;
        private readonly object _sync = new();

        /// <inheritdoc />
        public event Action<byte[]>? DataReceived;

        public bool IsOpen
        {
            get
            {
                // 判空后返回 _port 的打开状态
                return _port?.IsOpen ?? false;
            }
        }

        public SerialSettings? CurrentSettings { get; private set; }

        #region 数据接收

        private void Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            // 用模式匹配代替 sender as SerialPort + 判空，避免把可空引用赋给非空变量（CS8600）
            if (sender is not SerialPort port || !port.IsOpen)
                return;

            try
            {
                // 获取缓冲区里的字节数
                int bytesToRead = port.BytesToRead;
                if (bytesToRead <= 0)
                    return;

                // 读取数据 byte 数组
                byte[] buffer = new byte[bytesToRead];
                int read = port.Read(buffer, 0, bytesToRead);
                if (read <= 0)
                    return;

                // 只记 Debug：高频采集时 Info 级别会把日志文件迅速撑大
                _log.Debug($"串口 {port.PortName} 收到 {read} 字节");

                // 抛原始字节出去，按 ASCII 还是 HEX 解释由 UI 层决定
                DataReceived?.Invoke(buffer);
            }
            catch (Exception ex)
            {
                // 串口被关闭的瞬间会与读取竞争，属于预期行为，不需要 Error 级别
                _log.Debug($"串口 {port.PortName} 读取中断：{ex.Message}");
            }
        }

        #endregion

        #region 打开串口

        public void OpenPort(SerialSettings settings)
        {
            // 参数非法属于调用方的问题，在抢锁之前就快速失败
            ArgumentNullException.ThrowIfNull(settings);

            lock (_sync)
            {
                // 先彻底关闭旧连接，保证本次打开从一个干净状态开始
                CloseInternal();

                // 用局部变量持有新实例，成功后才交给字段：
                // 失败路径上 _port 始终保持 null，不会留下半初始化对象
                SerialPort? port = null;
                try
                {
                    // 实例化新的串口
                    port = new SerialPort(settings.PortName, settings.BaudRate)
                    {
                        DataBits = settings.DataBits,
                        StopBits = settings.StopBits,
                        Parity = settings.Parity,
                        Handshake = settings.Handshake,
                        // 不设超时的话，M3 的同步 Read 在无数据时会永久阻塞，UI 线程直接卡死
                        ReadTimeout = 1000,
                        WriteTimeout = 1000
                    };

                    // 先订阅再打开，避免漏掉第一包数据
                    port.DataReceived += Port_DataReceived;

                    // 打开串口
                    port.Open();

                    _port = port;
                    CurrentSettings = settings;

                    _log.Info($"串口 {settings.PortName} 已打开（{settings}）");
                }
                catch (Exception ex)
                {
                    // 失败时必须释放刚创建的实例，否则句柄泄漏，下次打开会报"端口被占用"
                    if (port != null)
                    {
                        port.DataReceived -= Port_DataReceived;
                        try
                        {
                            port.Dispose();
                        }
                        catch (Exception disposeEx)
                        {
                            _log.Warn($"释放串口 {settings.PortName} 句柄失败：{disposeEx.Message}");
                        }
                    }

                    _port = null;
                    CurrentSettings = null;

                    _log.Error($"打开串口 {settings.PortName} 失败：{ex.Message}", ex);

                    // 原样抛出，保留 UnauthorizedAccessException / IOException 等原始类型，
                    // 调用方才能区分"被占用"和"不存在"并给出不同提示。
                    // 不要包装成 InvalidOperationException，那会丢失可辨识性。
                    throw;
                }
            }
        }

        #endregion

        #region 关闭串口

        public void ClosePort()
        {
            lock (_sync)
            {
                CloseInternal();
            }
        }

        /// <summary>
        /// 实际的关闭与清理逻辑。**不加锁**，由调用方在持有 _sync 的前提下调用。
        /// 拆成独立方法是为了让 OpenPort 和 ClosePort 复用同一套清理流程，
        /// 避免"关闭旧连接"这段逻辑在两处各写一份、逐渐走偏。
        /// </summary>
        private void CloseInternal()
        {
            var port = _port;

            // 先把字段归零，再操作对象：即使后续 Close/Dispose 抛异常，对外状态也已一致
            _port = null;
            CurrentSettings = null;

            if (port == null)
                return;

            // 提前保存串口名，Dispose 之后再访问 PortName 会抛异常
            string portName = port.PortName;

            try
            {
                port.DataReceived -= Port_DataReceived;

                if (port.IsOpen)
                {
                    port.Close();
                }

                _log.Info($"串口 {portName} 已关闭");
            }
            catch (IOException ex)
            {
                // 设备已拔出时 Close 会抛 IOException，属于正常场景，不算关闭失败
                _log.Warn($"串口 {portName} 关闭时设备已不存在：{ex.Message}");
            }
            catch (Exception ex)
            {
                _log.Warn($"串口 {portName} 关闭异常：{ex.Message}");
            }
            finally
            {
                try
                {
                    port.Dispose();
                }
                catch (Exception ex)
                {
                    _log.Warn($"串口 {portName} 资源释放异常：{ex.Message}");
                }
            }
        }

        #endregion

        #region 资源释放

        public void Dispose()
        {
            ClosePort();
            // 释放资源后，通知 GC 不再调用终结器
            GC.SuppressFinalize(this);
        }

        #endregion

        public void Write(byte[] data)
        {
            // 1. 判空 —— 放在 lock 外面，参数非法不该抢锁
            if (data == null)
                throw new ArgumentNullException(nameof(data), "写入数据不能为空");
            // 2. 空数组直接 return，不发无意义的 0 字节 IO
            if (data.Length == 0)
                return;

            // 3. lock (_sync)，与 OpenPort / ClosePort 用同一把锁
            lock (_sync)
            {
                // 4. 锁内把 _port 取到局部变量，判 null 或 !IsOpen → 抛 InvalidOperationException
                var port = _port;
                if(port==null||!port.IsOpen)
                {
                    throw new InvalidOperationException("串口未打开，无法写入数据");
                }


                try
                {
                    // 5. port.Write(data, 0, data.Length)  ← 注意是 byte[] 重载，不是 Write(string)
                    port.Write(data, 0, data.Length);

                    // 6. 成功记 Debug（不是 Info），失败记 Error 后 throw; 原样抛出
                    _log.Debug($"串口 {port.PortName} 写入 {data.Length} 字节");
                }
                catch (TimeoutException ex)
                {
                    //写入超时：硬件流控配置不对或设备未响应
                    _log.Error($"串口 {port.PortName} 写入超时:{ex.Message}",ex);
                    throw;
                }
                catch(IOException ex)
                {
                    //设备已拔出或断开
                    _log.Error($"串口{port.PortName}写入失败（设备可能已断开）：{ex.Message}", ex);
                    throw;
                
                }
                catch(Exception ex)
                {
                    //兜底
                    _log.Error($"串口{port.PortName}写入时发生未知异常：{ex.Message}", ex);
                    throw;
                }
            }
        }
    }
}
