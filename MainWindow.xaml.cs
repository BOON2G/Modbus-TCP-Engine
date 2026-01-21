using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GUI_for_Industrial_Robot
{
    public partial class MainWindow : Window
    {
        private TcpClient modbusTCPclient = new TcpClient();
        private NetworkStream modbusStream;
        private byte[] _buffer = new byte[256];
        private List<byte[]> requestHistory = new List<byte[]>();
        private List<byte[]> responseHistory = new List<byte[]>();
        private DispatcherTimer statusTimer;
        private bool isReading = false;
        private bool isConnected = false;
        private int lastDutyCycle = 0;
        private int pollingRateMs = 100; // Default polling rate
        private List<RobotDataEntry> collectedData = new List<RobotDataEntry>(); // To store historical data

        public class RobotDataEntry
        {
            public string RobotStatus { get; set; }
            public int DutyCycle { get; set; }
            public int RecipeNumber { get; set; }
            public byte[] RequestBytes { get; set; }
            public byte[] ResponseBytes { get; set; }

            public RobotDataEntry(string robotStatus, int dutyCycle, int recipeNumber, byte[] requestBytes, byte[] responseBytes)
            {
                RobotStatus = robotStatus;
                DutyCycle = dutyCycle;
                RecipeNumber = recipeNumber;
                RequestBytes = requestBytes;
                ResponseBytes = responseBytes;
            }
        }

        public MainWindow()
        {
            InitializeComponent();
            UpdateStatus("Disconnected", Colors.Red);

            statusTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(pollingRateMs)
            };
            statusTimer.Tick += StatusTimer_Tick;

            // Set the initial polling rate display
            lblCurrentRate.Content = $"{pollingRateMs} ms";
        }

        private void StatusTimer_Tick(object sender, EventArgs e)
        {
            LogDebug("StatusTimer_Tick triggered");
            if (modbusTCPclient.Connected && !isReading)
            {
                SendReadRequest(0, 5); // Read registers 0-4
            }
            else
            {
                LogDebug($"Cannot read - Connected: {modbusTCPclient.Connected}, isReading: {isReading}");
            }
        }

        private void btnConnect_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnConnect_Click triggered");
            try
            {
                bool isValidIP = txtIPAddress.Text == "127.0.0.1";
                bool isValidPort = txtPort.Text == "5000";

                if (!isValidIP || !isValidPort)
                {
                    string errorMessage = "Incorrect IP address or port. Only 127.0.0.1 and port 5000 are allowed.\nResetting to default values.";
                    MessageBox.Show(errorMessage, "Invalid Input");
                    txtIPAddress.Text = "127.0.0.1";
                    txtPort.Text = "5000";
                }

                Connect_To_Server();
            }
            catch (Exception ex)
            {
                UpdateStatus("Disconnected", Colors.Red);
                isConnected = false;
                MessageBox.Show($"Failed to connect: {ex.Message}", "Connection Error");
                LogDebug($"Connection error: {ex.Message}");
            }
        }

        private void btnDisconnect_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnDisconnect_Click triggered");
            if (modbusTCPclient.Connected)
            {
                statusTimer.Stop();
                modbusStream?.Close();
                modbusTCPclient.Close();
                UpdateStatus("Disconnected", Colors.Red);
                isConnected = false;
                LogDebug("Disconnected from server");
            }
            else
            {
                LogDebug("Already disconnected");
            }
        }

        private void btnSetRate_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnSetRate_Click triggered");
            try
            {
                if (!int.TryParse(txtPollingRate.Text, out int newRate) || newRate < 10 || newRate > 10000)
                {
                    MessageBox.Show("Please enter a valid polling rate between 10 and 10000 ms.", "Invalid Input");
                    txtPollingRate.Text = pollingRateMs.ToString();
                    return;
                }

                pollingRateMs = newRate;
                statusTimer.Interval = TimeSpan.FromMilliseconds(pollingRateMs);
                lblCurrentRate.Content = $"{pollingRateMs} ms"; // Update the current rate display
                LogDebug($"Polling rate updated to {pollingRateMs} ms");

                if (isConnected)
                {
                    statusTimer.Stop();
                    statusTimer.Start();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to set polling rate: {ex.Message}", "Error");
                LogDebug($"Error setting polling rate: {ex.Message}");
            }
        }

        private void Connect_To_Server()
        {
            const string ipAddress = "127.0.0.1";
            const int port = 5000;

            if (!modbusTCPclient.Connected)
            {
                modbusTCPclient = new TcpClient();
                modbusTCPclient.ReceiveTimeout = 1000;
                modbusTCPclient.SendTimeout = 1000;
                modbusTCPclient.Connect(ipAddress, port);
                modbusStream = modbusTCPclient.GetStream();
                UpdateStatus("Connected", Colors.Green);
                isConnected = true;
                MessageBox.Show("Successfully connected to the robot controller!", "Connection Success");

                lastDutyCycle = 0;
                collectedData.Clear();
                statusTimer.Start();
                LogDebug("Timer started after connection");
            }
            else
            {
                MessageBox.Show("Already connected to the server.", "Connection Warning");
            }
        }

        private void btnStart_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnStart_Click triggered");
            if (!modbusTCPclient.Connected)
            {
                MessageBox.Show("Please connect to the server first.", "Not Connected");
                return;
            }

            try
            {
                SendWriteRequest(3, 0, 1); // Address 3 for Start
                LogDebug("Sent Start command (register 3 = 1)");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to start robot: {ex.Message}", "Start Error");
                LogDebug($"Error starting robot: {ex.Message}");
            }
        }

        private void btnStop_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnStop_Click triggered");
            if (!modbusTCPclient.Connected)
            {
                MessageBox.Show("Please connect to the server first.", "Not Connected");
                return;
            }

            try
            {
                SendWriteRequest(3, 0, 0); // Address 3 for Stop
                LogDebug("Sent Stop command (register 3 = 0)");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to stop robot: {ex.Message}", "Stop Error");
                LogDebug($"Error stopping robot: {ex.Message}");
            }
        }

        private void btnSetRecipe_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnSetRecipe_Click triggered");
            if (!modbusTCPclient.Connected)
            {
                MessageBox.Show("Please connect to the server first.", "Not Connected");
                return;
            }

            try
            {
                int recipeNumber = cmbRecipe.SelectedIndex + 1;
                byte valH = 0;
                byte valL = (byte)recipeNumber;

                SendWriteRequest(2, valH, valL);
                LogDebug($"Set Recipe {recipeNumber} (register 2 = {valL})");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to set recipe: {ex.Message}", "Set Recipe Error");
                LogDebug($"Error setting recipe: {ex.Message}");
            }
        }

        private void btnSendWrite_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnSendWrite_Click triggered");
            if (!modbusTCPclient.Connected)
            {
                MessageBox.Show("Please connect to the server first.", "Not Connected");
                return;
            }

            try
            {
                if (!byte.TryParse(txtWriteAddrL.Text, out byte addrL))
                {
                    MessageBox.Show("Invalid address. Please enter a value between 0 and 255.", "Input Error");
                    return;
                }

                if (!byte.TryParse(txtWriteValH.Text, out byte valH) ||
                    !byte.TryParse(txtWriteValL.Text, out byte valL))
                {
                    MessageBox.Show("Invalid value. For Register 0 (Part Counter), combine High and Low bytes for a value between 0 and 65535. For Register 2 (Recipe), set High byte to 0 and Low byte between 0 and 255.", "Input Error");
                    return;
                }

                // Combine valH and valL into a ushort to check the range for Part Counter
                ushort combinedValue = (ushort)((valH << 8) | valL);
                LogDebug($"Combined value: {combinedValue}");

                SendWriteRequest(addrL, valH, valL);
                LogDebug($"Manual Write: register {addrL} = {combinedValue} (valH: {valH}, valL: {valL})");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to send write request: {ex.Message}", "Write Error");
                LogDebug($"Error sending manual write: {ex.Message}");
            }
        }

        private void btnSendRead_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("btnSendRead_Click triggered");
            if (!modbusTCPclient.Connected)
            {
                MessageBox.Show("Please connect to the server first.", "Not Connected");
                return;
            }

            try
            {
                if (!byte.TryParse(txtReadAddrL.Text, out byte addrL) ||
                    !byte.TryParse(txtReadAmount.Text, out byte amount))
                {
                    MessageBox.Show("Invalid address or amount. Please enter values between 0 and 255.", "Input Error");
                    return;
                }

                SendReadRequest(addrL, amount);
                LogDebug($"Manual Read: address {addrL}, amount {amount}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to send read request: {ex.Message}", "Read Error");
                LogDebug($"Error sending manual read: {ex.Message}");
            }
        }

        private async void SendReadRequest(byte addrL, byte amount)
        {
            if (isReading)
            {
                LogDebug("Previous read in progress; skipping this request.");
                return;
            }

            isReading = true;
            try
            {
                var timeoutTask = Task.Delay(2000);
                var readTask = Task.Run(async () =>
                {
                    byte[] request = new byte[12];
                    request[0] = 0x00;
                    request[1] = 0x01;
                    request[2] = 0x00;
                    request[3] = 0x00;
                    request[4] = 0x00;
                    request[5] = 0x06;
                    request[6] = 0x01;
                    request[7] = 0x03;
                    request[8] = 0x00;
                    request[9] = addrL;
                    request[10] = 0x00;
                    request[11] = amount;

                    requestHistory.Add(request);
                    Dispatcher.Invoke(() => DisplayRequestFrame(request));

                    if (!modbusTCPclient.Connected)
                    {
                        LogDebug("Client disconnected before sending request");
                        return;
                    }

                    await modbusStream.WriteAsync(request, 0, request.Length);
                    int bytesRead = await modbusStream.ReadAsync(_buffer, 0, _buffer.Length);
                    if (bytesRead > 0)
                    {
                        byte[] response = new byte[bytesRead];
                        Array.Copy(_buffer, 0, response, 0, bytesRead);
                        responseHistory.Add(response);
                        Dispatcher.Invoke(() =>
                        {
                            DisplayResponseFrame(response);
                            ParseResponse(response, request, response);
                        });
                        LogDebug($"Response: {BitConverter.ToString(response).Replace("-", " ")}");
                    }
                    else
                    {
                        LogDebug("No bytes read from server");
                    }
                });

                var completedTask = await Task.WhenAny(readTask, timeoutTask);
                if (completedTask == timeoutTask)
                {
                    Dispatcher.Invoke(() =>
                    {
                        LogDebug("Read operation timed out after 2 seconds");
                        btnDisconnect_Click(null, null);
                        btnConnect_Click(null, null);
                    });
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    LogDebug($"Read error: {ex.Message}");
                    if (ex.Message.Contains("timed out") || ex is IOException)
                    {
                        LogDebug("Read timeout or connection issue detected, attempting to reconnect...");
                        btnDisconnect_Click(null, null);
                        btnConnect_Click(null, null);
                    }
                });
            }
            finally
            {
                isReading = false;
                Array.Clear(_buffer, 0, _buffer.Length);
                LogDebug("isReading reset to false");
            }
        }

        private async void SendWriteRequest(byte addrL, byte valH, byte valL)
        {
            if (isReading)
            {
                LogDebug("Read in progress; skipping write request.");
                return;
            }

            isReading = true;
            try
            {
                var timeoutTask = Task.Delay(2000);
                var writeTask = Task.Run(async () =>
                {
                    byte[] request = new byte[12];
                    request[0] = 0x00;
                    request[1] = 0x01;
                    request[2] = 0x00;
                    request[3] = 0x00;
                    request[4] = 0x00;
                    request[5] = 0x06;
                    request[6] = 0x01;
                    request[7] = 0x06;
                    request[8] = 0x00;
                    request[9] = addrL;
                    request[10] = valH;
                    request[11] = valL;

                    requestHistory.Add(request);
                    Dispatcher.Invoke(() => DisplayRequestFrame(request));

                    if (!modbusTCPclient.Connected)
                    {
                        LogDebug("Client disconnected before sending request");
                        return;
                    }

                    await modbusStream.WriteAsync(request, 0, request.Length);
                    int bytesRead = await modbusStream.ReadAsync(_buffer, 0, _buffer.Length);
                    if (bytesRead > 0)
                    {
                        byte[] response = new byte[bytesRead];
                        Array.Copy(_buffer, 0, response, 0, bytesRead);
                        responseHistory.Add(response);
                        Dispatcher.Invoke(() => DisplayResponseFrame(response));
                        LogDebug($"Write Response: {BitConverter.ToString(response).Replace("-", " ")}");

                        // After a successful write, trigger a read to update the UI
                        if (modbusTCPclient.Connected && !isReading)
                        {
                            await Task.Delay(50); // Small delay to ensure the write is processed
                            SendReadRequest(0, 5); // Read registers 0-4 to update UI
                        }
                    }
                });

                var completedTask = await Task.WhenAny(writeTask, timeoutTask);
                if (completedTask == timeoutTask)
                {
                    Dispatcher.Invoke(() =>
                    {
                        LogDebug("Write operation timed out after 2 seconds");
                        btnDisconnect_Click(null, null);
                        btnConnect_Click(null, null);
                    });
                }
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    LogDebug($"Write error: {ex.Message}");
                });
            }
            finally
            {
                isReading = false;
                Array.Clear(_buffer, 0, _buffer.Length);
                LogDebug("isReading reset to false");
            }
        }

        private void ParseResponse(byte[] response, byte[] request, byte[] responseBytes)
        {
            Dispatcher.Invoke(() =>
            {
                if (response.Length < 9)
                {
                    lblRobotStatus.Content = "Error";
                    lblRobotStatus.Foreground = new SolidColorBrush(Colors.Red);
                    lblDutyCycle.Content = "Error";
                    lblRecipeNumber.Content = "N/A";
                    lblLastUpdate.Content = "N/A";
                    LogDebug("Response too short to parse");
                    return;
                }

                if (response[7] == 0x03)
                {
                    int startingAddress = response[9];
                    int byteCount = response[8];
                    int registerCount = byteCount / 2;
                    LogDebug($"Parsing response - startingAddress: {startingAddress}, registerCount: {registerCount}");

                    if (startingAddress == 0 && registerCount >= 5)
                    {
                        int dutyCycle = (response[9] << 8) | response[10];
                        lblDutyCycle.Content = dutyCycle.ToString();

                        double maxCounter = 500.0;
                        dutyCycleBar.Value = dutyCycle;
                        LogDebug($"Duty Cycle: {dutyCycle}");

                        byte robotStatus = response[12]; // Register 1 (bytes 11-12, we use byte 12)
                        string statusText = robotStatus == 1 ? "ON" : "OFF";
                        lblRobotStatus.Content = statusText;
                        lblRobotStatus.Foreground = new SolidColorBrush(robotStatus == 1 ? Colors.Green : Colors.Red);
                        lblLastUpdate.Content = DateTime.Now.ToString("HH:mm:ss");
                        LogDebug($"Robot Status updated to {statusText} at {lblLastUpdate.Content}");

                        byte recipeNumber = response[14]; // Register 2 (bytes 13-14, we use byte 14)
                        lblRecipeNumber.Content = recipeNumber.ToString();

                        lastDutyCycle = dutyCycle;

                        collectedData.Add(new RobotDataEntry(
                            statusText,
                            dutyCycle,
                            recipeNumber,
                            request,
                            responseBytes
                        ));
                        LogDebug($"Added to collectedData, total entries: {collectedData.Count}");
                    }
                    else
                    {
                        LogDebug($"Condition failed: startingAddress {startingAddress}, registerCount {registerCount}");
                    }
                }
                else
                {
                    LogDebug($"Unexpected function code: {response[7]:X2}");
                }
            });
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("BrowseButton_Click triggered");
            Microsoft.Win32.SaveFileDialog saveFileDialog = new Microsoft.Win32.SaveFileDialog();
            saveFileDialog.FileName = "process_data_robot.csv";
            saveFileDialog.Filter = "CSV Files (*.csv)|*.csv|Text Files (*.txt)|*.txt|All Files (*.*)|*.*";
            saveFileDialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            if (saveFileDialog.ShowDialog() == true)
            {
                savePathTextBox.Text = saveFileDialog.FileName;
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            LogDebug("SaveButton_Click triggered");
            if (string.IsNullOrEmpty(savePathTextBox.Text))
            {
                MessageBox.Show("Please select a save location first.", "Save Error");
                return;
            }

            try
            {
                string filePath = savePathTextBox.Text;
                string extension = Path.GetExtension(filePath).ToLower();

                if (extension == ".csv")
                {
                    using (StreamWriter sw = new StreamWriter(filePath, false))
                    {
                        sw.WriteLine("Robot Status,Duty Cycle,Recipe Number," +
                                     "Request B0,Request B1,Request B2,Request B3,Request B4,Request B5,Request B6,Request B7," +
                                     "Request B8,Request B9,Request B10,Request B11,Request B12,Request B13,Request B14,Request B15," +
                                     "Response B0,Response B1,Response B2,Response B3,Response B4,Response B5,Response B6,Response B7," +
                                     "Response B8,Response B9,Response B10,Response B11,Response B12,Response B13,Response B14,Response B15");

                        foreach (var entry in collectedData)
                        {
                            byte[] requestBytes = new byte[16];
                            byte[] responseBytes = new byte[16];
                            Array.Copy(entry.RequestBytes, 0, requestBytes, 0, Math.Min(entry.RequestBytes.Length, 16));
                            Array.Copy(entry.ResponseBytes, 0, responseBytes, 0, Math.Min(entry.ResponseBytes.Length, 16));

                            string line = $"\"{entry.RobotStatus}\",\"{entry.DutyCycle}\",\"{entry.RecipeNumber}\"," +
                                         $"\"{requestBytes[0]}\",\"{requestBytes[1]}\",\"{requestBytes[2]}\",\"{requestBytes[3]}\"," +
                                         $"\"{requestBytes[4]}\",\"{requestBytes[5]}\",\"{requestBytes[6]}\",\"{requestBytes[7]}\"," +
                                         $"\"{requestBytes[8]}\",\"{requestBytes[9]}\",\"{requestBytes[10]}\",\"{requestBytes[11]}\"," +
                                         $"\"{requestBytes[12]}\",\"{requestBytes[13]}\",\"{requestBytes[14]}\",\"{requestBytes[15]}\"," +
                                         $"\"{responseBytes[0]}\",\"{responseBytes[1]}\",\"{responseBytes[2]}\",\"{responseBytes[3]}\"," +
                                         $"\"{responseBytes[4]}\",\"{responseBytes[5]}\",\"{responseBytes[6]}\",\"{responseBytes[7]}\"," +
                                         $"\"{responseBytes[8]}\",\"{responseBytes[9]}\",\"{responseBytes[10]}\",\"{responseBytes[11]}\"," +
                                         $"\"{responseBytes[12]}\",\"{responseBytes[13]}\",\"{responseBytes[14]}\",\"{responseBytes[15]}\"";
                            sw.WriteLine(line);
                        }
                    }
                }
                else if (extension == ".txt")
                {
                    StringBuilder contentBuilder = new StringBuilder();
                    foreach (var entry in collectedData)
                    {
                        contentBuilder.AppendLine($"Robot Status: {entry.RobotStatus}");
                        contentBuilder.AppendLine($"Duty Cycle Counter: {entry.DutyCycle}");
                        contentBuilder.AppendLine($"Recipe Number: {entry.RecipeNumber}");
                        contentBuilder.AppendLine($"Request Bytes: {BitConverter.ToString(entry.RequestBytes).Replace("-", " ")}");
                        contentBuilder.AppendLine($"Response Bytes: {BitConverter.ToString(entry.ResponseBytes).Replace("-", " ")}");
                        contentBuilder.AppendLine("-------------------");
                    }
                    File.WriteAllText(filePath, contentBuilder.ToString());
                }

                MessageBox.Show("File saved to:\n" + filePath);
                LogDebug($"Saved {collectedData.Count} entries to {filePath}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save data: {ex.Message}", "Save Error");
                LogDebug($"Save error: {ex.Message}");
            }
        }

        private void DisplayRequestFrame(byte[] request)
        {
            Dispatcher.Invoke(() =>
            {
                byte[] displayRequest = new byte[16];
                Array.Copy(request, displayRequest, Math.Min(request.Length, 16));

                txtRequestByte0.Text = displayRequest[0].ToString("D3");
                txtRequestByte1.Text = displayRequest[1].ToString("D3");
                txtRequestByte2.Text = displayRequest[2].ToString("D3");
                txtRequestByte3.Text = displayRequest[3].ToString("D3");
                txtRequestByte4.Text = displayRequest[4].ToString("D3");
                txtRequestByte5.Text = displayRequest[5].ToString("D3");
                txtRequestByte6.Text = displayRequest[6].ToString("D3");
                txtRequestByte7.Text = displayRequest[7].ToString("D3");
                txtRequestByte8.Text = displayRequest[8].ToString("D3");
                txtRequestByte9.Text = displayRequest[9].ToString("D3");
                txtRequestByte10.Text = displayRequest[10].ToString("D3");
                txtRequestByte11.Text = displayRequest[11].ToString("D3");
                txtRequestByte12.Text = displayRequest[12].ToString("D3");
                txtRequestByte13.Text = displayRequest[13].ToString("D3");
                txtRequestByte14.Text = displayRequest[14].ToString("D3");
                txtRequestByte15.Text = displayRequest[15].ToString("D3");
            });
        }

        private void DisplayResponseFrame(byte[] response)
        {
            Dispatcher.Invoke(() =>
            {
                byte[] displayResponse = new byte[16];
                Array.Copy(response, displayResponse, Math.Min(response.Length, 16));

                txtResponseByte0.Text = displayResponse[0].ToString("D3");
                txtResponseByte1.Text = displayResponse[1].ToString("D3");
                txtResponseByte2.Text = displayResponse[2].ToString("D3");
                txtResponseByte3.Text = displayResponse[3].ToString("D3");
                txtResponseByte4.Text = displayResponse[4].ToString("D3");
                txtResponseByte5.Text = displayResponse[5].ToString("D3");
                txtResponseByte6.Text = displayResponse[6].ToString("D3");
                txtResponseByte7.Text = displayResponse[7].ToString("D3");
                txtResponseByte8.Text = displayResponse[8].ToString("D3");
                txtResponseByte9.Text = displayResponse[9].ToString("D3");
                txtResponseByte10.Text = displayResponse[10].ToString("D3");
                txtResponseByte11.Text = displayResponse[11].ToString("D3");
                txtResponseByte12.Text = displayResponse[12].ToString("D3");
                txtResponseByte13.Text = displayResponse[13].ToString("D3");
                txtResponseByte14.Text = displayResponse[14].ToString("D3");
                txtResponseByte15.Text = displayResponse[15].ToString("D3");
            });
        }

        private void UpdateStatus(string status, Color color)
        {
            lblStatus.Content = status;
            lblStatus.Foreground = new SolidColorBrush(color);
            statusIndicator.Fill = new SolidColorBrush(color);
        }

        private void LogDebug(string message)
        {
            Dispatcher.Invoke(() =>
            {
                txtDebugLog.AppendText($"{DateTime.Now:HH:mm:ss}: {message}\n");
                txtDebugLog.ScrollToEnd();
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try
            {
                if (modbusTCPclient.Connected)
                {
                    statusTimer.Stop();
                    modbusStream?.Close();
                    modbusTCPclient.Close();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during cleanup: {ex.Message}");
            }
        }
    }
}