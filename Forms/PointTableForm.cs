using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SerialDemo.Protocols;
using SerialDemo.Services;
using WinFormsTimer = System.Windows.Forms.Timer;

namespace SerialDemo.Forms
{
    /// <summary>
    /// 通用 Modbus 数据点表面板。点位、类型、系数、字节序全部来自配置，
    /// 换设备只换 points.json，不改代码。
    /// </summary>
    public sealed class PointTableForm : Form
    {
        private static readonly string[] TypeNames = Enum.GetNames(typeof(ModbusDataType));
        private static readonly string[] OrderNames = Enum.GetNames(typeof(ModbusByteOrder));

        private readonly ISerialPortService _serial;
        private readonly ModbusMaster _master;
        private readonly ModbusPointTable _table;

        private readonly NumericUpDown _numSlave = new();
        private readonly NumericUpDown _numInterval = new();
        private readonly CheckBox _chkMock = new();
        private readonly Button _btnStart = new();
        private readonly Button _btnStop = new();
        private readonly Button _btnAdd = new();
        private readonly Button _btnRemove = new();
        private readonly Button _btnSave = new();
        private readonly Button _btnImport = new();
        private readonly Button _btnExport = new();
        private readonly Label _lblStatus = new();
        private readonly Label _lblSelfTest = new();
        private readonly DataGridView _dgv = new();
        private readonly WinFormsTimer _timer = new();

        private bool _busy;

        public PointTableForm(ISerialPortService serial)
        {
            _serial = serial ?? throw new ArgumentNullException(nameof(serial));
            _master = new ModbusMaster(serial);
            _table = ModbusPointTable.Load();

            BuildUi();
            LoadTable(_table);

            // 解码器自检：32 位字节序一旦写错，所有浮点值都会是天文数字，必须先验一遍
            _lblSelfTest.Text = ModbusValueDecoder.SelfTest(out string report)
                ? $"解码自检：{report}"
                : $"解码自检失败：{report}";
            _lblSelfTest.ForeColor = ModbusValueDecoder.SelfTest(out _) ? Color.ForestGreen : Color.Firebrick;
        }

        #region 界面构建

        private void BuildUi()
        {
            Text = "Modbus 数据点表";
            ClientSize = new Size(1000, 620);
            MinimumSize = new Size(860, 520);
            StartPosition = FormStartPosition.CenterParent;
            Font = new Font("Microsoft YaHei UI", 9F);

            BuildGrid();

            FlowLayoutPanel bar = new()
            {
                Dock = DockStyle.Top,
                Height = 76,
                Padding = new Padding(8, 6, 8, 0),
                WrapContents = true,
                BackColor = Color.FromArgb(248, 249, 250)
            };

            bar.Controls.Add(MakeLabel("从站地址"));
            _numSlave.Minimum = 1;
            _numSlave.Maximum = 247;
            _numSlave.Value = _table.SlaveAddress;
            _numSlave.Width = 62;
            _numSlave.Margin = new Padding(0, 4, 10, 0);
            _numSlave.TextAlign = HorizontalAlignment.Center;
            bar.Controls.Add(_numSlave);

            bar.Controls.Add(MakeLabel("周期(ms)"));
            _numInterval.Minimum = 50;
            _numInterval.Maximum = 60000;
            _numInterval.Increment = 50;
            _numInterval.Value = Math.Clamp(_table.PollIntervalMs, 50, 60000);
            _numInterval.Width = 76;
            _numInterval.Margin = new Padding(0, 4, 10, 0);
            _numInterval.TextAlign = HorizontalAlignment.Center;
            bar.Controls.Add(_numInterval);

            _chkMock.Text = "模拟模式";
            _chkMock.AutoSize = true;
            _chkMock.Checked = true;
            _chkMock.Margin = new Padding(4, 6, 12, 0);
            bar.Controls.Add(_chkMock);

            MakeButton(_btnStart, "开始轮询", 92);
            _btnStart.Click += BtnStart_Click;
            bar.Controls.Add(_btnStart);

            MakeButton(_btnStop, "停止", 62);
            _btnStop.Enabled = false;
            _btnStop.Click += (_, _) => StopPolling("已手动停止");
            bar.Controls.Add(_btnStop);

            MakeButton(_btnAdd, "添加点位", 92);
            _btnAdd.Click += BtnAdd_Click;
            bar.Controls.Add(_btnAdd);

            MakeButton(_btnRemove, "删除点位", 92);
            _btnRemove.Click += BtnRemove_Click;
            bar.Controls.Add(_btnRemove);

            MakeButton(_btnSave, "保存", 62);
            _btnSave.Click += BtnSave_Click;
            bar.Controls.Add(_btnSave);

            MakeButton(_btnImport, "导入", 62);
            _btnImport.Click += BtnImport_Click;
            bar.Controls.Add(_btnImport);

            MakeButton(_btnExport, "导出", 62);
            _btnExport.Click += BtnExport_Click;
            bar.Controls.Add(_btnExport);

            Panel statusBar = new()
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                BackColor = Color.FromArgb(248, 249, 250),
                Padding = new Padding(10, 4, 10, 0)
            };

