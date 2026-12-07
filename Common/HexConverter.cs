using System;
using System.Text;

namespace SerialDemo.Common
{
    /// <summary>
    /// HEX 字符串与字节数组互转。无状态工具类，不依赖任何 UI 类型。
    /// </summary>
    public static class HexConverter
    {
        /// <summary>
        /// 把用户输入的 HEX 文本解析成字节数组。
        /// 支持空格 / 逗号 / 分号 / 短横线分隔，也支持 0x 前缀与大小写混写。
        /// 失败时返回 false 并给出可直接展示给用户的原因，**不抛异常**。
        /// </summary>
        public static bool TryParse(string? input, out byte[] result, out string error)
        {
            result = Array.Empty<byte>();
            error = string.Empty;

            if (string.IsNullOrWhiteSpace(input))
            {
                error = "发送内容不能为空。";
                return false;
            }

            // 先剥离所有分隔符和 0x 前缀，得到纯 HEX 字符序列
            StringBuilder digits = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];

                if (char.IsWhiteSpace(c) || c == ',' || c == ';' || c == '-')
                    continue;

                // 0x / 0X 前缀整体丢弃，后面的两位数字照常参与解析
                if (c == '0' && i + 1 < input.Length && (input[i + 1] == 'x' || input[i + 1] == 'X'))
                {
                    i++;          // 跳过 'x'
                    continue;     // '0' 也不追加
                }

                if (!Uri.IsHexDigit(c))
                {
                    error = $"包含非法 HEX 字符：'{c}'（第 {i + 1} 个字符）。";
                    return false;
                }

                digits.Append(c);
            }

            if (digits.Length == 0)
            {
                error = "发送内容不能为空。";
                return false;
            }

            if (digits.Length % 2 != 0)
            {
                error = $"HEX 字符个数必须为偶数，当前有 {digits.Length} 个。";
                return false;
            }

            byte[] buffer = new byte[digits.Length / 2];
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = Convert.ToByte(digits.ToString(i * 2, 2), 16);
            }

            result = buffer;
            return true;
        }

        /// <summary>
        /// 字节数组转成 "AA 55 01" 形式。空数组返回空字符串。
        /// </summary>
        public static string ToHexString(byte[]? data, string separator = " ")
        {
            if (data == null || data.Length == 0)
                return string.Empty;

            StringBuilder sb = new StringBuilder(data.Length * 3);
            for (int i = 0; i < data.Length; i++)
            {
                if (i > 0)
                    sb.Append(separator);
                sb.Append(data[i].ToString("X2"));
            }
            return sb.ToString();
        }

        /// <summary>
        /// 字节数格式化为易读文本，用于状态栏统计。
        /// </summary>
        public static string FormatByteCount(long bytes)
        {
            if (bytes < 1024)
                return $"{bytes} B";
            if (bytes < 1024L * 1024)
                return $"{bytes / 1024.0:F1} KB";
            return $"{bytes / (1024.0 * 1024):F2} MB";
        }
    }
}
