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

        // ==================== 指令扩展表 ====================
        private const int ExtMinWidth = 340;
        private const int ExtMaxWidth = 900;

        private readonly Panel _pnlExt = new();
        private readonly Label _lblExtTitle = new();
        private readonly DataGridView _dgvCommands = new();
        private readonly CheckBox _chkLoopSend = new();
        private readonly NumericUpDown _numLoopRounds = new();
        private readonly CheckBox _chkWaitResponse = new();
        private readonly NumericUpDown _numResponseTimeout = new();
        private readonly WinFormsTimer _extSlideTimer = new() { Interval = 15 };

        private CommandTableConfig _commandConfig = new();
        private bool _extVisible;
        private int _extPanelWidth = 520;

        private bool _draggingExt;
        private int _dragStartScreenX;
        private int _dragStartWidth;

        private readonly WinFormsTimer _loopTimer = new();
        private List<int> _loopRows = new();
        private int _loopCursor;
        private int _loopRound;
        private int _loopTargetRounds = 1;
        private bool _loopRunning;
        private bool _suppressLoopEvent;

        /// <summary>当前是否处于「已发出、正在等应答」状态。</summary>
        private bool _waitingResponse;

        /// <summary>刚发送出去的那一行，应答超时后要用它的延时。</summary>
        private int _currentLoopRow = -1;

        private int _timeoutCount;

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

            BuildExtPanel();

            btnModbus.Click += BtnModbus_Click;
            btnPointTable.Click += BtnPointTable_Click;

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
            LoadCommandTable();
            LayoutExtPanel();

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

            if (!CollectCommandConfig().TrySave())
                _log.Warn("保存指令扩展表失败。");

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

            // 循环发送正在等应答：把「收到数据」这件事切回 UI 线程处理
            if (_waitingResponse)
                BeginInvoke(new Action(OnLoopResponseReceived));
        }

        /// <summary>
        /// 循环发送期间收到应答。由 BeginInvoke 保证在 UI 线程执行。
        /// </summary>
        private void OnLoopResponseReceived()
        {
            if (!_waitingResponse)
                return;

            _waitingResponse = false;
            _loopTimer.Stop();

            AppendLog("[循环发送] 收到应答");

            // 应答到了也要等该行的延时再发下一条，保持节奏一致
            _loopTimer.Interval = Math.Max(GetCurrentRowDelay(), 10);
            _loopTimer.Start();
        }

        /// <summary>刚发送那一行的延时值；行号失效时退回 1000ms。</summary>
        private int GetCurrentRowDelay()
        {
            if (_currentLoopRow < 0 || _currentLoopRow >= _dgvCommands.Rows.Count)
                return 1000;

            return GetRowDelay(_dgvCommands.Rows[_currentLoopRow]);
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

            if (!isOpen && _loopRunning)
                StopLoop("串口已关闭");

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

        /// <summary>打开 Modbus RTU 调试器。与主界面共用同一个串口服务实例。</summary>
        private void BtnModbus_Click(object? sender, EventArgs e)
        {
            using ModbusForm form = new(_serial);
            form.ShowDialog(this);
        }

        /// <summary>打开通用数据点表面板。点位配置存 points.json，换设备只换配置。</summary>
        private void BtnPointTable_Click(object? sender, EventArgs e)
        {
            using PointTableForm form = new(_serial);
            form.ShowDialog(this);
        }

        #region 指令扩展表

        /// <summary>
        /// 用代码构建右侧浮层面板。刻意不放进 TableLayoutPanel：
        /// 浮层用绝对定位覆盖在内容上，接收区不会因为面板开合而重排。
        /// </summary>
        private void BuildExtPanel()
        {
            _pnlExt.Visible = false;
            _pnlExt.Width = 0;
            _pnlExt.BackColor = Color.White;
            _pnlExt.BorderStyle = BorderStyle.FixedSingle;
            _pnlExt.Padding = new Padding(6, 0, 0, 0);   // 左侧 6px 留作拖拽热区
            _pnlExt.Paint += PnlExt_Paint;
            _pnlExt.MouseDown += PnlExt_MouseDown;
            _pnlExt.MouseMove += PnlExt_MouseMove;
            _pnlExt.MouseUp += PnlExt_MouseUp;

            _lblExtTitle.Text = "指令扩展表";
            _lblExtTitle.Dock = DockStyle.Top;
            _lblExtTitle.Height = 30;
            _lblExtTitle.TextAlign = ContentAlignment.MiddleLeft;
            _lblExtTitle.Padding = new Padding(6, 0, 0, 0);
            _lblExtTitle.BackColor = Color.FromArgb(240, 242, 245);
            _lblExtTitle.Font = new Font(Font, FontStyle.Bold);

            FlowLayoutPanel loopBar = new()
            {
                Dock = DockStyle.Top,
                Height = 36,
                Padding = new Padding(4, 5, 4, 0),
                WrapContents = false
            };

            _chkLoopSend.Text = "循环发送";
            _chkLoopSend.AutoSize = true;
            _chkLoopSend.Margin = new Padding(2, 5, 10, 0);
            _chkLoopSend.CheckedChanged += ChkLoopSend_CheckedChanged;

            Label lblRounds = new()
            {
                Text = "轮次",
                AutoSize = false,
                Size = new Size(34, 23),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 4, 2, 0)
            };

            _numLoopRounds.Minimum = 1;
            _numLoopRounds.Maximum = 9999;
            _numLoopRounds.Value = 1;
            _numLoopRounds.Size = new Size(58, 23);
            _numLoopRounds.Margin = new Padding(0, 4, 2, 0);

            Label lblTimes = new()
            {
                Text = "次",
                AutoSize = false,
                Size = new Size(20, 23),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 4, 10, 0)
            };

            _chkWaitResponse.Text = "等应答";
            _chkWaitResponse.AutoSize = true;
            _chkWaitResponse.Margin = new Padding(0, 5, 6, 0);

            Label lblRespTimeout = new()
            {
                Text = "超时",
                AutoSize = false,
                Size = new Size(34, 23),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 4, 2, 0)
            };

            _numResponseTimeout.Minimum = 50;
            _numResponseTimeout.Maximum = 10000;
            _numResponseTimeout.Increment = 50;
            _numResponseTimeout.Value = 500;
            _numResponseTimeout.Size = new Size(66, 23);
            _numResponseTimeout.Margin = new Padding(0, 4, 3, 0);

            Label lblRespUnit = new()
            {
                Text = "ms",
                AutoSize = false,
                Size = new Size(22, 23),
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 4, 8, 0)
            };

            Button btnHelp = new()
            {
                Text = "?",
                Size = new Size(24, 24),
                Margin = new Padding(0, 3, 0, 0),
                Cursor = Cursors.Hand
            };
            btnHelp.Click += BtnExtHelp_Click;

            loopBar.Controls.AddRange(new Control[]
            {
                _chkLoopSend, lblRounds, _numLoopRounds, lblTimes,
                _chkWaitResponse, lblRespTimeout, _numResponseTimeout, lblRespUnit, btnHelp
            });

            BuildCommandGrid();

            FlowLayoutPanel footer = new()
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                Padding = new Padding(6, 4, 6, 0),
                WrapContents = false,
                BackColor = Color.FromArgb(248, 249, 250)
            };

            Button btnAdd = new() { Text = "+", Size = new Size(40, 26), Margin = new Padding(0, 2, 6, 0) };
            btnAdd.Click += BtnAddRow_Click;

            Button btnRemove = new() { Text = "−", Size = new Size(40, 26), Margin = new Padding(0, 2, 6, 0) };
            btnRemove.Click += BtnRemoveRow_Click;

            Label lblHint = new()
            {
                Text = "增删配置行",
                AutoSize = false,
                Size = new Size(84, 26),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.Gray,
                Margin = new Padding(0, 2, 0, 0)
            };

            footer.Controls.AddRange(new Control[] { btnAdd, btnRemove, lblHint });

            // 添加顺序决定 Dock 布局顺序：Fill 先加，Top/Bottom 后加
            _pnlExt.Controls.Add(_dgvCommands);
            _pnlExt.Controls.Add(footer);
            _pnlExt.Controls.Add(loopBar);
            _pnlExt.Controls.Add(_lblExtTitle);

            Controls.Add(_pnlExt);
            _pnlExt.BringToFront();

            _extSlideTimer.Tick += ExtSlideTimer_Tick;
            _loopTimer.Tick += LoopTimer_Tick;

            Resize += (_, _) => LayoutExtPanel();
            btnExtConfig.Click += BtnExtConfig_Click;
        }

        private void BuildCommandGrid()
        {
            _dgvCommands.Dock = DockStyle.Fill;
            _dgvCommands.AllowUserToAddRows = false;
            _dgvCommands.AllowUserToDeleteRows = false;
            _dgvCommands.AllowUserToResizeRows = false;
            _dgvCommands.RowHeadersVisible = false;
            _dgvCommands.BackgroundColor = Color.White;
            _dgvCommands.BorderStyle = BorderStyle.FixedSingle;
            _dgvCommands.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _dgvCommands.MultiSelect = false;
            _dgvCommands.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            _dgvCommands.RowTemplate.Height = 24;
            _dgvCommands.ColumnHeadersHeight = 28;
            _dgvCommands.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _dgvCommands.GridColor = Color.FromArgb(230, 230, 230);

            DataGridViewCheckBoxColumn colHex = new()
            {
                Name = "colHex",
                HeaderText = "HEX发送",
                Width = 58,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            DataGridViewTextBoxColumn colText = new()
            {
                Name = "colText",
                HeaderText = "字符串",
                Width = 150,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            DataGridViewButtonColumn colSend = new()
            {
                Name = "colSend",
                HeaderText = "发送",
                Width = 118,
                // 每行按钮文字由该行备注决定，不能用统一列文本
                UseColumnTextForButtonValue = false,
                SortMode = DataGridViewColumnSortMode.NotSortable
            };

            DataGridViewTextBoxColumn colOrder = new()
            {
                Name = "colOrder",
                HeaderText = "顺序",
                Width = 44,
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter,
                    BackColor = Color.FromArgb(250, 250, 250)
                }
            };

            DataGridViewTextBoxColumn colDelay = new()
            {
                Name = "colDelay",
                HeaderText = "延时(ms)",
                Width = 68,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    Alignment = DataGridViewContentAlignment.MiddleCenter
                }
            };

            _dgvCommands.Columns.AddRange(new DataGridViewColumn[] { colHex, colText, colSend, colOrder, colDelay });

            _dgvCommands.CellDoubleClick += DgvCommands_CellDoubleClick;
            _dgvCommands.CellContentClick += DgvCommands_CellContentClick;

            // 用户误输入非数字时不要弹异常对话框，静默回滚
            _dgvCommands.DataError += (_, e) => { e.ThrowException = false; };
        }

        #region 面板开合与拖拽

        private void BtnExtConfig_Click(object? sender, EventArgs e)
        {
            _extVisible = !_extVisible;
            btnExtConfig.Text = _extVisible ? "隐藏" : "指令扩展表";

            if (_extVisible)
            {
                _pnlExt.Visible = true;
                _pnlExt.Width = 0;
                LayoutExtPanel();
            }

            _extSlideTimer.Start();
        }

        private void ExtSlideTimer_Tick(object? sender, EventArgs e)
        {
            int target = _extVisible ? _extPanelWidth : 0;
            int current = _pnlExt.Width;

            if (current == target)
            {
                _extSlideTimer.Stop();
                if (!_extVisible)
                    _pnlExt.Visible = false;
                return;
            }

            int distance = Math.Abs(target - current);
            int step = Math.Max(24, distance / 3);
            int next = current < target
                ? Math.Min(current + step, target)
                : Math.Max(current - step, target);

            _pnlExt.Width = next;
            LayoutExtPanel();
        }

        /// <summary>
        /// 面板贴右定位，顶部从串口配置区下方开始：
        /// 只覆盖数据区右侧，配置区与状态栏保持完整可见。
        /// </summary>
        private void LayoutExtPanel()
        {
            int top = tblRoot.Top + grpConfig.Top + grpConfig.Height;
            int height = Math.Max(0, ClientSize.Height - top - statusBar.Height);
            _pnlExt.SetBounds(ClientSize.Width - _pnlExt.Width, top, _pnlExt.Width, height);
        }

        private void PnlExt_Paint(object? sender, PaintEventArgs e)
        {
            // 左边缘画一道细线作为可拖拽的视觉提示
            using Pen pen = new(Color.FromArgb(180, 180, 180));
            e.Graphics.DrawLine(pen, 3, 0, 3, _pnlExt.Height);
        }

        private void PnlExt_MouseDown(object? sender, MouseEventArgs e)
        {
            if (e.X > 6) return;

            _draggingExt = true;
            _dragStartScreenX = Cursor.Position.X;
            _dragStartWidth = _pnlExt.Width;
            _pnlExt.Capture = true;
        }

        private void PnlExt_MouseMove(object? sender, MouseEventArgs e)
        {
            if (!_draggingExt) return;

            // 向左拖动（delta 为负）应增大宽度
            int delta = Cursor.Position.X - _dragStartScreenX;
            int width = Math.Clamp(_dragStartWidth - delta, ExtMinWidth, ExtMaxWidth);

            _extPanelWidth = width;
            _pnlExt.Width = width;
            LayoutExtPanel();
        }

        private void PnlExt_MouseUp(object? sender, MouseEventArgs e)
        {
            _draggingExt = false;
            _pnlExt.Capture = false;
        }

        #endregion

        #region 配置行读写

        private static bool GetRowHex(DataGridViewRow row)
            => row.Cells["colHex"].Value is bool flag && flag;

        private static string GetRowText(DataGridViewRow row)
            => Convert.ToString(row.Cells["colText"].Value)?.Trim() ?? string.Empty;

        /// <summary>
        /// 行备注为空时按钮显示「发送」，有备注则直接以备注作为按钮文字，
        /// 让每一行一眼能看出这条指令是干什么的。
        /// </summary>
        private static string GetSendButtonText(string? note)
            => string.IsNullOrWhiteSpace(note) ? "发送" : note.Trim();

        private void LoadCommandTable()
        {
            _commandConfig = CommandTableConfig.Load();

            _dgvCommands.Rows.Clear();

            foreach (CommandRowConfig cfg in _commandConfig.Rows)
            {
                int index = _dgvCommands.Rows.Add(cfg.IsHex, cfg.Text, GetSendButtonText(cfg.Note), string.Empty, cfg.Delay);
                DataGridViewRow row = _dgvCommands.Rows[index];
                row.Tag = cfg.Note;

                if (!string.IsNullOrEmpty(cfg.Note))
                {
                    row.Cells["colText"].ToolTipText = cfg.Note;
                    row.Cells["colSend"].ToolTipText = cfg.Note;
                }
            }

            _numLoopRounds.Value = Math.Clamp(_commandConfig.LoopRounds, 1, 9999);
            _chkWaitResponse.Checked = _commandConfig.WaitResponse;
            _numResponseTimeout.Value = Math.Clamp(_commandConfig.ResponseTimeoutMs, 50, 10000);

            RenumberRows();
        }

        private CommandTableConfig CollectCommandConfig()
        {
            CommandTableConfig cfg = new()
            {
                LoopRounds = (int)_numLoopRounds.Value,
                WaitResponse = _chkWaitResponse.Checked,
                ResponseTimeoutMs = (int)_numResponseTimeout.Value
            };

            foreach (DataGridViewRow row in _dgvCommands.Rows)
            {
                if (row.IsNewRow) continue;

                cfg.Rows.Add(new CommandRowConfig
                {
                    IsHex = GetRowHex(row),
                    Text = GetRowText(row),
                    Note = row.Tag as string ?? string.Empty,
                    Delay = GetRowDelay(row)
                });
            }

            return cfg;
        }

        private void RenumberRows()
        {
            for (int i = 0; i < _dgvCommands.Rows.Count; i++)
                _dgvCommands.Rows[i].Cells["colOrder"].Value = i + 1;
        }

        private static int GetRowDelay(DataGridViewRow row)
        {
            string raw = Convert.ToString(row.Cells["colDelay"].Value) ?? string.Empty;
            return int.TryParse(raw, out int delay) ? Math.Clamp(delay, 0, 600_000) : 1000;
        }

        private void BtnAddRow_Click(object? sender, EventArgs e)
        {
            int index = _dgvCommands.Rows.Add(false, string.Empty, "发送", string.Empty, 1000);
            RenumberRows();

            _dgvCommands.ClearSelection();
            _dgvCommands.Rows[index].Selected = true;
            _dgvCommands.FirstDisplayedScrollingRowIndex = index;
        }

        private void BtnRemoveRow_Click(object? sender, EventArgs e)
        {
            if (_dgvCommands.Rows.Count <= 1)
            {
                Warn("至少保留 1 行配置。");
                return;
            }

            int index = _dgvCommands.CurrentCell?.RowIndex ?? _dgvCommands.Rows.Count - 1;
            if (index < 0 || index >= _dgvCommands.Rows.Count)
                index = _dgvCommands.Rows.Count - 1;

            _dgvCommands.Rows.RemoveAt(index);
            RenumberRows();
        }

        /// <summary>
        /// 双击「字符串」列给该行写备注。备注同时作为：
        /// 该行发送按钮的文字（未填则回落为「发送」）、单元格悬停提示。备注不参与发送内容。
        /// </summary>
        private void DgvCommands_CellDoubleClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_dgvCommands.Columns[e.ColumnIndex].Name != "colText") return;

            DataGridViewRow row = _dgvCommands.Rows[e.RowIndex];
            string current = row.Tag as string ?? string.Empty;
            string rowText = GetRowText(row);

            // 弹窗里带上这一行的指令内容，避免用户忘记自己在给哪一行命名
            string caption = string.IsNullOrEmpty(rowText)
                ? $"第 {e.RowIndex + 1} 行 · 空行"
                : $"第 {e.RowIndex + 1} 行 · {TruncateForCombo(rowText, 24)}";

            string? note = PromptText("行备注", "给这一行指令写一句说明（会显示在发送按钮上，如「握手」「复位」）：", current, caption);
            if (note == null) return;

            row.Tag = note;
            row.Cells["colText"].ToolTipText = note;
            // 备注同时作为该行发送按钮的文字
            row.Cells["colSend"].Value = GetSendButtonText(note);
            row.Cells["colSend"].ToolTipText = note;
        }

        /// <summary>点击行内「发送」按钮，单独发送该行。</summary>
        private void DgvCommands_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (_dgvCommands.Columns[e.ColumnIndex].Name != "colSend") return;

            if (!_serial.IsOpen)
            {
                Warn("串口未打开，请先打开串口。");
                return;
            }

            string text = GetRowText(_dgvCommands.Rows[e.RowIndex]);
            if (string.IsNullOrEmpty(text))
            {
                Warn("该行内容为空，没有可发送的指令。");
                return;
            }

            SendRow(e.RowIndex);
        }

        #endregion

        #region 循环发送

        private void ChkLoopSend_CheckedChanged(object? sender, EventArgs e)
        {
            if (_suppressLoopEvent) return;

            if (_chkLoopSend.Checked)
                StartLoop();
            else
                StopLoop("已手动停止");
        }

        private void StartLoop()
        {
            if (!_serial.IsOpen)
            {
                _chkLoopSend.Checked = false;
                Warn("请先打开串口再启用循环发送。");
                return;
            }

            // 与单条定时发送互斥：两套定时器同时跑会互相打乱节奏
            if (chkAutoTx.Checked)
                chkAutoTx.Checked = false;

            List<int> rows = new();
            for (int i = 0; i < _dgvCommands.Rows.Count; i++)
            {
                if (!string.IsNullOrEmpty(GetRowText(_dgvCommands.Rows[i])))
                    rows.Add(i);
            }

            if (rows.Count == 0)
            {
                _chkLoopSend.Checked = false;
                Warn("指令扩展表里没有可发送的内容。");
                return;
            }

            _loopRows = rows;
            _loopCursor = 0;
            _loopRound = 0;
            _loopTargetRounds = (int)_numLoopRounds.Value;
            _loopRunning = true;
            _waitingResponse = false;
            _currentLoopRow = -1;
            _timeoutCount = 0;

            string mode = _chkWaitResponse.Checked
                ? $"，等应答（超时 {_numResponseTimeout.Value} ms）"
                : string.Empty;

            AppendLog($"[循环发送] 启动：{rows.Count} 条有效指令，共 {_loopTargetRounds} 轮{mode}");
            LoopSendNext();
        }

        private void LoopSendNext()
        {
            if (!_loopRunning) return;

            if (_loopCursor >= _loopRows.Count)
            {
                _loopRound++;

                if (_loopRound >= _loopTargetRounds)
                {
                    string tail = _timeoutCount > 0 ? $"，其中 {_timeoutCount} 次应答超时" : string.Empty;
                    StopLoop($"完成 {_loopTargetRounds} 轮发送{tail}");
                    return;
                }

                _loopCursor = 0;
                AppendLog($"[循环发送] 进入第 {_loopRound + 1} 轮");
            }

            int rowIndex = _loopRows[_loopCursor];
            _currentLoopRow = rowIndex;

            // 先置位再发送：应答可能在 Write 返回前就已经到达
            bool waitResponse = _chkWaitResponse.Checked;
            _waitingResponse = waitResponse;

            if (!SendRow(rowIndex))
            {
                _waitingResponse = false;
                StopLoop("发送失败，循环已停止");
                return;
            }

            _loopCursor++;

            if (waitResponse)
            {
                // 等应答模式：先按超时时间计时，收到数据会提前推进
                _loopTimer.Interval = Math.Max((int)_numResponseTimeout.Value, 50);
            }
            else
            {
                _loopTimer.Interval = Math.Max(GetRowDelay(_dgvCommands.Rows[rowIndex]), 10);
            }

            _loopTimer.Start();
        }

        private void LoopTimer_Tick(object? sender, EventArgs e)
        {
            _loopTimer.Stop();

            if (_waitingResponse)
            {
                // 等应答超时：记一笔，但仍继续下一条（设备偶尔丢包不该打断整轮）
                _waitingResponse = false;
                _timeoutCount++;
                AppendLog($"[循环发送] 第 {_currentLoopRow + 1} 行应答超时（{_numResponseTimeout.Value} ms），继续下一条");

                _loopTimer.Interval = Math.Max(GetCurrentRowDelay(), 10);
                _loopTimer.Start();
                return;
            }

            LoopSendNext();
        }

        private void StopLoop(string reason)
        {
            bool wasRunning = _loopRunning;

            _loopRunning = false;
            _waitingResponse = false;
            _currentLoopRow = -1;
            _loopTimer.Stop();

            if (_chkLoopSend.Checked)
            {
                _suppressLoopEvent = true;
                try { _chkLoopSend.Checked = false; }
                finally { _suppressLoopEvent = false; }
            }

            if (wasRunning)
                AppendLog($"[循环发送] {reason}");
        }

        /// <summary>
        /// 发送表格里指定的一行。空行视为成功（跳过），格式错误或 IO 失败返回 false。
        /// </summary>
        private bool SendRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _dgvCommands.Rows.Count)
                return false;

            DataGridViewRow row = _dgvCommands.Rows[rowIndex];
            string text = GetRowText(row);

            if (string.IsNullOrEmpty(text))
                return true;

            bool isHex = GetRowHex(row);
            byte[] payload;

            if (isHex)
            {
                if (!HexConverter.TryParse(text, out payload, out string error))
                {
                    AppendLog($"[第 {rowIndex + 1} 行] HEX 格式错误：{error}");
                    return false;
                }
            }
            else
            {
                payload = CurrentEncoding.GetBytes(text);
            }

            if (payload.Length == 0)
                return true;

            try
            {
                _serial.Write(payload);
                _txBytes += payload.Length;
                UpdateCounters();

                string display = isHex ? HexConverter.ToHexString(payload) : text;
                AppendLog($"[第 {rowIndex + 1} 行] {display}");
                return true;
            }
            catch (InvalidOperationException)
            {
                AppendLog($"[第 {rowIndex + 1} 行] 串口未打开");
                return false;
            }
            catch (Exception ex)
            {
                _log.Warn($"指令扩展表发送失败：{ex.Message}");
                AppendLog($"[第 {rowIndex + 1} 行] 发送失败：{ex.Message}");
                return false;
            }
        }

        #endregion

        #region 帮助与输入框

        private void BtnExtHelp_Click(object? sender, EventArgs e)
        {
            MessageBox.Show(this,
                "指令扩展表使用说明\n\n" +
                "1. 勾选「循环发送」后，按从上到下的顺序发送所有非空行；\n" +
                "   发完最后一行回到第一行，达到设定的「轮次」后自动停止。\n\n" +
                "2. 勾选「等应答」后，每条指令发出后先等从站回应，收到数据立即推进，\n" +
                "   超时则记一笔并继续下一条。RS485 是半双工总线，同一时刻只能有一个设备发送，\n" +
                "   不开这个选项时如果设备响应慢于行延时，就会出现双方同时驱动总线、数据互相破坏。\n" +
                "   超时时间默认 500ms，按设备实际响应速度调整。\n\n" +
                "3. 「顺序」列是自动编号，用于指示发送先后，不需要手动填写。\n\n" +
                "4. 「HEX发送」勾选的行按十六进制解析，例如 AA 55 01；\n" +
                "   未勾选的行按当前编码（UTF-8 / GBK / ASCII）发文本。\n\n" +
                "5. 「延时」表示该行发送完成后等待多少毫秒再发下一行，默认 1000ms。\n" +
                "   开启「等应答」时，延时从收到应答（或超时）那一刻开始计算。\n\n" +
                "6. 双击「字符串」单元格可以给这一行写备注，备注会直接显示为该行「发送」按钮的文字；\n" +
                "   不填备注时按钮显示「发送」。备注只是标签，不会混进发送内容。\n\n" +
                "7. 每行的「发送」按钮可以单独发送这一行，不受循环影响。\n\n" +
                "8. 循环发送期间如果串口断开或某行发送失败，会自动停止并在接收区留下记录。\n\n" +
                "9. 用底部的 + / − 增删配置行，所有改动在退出时自动保存。",
                "指令扩展表 - 帮助",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        /// <summary>轻量文本输入对话框，用于填写行备注。</summary>
        private string? PromptText(string title, string label, string defaultValue, string caption)
        {
            using Form dialog = new()
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(400, 120),
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                Font = Font
            };

            Label lblCaption = new()
            {
                Text = caption,
                Location = new Point(12, 10),
                AutoSize = true,
                ForeColor = Color.Gray
            };

            Label lblField = new()
            {
                Text = label,
                Location = new Point(12, 34),
                AutoSize = true
            };

            TextBox txtInput = new()
            {
                Location = new Point(12, 58),
                Width = 376,
                Text = defaultValue,
                PlaceholderText = "如：握手、查版本、复位"
            };

            Button btnOk = new()
            {
                Text = "确定",
                DialogResult = DialogResult.OK,
                Location = new Point(232, 86),
                Size = new Size(75, 26)
            };

            Button btnCancel = new()
            {
                Text = "取消",
                DialogResult = DialogResult.Cancel,
                Location = new Point(313, 86),
                Size = new Size(75, 26)
            };

            dialog.Controls.AddRange(new Control[] { lblCaption, lblField, txtInput, btnOk, btnCancel });
            dialog.AcceptButton = btnOk;
            dialog.CancelButton = btnCancel;

            return dialog.ShowDialog(this) == DialogResult.OK ? txtInput.Text.Trim() : null;
        }

        #endregion

        #endregion
    }
}
