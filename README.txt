# Modbus TCP/IP Client

 Overview
A (C#) application that implements the Modbus TCP protocol to communicate with industrial automation devices. This project demonstrates low-level network programming and byte manipulation.

 How It Works
The application acts as a **TCP Client** connecting to a Modbus Server Simulator (acting as a PLC/RTU). It manually constructs Protocol Data Units (PDUs) to perform two core operations:

1.  **Data Acquisition (Read Holding Registers - 0x03):**
    * Polls blocks of memory from the server.
    * Parses the High-Byte/Low-Byte hexadecimal response into decimal integers.
    * *Example:* Used to monitor simulated sensor values (e.g., Temperature, RPM).

2.  **Device Control (Write Single Register - 0x06):**
    * Sends command packets to modify specific registers on the server.
    * *Example:* Used to toggle settings or reset counters on the remote device.

 Tools Used

Protocol: Modbus TCP/IP
Simulation: Modbus Server Simulator (to mock hardware)
Language: [C#]
Networking: Sockets / TCP connection handling