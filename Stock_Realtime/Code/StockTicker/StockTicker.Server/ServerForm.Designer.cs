namespace StockTicker.Server
{
    partial class StockTickerServer
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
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
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            label_IP = new Label();
            textBox_IP = new TextBox();
            label_port = new Label();
            textBox_port = new TextBox();
            button_start = new Button();
            splitContainer1 = new SplitContainer();
            groupBox5 = new GroupBox();
            textBox_quantity = new TextBox();
            textBox_freq = new TextBox();
            label_quantity = new Label();
            label_freq = new Label();
            button_parameterApply = new Button();
            groupBox4 = new GroupBox();
            dataGridView1 = new DataGridView();
            groupBox2 = new GroupBox();
            label_ServerStatus = new Label();
            groupBox1 = new GroupBox();
            groupBox3 = new GroupBox();
            richTextBox1 = new RichTextBox();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
            groupBox5.SuspendLayout();
            groupBox4.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dataGridView1).BeginInit();
            groupBox2.SuspendLayout();
            groupBox1.SuspendLayout();
            groupBox3.SuspendLayout();
            SuspendLayout();
            // 
            // label_IP
            // 
            label_IP.AutoSize = true;
            label_IP.Location = new Point(6, 36);
            label_IP.Name = "label_IP";
            label_IP.Size = new Size(76, 20);
            label_IP.TabIndex = 0;
            label_IP.Text = "IP Adress :";
            // 
            // textBox_IP
            // 
            textBox_IP.Location = new Point(90, 33);
            textBox_IP.Name = "textBox_IP";
            textBox_IP.Size = new Size(163, 27);
            textBox_IP.TabIndex = 1;
            // 
            // label_port
            // 
            label_port.AutoSize = true;
            label_port.Location = new Point(40, 66);
            label_port.Name = "label_port";
            label_port.Size = new Size(42, 20);
            label_port.TabIndex = 2;
            label_port.Text = "Port :";
            // 
            // textBox_port
            // 
            textBox_port.Location = new Point(90, 63);
            textBox_port.Name = "textBox_port";
            textBox_port.Size = new Size(163, 27);
            textBox_port.TabIndex = 3;
            // 
            // button_start
            // 
            button_start.BackColor = Color.ForestGreen;
            button_start.Font = new Font("Segoe UI", 16.2F, FontStyle.Bold, GraphicsUnit.Point, 0);
            button_start.ForeColor = Color.White;
            button_start.Location = new Point(363, 26);
            button_start.Name = "button_start";
            button_start.Size = new Size(130, 70);
            button_start.TabIndex = 4;
            button_start.Text = "START";
            button_start.UseVisualStyleBackColor = false;
            button_start.Click += button_start_Click;
            // 
            // splitContainer1
            // 
            splitContainer1.BorderStyle = BorderStyle.FixedSingle;
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 0);
            splitContainer1.Name = "splitContainer1";
            splitContainer1.Orientation = Orientation.Horizontal;
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(groupBox5);
            splitContainer1.Panel1.Controls.Add(groupBox4);
            splitContainer1.Panel1.Controls.Add(groupBox2);
            splitContainer1.Panel1.Controls.Add(groupBox1);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(groupBox3);
            splitContainer1.Size = new Size(732, 703);
            splitContainer1.SplitterDistance = 517;
            splitContainer1.TabIndex = 8;
            // 
            // groupBox5
            // 
            groupBox5.Controls.Add(textBox_quantity);
            groupBox5.Controls.Add(textBox_freq);
            groupBox5.Controls.Add(label_quantity);
            groupBox5.Controls.Add(label_freq);
            groupBox5.Controls.Add(button_parameterApply);
            groupBox5.Location = new Point(11, 127);
            groupBox5.Name = "groupBox5";
            groupBox5.Size = new Size(708, 120);
            groupBox5.TabIndex = 11;
            groupBox5.TabStop = false;
            groupBox5.Text = "Thông số";
            // 
            // textBox_quantity
            // 
            textBox_quantity.Location = new Point(90, 74);
            textBox_quantity.Name = "textBox_quantity";
            textBox_quantity.Size = new Size(125, 27);
            textBox_quantity.TabIndex = 4;
            // 
            // textBox_freq
            // 
            textBox_freq.Location = new Point(90, 38);
            textBox_freq.Name = "textBox_freq";
            textBox_freq.Size = new Size(125, 27);
            textBox_freq.TabIndex = 3;
            // 
            // label_quantity
            // 
            label_quantity.AutoSize = true;
            label_quantity.Location = new Point(8, 77);
            label_quantity.Name = "label_quantity";
            label_quantity.Size = new Size(74, 20);
            label_quantity.TabIndex = 2;
            label_quantity.Text = "số lượng :";
            // 
            // label_freq
            // 
            label_freq.AutoSize = true;
            label_freq.Location = new Point(14, 41);
            label_freq.Name = "label_freq";
            label_freq.Size = new Size(68, 20);
            label_freq.TabIndex = 1;
            label_freq.Text = "tần suất :";
            // 
            // button_parameterApply
            // 
            button_parameterApply.Location = new Point(558, 41);
            button_parameterApply.Name = "button_parameterApply";
            button_parameterApply.Size = new Size(125, 50);
            button_parameterApply.TabIndex = 0;
            button_parameterApply.Text = "Apply";
            button_parameterApply.UseVisualStyleBackColor = true;
            button_parameterApply.Click += button_parameterApply_Click;
            // 
            // groupBox4
            // 
            groupBox4.Controls.Add(dataGridView1);
            groupBox4.Dock = DockStyle.Bottom;
            groupBox4.Location = new Point(0, 340);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(730, 175);
            groupBox4.TabIndex = 10;
            groupBox4.TabStop = false;
            groupBox4.Text = "Clients List";
            // 
            // dataGridView1
            // 
            dataGridView1.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dataGridView1.Dock = DockStyle.Fill;
            dataGridView1.Location = new Point(3, 23);
            dataGridView1.Name = "dataGridView1";
            dataGridView1.ReadOnly = true;
            dataGridView1.RowHeadersWidth = 51;
            dataGridView1.Size = new Size(724, 149);
            dataGridView1.TabIndex = 0;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(label_ServerStatus);
            groupBox2.Location = new Point(526, 11);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(193, 110);
            groupBox2.TabIndex = 9;
            groupBox2.TabStop = false;
            groupBox2.Text = "Server Status";
            // 
            // label_ServerStatus
            // 
            label_ServerStatus.AutoSize = true;
            label_ServerStatus.BackColor = SystemColors.Control;
            label_ServerStatus.Font = new Font("Segoe UI", 16.2F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label_ServerStatus.Location = new Point(29, 43);
            label_ServerStatus.Name = "label_ServerStatus";
            label_ServerStatus.Size = new Size(139, 38);
            label_ServerStatus.TabIndex = 10;
            label_ServerStatus.Text = "STOPPED";
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(label_IP);
            groupBox1.Controls.Add(textBox_IP);
            groupBox1.Controls.Add(textBox_port);
            groupBox1.Controls.Add(button_start);
            groupBox1.Controls.Add(label_port);
            groupBox1.Location = new Point(11, 11);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(509, 110);
            groupBox1.TabIndex = 8;
            groupBox1.TabStop = false;
            groupBox1.Text = "Settings";
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(richTextBox1);
            groupBox3.Dock = DockStyle.Fill;
            groupBox3.Location = new Point(0, 0);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(730, 180);
            groupBox3.TabIndex = 0;
            groupBox3.TabStop = false;
            groupBox3.Text = "Server Log";
            // 
            // richTextBox1
            // 
            richTextBox1.Dock = DockStyle.Fill;
            richTextBox1.Location = new Point(3, 23);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.ReadOnly = true;
            richTextBox1.Size = new Size(724, 154);
            richTextBox1.TabIndex = 0;
            richTextBox1.Text = "";
            // 
            // StockTickerServer
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            ClientSize = new Size(732, 703);
            Controls.Add(splitContainer1);
            Name = "StockTickerServer";
            Text = "Stock Ticker Server";
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
            groupBox5.ResumeLayout(false);
            groupBox5.PerformLayout();
            groupBox4.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dataGridView1).EndInit();
            groupBox2.ResumeLayout(false);
            groupBox2.PerformLayout();
            groupBox1.ResumeLayout(false);
            groupBox1.PerformLayout();
            groupBox3.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Label label_IP;
        private TextBox textBox_IP;
        private Label label_port;
        private TextBox textBox_port;
        private Button button_start;
        private SplitContainer splitContainer1;
        private GroupBox groupBox2;
        private GroupBox groupBox1;
        private GroupBox groupBox3;
        private RichTextBox richTextBox1;
        private Label label_ServerStatus;
        private GroupBox groupBox4;
        private DataGridView dataGridView1;
        private GroupBox groupBox5;
        private Button button_parameterApply;
        private Label label_quantity;
        private Label label_freq;
        private TextBox textBox_quantity;
        private TextBox textBox_freq;
    }
}