            _lblStatus.Text = "就绪";
            _lblStatus.AutoSize = false;
            _lblStatus.Height = 20;
            _lblStatus.Width = 520;
            _lblStatus.ForeColor = Color.DimGray;

            _lblSelfTest.Text = "解码自检：待运行";
            _lblSelfTest.AutoSize = false;
            _lblSelfTest.Height = 20;
            _lblSelfTest.Width = 440;
            _lblSelfTest.ForeColor = Color.DimGray;

            statusBar.Controls.Add(_lblSelfTest);
            statusBar.Controls.Add(_lblStatus);
            _lblStatus.Location = new Point(10, 24);
            _lblSelfTest.Location = new Point(10, 4);

            Controls.Add(_dgv);
            Controls.Add(statusBar);
            Controls.Add(bar);

            _timer.Tick += Timer_Tick;
        }

        private void BuildGrid()
        {
            _dgv.Dock = DockStyle.Fill;
            _dgv.AllowUserToAddRows = false;
            _dgv.AllowUserToDeleteRows = false;
            _dgv.AllowUserToResizeRows = false;
            _dgv.RowHeadersVisible = false;
            _dgv.BackgroundColor = Color.White;
            _dgv.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _dgv.MultiSelect = false;
            _dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            _dgv.ColumnHeadersHeight = 30;
            _dgv.RowTemplate.Height = 24;
            _dgv.GridColor = Color.FromArgb(230, 230, 230);
            _dgv.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;

            _dgv.Columns.AddRange(new DataGridViewColumn[]
            {
                TextColumn("colAddr", "地址", 60, center: true),
                TextColumn("colName", "名称", 130),
                Combo("colType", "类型", 84, TypeNames),
                TextColumn("colScale", "系数", 60, center: true),
                TextColumn("colOffset", "偏移", 60, center: true),
                TextColumn("colUnit", "单位", 60, center: true),
                Combo("colOrder", "字节序", 74, OrderNames),
                TextColumn("colBit", "位号", 50, center: true),
                ReadOnlyText("colValue", "当前值", 120),
                ReadOnlyText("colRaw", "原始值", 96)
            });

            // 当前值列高亮，一眼找到结果
            _dgv.Columns["colValue"].DefaultCellStyle.BackColor = Color.FromArgb(240, 255, 240);
            _dgv.Columns["colValue"].DefaultCellStyle.Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold);
            _dgv.Columns["colRaw"].DefaultCellStyle.ForeColor = Color.Gray;
            _dgv.Columns["colRaw"].DefaultCellStyle.Font = new Font("Consolas", 9F);

