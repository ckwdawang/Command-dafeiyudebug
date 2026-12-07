using System;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using log4net;
using SerialDemo.Common;
using SerialDemo.Models;
using SerialDemo.Services;

// ImplicitUsings 会同时引入 System.Threading 和 System.Windows.Forms，
// 两者都有 Timer 类型，这里显式指定用 WinForms 的（它跑在 UI 线程消息泵上）
using WinFormsTimer = System.Windows.Forms.Timer;

namespace SerialDemo.Forms
{
    public partial class MainForm : Form
    {
        private static readonly ILog _log = LogManager.GetLogger(typeof(MainForm));

        /// <summary>不写 BOM 的 UTF-8：串口数据不该被塞入 EF BB BF 三个字节。</summary>
        private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

        /// <summary>接收数据批量刷新间隔。50ms 意味着界面最多每秒刷 20 次，与数据量无关。</summary>
        private const int RxFlushIntervalMs = 50;

        /// <summary>接收区文本上限，超出后从头部裁掉一段，防止 RichTextBox 越用越卡。</summary>
        private const int MaxReceiveChars = 600_000;
        private const int TrimToChars = 300_000;

        private readonly ISerialPortService _serial = new SerialPortService();

        /// <summary>
        /// 接收暂存队列。串口 IO 线程只做入队，UI 线程定时批量取走并上屏，
        /// 这样高频数据不会把消息泵淹掉。
        /// </summary>
        private readonly ConcurrentQueue<ReceivedChunk> _rxQueue = new();

        private readonly WinFormsTimer _rxFlushTimer = new() { Interval = RxFlushIntervalMs };
        private readonly WinFormsTimer _autoSendTimer = new();
        private readonly WinFormsTimer _healthTimer = new() { Interval = 1000 };

        private long _rxBytes;
        private long _txBytes;
        private bool _closing;

        /// <summary>可选文本编码。ASCII 会把非英文字符替换成 '?'，发送前会提示一次。</summary>
        private static readonly string[] EncodingOptions = { "UTF-8", "GBK", "ASCII" };

        private static readonly Encoding GbkEncoding = CreateGbkEncoding();

        private readonly SendHistory _history = SendHistory.Load();

        /// <summary>重建历史下拉框时置位，避免 SelectedIndexChanged 误触发回填。</summary>
        private bool _suppressHistoryEvent;

        private readonly record struct ReceivedChunk(byte[] Data, DateTime Timestamp);

        /// <summary>当前选中的文本编码。</summary>
        private Encoding CurrentEncoding
        {
            get
            {
                string name = cbEncoding.SelectedItem as string ?? "UTF-8";
                return name switch
                {
                    "GBK" => GbkEncoding,
                    "ASCII" => Encoding.ASCII,
                    _ => Utf8NoBom
                };
            }
        }

        private static Encoding CreateGbkEncoding()
        {
            // .NET Core 起 GBK(936) 不在默认编码表内，必须先注册 CodePages 提供程序
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(936);
        }

        public MainForm()
        {
            InitializeComponent();

            _rxFlushTimer.Tick += RxFlushTimer_Tick;
            _autoSendTimer.Tick += AutoSendTimer_Tick;
            _healthTimer.Tick += HealthTimer_Tick;

            // Service 是长生命周期的，事件只订阅一次；内部每次 Open 会重新绑定底层端口
            _serial.DataReceived += Serial_DataReceived;
        }

        #region 启动与关闭

