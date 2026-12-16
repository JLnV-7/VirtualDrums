using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public class UdpHandSource : MonoBehaviour
{
    [SerializeField] private HitDetector detector;
    [SerializeField] private int port = 5005;

    [Tooltip("Desactiva VSync y sube el límite de fps para bajar la latencia")]
    [SerializeField] private bool uncapFrameRate = true;
    [SerializeField] private bool showStats = true;

    private UdpClient client;
    private Thread thread;
    private volatile bool running;
    private readonly ConcurrentQueue<HandSample> queue = new ConcurrentQueue<HandSample>();

    private int packetsCounter;
    private int packetsPerSecond;
    private float statsTimer;

    private void Awake()
    {
        if (uncapFrameRate)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 240;
        }
    }

    private void OnEnable()
    {
        try
        {
            client = new UdpClient(port);
        }
        catch (SocketException e)
        {
            Debug.LogError($"No pude abrir el puerto UDP {port}: {e.Message}");
            return;
        }

        running = true;
        thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "UdpHandSource" };
        thread.Start();
    }

    private void OnDisable()
    {
        running = false;

        try { client?.Close(); } catch { /* ya cerrado */ }

        if (thread != null && thread.IsAlive) thread.Join(200);
        thread = null;
        client = null;

        while (queue.TryDequeue(out _)) { }
    }

    private void ReceiveLoop()
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);

        while (running)
        {
            try
            {
                byte[] data = client.Receive(ref remote);
                string text = Encoding.ASCII.GetString(data);

                if (TryParse(text, out HandSample sample))
                {
                    queue.Enqueue(sample);
                    Interlocked.Increment(ref packetsCounter);
                }
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException)
            {
                if (!running) break;
            }
        }
    }

    private static bool TryParse(string text, out HandSample sample)
    {
        sample = default;

        string[] parts = text.Split(',');
        if (parts.Length != 4) return false;

        var ci = CultureInfo.InvariantCulture;
        if (!int.TryParse(parts[0], NumberStyles.Integer, ci, out int id)) return false;
        if (!float.TryParse(parts[1], NumberStyles.Float, ci, out float x)) return false;
        if (!float.TryParse(parts[2], NumberStyles.Float, ci, out float y)) return false;
        if (!double.TryParse(parts[3], NumberStyles.Float, ci, out double ts)) return false;

        sample = new HandSample(id, new Vector2(x, y), ts);
        return true;
    }

    private void Update()
    {
        if (detector != null)
        {
            while (queue.TryDequeue(out HandSample s))
                detector.Feed(s);
        }

        statsTimer += Time.unscaledDeltaTime;
        if (statsTimer >= 1f)
        {
            packetsPerSecond = Interlocked.Exchange(ref packetsCounter, 0);
            statsTimer = 0f;
        }
    }

    private void OnGUI()
    {
        if (!showStats) return;
        GUI.Label(new Rect(10, 10, 400, 22), $"UDP puerto {port}: {packetsPerSecond} paquetes/s");
    }
}
