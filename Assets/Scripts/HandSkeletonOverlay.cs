using System;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

public class HandSkeletonOverlay : MonoBehaviour
{
    private const int LandmarkCount = 21;
    private const int HandCount = 2;

    [SerializeField] private int port = 5006;
    [SerializeField] private float lineWidth = 3f;
    [SerializeField] private float pointSize = 6f;
    [SerializeField] private float hideAfterSeconds = 0.25f;

    // Conexiones del esqueleto de MediaPipe Hands
    private static readonly int[,] Connections =
    {
        {0,1},{1,2},{2,3},{3,4},
        {0,5},{5,6},{6,7},{7,8},
        {5,9},{9,10},{10,11},{11,12},
        {9,13},{13,14},{14,15},{15,16},
        {13,17},{0,17},{17,18},{18,19},{19,20}
    };

    private static readonly Color[] HandColors =
    {
        new Color(0.2f, 0.9f, 1f, 0.9f),   // mano 0
        new Color(1f, 0.65f, 0.1f, 0.9f)   // mano 1
    };

    private UdpClient client;
    private Thread thread;
    private volatile bool running;

    private readonly object gate = new object();
    private readonly float[][] shared = new float[HandCount][];
    private readonly long[] sharedStamp = new long[HandCount];
    private readonly float[] local = new float[LandmarkCount * 2];

    private void Awake()
    {
        for (int i = 0; i < HandCount; i++)
            shared[i] = new float[LandmarkCount * 2];
    }

    private void OnEnable()
    {
        try
        {
            client = new UdpClient(port);
        }
        catch (SocketException e)
        {
            Debug.LogError($"HandSkeletonOverlay: no pude abrir el puerto UDP {port}: {e.Message}");
            return;
        }

        running = true;
        thread = new Thread(ReceiveLoop) { IsBackground = true, Name = "HandSkeletonOverlay" };
        thread.Start();
    }

    private void OnDisable()
    {
        running = false;

        try { client?.Close(); } catch { /* ya cerrado */ }

        if (thread != null && thread.IsAlive) thread.Join(200);
        thread = null;
        client = null;

        lock (gate)
        {
            for (int i = 0; i < HandCount; i++) sharedStamp[i] = 0;
        }
    }

    private void ReceiveLoop()
    {
        var remote = new IPEndPoint(IPAddress.Any, 0);
        var tmp = new float[LandmarkCount * 2];
        var ci = CultureInfo.InvariantCulture;

        while (running)
        {
            try
            {
                byte[] data = client.Receive(ref remote);
                string[] parts = Encoding.ASCII.GetString(data).Split(',');

                // handId, timestamp, 21 x 2 coordenadas
                if (parts.Length != 2 + LandmarkCount * 2) continue;
                if (!int.TryParse(parts[0], NumberStyles.Integer, ci, out int id)) continue;
                if (id < 0 || id >= HandCount) continue;

                bool ok = true;
                for (int i = 0; i < tmp.Length; i++)
                {
                    if (!float.TryParse(parts[2 + i], NumberStyles.Float, ci, out tmp[i]))
                    {
                        ok = false;
                        break;
                    }
                }
                if (!ok) continue;

                lock (gate)
                {
                    Array.Copy(tmp, shared[id], tmp.Length);
                    sharedStamp[id] = System.Diagnostics.Stopwatch.GetTimestamp();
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

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;

        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double freq = System.Diagnostics.Stopwatch.Frequency;

        Color prevColor = GUI.color;
        Matrix4x4 prevMatrix = GUI.matrix;

        for (int h = 0; h < HandCount; h++)
        {
            bool visible;
            lock (gate)
            {
                long stamp = sharedStamp[h];
                visible = stamp != 0 && (now - stamp) / freq <= hideAfterSeconds;
                if (visible) Array.Copy(shared[h], local, local.Length);
            }
            if (!visible) continue;

            GUI.color = HandColors[h];

            for (int c = 0; c < Connections.GetLength(0); c++)
            {
                Vector2 a = ToScreen(Connections[c, 0]);
                Vector2 b = ToScreen(Connections[c, 1]);
                DrawLine(a, b, lineWidth);
            }

            for (int i = 0; i < LandmarkCount; i++)
            {
                Vector2 p = ToScreen(i);
                GUI.DrawTexture(
                    new Rect(p.x - pointSize / 2f, p.y - pointSize / 2f, pointSize, pointSize),
                    Texture2D.whiteTexture);
            }
        }

        GUI.color = prevColor;
        GUI.matrix = prevMatrix;
    }

    private Vector2 ToScreen(int landmark)
    {
        return new Vector2(local[landmark * 2] * Screen.width, local[landmark * 2 + 1] * Screen.height);
    }

    private static void DrawLine(Vector2 a, Vector2 b, float width)
    {
        Vector2 d = b - a;
        float length = d.magnitude;
        if (length < 0.5f) return;

        Matrix4x4 saved = GUI.matrix;
        float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        GUIUtility.RotateAroundPivot(angle, a);
        GUI.DrawTexture(new Rect(a.x, a.y - width / 2f, length, width), Texture2D.whiteTexture);
        GUI.matrix = saved;
    }
}
