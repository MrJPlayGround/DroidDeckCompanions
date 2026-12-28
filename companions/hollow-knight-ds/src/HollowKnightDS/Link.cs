using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HollowKnightDS
{
    /// <summary>
    /// The line-based TCP link to DroidDeck. DroidDeck listens; this side connects, sends the token as its first line,
    /// and tries again whenever the panel closes. Does nothing at all when the game was not started by DroidDeck.
    /// </summary>
    internal sealed class Link
    {
        const int RetryMs = 2000;
        const int ChunkChars = 180 * 1024;   // DroidDeck drops lines over 1 MiB and queues at most 4 MiB

        readonly int port;
        readonly string token;
        readonly Queue<string> outbox = new Queue<string>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        volatile bool connected;
        volatile int session;      // goes up on every connection or refresh, so the game side knows to send everything again

        public bool Connected { get { return connected; } }
        public int Session { get { return session; } }

        public Link(int port, string token)
        {
            this.port = port;
            this.token = token;
            var t = new Thread(Run) { IsBackground = true, Name = "HollowKnightDS link" };
            t.Start();
        }

        public void Send(string line)
        {
            if (!connected) return;
            lock (outbox) outbox.Enqueue(line);
            wake.Set();
        }

        /// <summary>Sends a PNG in pieces that fit DroidDeck's line limit.</summary>
        public void SendImage(string id, int rev, byte[] png)
        {
            string b64 = Convert.ToBase64String(png);
            int n = (b64.Length + ChunkChars - 1) / ChunkChars;
            for (int i = 0; i < n; i++)
            {
                int from = i * ChunkChars;
                Send("{\"t\":\"img\",\"id\":" + Quote(id) + ",\"rev\":" + rev + ",\"i\":" + i + ",\"n\":" + n +
                     ",\"d\":\"" + b64.Substring(from, Math.Min(ChunkChars, b64.Length - from)) + "\"}");
            }
        }

        void Run()
        {
            while (true)
            {
                try
                {
                    using (var client = new TcpClient())
                    {
                        client.NoDelay = true;
                        client.Connect("127.0.0.1", port);
                        client.SendTimeout = 10000;
                        Serve(client.GetStream());
                    }
                }
                catch (Exception) { }   // nobody listening, or the panel closed
                connected = false;
                Thread.Sleep(RetryMs);
            }
        }

        void Serve(NetworkStream stream)
        {
            lock (outbox) outbox.Clear();
            if (!string.IsNullOrEmpty(token)) Write(stream, token);
            var reader = new Thread(delegate() { Read(stream); }) { IsBackground = true, Name = "HollowKnightDS read" };
            session++;
            connected = true;
            reader.Start();
            while (connected)
            {
                string line = null;
                lock (outbox) if (outbox.Count > 0) line = outbox.Dequeue();
                if (line != null) Write(stream, line);
                else wake.WaitOne(500);
            }
        }

        static void Write(NetworkStream stream, string line)
        {
            var bytes = Encoding.UTF8.GetBytes(line + "\n");
            stream.Write(bytes, 0, bytes.Length);
        }

        void Read(NetworkStream stream)
        {
            try
            {
                // The page says one thing, "refresh": it was reloaded while the link stayed open and needs everything again.
                var buffer = new byte[256];
                while (stream.Read(buffer, 0, buffer.Length) > 0) session++;
            }
            catch (Exception) { }
            connected = false;
            wake.Set();
        }

        public static string Quote(string s)
        {
            var b = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }

        public static string Num(float f) { return f.ToString("0.####", CultureInfo.InvariantCulture); }
    }
}
