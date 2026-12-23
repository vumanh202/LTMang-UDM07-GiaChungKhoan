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
            button_stop = new Button();
            label_status = new Label();
            splitContainer1 = new SplitContainer();
            groupBox2 = new GroupBox();
            groupBox1 = new GroupBox();
            groupBox4 = new GroupBox();
            groupBox3 = new GroupBox();
            richTextBox1 = new RichTextBox();
            ((System.ComponentModel.ISupportInitialize)splitContainer1).BeginInit();
            splitContainer1.Panel1.SuspendLayout();
            splitContainer1.Panel2.SuspendLayout();
            splitContainer1.SuspendLayout();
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
            button_start.Location = new Point(259, 26);
            button_start.Name = "button_start";
            button_start.Size = new Size(116, 64);
            button_start.TabIndex = 4;
            button_start.Text = "Start";
            button_start.UseVisualStyleBackColor = true;
            // 
            // button_stop
            // 
            button_stop.Location = new Point(381, 26);
            button_stop.Name = "button_stop";
            button_stop.Size = new Size(116, 64);
            button_stop.TabIndex = 5;
            button_stop.Text = "Stop";
            button_stop.UseVisualStyleBackColor = true;
            // 
            // label_status
            // 
            label_status.AutoSize = true;
            label_status.Font = new Font("Segoe UI", 10.8F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label_status.Location = new Point(49, 47);
            label_status.Name = "label_status";
            label_status.Size = new Size(91, 25);
            label_status.TabIndex = 7;
            label_status.Text = "STOPPED";
            // 
            // splitContainer1
            // 
            splitContainer1.Dock = DockStyle.Fill;
            splitContainer1.Location = new Point(0, 0);
            splitContainer1.Name = "splitContainer1";
            splitContainer1.Orientation = Orientation.Horizontal;
            // 
            // splitContainer1.Panel1
            // 
            splitContainer1.Panel1.Controls.Add(groupBox2);
            splitContainer1.Panel1.Controls.Add(groupBox1);
            // 
            // splitContainer1.Panel2
            // 
            splitContainer1.Panel2.Controls.Add(groupBox4);
            splitContainer1.Panel2.Controls.Add(groupBox3);
            splitContainer1.Size = new Size(732, 503);
            splitContainer1.SplitterDistance = 321;
            splitContainer1.TabIndex = 8;
            // 
            // groupBox2
            // 
            groupBox2.Controls.Add(label_status);
            groupBox2.Location = new Point(527, 12);
            groupBox2.Name = "groupBox2";
            groupBox2.Size = new Size(193, 110);
            groupBox2.TabIndex = 9;
            groupBox2.TabStop = false;
            groupBox2.Text = "Server Status";
            // 
            // groupBox1
            // 
            groupBox1.Controls.Add(label_IP);
            groupBox1.Controls.Add(textBox_IP);
            groupBox1.Controls.Add(textBox_port);
            groupBox1.Controls.Add(button_start);
            groupBox1.Controls.Add(label_port);
            groupBox1.Controls.Add(button_stop);
            groupBox1.Location = new Point(12, 12);
            groupBox1.Name = "groupBox1";
            groupBox1.Size = new Size(509, 110);
            groupBox1.TabIndex = 8;
            groupBox1.TabStop = false;
            groupBox1.Text = "Settings";
            // 
            // groupBox4
            // 
            groupBox4.Dock = DockStyle.Right;
            groupBox4.Location = new Point(539, 0);
            groupBox4.Name = "groupBox4";
            groupBox4.Size = new Size(193, 178);
            groupBox4.TabIndex = 1;
            groupBox4.TabStop = false;
            groupBox4.Text = "User List";
            // 
            // groupBox3
            // 
            groupBox3.Controls.Add(richTextBox1);
            groupBox3.Dock = DockStyle.Left;
            groupBox3.Location = new Point(0, 0);
            groupBox3.Name = "groupBox3";
            groupBox3.Size = new Size(533, 178);
            groupBox3.TabIndex = 0;
            groupBox3.TabStop = false;
            groupBox3.Text = "Server Log";
            // 
            // richTextBox1
            // 
            richTextBox1.Dock = DockStyle.Fill;
            richTextBox1.Location = new Point(3, 23);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.Size = new Size(527, 152);
            richTextBox1.TabIndex = 0;
            richTextBox1.Text = "";
            // 
            // StockTickerServer
            // 
            AutoScaleDimensions = new SizeF(8F, 20F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(732, 503);
            Controls.Add(splitContainer1);
            Name = "StockTickerServer";
            Text = "Stock Ticker Server";
            splitContainer1.Panel1.ResumeLayout(false);
            splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer1).EndInit();
            splitContainer1.ResumeLayout(false);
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
        private Button button_stop;
        private Label label_status;
        private SplitContainer splitContainer1;
        private GroupBox groupBox2;
        private GroupBox groupBox1;
        private GroupBox groupBox4;
        private GroupBox groupBox3;
        private RichTextBox richTextBox1;
    }
}
