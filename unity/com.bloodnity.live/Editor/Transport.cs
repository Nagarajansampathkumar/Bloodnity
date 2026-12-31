using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Bloodnity
{
    internal sealed class Transport : IDisposable
    {
        internal sealed class Request
        {
            internal JObject Body;
            internal long Deadline;
            internal readonly TaskCompletionSource<JObject> Answer = new TaskCompletionSource<JObject>(TaskCreationOptions.RunContinuationsAsynchronously);
            internal Socket Peer;
            internal bool Expired
            {
                get
                {
                    if (Now >= Deadline || Answer.Task.IsCompleted) return true;
                    // One request per connection. EOF or extra input cancels uncommitted work.
                    try { return Peer != null && Peer.Poll(0, SelectMode.SelectRead); }
                    catch (ObjectDisposedException) { return true; }
                    catch (SocketException) { return true; }
                }
            }
        }
        internal static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
        readonly string session, token;
        readonly SemaphoreSlim slots = new SemaphoreSlim(72);
        internal readonly ConcurrentQueue<Request> Queue = new ConcurrentQueue<Request>();
        volatile bool stopped;
        volatile int epoch;
        internal int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
        internal Transport(string session, string token)
        {
            this.session = session;
            this.token = token;
            listener.Start(64);
            _ = Task.Run(Accept);
        }
        async Task Accept()
        {
            while (!stopped)
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    if (!slots.Wait(0)) { client.Dispose(); continue; }
                    int accepted = epoch;
                    _ = Task.Run(() => Serve(client, accepted));
                }
                catch (Exception) when (stopped) { return; }
                catch (SocketException) { await Task.Delay(50); }
            }
        }
        static JObject Read(NetworkStream stream, long end)
        {
            var bytes = new byte[65536];
            for (int pos = 0; pos < bytes.Length;)
            {
                stream.ReadTimeout = (int)Math.Max(1, end - Now);
                int n = stream.Read(bytes, pos, bytes.Length - pos);
                if (n == 0 || Now >= end) throw new IOException();
                int stop = Array.IndexOf(bytes, (byte)10, pos, n);
                if (stop >= 0)
                {
                    var text = new UTF8Encoding(false,true).GetString(bytes,0,stop);
                    using var reader = new JsonTextReader(new StringReader(text)) { MaxDepth = 8, DateParseHandling = DateParseHandling.None };
                    var body = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                    if (reader.Read()) throw new JsonException();
                    return body;
                }
                pos += n;
            }
            throw new JsonException();
        }
        internal static JObject Reply(string status) => new JObject { ["status"] = status };
        async Task<JObject> Dispatch(JObject body, long end, Socket peer, int accepted)
        {
            if ((string)body["token"] != token) return Reply("unauthorized");
            body.Remove("token");
            if (!JToken.DeepEquals(body["version"], new JValue(1))) return Reply("unsupported_version");
            if ((string)body["session"] != session || stopped) return Reply("stale_session");
            if (body["id"]?.Type != JTokenType.String || string.IsNullOrEmpty((string)body["id"]) || ((string)body["id"]).Length > 100) return Reply("invalid_id");
            end = Math.Min(end, (long?)body["deadline"] ?? 0);
            if (end <= Now) return Reply("expired");
            if ((string)body["op"] == "ping") return Reply("pong");
            var req = new Request { Body = body, Deadline = end, Peer = peer };
            lock (Queue)
            {
                if (stopped) return Reply("stale_session");
                if (accepted != epoch) return Reply("disarmed");
                if (Queue.Count >= 64) return Reply("busy");
                Queue.Enqueue(req);
            }
            var result = req.Answer.Task;
            await Task.WhenAny(result, Task.Delay((int)Math.Max(1,end-Now)));
            req.Answer.TrySetResult(Reply("timeout_check_result"));
            return await result;
        }
        async Task Serve(TcpClient client, int accepted)
        {
            try
            {
                using var stream = client.GetStream();
                stream.WriteTimeout = 500;
                long end = Now + 2000;
                JObject reply, body = null;
                try { body = Read(stream,end); reply = await Dispatch(body,end,client.Client,accepted); }
                catch (Exception) { reply = Reply("invalid_request"); }
                reply = (JObject)reply.DeepClone();
                reply["version"] = 1;
                if (body?["id"]?.Type == JTokenType.String && ((string)body["id"]).Length <= 100) reply["id"] = body["id"];
                if ((string)reply["status"] != "unauthorized" && body?["token"] == null) reply["session"] = session;
                string line = reply.ToString(Formatting.None);
                if (Encoding.UTF8.GetByteCount(line) >= 65536) line = "{\"version\":1,\"status\":\"response_too_large\"}";
                var bytes = Encoding.UTF8.GetBytes(line + "\n");
                stream.Write(bytes,0,bytes.Length);
            }
            catch (IOException) { }
            catch (SocketException) { }
            finally { client.Dispose(); slots.Release(); }
        }
        internal void Invalidate()
        {
            lock (Queue)
            {
                epoch++;
                while (Queue.TryDequeue(out var q)) q.Answer.TrySetResult(Reply("disarmed"));
            }
        }
        public void Dispose()
        {
            stopped = true;
            listener.Stop();
            lock (Queue) while (Queue.TryDequeue(out var req)) req.Answer.TrySetResult(Reply("stale_session"));
        }
    }
}