        private void MainForm_Load(object sender, EventArgs e)
        {
            AppConfig config = AppConfig.Load();

            InitSerialPortControls();
            ApplyConfig(config);
            RefreshHistoryCombo();

            UpdateState();
            UpdateCounters();

            _rxFlushTimer.Start();
            _healthTimer.Start();

            AppendLog("程序已启动。");
        }

        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (_serial.IsOpen)
            {
                DialogResult result = MessageBox.Show(this,
                    "串口正在使用中，退出程序将自动关闭串口。确定退出吗？",
                    "确认退出",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (result == DialogResult.No)
                {
                    e.Cancel = true;
                    return;
                }
            }

            _closing = true;

            _autoSendTimer.Stop();
            _healthTimer.Stop();
            _rxFlushTimer.Stop();

            // 退订事件要在 Dispose 之前，否则回调可能打到已释放的控件上
            _serial.DataReceived -= Serial_DataReceived;

            // 把队列里剩下的数据刷出来，避免丢掉最后几包
            try { RxFlushTimer_Tick(null, EventArgs.Empty); }
            catch (Exception ex) { _log.Warn($"退出前刷新接收区失败：{ex.Message}"); }

            if (!CollectConfig().TrySave())
                _log.Warn("保存界面配置失败。");

            if (!_history.TrySave())
                _log.Warn("保存发送历史失败。");

            try
            {
                _serial.Dispose();
            }
            catch (Exception ex)
            {
                _log.Warn($"退出时释放串口失败：{ex.Message}");
            }

            _autoSendTimer.Dispose();
            _healthTimer.Dispose();
            _rxFlushTimer.Dispose();
        }

        #endregion

        #region 初始化与配置

        private void InitSerialPortControls()
        {
            RefreshPortList();

            cbBaud.DropDownStyle = ComboBoxStyle.DropDownList;
            cbBaud.Items.AddRange(new object[]
            {
                "9600", "19200", "38400", "57600", "115200", "230400", "460800", "921600"
            });
            cbBaud.SelectedItem = "115200";

            cbDataBits.DropDownStyle = ComboBoxStyle.DropDownList;
            cbDataBits.Items.AddRange(new object[] { "5", "6", "7", "8" });
            cbDataBits.SelectedItem = "8";

            // StopBits.None 是非法通信值，必须过滤，否则用户选中后 Open() 必抛 ArgumentException
            cbStopBits.DropDownStyle = ComboBoxStyle.DropDownList;
            StopBits[] stopBitsItems = Enum.GetValues(typeof(StopBits))
                .Cast<StopBits>()
                .Where(sb => sb != StopBits.None)
                .OrderBy(sb => sb switch
                {
                    StopBits.One => 0,
                    StopBits.OnePointFive => 1,
                    StopBits.Two => 2,
                    _ => 3
                })
                .ToArray();
            cbStopBits.DataSource = stopBitsItems;
            cbStopBits.SelectedItem = StopBits.One;

            cbParity.DropDownStyle = ComboBoxStyle.DropDownList;
            cbParity.DataSource = Enum.GetValues(typeof(Parity));
            cbParity.SelectedItem = Parity.None;

            cbFlow.DropDownStyle = ComboBoxStyle.DropDownList;
            cbFlow.DataSource = Enum.GetValues(typeof(Handshake));
            cbFlow.SelectedItem = Handshake.None;

            cbEncoding.DropDownStyle = ComboBoxStyle.DropDownList;
            cbEncoding.Items.AddRange(EncodingOptions);
            cbEncoding.SelectedItem = "UTF-8";
        }

        private void ApplyConfig(AppConfig cfg)
        {
            if (!string.IsNullOrEmpty(cfg.PortName) && cbPort.Items.Contains(cfg.PortName))
                cbPort.SelectedItem = cfg.PortName;

            SelectComboByText(cbBaud, cfg.BaudRate.ToString());
            SelectComboByText(cbDataBits, cfg.DataBits.ToString());

            if (Enum.TryParse(cfg.StopBits, out StopBits stopBits) && stopBits != StopBits.None)
                cbStopBits.SelectedItem = stopBits;

            if (Enum.TryParse(cfg.Parity, out Parity parity))
                cbParity.SelectedItem = parity;

            if (Enum.TryParse(cfg.Handshake, out Handshake handshake))
                cbFlow.SelectedItem = handshake;

            SelectComboByText(cbEncoding, cfg.TextEncoding);

            chkHexTx.Checked = cfg.HexSend;
            chkHexRx.Checked = cfg.HexReceive;
            chkTimestamp.Checked = cfg.ShowTimestamp;
            chkAutoScroll.Checked = cfg.AutoScroll;

            int interval = Math.Clamp(cfg.AutoSendInterval,
                (int)numInterval.Minimum, (int)numInterval.Maximum);
            numInterval.Value = interval;
        }

