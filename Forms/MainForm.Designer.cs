namespace SerialDemo.Forms
{
    partial class MainForm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            tblRoot = new TableLayoutPanel();
            grpConfig = new GroupBox();
            flpConfig = new FlowLayoutPanel();
            lblPort = new Label();
            cbPort = new ComboBox();
            lblBaud = new Label();
            cbBaud = new ComboBox();
            lblDataBits = new Label();
            cbDataBits = new ComboBox();
            lblStopBits = new Label();
            cbStopBits = new ComboBox();
            lblParity = new Label();
            cbParity = new ComboBox();
            lblFlow = new Label();
            cbFlow = new ComboBox();
            btnRefresh = new Button();
            btnOpen = new Button();
            lblEncoding = new Label();
            cbEncoding = new ComboBox();
            splitData = new SplitContainer();
            grpReceive = new GroupBox();
            tblRx = new TableLayoutPanel();
            flpRxBar = new FlowLayoutPanel();
            chkHexRx = new CheckBox();
            chkTimestamp = new CheckBox();
            chkAutoScroll = new CheckBox();
            btnClearRx = new Button();
            btnSaveLog = new Button();
            txtReceive = new RichTextBox();
            grpSend = new GroupBox();
            tblTx = new TableLayoutPanel();
            flpTxBar = new FlowLayoutPanel();
            chkHexTx = new CheckBox();
            chkAutoTx = new CheckBox();
            lblInterval = new Label();
            numInterval = new NumericUpDown();
            lblMs = new Label();
            btnSend = new Button();
            btnClearTx = new Button();
            cbHistory = new ComboBox();
            btnExtConfig = new Button();
            btnModbus = new Button();
            btnPointTable = new Button();
            txtSend = new TextBox();
            statusBar = new StatusStrip();
            lblStatus = new ToolStripStatusLabel();
            sep1 = new ToolStripSeparator();
            lblRxCount = new ToolStripStatusLabel();
            lblTxCount = new ToolStripStatusLabel();
            lblPortInfo = new ToolStripStatusLabel();
            tblRoot.SuspendLayout();
            grpConfig.SuspendLayout();
            flpConfig.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitData).BeginInit();
            splitData.Panel1.SuspendLayout();
            splitData.Panel2.SuspendLayout();
            splitData.SuspendLayout();
            grpReceive.SuspendLayout();
            tblRx.SuspendLayout();
            flpRxBar.SuspendLayout();
            grpSend.SuspendLayout();
            tblTx.SuspendLayout();
            flpTxBar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numInterval).BeginInit();
            statusBar.SuspendLayout();
            SuspendLayout();
            // 
            // tblRoot
            // 
            tblRoot.ColumnCount = 1;
            tblRoot.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tblRoot.Controls.Add(grpConfig, 0, 0);
            tblRoot.Controls.Add(splitData, 0, 1);
            tblRoot.Controls.Add(statusBar, 0, 2);
            tblRoot.Dock = DockStyle.Fill;
            tblRoot.Location = new Point(0, 0);
            tblRoot.Name = "tblRoot";
            tblRoot.RowCount = 3;
            tblRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 96F));
            tblRoot.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tblRoot.RowStyles.Add(new RowStyle(SizeType.Absolute, 22F));
            tblRoot.Size = new Size(1527, 609);
            tblRoot.TabIndex = 0;
            // 
            // grpConfig
            // 
            grpConfig.Controls.Add(flpConfig);
            grpConfig.Dock = DockStyle.Fill;
            grpConfig.Location = new Point(3, 3);
            grpConfig.Name = "grpConfig";
            grpConfig.Size = new Size(1521, 90);
            grpConfig.TabIndex = 0;
            grpConfig.TabStop = false;
            grpConfig.Text = "串口配置";
            // 
            // flpConfig
            // 
            flpConfig.AutoScroll = true;
            flpConfig.Controls.Add(lblPort);
            flpConfig.Controls.Add(cbPort);
            flpConfig.Controls.Add(lblBaud);
            flpConfig.Controls.Add(cbBaud);
            flpConfig.Controls.Add(lblDataBits);
            flpConfig.Controls.Add(cbDataBits);
            flpConfig.Controls.Add(lblStopBits);
            flpConfig.Controls.Add(cbStopBits);
            flpConfig.Controls.Add(lblParity);
            flpConfig.Controls.Add(cbParity);
            flpConfig.Controls.Add(lblFlow);
            flpConfig.Controls.Add(cbFlow);
            flpConfig.Controls.Add(btnRefresh);
            flpConfig.Controls.Add(btnOpen);
            flpConfig.Controls.Add(lblEncoding);
            flpConfig.Controls.Add(cbEncoding);
            flpConfig.Dock = DockStyle.Fill;
            flpConfig.Location = new Point(3, 19);
            flpConfig.Name = "flpConfig";
            flpConfig.Padding = new Padding(8, 18, 8, 6);
            flpConfig.Size = new Size(1515, 68);
            flpConfig.TabIndex = 0;
            flpConfig.WrapContents = false;
            // 
            // lblPort
            // 
            lblPort.Location = new Point(11, 18);
            lblPort.Name = "lblPort";
            lblPort.Size = new Size(42, 26);
            lblPort.TabIndex = 0;
            lblPort.Text = "端口";
            lblPort.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbPort
            // 
            cbPort.DropDownStyle = ComboBoxStyle.DropDownList;
            cbPort.FormattingEnabled = true;
            cbPort.Location = new Point(59, 21);
            cbPort.Name = "cbPort";
            cbPort.Size = new Size(88, 25);
            cbPort.TabIndex = 1;
            // 
            // lblBaud
            // 
            lblBaud.Location = new Point(153, 18);
            lblBaud.Name = "lblBaud";
            lblBaud.Size = new Size(54, 26);
            lblBaud.TabIndex = 2;
            lblBaud.Text = "波特率";
            lblBaud.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbBaud
            // 
            cbBaud.FormattingEnabled = true;
            cbBaud.Location = new Point(213, 21);
            cbBaud.Name = "cbBaud";
            cbBaud.Size = new Size(88, 25);
            cbBaud.TabIndex = 3;
            // 
            // lblDataBits
            // 
            lblDataBits.Location = new Point(307, 18);
            lblDataBits.Name = "lblDataBits";
            lblDataBits.Size = new Size(54, 26);
            lblDataBits.TabIndex = 4;
            lblDataBits.Text = "数据位";
            lblDataBits.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbDataBits
            // 
            cbDataBits.DropDownStyle = ComboBoxStyle.DropDownList;
            cbDataBits.FormattingEnabled = true;
            cbDataBits.Location = new Point(367, 21);
            cbDataBits.Name = "cbDataBits";
            cbDataBits.Size = new Size(56, 25);
            cbDataBits.TabIndex = 5;
            // 
            // lblStopBits
            // 
            lblStopBits.Location = new Point(429, 18);
            lblStopBits.Name = "lblStopBits";
            lblStopBits.Size = new Size(54, 26);
            lblStopBits.TabIndex = 6;
            lblStopBits.Text = "停止位";
            lblStopBits.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbStopBits
            // 
            cbStopBits.DropDownStyle = ComboBoxStyle.DropDownList;
            cbStopBits.FormattingEnabled = true;
            cbStopBits.Location = new Point(489, 21);
            cbStopBits.Name = "cbStopBits";
            cbStopBits.Size = new Size(56, 25);
            cbStopBits.TabIndex = 7;
            // 
            // lblParity
            // 
            lblParity.Location = new Point(551, 18);
            lblParity.Name = "lblParity";
            lblParity.Size = new Size(54, 26);
            lblParity.TabIndex = 8;
            lblParity.Text = "校验位";
            lblParity.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbParity
            // 
            cbParity.DropDownStyle = ComboBoxStyle.DropDownList;
            cbParity.FormattingEnabled = true;
            cbParity.Location = new Point(611, 21);
            cbParity.Name = "cbParity";
            cbParity.Size = new Size(80, 25);
            cbParity.TabIndex = 9;
            // 
            // lblFlow
            // 
            lblFlow.Location = new Point(697, 18);
            lblFlow.Name = "lblFlow";
            lblFlow.Size = new Size(42, 26);
            lblFlow.TabIndex = 10;
            lblFlow.Text = "流控";
            lblFlow.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbFlow
            // 
            cbFlow.DropDownStyle = ComboBoxStyle.DropDownList;
            cbFlow.FormattingEnabled = true;
            cbFlow.Location = new Point(745, 21);
            cbFlow.Name = "cbFlow";
            cbFlow.Size = new Size(80, 25);
            cbFlow.TabIndex = 11;
            // 
            // btnRefresh
            // 
            btnRefresh.Location = new Point(831, 21);
            btnRefresh.Name = "btnRefresh";
            btnRefresh.Size = new Size(84, 26);
            btnRefresh.TabIndex = 12;
            btnRefresh.Text = "刷新端口";
            btnRefresh.UseVisualStyleBackColor = true;
            btnRefresh.Click += btnRefresh_Click;
            // 
            // btnOpen
            // 
            btnOpen.Location = new Point(921, 21);
            btnOpen.Name = "btnOpen";
            btnOpen.Size = new Size(88, 26);
            btnOpen.TabIndex = 13;
            btnOpen.Text = "打开串口";
            btnOpen.UseVisualStyleBackColor = true;
            btnOpen.Click += btnOpen_Click;
            // 
            // lblEncoding
            // 
            lblEncoding.AutoSize = false;
            lblEncoding.Location = new Point(1015, 9);
            lblEncoding.Name = "lblEncoding";
            lblEncoding.Size = new Size(42, 26);
            lblEncoding.TabIndex = 14;
            lblEncoding.Text = "编码";
            lblEncoding.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // cbEncoding
            // 
            cbEncoding.DropDownStyle = ComboBoxStyle.DropDownList;
            cbEncoding.FormattingEnabled = true;
            cbEncoding.Location = new Point(1063, 9);
            cbEncoding.Name = "cbEncoding";
            cbEncoding.Size = new Size(90, 25);
            cbEncoding.TabIndex = 15;
            // 
            // splitData
            // 
            splitData.Dock = DockStyle.Fill;
            splitData.FixedPanel = FixedPanel.Panel2;
            splitData.Location = new Point(3, 99);
            splitData.Name = "splitData";
            splitData.Orientation = Orientation.Horizontal;
            // 
            // splitData.Panel1
            // 
            splitData.Panel1.Controls.Add(grpReceive);
            // 
            // splitData.Panel2
            // 
            splitData.Panel2.Controls.Add(grpSend);
            splitData.Size = new Size(1521, 485);
            splitData.SplitterDistance = 320;
            splitData.TabIndex = 1;
            // 
            // grpReceive
            // 
            grpReceive.Controls.Add(tblRx);
            grpReceive.Dock = DockStyle.Fill;
            grpReceive.Location = new Point(0, 0);
            grpReceive.Name = "grpReceive";
            grpReceive.Size = new Size(1521, 320);
            grpReceive.TabIndex = 0;
            grpReceive.TabStop = false;
            grpReceive.Text = "接收区";
            // 
            // tblRx
            // 
            tblRx.ColumnCount = 1;
            tblRx.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tblRx.Controls.Add(flpRxBar, 0, 0);
            tblRx.Controls.Add(txtReceive, 0, 1);
            tblRx.Dock = DockStyle.Fill;
            tblRx.Location = new Point(3, 19);
            tblRx.Name = "tblRx";
            tblRx.RowCount = 2;
            tblRx.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            tblRx.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tblRx.Size = new Size(1515, 298);
            tblRx.TabIndex = 0;
            // 
            // flpRxBar
            // 
            flpRxBar.Controls.Add(chkHexRx);
            flpRxBar.Controls.Add(chkTimestamp);
            flpRxBar.Controls.Add(chkAutoScroll);
            flpRxBar.Controls.Add(btnClearRx);
            flpRxBar.Controls.Add(btnSaveLog);
            flpRxBar.Dock = DockStyle.Fill;
            flpRxBar.Location = new Point(3, 3);
            flpRxBar.Name = "flpRxBar";
            flpRxBar.Padding = new Padding(4, 4, 4, 0);
            flpRxBar.Size = new Size(1509, 26);
            flpRxBar.TabIndex = 0;
            flpRxBar.WrapContents = false;
            // 
            // chkHexRx
            // 
            chkHexRx.AutoSize = true;
            chkHexRx.Location = new Point(7, 7);
            chkHexRx.Name = "chkHexRx";
            chkHexRx.Size = new Size(75, 21);
            chkHexRx.TabIndex = 0;
            chkHexRx.Text = "HEX显示";
            chkHexRx.UseVisualStyleBackColor = true;
            // 
            // chkTimestamp
            // 
            chkTimestamp.AutoSize = true;
            chkTimestamp.Location = new Point(88, 7);
            chkTimestamp.Name = "chkTimestamp";
            chkTimestamp.Size = new Size(87, 21);
            chkTimestamp.TabIndex = 1;
            chkTimestamp.Text = "显示时间戳";
            chkTimestamp.UseVisualStyleBackColor = true;
            // 
            // chkAutoScroll
            // 
            chkAutoScroll.AutoSize = true;
            chkAutoScroll.Checked = true;
            chkAutoScroll.CheckState = CheckState.Checked;
            chkAutoScroll.Location = new Point(181, 7);
            chkAutoScroll.Name = "chkAutoScroll";
            chkAutoScroll.Size = new Size(75, 21);
            chkAutoScroll.TabIndex = 2;
            chkAutoScroll.Text = "自动滚动";
            chkAutoScroll.UseVisualStyleBackColor = true;
            // 
            // btnClearRx
            // 
            btnClearRx.Location = new Point(262, 7);
            btnClearRx.Name = "btnClearRx";
            btnClearRx.Size = new Size(60, 24);
            btnClearRx.TabIndex = 3;
            btnClearRx.Text = "清空";
            btnClearRx.UseVisualStyleBackColor = true;
            // 
            // btnSaveLog
            // 
            btnSaveLog.Location = new Point(328, 7);
            btnSaveLog.Name = "btnSaveLog";
            btnSaveLog.Size = new Size(76, 24);
            btnSaveLog.TabIndex = 4;
            btnSaveLog.Text = "保存日志";
            btnSaveLog.UseVisualStyleBackColor = true;
            // 
            // txtReceive
            // 
            txtReceive.BackColor = Color.White;
            txtReceive.Dock = DockStyle.Fill;
            txtReceive.Font = new Font("Consolas", 9F, FontStyle.Regular, GraphicsUnit.Point, 0);
            txtReceive.HideSelection = false;
            txtReceive.Location = new Point(3, 35);
            txtReceive.Name = "txtReceive";
            txtReceive.ReadOnly = true;
            txtReceive.ScrollBars = RichTextBoxScrollBars.Vertical;
            txtReceive.Size = new Size(1509, 260);
            txtReceive.TabIndex = 1;
            txtReceive.Text = "";
            txtReceive.WordWrap = false;
            // 
            // grpSend
            // 
            grpSend.Controls.Add(tblTx);
            grpSend.Dock = DockStyle.Fill;
            grpSend.Location = new Point(0, 0);
            grpSend.Name = "grpSend";
            grpSend.Size = new Size(1521, 161);
            grpSend.TabIndex = 0;
            grpSend.TabStop = false;
            grpSend.Text = "发送区";
            // 
            // tblTx
            // 
            tblTx.ColumnCount = 1;
            tblTx.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tblTx.Controls.Add(flpTxBar, 0, 0);
            tblTx.Controls.Add(txtSend, 0, 1);
            tblTx.Dock = DockStyle.Fill;
            tblTx.Location = new Point(3, 19);
            tblTx.Name = "tblTx";
            tblTx.RowCount = 2;
            tblTx.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));
            tblTx.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tblTx.Size = new Size(1515, 139);
            tblTx.TabIndex = 0;
            // 
            // flpTxBar
            // 
            flpTxBar.Controls.Add(chkHexTx);
            flpTxBar.Controls.Add(chkAutoTx);
            flpTxBar.Controls.Add(lblInterval);
            flpTxBar.Controls.Add(numInterval);
            flpTxBar.Controls.Add(lblMs);
            flpTxBar.Controls.Add(btnSend);
            flpTxBar.Controls.Add(btnClearTx);
            flpTxBar.Controls.Add(cbHistory);
            flpTxBar.Controls.Add(btnExtConfig);
            flpTxBar.Controls.Add(btnModbus);
            flpTxBar.Controls.Add(btnPointTable);
            flpTxBar.Dock = DockStyle.Fill;
            flpTxBar.Location = new Point(3, 3);
            flpTxBar.Name = "flpTxBar";
            flpTxBar.Padding = new Padding(4, 4, 4, 0);
            flpTxBar.Size = new Size(1509, 30);
            flpTxBar.TabIndex = 0;
            flpTxBar.WrapContents = false;
            // 
            // chkHexTx
            // 
            chkHexTx.AutoSize = true;
            chkHexTx.Location = new Point(7, 7);
            chkHexTx.Name = "chkHexTx";
            chkHexTx.Size = new Size(75, 21);
            chkHexTx.TabIndex = 0;
            chkHexTx.Text = "HEX发送";
            chkHexTx.UseVisualStyleBackColor = true;
            // 
            // chkAutoTx
            // 
            chkAutoTx.AutoSize = true;
            chkAutoTx.Location = new Point(88, 7);
            chkAutoTx.Name = "chkAutoTx";
            chkAutoTx.Size = new Size(75, 21);
            chkAutoTx.TabIndex = 1;
            chkAutoTx.Text = "定时发送";
            chkAutoTx.UseVisualStyleBackColor = true;
            // 
            // lblInterval
            // 
            lblInterval.Location = new Point(169, 4);
            lblInterval.Name = "lblInterval";
            lblInterval.Size = new Size(42, 24);
            lblInterval.TabIndex = 2;
            lblInterval.Text = "间隔";
            lblInterval.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // numInterval
            // 
            numInterval.Location = new Point(217, 7);
            numInterval.Maximum = new decimal(new int[] { 60000, 0, 0, 0 });
            numInterval.Minimum = new decimal(new int[] { 10, 0, 0, 0 });
            numInterval.Name = "numInterval";
            numInterval.Size = new Size(70, 23);
            numInterval.TabIndex = 3;
            numInterval.Value = new decimal(new int[] { 1000, 0, 0, 0 });
            // 
            // lblMs
            // 
            lblMs.Location = new Point(293, 4);
            lblMs.Name = "lblMs";
            lblMs.Size = new Size(30, 24);
            lblMs.TabIndex = 4;
            lblMs.Text = "ms";
            lblMs.TextAlign = ContentAlignment.MiddleLeft;
            // 
            // btnSend
            // 
            btnSend.Location = new Point(329, 7);
            btnSend.Name = "btnSend";
            btnSend.Size = new Size(88, 26);
            btnSend.TabIndex = 5;
            btnSend.Text = "发送";
            btnSend.UseVisualStyleBackColor = true;
            btnSend.Click += btnSend_Click;
            // 
            // btnClearTx
            // 
            btnClearTx.Location = new Point(423, 7);
            btnClearTx.Name = "btnClearTx";
            btnClearTx.Size = new Size(68, 26);
            btnClearTx.TabIndex = 6;
            btnClearTx.Text = "清空";
            btnClearTx.UseVisualStyleBackColor = true;
            // 
            // cbHistory
            // 
            cbHistory.DropDownStyle = ComboBoxStyle.DropDownList;
            cbHistory.FormattingEnabled = true;
            cbHistory.Location = new Point(497, 7);
            cbHistory.Name = "cbHistory";
            cbHistory.Size = new Size(230, 25);
            cbHistory.TabIndex = 7;
            // 
            // btnExtConfig
            // 
            btnExtConfig.Location = new Point(733, 7);
            btnExtConfig.Name = "btnExtConfig";
            btnExtConfig.Size = new Size(100, 26);
            btnExtConfig.TabIndex = 8;
            btnExtConfig.Text = "指令扩展表";
            btnExtConfig.UseVisualStyleBackColor = true;
            // 
            // btnModbus
            // 
            btnModbus.Location = new Point(839, 7);
            btnModbus.Name = "btnModbus";
            btnModbus.Size = new Size(90, 26);
            btnModbus.TabIndex = 9;
            btnModbus.Text = "Modbus";
            btnModbus.UseVisualStyleBackColor = true;
            // 
            // btnPointTable
            // 
            btnPointTable.Location = new Point(935, 7);
            btnPointTable.Name = "btnPointTable";
            btnPointTable.Size = new Size(80, 26);
            btnPointTable.TabIndex = 10;
            btnPointTable.Text = "点表";
            btnPointTable.UseVisualStyleBackColor = true;
            // 
            // txtSend
            // 
            txtSend.Dock = DockStyle.Fill;
            txtSend.Font = new Font("Consolas", 9F, FontStyle.Regular, GraphicsUnit.Point, 0);
            txtSend.Location = new Point(3, 39);
            txtSend.Multiline = true;
            txtSend.Name = "txtSend";
            txtSend.ScrollBars = ScrollBars.Vertical;
            txtSend.Size = new Size(1509, 97);
            txtSend.TabIndex = 1;
            // 
            // statusBar
            // 
            statusBar.Dock = DockStyle.Fill;
            statusBar.Items.AddRange(new ToolStripItem[] { lblStatus, sep1, lblRxCount, lblTxCount, lblPortInfo });
            statusBar.Location = new Point(0, 587);
            statusBar.Name = "statusBar";
            statusBar.Size = new Size(1527, 22);
            statusBar.TabIndex = 2;
            // 
            // lblStatus
            // 
            lblStatus.ForeColor = Color.Gray;
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new Size(44, 17);
            lblStatus.Text = "未连接";
            // 
            // sep1
            // 
            sep1.Name = "sep1";
            sep1.Size = new Size(6, 22);
            // 
            // lblRxCount
            // 
            lblRxCount.Name = "lblRxCount";
            lblRxCount.Size = new Size(34, 17);
            lblRxCount.Text = "收: 0";
            // 
            // lblTxCount
            // 
            lblTxCount.Name = "lblTxCount";
            lblTxCount.Size = new Size(34, 17);
            lblTxCount.Text = "发: 0";
            // 
            // lblPortInfo
            // 
            lblPortInfo.Name = "lblPortInfo";
            lblPortInfo.Size = new Size(1394, 17);
            lblPortInfo.Spring = true;
            lblPortInfo.Text = "无串口";
            lblPortInfo.TextAlign = ContentAlignment.MiddleRight;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new SizeF(7F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1527, 609);
            Controls.Add(tblRoot);
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            Icon = (Icon)resources.GetObject("$this.Icon");
            MinimumSize = new Size(1300, 600);
            Name = "MainForm";
            StartPosition = FormStartPosition.CenterScreen;
            Text = "串口调试大肥鱼";
            btnClearRx.Click += btnClearRx_Click;
            btnSaveLog.Click += btnSaveLog_Click;
            btnClearTx.Click += btnClearTx_Click;
            chkAutoTx.CheckedChanged += chkAutoTx_CheckedChanged;
            numInterval.ValueChanged += numInterval_ValueChanged;
            cbHistory.SelectedIndexChanged += cbHistory_SelectedIndexChanged;
            txtSend.KeyDown += txtSend_KeyDown;
            FormClosing += MainForm_FormClosing;
            Load += MainForm_Load;
            tblRoot.ResumeLayout(false);
            tblRoot.PerformLayout();
            grpConfig.ResumeLayout(false);
            flpConfig.ResumeLayout(false);
            splitData.Panel1.ResumeLayout(false);
            splitData.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitData).EndInit();
            splitData.ResumeLayout(false);
            grpReceive.ResumeLayout(false);
            tblRx.ResumeLayout(false);
            flpRxBar.ResumeLayout(false);
            flpRxBar.PerformLayout();
            grpSend.ResumeLayout(false);
            tblTx.ResumeLayout(false);
            tblTx.PerformLayout();
            flpTxBar.ResumeLayout(false);
            flpTxBar.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numInterval).EndInit();
            statusBar.ResumeLayout(false);
            statusBar.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private TableLayoutPanel tblRoot;
        private GroupBox grpConfig;
        private FlowLayoutPanel flpConfig;
        private Label lblPort;
        private ComboBox cbPort;
        private Label lblBaud;
        private ComboBox cbBaud;
        private Label lblDataBits;
        private ComboBox cbDataBits;
        private Label lblStopBits;
        private ComboBox cbStopBits;
        private Label lblParity;
        private ComboBox cbParity;
        private Label lblFlow;
        private ComboBox cbFlow;
        private Button btnRefresh;
        private Button btnOpen;
        private Label lblEncoding;
        private ComboBox cbEncoding;
        private SplitContainer splitData;
        private GroupBox grpReceive;
        private TableLayoutPanel tblRx;
        private FlowLayoutPanel flpRxBar;
        private CheckBox chkHexRx;
        private CheckBox chkTimestamp;
        private CheckBox chkAutoScroll;
        private Button btnClearRx;
        private Button btnSaveLog;
        private RichTextBox txtReceive;
        private GroupBox grpSend;
        private TableLayoutPanel tblTx;
        private FlowLayoutPanel flpTxBar;
        private CheckBox chkHexTx;
        private CheckBox chkAutoTx;
        private Label lblInterval;
        private NumericUpDown numInterval;
        private Label lblMs;
        private Button btnSend;
        private Button btnClearTx;
        private ComboBox cbHistory;
        private Button btnExtConfig;
        private Button btnModbus;
        private Button btnPointTable;
        private TextBox txtSend;
        private StatusStrip statusBar;
        private ToolStripStatusLabel lblStatus;
        private ToolStripSeparator sep1;
        private ToolStripStatusLabel lblRxCount;
        private ToolStripStatusLabel lblTxCount;
        private ToolStripStatusLabel lblPortInfo;
    }
}
