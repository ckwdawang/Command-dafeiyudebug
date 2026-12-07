using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace SerialDemo.Common
{
    /// <summary>一条发送历史。</summary>
    public sealed class SendHistoryItem
    {
        public string Text { get; set; } = string.Empty;

        /// <summary>记录当时的发送模式，回填时自动切换，避免 HEX 内容被当成 ASCII 重发。</summary>
        public bool IsHex { get; set; }

        public DateTime LastUsed { get; set; }
    }

    /// <summary>
    /// 发送历史。独立存放在 send-history.json，与界面参数（config.json）分开，
    /// 这样清理历史不会影响串口参数，反之亦然。
    /// </summary>
    public sealed class SendHistory
    {
        public const int MaxItems = 50;

        private readonly List<SendHistoryItem> _items = new();

        public IReadOnlyList<SendHistoryItem> Items => _items;

        private static string DirectoryPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SerialDemo");

        private static string FilePath => Path.Combine(DirectoryPath, "send-history.json");

        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        public static SendHistory Load()
        {
            SendHistory history = new();
            try
            {
                if (!File.Exists(FilePath))
                    return history;

                string json = File.ReadAllText(FilePath);
                List<SendHistoryItem>? list = JsonSerializer.Deserialize<List<SendHistoryItem>>(json, SerializerOptions);
                if (list != null)
                    history._items.AddRange(list.Take(MaxItems));
            }
            catch
            {
                // 历史文件损坏不影响程序使用，直接当作空历史
            }
            return history;
        }

        public bool TrySave()
        {
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(_items, SerializerOptions));
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// 记录一次成功发送。文本与模式都相同视为同一条，更新后移到最前。
        /// </summary>
        public void Add(string? text, bool isHex)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            string value = text.Trim();

            _items.RemoveAll(i => string.Equals(i.Text, value, StringComparison.Ordinal) && i.IsHex == isHex);
            _items.Insert(0, new SendHistoryItem { Text = value, IsHex = isHex, LastUsed = DateTime.Now });

            if (_items.Count > MaxItems)
                _items.RemoveRange(MaxItems, _items.Count - MaxItems);
        }

        public void Clear() => _items.Clear();
    }
}
