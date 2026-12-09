using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SerialDemo.Protocols;
using SerialDemo.Services;

namespace SerialDemo.Forms
{
    /// <summary>
    /// Modbus RTU 通用调试器：手动发起读写请求、扫描从站地址。
    /// 不依赖任何寄存器点表，用于设备接入初期摸清地址与寄存器分布。
    /// </summary>
    public sealed class ModbusForm : Form
    {
        private readonly ISerialPortService _serial;
        private readonly ModbusMaster _master;
        private CancellationTokenSource? _scanCts;

        private readonly NumericUpDown _numSlave = new();
        private readonly ComboBox _cbFunction = new();
        private readonly NumericUpDown _numAddress = new();
        private readonly NumericUpDown _numValue = new();
        private readonly NumericUpDown _numTimeout = new();
        private readonly Label _lblValueCaption = new();
        private readonly Button _btnSend = new();
        private readonly Button _btnScan = new();
        private readonly Button _btnCancel = new();
        private readonly Label _lblStatus = new();
        private readonly ProgressBar _progress = new();
        private readonly TextBox _txtRequest = new();
        private readonly TextBox _txtResponse = new();
        private readonly TextBox _txtParsed = new();
        private readonly DataGridView _dgvScan = new();
        private readonly TextBox _txtLog = new();

        public ModbusForm(ISerialPortService serial)
        {
            _serial = serial ?? throw new ArgumentNullException(nameof(serial));
            _master = new ModbusMaster(serial);

            BuildUi();
            UpdateValueEditor();
            AppendLog("就绪。先在主界面打开串口，再发起请求或扫描从站。");
        }

        #region 界面构建

        private void BuildUi()
        {
            Text = "Modbus RTU 调试器";
            ClientSize = new Size(840, 640);
            MinimumSize = new Size(760, 560);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F);

            BuildScanGrid();

            FlowLayoutPanel pnlParams = new()
            {
                Dock = DockStyle.Top,
                Height = 96,
                Padding = new Padding(10, 8, 10, 0),
                WrapContents = true,
                BackColor = Color.FromArgb(248, 249, 250)
            };

            pnlParams.Controls.Add(MakeLabel("从站地址"));
            ConfigureNumeric(_numSlave, 1, 247, 1, 62);
            pnlParams.Controls.Add(_numSlave);

            pnlParams.Controls.Add(MakeLabel("功能码"));
            _cbFunction.DropDownStyle = ComboBoxStyle.DropDownList;
            _cbFunction.Width = 150;
            _cbFunction.Margin = new Padding(3, 4, 12, 0);
            _cbFunction.Items.AddRange(new object[]
            {
                ModbusFunction.Describe(ModbusFunction.ReadHoldingRegisters),
                ModbusFunction.Describe(ModbusFunction.ReadInputRegisters),
                ModbusFunction.Describe(ModbusFunction.WriteSingleRegister)
            });
            _cbFunction.SelectedIndex = 0;
            _cbFunction.SelectedIndexChanged += (_, _) => UpdateValueEditor();
            pnlParams.Controls.Add(_cbFunction);

            pnlParams.Controls.Add(MakeLabel("起始地址"));
            ConfigureNumeric(_numAddress, 0, 65535, 0, 72);
            pnlParams.Controls.Add(_numAddress);

            _lblValueCaption.Text = "数量";
            _lblValueCaption.AutoSize = false;
            _lblValueCaption.Size = new Size(52, 26);
            _lblValueCaption.TextAlign = ContentAlignment.MiddleLeft;
            _lblValueCaption.Margin = new Padding(3, 4, 2, 0);
            pnlParams.Controls.Add(_lblValueCaption);
            ConfigureNumeric(_numValue, 1, 125, 1, 62);
            pnlParams.Controls.Add(_numValue);

            pnlParams.Controls.Add(MakeLabel("超时(ms)"));
            ConfigureNumeric(_numTimeout, 50, 5000, 100, 72);
            _numTimeout.Increment = 50;
            pnlParams.Controls.Add(_numTimeout);

            ConfigureButton(_btnSend, "发送请求", 92, Color.White);
            _btnSend.Click += BtnSend_Click;
            pnlParams.Controls.Add(_btnSend);

            ConfigureButton(_btnScan, "扫描从站", 92, Color.White);
            _btnScan.Click += BtnScan_Click;
            pnlParams.Controls.Add(_btnScan);

            ConfigureButton(_btnCancel, "取消", 62, Color.White);
            _btnCancel.Enabled = false;
            _btnCancel.Click += (_, _) => _scanCts?.Cancel();
            pnlParams.Controls.Add(_btnCancel);

            _progress.Width = 160;
            _progress.Height = 22;
            _progress.Margin = new Padding(8, 4, 6, 0);
            _progress.Visible = false;
            pnlParams.Controls.Add(_progress);

            _lblStatus.Text = "就绪";
            _lblStatus.AutoSize = false;
            _lblStatus.Size = new Size(240, 26);
            _lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            _lblStatus.ForeColor = Color.DimGray;
            _lblStatus.Margin = new Padding(6, 4, 0, 0);
            pnlParams.Controls.Add(_lblStatus);

