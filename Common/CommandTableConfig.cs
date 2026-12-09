using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace SerialDemo.Common
{
    /// <summary>指令扩展表中的一行配置。</summary>
    public sealed class CommandRowConfig
    {
        /// <summary>true 表示按十六进制解析后发送。</summary>
        public bool IsHex { get; set; }

        /// <summary>指令正文。</summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>
        /// 双击「字符串」单元格填写的备注。会显示为该行发送按钮的文字（未填则显示「发送」），
        /// 同时作为单元格悬停提示，不参与发送内容。
        /// </summary>
        public string Note { get; set; } = string.Empty;

        /// <summary>该行发送完成后等待的毫秒数。</summary>
        public int Delay { get; set; } = 1000;
    }

    /// <summary>
    /// 指令扩展表的完整配置。独立存放在 commands.json，
    /// 与 config.json（界面参数）和 send-history.json（发送历史）互不影响。
    /// </summary>
    public sealed class CommandTableConfig
    {
        public const int DefaultRowCount = 20;

        public int LoopRounds { get; set; } = 1;

        /// <summary>
        /// 循环发送时是否等待从站应答。RS485 半双工总线上应开启：
        /// 发完一条后等应答（或超时）再发下一条，避免总线冲突。
        /// </summary>
        public bool WaitResponse { get; set; }

        /// <summary>等待应答的超时时间（毫秒）。</summary>
        public int ResponseTimeoutMs { get; set; } = 500;

        public List<CommandRowConfig> Rows { get; set; } = new();

        private static string DirectoryPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SerialDemo");

        private static string FilePath => Path.Combine(DirectoryPath, "commands.json");

        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        /// <summary>生成 20 条空配置。</summary>
        public static CommandTableConfig CreateDefault()
        {
            CommandTableConfig cfg = new();
            for (int i = 0; i < DefaultRowCount; i++)
                cfg.Rows.Add(new CommandRowConfig());
            return cfg;
        }

        public static CommandTableConfig Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                    return CreateDefault();

                string json = File.ReadAllText(FilePath);
                CommandTableConfig? cfg = JsonSerializer.Deserialize<CommandTableConfig>(json, SerializerOptions);

                if (cfg == null || cfg.Rows.Count == 0)
                    return CreateDefault();

                // 延时字段做一次范围收敛，避免手工改坏了文件导致循环卡死
                foreach (CommandRowConfig row in cfg.Rows)
                {
                    if (row.Delay < 0 || row.Delay > 600_000)
                        row.Delay = 1000;
                    row.Text ??= string.Empty;
                    row.Note ??= string.Empty;
                }

                cfg.LoopRounds = Math.Clamp(cfg.LoopRounds, 1, 9999);
                cfg.ResponseTimeoutMs = Math.Clamp(cfg.ResponseTimeoutMs, 50, 10000);
                return cfg;
            }
            catch
            {
                return CreateDefault();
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
    }
}
