// ArduinoCommunicator.cs
using UnityEngine;
using System.IO.Ports;

public class ArduinoCommunicator : MonoBehaviour
{
    private SerialPort _serialPort;

    public string portName = "COM3"; // Set this to actual COM port
    public int baudRate = 9600;

    public int intensityLeft = 0;   // -90°
    public int intensityNW = 0;     // -30°
    public int intensityNE = 0;     // 30°
    public int intensityRight = 0;  // 90°


    private float timer = 0f;
    private float sendInterval = 0.05f; // Send every 0.05s (20 Hz)
private static ArduinoCommunicator instance;



    void Start()
{
    DontDestroyOnLoad(gameObject);  //Persist across scenes
    try
    {
        _serialPort = new SerialPort(portName, baudRate);
        _serialPort.DtrEnable = true; // (set BEFORE opening port)
        _serialPort.Open();
        Debug.Log("Serial port opened.");
    }
    catch (System.Exception e)
    {
        Debug.LogError("Error opening serial port: " + e.Message);
    }
}


    void Update()
    {
        if (_serialPort != null && _serialPort.IsOpen)
        {
            timer += Time.deltaTime;
            if (timer >= sendInterval)
            {
                string message = $"-90:{intensityLeft};-30:{intensityNW};30:{intensityNE};90:{intensityRight};";
                _serialPort.WriteLine(message);
                Debug.Log("Sent: " + message);
                timer = 0f;
            }
        }
    }

    void OnApplicationQuit()
    {
        if (_serialPort != null && _serialPort.IsOpen)
        {
            _serialPort.Close();
            Debug.Log("Serial port closed.");
        }
    }
}