        private AppConfig CollectConfig()
        {
            return new AppConfig
            {
                PortName = cbPort.Text,
                BaudRate = int.TryParse(cbBaud.Text, out int baud) ? baud : 115200,
                DataBits = int.TryParse(cbDataBits.Text, out int bits) ? bits : 8,
                StopBits = cbStopBits.SelectedItem is StopBits sb ? sb.ToString() : "One",
                Parity = cbParity.SelectedItem is Parity p ? p.ToString() : "None",
                Handshake = cbFlow.SelectedItem is Handshake h ? h.ToString() : "None",
                TextEncoding = cbEncoding.SelectedItem as string ?? "UTF-8",
                HexSend = chkHexTx.Checked,
                HexReceive = chkHexRx.Checked,
                ShowTimestamp = chkTimestamp.Checked,
                AutoScroll = chkAutoScroll.Checked,
                AutoSendInterval = (int)numInterval.Value
            };
        }

        private static void SelectComboByText(ComboBox combo, string text)
        {
            int index = combo.Items.IndexOf(text);
            if (index >= 0)
                combo.SelectedIndex = index;
        }

        private void RefreshPortList()
        {
            string previous = cbPort.Text;

            cbPort.Items.Clear();
            cbPort.DropDownStyle = ComboBoxStyle.DropDownList;

            string[] ports = SerialPort.GetPortNames();

            if (ports.Length > 0)
            {
                // 字典序会把 COM10 排在 COM2 前面，按数字重排更符合直觉
                string[] sorted = ports
                    .OrderBy(p => int.TryParse(p.AsSpan(3), out int n) ? n : int.MaxValue)
                    .ToArray();

                cbPort.Items.AddRange(sorted);

                if (sorted.Contains(previous))
                    cbPort.SelectedItem = previous;
                else
                    cbPort.SelectedIndex = 0;
            }
            else
            {
                // 占位项，打开前必须校验是否为合法 COM 名
                cbPort.Items.Add("未检测到串口");
                cbPort.SelectedIndex = 0;
            }
        }

        #endregion

        #region 发送历史

        /// <summary>
        /// 重建历史下拉框。索引 0 是占位项，索引 i+1 对应 _history.Items[i]。
        /// </summary>
        private void RefreshHistoryCombo()
        {
            _suppressHistoryEvent = true;
            try
            {
                cbHistory.Items.Clear();
                cbHistory.Items.Add("— 发送历史 —");

                foreach (SendHistoryItem item in _history.Items)
                {
                    string label = item.IsHex ? $"[HEX] {item.Text}" : item.Text;
                    cbHistory.Items.Add(TruncateForCombo(label, 60));
                }

                cbHistory.SelectedIndex = 0;
            }
            finally
            {
                _suppressHistoryEvent = false;
            }
        }

        private void cbHistory_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressHistoryEvent)
                return;

            int index = cbHistory.SelectedIndex - 1;
            if (index < 0 || index >= _history.Items.Count)
                return;

            SendHistoryItem item = _history.Items[index];