            _dgv.DataError += (_, e) => { e.ThrowException = false; };
        }

        private static DataGridViewTextBoxColumn TextColumn(string name, string header, int width, bool center = false)
            => new()
            {
                Name = name,
                HeaderText = header,
                Width = width,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = center
                    ? new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter }
                    : new DataGridViewCellStyle()
            };

        private static DataGridViewTextBoxColumn ReadOnlyText(string name, string header, int width)
            => new()
            {
                Name = name,
                HeaderText = header,
                Width = width,
                ReadOnly = true,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight }
            };

        private static DataGridViewComboBoxColumn Combo(string name, string header, int width, string[] items)
        {
            DataGridViewComboBoxColumn column = new()
            {
                Name = name,
                HeaderText = header,
                Width = width,
                FlatStyle = FlatStyle.Flat,
                SortMode = DataGridViewColumnSortMode.NotSortable,
                DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing
            };
            column.Items.AddRange(items);
            return column;
        }

        private static Label MakeLabel(string text) => new()
        {
            Text = text,
            AutoSize = false,
            Size = new Size(64, 26),
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(4, 4, 2, 0)
        };

        private static void MakeButton(Button button, string text, int width)
        {
            button.Text = text;
            button.Width = width;
            button.Height = 26;
            button.Margin = new Padding(4, 4, 4, 0);
            button.UseVisualStyleBackColor = true;
        }

        #endregion

        #region 点表读写

        private void LoadTable(ModbusPointTable table)
        {
            _dgv.Rows.Clear();

            foreach (ModbusPoint point in table.Points)
            {
                _dgv.Rows.Add(
                    point.Address.ToString(),
                    point.Name,
                    point.DataType.ToString(),
                    point.Scale.ToString("G"),
                    point.Offset.ToString("G"),
                    point.Unit,
                    point.ByteOrder.ToString(),
                    point.BitIndex.ToString(),
                    string.Empty,
                    string.Empty);
            }

            _lblStatus.Text = $"已加载「{table.Name}」，{table.Points.Count} 个点位";
        }

        private List<ModbusPoint> CollectPoints()
        {
            List<ModbusPoint> points = new();

            foreach (DataGridViewRow row in _dgv.Rows)
            {
                ModbusPoint? point = RowToPoint(row);
                if (point != null)
                    points.Add(point);
            }

            return points;
        }

        private static ModbusPoint? RowToPoint(DataGridViewRow row)
        {
            if (!ushort.TryParse(Convert.ToString(row.Cells["colAddr"].Value), out ushort address))
                return null;

            return new ModbusPoint
            {
                Address = address,
                Name = Convert.ToString(row.Cells["colName"].Value) ?? string.Empty,
                DataType = ParseEnum(row.Cells["colType"].Value, ModbusDataType.UInt16),
                Scale = ParseDouble(row.Cells["colScale"].Value, 1.0),
                Offset = ParseDouble(row.Cells["colOffset"].Value, 0),
                Unit = Convert.ToString(row.Cells["colUnit"].Value) ?? string.Empty,
                ByteOrder = ParseEnum(row.Cells["colOrder"].Value, ModbusByteOrder.ABCD),
                BitIndex = (int)ParseDouble(row.Cells["colBit"].Value, 0)
            };
        }

        private static T ParseEnum<T>(object? cellValue, T fallback) where T : struct, Enum
            => Enum.TryParse(Convert.ToString(cellValue), out T parsed) ? parsed : fallback;

        private static double ParseDouble(object? cellValue, double fallback)
            => double.TryParse(Convert.ToString(cellValue), out double parsed) ? parsed : fallback;

        #endregion

        #region 轮询

        private void BtnStart_Click(object? sender, EventArgs e)
        {
            if (_dgv.Rows.Count == 0)
            {
                Warn("点表为空，请先添加点位。");
                return;
            }

            if (!_chkMock.Checked && !_serial.IsOpen)
            {
                Warn("串口未打开。请先在主界面打开串口，或勾选「模拟模式」演示。");
                return;
            }

            _table.SlaveAddress = (byte)_numSlave.Value;
            _table.PollIntervalMs = (int)_numInterval.Value;

            _timer.Interval = Math.Max(50, _table.PollIntervalMs);
            _timer.Start();

            _btnStart.Enabled = false;
            _btnStop.Enabled = true;
            _chkMock.Enabled = false;
            _lblStatus.ForeColor = Color.ForestGreen;
            _lblStatus.Text = _chkMock.Checked
                ? "运行中（模拟模式，数据为程序生成）"
                : "运行中（读取真实设备）";
        }

        private void StopPolling(string reason)
        {
            _timer.Stop();
            _btnStart.Enabled = true;
            _btnStop.Enabled = false;
            _chkMock.Enabled = true;
            _lblStatus.ForeColor = Color.DimGray;
            _lblStatus.Text = reason;
        }

        private async void Timer_Tick(object? sender, EventArgs e)
        {
            if (_busy)
                return;

            _busy = true;
            try
            {
                Dictionary<ushort, ushort>? registers;

                if (_chkMock.Checked)
                {
                    registers = GenerateMockRegisters(CollectPoints());
                    await Task.Delay(20);
                }
                else
                {
                    if (!_serial.IsOpen)
                    {
                        StopPolling("串口已关闭，轮询停止");
                        return;
                    }

                    registers = await ReadAllAsync(CollectPoints(), CancellationToken.None);
                }

                if (registers == null)
                {
                    _lblStatus.Text = "本轮读取失败（设备无响应或地址越界）";
                    _lblStatus.ForeColor = Color.Firebrick;
                    return;
                }

                ApplyValues(registers);
            }
            catch (Exception ex)
            {
                StopPolling($"轮询异常：{ex.Message}");
            }
            finally
            {
                _busy = false;
            }
        }

        /// <summary>
        /// 把点位按地址合并成尽量少的读请求：地址相邻或重叠的并成一组，
        /// 单组跨度不超过 120 个寄存器（留出余量，标准上限 125）。
        /// </summary>
        private async Task<Dictionary<ushort, ushort>?> ReadAllAsync(
            List<ModbusPoint> points, CancellationToken ct)
        {
            if (points.Count == 0)
                return new Dictionary<ushort, ushort>();

            List<(ushort Start, ushort End)> ranges = points
                .Select(p => (Start: p.Address, End: (ushort)(p.Address + p.RegisterCount - 1)))
                .OrderBy(r => r.Start)
                .ToList();

            List<(ushort Start, ushort Count)> groups = new();
            ushort curStart = ranges[0].Start;
            ushort curEnd = ranges[0].End;

            for (int i = 1; i < ranges.Count; i++)
            {
                (ushort start, ushort end) = ranges[i];

                bool adjacent = start <= curEnd + 1;
                bool withinLimit = end - curStart < 120;

                if (adjacent && withinLimit)
                {
                    if (end > curEnd) curEnd = end;
                }
                else
                {
                    groups.Add((curStart, (ushort)(curEnd - curStart + 1)));
                    curStart = start;
                    curEnd = end;
                }
            }

            groups.Add((curStart, (ushort)(curEnd - curStart + 1)));

            byte slave = (byte)_numSlave.Value;
            Dictionary<ushort, ushort> result = new();

            foreach ((ushort start, ushort count) in groups)
            {
                ModbusResponse response = await _master.ReadRegistersAsync(
                    slave, ModbusFunction.ReadHoldingRegisters, start, count, 500, ct);

                if (!response.Success || response.Registers == null)
                    return null;

                for (int i = 0; i < response.Registers.Length; i++)
                    result[(ushort)(start + i)] = response.Registers[i];
            }

            return result;
        }

        private void ApplyValues(Dictionary<ushort, ushort> registers)
        {
            int ok = 0, fail = 0;

            foreach (DataGridViewRow row in _dgv.Rows)
            {
                ModbusPoint? point = RowToPoint(row);
                if (point == null)
                    continue;

                if (ModbusValueDecoder.TryDecode(point, registers, out double value, out string raw, out string error))
                {
                    row.Cells["colValue"].Value = FormatValue(value, point);
                    row.Cells["colRaw"].Value = raw;
                    row.Cells["colValue"].Style.ForeColor = Color.Black;
                    ok++;
                }
                else
                {
                    row.Cells["colValue"].Value = error;
                    row.Cells["colRaw"].Value = string.Empty;
                    row.Cells["colValue"].Style.ForeColor = Color.Firebrick;
                    fail++;
                }
            }

            _lblStatus.ForeColor = fail == 0 ? Color.ForestGreen : Color.DarkOrange;
            _lblStatus.Text = $"运行中｜成功 {ok}｜失败 {fail}｜更新于 {DateTime.Now:HH:mm:ss}";
        }

        private static string FormatValue(double value, ModbusPoint point)
        {
            string text = point.DataType switch
            {
                ModbusDataType.Float32 => value.ToString("F3"),
                ModbusDataType.Bit => value > 0.5 ? "ON" : "OFF",
                _ => Math.Abs(value - Math.Round(value)) < 1e-9
                    ? ((long)Math.Round(value)).ToString()
                    : value.ToString("F3")
            };

            return string.IsNullOrEmpty(point.Unit) ? text : $"{text} {point.Unit}";
        }

        #endregion

        #region 模拟数据

        /// <summary>
        /// 按点位类型生成有变化的假数据。编码过程与解码器互逆，
        /// 因此模拟模式能验证「类型 + 字节序」这条链路是否闭环。
        /// </summary>
        private static Dictionary<ushort, ushort> GenerateMockRegisters(List<ModbusPoint> points)
        {
            Dictionary<ushort, ushort> registers = new();
            double t = Environment.TickCount64 / 1000.0;

            foreach (ModbusPoint point in points)
            {
                switch (point.DataType)
                {
                    case ModbusDataType.Int16:
                    {
                        // 模拟带一位小数的温度：25.0℃ 附近 ±3℃
                        short raw = (short)(250 + 30 * Math.Sin(t + point.Address));
                        registers[point.Address] = (ushort)raw;
                        break;
                    }

                    case ModbusDataType.UInt16:
                        registers[point.Address] = (ushort)(100 + 50 * Math.Sin(t * 0.7 + point.Address));
                        break;

                    case ModbusDataType.Bit:
                    {
                        bool on = ((int)(t * 0.5) + point.Address) % 2 == 0;
                        registers[point.Address] = on ? (ushort)(1 << Math.Clamp(point.BitIndex, 0, 15)) : (ushort)0;
                        break;
                    }

                    case ModbusDataType.UInt32:
                    case ModbusDataType.Int32:
                    {
                        uint bits = (uint)(1000 + (long)t * 3);
                        (ushort a, ushort b) = Split32(bits, point.ByteOrder);
                        registers[point.Address] = a;
                        registers[(ushort)(point.Address + 1)] = b;
                        break;
                    }

                    case ModbusDataType.Float32:
                    {
                        // 模拟气压：101.325 kPa 附近波动
                        float value = (float)(101.325 + 5 * Math.Sin(t * 1.3));
                        uint bits = (uint)BitConverter.SingleToInt32Bits(value);
                        (ushort a, ushort b) = Split32(bits, point.ByteOrder);
                        registers[point.Address] = a;
                        registers[(ushort)(point.Address + 1)] = b;
                        break;
                    }
                }
            }

            return registers;
        }

        /// <summary>把 32 位值拆成两个寄存器，与 <see cref="ModbusValueDecoder.Combine"/> 互逆。</summary>
        private static (ushort First, ushort Second) Split32(uint value, ModbusByteOrder order)
        {
            ushort high = (ushort)(value >> 16);
            ushort low = (ushort)(value & 0xFFFF);

            return order switch
            {
                ModbusByteOrder.ABCD => (high, low),
                ModbusByteOrder.CDAB => (low, high),
                ModbusByteOrder.BADC => (ModbusValueDecoder.Swap(high), ModbusValueDecoder.Swap(low)),
                ModbusByteOrder.DCBA => (ModbusValueDecoder.Swap(low), ModbusValueDecoder.Swap(high)),
                _ => (high, low)
            };
        }

        #endregion

        #region 行与文件操作

        private void BtnAdd_Click(object? sender, EventArgs e)
        {
            ushort next = 0;
            if (ushort.TryParse(Convert.ToString(_dgv.Rows.Count > 0
                    ? _dgv.Rows[_dgv.Rows.Count - 1].Cells["colAddr"].Value
                    : null), out ushort last))
            {
                next = (ushort)Math.Min(last + 1, ushort.MaxValue);
            }

            _dgv.Rows.Add(next.ToString(), "新点位", nameof(ModbusDataType.UInt16),
                "1", "0", string.Empty, nameof(ModbusByteOrder.ABCD), "0", string.Empty, string.Empty);
        }

        private void BtnRemove_Click(object? sender, EventArgs e)
        {
            if (_dgv.Rows.Count == 0)
                return;

            int index = _dgv.CurrentCell?.RowIndex ?? _dgv.Rows.Count - 1;
            if (index < 0 || index >= _dgv.Rows.Count)
                index = _dgv.Rows.Count - 1;

            _dgv.Rows.RemoveAt(index);
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            _table.SlaveAddress = (byte)_numSlave.Value;
            _table.PollIntervalMs = (int)_numInterval.Value;
            _table.Points = CollectPoints();

            _lblStatus.ForeColor = _table.TrySave() ? Color.ForestGreen : Color.Firebrick;
            _lblStatus.Text = _table.TrySave() ? "点表已保存" : "保存失败";
        }

        private void BtnImport_Click(object? sender, EventArgs e)
        {
            using OpenFileDialog dialog = new()
            {
                Title = "导入点表",
                Filter = "点表文件 (*.json)|*.json|所有文件 (*.*)|*.*"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            ModbusPointTable? imported = ModbusPointTable.TryImport(dialog.FileName);
            if (imported == null)
            {
                Warn("文件格式不正确，无法解析。");
                return;
            }

            _table.Name = imported.Name;
            _table.Points = imported.Points;
            _numSlave.Value = Math.Clamp((int)imported.SlaveAddress, 1, 247);
            _numInterval.Value = Math.Clamp(imported.PollIntervalMs, 50, 60000);

            LoadTable(imported);
            _lblStatus.ForeColor = Color.ForestGreen;
            _lblStatus.Text = $"已导入「{imported.Name}」，{imported.Points.Count} 个点位";
        }

        private void BtnExport_Click(object? sender, EventArgs e)
        {
            using SaveFileDialog dialog = new()
            {
                Title = "导出点表",
                Filter = "点表文件 (*.json)|*.json",
                FileName = $"points_{DateTime.Now:yyyyMMdd_HHmmss}.json"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            _table.Points = CollectPoints();

            _lblStatus.ForeColor = _table.TryExport(dialog.FileName) ? Color.ForestGreen : Color.Firebrick;
            _lblStatus.Text = _table.TryExport(dialog.FileName)
                ? $"已导出到 {dialog.FileName}"
                : "导出失败";
        }

        private void Warn(string message)
            => MessageBox.Show(this, message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        #endregion

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _timer.Dispose();

            _master.Dispose();

            base.OnFormClosing(e);
        }
    }
}
