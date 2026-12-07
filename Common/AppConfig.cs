using System;
using System.IO;
using System.Text.Json;

namespace SerialDemo.Common
{
    /// <summary>
    /// 界面参数的持久化载体。下次启动时恢复上次的端口与显示选项，
    /// 避免每次打开程序都要重新选一遍。
    /// </summary>
    public sealed class AppConfig
    {
        public string PortName { get; set; } = string.Empty;
        public int BaudRate { get; set; } = 115200;
        public int DataBits { get; set; } = 8;
        public string StopBits { get; set; } = "One";
        public string Parity { get; set; } = "None";
        public string Handshake { get; set; } = "None";

        public bool HexSend { get; set; }
        public bool HexReceive { get; set; }
        public bool ShowTimestamp { get; set; }
        public bool AutoScroll { get; set; } = true;
        public int AutoSendInterval { get; set; } = 1000;

        /// <summary>文本编码：UTF-8 / GBK / ASCII。</summary>
        public string TextEncoding { get; set; } = "UTF-8";

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            WriteIndented = true
        };

        private static string ConfigDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SerialDemo");

        private static string ConfigFilePath => Path.Combine(ConfigDirectory, "config.json");

        /// <summary>
        /// 读取配置。文件不存在、内容损坏、无权限等任何异常都退回默认值——
        /// 配置丢失只影响体验，不该阻断程序启动。
        /// </summary>
        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigFilePath))
                    return new AppConfig();

                string json = File.ReadAllText(ConfigFilePath);
                AppConfig? cfg = JsonSerializer.Deserialize<AppConfig>(json, SerializerOptions);
                return cfg ?? new AppConfig();
            }
            catch
            {
                return new AppConfig();
            }
        }

        /// <summary>
        /// 保存配置。失败时静默返回 false，由调用方决定是否记日志。
        /// </summary>
        public bool TrySave()
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                string json = JsonSerializer.Serialize(this, SerializerOptions);
                File.WriteAllText(ConfigFilePath, json);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