            _suppressHistoryEvent = true;
            try
            {
                chkHexTx.Checked = item.IsHex;
                txtSend.Text = item.Text;
                txtSend.SelectionStart = txtSend.TextLength;
                txtSend.Focus();

                // 复位到占位项，否则再次选同一条不会触发 SelectedIndexChanged
                cbHistory.SelectedIndex = 0;
            }
            finally
            {
                _suppressHistoryEvent = false;
            }
        }

        private static string TruncateForCombo(string text, int maxLength)
        {
            string singleLine = text.Replace("\r", " ").Replace("\n", " ");
            return singleLine.Length <= maxLength ? singleLine : singleLine[..maxLength] + "…";
        }

        #endregion

        #region 打开 / 关闭串口

        private void btnRefresh_Click(object sender, EventArgs e)
        {
            if (_serial.IsOpen)
            {
                Warn("串口已打开，刷新前请先关闭串口。");
                return;
            }

            RefreshPortList();
            UpdateState();
        }

        private void btnOpen_Click(object sender, EventArgs e)
        {
            if (_serial.IsOpen)
            {
                CloseSerial();
            }
            else
            {
                OpenSerial();
            }

            UpdateState();
        }

        private void OpenSerial()
        {
            string portName = cbPort.Text;

            if (string.IsNullOrWhiteSpace(portName))
            {
                Warn("请先选择一个串口。");
                return;
            }

            if (!portName.StartsWith("COM", StringComparison.OrdinalIgnoreCase))
            {
                Warn($"无效的串口名称：{portName}，请选择正确的 COM 端口。");
                return;
            }

            if (!int.TryParse(cbBaud.Text, out int baud) || !int.TryParse(cbDataBits.Text, out int bits))
            {
                Warn("波特率或数据位格式不正确。");
                return;
            }

            SerialSettings settings;
            try
            {
                settings = new SerialSettings(
                    portName,
                    baud,
                    bits,
                    cbStopBits.SelectedItem is StopBits sb ? sb : StopBits.One,
                    cbParity.SelectedItem is Parity p ? p : Parity.None,
                    cbFlow.SelectedItem is Handshake h ? h : Handshake.None);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is ArgumentOutOfRangeException)
            {
                Warn($"串口参数非法：{ex.Message}");
                return;
            }

            try
            {
                _serial.OpenPort(settings);
                AppendLog($"串口 {settings.PortName} 已打开（{settings}）");
            }
            catch (UnauthorizedAccessException)
            {
                Warn("串口被占用或权限不足，请检查是否有其他程序正在使用该串口。", "打开失败");
            }
            catch (IOException)
            {
                Warn("串口不存在或已被拔出。", "打开失败");
            }
            catch (Exception ex)
            {
                _log.Error($"打开串口失败：{ex.Message}", ex);
                Warn($"打开串口失败：{ex.Message}", "打开失败");
            }
        }

        private void CloseSerial()
        {
            try
            {
                _serial.ClosePort();
                AppendLog("串口已关闭。");
            }
            catch (Exception ex)
            {
                _log.Warn($"关闭串口异常：{ex.Message}");
                Warn($"关闭串口失败：{ex.Message}", "错误");
            }
        }

        /// <summary>
        /// 设备被拔出等被动断开场景的统一处理。只能在 UI 线程调用。
        /// </summary>
        private void HandleDisconnected(string reason)
        {
            _log.Warn($"串口断开：{reason}");

            _autoSendTimer.Stop();
            if (chkAutoTx.Checked)
                chkAutoTx.Checked = false;

            try
            {
                _serial.ClosePort();
            }
            catch (Exception ex)
            {
                _log.Warn($"断开后关闭串口异常：{ex.Message}");
            }

            UpdateState();
            AppendLog($"[已断开] {reason}");
        }

        #endregion

        #region 发送

        private void btnSend_Click(object sender, EventArgs e)
        {
            SendCurrentInput(silent: false);
        }

        private void txtSend_KeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+Enter 发送，避免和普通回车换行冲突
            if (e.Control && e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                e.Handled = true;
                SendCurrentInput(silent: false);
            }
        }

        private void btnClearTx_Click(object sender, EventArgs e)
        {
            txtSend.Clear();
            txtSend.Focus();
        }

        private void chkAutoTx_CheckedChanged(object sender, EventArgs e)
        {
            if (chkAutoTx.Checked)
            {
                if (!_serial.IsOpen)
                {
                    chkAutoTx.Checked = false;
                    Warn("请先打开串口再启用定时发送。");
                    return;
                }

                if (string.IsNullOrWhiteSpace(txtSend.Text))
                {
                    chkAutoTx.Checked = false;
                    Warn("发送内容为空，无法启用定时发送。");
                    return;
                }

                _autoSendTimer.Interval = (int)numInterval.Value;
                _autoSendTimer.Start();
                AppendLog($"定时发送已启动，间隔 {_autoSendTimer.Interval} ms");
            }
            else
            {
                _autoSendTimer.Stop();
                AppendLog("定时发送已停止。");
            }
        }

        private void numInterval_ValueChanged(object sender, EventArgs e)
        {
            if (_autoSendTimer.Enabled)
                _autoSendTimer.Interval = (int)numInterval.Value;
        }

        private void AutoSendTimer_Tick(object? sender, EventArgs e)
        {
            if (!SendCurrentInput(silent: true))
            {
                // 定时发送失败时静默停止，避免每秒弹一个对话框
                _autoSendTimer.Stop();
                if (chkAutoTx.Checked)
                    chkAutoTx.Checked = false;
                AppendLog("定时发送已自动停止（发送失败）。");
            }
        }

        /// <summary>
        /// 把发送框内容按当前模式转成字节并写入串口。
        /// </summary>
        /// <param name="silent">true 表示定时发送调用，失败不弹窗，只记日志。</param>
        private bool SendCurrentInput(bool silent)
        {
            if (!_serial.IsOpen)
            {
                if (!silent) Warn("串口未打开，请先打开串口。");
                return false;
            }

            string text = txtSend.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                if (!silent) Warn("发送内容不能为空。");
                return false;
            }

            byte[] payload;
            if (chkHexTx.Checked)
            {
                if (!HexConverter.TryParse(text, out payload, out string error))
                {
                    if (!silent) Warn(error, "HEX 格式错误");
                    return false;
                }
            }
            else
            {
                // ASCII 会把中文等字符静默替换成 '?'，这种情况先提醒一次
                if (CurrentEncoding.CodePage == Encoding.ASCII.CodePage && text.Any(c => c > 127))
                {
                    if (!silent)
                    {
                        DialogResult confirm = MessageBox.Show(this,
                            "当前编码为 ASCII，中文等非英文字符会被替换成 '?'。\n建议改用 UTF-8 或 GBK。仍要发送吗？",
                            "编码提示",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Warning);

                        if (confirm != DialogResult.Yes)
                            return false;
                    }
                }

                payload = CurrentEncoding.GetBytes(text);
            }

            if (payload.Length == 0)
            {
                if (!silent) Warn("发送内容不能为空。");
                return false;
            }

            try
            {
                _serial.Write(payload);

                _txBytes += payload.Length;
                UpdateCounters();

                // 记录历史：定时发送时不立即重建下拉框，避免每秒刷一次
                _history.Add(text, chkHexTx.Checked);
                if (!silent)
                    RefreshHistoryCombo();

                string display = chkHexTx.Checked ? HexConverter.ToHexString(payload) : text;
                AppendLog($"[发送 {payload.Length} 字节] {display}");
                return true;
            }
            catch (InvalidOperationException)
            {
                if (!silent) Warn("串口未打开，请先打开串口。");
                return false;
            }
            catch (TimeoutException)
            {
                AppendLog("[发送超时] 设备未响应，请检查流控设置或硬件连接。");
                if (!silent) Warn("发送超时：设备未响应。若启用了 RTS/CTS 流控，请确认接线。", "发送超时");
                return false;
            }
            catch (IOException ex)
            {
                _log.Warn($"发送失败（设备可能已断开）：{ex.Message}");
                HandleDisconnected("发送失败，设备可能已断开");
                if (!silent) Warn("发送失败：设备可能已断开。", "发送失败");
                return false;
            }
            catch (Exception ex)
            {
                _log.Error($"发送失败：{ex.Message}", ex);
                AppendLog($"[发送失败] {ex.Message}");
                if (!silent) Warn($"发送失败：{ex.Message}", "发送失败");
                return false;
            }
        }

        #endregion

        #region 接收

        /// <summary>
        /// 串口 IO 线程回调。**只入队**，绝不触碰任何控件。
        /// </summary>
        private void Serial_DataReceived(byte[] data)
        {
            if (data == null || data.Length == 0)
                return;

            _rxQueue.Enqueue(new ReceivedChunk(data, DateTime.Now));
        }

        private void RxFlushTimer_Tick(object? sender, EventArgs e)
        {
            if (_rxQueue.IsEmpty)
                return;

            StringBuilder sb = new StringBuilder();
            int received = 0;

            while (_rxQueue.TryDequeue(out ReceivedChunk chunk))
            {
                AppendChunkText(sb, chunk);
                received += chunk.Data.Length;
            }

            if (received == 0)
                return;

            _rxBytes += received;
            AppendReceiveText(sb.ToString());
            UpdateCounters();
        }

        private void AppendChunkText(StringBuilder sb, ReceivedChunk chunk)
        {
            if (chkTimestamp.Checked)
                sb.Append('[').Append(chunk.Timestamp.ToString("HH:mm:ss.fff")).Append("] ");

            sb.Append(chkHexRx.Checked
                ? HexConverter.ToHexString(chunk.Data)
                : CurrentEncoding.GetString(chunk.Data));

            sb.Append("\r\n");
        }

        private void AppendReceiveText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;

            // 超出上限先裁掉头部，避免 RichTextBox 随着运行时间越来越慢
            if (txtReceive.TextLength > MaxReceiveChars)
            {
                txtReceive.Select(0, TrimToChars);
                txtReceive.SelectedText = string.Empty;
            }

            txtReceive.AppendText(text);

            if (chkAutoScroll.Checked)
            {
                txtReceive.SelectionStart = txtReceive.TextLength;
                txtReceive.ScrollToCaret();
            }
        }

        /// <summary>界面日志。可在任意线程调用，内部会切回 UI 线程。</summary>
        private void AppendLog(string message)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLog), message);
                return;
            }

            AppendReceiveText($"[{DateTime.Now:HH:mm:ss.fff}] {message}\r\n");
        }

        private void btnClearRx_Click(object sender, EventArgs e)
        {
            txtReceive.Clear();
            _rxBytes = 0;
            UpdateCounters();
        }

        private void btnSaveLog_Click(object sender, EventArgs e)
        {
            if (txtReceive.TextLength == 0)
            {
                Warn("接收区没有内容可保存。");
                return;
            }

            using SaveFileDialog dialog = new()
            {
                Title = "保存接收日志",
                Filter = "文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
                FileName = $"SerialLog_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                File.WriteAllText(dialog.FileName, txtReceive.Text, Utf8NoBom);
                AppendLog($"[保存] 日志已写入 {dialog.FileName}");
            }
            catch (Exception ex)
            {
                _log.Error($"保存日志失败：{ex.Message}", ex);
                MessageBox.Show(this, $"保存失败：{ex.Message}", "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        #endregion

        #region 掉线检测

        /// <summary>
        /// USB 转串口被拔掉后，SerialPort.IsOpen 仍会返回 true，单靠它判断不出来。
        /// 这里每秒核对一次系统端口列表，端口消失即判定断开。
        /// </summary>
        private void HealthTimer_Tick(object? sender, EventArgs e)
        {
            if (_closing || !_serial.IsOpen)
                return;

            string? portName = _serial.CurrentSettings?.PortName;
            if (string.IsNullOrEmpty(portName))
                return;

            try
            {
                bool exists = SerialPort.GetPortNames()
                    .Any(p => string.Equals(p, portName, StringComparison.OrdinalIgnoreCase));

                if (!exists)
                {
                    HandleDisconnected($"{portName} 已从系统中移除");
                }
            }
            catch (Exception ex)
            {
                _log.Debug($"端口存在性检测失败：{ex.Message}");
            }
        }

        #endregion

        #region 状态刷新

        private void UpdateState()
        {
            bool isOpen = _serial.IsOpen;

            cbPort.Enabled = !isOpen;
            cbBaud.Enabled = !isOpen;
            cbDataBits.Enabled = !isOpen;
            cbParity.Enabled = !isOpen;
            cbStopBits.Enabled = !isOpen;
            cbFlow.Enabled = !isOpen;
            btnRefresh.Enabled = !isOpen;

            btnOpen.Text = isOpen ? "关闭串口" : "打开串口";
            btnSend.Enabled = isOpen;
            chkAutoTx.Enabled = isOpen;

            // 串口关了还挂着定时发送会一直报错，这里主动停掉
            if (!isOpen && chkAutoTx.Checked)
                chkAutoTx.Checked = false;

            lblStatus.Text = isOpen ? "已连接" : "未连接";
            lblStatus.ForeColor = isOpen ? Color.ForestGreen : Color.Gray;
            lblPortInfo.Text = isOpen ? _serial.CurrentSettings?.ToString() ?? "—" : "未选择串口";
        }

        private void UpdateCounters()
        {
            lblRxCount.Text = $"收: {HexConverter.FormatByteCount(_rxBytes)}";
            lblTxCount.Text = $"发: {HexConverter.FormatByteCount(_txBytes)}";
        }

        private void Warn(string message, string title = "提示")
        {
            MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        #endregion
    }
}
