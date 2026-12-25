namespace StockTicker.Server
{
    public partial class StockTickerServer : Form
    {
        public StockTickerServer()
        {
            InitializeComponent();
        }


        private bool isRunning = false; //TODO: thay theo trang thai thuc cua server sau
        private void button_start_Click(object sender, EventArgs e)
        {
            isRunning = !isRunning; // Toggle the running state for demonstration purposes
            button_start.Text = isRunning ? "STOP" : "START";
            button_start.BackColor = isRunning ? Color.Red : Color.ForestGreen;
        }
    }
}