            TableLayoutPanel pnlResult = new()
            {
                Dock = DockStyle.Top,
                Height = 118,
                ColumnCount = 2,
                RowCount = 3,
                Padding = new Padding(10, 6, 10, 4),
                BackColor = Color.White
            };
            pnlResult.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 62));
            pnlResult.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 3; i++)
                pnlResult.RowStyles.Add(new RowStyle(SizeType.Percent, 33.3F));

            pnlResult.Controls.Add(MakeLabel("请求帧"), 0, 0);
            ConfigureReadOnlyBox(_txtRequest);
            pnlResult.Controls.Add(_txtRequest, 1, 0);

            pnlResult.Controls.Add(MakeLabel("响应帧"), 0, 1);
            ConfigureReadOnlyBox(_txtResponse);
            pnlResult.Controls.Add(_txtResponse, 1, 1);

            pnlResult.Controls.Add(MakeLabel("解析"), 0, 2);
            ConfigureReadOnlyBox(_txtParsed);
            pnlResult.Controls.Add(_txtParsed, 1, 2);

            _txtLog.Dock = DockStyle.Bottom;
            _txtLog.Height = 116;
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.BackColor = Color.FromArgb(250, 250, 250);
            _txtLog.Font = new Font("Consolas", 9F);
            _txtLog.WordWrap = false;

            Controls.Add(_dgvScan);
            Controls.Add(_txtLog);
            Controls.Add(pnlResult);
            Controls.Add(pnlParams);
        }

        private void BuildScanGrid()
        {
            _dgvScan.Dock = DockStyle.Fill;
            _dgvScan.AllowUserToAddRows = false;
            _dgvScan.AllowUserToDeleteRows = false;
            _dgvScan.AllowUserToResizeRows = false;
            _dgvScan.ReadOnly = true;
            _dgvScan.RowHeadersVisible = false;
            _dgvScan.BackgroundColor = Color.White;
            _dgvScan.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _dgvScan.MultiSelect = false;
            _dgvScan.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _dgvScan.ColumnHeadersHeight = 28;
            _dgvScan.RowTemplate.Height = 24;
            _dgvScan.GridColor = Color.FromArgb(230, 230, 230);

            _dgvScan.Columns.AddRange(new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn
                {
                    Name = "colAddress", HeaderText = "从站地址", Width = 76,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "colElapsed", HeaderText = "耗时(ms)", Width = 76,
                    SortMode = DataGridViewColumnSortMode.NotSortable,
                    DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "colFrame", HeaderText = "响应帧", Width = 300,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                },
                new DataGridViewTextBoxColumn
                {
                    Name = "colResult", HeaderText = "结论", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                }
            });
        }

        private static Label MakeLabel(string text) => new()
        {
            Text = text,
            AutoSize = false,
            Size = new Size(58, 26),
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(4, 4, 2, 0)
        };

        private static void ConfigureNumeric(NumericUpDown control, decimal min, decimal max, decimal value, int width)
        {
            control.Minimum = min;
            control.Maximum = max;
            control.Value = Math.Clamp(value, min, max);
            control.Width = width;
            control.Margin = new Padding(0, 4, 8, 0);
            control.TextAlign = HorizontalAlignment.Center;
        }

        private static void ConfigureButton(Button button, string text, int width, Color backColor)
        {
            button.Text = text;
            button.Width = width;
            button.Height = 26;
            button.Margin = new Padding(4, 4, 4, 0);
            button.BackColor = backColor;
            button.UseVisualStyleBackColor = true;
        }

        private static void ConfigureReadOnlyBox(TextBox box)
        {
            box.Dock = DockStyle.Fill;
            box.ReadOnly = true;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.BackColor = Color.FromArgb(252, 252, 252);
            box.Font = new Font("Consolas", 9F);
            box.Margin = new Padding(0, 3, 0, 3);
        }

        #endregion

        #region 交互

        private byte SelectedFunction()
        {
            return _cbFunction.SelectedIndex switch
            {
                1 => ModbusFunction.ReadInputRegisters,
                2 => ModbusFunction.WriteSingleRegister,
                _ => ModbusFunction.ReadHoldingRegisters
            };
        }

        /// <summary>读模式下「数量」范围 1~125；写模式下「写入值」范围 0~65535。</summary>
        private void UpdateValueEditor()
        {
            bool isRead = ModbusFunction.IsRead(SelectedFunction());

            _lblValueCaption.Text = isRead ? "数量" : "写入值";
            _numValue.Minimum = isRead ? 1 : 0;
            _numValue.Maximum = isRead ? 125 : 65535;

            if (_numValue.Value < _numValue.Minimum) _numValue.Value = _numValue.Minimum;
            if (_numValue.Value > _numValue.Maximum) _numValue.Value = _numValue.Maximum;
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            if (!EnsurePortOpen())
                return;

            byte slave = (byte)_numSlave.Value;
            byte function = SelectedFunction();
            ushort address = (ushort)_numAddress.Value;
            int timeout = (int)_numTimeout.Value;

            _btnSend.Enabled = false;
            _lblStatus.Text = "通信中…";
            _lblStatus.ForeColor = Color.DimGray;

            try
            {
                ModbusResponse response = ModbusFunction.IsRead(function)
                    ? await _master.ReadRegistersAsync(slave, function, address, (ushort)_numValue.Value, timeout, CancellationToken.None)
                    : await _master.WriteSingleAsync(slave, address, (ushort)_numValue.Value, timeout, CancellationToken.None);

                ShowResponse(response);
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "通信异常";
                _lblStatus.ForeColor = Color.Firebrick;
                AppendLog($"[异常] {ex.Message}");
            }
            finally
            {
                _btnSend.Enabled = true;
            }
        }

        private async void BtnScan_Click(object? sender, EventArgs e)
        {
            if (!EnsurePortOpen())
                return;

            if (_scanCts != null)
                return;

            _scanCts = new CancellationTokenSource();
            _dgvScan.Rows.Clear();
            _btnScan.Enabled = false;
            _btnSend.Enabled = false;
            _btnCancel.Enabled = true;
            _progress.Visible = true;
            _progress.Value = 0;
            _lblStatus.ForeColor = Color.DimGray;

            int timeout = (int)_numTimeout.Value;

            Progress<ScanProgress> progress = new(p =>
            {
                _progress.Value = Math.Min(100, p.Current * 100 / Math.Max(p.Total, 1));
                _lblStatus.Text = $"扫描中 {p.Current}/{p.Total}（地址 {p.Address}）";

                if (p.Responded)
                    AppendLog($"[扫描] 地址 {p.Address} 有响应");
            });

            try
            {
                List<ScanHit> hits = await _master.ScanSlavesAsync(1, 247, timeout, progress, _scanCts.Token);

                foreach (ScanHit hit in hits)
                {
                    _dgvScan.Rows.Add(
                        hit.Address,
                        hit.Response.ElapsedMs,
                        ModbusFrame.ToHexString(hit.Response.ResponseFrame),
                        hit.Response.Message);
                }

                if (hits.Count > 0)
                {
                    _lblStatus.Text = $"扫描完成，发现 {hits.Count} 个从站";
                    _lblStatus.ForeColor = Color.ForestGreen;
                }
                else
                {
                    _lblStatus.Text = "扫描完成，未发现从站";
                    _lblStatus.ForeColor = Color.Firebrick;
                }

                AppendLog($"[扫描] 完成，命中 {hits.Count} 个地址");
            }
            catch (OperationCanceledException)
            {
                _lblStatus.Text = "扫描已取消";
                _lblStatus.ForeColor = Color.DarkOrange;
                AppendLog("[扫描] 用户取消");
            }
            catch (Exception ex)
            {
                _lblStatus.Text = "扫描失败";
                _lblStatus.ForeColor = Color.Firebrick;
                AppendLog($"[扫描] 异常：{ex.Message}");
            }
            finally
            {
                _scanCts?.Dispose();
                _scanCts = null;
                _btnScan.Enabled = true;
                _btnSend.Enabled = true;
                _btnCancel.Enabled = false;
                _progress.Visible = false;
            }
        }

        private void ShowResponse(ModbusResponse response)
        {
            _txtRequest.Text = ModbusFrame.ToHexString(response.RequestFrame);
            _txtResponse.Text = ModbusFrame.ToHexString(response.ResponseFrame);

            if (response.Success && response.Registers != null)
            {
                List<string> parts = new(response.Registers.Length);
                for (int i = 0; i < response.Registers.Length; i++)
                    parts.Add($"[{i}]={response.Registers[i]}");

                _txtParsed.Text = $"{response.Message}：{string.Join("  ", parts)}";
                _lblStatus.Text = $"成功（{response.ElapsedMs} ms）";
                _lblStatus.ForeColor = Color.ForestGreen;
            }
            else
            {
                _txtParsed.Text = response.Message;
                _lblStatus.Text = $"失败（{response.ElapsedMs} ms）";
                _lblStatus.ForeColor = Color.Firebrick;
            }

            AppendLog($"→ {_txtRequest.Text}");
            AppendLog($"← {(_txtResponse.Text.Length > 0 ? _txtResponse.Text : "(无数据)")}");
            AppendLog($"  {response.Message}");
        }

        private bool EnsurePortOpen()
        {
            if (_serial.IsOpen)
                return true;

            MessageBox.Show(this, "串口未打开，请先在主界面打开串口。", "提示",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void AppendLog(string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}\r\n";
            _txtLog.AppendText(line);
            _txtLog.SelectionStart = _txtLog.TextLength;
            _txtLog.ScrollToCaret();
        }

        #endregion

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _scanCts?.Cancel();
            _scanCts?.Dispose();
            _scanCts = null;

            _master.Dispose();

            base.OnFormClosing(e);
        }
    }
}
