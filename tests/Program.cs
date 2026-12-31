using System;
using System.Net.Sockets;
using System.IO;
using Newtonsoft.Json.Linq;
using Bloodnity;
using var server = new Transport("test-session", "test-token");
if (server.Port == 0) throw new Exception("No loopback listener");
string Send(string session, string token, int ttl=1800) {
    using var client = new TcpClient("127.0.0.1",server.Port) {ReceiveTimeout=3000};
    using var stream=client.GetStream();
    var request = new JObject { ["version"]=1,["session"]=session,["token"]=token,["id"]="test",["op"]="ping",["deadline"]=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()+ttl };
    new StreamWriter(stream){AutoFlush=true}.WriteLine(request.ToString(Newtonsoft.Json.Formatting.None));
    var line=new StreamReader(stream).ReadLine();
    if(line.Contains("test-token")) throw new Exception("credential leak");
    return (string)JObject.Parse(line)["status"];
}
if(Send("wrong","test-token")!="stale_session" || Send("test-session","bad")!="unauthorized" || Send("test-session","test-token",-1)!="expired" || Send("test-session","test-token")!="pong") throw new Exception("protocol mismatch");
Console.WriteLine("PASS authenticated ping, stale session, bad credential, expiry");
TcpClient Submit(int ttl=1800) {
    var c = new TcpClient("127.0.0.1",server.Port) {ReceiveTimeout=3000};
    var b = new JObject { ["version"]=1,["session"]="test-session",["token"]="test-token",["id"]=Guid.NewGuid().ToString("N"),["op"]="set",["deadline"]=Transport.Now+ttl };
    new StreamWriter(c.GetStream()){AutoFlush=true}.WriteLine(b.ToString(Newtonsoft.Json.Formatting.None));
    return c;
}
void AwaitCount(int count) {
    if(!System.Threading.SpinWait.SpinUntil(()=>server.Queue.Count==count,1000)) throw new Exception("queue did not reach "+count);
}
var abandoned = Submit();
AwaitCount(1);
server.Queue.TryDequeue(out var lost);
abandoned.Dispose();
if(!System.Threading.SpinWait.SpinUntil(()=>lost.Expired,300)) throw new Exception("disconnected client still eligible to mutate");
Console.WriteLine("PASS abandoned request rejected before dispatch");
string Status(TcpClient c) => (string)JObject.Parse(new StreamReader(c.GetStream()).ReadLine())["status"];
using var late = Submit(120);
AwaitCount(1);
if(Status(late)!="timeout_check_result" || !server.Queue.TryDequeue(out var expired) || !expired.Expired) throw new Exception("expired request eligible");
Console.WriteLine("PASS deadline without dispatch");
using var oldWrite = Submit();
AwaitCount(1);
server.Invalidate();
if(Status(oldWrite)!="disarmed" || !server.Queue.IsEmpty) throw new Exception("queued write crossed arm boundary");
Console.WriteLine("PASS arm boundary drains writes");
var clients = new TcpClient[64];
for(int i=0;i<64;i++) clients[i]=Submit();
AwaitCount(64);
using var overflow = Submit();
if(Status(overflow)!="busy" || server.Queue.Count!=64) throw new Exception("queue overflow");
server.Dispose();
foreach(var c in clients) {
    if(Status(c)!="stale_session") throw new Exception("left pending on shutdown");
    c.Dispose();
}
Console.WriteLine("PASS 64 pending, busy at 65, all cancelled on disconnect");
