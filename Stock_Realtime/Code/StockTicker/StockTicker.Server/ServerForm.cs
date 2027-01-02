namespace StockTicker.Server
{
    public partial class StockTickerServer : Form
    {
        public StockTickerServer()
        {
            InitializeComponent();
        }


        private bool isRunning = false; //TODO: thay theo trang thai thuc cua server sau
        enum ServerState
        {
            RUNNING,
            STOPPED,
            ERROR
        }

        private void button_start_Click(object sender, EventArgs e)
        {
            isRunning = !isRunning; // Toggle the running state for demonstration purposes
            button_start.Text = isRunning ? "STOP" : "START";
            button_start.BackColor = isRunning ? Color.Red : Color.ForestGreen;

            //demo update server status
            update_server_status_label(isRunning ? ServerState.RUNNING : ServerState.STOPPED);
            //update_server_status_label(ServerState.ERROR);
        }

        private void button_parameterApply_Click(object sender, EventArgs e)
        {
            // Handle the parameter apply logic here
        }

        private void update_server_status_label(ServerState state)
        {
            switch (state)
            {
                case ServerState.RUNNING:
                    label_ServerStatus.Text = "RUNNING";
                    label_ServerStatus.ForeColor = Color.ForestGreen;
                    break;
                case ServerState.STOPPED:
                    label_ServerStatus.Text = "STOPPED";
                    label_ServerStatus.ForeColor = Color.Black;
                    break;
                case ServerState.ERROR:
                    label_ServerStatus.Text = "ERROR";
                    label_ServerStatus.ForeColor = Color.OrangeRed;
                    break;
            }
        }
    }
}
